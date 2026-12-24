using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Modal;

[TestClass]
public class BitModalServiceTests : BunitTestContext
{
    private BitModalService ModalService => Services.GetRequiredService<BitModalService>();

    [TestInitialize]
    public void SetupServices()
    {
        Services.AddSingleton<BitModalService>();
    }

    [TestMethod]
    public async Task BitModalServiceShouldRenderModalInContainer()
    {
        var message = "Hello modal";

        var container = RenderComponent<BitModalContainer>();

        await ModalService.Show<TestModalContent>(new Dictionary<string, object>
        {
            { nameof(TestModalContent.Message), message }
        });

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, container.FindAll(".bit-mdl").Count);
            Assert.IsTrue(container.Markup.Contains(message));
        });
    }

    [TestMethod]
    public async Task BitModalServiceShouldCloseModal()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>();

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, container.FindAll(".bit-mdl").Count);
        });

        await modalRef.Close();

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, container.FindAll(".bit-mdl").Count);
        });
    }

    [TestMethod]
    public async Task BitModalContainerShouldApplyBasicModalParameters()
    {
        var container = RenderComponent<BitModalContainer>(parameters =>
        {
            parameters.Add(p => p.ModalParameters, new BitModalParameters { FullWidth = true });
        });

        await ModalService.Show<TestModalContent>();

        container.WaitForAssertion(() =>
        {
            Assert.IsTrue(container.Find(".bit-mdl").ClassList.Contains("bit-mdl-fwi"));
        });
    }

    [TestMethod]
    public async Task BitModalServiceShouldBuildTheMarkupFromTheModalsOwnReference()
    {
        var container = RenderComponent<BitModalContainer>();

        BitModalReference? handed = null;

        var modalRef = await ModalService.Show(modal => builder =>
        {
            handed = modal;

            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "class", "answer");
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create(modal, () => modal.CloseWith("yes")));
            builder.AddContent(3, modal.Id);
            builder.CloseElement();
        }, new BitModalParameters { AriaLabel = "Answer" });

        container.WaitForAssertion(() => Assert.AreEqual(modalRef.Id, container.Find(".answer").TextContent));

        Assert.AreSame(modalRef, handed);
        Assert.IsNull(modalRef.Content);

        container.Find(".answer").Click();

        Assert.AreEqual("yes", await modalRef.Result);
        Assert.IsFalse(modalRef.IsDismissed);
    }

    [TestMethod]
    public async Task BitModalServiceShouldRefuseANullMarkupBuilder()
    {
        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => ModalService.Show((RenderFragment<BitModalReference>)null!));
    }

    [TestMethod]
    public async Task BitModalServiceShouldPutTheClassAndStyleOfTheParametersOnTheRoot()
    {
        var container = RenderComponent<BitModalContainer>(parameters =>
        {
            parameters.Add(p => p.ModalParameters, new BitModalParameters { Class = "house", Style = "--bit-Modal-radius:0" });
        });

        await ModalService.Show<TestModalContent>(new BitModalParameters
        {
            Style = "--bit-Modal-radius:1rem",
            Classes = new BitModalClassStyles { Root = "own-root" },
        });

        container.WaitForAssertion(() =>
        {
            var root = container.Find(".bit-mdl");

            // The container's class is the default, and the showing's own style wins over the container's.
            Assert.IsTrue(root.ClassList.Contains("house"));
            Assert.IsTrue(root.ClassList.Contains("own-root"));
            StringAssert.Contains(root.GetAttribute("style"), "--bit-Modal-radius:1rem");
            Assert.IsFalse(root.GetAttribute("style")!.Contains("--bit-Modal-radius:0"));
        });
    }

    [TestMethod]
    public async Task BitModalReferenceShouldUpdateTheRootClassAndStyle()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>(new BitModalParameters { Class = "before", Style = "color:red" });

        container.WaitForAssertion(() => Assert.IsTrue(container.Find(".bit-mdl").ClassList.Contains("before")));

        await modalRef.Update(new BitModalParameters { Class = "after", Style = "color:blue" });

        container.WaitForAssertion(() =>
        {
            var root = container.Find(".bit-mdl");

            Assert.IsFalse(root.ClassList.Contains("before"));
            Assert.IsTrue(root.ClassList.Contains("after"));
            StringAssert.Contains(root.GetAttribute("style"), "color:blue");
        });
    }

    [TestMethod]
    public async Task BitModalReferenceShouldCompleteItsResultWithWhatItWasClosedWith()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>();

        Assert.IsFalse(modalRef.Result.IsCompleted);

        await modalRef.CloseWith("answered");

        Assert.AreEqual("answered", await modalRef.Result);
        Assert.IsTrue(modalRef.IsClosed);
    }

    [TestMethod]
    public async Task BitModalReferenceShouldCompleteItsResultWithNullWhenItIsClosedWithoutOne()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>();

        await modalRef.Close();

        Assert.IsNull(await modalRef.Result);
    }

    [TestMethod]
    public async Task BitModalReferenceShouldKeepTheFirstResultItWasClosedWith()
    {
        var container = RenderComponent<BitModalContainer>();

        var closeCount = 0;
        ModalService.OnCloseModal += _ => { closeCount++; return Task.CompletedTask; };

        var modalRef = await ModalService.Show<TestModalContent>();

        await modalRef.CloseWith("first");
        await modalRef.CloseWith("second");

        // Only the first answer is the answer: a modal can be asked to close more than once.
        Assert.AreEqual("first", await modalRef.Result);

        // And only the first close is a close: the second one is not reported to the close handlers again.
        Assert.AreEqual(1, closeCount);
    }

    [TestMethod]
    public async Task BitModalServiceShouldCompleteTheResultOfAModalItClosesThroughTheReference()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>();

        await ModalService.Close(modalRef, 42);

        Assert.AreEqual(42, await modalRef.Result);
    }

    [TestMethod]
    public async Task BitModalServiceShouldCloseEveryOpenModal()
    {
        var container = RenderComponent<BitModalContainer>();

        var first = await ModalService.Show<TestModalContent>();
        var second = await ModalService.Show<TestModalContent>();

        container.WaitForAssertion(() => Assert.AreEqual(2, container.FindAll(".bit-mdl").Count));

        await ModalService.CloseAll();

        container.WaitForAssertion(() => Assert.AreEqual(0, container.FindAll(".bit-mdl").Count));

        Assert.IsTrue(first.IsClosed);
        Assert.IsTrue(second.IsClosed);
        Assert.IsNull(await first.Result);
        Assert.IsNull(await second.Result);
    }

    [TestMethod]
    public async Task BitModalServiceShouldCloseEveryOpenModalTheLastOneOpenedFirst()
    {
        RenderComponent<BitModalContainer>();

        var first = await ModalService.Show<TestModalContent>();
        var second = await ModalService.Show<TestModalContent>();
        var third = await ModalService.Show<TestModalContent>();

        var closedOrder = new List<BitModalReference>();
        ModalService.OnCloseModal += modalRef =>
        {
            closedOrder.Add(modalRef);
            return Task.CompletedTask;
        };

        await ModalService.CloseAll();

        // A stack unwinds from the top, so each modal hands the focus back to the one it was opened from while
        // that one is still open to take it.
        CollectionAssert.AreEqual(new[] { third, second, first }, closedOrder);
    }

    [TestMethod]
    public async Task BitModalServiceShouldCloseThePersistentModalsItIsStillTracking()
    {
        // Shown before any container mounted, so the service - not a container - is what is holding it.
        var modalRef = await ModalService.Show<TestModalContent>(persistent: true);

        await ModalService.CloseAll();

        Assert.IsTrue(modalRef.IsClosed);

        var container = RenderComponent<BitModalContainer>();

        container.WaitForAssertion(() => Assert.AreEqual(0, container.FindAll(".bit-mdl").Count));
    }

    [TestMethod]
    public async Task BitModalServiceCloseAllShouldBeANoOpWithNothingOpen()
    {
        RenderComponent<BitModalContainer>();

        await ModalService.CloseAll();
    }

    [TestMethod]
    public async Task BitModalServiceShouldDismissAModalWithTheEscapeKey()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>();

        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-mdl").Count));

        _ = container.PressEscape();

        container.WaitForAssertion(() => Assert.AreEqual(0, container.FindAll(".bit-mdl").Count));

        Assert.IsTrue(modalRef.IsClosed);
        Assert.IsNull(await modalRef.Result);
    }

    [TestMethod]
    public async Task BitModalServiceShouldNotDismissABlockingModalOnAnOverlayClick()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>(new BitModalParameters { Blocking = true });

        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-mdl").Count));

        container.Find(".bit-mdl-ovl").Click();

        Assert.AreEqual(1, container.FindAll(".bit-mdl").Count);
        Assert.IsFalse(modalRef.IsClosed);
    }

    [TestMethod]
    public async Task BitModalServiceShouldRenderPersistentModalAfterContainerInit()
    {
        var modalRef = await ModalService.Show<TestModalContent>(persistent: true);

        var container = RenderComponent<BitModalContainer>();

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, container.FindAll(".bit-mdl").Count);
        });

        Assert.IsTrue(modalRef.Persistent);
    }


    [TestMethod]
    public async Task BitModalServiceShouldShowMarkupAsTheContentOfAModal()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show(builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "class", "markup-content");
            builder.AddContent(2, "Shown with markup");
            builder.CloseElement();
        }, new BitModalParameters { FullWidth = true });

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, container.FindAll(".bit-mdl").Count);
            Assert.AreEqual(1, container.FindAll(".markup-content").Count);
            Assert.IsTrue(container.Find(".bit-mdl").ClassList.Contains("bit-mdl-fwi"));
        });

        // Markup is not a component instance, so there is none to hand back on the reference.
        Assert.IsNull(modalRef.Content);

        await modalRef.Close();

        container.WaitForAssertion(() => Assert.AreEqual(0, container.FindAll(".bit-mdl").Count));
    }

    [TestMethod]
    public async Task BitModalServiceShouldRefuseToShowNothingAsMarkup()
    {
        RenderComponent<BitModalContainer>();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => ModalService.Show((RenderFragment)null!));
    }

    [TestMethod]
    public async Task BitModalServiceShouldCompleteTheResultOfAMarkupModalItIsClosedWith()
    {
        RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show(builder => builder.AddContent(0, "Shown with markup"));

        await modalRef.CloseWith("answered");

        Assert.AreEqual("answered", await modalRef.Result);
    }

    [TestMethod]
    public async Task BitModalServiceShouldRenderTheChromeFromTheParametersItWasShownWith()
    {
        var container = RenderComponent<BitModalContainer>();

        await ModalService.Show<TestModalContent>(new BitModalParameters
        {
            HeaderText = "the header",
            FooterText = "the footer",
            ShowCloseButton = true
        });

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual("the header", container.Find(".bit-mdl-hdr").TextContent);
            Assert.AreEqual("the footer", container.Find(".bit-mdl-fcn").TextContent);
            Assert.AreEqual(1, container.FindAll(".bit-mdl-cls").Count);
        });
    }

    [TestMethod]
    public async Task BitModalServiceShouldLeaveANestedModalOutOfTheParametersItRendersTheOuterOneWith()
    {
        var container = RenderComponent<BitModalContainer>();

        // The parameters a modal is shown with are for that modal. A Modal declared inside its content - the
        // confirmation a form asks for - is a modal of its own, and one handed the outer one's header, close
        // button and blocking could not turn any of them off: they merge as "either side can switch it on".
        await ModalService.Show<BitModalNestedServiceTest>(new BitModalParameters
        {
            HeaderText = "the outer header",
            ShowCloseButton = true,
            Blocking = true
        });

        container.WaitForAssertion(() => Assert.AreEqual(2, container.FindAll(".bit-mdl").Count));

        // One header and one close button between the two of them, and they are the outer one's.
        Assert.AreEqual(1, container.FindAll(".bit-mdl-hdr").Count);
        Assert.AreEqual("the outer header", container.Find(".bit-mdl-hdr").TextContent);
        Assert.AreEqual(1, container.FindAll(".bit-mdl-cls").Count);
        Assert.AreEqual(0, container.FindAll(".inner-modal .bit-mdl-hdr").Count);
        Assert.AreEqual(0, container.FindAll(".inner-modal .bit-mdl-cls").Count);

        container.Find(".inner-modal .bit-mdl-ovl").Click();

        // The outer modal is the one that refuses to be dismissed by a click outside of it; the inner one
        // was never asked to.
        container.WaitForAssertion(() => Assert.AreEqual(0, container.FindAll(".inner-modal").Count));
        Assert.AreEqual(1, container.FindAll(".bit-mdl").Count);
    }

    [TestMethod,
        DataRow(BitVisibility.Collapsed, "display:none"),
        DataRow(BitVisibility.Hidden, "visibility:hidden")
    ]
    public async Task BitModalServiceShouldTakeAModalOutOfViewWhenItsParametersSaySo(BitVisibility visibility, string expectedStyle)
    {
        var container = RenderComponent<BitModalContainer>();

        await ModalService.Show<TestModalContent>(new BitModalParameters { Visibility = visibility });

        // The focus is recorded whether or not the modal can be seen, so this is the point at which a modal
        // that was going to take the keyboard and the page would have taken them.
        container.WaitForAssertion(() => Assert.AreEqual(1, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.storeFocus"].Count));

        StringAssert.Contains(container.Find(".bit-mdl").GetAttribute("style"), expectedStyle);

        // A modal the user cannot see carries none of the behaviors of one they can: holding either of them
        // would leave the page unusable behind a surface nobody can find.
        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.lockScroll"].Count);
        Assert.AreEqual(0, SurfaceSteps.Of(Context.JSInterop)["BitBlazorUI.Utils.setupFocusTrap"].Count);
    }

    [TestMethod]
    public async Task BitModalServiceShouldRenderThroughTheContainerThatIsStillMountedWhenTheActiveOneGoesAway()
    {
        var first = RenderComponent<BitModalContainer>();
        var second = RenderComponent<BitModalContainer>();

        // The last container to mount is the one modals are rendered through, and the one before it is still
        // on the screen: a container that only came along for one page must not take every later modal down
        // with it when that page goes.
        await second.InvokeAsync(() => second.Instance.Dispose());

        Assert.IsTrue(ModalService.IsContainerAvailable);

        await ModalService.Show<TestModalContent>();

        first.WaitForAssertion(() => Assert.AreEqual(1, first.FindAll(".bit-mdl").Count));
    }

    [TestMethod]
    public async Task BitModalServiceShouldCloseTheModalFromItsCloseButton()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>(new BitModalParameters { ShowCloseButton = true });

        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-mdl").Count));

        container.Find(".bit-mdl-cls").Click();

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, container.FindAll(".bit-mdl").Count);
            Assert.IsTrue(modalRef.IsClosed);
        });
    }

    [TestMethod]
    public async Task BitModalReferenceShouldChangeOnlyTheParametersItNames()
    {
        var container = RenderComponent<BitModalContainer>();

        var shared = new BitModalParameters { HeaderText = "before", Class = "kept", Styles = new() { Header = "color:red" } };

        var modalRef = await ModalService.Show<TestModalContent>(shared);

        container.WaitForAssertion(() => Assert.AreEqual("before", container.Find(".bit-mdl-hdr").TextContent.Trim()));

        await modalRef.Update(p =>
        {
            p.HeaderText = "after";
            p.Styles!.Header = "color:blue";
        });

        container.WaitForAssertion(() =>
        {
            Assert.AreEqual("after", container.Find(".bit-mdl-hdr").TextContent.Trim());
            StringAssert.Contains(container.Find(".bit-mdl-hdr").GetAttribute("style"), "color:blue");
            Assert.IsTrue(container.Find(".bit-mdl").ClassList.Contains("kept"));
        });

        // The change went to a copy: a set shared between showings is not changed under the other modals.
        Assert.AreEqual("before", shared.HeaderText);
        Assert.AreEqual("color:red", shared.Styles.Header);
        Assert.AreNotSame(shared, modalRef.Parameters);
    }

    [TestMethod]
    public async Task BitModalReferenceShouldChangeTheParametersOfAModalShownWithout()
    {
        var container = RenderComponent<BitModalContainer>();

        var modalRef = await ModalService.Show<TestModalContent>();

        await modalRef.Update(p => p.HeaderText = "titled");

        container.WaitForAssertion(() => Assert.AreEqual("titled", container.Find(".bit-mdl-hdr").TextContent.Trim()));
    }

    [TestMethod]
    public async Task BitModalReferenceShouldRefuseANullChange()
    {
        var modalRef = await ModalService.Show<TestModalContent>();

        await Assert.ThrowsExactlyAsync<ArgumentNullException>(() => modalRef.Update((Action<BitModalParameters>)null!));
    }

    [TestMethod]
    public async Task BitModalContainerShouldRenderTheModalsOfTheServiceItIsHanded()
    {
        var ownService = new BitModalService();

        var registered = RenderComponent<BitModalContainer>();
        var own = RenderComponent<BitModalContainer>(parameters => parameters.Add(p => p.Service, ownService));

        await ownService.Show<TestModalContent>(new Dictionary<string, object> { { nameof(TestModalContent.Message), "own" } });
        await ModalService.Show<TestModalContent>(new Dictionary<string, object> { { nameof(TestModalContent.Message), "registered" } });

        own.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, own.FindAll(".bit-mdl").Count);
            StringAssert.Contains(own.Markup, "own");
            Assert.IsFalse(own.Markup.Contains("registered"));
        });

        registered.WaitForAssertion(() =>
        {
            Assert.AreEqual(1, registered.FindAll(".bit-mdl").Count);
            StringAssert.Contains(registered.Markup, "registered");
        });

        // Each service kept its own container: mounting the second did not take the registered one over.
        Assert.IsTrue(ModalService.IsContainerAvailable);
        Assert.IsTrue(ownService.IsContainerAvailable);

        await own.InvokeAsync(() => own.Instance.Dispose());

        Assert.IsFalse(ownService.IsContainerAvailable);
        Assert.IsTrue(ModalService.IsContainerAvailable);
    }

    [TestMethod]
    public async Task BitModalContainerShouldKeepItsServiceWhenHandedAnother()
    {
        var log = TestMisuseLog.AddTo(Services);

        var first = new BitModalService();
        var second = new BitModalService();

        var container = RenderComponent<BitModalContainer>(parameters => parameters.Add(p => p.Service, first));

        // The container stays with the service it initialized with and says so once, rather than throw.
        container.Render(parameters => parameters.Add(p => p.Service, second));
        container.Render(parameters => parameters.Add(p => p.Service, second));

        Assert.HasCount(1, log.Warnings);
        StringAssert.Contains(log.Warnings[0], "@key");
        Assert.IsTrue(first.IsContainerAvailable);
        Assert.IsFalse(second.IsContainerAvailable);

        await first.Show<TestModalContent>();

        container.WaitForAssertion(() => Assert.AreEqual(1, container.FindAll(".bit-mdl").Count));
    }
}
