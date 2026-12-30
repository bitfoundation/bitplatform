using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces;

/// <summary>
/// The .NET side of CloseOnBack on BitModal, BitDialog and BitPanel: when each asks the browser for a history entry and
/// gives it up, how the press that goes back over it is dismissed and refused, what it is answered with - which is what the
/// page is kept or let go by - and the ways the parameter reaches a surface. What the script does with it is covered in a
/// browser (SurfaceBackE2ETests).
/// </summary>
[TestClass]
public class CloseOnBackTests : BunitTestContext
{
    private const string Watch = "BitBlazorUI.Utils.watchBackButton";
    private const string Unwatch = "BitBlazorUI.Utils.unwatchBackButton";
    private const string Acknowledge = "BitBlazorUI.Utils.acknowledgeBackPress";
    private const string Sync = "BitBlazorUI.Utils.syncBackButton";

    private IReadOnlyList<JSRuntimeInvocation> Calls(string identifier) => Context.JSInterop.Invocations[identifier];

    // What the script does as the user goes back: calls OnBack on the object it was handed. Answers whether the surface closed.
    private async Task<bool> GoBack(IRenderedComponent<IComponent> component) => await AnswerBack(component) is not 0;

    private Task<int> AnswerBack(IRenderedComponent<IComponent> component)
    {
        var reference = Calls(Watch)[^1].Arguments[1]!;
        var watch = reference.GetType().GetProperty("Value")!.GetValue(reference)!;
        return component.InvokeAsync(() => (Task<int>)watch.GetType().GetMethod("_OnBack")!.Invoke(watch, null)!);
    }

    private IRenderedComponent<IComponent> Render(Type surface, bool isOpen, bool closeOnBack, Action<Dictionary<string, object>>? more = null)
    {
        var values = new Dictionary<string, object> { ["IsOpen"] = isOpen, ["CloseOnBack"] = closeOnBack };
        more?.Invoke(values);
        return RenderComponent<DynamicComponent>(parameters =>
        {
            parameters.Add(p => p.Type, surface);
            parameters.Add(p => p.Parameters, values!);
        });
    }

    private static void Set(IRenderedComponent<IComponent> component, Type surface, bool isOpen, bool closeOnBack)
    {
        ((IRenderedComponent<DynamicComponent>)component).Render(parameters =>
        {
            parameters.Add(p => p.Type, surface);
            parameters.Add(p => p.Parameters, new Dictionary<string, object> { ["IsOpen"] = isOpen, ["CloseOnBack"] = closeOnBack }!);
        });
    }

    private static object Surface(IRenderedComponent<IComponent> component) => ((DynamicComponent)component.Instance).Instance!;

