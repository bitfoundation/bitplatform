namespace Bit.BlazorUI;

public class BitLazyClassStyles
{
    /// <summary>
    /// Custom CSS classes/styles for the root element of the BitLazy, which the content is rendered in.
    /// </summary>
    public string? Root { get; set; }

    /// <summary>
    /// Custom CSS classes/styles for the placeholder element of the BitLazy, which its PlaceholderTemplate is rendered
    /// in until the content takes its place. A min-height (or an aspect-ratio) here reserves the room of the content.
    /// </summary>
    public string? Placeholder { get; set; }
}
