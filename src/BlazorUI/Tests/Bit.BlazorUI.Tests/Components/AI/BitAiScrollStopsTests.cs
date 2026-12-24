using Bunit;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI;

/// <summary>
/// The .NET side of BitAiScrollStops.ts: the page is watched for the AI components' scrolling boxes (data-bit-ai-scroll)
/// only once one is drawn, so a view that draws one reports it after that render - and the first report of a runtime is
/// the one call made into the page, every later box being found by the watch it starts.
/// </summary>
[TestClass]
public class BitAiScrollStopsTests : BitAiTestBase
{
    private const string Start = "BitBlazorUI.AiScrollStops.start";

    [TestMethod]
    public void TheFirstBoxOfARuntimeStartsTheWatchAndNoLaterOneCallsAgain()
    {
        var first = RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "var a = 1;"));
        Context.JSInterop.VerifyInvoke(Start, 1);

        // Drawn again, and another block of the same runtime: the watch already finds them.
        first.Render(p => p.Add(c => c.Code, "var a = 2;"));
        RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "var b = 1;"));
        RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, System.Text.Json.JsonDocument.Parse("[{\"a\":1}]").RootElement));

        Context.JSInterop.VerifyInvoke(Start, 1);
    }

    // A view whose box is drawn only some of the time reports it once it is: until then, the page is not watched for it.
    [TestMethod]
    public void AnErrorViewReportsItsDetailOnlyOnceItIsShown()
    {
        var component = RenderComponent<BitAiErrorView>(p => p.Add(c => c.Error, new BitAiError("boom") { Detail = "at Foo.Bar()" }));
        Context.JSInterop.VerifyNotInvoke(Start);

        component.Find(".bit-aierv-act button").Click();

        Context.JSInterop.VerifyInvoke(Start, 1);
    }

    [TestMethod]
    public void AnAgentStepReportsTheDetailOfItsErrorOnlyOnceItIsShown()
    {
        var step = new BitAiAgentStep("search", "Search");
        step.Start();
        step.Complete(BitAiAgentStepStatus.Failed, error: new BitAiError("boom") { Detail = "at Foo.Bar()" });

        var component = RenderComponent<BitAiAgentStepView>(p => p.Add(c => c.Step, step));
        Context.JSInterop.VerifyNotInvoke(Start);

        component.Find(".bit-aiasv-edb").Click();

        Context.JSInterop.VerifyInvoke(Start, 1);
    }

    [TestMethod]
    public void AMarkdownViewReportsATableItDrawsAndNothingElse()
    {
        var component = RenderComponent<BitAiMarkdownView>(p => p.Add(c => c.Document, BitAiMarkdownParser.Parse("Some *text*.\n\n- a list", isComplete: true)));
        Context.JSInterop.VerifyNotInvoke(Start);

        component.Render(p => p.Add(c => c.Document, BitAiMarkdownParser.Parse("| a | b |\n| --- | --- |\n| 1 | 2 |", isComplete: true)));

        Context.JSInterop.VerifyInvoke(Start, 1);
    }

    // The body of the panel is drawn only while it is open.
    [TestMethod]
    public void AReasoningPanelReportsItsBodyOnlyWhileItIsOpen()
    {
        var part = new BitAiReasoningPart("Thinking it over.");

        var component = RenderComponent<BitAiReasoningPartView>(p => p.Add(c => c.Part, part));
        Context.JSInterop.VerifyNotInvoke(Start);

        component.Find("[aria-expanded]").Click();

        Context.JSInterop.VerifyInvoke(Start, 1);
    }

    // A start that failed (a script not loaded yet, a call that timed out) is made again by the next box, rather than
    // leaving the runtime unwatched; the render it was reported from is not failed for it.
    [TestMethod]
    public void AStartThatFailedIsMadeAgainByTheNextBox()
    {
        Context.JSInterop.SetupVoid(Start).SetException(new JSException("Not loaded."));

        RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "var a = 1;"));
        RenderComponent<BitAiCodeBlockView>(p => p.Add(c => c.Code, "var b = 1;"));

        Context.JSInterop.VerifyInvoke(Start, 2);
    }
}
