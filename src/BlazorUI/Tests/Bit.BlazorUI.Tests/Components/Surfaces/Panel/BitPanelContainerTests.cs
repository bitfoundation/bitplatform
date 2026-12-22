using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TestPanelContent = Bit.BlazorUI.Tests.Components.Surfaces.Panel.BitPanelServiceTests.TestPanelContent;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Panel;

/// <summary>
/// The BitPanelContainer on its own: the service it needs to find (the registered one, or one it is handed), what it renders
/// with no panel open and with several, in the order they were opened, its ModalParameters - the defaults every panel it
/// renders is merged over, which it follows when they are replaced and, through Refresh, when they are changed in place -
/// the navigation policy it sets for its panels, and what it leaves behind once it is disposed.
/// </summary>
[TestClass]
public class BitPanelContainerTests : BunitTestContext
{
    // A panel closed after it rendered stays in the page until it has slid out, or until the container's deadline.
    private static readonly TimeSpan _exitWait = TimeSpan.FromSeconds(3);

    private BitPanelService PanelService => Services.GetRequiredService<BitPanelService>();

    [TestMethod]
    public void BitPanelContainerShouldRenderNothingAndSayWhatIsMissingWhenItHasNoServiceToRenderFor()
    {
        var log = TestMisuseLog.AddTo(Services);

        // A container with no service renders nothing, the way an empty element does, and tells the developer what
        // is missing rather than throw.
        var container = RenderComponent<BitPanelContainer>();

        Assert.AreEqual(string.Empty, container.Markup.Trim());
        Assert.HasCount(1, log.Warnings);
        StringAssert.Contains(log.Warnings[0], "AddBitBlazorUIServices");

        container.Render();

        Assert.HasCount(1, log.Warnings);
    }

