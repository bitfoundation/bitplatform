namespace Bit.BlazorUI;

/// <summary>
/// Marks a component that renders its content again only when what the content shows may have changed, so a component that
/// draws its items behind gates of its own (see <see cref="BitRenderFragments.RendersComponent"/>) needs none around it.
/// </summary>
internal interface IBitRenderGate;
