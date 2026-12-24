namespace Bit.BlazorUI;

/// <summary>
/// The parameters of <see cref="BitLoadingBase"/> the markup set on the current pass, as bits rather than names in a set that
/// every pass cleared and filled again (see <see cref="BitComponentBaseParameter"/>).
/// </summary>
[Flags]
internal enum BitLoadingBaseParameter : ushort
{
    None = 0,
    AriaLive = 1 << 0,
    Classes = 1 << 1,
    Color = 1 << 2,
    CustomColor = 1 << 3,
    CustomSize = 1 << 4,
    Delay = 1 << 5,
    Inline = 1 << 6,
    Label = 1 << 7,
    LabelPlacement = 1 << 8,
    LabelTemplate = 1 << 9,
    Paused = 1 << 10,
    Role = 1 << 11,
    Size = 1 << 12,
    Speed = 1 << 13,
    Styles = 1 << 14,
    Thickness = 1 << 15
}
