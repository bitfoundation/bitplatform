using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.TextField;

/// <summary>
/// What an Enter commits of the typed text for OnEnter, and what becomes of that text around it: a value the page moves,
/// a save that takes its time, the events of the same key that follow.
/// </summary>
[TestClass]
public class BitTextFieldOnEnterTests : BunitTestContext
{
    private static AngleSharp.Dom.IElement Input(IRenderedComponent<BitTextFieldOnEnterTest> component) => component.Find(".bit-tfl-inp");

    private static string Shown(IRenderedComponent<BitTextFieldOnEnterTest> component) => Input(component).GetAttribute("value") ?? string.Empty;

    private static void AssertLog(IRenderedComponent<BitTextFieldOnEnterTest> component, params string[] expected)
        => Assert.AreEqual(string.Join(" | ", expected), string.Join(" | ", component.Instance.Log));

    private static string Count(IRenderedComponent<BitTextFieldOnEnterTest> component) => component.Find(".bit-tfl-ftr span").TextContent.Trim();

    [TestMethod]
    [DataRow("bind")]
    [DataRow("callback")]
    public async Task ATextClearedInOnEnterLeavesTheInput(string binding)
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Binding, binding);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        Input(component).Input("hello");
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("hello");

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
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult(isStillThere ? "hello6" : "");
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters => parameters.Add(p => p.Entered, page => page.Set(null)));

        Input(component).Input("hello");
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("hello");
        component.Instance.Log.Clear();

        await Input(component).InputAsync(new ChangeEventArgs { Value = "hello6" });
        await Input(component).KeyDownAsync(Key.Enter);

        if (isStillThere) AssertLog(component, "value:hello6", "change:hello6", "enter:hello6");
        else AssertLog(component, "enter:");
    }

    [TestMethod]
    public async Task AnEnterPressedAgainDuringTheSaveWaitsForItAndSavesNothingAgain()
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
            parameters.Add(p => p.Save, async (page, value) => { await save.Task; page.Set(value); }));

        Input(component).Input("hello");
        var first = Input(component).KeyDownAsync(Key.Enter);
        var change = Input(component).ChangeAsync(new ChangeEventArgs { Value = "hello" });
        var second = Input(component).KeyDownAsync(Key.Enter);
        AssertLog(component, "value:hello");

        save.SetResult();
        await Task.WhenAll(first, change, second);

        AssertLog(component, "value:hello", "change:hello", "enter:hello", "enter:hello");
    }

    [TestMethod]
    [DataRow("input")]
    [DataRow("change")]
    public async Task OnEnterWaitsForTheSaveOfACommitItDidNotStart(string committedBy)
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Immediate, committedBy == "input");
            parameters.Add(p => p.Save, async (page, value) => { await save.Task; page.Set(value); });
        });
        var typed = new ChangeEventArgs { Value = "hello" };

        var commit = Input(component).InputAsync(typed);
        if (committedBy == "change") commit = Input(component).ChangeAsync(typed);
        var key = Input(component).KeyDownAsync(Key.Enter);
        AssertLog(component, "value:hello");

        save.SetResult();
        await Task.WhenAll(commit, key);

        AssertLog(component, "value:hello", "change:hello", "enter:hello");
    }

    [TestMethod]
    public async Task AnEnterPressedAgainInAFieldMadeReadOnlyForTheSaveWaitsForIt()
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
            parameters.Add(p => p.Save, async (page, value) => { await save.Task; page.Set(value); }));

        Input(component).Input("hello");
        var first = Input(component).KeyDownAsync(Key.Enter);
        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));
        var second = Input(component).KeyDownAsync(Key.Enter);
        AssertLog(component, "value:hello");

        save.SetResult();
        await Task.WhenAll(first, second);

        AssertLog(component, "value:hello", "change:hello", "enter:hello", "enter:hello");
    }

    [TestMethod]
    public async Task OnEnterIsRaisedWhenTheSaveRemovesTheField()
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
            parameters.Add(p => p.Changed, async (page, _) => { await save.Task; page.Remove(); }));

        Input(component).Input("hello");
        var key = Input(component).KeyDownAsync(Key.Enter);
        save.SetResult();
        await key;

        AssertLog(component, "value:hello", "change:hello", "enter:hello");
    }

    [TestMethod]
    public async Task AValueSetInOnKeyDownIsTheOneOnEnterReads()
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
            parameters.Add(p => p.KeyPressed, (page, e) => { if (e.Key == "Enter") page.Set("suggestion"); }));

        Input(component).Input("hello");
        await Input(component).KeyDownAsync(Key.Enter);

        Assert.AreEqual("suggestion", component.Instance.Text);
        Assert.AreEqual("enter:suggestion", component.Instance.Log[^1]);
    }

    [TestMethod]
    public async Task AnImmediateTextClearedInOnEnterIsNotPutBackByTheChangeEvent()
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        Input(component).Input("hello");
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("hello");

        Assert.IsNull(component.Instance.Text);
        Assert.AreEqual("", Shown(component));
        Assert.AreEqual(1, component.Instance.Log.Count(l => l.StartsWith("value:")));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task AnEnterThatBreaksTheLineCommitsNothing(bool preventEnter)
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.PreventEnter, preventEnter);
            parameters.Add(p => p.Save, (page, value) => { page.Set(value?.ToUpperInvariant()); return Task.CompletedTask; });
        });
        var key = preventEnter ? Key.Enter + Key.Shift : Key.Enter;

        Input(component).Input("hello");
        await Input(component).KeyDownAsync(key);
        Assert.AreEqual("hello", Shown(component));
        AssertLog(component, "enter:");

        Input(component).Input("hello\n");
        await Input(component).KeyDownAsync(key);
        Input(component).Input("hello\n\nworld");
        Input(component).Change("hello\n\nworld");

        AssertLog(component, "enter:", "enter:", "value:hello\n\nworld", "change:hello\n\nworld");
        Assert.AreEqual("HELLO\n\nWORLD", component.Instance.Text);
    }

    [TestMethod]
    public async Task TheCounterAndTheClearButtonFollowTheTextDuringTheSave()
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
            parameters.Add(p => p.Save, async (page, value) => { await save.Task; page.Set(value); }));

        Input(component).Input("hello");
        var key = Input(component).KeyDownAsync(Key.Enter);
        await component.InvokeAsync(component.Instance.Rerender);
        Assert.AreEqual("5", Count(component));
        Assert.AreEqual(1, component.FindAll(".bit-tfl-cbt").Count);

        // What is typed on during the save is held, and counted.
        Input(component).Input("hello!");
        save.SetResult();
        await key;
        Assert.AreEqual("6", Count(component));
        Assert.AreEqual("hello!", Shown(component));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task ATextTheSaveRefusesLeavesTheInput(bool isChangeRaisedDuringTheSave)
    {
        var save = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.InitialText, "abc");
            parameters.Add(p => p.Save, async (page, value) => { await save.Task; if (value?.Length <= 3) page.Set(value); });
        });

        Input(component).Input("abcd");
        var key = Input(component).KeyDownAsync(Key.Enter);
        var change = isChangeRaisedDuringTheSave ? Input(component).ChangeAsync(new ChangeEventArgs { Value = "abcd" }) : null;
        save.SetResult();
        await key;
        await (change ?? Input(component).ChangeAsync(new ChangeEventArgs { Value = "abcd" }));

        Assert.AreEqual("abc", Shown(component));

        await Input(component).KeyDownAsync(Key.Enter);
        Assert.AreEqual(1, component.Instance.Log.Count(l => l.StartsWith("value:")));
    }

    [TestMethod]
    public async Task AnImmediateValueIsTrimmedBeforeOnEnter()
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.Immediate, true);
        });

        Input(component).Input("SAVE10 ");
        Assert.AreEqual("SAVE10 ", component.Instance.Text);

        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("SAVE10 ");

        Assert.AreEqual("enter:SAVE10", component.Instance.Log[^1]);
        Assert.AreEqual("SAVE10", Shown(component));
        Assert.AreEqual("6", Count(component));
    }

    [TestMethod]
    public async Task ATextSentWhileItsOnInputRunsIsNotCommittedAfterIt()
    {
        var typed = new TaskCompletionSource();
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Typed, typed.Task);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        var input = Input(component).InputAsync(new ChangeEventArgs { Value = "hello" });
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("hello");
        typed.SetResult();
        await input;

        AssertLog(component, "value:hello", "change:hello", "enter:hello");
        Assert.AreEqual("", Shown(component));
        Assert.AreEqual("0", Count(component));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AMaskedTextSentWhileItsLayoutIsWrittenIsNotCommittedAfterIt(bool immediate)
    {
        var layout = Context.JSInterop.SetupVoid("BitBlazorUI.TextField.setMaskedValue", _ => true);
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Mask, "##/##");
            parameters.Add(p => p.Immediate, immediate);
            parameters.Add(p => p.Entered, page => page.Set(null));
        });

        var input = Input(component).InputAsync(new ChangeEventArgs { Value = "1234" });
        await Input(component).KeyDownAsync(Key.Enter);
        Input(component).Change("1234");
        layout.SetVoidResult();
        await input;

        Assert.AreEqual(1, component.Instance.Log.Count(l => l.StartsWith("value:")));
        Assert.AreEqual("enter:12/34", component.Instance.Log[^1]);
        Assert.AreEqual("", Shown(component));
        Assert.AreEqual("0", Count(component));
    }

    [TestMethod]
    public async Task AnAutoHeightFieldIsMeasuredAgainWhenThePageClearsIt()
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
        });

        Input(component).Input("a\nb\nc");
        Input(component).Change("a\nb\nc");
        var before = Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count;

        await component.InvokeAsync(() => { component.Instance.Set(null); component.Instance.Rerender(); });

        Assert.AreEqual(before + 1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);
    }

    // Rendered without a value, the element would be emptied of the keys typed since on a server circuit.
    [TestMethod]
    public void AnImmediateFieldEmptiedByTypingIsRenderedWithAnEmptyValue()
    {
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters => parameters.Add(p => p.Immediate, true));

        Input(component).Input("a");
        Input(component).Input("");

        Assert.AreEqual("", Input(component).GetAttribute("value"));
    }
    // A key typed while the one before it still waits, for the script writing its layout or for the OnInput of the app.
    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public async Task AKeyTypedWhileTheOneBeforeItWaitsIsCommitted(bool masked)
    {
        var wait = new TaskCompletionSource();
        var layout = Context.JSInterop.SetupVoid("BitBlazorUI.TextField.setMaskedValue", _ => true);
        var component = RenderComponent<BitTextFieldOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Mask, masked ? "##/##" : null);
            parameters.Add(p => p.Typed, masked ? Task.CompletedTask : wait.Task);
        });

        var first = Input(component).InputAsync(new ChangeEventArgs { Value = "123" });
        var second = Input(component).InputAsync(new ChangeEventArgs { Value = "1234" });
        Assert.IsFalse(first.IsCompleted || second.IsCompleted);
        layout.SetVoidResult();
        wait.SetResult();
        await Task.WhenAll(first, second);

        Assert.AreEqual(masked ? "12/34" : "1234", component.Instance.Text);
    }
}
