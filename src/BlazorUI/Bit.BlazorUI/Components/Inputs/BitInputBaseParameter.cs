namespace Bit.BlazorUI;

/// <summary>
/// The parameters of <see cref="BitInputBase{TValue}"/> the markup set on the current pass, as bits rather than names in a set that
/// every pass cleared and filled again (see <see cref="BitComponentBaseParameter"/>).
/// </summary>
[Flags]
internal enum BitInputBaseParameter : ushort
{
    None = 0,
    DefaultValue = 1 << 0,
    DisplayName = 1 << 1,
    InputHtmlAttributes = 1 << 2,
    Name = 1 << 3,
    NoValidate = 1 << 4,
    OnChange = 1 << 5,
    ReadOnly = 1 << 6,
    Required = 1 << 7,
    Value = 1 << 8,
    ValueChanged = 1 << 9,
    ValueExpression = 1 << 10
}
