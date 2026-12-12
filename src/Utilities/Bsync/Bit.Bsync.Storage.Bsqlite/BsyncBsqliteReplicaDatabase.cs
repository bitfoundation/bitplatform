using Bit.Bsqlite;
using Microsoft.Extensions.DependencyInjection;

namespace Bit.Bsync;

/// <summary>
/// The Bsqlite database the replicas of <see cref="BitBsyncStorageBsqlite.UseBsqlite"/> live in, opened in a service scope
/// of Bsync's own: Bsync's collections live as long as the application, while a <see cref="BsqliteDatabase"/> is scoped. So
/// Bsync has a session of its own on the application's database (a worker of its own in the browser, a connection of its
/// own in Blazor Hybrid), the way a second tab or window has, and closes it whenever no replica is open, so the
/// application can delete or restore the database once Bsync's sessions are stopped.
/// </summary>
internal sealed class BsyncBsqliteReplicaDatabase(IServiceProvider services, string? databaseName) : IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private AsyncServiceScope? _scope;
    private BsqliteDatabase? _database;
    private int _open;

    /// <summary>The open connection, opening the database if needed.</summary>
    public async ValueTask<BsqliteConnection> ConnectionAsync(CancellationToken cancellationToken)
    {
        var database = _database ?? await ResolveAsync(cancellationToken).ConfigureAwait(false);
        return (await database.OpenAsync(cancellationToken).ConfigureAwait(false)).Connection;
    }

    /// <summary>Opens a replica's store, counting it as open until it is disposed.</summary>
    public async Task<BsyncBsqliteLocalStore<TDocument>> OpenStoreAsync<TDocument>(
        string account,
        BsyncCollection<TDocument> collection,
        CancellationToken cancellationToken)
        where TDocument : class, IBsyncEntity
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        _open++;
        _gate.Release();
        try
        {
            var store = await BsyncBsqliteLocalStore<TDocument>.OpenAsync(
                new BsyncBsqliteLocalStoreOptions { Connection = ConnectionAsync, Collection = collection.Name, Account = account },
                collection.DocumentType,
                collection.Indexes,
                cancellationToken).ConfigureAwait(false);
            store.Released = ReleaseAsync;
            return store;
        }
        catch
        {
            await ReleaseAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>Deletes an account's replica of a collection: its rows, not the database.</summary>
    public async Task DeleteReplicaAsync(string account, string collection, CancellationToken cancellationToken)
    {
        var database = _database ?? await ResolveAsync(cancellationToken).ConfigureAwait(false);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var connection = (await database.OpenAsync(cancellationToken).ConfigureAwait(false)).Connection;
            await BsyncBsqliteConnections.DeleteScopeAsync(connection, BsyncBsqliteConnections.Scope(account, collection), cancellationToken).ConfigureAwait(false);
            await CloseIfIdleAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async ValueTask ReleaseAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            _open--;
            await CloseIfIdleAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task CloseIfIdleAsync()
    {
        if (_open == 0 && _database is { IsOpen: true } database)
        {
            await database.CloseAsync().ConfigureAwait(false);
        }
    }

    private async ValueTask<BsqliteDatabase> ResolveAsync(CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_database is { } resolved)
            {
                return resolved;
            }

            var scope = services.CreateAsyncScope();
            try
            {
                var provider = scope.ServiceProvider;
                if (provider.GetService<IBsqliteSessionFactory>() is null)
                {
                    throw new InvalidOperationException(
                        "UseBsqlite keeps the replicas in a Bit.Bsqlite database: register Bit.Bsqlite with AddBitBsqliteServices(sqlite => sqlite... .AddDatabase(\"app.db\")) as well.");
                }

                var database = databaseName is not null
                    ? provider.GetKeyedService<BsqliteDatabase>(databaseName)
                        ?? throw new InvalidOperationException($"UseBsqlite names the database '{databaseName}', which AddBitBsqliteServices does not add: call AddDatabase(\"{databaseName}\").")
                    : provider.GetServices<BsqliteDatabase>().ToList() switch
                    {
                        [var one] => one,
                        [] => throw new InvalidOperationException("UseBsqlite needs a database: call AddDatabase(\"app.db\") in AddBitBsqliteServices."),
                        _ => throw new InvalidOperationException("AddBitBsqliteServices adds several databases: name the one Bsync's replicas live in, UseBsqlite(\"app.db\")."),
                    };
                _scope = scope;
                _database = database;
                return database;
            }
            catch
            {
                await scope.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_scope is { } scope)
        {
            _scope = null;
            _database = null;
            await scope.DisposeAsync().ConfigureAwait(false);
        }
    }
}
