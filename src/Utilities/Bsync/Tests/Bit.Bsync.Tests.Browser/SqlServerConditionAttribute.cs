using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>Skipped unless <c>BSYNC_SQLSERVER</c> names a SQL Server where the user may create databases.</summary>
public sealed class SqlServerConditionAttribute : ConditionBaseAttribute
{
    public SqlServerConditionAttribute() : base(ConditionMode.Include) => IgnoreMessage = Reason();

    public override bool IsConditionMet => Reason() is null;

    public override string GroupName => "SqlServerCondition";

    private static string? Reason()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BSYNC_SQLSERVER")))
        {
            return "Set BSYNC_SQLSERVER to run the tasks sample in browsers.";
        }

        return null;
    }
}
