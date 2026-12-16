namespace Bit.BlazorUI;

internal static class BitDashboardJsRuntimeExtensions
{
    // Watches a dashboard's own width against the widths of its breakpoints (ascending), telling .NET the band it is in
    // whenever that changes; the handle it answers with takes new widths ("update") and is disposed with the dashboard.
    public static ValueTask<IJSObjectReference> BitDashboardObserve(this IJSRuntime jsRuntime,
                                                                    ElementReference root,
                                                                    DotNetObjectReference<BitDashboard> dotnetObj,
                                                                    IEnumerable<int> widths)
    {
        return jsRuntime.InvokeScriptAsync<IJSObjectReference>("BitBlazorUI.BitDashboard.observe", root, dotnetObj, widths.ToJsList());
    }
}