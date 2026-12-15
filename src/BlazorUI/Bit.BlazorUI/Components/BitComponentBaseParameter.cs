namespace Bit.BlazorUI;

/// <summary>
/// The parameters of <see cref="BitComponentBase"/> the markup set on the current pass, as bits rather than names in a
/// set that every pass cleared and filled again: a pass of every component of a page goes through it. A type of its own
/// rather than one nested in the component, which every component keeps whole for the renderer, enum methods included.
/// </summary>
[Flags]
internal enum BitComponentBaseParameter : ushort
{
    None = 0,
    CascadingDir = 1 << 0,
    AriaLabel = 1 << 1,
    AutoId = 1 << 2,
    Class = 1 << 3,
    Dir = 1 << 4,
    Disabled = 1 << 5,
    ForceAnimation = 1 << 6,
    Id = 1 << 7,
    Style = 1 << 8,
    TabIndex = 1 << 9,
    Visibility = 1 << 10
}
