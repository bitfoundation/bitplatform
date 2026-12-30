namespace Bit.BlazorUI;

/// <summary>
/// What a prerender counts for the page to hand over to the interactive render that replaces it (see
/// <see cref="BitPrerender"/>).
/// </summary>
internal enum BitPrerenderedPart
{
    /// <summary>The content of a BitLazy.</summary>
    Content,

    /// <summary>A BitImage.</summary>
    Image
}
