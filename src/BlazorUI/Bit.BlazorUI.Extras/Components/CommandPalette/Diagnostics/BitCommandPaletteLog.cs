using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI;

/// <summary>The palette's log messages, written through <see cref="ILogger"/> so they reach the app's own logging.</summary>
internal static partial class BitCommandPaletteLog
{
    [LoggerMessage(1, LogLevel.Error, "The command '{CommandId}' ({Title}) failed.")]
    public static partial void CommandFailed(ILogger logger, string commandId, string title, Exception exception);

    [LoggerMessage(2, LogLevel.Error, "Loading the page of the command '{CommandId}' ({Title}) failed.")]
    public static partial void ChildrenFailed(ILogger logger, string commandId, string title, Exception exception);

    [LoggerMessage(3, LogLevel.Warning, "The async source '{Source}' failed; the palette offers a retry instead of its results.")]
    public static partial void SourceFailed(ILogger logger, string source, Exception exception);

    [LoggerMessage(11, LogLevel.Warning, "The async source '{Source}' did not answer within {TimeoutMs} ms; the palette offers a retry instead of its results.")]
    public static partial void SourceTimedOut(ILogger logger, string source, int timeoutMs);

    [LoggerMessage(4, LogLevel.Warning, "The command '{CommandId}' ({Title}) was not run: its link uses the scheme '{Scheme}', which BitCommandPaletteOptions.AllowedUrlSchemes does not allow.")]
    public static partial void UnsafeLink(ILogger logger, string commandId, string title, string scheme);

    [LoggerMessage(5, LogLevel.Warning, "Two commands registered together have the id '{CommandId}' ('{FirstTitle}' and '{SecondTitle}'); the second replaces the first. Give them explicit ids with BitCommandPaletteCommandBuilder.Id.")]
    public static partial void DuplicateId(ILogger logger, string commandId, string firstTitle, string secondTitle);

    [LoggerMessage(6, LogLevel.Warning, "The shortcut '{Shortcut}' is claimed by {Commands}; it runs '{Winner}', the one registered last.")]
    public static partial void ShortcutConflict(ILogger logger, string shortcut, string commands, string winner);

    [LoggerMessage(7, LogLevel.Warning, "The shortcut '{Shortcut}' of the command '{CommandId}' is also a toggle shortcut of the palette, which takes it: the command never runs from it.")]
    public static partial void ShortcutShadowedByToggle(ILogger logger, string shortcut, string commandId);

    [LoggerMessage(10, LogLevel.Warning, "The shortcut '{Shortcut}' of the command '{CommandId}' can never complete: '{Prefix}' is a shortcut of its own and fires first.")]
    public static partial void UnreachableSequence(ILogger logger, string shortcut, string commandId, string prefix);

    [LoggerMessage(12, LogLevel.Warning, "The shortcut '{Shortcut}' of the command '{CommandId}' is one browsers keep for themselves (closing or opening tabs and windows): a page never receives it.")]
    public static partial void BrowserReservedShortcut(ILogger logger, string shortcut, string commandId);

    [LoggerMessage(14, LogLevel.Information, "The command '{CommandId}' ({Title}) was refused by a guard ({Trigger}).")]
    public static partial void CommandRefused(ILogger logger, string commandId, string title, BitCommandPaletteExecutionTrigger trigger);

    [LoggerMessage(15, LogLevel.Error, "A guard of the command '{CommandId}' ({Title}) failed; the command was refused.")]
    public static partial void GuardFailed(ILogger logger, string commandId, string title, Exception exception);

    [LoggerMessage(16, LogLevel.Warning, "An ancestor of the command '{CommandId}' ({Title}) cannot be found - not registered, out of reach with IncludeRegisteredCommands off, or nested deeper than 32 levels - so its guard cannot be asked; the command was refused.")]
    public static partial void AncestorMissing(ILogger logger, string commandId, string title);

    [LoggerMessage(8, LogLevel.Warning, "Loading the command history failed; the palette starts without recents, pins and frecency.")]
    public static partial void HistoryLoadFailed(ILogger logger, Exception exception);

    [LoggerMessage(9, LogLevel.Warning, "Saving the command history failed; the change is kept for this session only.")]
    public static partial void HistorySaveFailed(ILogger logger, Exception exception);

    [LoggerMessage(13, LogLevel.Warning, "The command palette's services are not registered, so the palette creates its own: it runs on the default BitCommandPaletteOptions, and history goes to the browser's localStorage. Call builder.Services.AddBitBlazorUIExtrasServices() in Program.cs - in a Blazor Web App, in both the server and the client project. An app that lazy loads Bit.BlazorUI.Extras on WebAssembly cannot, and can ignore this warning.")]
    public static partial void ServicesNotRegistered(ILogger logger);

    [LoggerMessage(17, LogLevel.Error, "The command palette's services are registered, but the container cannot resolve them: one of BitCommandPaletteService, BitCommandPaletteRanker and BitCommandPaletteHistory is missing, or a dependency of one (BitCommandPaletteOptions, IBitCommandPaletteHistoryStore) is. The palette is inert until the registration is fixed: it shows none of the registered commands and keeps no history. AddBitBlazorUIExtrasServices() registers all of them; replace a part after calling it, never instead of it.")]
    public static partial void ServicesUnresolvable(ILogger logger, Exception? exception);

    [LoggerMessage(18, LogLevel.Error, "The registered IBitCommandPaletteService cannot be resolved, so commands go to the palette's own BitCommandPaletteService instead of it: anything it adds (a decorator's auditing, a test double's recording) is skipped until the registration is fixed.")]
    public static partial void ServiceUnresolvable(ILogger logger, Exception exception);
}
