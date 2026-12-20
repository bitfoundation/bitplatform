namespace Bit.BlazorUI;

internal static class BitTileLayoutJsRuntimeExtensions
{
    // Sets up the resizing of a layout's tiles by their handles; the handle it answers with is disposed with the layout.
    public static ValueTask<IJSObjectReference> BitTileLayoutSetup<TItem>(this IJSRuntime jsRuntime,
                                                                          ElementReference root,
                                                                          DotNetObjectReference<BitTileLayout<TItem>> dotnetObj)
    {
        return jsRuntime.InvokeScriptAsync<IJSObjectReference>("BitBlazorUI.BitTileLayout.setup", root, dotnetObj);
    }
}