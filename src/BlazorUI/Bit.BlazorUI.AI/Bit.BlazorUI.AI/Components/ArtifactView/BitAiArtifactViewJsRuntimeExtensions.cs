namespace Bit.BlazorUI;

internal static class BitAiArtifactViewJsRuntimeExtensions
{
    internal static ValueTask BitAiArtifactViewDownloadText(this IJSRuntime jsRuntime, string fileName, string text, string mimeType)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.AiArtifactView.downloadText", fileName, text, mimeType);
    }

    internal static ValueTask BitAiArtifactViewExpand(this IJSRuntime jsRuntime, string panelId, DotNetObjectReference<BitAiArtifactView> dotnetObj)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.AiArtifactView.expand", panelId, dotnetObj);
    }

    internal static ValueTask BitAiArtifactViewCollapse(this IJSRuntime jsRuntime, string panelId)
    {
        return jsRuntime.InvokeVoidSync("BitBlazorUI.AiArtifactView.collapse", panelId);
    }
}
