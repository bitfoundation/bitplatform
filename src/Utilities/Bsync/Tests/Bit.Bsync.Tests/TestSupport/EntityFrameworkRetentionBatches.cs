using System.Data.Common;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.TestSupport;

/// <summary>
/// P4 P5 on the EF Core authority, for every provider: retention deletes in statements of at most 1,000 rows (SQL Server
/// would escalate a larger one to a table lock) and still removes everything.
/// </summary>
public static partial class EntityFrameworkRetentionBatches
{
    private const int Count = 2_500;

    /// <param name="create">Creates a context on the test's database, with the given interceptors.</param>
    public static async Task VerifyAsync(Func<IInterceptor[], BsyncTablesDb> create)
    {
        var deletes = new DeleteCounter();
        await using var authority = await BsyncEntityFrameworkSyncAuthority<Note, BsyncTablesDb>.CreateAsync(new BsyncEntityFrameworkSyncAuthorityOptions<Note, BsyncTablesDb>
        {
            CreateContext = () => create([deletes]),
            DocumentType = NoteJsonContext.Default.Note,
            Collection = "notes",
            Readers = static note => note.Body.Split(',', StringSplitOptions.RemoveEmptyEntries),
            PrincipalKey = static caller => caller.Principal.FindFirst(ClaimTypes.Name)?.Value,
        });
        var alice = new BsyncCallContext(new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "alice")], "test")), "team");
        foreach (var deleted in new[] { false, true })
        {
            for (var start = 0; start < Count; start += 1000)
            {
                var operations = Enumerable.Range(start, Math.Min(1000, Count - start))
                    .Select(i => new BsyncPushOperation<Note>($"{(deleted ? "d" : "c")}{i}", $"n{i}", deleted ? i + 1 : null, new Note { Id = $"n{i}", Body = "alice,bob", Deleted = deleted, UpdatedAt = new BsyncHlcTimestamp(BsyncSystemPhysicalClock.Instance.NowMilliseconds(), 0, "n") }))
                    .ToList();
                AssertEx.All((await authority.PushAsync(alice, new BsyncPushRequest<Note>(operations))).Outcomes, o => Assert.AreEqual(BsyncPushOutcomeKind.Accepted, o.Kind));
            }
        }

        var midnight = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        await using (var db = create([]))
        {
            var feed = await db.Set<BsyncFeedRow>().Select(f => f.FeedId).SingleAsync();
            db.AddRange(Enumerable.Range(1, Count).Select(n => new BsyncHeadSampleRow { FeedId = feed, RecordedAt = midnight.AddSeconds(n).ToUnixTimeMilliseconds(), Version = n }));
            await db.SaveChangesAsync();
        }

        deletes.Rows.Clear();
        Assert.AreEqual(Count, await authority.PurgeTombstonesAsync(alice.Scope, 2 * Count));
        Assert.AreEqual(Count, await authority.PurgeReceiptsAsync(alice.Scope, Count));
        Assert.AreEqual(Count, await authority.PurgeReceiptsOlderThanAsync(DateTimeOffset.UtcNow.AddMinutes(5)));
        await authority.PruneHeadSamplesAsync(midnight.AddDays(1));

        foreach (var (table, removed) in new[] { ("bs_documents", Count), ("bs_document_access", 2 * Count), ("bs_receipts", 2 * Count), ("bs_head_samples", Count - 1) })
        {
            var statements = deletes.Rows.Where(d => d.Table == table).Select(d => d.Rows).ToList();
            Assert.AreEqual(removed, statements.Sum(), table);
            Assert.IsLessThanOrEqualTo(1000, statements.Max(), table);
        }

        // The access rows are compacted once, after every tombstone batch, not again with each of them.
        Assert.IsLessThan(
            deletes.Rows.FindIndex(d => d.Table == "bs_document_access"),
            deletes.Rows.FindLastIndex(d => d.Table == "bs_documents"));

        await using (var db = create([]))
        {
            Assert.AreEqual(0, await db.Set<BsyncDocumentRow>().CountAsync() + await db.Set<BsyncDocumentAccessRow>().CountAsync() + await db.Set<BsyncReceiptRow>().CountAsync());
            Assert.AreEqual(1, await db.Set<BsyncHeadSampleRow>().CountAsync());
        }

        Assert.AreEqual(2 * Count, (await authority.PullAsync(alice, new BsyncPullRequest(BsyncCheckpoint.Start, 10))).RetentionHorizon);
    }

    /// <summary>Records the table and row count of every DELETE statement.</summary>
    private sealed partial class DeleteCounter : DbCommandInterceptor
    {
        public List<(string Table, int Rows)> Rows { get; } = [];

        public override ValueTask<int> NonQueryExecutedAsync(DbCommand command, CommandExecutedEventData eventData, int result, CancellationToken cancellationToken = default)
        {
            if (Delete().IsMatch(command.CommandText))
            {
                lock (Rows)
                {
                    Rows.Add((Table().Match(command.CommandText).Value, result));
                }
            }

            return ValueTask.FromResult(result);
        }

        // EF Core 11 sends "SET NOCOUNT OFF;" before the statement on SQL Server.
        [GeneratedRegex(@"^\s*(SET\s+NOCOUNT\s+OFF\s*;\s*)?DELETE\b", RegexOptions.IgnoreCase)]
        private static partial Regex Delete();

        [GeneratedRegex("bs_[a-z_]+")]
        private static partial Regex Table();
    }
}
