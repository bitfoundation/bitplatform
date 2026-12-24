using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>Skipped where the MAUI sample cannot run (not Windows, or not built because the maui-windows workload is missing).</summary>
public sealed class MauiWindowsConditionAttribute : ConditionBaseAttribute
{
    public MauiWindowsConditionAttribute() : base(ConditionMode.Include) => IgnoreMessage = Reason();

    public override bool IsConditionMet => Reason() is null;

    public override string GroupName => "MauiWindowsCondition";

    private static string? Reason()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "The MAUI sample is built for Windows here.";
        }
        else if (MauiHybridTests.Executable is null)
        {
            return "The MAUI sample was not built (needs the maui-windows workload).";
        }

        return null;
    }
}
