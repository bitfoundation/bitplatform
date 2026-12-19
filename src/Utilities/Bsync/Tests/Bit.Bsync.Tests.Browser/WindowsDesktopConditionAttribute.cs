using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.Tests.Browser;

/// <summary>Skipped where the WPF Hybrid sample cannot run (not Windows, or not built).</summary>
public sealed class WindowsDesktopConditionAttribute : ConditionBaseAttribute
{
    public WindowsDesktopConditionAttribute() : base(ConditionMode.Include) => IgnoreMessage = Reason();

    public override bool IsConditionMet => Reason() is null;

    public override string GroupName => "WindowsDesktopCondition";

    private static string? Reason()
    {
        if (!OperatingSystem.IsWindows())
        {
            return "The WPF Blazor Hybrid sample runs on Windows only.";
        }
        else if (!File.Exists(WpfHybridTests.Executable))
        {
            return $"The WPF sample was not built ({WpfHybridTests.Executable}).";
        }

        return null;
    }
}
