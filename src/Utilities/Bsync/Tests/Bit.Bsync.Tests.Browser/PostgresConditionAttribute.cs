using Microsoft.VisualStudio.TestTools.UnitTesting;
using Npgsql;

namespace Bit.Bsync.Tests.Browser;

/// <summary>Skipped unless <c>BSYNC_POSTGRES</c> names a PostgreSQL server where the user may create databases.</summary>
public sealed class PostgresConditionAttribute : ConditionBaseAttribute
{
    public PostgresConditionAttribute() : base(ConditionMode.Include) => IgnoreMessage = Reason();

    public override bool IsConditionMet => Reason() is null;

    public override string GroupName => "PostgresCondition";

    private static string? Reason()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable("BSYNC_POSTGRES")))
        {
            return "Set BSYNC_POSTGRES to run tests against PostgreSQL.";
        }

        return null;
    }
}
