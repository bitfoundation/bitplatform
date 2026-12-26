namespace Bit.BlazorUI.Tests.E2E;

/// <summary>
/// Where the first line of a text is drawn, which the box of the element does not say once the text wraps or is padded.
/// </summary>
internal static class E2EFirstLine
{
    /// <summary>
    /// The vertical middle of the first line of the text of an element, in the coordinates of the viewport.
    /// </summary>
    public static Task<double> FirstLineMiddleAsync(this ILocator locator)
    {
        return locator.EvaluateAsync<double>(@"el => {
            const range = document.createRange();
            range.selectNodeContents(el);
            const line = [...range.getClientRects()].find(r => r.width > 0 && r.height > 0);
            return line.top + line.height / 2;
        }");
    }

    /// <summary>
    /// The vertical middle of the box of an element, in the coordinates of the viewport.
    /// </summary>
    public static Task<double> MiddleAsync(this ILocator locator)
    {
        return locator.EvaluateAsync<double>("el => { const r = el.getBoundingClientRect(); return r.top + r.height / 2; }");
    }
}
