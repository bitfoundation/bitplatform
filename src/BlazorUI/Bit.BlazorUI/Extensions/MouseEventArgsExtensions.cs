namespace Bit.BlazorUI;

internal static class MouseEventArgsExtensions
{
    /// <summary>
    /// Whether a click on a link of the given target is followed in the tab it was made in: a modified click (Ctrl, Shift,
    /// ...) and a target of its own open the address somewhere else, and leave the page where it is.
    /// </summary>
    internal static bool StaysInTab(this MouseEventArgs e, string? target)
    {
        return e.CtrlKey is false && e.ShiftKey is false && e.AltKey is false && e.MetaKey is false
            && (target.HasNoValue() || string.Equals(target, "_self", StringComparison.OrdinalIgnoreCase));
    }
}
