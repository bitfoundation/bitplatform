using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI;

/// <summary>
/// Tells the developer about a component used in a way it cannot work with, without throwing: a component of the
/// packages never throws an exception of its own (see "A component never throws" in src/BlazorUI/CLAUDE.md), it
/// renders what it can - or nothing - and reports the misuse here instead.
/// </summary>
/// <remarks>
/// The warning goes through the app's <see cref="ILoggerFactory"/>, resolved optionally from the services the
/// component was given (inject an <see cref="IServiceProvider"/> to pass in): an app without logging still works, and
/// the app's own logging setup decides where the line shows - the browser console of a WebAssembly app in development,
/// the server log on Blazor Server - and whether it shows at all, as a production setup filtering warnings out does.
/// </remarks>
internal static class BitDiagnostics
{
    /// <summary>
    /// Logs one warning naming the component and what to do instead. Never throws, whatever the services hold.
    /// </summary>
    public static void ReportMisuse(IServiceProvider? services, Type component, string message)
    {
        try
        {
            ReportMisuse(services?.GetService(typeof(ILoggerFactory)) as ILoggerFactory, component, message);
        }
        catch
        {
            // A scope already disposed: see below.
        }
    }

    /// <summary>
    /// <see cref="ReportMisuse(IServiceProvider?, Type, string)"/> for a service that was handed the logger factory itself.
    /// </summary>
    public static void ReportMisuse(ILoggerFactory? factory, Type component, string message)
    {
        try
        {
            factory?.CreateLogger(component).LogWarning("{Component}: {Message}", NameOf(component), message);
        }
        catch
        {
            // A logger that fails, or a scope already disposed, is no reason to take the page down: the report is
            // a courtesy to the developer, never a part of what the component does.
        }
    }

    // The component as it is written in markup: BitKanban rather than the BitKanban`1 of a generic one's type name.
    private static string NameOf(Type component)
    {
        var name = component.Name;
        var tick = name.IndexOf('`');

        return tick < 0 ? name : name[..tick];
    }
}
