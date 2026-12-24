namespace Bit.BlazorUI;

/// <summary>
/// An input event on its way through a text input, which carries the edit it was raised for: its handling may wait for a
/// script or for a handler of the app, and be overtaken by newer ones (see BitTextInputBase.RecordTypedText).
/// </summary>
internal sealed class BitTypedEventArgs : ChangeEventArgs
{
    /// <summary>
    /// The number of the edit, as the input counts them.
    /// </summary>
    public int Edit { get; init; }
}
