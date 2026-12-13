namespace Bit.BlazorUI;

internal static class BitDirExtensions
{
    /// <summary>
    /// The value of the dir attribute for a direction, or null for none. Read off a table rather than off the enum's name,
    /// which every render of a component asked the runtime for and then lowered.
    /// </summary>
    internal static string? ToHtmlDir(this BitDir dir) => ToHtmlDir((BitDir?)dir);

    /// <inheritdoc cref="ToHtmlDir(BitDir)"/>
    internal static string? ToHtmlDir(this BitDir? dir) => dir switch
    {
        null => null,
        BitDir.Ltr => "ltr",
        BitDir.Rtl => "rtl",
        BitDir.Auto => "auto",
        _ => dir.Value.ToString().ToLowerInvariant()
    };
}
