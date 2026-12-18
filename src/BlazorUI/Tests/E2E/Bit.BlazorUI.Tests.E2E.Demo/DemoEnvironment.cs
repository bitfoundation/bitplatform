namespace Bit.BlazorUI.Tests.E2E.Demo;

/// <summary>
/// Everything the suite reads from the environment, in one place: environment variables rather than runsettings, which
/// the Microsoft.Testing.Platform runner does not thread through reliably.
/// </summary>
public static class DemoEnvironment
{
    /// <summary>
    /// <c>BLAZORUI_DEMO_E2E_BASE_URL</c>: a demo that is already running (one started from the IDE, or with
    /// <c>dotnet run</c>), audited as it is. The quickest way to check a change locally; the Debug demo renders on a Blazor
    /// Server circuit.
    /// </summary>
    public static string? BaseUrl { get; } = Read("BLAZORUI_DEMO_E2E_BASE_URL")?.TrimEnd('/');

    /// <summary>
    /// <c>BLAZORUI_DEMO_E2E_DIR</c>: a folder holding a <c>dotnet publish</c> output of Bit.BlazorUI.Demo.Server (CI
    /// publishes it in a step of its own). The suite starts that instead of publishing the demo itself. A relative path is
    /// read from the folder of the test binaries, where the test platform runs, so a path from anywhere else is absolute.
    /// </summary>
    public static string? DemoDirectory { get; } = Read("BLAZORUI_DEMO_E2E_DIR") is { } directory ? Path.GetFullPath(directory) : null;

    /// <summary>
    /// <c>BLAZORUI_DEMO_E2E_PAGES</c>: a regular expression the path of a page has to match to be audited
    /// (<c>^/components/button</c>), to audit a few pages rather than the whole site.
    /// </summary>
    public static string? Pages { get; } = Read("BLAZORUI_DEMO_E2E_PAGES");

    /// <summary><c>HEADED=1</c>: watch the browser.</summary>
    public static bool Headed { get; } = Read("HEADED") is "1" or "true";

    private static string? Read(string name) => Environment.GetEnvironmentVariable(name) is { Length: > 0 } value ? value : null;
}
