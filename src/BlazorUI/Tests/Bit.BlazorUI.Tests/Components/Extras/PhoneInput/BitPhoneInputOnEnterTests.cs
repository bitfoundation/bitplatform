using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.PhoneInput;

/// <summary>
/// What an Enter commits of the typed number for OnEnter, and what becomes of that number around it: a value the page
/// moves, a save that takes its time, the events of the same key that follow.
/// </summary>
[TestClass]
public class BitPhoneInputOnEnterTests : BunitTestContext
{
    private static AngleSharp.Dom.IElement Input(IRenderedComponent<BitPhoneInputOnEnterTest> component) => component.Find("input.bit-phi-inp");

    private static string Shown(IRenderedComponent<BitPhoneInputOnEnterTest> component) => Input(component).GetAttribute("value") ?? string.Empty;

    private static void AssertLog(IRenderedComponent<BitPhoneInputOnEnterTest> component, params string[] expected)
        => Assert.AreEqual(string.Join(" | ", expected), string.Join(" | ", component.Instance.Log));

    [TestMethod]
    [DataRow("callback")]
    [DataRow("number")]
    public async Task ATextClearedInOnEnterLeavesTheInput(string binding)
    {
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Binding, binding);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        Input(component).Input("5551234");
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("5551234");

        Assert.IsNull(component.Instance.Text);
        Assert.AreEqual("", Shown(component));

