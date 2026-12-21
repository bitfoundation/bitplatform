namespace Bit.BlazorUI.Demo.Client.Core.Pages.Iconography;

public partial class IconDetailRow
{
    [Parameter] public string Label { get; set; } = string.Empty;

    [Parameter] public string Value { get; set; } = string.Empty;

    [Parameter] public string CopyKey { get; set; } = string.Empty;

    [Parameter] public string? CopyFeedbackKey { get; set; }

    [Parameter] public EventCallback<(string Text, string Key)> OnCopy { get; set; }



    private bool IsCopied => CopyFeedbackKey == CopyKey;



    private Task HandleCopy() => OnCopy.InvokeAsync((Value, CopyKey));
}
