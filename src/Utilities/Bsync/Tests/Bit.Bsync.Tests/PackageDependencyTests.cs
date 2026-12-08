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
            || r is "Microsoft.Data.Sqlite" or "Bit.Bsqlite" or "Bit.Bsync.Blazor" or "Bit.Bsync.Storage.Sqlite" or "Microsoft.JSInterop", references);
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
