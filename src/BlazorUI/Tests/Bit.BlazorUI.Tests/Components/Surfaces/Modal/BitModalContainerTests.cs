using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Modal;

/// <summary>
/// The BitModalContainer on its own: the service it needs to find, what it renders with no modal open and with several,
/// in the order they were opened, and its ModalParameters - the defaults every modal it renders is merged over, which it
/// follows when they are replaced and, through Refresh, when they are changed in place.
/// </summary>
[TestClass]
public class BitModalContainerTests : BunitTestContext
{
    // A modal closed after it rendered stays in the page until it has played its exit, or until the container's deadline.
    private static readonly TimeSpan _exitWait = TimeSpan.FromSeconds(3);

    private BitModalService ModalService => Services.GetRequiredService<BitModalService>();

    [TestMethod]
    public void BitModalContainerShouldRenderNothingAndSayWhatIsMissingWhenItHasNoServiceToRenderFor()
    {
        var log = TestMisuseLog.AddTo(Services);

        // A container with no service renders nothing, the way an empty element does, and tells the developer what
        // is missing rather than throw.
        var container = RenderComponent<BitModalContainer>();

        Assert.AreEqual(string.Empty, container.Markup.Trim());
        Assert.HasCount(1, log.Warnings);
        StringAssert.Contains(log.Warnings[0], "AddBitBlazorUIServices");

        container.Render();

        Assert.HasCount(1, log.Warnings);
    }

    [TestMethod]
    public async Task BitModalContainerShouldTakeUpAServiceHandedToItAfterItsFirstRender()
    {
        var log = TestMisuseLog.AddTo(Services);

        var container = RenderComponent<BitModalContainer>();

        Assert.HasCount(1, log.Warnings);

        // The page creates its service after an await and hands it over then: the container attaches to it, so the
        // modals shown through it are rendered rather than silently dropped.
        var service = new BitModalService();

        container.Render(parameters => parameters.Add(p => p.Service, service));

        Assert.IsTrue(service.IsContainerAvailable);

        await container.InvokeAsync(() => service.Show<TestModalContent>());

        container.WaitForAssertion(() => Assert.HasCount(1, container.FindAll(".bit-mdl")));
        Assert.HasCount(1, log.Warnings);
    }

    [TestMethod]
    public void BitModalContainerShouldNeedNoRegisteredServiceWhenItIsHandedOne()
    {
        var service = new BitModalService();

        var container = RenderComponent<BitModalContainer>(parameters => parameters.Add(p => p.Service, service));

        Assert.IsTrue(service.IsContainerAvailable);
        Assert.AreEqual(string.Empty, container.Markup.Trim());
    }

    [TestMethod]
    public void BitModalContainerShouldRenderNothingWhileNoModalIsOpen()
    {
        Services.AddSingleton<BitModalService>();

        var container = RenderComponent<BitModalContainer>();

        Assert.AreEqual(string.Empty, container.Markup.Trim());
        Assert.IsTrue(ModalService.IsContainerAvailable);
    }

    [TestMethod]
    public async Task BitModalContainerShouldRenderEveryOpenModalInTheOrderTheyWereOpened()
    {
        Services.AddSingleton<BitModalService>();

        var container = RenderComponent<BitModalContainer>();

        var first = await ModalService.Show<TestModalContent>(Message("first"));
        await ModalService.Show<TestModalContent>(Message("second"));
        await ModalService.Show<TestModalContent>(Message("third"));

        container.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "first", "second", "third" }, Messages(container)));

        // The one closed leaves the others where they are.
        await first.Close();

        container.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "second", "third" }, Messages(container)), _exitWait);
    }

    [TestMethod]
    public async Task BitModalContainerShouldLetAModalsOwnParametersWinOverItsModalParameters()
    {
        Services.AddSingleton<BitModalService>();

        var container = RenderComponent<BitModalContainer>(parameters =>
        {
            parameters.Add(p => p.ModalParameters, new BitModalParameters { FullWidth = true, FullHeight = true });
        });

        await ModalService.Show<TestModalContent>(new BitModalParameters { FullWidth = false });

        container.WaitForAssertion(() =>
        {
            var modal = container.Find(".bit-mdl");

            Assert.IsFalse(modal.ClassList.Contains("bit-mdl-fwi"));
            Assert.IsTrue(modal.ClassList.Contains("bit-mdl-fhe"), "what the modal leaves unset the container fills in");
        });
    }

    [TestMethod]
    public async Task BitModalContainerShouldRestyleItsOpenModalsWhenItsModalParametersAreReplaced()
    {
        Services.AddSingleton<BitModalService>();

        var container = RenderComponent<BitModalContainer>();

        await ModalService.Show<TestModalContent>();

        container.WaitForAssertion(() => Assert.IsFalse(container.Find(".bit-mdl").ClassList.Contains("bit-mdl-fwi")));

        container.Render(parameters => parameters.Add(p => p.ModalParameters, new BitModalParameters { FullWidth = true }));

        container.WaitForAssertion(() => Assert.IsTrue(container.Find(".bit-mdl").ClassList.Contains("bit-mdl-fwi")));
    }

    [TestMethod]
    public async Task BitModalContainerRefreshShouldApplyModalParametersChangedInPlace()
    {
        Services.AddSingleton<BitModalService>();

        var modalParameters = new BitModalParameters();

        var container = RenderComponent<BitModalContainer>(parameters => parameters.Add(p => p.ModalParameters, modalParameters));

        await ModalService.Show<TestModalContent>();

        container.WaitForAssertion(() => Assert.IsFalse(container.Find(".bit-mdl").ClassList.Contains("bit-mdl-fwi")));

        modalParameters.FullWidth = true;

        await container.Instance.Refresh();

        container.WaitForAssertion(() => Assert.IsTrue(container.Find(".bit-mdl").ClassList.Contains("bit-mdl-fwi")));
    }

    [TestMethod]
    public async Task BitModalContainerShouldStopRenderingForItsServiceOnceItIsDisposed()
    {
        Services.AddSingleton<BitModalService>();

        var container = RenderComponent<BitModalContainer>();

        Assert.IsTrue(ModalService.IsContainerAvailable);

        await container.InvokeAsync(() => container.Instance.Dispose());

        Assert.IsFalse(ModalService.IsContainerAvailable);

        // A refresh asked of a container that is gone does nothing.
        await container.Instance.Refresh();
    }

    private static Dictionary<string, object> Message(string message) => new() { { nameof(TestModalContent.Message), message } };

    private static string[] Messages(IRenderedComponent<BitModalContainer> container)
    {
        return container.FindAll(".bit-mdl .test-modal-content").Select(p => p.TextContent).ToArray();
    }
}
