using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Bit.Bmage.Tests;

/// <summary>
/// The editor's toolbar and panel are public, so a host can render them on its own: left without a context, they
/// render nothing instead of failing the render.
/// </summary>
[TestClass]
public sealed class EditorPartsWithoutContextTests
{
    [TestMethod]
    public async Task TheToolbarWithoutAContextRendersNothing()
        => Assert.AreEqual(string.Empty, (await RenderAsync<BmageEditorToolbar>()).Trim());

    [TestMethod]
    public async Task ThePanelWithoutAContextRendersNothing()
        => Assert.AreEqual(string.Empty, (await RenderAsync<BmageEditorPanel>()).Trim());

    private static async Task<string> RenderAsync<TComponent>() where TComponent : IComponent
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, NullLoggerFactory.Instance);
        return await renderer.Dispatcher.InvokeAsync(async () => (await renderer.RenderComponentAsync<TComponent>()).ToHtmlString());
    }
}
