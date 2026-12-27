using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Bit.Bsync;

/// <summary>
/// Feeds on the application's own EF Core <see cref="DbContext"/> (O1, O2): <see cref="AddBitBsync"/> adds the Bsync tables to
/// its model, so its migrations create and upgrade them, and <see cref="UseEntityFrameworkCore"/> keeps every collection's
/// feeds there through <see cref="BsyncEntityFrameworkSyncAuthority{TDocument, TContext}"/>, on any relational provider.
/// </summary>
public static class BitBsyncServerEntityFrameworkCore
{
    // Ids, scopes, collections and principal keys are Bsync ids (BsyncIds.MaxLength UTF-16 code units).
    private const int IdLength = BsyncIds.MaxLength;

    // The *_key columns hold an id's UTF-16BE bytes (at most 512): binary comparison is ordinal on every provider, so a
    // case-insensitive or space-padding collation never makes two collections, scopes, documents, operations or principals
    // one (I07).
    // Every lookup and every unique key uses them; the text columns are kept for people reading the tables. The widest
    // index, (feed_id, id_key, principal_key), is 1028 bytes: within SQL Server's 1700 for a nonclustered index.
    private static readonly ValueConverter<string, byte[]> HexBytes = new(hex => Convert.FromHexString(hex), bytes => Convert.ToHexString(bytes));

    /// <summary>
    /// Adds the tables of <see cref="BsyncEntityFrameworkSyncAuthority{TDocument, TContext}"/> to the model (call it in
    /// <c>OnModelCreating</c>): <c>bs_feeds</c>, <c>bs_documents</c>, <c>bs_receipts</c>, <c>bs_document_access</c>,
    /// <c>bs_head_samples</c> and <c>bs_meta</c>. Create them with the application's migrations
    /// (<c>dotnet ef migrations add</c>, then <c>Database.MigrateAsync</c>); the authority never creates or changes tables.
    /// Rename or move them afterwards with the usual <c>modelBuilder.Entity&lt;BsyncFeedRow&gt;().ToTable(…)</c> calls.
    /// Every collection shares the tables. Collections, scopes, document ids, operation ids and principal keys are matched
    /// by their binary <c>collection_key</c>, <c>scope_key</c>, <c>id_key</c>, <c>operation_key</c> and <c>principal_key</c>
    /// columns, ordinally whatever the database's collation; the text columns beside them are for reading only. Do not combine them with the PostgreSQL or SQL Server authority's own tables in
    /// one schema: those use the same names with another layout.
    /// </summary>
    public static ModelBuilder AddBitBsync(this ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.Entity<BsyncFeedRow>(feed =>
        {
            feed.ToTable("bs_feeds");
            feed.HasKey(f => f.FeedId);
            feed.Property(f => f.FeedId).HasColumnName("feed_id").ValueGeneratedOnAdd();
            feed.Property(f => f.Collection).HasColumnName("collection").HasMaxLength(IdLength).IsRequired();
            feed.Property(f => f.CollectionKey).HasColumnName("collection_key").HasConversion(HexBytes).HasMaxLength(IdLength * 2).IsRequired();
            feed.Property(f => f.Scope).HasColumnName("scope").HasMaxLength(IdLength).IsRequired();
            feed.Property(f => f.ScopeKey).HasColumnName("scope_key").HasConversion(HexBytes).HasMaxLength(IdLength * 2).IsRequired();
            feed.Property(f => f.Sequence).HasColumnName("sequence");
            feed.Property(f => f.PurgedThrough).HasColumnName("purged_through");
            feed.HasIndex(f => new { f.CollectionKey, f.ScopeKey }).IsUnique().HasDatabaseName("bs_feeds_scope");
        });

        modelBuilder.Entity<BsyncDocumentRow>(document =>
        {
            document.ToTable("bs_documents");
            // Keyed by id_key, not id: a text column compares by the database's collation, which may ignore case or
            // trailing spaces, while ids are ordinal (protocol §2.2). The key also pages ListAsync in ordinal id order.
            document.HasKey(d => new { d.FeedId, d.IdKey });
            document.Property(d => d.FeedId).HasColumnName("feed_id").ValueGeneratedNever();
            document.Property(d => d.Id).HasColumnName("id").HasMaxLength(IdLength).IsRequired();
            document.Property(d => d.IdKey).HasColumnName("id_key").HasConversion(HexBytes).HasMaxLength(IdLength * 2).IsRequired();
            document.Property(d => d.Version).HasColumnName("version");
            document.Property(d => d.Deleted).HasColumnName("deleted");
            document.Property(d => d.Document).HasColumnName("document").IsRequired();
            document.HasIndex(d => new { d.FeedId, d.Version }).IsUnique().HasDatabaseName("bs_documents_feed");
        });

        modelBuilder.Entity<BsyncReceiptRow>(receipt =>
        {
            receipt.ToTable("bs_receipts");
            // Keyed by operation_key, not operation_id, for the reason documents are keyed by id_key.
            receipt.HasKey(r => new { r.FeedId, r.OperationKey });
            receipt.Property(r => r.FeedId).HasColumnName("feed_id").ValueGeneratedNever();
            receipt.Property(r => r.OperationId).HasColumnName("operation_id").HasMaxLength(IdLength).IsRequired();
            receipt.Property(r => r.OperationKey).HasColumnName("operation_key").HasConversion(HexBytes).HasMaxLength(IdLength * 2).IsRequired();
            receipt.Property(r => r.Fingerprint).HasColumnName("fingerprint").HasMaxLength(64).IsRequired();
            receipt.Property(r => r.Kind).HasColumnName("kind");
            receipt.Property(r => r.Version).HasColumnName("version");
            receipt.Property(r => r.ErrorCode).HasColumnName("error_code").HasMaxLength(IdLength);
            receipt.Property(r => r.Message).HasColumnName("message");
            receipt.Property(r => r.Document).HasColumnName("document");
            receipt.Property(r => r.Arguments).HasColumnName("arguments");
            receipt.Property(r => r.CreatedAt).HasColumnName("created_at");
            receipt.HasIndex(r => new { r.FeedId, r.CreatedAt }).HasDatabaseName("bs_receipts_age");
        });

        modelBuilder.Entity<BsyncDocumentAccessRow>(access =>
        {
            access.ToTable("bs_document_access");
            access.HasKey(a => new { a.FeedId, a.PrincipalKey, a.Version });
            access.Property(a => a.FeedId).HasColumnName("feed_id").ValueGeneratedNever();
            access.Property(a => a.PrincipalKey).HasColumnName("principal_key").HasConversion(HexBytes).HasMaxLength(IdLength * 2).IsRequired();
            access.Property(a => a.Principal).HasColumnName("principal").HasMaxLength(IdLength).IsRequired();
            access.Property(a => a.Version).HasColumnName("version").ValueGeneratedNever();
            access.Property(a => a.IdKey).HasColumnName("id_key").HasConversion(HexBytes).HasMaxLength(IdLength * 2).IsRequired();
            access.Property(a => a.Id).HasColumnName("id").HasMaxLength(IdLength).IsRequired();
            access.Property(a => a.Granted).HasColumnName("granted");
            access.HasIndex(a => new { a.FeedId, a.IdKey, a.PrincipalKey }).IsUnique().HasDatabaseName("bs_document_access_document");
        });

        modelBuilder.Entity<BsyncHeadSampleRow>(sample =>
        {
            sample.ToTable("bs_head_samples");
            sample.HasKey(h => new { h.FeedId, h.RecordedAt });
            sample.Property(h => h.FeedId).HasColumnName("feed_id").ValueGeneratedNever();
            sample.Property(h => h.RecordedAt).HasColumnName("recorded_at").ValueGeneratedNever();
            sample.Property(h => h.Version).HasColumnName("version");
        });

        modelBuilder.Entity<BsyncMetaRow>(meta =>
        {
            meta.ToTable("bs_meta");
            meta.HasKey(m => m.Key);
            meta.Property(m => m.Key).HasColumnName("key").HasMaxLength(128);
            meta.Property(m => m.Value).HasColumnName("value").HasMaxLength(512).IsRequired();
        });

        return modelBuilder;
    }

