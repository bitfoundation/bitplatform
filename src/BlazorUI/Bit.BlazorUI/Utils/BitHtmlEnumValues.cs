namespace Bit.BlazorUI;

/// <summary>
/// The HTML attribute values of the enums several components write into their markup, or null for none. Read off
/// tables rather than off the members' names, which the runtime was asked for and then lowered into a new string on
/// every render (or every parameter pass) of every component writing one. A value outside the enum keeps the
/// lowered name it always had.
/// </summary>
internal static class BitHtmlEnumValues
{
    /// <summary>The value of an inputmode attribute.</summary>
    internal static string? ToHtmlValue(this BitInputMode? mode) => mode switch
    {
        null => null,
        BitInputMode.None => "none",
        BitInputMode.Text => "text",
        BitInputMode.Decimal => "decimal",
        BitInputMode.Numeric => "numeric",
        BitInputMode.Tel => "tel",
        BitInputMode.Search => "search",
        BitInputMode.Email => "email",
        BitInputMode.Url => "url",
        _ => mode.Value.ToString().ToLowerInvariant()
    };

    /// <summary>The value of an enterkeyhint attribute.</summary>
    internal static string? ToHtmlValue(this BitEnterKeyHint? hint) => hint switch
    {
        null => null,
        BitEnterKeyHint.Enter => "enter",
        BitEnterKeyHint.Done => "done",
        BitEnterKeyHint.Go => "go",
        BitEnterKeyHint.Next => "next",
        BitEnterKeyHint.Previous => "previous",
        BitEnterKeyHint.Search => "search",
        BitEnterKeyHint.Send => "send",
        _ => hint.Value.ToString().ToLowerInvariant()
    };

    /// <summary>The value of an image's loading attribute.</summary>
    internal static string? ToHtmlValue(this BitImageLoading? loading) => loading switch
    {
        null => null,
        BitImageLoading.Eager => "eager",
        BitImageLoading.Lazy => "lazy",
        _ => loading.Value.ToString().ToLowerInvariant()
    };

    /// <summary>The value of an image's decoding attribute.</summary>
    internal static string? ToHtmlValue(this BitImageDecoding? decoding) => decoding switch
    {
        null => null,
        BitImageDecoding.Auto => "auto",
        BitImageDecoding.Sync => "sync",
        BitImageDecoding.Async => "async",
        _ => decoding.Value.ToString().ToLowerInvariant()
    };

    /// <summary>The value of an image's fetchpriority attribute.</summary>
    internal static string? ToHtmlValue(this BitImageFetchPriority? priority) => priority switch
    {
        null => null,
        BitImageFetchPriority.Auto => "auto",
        BitImageFetchPriority.High => "high",
        BitImageFetchPriority.Low => "low",
        _ => priority.Value.ToString().ToLowerInvariant()
    };
}
