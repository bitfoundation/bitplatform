using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// Where a file manager reads and changes files: the one way it reaches a storage, which the app supplies - a disk on the
/// server, a cloud drive, a database, an HTTP API of the app's own, or memory (<see cref="BitFileManagerMemoryProvider"/>).
/// Nothing here assumes a local file system.
/// </summary>
/// <remarks>
/// <para>
/// <b>Reading</b> is abstract: every provider lists folders and reads items. <b>Each change</b> is virtual, throws a
/// <see cref="NotSupportedException"/> unless it is overridden, and is offered by a file manager only while
/// <see cref="Capabilities"/> declares it. Members added later get a body of their own, so a provider written today
/// keeps compiling.
/// </para>
/// <para>
/// <b>Ids are the provider's own</b> (<see cref="BitFileManagerItem.Id"/>): nothing reads anything into them, and the
/// path a file manager shows is the chain of names <see cref="GetAncestorsAsync"/> returns.
/// </para>
/// <para>
/// <b>The provider is the authority.</b> Every call is a request made for the user, which the provider decides with the
/// identity it has - on Blazor Server the circuit's user, read from the app's <c>AuthenticationStateProvider</c>; on
/// WebAssembly the provider is an HTTP client, and the server API it calls decides. Everything that reaches it - an id,
/// a typed name, a search, a dropped file's name and content - is untrusted: check every id against what the user may
/// reach and every name against the store's rules. <see cref="BitFileManagerItem.Permissions"/> only spare the user
/// actions that would be refused; they are never the check.
/// </para>
/// <para>
/// <b>A refusal or a failure</b> is a <see cref="BitFileManagerException"/> of a <see cref="BitFileManagerErrorKind"/>,
/// whose <see cref="BitFileManagerException.UserMessage"/> is all of it the user sees. Any other exception is shown as a
/// sentence of the file manager's own and handed to the app. An <see cref="OperationCanceledException"/> is a
/// cancellation, never an error.
/// </para>
/// <para>
/// <b>Cancellation.</b> A file manager cancels a listing when the user leaves the folder, a search on the next keystroke,
/// an operation from its Cancel button, and everything when it is disposed, and drops whatever completes after that. A
/// provider that ignores the token is still correct, only slower to stop.
/// </para>
/// <para>
/// <b>Calls at once.</b> A file manager lists a folder while an operation runs and uploads several files together, and an
/// app may give one provider to several file managers, so a provider takes concurrent calls.
/// </para>
/// </remarks>
public abstract class BitFileManagerProvider
{
    /// <summary>
    /// What the provider can do beyond reading. Defaults to <see cref="BitFileManagerCapabilities.None"/>: a provider that
    /// only reads.
    /// </summary>
    public virtual BitFileManagerCapabilities Capabilities => BitFileManagerCapabilities.None;

    /// <summary>
    /// Whether two names in one folder are the same name. A file manager uses it only to warn while a name is typed; the
    /// provider decides. Defaults to <see cref="StringComparer.OrdinalIgnoreCase"/>, as on Windows, macOS and most cloud
    /// drives.
    /// </summary>
    public virtual StringComparer NameComparer => StringComparer.OrdinalIgnoreCase;

    /// <summary>
    /// Raised when the store changes, by any caller or from elsewhere, for a provider that declares
    /// <see cref="BitFileManagerCapabilities.Changes"/>; on any thread.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A provider raises its changes one at a time and in the order they were made: each holds the item as it was then,
    /// so one raised late would put an older item over a newer one. A provider that cannot tell the order raises a
    /// <see cref="BitFileManagerChange.Reset"/> instead, which has the folder listed again.
    /// </para>
    /// <para>
    /// A handler that throws neither fails the call that made the change, which has already happened, nor keeps the
    /// change from the other handlers. It is handed a <see cref="BitFileManagerChange.Reset"/> of every folder right
    /// after, to list again what it shows.
    /// </para>
    /// </remarks>
    public event Action<BitFileManagerChange>? Changed;



    /// <summary>
    /// The root folder: the one every other item is inside of, which has no <see cref="BitFileManagerItem.ParentId"/>.
    /// </summary>
    public abstract ValueTask<BitFileManagerItem> GetRootAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// The item of the given id, or null when there is none (or none the user may see).
    /// </summary>
    public abstract ValueTask<BitFileManagerItem?> GetItemAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>
    /// The items in a folder, in any order: a file manager sorts them. A provider that reads its store in pages yields
    /// each page as it comes, and a file manager draws the items as they arrive. An unknown folder fails with
    /// <see cref="BitFileManagerErrorKind.NotFound"/>.
    /// </summary>
    public abstract IAsyncEnumerable<BitFileManagerItem> ListAsync(string folderId, CancellationToken cancellationToken = default);

