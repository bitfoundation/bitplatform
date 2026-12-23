namespace Bit.BlazorUI;

/// <summary>
/// Draws a block for its <see cref="BitAiMarkdownBlockHost"/>. A type of its own rather than one nested in the host: a
/// component's members are kept whole, and a delegate's among them warn in a Native AOT app.
/// </summary>
/// <param name="builder">The builder to draw into.</param>
/// <param name="block">The <see cref="BitAiMarkdownBlockHost.Block"/>.</param>
/// <param name="owner">The <see cref="BitAiMarkdownBlockHost.Owner"/>.</param>
/// <param name="caret">The <see cref="BitAiMarkdownBlockHost.Caret"/>.</param>
/// <param name="tasksBefore">The <see cref="BitAiMarkdownBlockHost.TasksBefore"/>.</param>
internal delegate void BitAiMarkdownBlockDrawing(RenderTreeBuilder builder, object block, object? owner, BitAiMarkdownNode? caret, int tasksBefore);