    /// <summary>
    /// Keeps every collection's feeds in the tables <see cref="AddBitBsync"/> added to <typeparamref name="TContext"/>'s
    /// model, on whatever relational provider it uses. <paramref name="createContext"/> returns the function that creates a
    /// context; by default it is <c>IDbContextFactory&lt;TContext&gt;.CreateDbContext</c> from the container (register it
    /// with <c>AddDbContextFactory</c> or <c>AddPooledDbContextFactory</c>). <paramref name="configure"/> may adjust each
    /// collection's <see cref="BsyncEntityFrameworkSyncAuthorityOptions{TDocument, TContext}"/>, for example limits: it
    /// receives that record and returns the changed copy (<c>options with { … }</c>).
    /// The tables must exist (apply the application's migrations first); nothing is created at startup.
    /// </summary>
    public static BsyncServerBuilder UseEntityFrameworkCore<TContext>(
        this BsyncServerBuilder builder,
        Func<IServiceProvider, Func<TContext>>? createContext = null,
        Func<object, object>? configure = null)
        where TContext : DbContext
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.UseStorage(new Storage<TContext>(createContext ?? FromFactory<TContext>, configure));
    }

    private static Func<TContext> FromFactory<TContext>(IServiceProvider services)
        where TContext : DbContext
    {
        var factory = services.GetService<IDbContextFactory<TContext>>()
            ?? throw new InvalidOperationException(
                $"UseEntityFrameworkCore<{typeof(TContext).Name}> needs IDbContextFactory<{typeof(TContext).Name}>: register it with AddDbContextFactory or AddPooledDbContextFactory, or pass createContext.");
        return factory.CreateDbContext;
    }

    private sealed class Storage<TContext>(Func<IServiceProvider, Func<TContext>> createContext, Func<object, object>? configure) : IBsyncServerStorage
        where TContext : DbContext
    {
        public async Task<IBsyncAuthority<TDocument>> CreateAuthorityAsync<TDocument>(IServiceProvider services, BsyncServerCollection<TDocument> collection, CancellationToken cancellationToken)
            where TDocument : class, IBsyncEntity
        {
            var options = new BsyncEntityFrameworkSyncAuthorityOptions<TDocument, TContext>
            {
                CreateContext = createContext(services),
                DocumentType = collection.DocumentType,
                Collection = collection.Name,
                CanRead = collection.CanRead,
                CanWrite = collection.CanWrite,
                Validator = collection.Validator,
                ScopeFingerprint = collection.ScopeFingerprint,
                Readers = collection.Readers,
                PrincipalKey = collection.PrincipalKey,
                Rules = collection.Rules,
                CanChangeReaders = collection.CanChangeReaders,
                WriteHandler = collection.WriteHandler,
                CommitRelay = services.GetService<IBsyncCommitRelay>(),
                Logger = services.GetService<ILoggerFactory>()?.CreateLogger<BsyncEntityFrameworkSyncAuthority<TDocument, TContext>>(),
            };
            return await BsyncEntityFrameworkSyncAuthority<TDocument, TContext>.CreateAsync(
                configure?.Invoke(options) as BsyncEntityFrameworkSyncAuthorityOptions<TDocument, TContext> ?? options,
                cancellationToken).ConfigureAwait(false);
        }
    }
}
