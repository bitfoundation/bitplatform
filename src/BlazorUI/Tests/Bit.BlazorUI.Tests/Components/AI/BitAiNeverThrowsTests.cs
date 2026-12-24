using System;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI;

/// <summary>
/// The AI components behave like the HTML elements they stand beside (see "A component never throws" in
/// src/BlazorUI/CLAUDE.md): a parameter left out, a value out of range or what a model wrote that cannot be read renders
/// something, or nothing, and never takes the page down.
/// </summary>
[TestClass]
public class BitAiNeverThrowsTests : BitAiTestBase
{
    // What the model writes for a property of this type may be one its setter refuses: reading it throws an exception of
    // the type's own, which is none of the ones the serializer wraps.
    public sealed class Rating
    {
        private int _stars;

        public int Stars
        {
            get => _stars;
            set => _stars = value is >= 0 and <= 5 ? value : throw new ArgumentOutOfRangeException(nameof(value));
        }
    }

    private sealed class RatingCard : ComponentBase
    {
        [Parameter] public Rating? Rating { get; set; }
        [Parameter] public string Title { get; set; } = string.Empty;

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "class", "rating-card");
            builder.AddContent(2, Title);
            builder.CloseElement();
        }
    }

    private static JsonElement Json(string json)
    {
        using var document = JsonDocument.Parse(json);
        return document.RootElement.Clone();
    }



    [TestMethod,
        DataRow(typeof(BitAiAgentRunView)),
        DataRow(typeof(BitAiAgentStepView)),
        DataRow(typeof(BitAiArtifactPartView)),
        DataRow(typeof(BitAiArtifactView)),
        DataRow(typeof(BitAiAttachmentChip)),
        DataRow(typeof(BitAiChatMessage)),
        DataRow(typeof(BitAiCitationMarker)),
        DataRow(typeof(BitAiErrorView)),
        DataRow(typeof(BitAiForm)),
        DataRow(typeof(BitAiGenerativeUiView)),
        DataRow(typeof(BitAiImagePartView)),
        DataRow(typeof(BitAiMessageActions)),
        DataRow(typeof(BitAiMessagePartView)),
        DataRow(typeof(BitAiReasoningPartView)),
        DataRow(typeof(BitAiSourceCard)),
        DataRow(typeof(BitAiStructuredDataView)),
        DataRow(typeof(BitAiTextPartView)),
        DataRow(typeof(BitAiToolApproval)),
        DataRow(typeof(BitAiToolCallView)),
        DataRow(typeof(BitAiToolResultView))]
    public void AComponentWithoutWhatItShowsShouldRenderNothing(Type componentType)
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent(0, componentType);
            builder.CloseComponent();
        });

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    [TestMethod]
    public void AMessageTakenAwayShouldLeaveNothingAndStopFollowingTheOldOne()
    {
        var message = Assistant(new BitAiTextPart("answer"));
        var changedBefore = Subscribers(message, "Changed");
        var partChangedBefore = Subscribers(message, "PartChanged");
        var component = RenderComponent<BitAiChatMessage>(p => p.Add(c => c.Message, message));

        Assert.HasCount(1, component.FindAll("article.bit-aicms"));
        Assert.IsGreaterThan(changedBefore, Subscribers(message, "Changed"));
        Assert.IsGreaterThan(partChangedBefore, Subscribers(message, "PartChanged"));

        component.Render(p => p.Add(c => c.Message, null));

        Assert.AreEqual(string.Empty, component.Markup.Trim());

        // The message it no longer shows goes on changing without it: the view no longer listens to it.
        Assert.AreEqual(changedBefore, Subscribers(message, "Changed"));
        Assert.AreEqual(partChangedBefore, Subscribers(message, "PartChanged"));

        message.AddPart(new BitAiTextPart("more"));

        Assert.AreEqual(string.Empty, component.Markup.Trim());

        // Handed back, the very same message is drawn again: what the view drew last is nothing, not that message.
        component.Render(p => p.Add(c => c.Message, message));

        Assert.HasCount(1, component.FindAll("article.bit-aicms"));
    }

    private static int Subscribers(object target, string eventName) =>
        ((Delegate?)target.GetType()
            .GetField(eventName, System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
            .GetValue(target))?.GetInvocationList().Length ?? 0;

    [TestMethod]
    public void APartViewWithoutItsMessageShouldRenderNothing()
    {
        var component = RenderComponent<BitAiMessagePartView>(p => p.Add(c => c.Part, new BitAiTextPart("answer")));

        Assert.AreEqual(string.Empty, component.Markup.Trim());
    }

    [TestMethod]
    public void ATextPartWithoutItsMessageShouldShowItsTextWithoutCitations()
    {
        var component = RenderComponent<BitAiTextPartView>(p => p.Add(c => c.Part, new BitAiTextPart("answer")));

        StringAssert.Contains(component.Find(".bit-aitpv").TextContent, "answer");
    }

    [TestMethod]
    public void AMessageListWithoutAConversationShouldBeAnEmptyOne()
    {
        var component = RenderComponent<BitAiMessageList>(p => p
            .Add(c => c.EmptyTemplate, b => b.AddMarkupContent(0, "<p class=\"empty\">nothing yet</p>")));

        Assert.HasCount(1, component.FindAll(".bit-aimsl .empty"));
        Assert.IsEmpty(component.FindAll("article"));
    }

    [TestMethod]
    public void ADataTableWithoutRowsShouldBeAnEmptyTable()
    {
        var component = RenderComponent<BitAiDataTable>();

        Assert.HasCount(1, component.FindAll(".bit-aidtb table"));
        Assert.IsEmpty(component.FindAll("th"));
        Assert.IsEmpty(component.FindAll("tbody tr"));
    }

    [TestMethod]
    public void ADataTableOfADisposedDocumentShouldBeAnEmptyTableReportedOnce()
    {
        var log = TestMisuseLog.AddTo(Services);
        var document = JsonDocument.Parse("""[{"a":1}]""");
        var rows = document.RootElement;
        document.Dispose();

        var component = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, rows));
        component.Render(p => p.Add(c => c.Rows, rows));

        Assert.IsEmpty(component.FindAll("tbody tr"));
        Assert.HasCount(1, log.Warnings.Where(w => w.StartsWith("BitAiDataTable:", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void AClockIntervalNoTimerCanKeepShouldFallBackToTheDefault()
    {
        var run = new BitAiAgentRun();
        run.SetStatus(BitAiAgentRunStatus.Running);

        var component = RenderComponent<BitAiAgentRunView>(p => p
            .Add(c => c.Run, run)
            .Add(c => c.ClockInterval, TimeSpan.FromSeconds(-5)));

        Assert.HasCount(1, component.FindAll(".bit-aiarv"));
    }

    [TestMethod]
    public void APropertyWhoseTypeRefusesWhatTheModelWroteShouldBeReportedAndSkipped()
    {
        var registration = Generative.Register<RatingCard>("rating_card");

        var result = BitAiGenerativePropsBinder.Bind(registration, Json("""{"title":"Ada","rating":{"stars":9}}"""));

        Assert.AreEqual("Ada", result.Parameters["Title"]);
        Assert.IsFalse(result.Parameters.ContainsKey("Rating"));
        Assert.IsTrue(result.Failures.Any(f => f.PropertyName == "rating" && f.Kind is BitAiGenerativeBindErrorKind.Unreadable));

        // The view renders the card without it rather than an exception out of its render.
        var part = new BitAiGenerativeUiPart("rating_card");
        part.SetProps(Json("""{"title":"Ada","rating":{"stars":9}}"""));
        part.Complete();

        var view = RenderComponent<BitAiGenerativeUiView>(p => p.Add(c => c.Part, part));

        Assert.AreEqual("Ada", view.Find(".rating-card").TextContent);
    }

    [TestMethod]
    public void TheRendererLookupsShouldFindNothingForWhatIsNotThere()
    {
        var renderers = new BitAiRendererRegistry();

        Assert.IsNull(renderers.FindPart(null!));
        Assert.IsNull(renderers.FindTool(null!));
        Assert.IsNull(renderers.FindArtifact(default));
    }

    [TestMethod]
    public void MeasuringNoConversationShouldReportNothing()
    {
        var (used, window) = BitAiContextMeter.Measure(null!);

        Assert.IsNull(used);
        Assert.IsNull(window);
    }

    [TestMethod]
    public async Task ReadingNoReplyAloudShouldDoNothing()
    {
        var reader = new BitAiReadAloud(Services.GetRequiredService<IJSRuntime>(), (_, _) => Task.FromResult<BitAiSpeechAudio?>(null));

        await reader.ReadAsync(null!);

        Assert.IsNull(reader.FailedMessage);
        Assert.IsFalse(reader.IsReading(null));
    }

    [TestMethod]
    public async Task APastedFileThatIsNotThereShouldStageNothing()
    {
        var composer = RenderComponent<BitAiPromptInput>();

        await composer.InvokeAsync(() => composer.Instance._OnPastedFile(null!));

        Assert.IsEmpty(composer.FindAll(".bit-aiach"));
    }
}