    [TestMethod]
    public async Task BitPanelContainerShouldRenderThePanelsOfTheServiceItIsHandedOnly()
    {
        Services.AddSingleton<BitPanelService>();

        var ownService = new BitPanelService();

        var registered = RenderComponent<BitPanelContainer>();
        var own = RenderComponent<BitPanelContainer>(parameters => parameters.Add(p => p.Service, ownService));

        await ownService.Show<TestPanelContent>(Message("own"));
        await PanelService.Show<TestPanelContent>(Message("registered"));

        own.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "own" }, Messages(own)));
        registered.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "registered" }, Messages(registered)));

        Assert.IsTrue(ownService.IsContainerAvailable);
        Assert.IsTrue(PanelService.IsContainerAvailable);
    }

    [TestMethod]
    public void BitPanelContainerShouldRenderNothingWhileNoPanelIsOpen()
    {
        Services.AddSingleton<BitPanelService>();

        var container = RenderComponent<BitPanelContainer>();

        Assert.AreEqual(string.Empty, container.Markup.Trim());
        Assert.IsTrue(PanelService.IsContainerAvailable);
    }

    [TestMethod]
    public async Task BitPanelContainerShouldRenderEveryOpenPanelInTheOrderTheyWereOpened()
    {
        Services.AddSingleton<BitPanelService>();

        var container = RenderComponent<BitPanelContainer>();

        var first = await PanelService.Show<TestPanelContent>(Message("first"));
        await PanelService.Show<TestPanelContent>(Message("second"));

        container.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new[] { "first", "second" }, Messages(container));
            Assert.AreEqual(2, container.FindAll(".bit-pnl-opn").Count);
        });

        // The one closed leaves the page once it has slid out, and the other one stays where it is.
        await first.Close();

        container.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "second" }, Messages(container)), _exitWait);
        Assert.AreEqual(1, container.FindAll(".bit-pnl-opn").Count);
    }

    [TestMethod]
    public async Task BitPanelContainerShouldReRenderItsOpenPanelsWhenItsModalParametersAreReplaced()
    {
        Services.AddSingleton<BitPanelService>();

        var container = RenderComponent<BitPanelContainer>(parameters =>
        {
            parameters.Add(p => p.ModalParameters, new BitPanelParameters { HeaderText = "Before" });
        });

        await PanelService.Show<TestPanelContent>();

        container.WaitForAssertion(() => Assert.AreEqual("Before", container.Find(".bit-pnl-hdr").TextContent.Trim()));

        container.Render(parameters => parameters.Add(p => p.ModalParameters, new BitPanelParameters { HeaderText = "After", Placement = BitPlacement.Start }));

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual("After", container.Find(".bit-pnl-hdr").TextContent.Trim());
            Assert.IsTrue(container.Find(".bit-pnl-cnt").ClassList.Contains("bit-pnl-start"));
        });
    }

    [TestMethod]
    public async Task BitPanelContainerRefreshShouldApplyModalParametersChangedInPlace()
    {
        Services.AddSingleton<BitPanelService>();

        var panelParameters = new BitPanelParameters { HeaderText = "Before" };

        var container = RenderComponent<BitPanelContainer>(parameters => parameters.Add(p => p.ModalParameters, panelParameters));

        await PanelService.Show<TestPanelContent>();

        container.WaitForAssertion(() => Assert.AreEqual("Before", container.Find(".bit-pnl-hdr").TextContent.Trim()));

        panelParameters.HeaderText = "After";

        await container.Instance.Refresh();

        container.WaitForAssertion(() => Assert.AreEqual("After", container.Find(".bit-pnl-hdr").TextContent.Trim()));
    }

    [TestMethod]
    public async Task BitPanelContainerShouldCloseItsPanelsWhenTheAppNavigatesSomewhereElse()
    {
        Services.AddSingleton<BitPanelService>();

        var container = RenderComponent<BitPanelContainer>();

        var panelRef = await PanelService.Show<TestPanelContent>();

        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-pnl-opn").Count));

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        container.WaitForAssertion(() => Assert.IsTrue(panelRef.IsClosed));
        container.WaitForAssertion(() => Assert.AreEqual(0, container.FindAll(".bit-pnl-opn").Count));
    }

    [TestMethod]
    public async Task BitPanelContainerShouldSetTheCloseOnNavigationPolicyForEveryPanelItRenders()
    {
        Services.AddSingleton<BitPanelService>();

        var container = RenderComponent<BitPanelContainer>(parameters =>
        {
            parameters.Add(p => p.ModalParameters, new BitPanelParameters { CloseOnNavigation = false });
        });

        var kept = await PanelService.Show<TestPanelContent>();
        var closed = await PanelService.Show<TestPanelContent>(new Dictionary<string, object>(), new BitPanelParameters { CloseOnNavigation = true });

        container.WaitForAssertion(() => Assert.AreEqual(2, container.FindAll(".bit-pnl-opn").Count));

        Services.GetRequiredService<NavigationManager>().NavigateTo("/somewhere-else");

        container.WaitForAssertion(() => Assert.IsTrue(closed.IsClosed));
        Assert.IsFalse(kept.IsClosed);
        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-pnl-opn").Count));
    }

    [TestMethod]
    public async Task BitPanelContainerShouldCloseThePanelsItLeavesBehindWhenItIsDisposed()
    {
        Services.AddSingleton<BitPanelService>();

        var container = RenderComponent<BitPanelContainer>();

        var panelRef = await PanelService.Show<TestPanelContent>();

        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-pnl-opn").Count));

        await container.InvokeAsync(() => container.Instance.Dispose());

        Assert.IsFalse(PanelService.IsContainerAvailable);

        // Closed in the background, with no result.
        Assert.IsNull(await panelRef.Result.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.IsTrue(panelRef.IsClosed);
    }

    private static Dictionary<string, object> Message(string message) => new() { { nameof(TestPanelContent.Message), message } };

    private static string[] Messages(IRenderedComponent<BitPanelContainer> container)
    {
        return container.FindAll(".bit-pnl .test-panel-content").Select(p => p.TextContent).ToArray();
    }
}
