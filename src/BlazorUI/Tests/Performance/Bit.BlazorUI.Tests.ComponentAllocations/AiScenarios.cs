using System.Text.Json;
using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The components of Bit.BlazorUI.AI over finished content: a message, a tool call, a document, and a chat of
/// <see cref="Messages"/> messages. The rebuild pass hands every instance the same content again with a new Class and
/// Style, so it is what a finished part of a conversation costs when the page around it renders. They run only when named
/// (<c>ai</c>, or one of them), with <see cref="Instances"/> instances, the chat and its list with
/// <see cref="ChatInstances"/>, unless <c>--instances</c> says otherwise.
/// </summary>
internal static class AiScenarios
{
    public const int Messages = 20;

    public const int Instances = 100;

    public const int ChatInstances = 10;

    public const string Group = "ai";

    private const string Markdown = """
        ## Bench

        A paragraph with **bold**, *italic*, `code` and [a link](https://example.com), long enough to wrap once or twice.

        - the first item
        - the second one
        - the third

        ```csharp
        var bench = Enumerable.Range(0, 10).Sum();
        ```

        | Name | Value |
        |---|---|
        | one | 1 |
        | two | 2 |
        """;

    private static readonly RenderFragment Text = builder => builder.AddContent(0, "Bench");

    private static readonly DateTimeOffset At = new(2026, 1, 15, 10, 0, 0, TimeSpan.Zero);

    private static readonly BitAiCitation Citation = new("c1", new BitAiCitationSource("s1", "Handbook") { Url = "https://example.com/handbook" }) { Number = 1 };

    private static readonly List<BitAiCitation> Citations =
        [.. Enumerable.Range(1, 5).Select(i => new BitAiCitation($"c{i}", new BitAiCitationSource($"s{i}", $"Source {i}") { Url = $"https://example.com/{i}" }) { Number = i })];

    private static readonly BitAiConversation Conversation = MakeConversation();

    private static readonly BitAiMessage Message = Conversation.Messages[1];

    private static readonly BitAiChatSession Session = new(new NoTransport(), Conversation);

    private static readonly BitAiToolCallPart ToolCall = new("call_1", "search_docs");

    private static readonly BitAiArtifact Artifact = new("a1", BitAiArtifactKind.Document, "Bench");

    private static readonly List<BitAiConversationSummary> Summaries =
        [.. Enumerable.Range(0, 50).Select(i => new BitAiConversationSummary($"conv{i}", $"Conversation {i}", At.AddHours(-i), "The last message"))];

    private static readonly List<BitAiModel> Models =
        [.. Enumerable.Range(0, 5).Select(i => new BitAiModel($"m{i}", $"Model {i}") { ContextWindow = 200_000 })];

    private static readonly BitAiFormDefinition Form = new()
    {
        Title = "Bench",
        Fields = [new BitAiFormField("name"), new BitAiFormField("city"), new BitAiFormField("notes")],
    };

    private static Scenario Of<T>(params (string Name, object? Value)[] parameters) where T : IComponent
        => new(typeof(T), parameters) { Group = Group, Instances = Instances, Ai = true };