    // A render of the surface itself: given the parameters it has already, it is not rendered at all.
    private static Task RenderAgain(IRenderedComponent<IComponent> component)
        => component.InvokeAsync(() => typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(Surface(component), null));

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public void ItShouldLeaveTheHistoryAloneUnlessAskedTo(Type surface)
    {
        var component = Render(surface, isOpen: true, closeOnBack: false);
        Set(component, surface, isOpen: false, closeOnBack: false);
        Set(component, surface, isOpen: false, closeOnBack: true);

        Assert.IsEmpty(Calls(Watch));
        Assert.IsEmpty(Calls(Unwatch));
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public void ItShouldWatchTheBackButtonForAsLongAsItIsOpen(Type surface)
    {
        var component = Render(surface, isOpen: false, closeOnBack: true);
        Assert.IsEmpty(Calls(Watch));

        Set(component, surface, isOpen: true, closeOnBack: true);
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        // A render that changes nothing about it sends nothing.
        Set(component, surface, isOpen: true, closeOnBack: true);
        Assert.HasCount(1, Calls(Watch));

        Set(component, surface, isOpen: false, closeOnBack: true);
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Unwatch)));
        Assert.AreEqual(Calls(Watch)[0].Arguments[0], Calls(Unwatch)[0].Arguments[0]);
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public void ItShouldFollowTheParameterWhileItIsOpen(Type surface)
    {
        var component = Render(surface, isOpen: true, closeOnBack: false);

        Set(component, surface, isOpen: true, closeOnBack: true);
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        Set(component, surface, isOpen: true, closeOnBack: false);
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Unwatch)));
    }

    [TestMethod]
    [DataRow(typeof(BitModal), false)]
    [DataRow(typeof(BitDialog), false)]
    [DataRow(typeof(BitPanel), false)]
    [DataRow(typeof(BitModal), true)]
    public async Task AWatchThatFailedShouldBeAskedForAgainWithTheNextRender(Type surface, bool timedOut)
    {
        Context.JSInterop.SetupVoid(Watch, _ => true).SetException<Exception>(timedOut ? new TaskCanceledException() : new JSException("no script"));
        var navigation = Services.GetRequiredService<NavigationManager>();

        var component = Render(surface, isOpen: true, closeOnBack: true);
        var failed = Calls(Watch).Count;
        Assert.AreNotEqual(0, failed);

        // With a render, and never on its own.
        await Task.Delay(50);
        Assert.HasCount(failed, Calls(Watch));

        Context.JSInterop.SetupVoid(Watch, _ => true).SetVoidResult();
        await RenderAgain(component);
        component.WaitForAssertion(() => Assert.HasCount(failed + 1, Calls(Watch)));
        Assert.AreEqual(Calls(Watch)[0].Arguments[0], Calls(Watch)[^1].Arguments[0]);

        // It got through, so there is nothing more to ask for, and the navigations are heard of once.
        await RenderAgain(component);
        Assert.HasCount(failed + 1, Calls(Watch));
        navigation.NavigateTo("/next");
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Sync)));

        // A press is put to the surface, which stays: its IsOpen is not bound.
        Assert.AreEqual(0, await AnswerBack(component));
    }

    // Nothing else would ask once the surface has settled.
    [TestMethod]
    public async Task ARenderWhileTheWatchIsFailingShouldAskForItAgain()
    {
        var watch = Context.JSInterop.SetupVoid(Watch, _ => true);

        var component = Render(typeof(BitModal), isOpen: true, closeOnBack: true);
        await RenderAgain(component);
        Assert.HasCount(1, Calls(Watch));

        await component.InvokeAsync(() => watch.SetException(new JSException("not yet")));
        component.WaitForAssertion(() => Assert.HasCount(2, Calls(Watch)));

        // That one failed as well, and nothing has asked since.
        await Task.Delay(50);
        Assert.HasCount(2, Calls(Watch));
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public async Task APressShouldNotCloseOneGivenUpWhileItsWatchIsOnItsWay(Type surface)
    {
        var watch = Context.JSInterop.SetupVoid(Watch, _ => true);

        var component = Render(surface, isOpen: true, closeOnBack: true);
        Set(component, surface, isOpen: true, closeOnBack: false);
        Assert.IsEmpty(Calls(Unwatch));

        Assert.AreEqual(2, await AnswerBack(component));
        Assert.IsTrue((bool)Surface(component).GetType().GetProperty("IsOpen")!.GetValue(Surface(component))!);

        // The script let go of it with the answer, so it is watched anew once it is asked for again.
        await component.InvokeAsync(() => watch.SetVoidResult());
        Set(component, surface, isOpen: true, closeOnBack: true);
        component.WaitForAssertion(() => Assert.HasCount(2, Calls(Watch)));
        Assert.IsEmpty(Calls(Unwatch));
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public async Task ItShouldGiveItsEntryUpWhenItGoesAwayWhileOpen(Type surface)
    {
        Render(surface, isOpen: true, closeOnBack: true);
        Assert.HasCount(1, Calls(Watch));

        await Context.DisposeComponentsAsync();

        Assert.HasCount(1, Calls(Unwatch));
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public void ItShouldTellTheScriptOfANavigationItOutlives(Type surface)
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        var component = Render(surface, isOpen: true, closeOnBack: true);

        navigation.NavigateTo("/next");
        component.WaitForAssertion(() => Assert.HasCount(1, Calls(Sync)));

        Set(component, surface, isOpen: false, closeOnBack: true);
        navigation.NavigateTo("/after");
        Assert.HasCount(1, Calls(Sync));
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public async Task ADisabledOneShouldKeepThePage(Type surface)
    {
        var component = Render(surface, isOpen: true, closeOnBack: true, values => values["Disabled"] = true);

        Assert.IsFalse(await GoBack(component));
    }

    // The app closed it and went back in one handler: the press comes ahead of the render, and is not the surface's to take.
    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public async Task OneClosedAlreadyShouldSaySo(Type surface)
    {
        var component = Render(surface, isOpen: true, closeOnBack: true);
        Set(component, surface, isOpen: false, closeOnBack: true);
        Assert.AreEqual(2, await AnswerBack(component));
    }

    [TestMethod]
    public async Task GoingBackShouldDismissTheModal()
    {
        var isOpen = true;
        var dismissals = 0;
        var component = RenderComponent<BitModal>(parameters =>
        {
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
            parameters.Add(p => p.CloseOnBack, true);
            // Neither is about going back.
            parameters.Add(p => p.Blocking, true);
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Add(p => p.OnDismiss, () => dismissals++);
        });

        Assert.IsTrue(await GoBack(component));

        Assert.IsFalse(isOpen);
        component.WaitForAssertion(() => Assert.AreEqual(1, dismissals));
    }

    [TestMethod]
    public async Task TheModalShouldAskItsGuardAndBeWatchedAnewWhenOpenedAgain()
    {
        var allow = false;
        var component = RenderComponent<BitModal>(parameters =>
        {
            parameters.Add(p => p.DefaultIsOpen, true);
            parameters.Add(p => p.CloseOnBack, true);
            parameters.Add(p => p.CanClose, () => Task.FromResult(allow));
        });

        Assert.IsFalse(await GoBack(component));
        Assert.IsTrue(component.Instance.IsOpen);

        allow = true;
        Assert.IsTrue(await GoBack(component));
        Assert.IsFalse(component.Instance.IsOpen);

        await component.InvokeAsync(component.Instance.Open);
        component.WaitForAssertion(() => Assert.HasCount(2, Calls(Watch)));
    }

    [TestMethod]
    [DataRow(typeof(BitModal))]
    [DataRow(typeof(BitDialog))]
    [DataRow(typeof(BitPanel))]
    public async Task AGuardThatThrowsShouldKeepThePageAndReachTheErrorBoundary(Type surface)
    {
        Exception? caught = null;
        var component = RenderComponent<ErrorBoundary>(parameters =>
        {
            parameters.Add(p => p.ChildContent, builder =>
            {
                builder.OpenComponent(0, surface);
                builder.AddAttribute(1, "IsOpen", true);
                builder.AddAttribute(2, "CloseOnBack", true);
                if (surface == typeof(BitModal)) builder.AddAttribute(3, "CanClose", () => Task.FromException<bool>(new InvalidOperationException("guard")));
                if (surface == typeof(BitDialog)) builder.AddAttribute(3, "OnDismissing", EventCallback.Factory.Create<BitDialogDismissArgs>(this, _ => throw new InvalidOperationException("guard")));
                if (surface == typeof(BitPanel)) builder.AddAttribute(3, "OnDismissing", EventCallback.Factory.Create<BitPanelDismissArgs>(this, _ => throw new InvalidOperationException("guard")));
                builder.CloseComponent();
            });
            parameters.Add(p => p.ErrorContent, exception => builder => { caught = exception; });
        });

        Assert.IsFalse(await GoBack(component));

        component.WaitForAssertion(() => Assert.AreEqual("guard", caught?.Message));
    }

    // A call that fails tells the script the app is gone, and it lets go of a surface that is still open.
    [TestMethod]
    public async Task AnErrorThatCannotBeHandedOnShouldStillKeepThePage()
    {
        Func<Task<bool?>> onBack = () => throw new InvalidOperationException("guard");
        Func<Exception, Task> onError = _ => throw new InvalidOperationException("boundary");
        var type = typeof(BitModal).Assembly.GetType("Bit.BlazorUI.BitBackButtonWatch")!;
        var watch = Activator.CreateInstance(type, Context.JSInterop.JSRuntime, Services, "surface", onBack, onError);
        await (Task)type.GetMethod("SetAsync")!.Invoke(watch, [true])!;

        Assert.AreEqual(0, await (Task<int>)type.GetMethod("_OnBack")!.Invoke(watch, null)!);

        await (Task)type.GetMethod("SetAsync")!.Invoke(watch, [false])!;
        Assert.HasCount(1, Calls(Unwatch));
    }

    // What the guard allows is the opening it was asked about, not the one that has replaced it.
    [TestMethod]
    [DataRow(typeof(BitModal), true)]
    [DataRow(typeof(BitDialog), true)]
    [DataRow(typeof(BitPanel), true)]
    [DataRow(typeof(BitModal), false)]
    [DataRow(typeof(BitDialog), false)]
    [DataRow(typeof(BitPanel), false)]
    public async Task AnAnswerShouldOnlyCloseTheOpeningItWasAskedAbout(Type surface, bool reopen)
    {
        var closings = 0;
        var answer = new TaskCompletionSource<bool>();
        object guard = surface == typeof(BitModal) ? (Func<Task<bool>>)(() => answer.Task)
            : surface == typeof(BitDialog) ? EventCallback.Factory.Create<BitDialogDismissArgs>(this, (BitDialogDismissArgs _) => answer.Task)
            : EventCallback.Factory.Create<BitPanelDismissArgs>(this, (BitPanelDismissArgs _) => answer.Task);
        Dictionary<string, object> Values(bool isOpen) => new()
        {
            ["IsOpen"] = isOpen,
            ["CloseOnBack"] = true,
            ["IsOpenChanged"] = EventCallback.Factory.Create<bool>(this, (bool value) => { if (value is false) closings++; }),
            [surface == typeof(BitModal) ? "CanClose" : "OnDismissing"] = guard,
        };
        void Show(IRenderedComponent<DynamicComponent> component, bool isOpen) => component.Render(parameters =>
        {
            parameters.Add(p => p.Type, surface);
            parameters.Add(p => p.Parameters, Values(isOpen)!);
        });

        var component = RenderComponent<DynamicComponent>(parameters =>
        {
            parameters.Add(p => p.Type, surface);
            parameters.Add(p => p.Parameters, Values(true)!);
        });

        var pending = AnswerBack(component);
        Assert.IsFalse(pending.IsCompleted);

        // The script is told right away that the press was heard, or it would take it for one lost with the connection.
        Assert.HasCount(1, Calls(Acknowledge));
        Assert.AreEqual(Calls(Watch)[0].Arguments[0], Calls(Acknowledge)[0].Arguments[0]);

        if (reopen)
        {
            Show(component, false);
            Show(component, true);
        }

        answer.SetResult(true);

        Assert.AreEqual(reopen ? 0 : 1, await pending);
        Assert.AreEqual(reopen ? 0 : 1, closings);
    }

    [TestMethod]
    public async Task GoingBackShouldDismissTheDialogAndNameItself()
    {
        BitDialogDismissReason? asked = null;
        var component = RenderComponent<BitDialog>(parameters =>
        {
            parameters.Add(p => p.DefaultIsOpen, true);
            parameters.Add(p => p.CloseOnBack, true);
            parameters.Add(p => p.CloseOnEscape, false);
            parameters.Add(p => p.OnDismissing, (BitDialogDismissArgs args) => asked = args.Reason);
        });

        Assert.IsTrue(await GoBack(component));

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(BitDialogDismissReason.Back, asked);
        Assert.AreEqual(BitDialogDismissReason.Back, component.Instance.DismissReason);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ADialogThatRefusesShouldStayAndSaySo(bool blocking)
    {
        BitDialogDismissReason? prevented = null;
        var component = RenderComponent<BitDialog>(parameters =>
        {
            parameters.Add(p => p.DefaultIsOpen, true);
            parameters.Add(p => p.CloseOnBack, true);
            parameters.Add(p => p.Blocking, blocking);
            parameters.Add(p => p.NoDismissPreventedAnimation, true);
            parameters.Add(p => p.OnDismissing, (BitDialogDismissArgs args) => args.Cancel = true);
            parameters.Add(p => p.OnDismissPrevented, (BitDialogDismissReason reason) => prevented = reason);
        });

        Assert.IsFalse(await GoBack(component));

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(BitDialogDismissReason.Back, prevented);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task GoingBackShouldPutThePanelToOnDismissing(bool cancel)
    {
        BitPanelDismissReason? asked = null;
        var component = RenderComponent<BitPanel>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.IsOpenChanged, (bool _) => { });
            parameters.Add(p => p.CloseOnBack, true);
            parameters.Add(p => p.NoDismissOnEscape, true);
            parameters.Add(p => p.OnDismissing, (BitPanelDismissArgs args) => { asked = args.Reason; args.Cancel = cancel; });
        });

        Assert.AreEqual(cancel is false, await GoBack(component));

        Assert.AreEqual(cancel, component.Instance.IsOpen);
        Assert.AreEqual(BitPanelDismissReason.Back, asked);
    }

    [TestMethod]
    public void ItShouldBeSetByABitParamsAncestor()
    {
        RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams>
            {
                new BitModalParams { CloseOnBack = true },
                new BitDialogParams { CloseOnBack = true },
                new BitPanelParams { CloseOnBack = true },
            });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitModal>(0);
                builder.AddAttribute(1, nameof(BitModal.IsOpen), true);
                builder.CloseComponent();
                builder.OpenComponent<BitDialog>(2);
                builder.AddAttribute(3, nameof(BitDialog.IsOpen), true);
                builder.CloseComponent();
                builder.OpenComponent<BitPanel>(4);
                builder.AddAttribute(5, nameof(BitPanel.IsOpen), true);
                builder.CloseComponent();
                // Its own value wins.
                builder.OpenComponent<BitPanel>(6);
                builder.AddAttribute(7, nameof(BitPanel.IsOpen), true);
                builder.AddAttribute(8, nameof(BitPanel.CloseOnBack), false);
                builder.CloseComponent();
            });
        });

        Assert.HasCount(3, Calls(Watch));
        Assert.HasCount(3, Calls(Watch).Select(c => c.Arguments[0]).Distinct());
    }

    [TestMethod]
    public async Task AModalOfTheServiceShouldTakeItFromItsParametersOrTheContainer()
    {
        Services.AddSingleton<BitModalService>();
        var service = Services.GetRequiredService<BitModalService>();
        var container = RenderComponent<BitModalContainer>(parameters =>
            parameters.Add(p => p.ModalParameters, new BitModalParameters { CloseOnBack = true }));

        await container.InvokeAsync(() => service.Show(builder => builder.AddContent(0, "Off"), new BitModalParameters { CloseOnBack = false }));
        Assert.IsEmpty(Calls(Watch));

        var modal = await container.InvokeAsync(() => service.Show(builder => builder.AddContent(0, "On")));
        container.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        Assert.IsTrue(await GoBack(container));
        Assert.IsTrue(modal.IsDismissed);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task APanelOfTheServiceShouldPutGoingBackToItsGuard(bool canClose)
    {
        Services.AddSingleton<BitPanelService>();
        var service = Services.GetRequiredService<BitPanelService>();
        var container = RenderComponent<BitPanelContainer>();

        var panel = await container.InvokeAsync(() => service.Show(builder => builder.AddContent(0, "On"), new BitPanelParameters
        {
            CloseOnBack = true,
            CanClose = () => Task.FromResult(canClose),
        }));
        container.WaitForAssertion(() => Assert.HasCount(1, Calls(Watch)));

        Assert.AreEqual(canClose, await GoBack(container));
        Assert.AreEqual(canClose, panel.IsDismissed);
    }
}
