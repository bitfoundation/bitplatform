using System.Collections.Concurrent;
using Bit.BlazeDb;

namespace Bit.Bsync;

/// <summary>
/// One tab's side of an account's BlazeDb database in multi-tab mode (<see cref="BsyncBlazeDbOptions.MultiTab"/>). BlazeDb
/// lets one tab write a database; here that tab is the writer: it holds BlazeDb's writer lock, replicates, and applies the
/// other tabs' writes. Every other tab is a follower: it reads a read-only replica of the database, reloaded when the writer
/// changes it (BlazeDb replays only the log records the writer appended since, unless it checkpointed), and runs each write
/// in a speculative BlazeDb transaction on that replica, which is always rolled back, and sends the rows it touched to the
/// writer (<see cref="BsyncBlazeDbChangeSet"/>), which applies them only if they are still as the follower read them. When
/// the writer tab closes, the browser releases its lock and a follower takes it over (<see cref="TryBecomeWriterAsync"/>).
/// </summary>
/// <remarks>
/// A forwarded write must never land after the follower ran it again, nor be reported failed and land later. So "no
/// answer" means "never applied": each request carries a deadline on the clock the tabs share, and the writer refuses a
/// request it takes up after it, under the database's gate and before applying anything. A request taken up in time is
/// announced to the follower (<see cref="BsyncBlazeDbTabMessage.Accepted"/>), which then waits for the answer for as long
/// as the writer holds the lock, however slow it is. The writer records the id of each request it applies in the same
/// transaction (<see cref="AppliedRequestsName"/>), so a follower that takes the lock over from a writer that never
/// answered reads from the database whether its write landed. A request from a tab of an earlier version carries no
/// deadline and is applied whenever the writer gets to it, as before.
/// </remarks>
internal sealed class BsyncBlazeDbTabHub : IAsyncDisposable
{
    /// <summary>
    /// The metadata row (of the empty collection) holding the ids of the last requests the writer applied, newest last,
    /// separated by commas.
    /// </summary>
    internal const string AppliedRequestsName = "tab_requests";

    // How many applied request ids the writer keeps: far more than the requests a follower can have in flight.
    private const int AppliedRequestsKept = 64;

    /// <summary>
    /// How long the writer tab has to take a follower's request up (the request's deadline); the follower waits a quarter
    /// longer for the acceptance to arrive, then runs the write again, taking the writer lock over if it is free.
    /// </summary>
    internal static TimeSpan RequestTimeout { get; set; } = TimeSpan.FromSeconds(5);

    private readonly IBsyncBlazeDbTabEnvironment _environment;
    private readonly string _account;
    private readonly Func<IBlazeDbStorage, bool, CancellationToken, Task<IBlazeDbStorage>> _wrap;
    private readonly Func<IBlazeDbStorage, bool, CancellationToken, Task<BlazeDbDatabase>> _open;
    private readonly IBsyncBlazeDbTabChannel _channel;
    private readonly IAsyncDisposable _hold;
    private readonly SemaphoreSlim _mode = new(1, 1);
    private readonly ConcurrentDictionary<string, PendingRequest> _requests = new(StringComparer.Ordinal);
    private readonly string _tab = Guid.NewGuid().ToString("N");
    private volatile bool _stale;
    private volatile bool _disposed;
    private int _generation;

    private BsyncBlazeDbTabHub(
        IBsyncBlazeDbTabEnvironment environment,
        string account,
        Func<IBlazeDbStorage, bool, CancellationToken, Task<IBlazeDbStorage>> wrap,
        Func<IBlazeDbStorage, bool, CancellationToken, Task<BlazeDbDatabase>> open,
        IBsyncBlazeDbTabChannel channel,
        IAsyncDisposable hold,
        BlazeDbDatabase database,
        IBlazeDbStorage storage)
    {
        _environment = environment;
        _account = account;
        _wrap = wrap;
        _open = open;
        _channel = channel;
        _hold = hold;
        Database = database;
        Storage = storage;
        _channel.Received += OnReceived;
    }

    /// <summary>The writer's database, or this follower's read-only replica of it.</summary>
    public BlazeDbDatabase Database { get; private set; }