    /// <summary>
    /// The folders the item is in, from the root down to its own folder; empty for the root. An unknown item fails with
    /// <see cref="BitFileManagerErrorKind.NotFound"/>. By default it walks <see cref="BitFileManagerItem.ParentId"/>
    /// through <see cref="GetItemAsync"/>, a call per folder, stopping at a folder it cannot read; a provider that can
    /// read the chain in one call overrides it.
    /// </summary>
    public virtual async ValueTask<IReadOnlyList<BitFileManagerItem>> GetAncestorsAsync(string id, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(id);

        var item = await GetItemAsync(id, cancellationToken) ?? throw new BitFileManagerException(BitFileManagerErrorKind.NotFound);

        var ancestors = new List<BitFileManagerItem>();
        // An id seen twice is a store whose folders go round in a circle, which ends the walk rather than looping on it.
        var seen = new HashSet<string>(StringComparer.Ordinal) { item.Id };
        var parentId = item.ParentId;
        while (parentId is not null && seen.Add(parentId))
        {
            var parent = await GetItemAsync(parentId, cancellationToken);
            if (parent is null) break;

            ancestors.Add(parent);
            parentId = parent.ParentId;
        }

        ancestors.Reverse();
        return ancestors;
    }

    /// <summary>
    /// The folders in a folder, which a folder tree lists. By default it keeps the folders of <see cref="ListAsync"/>; a
    /// provider that can list folders alone overrides it.
    /// </summary>
    public virtual async IAsyncEnumerable<BitFileManagerItem> ListFoldersAsync(string folderId, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await foreach (var item in ListAsync(folderId, cancellationToken))
        {
            if (item.IsFolder) yield return item;
        }
    }

    /// <summary>
    /// The items whose names match a search, in a folder and, for a <see cref="BitFileManagerSearch.Recursive"/> one, the
    /// folders inside it, the folder itself left out. Under <see cref="BitFileManagerCapabilities.Search"/>.
    /// </summary>
    public virtual IAsyncEnumerable<BitFileManagerItem> SearchAsync(string folderId, BitFileManagerSearch search, CancellationToken cancellationToken = default)
        => throw NotSupported(BitFileManagerCapabilities.Search);

