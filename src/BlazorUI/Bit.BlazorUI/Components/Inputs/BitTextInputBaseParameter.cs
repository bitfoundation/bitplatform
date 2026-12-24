namespace Bit.BlazorUI;

/// <summary>
/// The parameters of <see cref="BitTextInputBase{TValue}"/> the markup set on the current pass, as bits rather than names in a set that
/// every pass cleared and filled again (see <see cref="BitComponentBaseParameter"/>).
/// </summary>
[Flags]
internal enum BitTextInputBaseParameter : ushort
{
    None = 0,
    AutoComplete = 1 << 0,
    AutoFocus = 1 << 1,
    DebounceTime = 1 << 2,
    Immediate = 1 << 3,
    ThrottleTime = 1 << 4
}