    /// <summary>The storage <see cref="Database"/> lives on.</summary>
    public IBlazeDbStorage Storage { get; private set; }

    /// <summary>Whether this tab holds the writer lock.</summary>
    public bool IsWriter => !Database.IsReadOnly;

    /// <summary>Changes when this tab becomes the writer, so the stores open again on the writer's database.</summary>
    public int Generation => Volatile.Read(ref _generation);

    /// <summary>Whether this tab answers the tabs that ask for the database's key (<see cref="BsyncBlazeDbOptions.ShareEncryptionKey"/>).</summary>
    public bool SharesKey { get; init; }

    /// <summary>The key it answers with; null when the account has none, which it says too, so nobody waits for one.</summary>
    public byte[]? SharedKey { get; init; }

    /// <summary>Called by the writer with the collections of another tab's write before it applies it (<see cref="BsyncBlazeDbCollectionRoster"/>).</summary>
    public Func<IEnumerable<string>, Task>? Applying { get; init; }

    /// <summary>A peer signal of another tab's session, for this tab's sessions of the collection.</summary>
    public event Action<string, BsyncPeerMessage>? PeerReceived;

    /// <summary>
    /// How long a tab that opens the database waits for the tab that has it open to answer with its key
    /// (<see cref="BsyncBlazeDbOptions.ShareEncryptionKey"/>) before it checks whether there still is one, and asks again.
    /// </summary>
    internal static TimeSpan KeyTimeout { get; set; } = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// The key of a tab that has the account's database open and shares it, or null when that tab has none, or none answers: as
    /// soon as no tab has the database open, otherwise after <paramref name="busyTimeout"/> more, for a tab too busy to answer
    /// sooner. The request is repeated, for a tab that was still opening the database when it was first made.
    /// </summary>
    public static async Task<byte[]?> AskForKeyAsync(IBsyncBlazeDbTabEnvironment environment, string account, TimeSpan busyTimeout, CancellationToken cancellationToken)
    {
        await using var channel = await environment.OpenChannelAsync(account, cancellationToken).ConfigureAwait(false);
        var tab = Guid.NewGuid().ToString("N");
        var answer = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        channel.Received += message =>
        {
            if (message.Kind == BsyncBlazeDbTabMessage.KeyAnswer && message.To == tab && message.Key is null or { Length: 32 })
            {
                answer.TrySetResult(message.Key);
            }
        };
        var deadline = DateTime.UtcNow + KeyTimeout + busyTimeout;

        // Asked again each time: a tab that is still opening the database does not listen yet, and one that was only taking
        // this same look at whether there is a tab, or that just closed, must not be waited for.
        while (await IsOpenAsync(environment, account, cancellationToken).ConfigureAwait(false) && DateTime.UtcNow < deadline)
        {
            channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.KeyRequest, tab));
            try
            {
                return await answer.Task.WaitAsync(KeyTimeout, cancellationToken).ConfigureAwait(false);
            }
            catch (TimeoutException)
            {
            }
        }

        return answer.Task.IsCompletedSuccessfully ? await answer.Task.ConfigureAwait(false) : null;
    }

    /// <summary>Whether a tab has the account's database open: then nobody else can hold it alone.</summary>
    private static async Task<bool> IsOpenAsync(IBsyncBlazeDbTabEnvironment environment, string account, CancellationToken cancellationToken)
    {
        if (await environment.TryHoldAsync(account, exclusive: true, cancellationToken).ConfigureAwait(false) is not { } alone)
        {
            return true;
        }

        await alone.DisposeAsync().ConfigureAwait(false);
        return false;
    }

    /// <summary>
    /// Opens the account's database as the writer when no other tab holds it, otherwise as a follower, waiting up to
    /// <paramref name="lockTimeout"/> for a database another tab is still creating.
    /// </summary>
    public static async Task<BsyncBlazeDbTabHub> OpenAsync(
        IBsyncBlazeDbTabEnvironment environment,
        string account,
        TimeSpan lockTimeout,
        Func<IBlazeDbStorage, bool, CancellationToken, Task<IBlazeDbStorage>> wrap,
        Func<IBlazeDbStorage, bool, CancellationToken, Task<BlazeDbDatabase>> open,
        CancellationToken cancellationToken,
        bool sharesKey = false,
        byte[]? sharedKey = null,
        Func<IEnumerable<string>, Task>? applying = null)
    {
        var channel = await environment.OpenChannelAsync(account, cancellationToken).ConfigureAwait(false);
        IAsyncDisposable? hold = null;
        try
        {
            var deadline = DateTime.UtcNow + lockTimeout;

            // Kept while this tab has the database open, as the writer or not: its key does not change meanwhile.
            while ((hold = await environment.TryHoldAsync(account, exclusive: false, cancellationToken).ConfigureAwait(false)) is null)
            {
                if (DateTime.UtcNow >= deadline)
                {
                    throw new BsyncLocalStoreUnavailableException("blocked", "Another tab is changing the key of this account's BlazeDb replica; try again in a moment.");
                }

                await Task.Delay(50, cancellationToken).ConfigureAwait(false);
            }

            BsyncLocalStoreUnavailableException? busy = null;
            while (true)
            {
                if (await TryOpenAsync(async () => await environment.CreateWriterStorageAsync(account, cancellationToken).ConfigureAwait(false), writer: true).ConfigureAwait(false) is { } writer)
                {
                    return new BsyncBlazeDbTabHub(environment, account, wrap, open, channel, hold, writer.Database, writer.Storage) { SharesKey = sharesKey, SharedKey = sharedKey, Applying = applying };
                }

                (BlazeDbDatabase Database, IBlazeDbStorage Storage)? opened = null;
                try
                {
                    opened = await TryOpenAsync(() => environment.CreateReadOnlyStorageAsync(account, cancellationToken), writer: false).ConfigureAwait(false);
                }
                catch (BsyncLocalStoreUnavailableException error) when (error.Reason == "blocked")
                {
                    // The writer tab is encrypting the database, or changing its key.
                    busy = error;
                }

                if (opened is { } follower)
                {
                    return new BsyncBlazeDbTabHub(environment, account, wrap, open, channel, hold, follower.Database, follower.Storage) { SharesKey = sharesKey, SharedKey = sharedKey, Applying = applying };
                }

                // Another tab holds the lock but has not created the database yet.
                if (DateTime.UtcNow >= deadline)
                {
                    throw busy ?? new BsyncLocalStoreUnavailableException("blocked", "Another tab is creating this account's BlazeDb replica; try again in a moment.");
                }

                await Task.Delay(100, cancellationToken).ConfigureAwait(false);
            }
        }
        catch
        {
            if (hold is not null)
            {
                await hold.DisposeAsync().ConfigureAwait(false);
            }

            await channel.DisposeAsync().ConfigureAwait(false);
            throw;
        }

        async Task<(BlazeDbDatabase Database, IBlazeDbStorage Storage)?> TryOpenAsync(Func<Task<IBlazeDbStorage?>> create, bool writer)
        {
            IBlazeDbStorage? inner;
            try
            {
                inner = await create().ConfigureAwait(false);
            }
            catch (BlazeDbDatabaseLockedException)
            {
                return null;
            }

            if (inner is null)
            {
                return null;
            }

            IBlazeDbStorage? storage = null;
            try
            {
                storage = await wrap(inner, !writer, cancellationToken).ConfigureAwait(false);
                return (await open(storage, !writer, cancellationToken).ConfigureAwait(false), storage);
            }
            catch
            {
                (storage as IDisposable)?.Dispose();
                if (!ReferenceEquals(storage, inner))
                {
                    (inner as IDisposable)?.Dispose();
                }

                throw;
            }
        }
    }

    /// <summary>
    /// Makes this tab the writer if no other tab holds the database's writer lock (the writer tab closed): opens the
    /// writer's database in place of the replica. Returns whether this tab is the writer.
    /// </summary>
    public async Task<bool> TryBecomeWriterAsync(CancellationToken cancellationToken)
    {
        if (IsWriter)
        {
            return true;
        }

        await _mode.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (IsWriter)
            {
                return true;
            }

            IBlazeDbStorage inner;
            try
            {
                inner = await _environment.CreateWriterStorageAsync(_account, cancellationToken).ConfigureAwait(false);
            }
            catch (BlazeDbDatabaseLockedException)
            {
                return false;
            }

            IBlazeDbStorage? storage = null;
            BlazeDbDatabase writer;
            try
            {
                storage = await _wrap(inner, false, cancellationToken).ConfigureAwait(false);
                writer = await _open(storage, false, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                (storage as IDisposable)?.Dispose();
                if (!ReferenceEquals(storage, inner))
                {
                    (inner as IDisposable)?.Dispose();
                }

                throw;
            }

            var (replica, replicaStorage) = (Database, Storage);
            var gate = BsyncBlazeDbGate.Of(replica);
            await gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            try
            {
                // No read is half-way on the replica: the stores see the new generation and open again on the writer's database.
                Database = writer;
                Storage = storage;
                _stale = false;
                Interlocked.Increment(ref _generation);
            }
            finally
            {
                gate.Release();
            }

            await replica.DisposeAsync().ConfigureAwait(false);
            (replicaStorage as IDisposable)?.Dispose();

            // Requests sent to the old writer will never be answered: each reads whether it landed from this database, and
            // one that did not runs again, here.
            FailRequests();
            return true;
        }
        finally
        {
            _mode.Release();
        }
    }

    /// <summary>Reloads a follower's replica if the writer changed the database since; call before reading it.</summary>
    public async Task EnsureFreshAsync(CancellationToken cancellationToken)
    {
        if (!_stale || IsWriter)
        {
            return;
        }

        var database = Database;
        var gate = BsyncBlazeDbGate.Of(database);
        await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_stale && ReferenceEquals(database, Database) && database.IsReadOnly)
            {
                _stale = false;
                try
                {
                    await database.ReloadAsync(cancellationToken).ConfigureAwait(false);
                }
                catch
                {
                    _stale = true;
                    throw;
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    /// <summary>
    /// Runs a follower's write on its replica as it is now, inside a speculative BlazeDb transaction: <paramref name="write"/>
    /// gets the replica and the list its stores add each write's change set to
    /// (<see cref="BsyncBlazeDbLocalStoreOptions.Capture"/>). The transaction is rolled back before this returns, so the
    /// replica is left exactly as it was, nothing is written to storage, and no copy of the database is made; the merged
    /// change set goes to the writer through <see cref="ForwardAsync"/>. The replica's turn is held throughout, so no read
    /// sees the speculative rows and no reload or takeover replaces the replica meanwhile. Throws
    /// <see cref="BsyncBlazeDbForwardConflictException"/> when this tab became the writer first: the write runs again there.
    /// When <paramref name="write"/> or the rollback fails, the exception propagates and the replica is marked stale, so
    /// the next <see cref="EnsureFreshAsync"/> reloads it: a rollback inside the write (a failed unit) may have left an undo
    /// failure behind even when the transaction's own rollback succeeds. Should a speculative transaction still be refused
    /// for an earlier undo failure, the replica is reloaded and the write runs once more.
    /// </summary>
    public async Task<(T Result, BsyncBlazeDbChangeSet Changes)> SpeculateAsync<T>(
        Func<BlazeDbDatabase, List<BsyncBlazeDbChangeSet>, Task<T>> write,
        CancellationToken cancellationToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            await EnsureFreshAsync(cancellationToken).ConfigureAwait(false);
            var database = Database;
            var gate = BsyncBlazeDbGate.Of(database);
            await gate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (!database.IsReadOnly || !ReferenceEquals(database, Database))
                {
                    throw new BsyncBlazeDbForwardConflictException();
                }

                BlazeDbTransaction speculative;
                try
                {
                    speculative = database.BeginSpeculativeTransaction();
                }
                catch (BlazeDbException) when (attempt == 0)
                {
                    // An undo failed earlier, so BlazeDb refuses writes until memory is rebuilt from storage: reload, run again.
                    _stale = true;
                    continue;
                }

                var captured = new List<BsyncBlazeDbChangeSet>();
                try
                {
                    var result = await write(database, captured).ConfigureAwait(false);
                    return (result, BsyncBlazeDbChangeSet.Merge(captured));
                }
                catch
                {
                    // A unit rolled back inside the write may have failed to undo its rows: reload before the next read.
                    _stale = true;
                    throw;
                }
                finally
                {
                    try
                    {
                        speculative.Dispose();
                    }
                    catch (ObjectDisposedException)
                    {
                        // The tab closed meanwhile: closing the replica rolled the transaction back already.
                    }
                    catch
                    {
                        // The rollback could not undo every speculative write: the replica may still hold rows the writer
                        // never wrote, so the next read reloads it from storage (which also ends BlazeDb's undo failure).
                        _stale = true;
                        throw;
                    }
                }
            }
            finally
            {
                gate.Release();
            }
        }
    }

    /// <summary>
    /// Sends a follower's change set to the writer tab and returns whether it applied it. False only when the change set
    /// did not land and never will: a row changed since the follower read it, or the writer did not take the request up
    /// before its deadline (this tab then tries to become the writer). The follower runs the write again on fresh state.
    /// Once the writer took the request up, its answer is awaited for as long as it holds the lock; when this tab takes the
    /// lock over first, the database tells whether the write landed.
    /// </summary>
    /// <exception cref="BsyncLocalStoreUnavailableException">
    /// <c>blocked</c>: the writer can never apply the change set (the tabs run incompatible versions of the app).
    /// <c>closed</c>: the tab closed before the answer came.
    /// </exception>
    public async Task<bool> ForwardAsync(BsyncBlazeDbChangeSet changes, CancellationToken cancellationToken)
    {
        if (IsWriter || _disposed)
        {
            return false;
        }

        var id = Guid.NewGuid().ToString("N");
        var request = new PendingRequest();
        _requests[id] = request;
        try
        {
            // The writer takes the request up by the deadline or never; the acceptance gets a quarter longer to arrive.
            var deadline = DateTimeOffset.UtcNow + RequestTimeout;
            var giveUp = deadline + RequestTimeout / 4;
            _channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.Request, _tab) { Id = id, Changes = changes, Deadline = deadline.ToUnixTimeMilliseconds() });
            while (true)
            {
                var wait = request.Accepted ? RequestTimeout : giveUp - DateTimeOffset.UtcNow;
                try
                {
                    var answer = await request.Answer.Task.WaitAsync(wait <= TimeSpan.Zero ? TimeSpan.Zero : wait < RequestTimeout ? wait : RequestTimeout, cancellationToken).ConfigureAwait(false);
                    return answer is null ? await AfterTakeoverAsync(id).ConfigureAwait(false) : Answered(answer);
                }
                catch (TimeoutException)
                {
                }

                if (!request.Accepted && DateTimeOffset.UtcNow < giveUp)
                {
                    continue;
                }

                // Accepted: the writer is applying it, however slowly, for as long as it holds the lock. Not accepted: the
                // writer refuses it from now on. Either way, a writer that is gone leaves the outcome in the database.
                if (await TryBecomeWriterAsync(cancellationToken).ConfigureAwait(false))
                {
                    return await AfterTakeoverAsync(id).ConfigureAwait(false);
                }

                if (!request.Accepted)
                {
                    return false;
                }
            }
        }
        finally
        {
            _requests.TryRemove(id, out _);
        }

        bool Answered(BsyncBlazeDbTabMessage answer)
        {
            if (answer.Error is { } error)
            {
                throw new BsyncLocalStoreUnavailableException("blocked", $"The tab holding this account's BlazeDb replica cannot apply the write: {error}");
            }

            if (answer.Ok)
            {
                // Read your own write: the replica reloads before the next read.
                _stale = true;
            }

            return answer.Ok;
        }
    }

    /// <summary>
    /// Whether the request <paramref name="id"/>, unanswered when the writer lock changed hands, landed: this tab holds the
    /// lock now, so the writer that had it is gone and the database it left records every request it applied.
    /// </summary>
    private async Task<bool> AfterTakeoverAsync(string id)
    {
        if (_disposed)
        {
            throw new BsyncLocalStoreUnavailableException("closed", "The tab closed before the tab holding this account's BlazeDb replica answered the write.");
        }

        if (!IsWriter)
        {
            return false;
        }

        var database = Database;
        var gate = BsyncBlazeDbGate.Of(database);
        await gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            return AppliedRequests(BsyncBlazeDbTables.Of(database)).Contains(id, StringComparer.Ordinal);
        }
        finally
        {
            gate.Release();
        }
    }

    private static string[] AppliedRequests(BsyncBlazeDbTables tables) =>
        tables.GetMeta("", AppliedRequestsName) is { Length: > 0 } applied ? applied.Split(',') : [];

    /// <summary>Tells the other tabs that the writer changed <paramref name="collections"/>, so followers reload.</summary>
    public void AnnounceChanged(params string[] collections)
    {
        if (IsWriter && !_disposed)
        {
            _channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.Changed, _tab) { Collections = collections });
        }
    }

    /// <summary>Sends a session's peer signal to the other tabs' sessions of <paramref name="collection"/>.</summary>
    public void PostPeer(string collection, BsyncPeerMessage message)
    {
        if (!_disposed)
        {
            _channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.Peer, _tab) { Collection = collection, Signal = message.Signal, Ids = [.. message.Ids] });
        }
    }

    private void OnReceived(BsyncBlazeDbTabMessage message)
    {
        if (_disposed || message.From == _tab)
        {
            return;
        }

        switch (message.Kind)
        {
            case BsyncBlazeDbTabMessage.Request when IsWriter && message.Id is not null && message.Changes is not null:
                _ = ApplyAsync(message);
                break;
            case BsyncBlazeDbTabMessage.Response when message.To == _tab && message.Id is not null:
                if (_requests.TryRemove(message.Id, out var answered))
                {
                    answered.Answer.TrySetResult(message);
                }

                break;
            case BsyncBlazeDbTabMessage.Accepted when message.To == _tab && message.Id is not null:
                if (_requests.TryGetValue(message.Id, out var accepted))
                {
                    accepted.Accepted = true;
                }

                break;
            case BsyncBlazeDbTabMessage.KeyRequest when SharesKey:
                _channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.KeyAnswer, _tab) { To = message.From, Key = SharedKey });
                break;
            case BsyncBlazeDbTabMessage.Changed:
                _stale = true;
                foreach (var collection in message.Collections ?? [])
                {
                    Raise(collection, new BsyncPeerMessage(BsyncPeerSignal.Changed, []));
                }

                break;
            case BsyncBlazeDbTabMessage.Peer when message.Collection is not null:
                if (message.Signal == BsyncPeerSignal.Changed)
                {
                    _stale = true;
                }

                Raise(message.Collection, new BsyncPeerMessage(message.Signal, message.Ids ?? []));
                break;
        }
    }

    /// <summary>
    /// The writer applies a follower's change set in one transaction, flushes it, answers, and announces it. A request
    /// with a deadline is refused unapplied once the deadline passed, and otherwise accepted before anything changes and
    /// recorded as applied in the same transaction (see the remarks on the type).
    /// </summary>
    private async Task ApplyAsync(BsyncBlazeDbTabMessage request)
    {
        var applied = false;
        string? refusal = null;
        string[] collections = [];
        try
        {
            var database = Database;
            var gate = BsyncBlazeDbGate.Of(database);
            await gate.WaitAsync().ConfigureAwait(false);
            try
            {
                if (database.IsReadOnly || !ReferenceEquals(database, Database))
                {
                    return;
                }

                if (request.Deadline is { } deadline)
                {
                    if (DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() > deadline)
                    {
                        // The follower stops waiting for it and runs the write again: this one must never land.
                        return;
                    }

                    // Posted before anything changes, while the deadline still holds: the follower now waits for the answer.
                    if (!_disposed)
                    {
                        _channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.Accepted, _tab) { To = request.From, Id = request.Id });
                    }
                }

                if (Applying is { } applying)
                {
                    await applying(request.Changes!.Collections()).ConfigureAwait(false);
                }

                var tables = BsyncBlazeDbTables.Of(database);
                var undo = new BsyncBlazeDbUndo();
                applied = database.RunInTransaction(() =>
                {
                    if (!request.Changes!.TryApply(tables, undo))
                    {
                        return false;
                    }

                    if (request.Deadline is not null)
                    {
                        RecordApplied(tables, undo, request.Id!);
                    }

                    return true;
                });
                if (applied && !undo.IsEmpty)
                {
                    try
                    {
                        // Followers read what is on storage: the write is acknowledged once it is there.
                        await database.FlushAsync(CancellationToken.None).ConfigureAwait(false);
                    }
                    catch
                    {
                        applied = false;
                        database.RunInTransaction(() => undo.Revert(tables));
                    }
                }

                if (applied)
                {
                    collections = [.. request.Changes!.Collections()];
                }
            }
            finally
            {
                gate.Release();
            }
        }
        catch (InvalidDataException error)
        {
            // Running it again cannot help: the follower fails the write with the reason.
            (applied, refusal) = (false, error.Message);
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            // Answered as not applied: the follower runs the write again, and fails after a few attempts.
            applied = false;
        }
        finally
        {
            if (!_disposed)
            {
                _channel.Post(new BsyncBlazeDbTabMessage(BsyncBlazeDbTabMessage.Response, _tab) { To = request.From, Id = request.Id, Ok = applied, Error = refusal });
            }
        }

        if (applied)
        {
            AnnounceChanged(collections);
            foreach (var collection in collections)
            {
                Raise(collection, new BsyncPeerMessage(BsyncPeerSignal.Changed, []));
            }
        }
    }

    private void Raise(string collection, BsyncPeerMessage message)
    {
        if (PeerReceived is not { } handlers)
        {
            return;
        }

        foreach (var handler in handlers.GetInvocationList().Cast<Action<string, BsyncPeerMessage>>())
        {
            try
            {
                handler(collection, message);
            }
            catch (Exception error) when (error is not OutOfMemoryException)
            {
                // A session's handler must not stop the others.
            }
        }
    }

    /// <summary>
    /// Records <paramref name="id"/> as applied, in the transaction that applies its change set, keeping the last
    /// <see cref="AppliedRequestsKept"/> ids.
    /// </summary>
    private static void RecordApplied(BsyncBlazeDbTables tables, BsyncBlazeDbUndo undo, string id)
    {
        var applied = AppliedRequests(tables);
        var kept = applied.Length >= AppliedRequestsKept ? applied[(applied.Length - AppliedRequestsKept + 1)..] : applied;
        undo.SetMeta(tables, "", AppliedRequestsName, string.Join(',', kept.Append(id)));
    }

    /// <summary>Ends every request still waiting with no answer (null): the writer lock changed hands, or the tab closed.</summary>
    private void FailRequests()
    {
        foreach (var id in _requests.Keys)
        {
            if (_requests.TryRemove(id, out var request))
            {
                request.Answer.TrySetResult(null);
            }
        }
    }

    /// <summary>A request this follower sent and still waits for.</summary>
    private sealed class PendingRequest
    {
        private volatile bool _accepted;

        /// <summary>The writer's answer, or null when the writer lock changed hands or the tab closed first.</summary>
        public TaskCompletionSource<BsyncBlazeDbTabMessage?> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        /// <summary>Whether the writer took the request up before its deadline (it may land).</summary>
        public bool Accepted
        {
            get => _accepted;
            set => _accepted = value;
        }
    }

    /// <summary>Closes the channel and the database (flushed; the writer lock goes with the storage).</summary>
    public async ValueTask DisposeAsync()
    {
        await _mode.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _channel.Received -= OnReceived;
            FailRequests();
            await _channel.DisposeAsync().ConfigureAwait(false);
            try
            {
                await Database.DisposeAsync().ConfigureAwait(false);
            }
            finally
            {
                (Storage as IDisposable)?.Dispose();
                await _hold.DisposeAsync().ConfigureAwait(false);
            }
        }
        finally
        {
            _mode.Release();
        }
    }
}