    public static IReadOnlyList<Scenario> All { get; } =
    [
        Of<BitAiChat>(("Session", Session)) with { Label = $"BitAiChat[{Messages}]", Instances = ChatInstances },
        Of<BitAiMessageList>(("Conversation", Conversation)) with { Label = $"BitAiMessageList[{Messages}]", Instances = ChatInstances },
        Of<BitAiChatMessage>(("Message", Message), ("Conversation", Conversation)),
        Of<BitAiMessagePartView>(("Part", Message.Parts[0]), ("Message", Message)),
        Of<BitAiTextPartView>(("Part", Message.Parts[0]), ("Message", Message)),
        Of<BitAiMarkdownView>(("Document", BitAiMarkdownParser.Parse(Markdown))),
        Of<BitAiStreamingMarkdown>(("Text", Markdown)),
        Of<BitAiCodeBlockView>(("Code", "var bench = 1;"), ("Language", "csharp")),
        Of<BitAiReasoningPartView>(("Part", new BitAiReasoningPart("Thinking it through."))),
        Of<BitAiToolCallView>(("Call", ToolCall)),
        Of<BitAiToolApproval>(("Call", ToolCall)),
        Of<BitAiToolResultView>(("Part", new BitAiToolResultPart("call_1", BitAiToolOutcome.FromText("line one\nline two")))),
        Of<BitAiStructuredDataView>(("Part", new BitAiStructuredDataPart(Json("""{"name":"Ada","born":1815,"field":"math"}""")))),
        Of<BitAiJsonView>(("Value", Json("""{"name":"Ada","born":1815,"tags":["a","b","c"]}"""))),
        Of<BitAiDataTable>(("Rows", Json("[" + string.Join(",", Enumerable.Range(0, 20).Select(i => $$"""{"id":{{i}},"name":"Row {{i}}"}""")) + "]"))) with { Label = "BitAiDataTable[20]" },
        Of<BitAiGenerativeUiView>(("Part", new BitAiGenerativeUiPart("bench"))),
        Of<BitAiImagePartView>(("Part", new BitAiImagePart("https://example.com/bench.png"))),
        Of<BitAiArtifactView>(("Artifact", Artifact)),
        Of<BitAiArtifactPartView>(("Part", new BitAiArtifactPart("a1")), ("Conversation", Conversation)),
        Of<BitAiAttachmentChip>(("Attachment", new BitAiAttachment("att1", "report.pdf") { Size = 1234 })),
        Of<BitAiCitationMarker>(("Citation", Citation)),
        Of<BitAiSourceCard>(("Source", Citation.Source)),
        Of<BitAiSourceList>(("Citations", Citations)) with { Label = "BitAiSourceList[5]" },
        Of<BitAiAgentRunView>(("Run", MakeRun())),
        Of<BitAiAgentStepView>(("Step", new BitAiAgentStep("search", "Search the docs"))),
        Of<BitAiAgentStatusBadge>(),
        Of<BitAiMessageActions>(("Message", Message)),
        Of<BitAiPromptInput>(),
        Of<BitAiModelSelector>(("Models", Models), ("ModelId", "m1")),
        Of<BitAiConversationList>(("Conversations", Summaries)) with { Label = "BitAiConversationList[50]" },
        Of<BitAiContextMeter>(("Used", 50_000L), ("Model", Models[0])),
        Of<BitAiTokenUsageView>(("Usage", new BitAiTokenUsage { InputTokens = 1200, OutputTokens = 340 })),
        Of<BitAiErrorView>(("Error", new BitAiError("It failed."))),
        Of<BitAiEmptyState>(("Description", "Bench")),
        Of<BitAiForm>(("Definition", Form)),
        Of<BitAiCollapsible>(("ChildContent", Text)),
        Of<BitAiCopyButton>(("Content", "Bench")),
        Of<BitAiScrollToLatest>(),
        Of<BitAiThinkingIndicator>(),
        Of<BitAiVoiceInput>(),
        Of<BitAiRendererBoundary>(("ChildContent", Text)),
    ];

    private static BitAiConversation MakeConversation()
    {
        var conversation = new BitAiConversation("bench");
        for (var i = 0; i < Messages; i++)
        {
            conversation.AddMessage(i % 2 == 0 ? BitAiRole.User : BitAiRole.Assistant, i % 2 == 0 ? $"Question {i}" : Markdown);
        }

        return conversation;
    }

    private static BitAiAgentRun MakeRun()
    {
        var run = new BitAiAgentRun("run1", "Researcher");
        for (var i = 0; i < 5; i++) run.GetOrAddStep($"step{i}");
        return run;
    }

    private static JsonElement Json(string json) => JsonDocument.Parse(json).RootElement.Clone();

    // Nothing is ever sent: the conversations are finished ones.
    private sealed class NoTransport : IBitAiTransport
    {
        public async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            yield break;
        }
    }
}
