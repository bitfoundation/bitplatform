using Microsoft.Data.SqlClient;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.SqlServer;

/// <summary>This drill uses a disposable backup on the test process's filesystem, shared by local-user LocalDB.</summary>
public sealed class LocalDbRestoreConditionAttribute : ConditionBaseAttribute
{
    public LocalDbRestoreConditionAttribute() : base(ConditionMode.Include) => IgnoreMessage = Reason();

    public override bool IsConditionMet => Reason() is null;

    public override string GroupName => "LocalDbRestoreCondition";

    private static string? Reason()
    {
        var configured = Environment.GetEnvironmentVariable("BSYNC_SQLSERVER");
        if (!OperatingSystem.IsWindows() || string.IsNullOrEmpty(configured)
            || !new SqlConnectionStringBuilder(configured).DataSource.StartsWith("(localdb)\\", StringComparison.OrdinalIgnoreCase))
            return "The physical backup/restore drill requires Windows LocalDB sharing the test user's temporary directory; remote/container restore qualification is separate.";

        return null;
    }
}