    /// <summary>
    /// Creates a folder of the given name in a folder, and returns it. A name already taken fails with
    /// <see cref="BitFileManagerErrorKind.Conflict"/>. Under <see cref="BitFileManagerCapabilities.CreateFolder"/>.
    /// </summary>
    public virtual ValueTask<BitFileManagerItem> CreateFolderAsync(string parentId, string name, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerItem>(NotSupported(BitFileManagerCapabilities.CreateFolder));

    /// <summary>
    /// Renames an item, and returns it as it is afterwards, with the same id. Under
    /// <see cref="BitFileManagerCapabilities.Rename"/>.
    /// </summary>
    public virtual ValueTask<BitFileManagerItem> RenameAsync(string id, string name, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerItem>(NotSupported(BitFileManagerCapabilities.Rename));

    /// <summary>
    /// Deletes an item, a folder with everything in it. Under <see cref="BitFileManagerCapabilities.Delete"/>.
    /// </summary>
    public virtual ValueTask DeleteAsync(string id, CancellationToken cancellationToken = default)
        => ValueTask.FromException(NotSupported(BitFileManagerCapabilities.Delete));

    /// <summary>
    /// Moves an item into a folder, and returns it as it is afterwards. A folder cannot go into itself or a folder inside
    /// it (<see cref="BitFileManagerErrorKind.InvalidTarget"/>). Under <see cref="BitFileManagerCapabilities.Move"/>.
    /// </summary>
    /// <param name="id">The item to move.</param>
    /// <param name="folderId">The folder it goes into.</param>
    /// <param name="conflict">What to do when the folder already holds an item of that name.</param>
    /// <param name="existing">
    /// For a <see cref="BitFileManagerConflict.Replace"/>: the only item it may replace, as the user was shown it, any other
    /// one in the way being a conflict; or null to replace whichever is there. A provider checks it as it replaces, by the
    /// id and, where an id outlives what it names (a path), by whatever else tells the two apart.
    /// </param>
    /// <param name="cancellationToken">Cancels the move.</param>
    public virtual ValueTask<BitFileManagerItem> MoveAsync(string id, string folderId, BitFileManagerConflict conflict, BitFileManagerItem? existing = null, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerItem>(NotSupported(BitFileManagerCapabilities.Move));

    /// <summary>
    /// Copies an item into a folder, a folder with everything in it, and returns the copy. A folder cannot be copied into
    /// itself or a folder inside it (<see cref="BitFileManagerErrorKind.InvalidTarget"/>). Under
    /// <see cref="BitFileManagerCapabilities.Copy"/>.
    /// </summary>
    /// <param name="id">The item to copy.</param>
    /// <param name="folderId">The folder the copy goes into.</param>
    /// <param name="conflict">What to do when the folder already holds an item of that name.</param>
    /// <param name="existing">For a <see cref="BitFileManagerConflict.Replace"/>: the only item it may replace, as for <see cref="MoveAsync"/>.</param>
    /// <param name="cancellationToken">Cancels the copy.</param>
    public virtual ValueTask<BitFileManagerItem> CopyAsync(string id, string folderId, BitFileManagerConflict conflict, BitFileManagerItem? existing = null, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerItem>(NotSupported(BitFileManagerCapabilities.Copy));

    /// <summary>
    /// Stores a file the browser sends through the app, and returns it. Under <see cref="BitFileManagerCapabilities.Upload"/>.
    /// </summary>
    public virtual ValueTask<BitFileManagerItem> UploadAsync(BitFileManagerUpload upload, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerItem>(NotSupported(BitFileManagerCapabilities.Upload));

    /// <summary>
    /// Where the browser sends a file straight to the store, or null to have it sent through <see cref="UploadAsync"/>
    /// instead, which is the default. The <paramref name="upload"/> has no content. A target whose file never arrives - the
    /// upload was canceled, or failed - is never handed to <see cref="CompleteUploadAsync"/>, and a retry asks for a new one:
    /// what is left of it in the store is the provider's to expire.
    /// </summary>
    public virtual ValueTask<BitFileManagerUploadTarget?> GetUploadTargetAsync(BitFileManagerUpload upload, CancellationToken cancellationToken = default)
        => ValueTask.FromResult<BitFileManagerUploadTarget?>(null);

    /// <summary>
    /// The file the browser has sent to a target <see cref="GetUploadTargetAsync"/> gave, once it is there. The file manager
    /// does not cancel it: the store has the file already. When it fails, so does the upload, and what is in the store is the
    /// provider's to clean up.
    /// </summary>
    public virtual ValueTask<BitFileManagerItem> CompleteUploadAsync(BitFileManagerUploadTarget target, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerItem>(NotSupported(BitFileManagerCapabilities.Upload));

    /// <summary>
    /// A file's content, to download or preview. A folder has none (<see cref="BitFileManagerErrorKind.NotSupported"/>).
    /// Under <see cref="BitFileManagerCapabilities.Download"/>.
    /// </summary>
    public virtual ValueTask<BitFileManagerContent> OpenAsync(string id, CancellationToken cancellationToken = default)
        => ValueTask.FromException<BitFileManagerContent>(NotSupported(BitFileManagerCapabilities.Download));



    /// <summary>
    /// Raises <see cref="Changed"/>, and never throws what a handler does.
    /// </summary>
    protected void OnChanged(BitFileManagerChange change)
    {
        ArgumentNullException.ThrowIfNull(change);

        if (Changed is not { } changed) return;

        // One handler at a time: the event itself would stop at the first that throws, and throw to whoever made the change.
        foreach (var handler in Delegate.EnumerateInvocationList(changed))
        {
            if (TryRaise(handler, change)) continue;

            // What the handler shows may be half changed now, so it is told to list all of it again.
            TryRaise(handler, BitFileManagerChange.Reset());
        }
    }

    private static bool TryRaise(Action<BitFileManagerChange> handler, BitFileManagerChange change)
    {
        try
        {
            handler(change);
            return true;
        }
        catch (Exception exception)
        {
            Trace.TraceError($"A handler of {nameof(BitFileManagerProvider)}.{nameof(Changed)} failed: {exception}");
            return false;
        }
    }



    private NotSupportedException NotSupported(BitFileManagerCapabilities capability)
        => new($"{GetType().Name} does not support {capability}: override the method and declare {nameof(BitFileManagerCapabilities)}.{capability} in {nameof(Capabilities)}.");
}
