using System.Reflection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests;

/// <summary>ADR-012: Bsync (core, client and HTTP transport) carries no UI framework, so native hosts without Blazor can use it.</summary>
[TestClass]
public sealed class PackageDependencyTests
{
    [TestMethod(DisplayName = "Bsync references neither ASP.NET Core, Blazor nor JS interop")]
    public void CoreIsUiIndependent()
    {
        var references = Assembly.Load("Bit.Bsync").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.DoesNotContain(r => r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal) || r.StartsWith("Microsoft.JSInterop", StringComparison.Ordinal), references);
        Assert.DoesNotContain(r => r is "Microsoft.Data.SqlClient" or "Npgsql" || r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal), references);
        Assert.DoesNotContain(r => r.StartsWith("AWSSDK", StringComparison.Ordinal), references);
    }

    [TestMethod(DisplayName = "F1: the blob routes depend on no object-storage SDK (S3 is an application recipe)")]
    public void ObjectStorageIsOptional()
    {
        var routes = Assembly.Load("Bit.Bsync.Server.AspNetCore").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.DoesNotContain(r => r.StartsWith("AWSSDK", StringComparison.Ordinal), routes);
    }

    [TestMethod(DisplayName = "ADR-016: the SQLite store leaves the native library (plain or SQLCipher) to the application")]
    public void SqliteStoreCarriesNoNativeBundle()
    {
        var references = Assembly.Load("Bit.Bsync.Storage.Sqlite").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.Contains("Microsoft.Data.Sqlite", references);
        Assert.DoesNotContain(r => r.StartsWith("SQLitePCLRaw.batteries", StringComparison.Ordinal), references);
    }

    [TestMethod(DisplayName = "The SQLite store forces no attachments: a native app takes Bit.Bsync.Attachments only when it keeps files")]
    public void SqliteStoreLeavesAttachmentsOptional()
    {
        var references = Assembly.Load("Bit.Bsync.Storage.Sqlite").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.DoesNotContain("Bit.Bsync.Attachments", references);
    }

    [TestMethod(DisplayName = "Bit.Bsync.Blazor is storage independent: no replica store and no attachments, so it composes with any storage")]
    public void BlazorCarriesNoStorage()
    {
        var references = Assembly.Load("Bit.Bsync.Blazor").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.DoesNotContain(r => r.StartsWith("Bit.Bsync.Storage.", StringComparison.Ordinal)
            || r is "Bit.Bsync.Attachments" or "Bit.Bsync.Offline" or "Bit.BlazeDb" or "Bit.Bsqlite" or "Microsoft.Data.Sqlite", references);
    }

    [TestMethod(DisplayName = "Bit.Bsync.Storage.IndexedDb forces no attachments: the browser's attachment storage is in Bit.Bsync.Attachments.Browser")]
    public void IndexedDbStoreLeavesAttachmentsOptional()
    {
        var references = Assembly.Load("Bit.Bsync.Storage.IndexedDb").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.DoesNotContain("Bit.Bsync.Attachments", references);
    }

    [TestMethod(DisplayName = "Bit.Bsync.Offline forces no attachments: workflows, read models and background work run without Bit.Bsync.Attachments")]
    public void OfflineLeavesAttachmentsOptional()
    {
        var references = Assembly.Load("Bit.Bsync.Offline").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.Contains("Bit.Bsync", references);
        Assert.DoesNotContain("Bit.Bsync.Attachments", references);
    }

    [TestMethod(DisplayName = "Bit.Bsync.Server.AspNetCore forces no attachments: the blob wire contracts it serves are in Bit.Bsync")]
    public void AspNetCoreServerLeavesAttachmentsOptional()
    {
        var references = Assembly.Load("Bit.Bsync.Server.AspNetCore").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.DoesNotContain("Bit.Bsync.Attachments", references);
    }

    [TestMethod(DisplayName = "The blob wire contracts live in Bit.Bsync and Bit.Bsync.Attachments forwards them, so older builds still bind")]
    public void BlobWireContractsAreForwardedToCore()
    {
        Type[] moved = [typeof(BsyncBlobCodes), typeof(IBsyncMultipartUploadProtocol), typeof(BsyncMultipartUploadSession),
            typeof(BsyncMultipartPartTicket), typeof(BsyncMultipartPartReceipt)];
        var forwarded = typeof(BsyncAttachments).Assembly.GetForwardedTypes();

        foreach (var type in moved)
        {
            Assert.AreEqual("Bit.Bsync", type.Assembly.GetName().Name, type.Name);
            Assert.Contains(type, forwarded);
        }
    }

    [TestMethod(DisplayName = "Offline diagnostics spell blob repair, transfer and package readiness states exactly as the Bit.Bsync.Attachments enums do")]
    public void OfflineDiagnosticStateNamesMatchAttachmentEnums()
    {
        static void Same<TEnum>(string[] names) where TEnum : struct, Enum
        {
            CollectionAssert.AreEqual(Enum.GetNames<TEnum>(), names, typeof(TEnum).Name);
            CollectionAssert.AreEqual(Enumerable.Range(0, names.Length).ToArray(), Enum.GetValues<TEnum>().Select(v => Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray(), typeof(TEnum).Name);
        }

        Same<BsyncBlobRepairState>(BsyncOfflineDiagnosticExport.RepairStateNames);
        Same<BsyncBlobTransferState>(BsyncOfflineDiagnosticExport.TransferStateNames);
        Same<BsyncOfflinePackageReadiness>(BsyncOfflineDiagnosticExport.PackageReadinessNames);
    }

    [TestMethod(DisplayName = "Offline diagnostics validate chunk journal keys exactly as the chunked encrypted cache does")]
    public void OfflineDiagnosticChunkKeysMatchTheChunkedCache()
    {
        var export = typeof(BsyncOfflineDiagnosticExport).GetMethod("ChunkGeneration", BindingFlags.NonPublic | BindingFlags.Static)!;
        var generation = new string('0', 31) + "a";
        var hash = new string('b', 63) + "1";
        string[] keys =
        [
            "encrypted-chunk/v2/" + generation + "/" + hash,
            "encrypted-chunk/v2/" + generation + "/" + hash.ToUpperInvariant(),
            "encrypted-chunk/v2/" + generation.ToUpperInvariant() + "/" + hash,
            "encrypted-chunk/v2/" + generation + "-" + hash,
            "encrypted-chunk/v2/" + generation + "/" + hash + "0",
            "encrypted-chunk/v2/" + generation + "/" + hash[1..],
            "encrypted-chunk/v2/" + generation + "/" + hash[1..] + "g",
            "encrypted-chunk/v2/" + "0123456789abcdefghij0123456789ab" + "/" + hash,
            "encrypted-chunk/v1/" + generation + "/" + hash,
            "",
        ];
        foreach (var key in keys)
        {
            string? expected;
            try { expected = BsyncChunkedEncryptedBlobCache.InventoryGeneration(key); }
            catch (Exception error) when (error is InvalidDataException or ArgumentException) { expected = null; }
            string? actual;
            try { actual = (string)export.Invoke(null, [key])!; }
            catch (TargetInvocationException error) when (error.InnerException is InvalidDataException or ArgumentException) { actual = null; }
            Assert.AreEqual(expected, actual, key);
        }
        Assert.AreEqual(generation, (string)export.Invoke(null, [keys[0]])!);
    }

    [TestMethod(DisplayName = "O8: the Bsqlite store runs on Bit.Bsqlite alone: no native bundle, no Microsoft.Data.Sqlite, no SQLite store")]
    public void BsqliteStoreCarriesNoNativeBundle()
    {
        var references = Assembly.Load("Bit.Bsync.Storage.Bsqlite").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.Contains("Bit.Bsqlite", references);
        Assert.DoesNotContain(r => r.StartsWith("SQLitePCLRaw", StringComparison.Ordinal)
            || r is "Microsoft.Data.Sqlite" or "Bit.Bsync.Storage.Sqlite" or "Microsoft.JSInterop", references);
    }

    [TestMethod(DisplayName = "O19: the BlazeDb store runs on Bit.BlazeDb alone: no SQLite, no other store, no JS interop of its own")]
    public void BlazeDbStoreCarriesOnlyBlazeDb()
    {
        var references = Assembly.Load("Bit.Bsync.Storage.BlazeDb").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.Contains("Bit.BlazeDb", references);
        Assert.DoesNotContain(r => r.StartsWith("SQLitePCLRaw", StringComparison.Ordinal) || r.StartsWith("Bit.BlazeDb.Generators", StringComparison.Ordinal)
            || r is "Microsoft.Data.Sqlite" or "Bit.Bsqlite" or "Bit.Bsync.Blazor" or "Bit.Bsync.Storage.IndexedDb" or "Bit.Bsync.Storage.Sqlite" or "Microsoft.JSInterop", references);
    }

    [TestMethod(DisplayName = "ADR-014: the SQL Server authority depends on Microsoft.Data.SqlClient only, not on EF Core, ASP.NET Core or another provider")]
    public void SqlServerProviderIsMinimal()
    {
        var references = Assembly.Load("Bit.Bsync.Server.SqlServer").GetReferencedAssemblies().Select(r => r.Name!).ToList();

        Assert.Contains("Microsoft.Data.SqlClient", references);
        Assert.DoesNotContain(r => r.StartsWith("Microsoft.EntityFrameworkCore", StringComparison.Ordinal)
            || r.StartsWith("Microsoft.AspNetCore", StringComparison.Ordinal)
            || r is "Npgsql" or "Bit.Bsync.Server.PostgreSql", references);
    }
}
