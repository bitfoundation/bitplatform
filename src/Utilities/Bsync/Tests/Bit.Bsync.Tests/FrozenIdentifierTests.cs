using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>
/// Guards the strings that existing data, peers and dashboards depend on while the library is renamed for bitplatform
/// (docs/bitplatform-port-plan.md, items A3 and N6). Types and namespaces may be renamed; these literals may not:
/// crypto context labels and format markers authenticate stored envelopes, storage and database names locate existing
/// replicas, the headers are the wire protocol, the tables are the stored schema, and the telemetry and diagnostic names
/// are what dashboards and suppressions match (decision Q3). The test counts each literal in the library sources, so a
/// rename that drops or adds one fails here. Change a count only when the literal is meant to occur once more or less,
/// never to rename it.
/// </summary>
[TestClass]
public sealed class FrozenIdentifierTests
{
    // Each entry is the literal as it is written in the C# or TypeScript source, and how often it occurs there.
    public static TestRows<string, int> Literals() => new()
    {
        // Crypto context labels and format markers (Bit.Bsync.Attachments).
        { "\"Bsync.blob-envelope/2\\0\"", 4 },
        { "\"Bsync.chunked/v2/capacity\"", 1 },
        { "\"Bsync.Encrypted.Generation.v2\"", 1 },
        { "\"Bsync.chunked/2/AES-256-GCM\"", 1 },
        { "\"Bsync encrypted blob cache v1\"", 1 },
        { "\"Bsync.EncryptedBlob/1\"", 1 },
        { "\"bsync-protected/1\"", 1 },
        { "\"bsync-protected/1:\"", 1 },
        { "\"bsync-protected/\"", 1 },
        { "\"Bsync.attachments/1/key\"", 1 },
        { "\"Bsync.attachments/1/id\"", 1 },

        // Stored keys.
        { "\"Bsync.ReadModel.Generation\"", 1 },
        { "\"bsync-rules:\"", 1 },
        { "\"attachments-encryption\"", 1 },

        // Wire protocol headers.
        { "\"Bsync-Protocol\"", 10 },
        { "\"Bsync-Schema\"", 9 },

        // Local database, file and browser storage names.
        // The SQL Server schema default, also on the connection-factory overloads and storage factories.
        { "\"bsync\"", 10 },
        { "$\"bsync-blobs-{", 1 },
        { "\"encrypted-\"", 1 },
        { "$\"bsync-{account}\"", 2 },
        { "$\"bsync-{account}-{collection}\"", 1 },
        { "$\"bsync~{account.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)}~{account}~{collection}\"", 1 },
        { "$\"bsync-{Safe(account)}-{Safe(collection)}.db\"", 1 },
        { "`bsync-blobs-${name}`", 2 },
        { "`bsync-peers-${name}`", 1 },
        { "\"bsync:strict\"", 2 },
        { "\"Bsync:\"", 2 },
        { "\"Bsync:quota:", 1 },
        { "'bsync-cache/'", 1 },
        { "'bsync-account/'", 1 },
        { "\"BsyncStoreError\"", 3 },

        // Server and local table names. O8: the SQLite store's statements are shared with the Bsqlite store (one copy each),
        // which adds its replica-deletion, batched-read and paged-rebuild statements and names the tables in its docs (the
        // orchestration statements, shared the same way, lost a duplicate version read).
        { "bs_meta", 34 },
        { "bs_feeds", 37 },
        { "bs_documents", 36 },
        { "bs_receipts", 25 },
        { "bs_document_access", 31 },
        { "bs_head_samples", 11 },
        { "bs_records", 50 },
        { "bs_index", 11 },
        { "bs_orchestration_schema", 7 },
        { "bs_orchestration_records", 7 },

        // O19: the BlazeDb store's tables (BlazeDb table names, which its files store) and its database names.
        { "bsync_records", 4 },
        { "bsync_index", 4 },
        { "bsync_meta", 4 },
        { "bsync_orchestration", 4 },
        { "\"bsync-blazedb-\"", 1 },
        { "\"bsync-key.blz\"", 1 },
        { "\"bsync-rekey.blz\"", 1 },
        { "\"bsync-staged-\"", 1 },

        // Telemetry, logger and diagnostic names (decision Q3).
        { "\"Bsync\"", 7 }, // the telemetry source, and the generator's diagnostic category once per diagnostic
        { "\"Bsync.Server\"", 5 },
        { "\"Bsync.WorkflowWorkers\"", 1 },
        { "\"Bsync.Workflows\"", 1 },
        { "\"Bsync.SyncSession\"", 1 },
        { "\"BSYNC00", 6 },
    };

    [TestMethod(DisplayName = "A persisted, wire or telemetry identifier keeps its exact spelling")]
    [DynamicData(nameof(Literals))]
    public void KeepsItsSpelling(string literal, int expected)
    {
        var actual = LibrarySources().Sum(source => Count(source.Text, literal));
        Assert.IsTrue(
            actual == expected,
            $"{literal} occurs {actual} times in the library sources, expected {expected}. These strings are stored data, " +
            "wire protocol or telemetry names and must survive renames unchanged (docs/bitplatform-port-plan.md, N6).");
    }

    [TestMethod(DisplayName = "The library sources are found")]
    public void FindsTheSources() => Assert.IsTrue(LibrarySources().Count > 100, "The library sources were not found.");

    private static int Count(string text, string literal)
    {
        var count = 0;
        for (var index = text.IndexOf(literal, StringComparison.Ordinal); index >= 0; index = text.IndexOf(literal, index + literal.Length, StringComparison.Ordinal))
        {
            count++;
        }

        return count;
    }

    private static IReadOnlyList<(string Path, string Text)> LibrarySources()
    {
        // The library packages are every source below the solution folder except tests, samples, demos, tools and build
        // output. The browser modules are TypeScript sources (Scripts/*.ts); the JavaScript in wwwroot is generated
        // (minified in Release) and is not scanned.
        string[] excluded = ["bin", "obj", "node_modules", "wwwroot", "Tests", "Samples", "Demo", "Tools", "docs"];
        var root = SolutionDirectory();
        return Directory.EnumerateFiles(root, "*.*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".cs", StringComparison.Ordinal) || path.EndsWith(".ts", StringComparison.Ordinal))
            .Where(path => !Path.GetRelativePath(root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(excluded.Contains))
            .Select(path => (path, File.ReadAllText(path)))
            .ToList();
    }

    private static string SolutionDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "Bsync.slnx")) || File.Exists(Path.Combine(directory.FullName, "Bit.Bsync.slnx")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("The solution directory was not found.");
    }
}