        await Input(component).KeyDownAsync(Key.Enter);
        Assert.IsTrue(component.Instance.Log[0].Length > "enter:".Length);
        Assert.AreEqual("enter:", component.Instance.Log[1]);
    }

    // On a server circuit, a key typed within the round trip of an Enter goes onto the old text, and is wiped from the
    // element together with it once the render of the clearing arrives.
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ATextTheClearingWipedFromTheElementIsNotCommitted(bool isStillThere)
    {
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult(isStillThere ? "55512346" : "");
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters => parameters.Add(p => p.Entered, page => page.Set(null)));

        Input(component).Input("5551234");
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("5551234");
        component.Instance.Log.Clear();

        await Input(component).InputAsync(new ChangeEventArgs { Value = "55512346" });
        await Input(component).KeyDownAsync(Key.Enter);

        if (isStillThere) AssertLog(component, "value:+155512346", "change:+155512346", "enter:+155512346");
        else AssertLog(component, "enter:");
    }

    [TestMethod]
    public async Task AnEnterPressedAgainDuringTheSaveWaitsForItAndSavesNothingAgain()
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
            parameters.Add(p => p.Save, async (page, value) => { await save.Task; page.Set(value); }));

        Input(component).Input("5551234");
        var first = Input(component).KeyDownAsync(Key.Enter);
        var change = Input(component).ChangeAsync(new ChangeEventArgs { Value = "5551234" });
        var second = Input(component).KeyDownAsync(Key.Enter);
        AssertLog(component, "value:+15551234");

        save.SetResult();
        await Task.WhenAll(first, change, second);

        AssertLog(component, "value:+15551234", "change:+15551234", "enter:+15551234", "enter:+15551234");
    }

    // A country the number brings with it is handed to the page before the full Value is composed of the two: the binding
    // of the Country ahead of the Number moving, the OnCountryChange right after it.
    [TestMethod]
    [DataRow("country", "enter", null)]
    [DataRow("country", "input", null)]
    [DataRow("country", "change", null)]
    [DataRow("get-set", "enter", null)]
    [DataRow("get-set", "enter", "7911123456")]
    [DataRow("get-set", "input", null)]
    [DataRow("get-set", "change", null)]
    public async Task OnEnterWaitsForTheCommitStillMovingTheCountry(string binding, string committedBy, string? retyped)
    {
        var moved = new TaskCompletionSource();
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Binding, binding);
            parameters.Add(p => p.Immediate, committedBy == "input");
            parameters.Add(p => p.CountryMoved, moved.Task);
        });
        var typed = new ChangeEventArgs { Value = "+447911123456" };

        var commit = Input(component).InputAsync(typed);
        if (committedBy == "enter") commit = Input(component).KeyDownAsync(Key.Enter);
        if (committedBy == "change") commit = Input(component).ChangeAsync(typed);
        Assert.IsFalse(commit.IsCompleted);

        if (retyped is not null) Input(component).Input(retyped);
        var key = Input(component).KeyDownAsync(Key.Enter);
        Assert.IsFalse(component.Instance.Log.Any(l => l.StartsWith("enter:")));

        moved.SetResult();
        await Task.WhenAll(commit, key);

        var enters = component.Instance.Log.Where(l => l.StartsWith("enter:")).ToList();
        Assert.HasCount(committedBy == "enter" ? 2 : 1, enters);
        Assert.IsTrue(enters.All(l => l == "enter:+447911123456"), string.Join(" | ", component.Instance.Log));
    }

    [TestMethod]
    public async Task OnEnterIsRaisedWhenTheSaveRemovesTheField()
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
            parameters.Add(p => p.Changed, async (page, _) => { await save.Task; page.Remove(); }));

        Input(component).Input("5551234");
        var key = Input(component).KeyDownAsync(Key.Enter);
        save.SetResult();
        await key;

        AssertLog(component, "value:+15551234", "change:+15551234", "enter:+15551234");
    }

    [TestMethod]
    public async Task AValueSetInOnKeyDownIsTheOneOnEnterReads()
    {
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
            parameters.Add(p => p.KeyPressed, (page, e) => { if (e.Key == "Enter") page.Set("+15550000"); }));

        Input(component).Input("5551234");
        await Input(component).KeyDownAsync(Key.Enter);

        Assert.AreEqual("+15550000", component.Instance.Text);
        Assert.AreEqual("enter:+15550000", component.Instance.Log[^1]);
    }

    [TestMethod]
    public async Task AnImmediateTextClearedInOnEnterIsNotPutBackByTheChangeEvent()
    {
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        Input(component).Input("5551234");
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("5551234");

        Assert.IsNull(component.Instance.Text);
        Assert.AreEqual("", Shown(component));
        Assert.AreEqual(1, component.Instance.Log.Count(l => l.StartsWith("value:")));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ACountryPickedByHandIsKept(bool immediate)
    {
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Immediate, immediate);
            parameters.Add(p => p.InitialText, immediate ? null : "+447911123456");
        });

        Input(component).Input("+447911123456");
        if (immediate is false) Input(component).Change("+447911123456");
        Assert.AreEqual("GB", component.Instance.Input!.Country?.Iso2);

        await component.InvokeAsync(() => component.Instance.Input!.SelectCountryAsync(BitCountries.UnitedStates));
        await Input(component).KeyDownAsync(Key.Enter);

        Assert.AreEqual("US", component.Instance.Input!.Country?.Iso2);
        Assert.AreEqual("+17911123456", component.Instance.Text);
    }

    [TestMethod]
    [DataRow("+15551234")]
    [DataRow("5551234 ")]
    public async Task AnEnterPressedAgainReportsTheEditOnce(string typed)
    {
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters => parameters.Add(p => p.InitialText, "+15551234"));

        Input(component).Input(typed);
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change(typed);
        await Input(component).KeyDownAsync(Key.Enter);

        Assert.IsLessThanOrEqualTo(1, component.Instance.Log.Count(l => l.StartsWith("change:")));
        Assert.AreEqual(2, component.Instance.Log.Count(l => l == "enter:+15551234"));
    }

    [TestMethod]
    public async Task ANumberSentWhileItsLayoutIsWrittenIsNotCommittedAfterIt()
    {
        var layout = Context.JSInterop.SetupVoid(i => i.Identifier.EndsWith("setInputValue", System.StringComparison.OrdinalIgnoreCase));
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Strict, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        var input = Input(component).InputAsync(new ChangeEventArgs { Value = "555x1234" });
        Assert.IsFalse(input.IsCompleted);
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("555x1234");
        layout.SetVoidResult();
        await input;

        AssertLog(component, "value:+15551234", "change:+15551234", "enter:+15551234");
        Assert.AreEqual("", Shown(component));
    }
    // A key typed while the script writing the layout of the one before it still runs.
    [TestMethod]
    public async Task AKeyTypedWhileTheOneBeforeItIsLaidOutIsCommitted()
    {
        var layout = Context.JSInterop.SetupVoid(i => i.Identifier.EndsWith("setInputValue", System.StringComparison.OrdinalIgnoreCase));
        var component = RenderComponent<BitPhoneInputOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Strict, true);
            parameters.Add(p => p.Immediate, true);
        });

        var first = Input(component).InputAsync(new ChangeEventArgs { Value = "555x1" });
        var second = Input(component).InputAsync(new ChangeEventArgs { Value = "555x12" });
        Assert.IsFalse(first.IsCompleted || second.IsCompleted);
        layout.SetVoidResult();
        await Task.WhenAll(first, second);

        Assert.AreEqual("+155512", component.Instance.Text);
    }
}
