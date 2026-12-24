using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Components.AI;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// The render count of a streamed AI turn in a chat: what the messages that were already finished render while a new
/// answer streams in. See <see cref="RenderCountBaselineTests"/> for how the baselines are kept.
/// </summary>
/// <remarks>
/// The components render through <c>RequestRender()</c>, coalesced on a timer, so a stream that runs free renders as
/// often as the machine's timing lets it. The transport here hands out one event at a time and the test lets the chat
/// settle (no render for <see cref="Quiet"/>) after each, so every event costs what it costs on its own and the count
/// does not depend on how busy the machine is.
/// </remarks>
[TestClass]
public class AiRenderCountBaselineTests : BitAiTestBase
{
    private const string Lower = "A fix that lowered it lowers the constant to the new number; a higher number is a render that came back.";

    private const int Deltas = 10;

    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(150);

    // A BitAiChat over a session of 20 finished messages (10 user / 10 assistant with Markdown text; the user ones are
    // drawn as plain text, so there are 10 Markdown views), Pacing off; one turn submitted and answered by a transport
    // that hands out a message start, Deltas text deltas and the completion one at a time, the chat settling after each.
    // Counted from the submit until the turn has ended and the chat has settled: the own renders of the 20 finished
    // messages' BitAiChatMessage and BitAiMarkdownView instances (the new user message and the answer are left out).
    // Before any of the views was gated the chat rendered 2 times and the message list 5, and the messages with them:
    // each finished user message 7 times and each assistant one 5 (the last one 6), each answer's Markdown view about 5
    // (121 and 51). Gated on what they draw, the Markdown views no longer render at all, and a message rendered 2 or 3
    // times - the session's generating state, which every message drew its actions from, flips twice a turn, and a user
    // message hears it itself. The count does not depend on the number of deltas, but those last renders go through
    // RequestRender, coalesced on a timer, so it was 46 to 52 from one run to the next: the messages are held to a
    // ceiling (FinishedMessagesCeiling), the Markdown views to an exact 0.
    // A reply the conversation has moved past now draws nothing of the generating state, so it no longer renders as a
    // turn starts and ends, and the chat's options reach the messages only when they are another record (BitAiCascade).
    // What is left is 21 in every run: each user message twice (its edit taken away and given back), and the reply that
    // stops being the newest once.
    private const int FinishedMessagesCeiling = 24;
    private const int FinishedMarkdownViewsBaseline = 0;

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Ai_StreamedTurnOverTwentyFinishedMessages()
    {
        Interactive();

        var transport = new SteppedTransport();
        var session = new BitAiChatSession(transport, options: new BitAiChatSessionOptions { Pacing = null });

        for (var i = 0; i < 10; i++)
        {
            session.Conversation.AddMessage(BitAiRole.User, $"Question {i}: what is **{i}**?");
            session.Conversation.AddMessage(BitAiRole.Assistant, $"Answer {i}: it is **{i}**, with `code`, a [link](https://example.com) and a list:\n\n- one\n- two\n");
        }

        var chat = RenderComponent<BitAiChat>(p => p.Add(c => c.Session, session));

        Assert.HasCount(20, chat.FindAll("article.bit-aicms"));
        using var log = RenderLog.Start(Renderer, chat);
        Assert.AreEqual(20, log.Instances(typeof(BitAiChatMessage)));
        Assert.AreEqual(10, log.Instances(typeof(BitAiMarkdownView)), "The assistant messages are drawn as Markdown, the user ones as plain text.");

        var turn = session.SubmitAsync("go");
        chat.WaitForAssertion(() => Assert.HasCount(22, chat.FindAll("article.bit-aicms")));
        await SettleAsync(chat);

        await transport.SendAsync(new BitAiMessageStartedEvent());
        await SettleAsync(chat);

        for (var i = 0; i < Deltas; i++)
        {
            await transport.SendAsync(new BitAiTextDeltaEvent($"token{i} "));
            chat.WaitForAssertion(() => StringAssert.Contains(chat.FindAll("article.bit-aicms").Last().TextContent, $"token{i}"));
            await SettleAsync(chat);
        }

        await transport.SendAsync(new BitAiMessageCompletedEvent());
        transport.Complete();
        await turn;
        chat.WaitForAssertion(() => Assert.IsNotNull(chat.Find(".bit-aicht-ftc button[title='Send']")));
        await SettleAsync(chat);

        var messageRenders = log.Of<BitAiChatMessage>();
        var viewRenders = log.Of<BitAiMarkdownView>();
        TestContext.WriteLine($"[RenderCount] streamed turn of {Deltas} deltas over 20 finished messages: finished BitAiChatMessage renders = {messageRenders}");
        TestContext.WriteLine($"[RenderCount] streamed turn of {Deltas} deltas over 20 finished messages: finished BitAiMarkdownView renders = {viewRenders}");
        TestContext.WriteLine($"[RenderCount]   per finished message, in order: {string.Join(", ", log.PerInstance(typeof(BitAiChatMessage)).Select(m => m.Renders))}");
        TestContext.WriteLine($"[RenderCount]   BitAiChat renders = {log.Of<BitAiChat>()}, BitAiMessageList renders = {log.Of<BitAiMessageList>()}");

        Assert.IsLessThanOrEqualTo(FinishedMessagesCeiling, messageRenders, $"Renders of the 20 finished messages over a streamed turn. {Lower}");
        Assert.AreEqual(FinishedMarkdownViewsBaseline, viewRenders, $"Renders of the 10 finished answers' Markdown views over a streamed turn. {Lower}");

        await session.DisposeAsync();
    }

    // A BitAiChat over the same 20 finished messages; the reader scrolls away from the newest message and back (the list's
    // scroll script reports the pin twice). Counted: the own renders of every component under the chat, the chat
    // included. Before, the chat rendered for each report - its event and its RequestRender - and with it the list, its
    // messages and what the cascades reach: 1,022 renders. Now it tells the scroll-to-latest button alone, which
    // renders as it shows and as it goes.
    private const int ScrollAwayAndBackBaseline = 2;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Ai_ScrollAwayAndBackOverTwentyFinishedMessages()
    {
        Interactive();

        var session = new BitAiChatSession(new SteppedTransport(), options: new BitAiChatSessionOptions { Pacing = null });

        for (var i = 0; i < 10; i++)
        {
            session.Conversation.AddMessage(BitAiRole.User, $"Question {i}: what is **{i}**?");
            session.Conversation.AddMessage(BitAiRole.Assistant, $"Answer {i}: it is **{i}**, with `code`, a [link](https://example.com) and a list:\n\n- one\n- two\n");
        }

        var chat = RenderComponent<BitAiChat>(p => p.Add(c => c.Session, session));
        var list = chat.FindComponent<BitAiMessageList>();
        await SettleAsync(chat);

        using var log = RenderLog.Start(Renderer, chat);

        await list.InvokeAsync(() => list.Instance._OnPinnedChange(false));
        chat.WaitForAssertion(() => Assert.IsNotNull(chat.Find(".bit-aistl")));
        await SettleAsync(chat);

        await list.InvokeAsync(() => list.Instance._OnPinnedChange(true));
        chat.WaitForAssertion(() => Assert.IsEmpty(chat.FindAll(".bit-aistl")));
        await SettleAsync(chat);

        var renders = log.Of(typeof(IComponent));
        TestContext.WriteLine($"[RenderCount] scroll away and back over 20 finished messages: renders under the chat = {renders}");
        TestContext.WriteLine($"[RenderCount]   BitAiChat = {log.Root}, BitAiMessageList = {log.Of<BitAiMessageList>()}, BitAiChatMessage = {log.Of<BitAiChatMessage>()}");

        Assert.AreEqual(ScrollAwayAndBackBaseline, renders, $"Renders under the chat for a scroll away from the newest message and back. {Lower}");

        await session.DisposeAsync();
    }

    // A BitAiChat over 10 finished answers of a fenced code block each, which its host renders again (a page that renders
    // for a reason of its own, here a new Placeholder). Counted: the own renders of the 10 code blocks' BitAiCodeBlockView.
    // Their parameters are strings and flags, which Blazor hands on only when they change, but the chat cascades its
    // options and services with IsFixed="false", which hands every component under it a pass on every render of the
    // chat. Before the blocks were gated on what they draw, each rendered for it (10).
    private const int CodeBlocksOnAChatRenderBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Ai_ChatRenderOverTenFinishedCodeBlocks()
    {
        Interactive();

        var session = new BitAiChatSession(new SteppedTransport(), options: new BitAiChatSessionOptions { Pacing = null });

        for (var i = 0; i < 10; i++)
        {
            session.Conversation.AddMessage(BitAiRole.User, $"Question {i}");
            session.Conversation.AddMessage(BitAiRole.Assistant, $"Answer {i}:\n\n```csharp\nvar x = {i};\nConsole.WriteLine(x);\n```\n");
        }

        var chat = RenderComponent<BitAiChat>(p => p.Add(c => c.Session, session));
        await SettleAsync(chat);
        Assert.HasCount(10, chat.FindComponents<BitAiCodeBlockView>());

        using var log = RenderLog.Start(Renderer, chat);

        chat.Render(p => p.Add(c => c.Session, session).Add(c => c.Placeholder, "Ask again"));
        await SettleAsync(chat);

        var renders = log.Of<BitAiCodeBlockView>();
        TestContext.WriteLine($"[RenderCount] a render of a chat over 10 finished code blocks: BitAiCodeBlockView renders = {renders}");

        Assert.AreEqual(CodeBlocksOnAChatRenderBaseline, renders, $"Renders of 10 finished code blocks on a render of the chat. {Lower}");

        await session.DisposeAsync();
    }

    // A BitAiStreamingMarkdown streaming an answer whose first 20 paragraphs are finished, each citing two sources and
    // holding a formula drawn by a registered math renderer; Deltas more words arrive in a paragraph of its own after
    // them, one render each. Counted over the deltas: the renders of the 40 citation chips of the finished paragraphs
    // (BitAiCitationMarker), and how many times the math renderer was asked to draw a formula of theirs.
    // Before, the view drew its whole document on every delta, and with it every chip (400) and every formula (200),
    // all of it for paragraphs whose blocks were the very same instances. Now each block is drawn through a host of its
    // own that renders only when its block changes.
    private const int StableChipsBaseline = 0;
    private const int StableFormulasBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Ai_StreamedTailAfterTwentyFinishedParagraphs()
    {
        var formulas = new List<string>();
        Renderers.MathRenderer = context => builder =>
        {
            formulas.Add(context.Expression);
            builder.AddContent(0, context.Expression);
        };

        var citations = new[]
        {
            new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 },
            new BitAiCitation("c2", new BitAiCitationSource("s2", "Two")) { Number = 2 },
        };

        var finished = string.Concat(Enumerable.Range(0, 20).Select(i => $"Paragraph {i} says $x_{{{i}}}$, as [1] and [2] put it.\n\n"));

        var view = RenderComponent<BitAiStreamingMarkdown>(p => p
            .Add(c => c.Text, finished + "Then")
            .Add(c => c.Streaming, true)
            .Add(c => c.Citations, citations));

        Assert.HasCount(40, view.FindComponents<BitAiCitationMarker>());
        Assert.HasCount(20, formulas);

        using var log = RenderLog.Start(Renderer, view);
        formulas.Clear();

        var text = finished + "Then";
        for (var i = 0; i < Deltas; i++)
        {
            text += $" token{i}";
            view.Render(p => p.Add(c => c.Text, text).Add(c => c.Streaming, true).Add(c => c.Citations, citations));
        }

        StringAssert.Contains(view.Markup, $"token{Deltas - 1}");

        var chips = log.Of<BitAiCitationMarker>();
        var drawn = formulas.Count;
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas after 20 finished paragraphs: BitAiCitationMarker renders = {chips}, formulas drawn = {drawn}");
        TestContext.WriteLine($"[RenderCount]   renders under the view = {log.Of(typeof(IComponent))}");

        Assert.AreEqual(StableChipsBaseline, chips, $"Renders of the finished paragraphs' 40 citation chips over {Deltas} deltas. {Lower}");
        Assert.AreEqual(StableFormulasBaseline, drawn, $"Formulas of the finished paragraphs drawn again over {Deltas} deltas. {Lower}");
    }

    // A BitAiStreamingMarkdown streaming one paragraph that holds 5 formulas drawn by a registered math renderer and 5
    // citations drawn by a registered citation renderer; Deltas more words arrive at its end, one render each. Counted
    // over the deltas: how many times either renderer was asked to draw again. The paragraph is the block still being
    // written, which the parser takes again on every delta, into new nodes, so the block hosts (BitAiMarkdownBlockHost)
    // draw it every time. Before, every formula and chip of it was handed to its renderer again on every delta (100),
    // for values that had not changed. Now each is behind a gate (BitAiRendererGate) that draws it again only when the
    // renderer, what it is handed or the view's options and parts changed.
    private const int TailRenderersBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Ai_StreamedParagraphWithFiveFormulasAndFiveChips()
    {
        var drawn = 0;
        Renderers.MathRenderer = context => builder =>
        {
            drawn++;
            builder.AddContent(0, context.Expression);
        };
        Renderers.CitationRenderer = context => builder =>
        {
            drawn++;
            builder.AddContent(0, context.Citation.Number);
        };

        var citations = Enumerable.Range(1, 5)
                                  .Select(i => new BitAiCitation($"c{i}", new BitAiCitationSource($"s{i}", $"Source {i}")) { Number = i })
                                  .ToArray();

        var text = string.Concat(Enumerable.Range(1, 5).Select(i => $"Step {i} gives $y_{{{i}}}$ [{i}]. "));

        var view = RenderComponent<BitAiStreamingMarkdown>(p => p
            .Add(c => c.Text, text)
            .Add(c => c.Streaming, true)
            .Add(c => c.Citations, citations));

        Assert.AreEqual(10, drawn);

        drawn = 0;
        for (var i = 0; i < Deltas; i++)
        {
            text += $" token{i}";
            view.Render(p => p.Add(c => c.Text, text).Add(c => c.Streaming, true).Add(c => c.Citations, citations));
        }

        StringAssert.Contains(view.Markup, $"token{Deltas - 1}");
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas of a paragraph with 5 formulas and 5 chips: renderers asked to draw = {drawn}");

        Assert.AreEqual(TailRenderersBaseline, drawn, $"Formulas and chips of the paragraph being written drawn again over {Deltas} deltas. {Lower}");
    }

    // A BitAiStreamingMarkdown streaming a list of 100 items, each but the last citing a source; Deltas more words arrive
    // in the last item, one render each. Counted over the deltas: the renders of the 99 citation chips of the items
    // before the last (BitAiCitationMarker), and the renders of every component under the view.
    // Before, the list was the block still being written, parsed again whole on every delta into new items, and its
    // host drew every item again, every chip with it (990), for items the text had moved on from. Now the items the
    // text has moved on from are kept as the same instances (BitAiBlockReuse), and each is drawn through a host of its
    // own.
    private const int StreamedListChipsBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Ai_StreamedLastItemOfAHundredItemList()
    {
        var citations = new[] { new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 } };
        var items = string.Concat(Enumerable.Range(1, 99).Select(i => $"{i}. Step {i} is done, as [1] says.\n"));
        var text = "The steps:\n\n" + items + "100. Last";

        var view = RenderComponent<BitAiStreamingMarkdown>(p => p
            .Add(c => c.Text, text)
            .Add(c => c.Streaming, true)
            .Add(c => c.Citations, citations));

        Assert.HasCount(99, view.FindComponents<BitAiCitationMarker>());

        using var log = RenderLog.Start(Renderer, view);

        for (var i = 0; i < Deltas; i++)
        {
            text += $" token{i}";
            view.Render(p => p.Add(c => c.Text, text).Add(c => c.Streaming, true).Add(c => c.Citations, citations));
        }

        StringAssert.Contains(view.Markup, $"token{Deltas - 1}");
        Assert.HasCount(100, view.FindAll("li"));

        var chips = log.Of<BitAiCitationMarker>();
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas in the last item of a 100-item list: BitAiCitationMarker renders = {chips}");
        TestContext.WriteLine($"[RenderCount]   renders under the view = {log.Of(typeof(IComponent))}");

        Assert.AreEqual(StreamedListChipsBaseline, chips, $"Renders of the 99 finished items' citation chips over {Deltas} deltas. {Lower}");
    }

    // The same for a table of 100 rows and a quote of 100 paragraphs, each but the last citing a source; Deltas more words
    // arrive in the last row or paragraph. Counted over the deltas: the renders of the 99 chips before it.
    // Before, the table and the quote were parsed again whole on every delta into new rows and blocks, and drawn again
    // whole, every chip with them (990 each). Now the rows and the quote's blocks the text has moved on from are kept
    // as the same instances, and each is drawn through a host of its own.
    private const int StreamedTableChipsBaseline = 0;
    private const int StreamedQuoteChipsBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    [DataRow("table")]
    [DataRow("quote")]
    public void Ai_StreamedLastRowOfATableAndParagraphOfAQuote(string shape)
    {
        var citations = new[] { new BitAiCitation("c1", new BitAiCitationSource("s1", "One")) { Number = 1 } };
        var text = shape == "table"
            ? "The steps:\n\n| Step | Note |\n|---|---|\n" + string.Concat(Enumerable.Range(1, 99).Select(i => $"| {i} | done, as [1] says |\n")) + "| 100 | Last"
            : "The steps:\n\n" + string.Concat(Enumerable.Range(1, 99).Select(i => $"> Step {i} is done, as [1] says.\n>\n")) + "> Last";

        var view = RenderComponent<BitAiStreamingMarkdown>(p => p
            .Add(c => c.Text, text)
            .Add(c => c.Streaming, true)
            .Add(c => c.Citations, citations));

        Assert.HasCount(99, view.FindComponents<BitAiCitationMarker>());

        using var log = RenderLog.Start(Renderer, view);

        for (var i = 0; i < Deltas; i++)
        {
            text += $" token{i}";
            view.Render(p => p.Add(c => c.Text, text).Add(c => c.Streaming, true).Add(c => c.Citations, citations));
        }

        StringAssert.Contains(view.Markup, $"token{Deltas - 1}");

        var chips = log.Of<BitAiCitationMarker>();
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas in the last {(shape == "table" ? "row of a 100-row table" : "paragraph of a 100-paragraph quote")}: BitAiCitationMarker renders = {chips}");
        TestContext.WriteLine($"[RenderCount]   renders under the view = {log.Of(typeof(IComponent))}");

        Assert.AreEqual(shape == "table" ? StreamedTableChipsBaseline : StreamedQuoteChipsBaseline, chips, $"Renders of the 99 finished chips over {Deltas} deltas. {Lower}");
    }

    // A BitAiMessageList with a MessageTemplate over 20 finished messages and a reply; Deltas more words are appended to
    // the reply, the list settling after each. Counted over the deltas: how often the template is drawn for the 20
    // finished messages.
    // Before, the list drew every template again for each render a token asked for: the region carrying the template's
    // key was handed a new fragment each time and had no ShouldRender. Now a template is drawn again only when its
    // message, the version of it, whether it is the newest or the list's epoch changed, and a token moves none of those
    // but the reply's version.
    private const int FinishedTemplatesBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Ai_TokensUnderAMessageTemplateOverTwentyFinishedMessages()
    {
        Interactive();

        var conversation = new BitAiConversation();
        for (var i = 0; i < 10; i++)
        {
            conversation.AddMessage(BitAiRole.User, $"Question {i}");
            conversation.AddMessage(BitAiRole.Assistant, $"Answer {i}");
        }

        var reply = new BitAiMessage(BitAiRole.Assistant);
        var text = reply.AddPart(new BitAiTextPart("Once"));
        conversation.AddMessage(reply);

        var drawn = new Dictionary<BitAiMessage, int>(ReferenceEqualityComparer.Instance);
        var list = RenderComponent<BitAiMessageList>(p => p
            .Add(c => c.Conversation, conversation)
            .Add(c => c.MessageTemplate, message => builder =>
            {
                drawn[message] = drawn.GetValueOrDefault(message) + 1;
                builder.AddContent(0, message.GetText());
            }));

        await SettleAsync(list);
        var finished = conversation.Messages.Where(m => ReferenceEquals(m, reply) is false).ToArray();
        var before = finished.Sum(m => drawn.GetValueOrDefault(m));

        for (var i = 0; i < Deltas; i++)
        {
            text.Append($" token{i}");
            list.WaitForAssertion(() => StringAssert.Contains(list.Markup, $"token{i}"));
            await SettleAsync(list);
        }

        var draws = finished.Sum(m => drawn.GetValueOrDefault(m)) - before;
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas under a MessageTemplate over 20 finished messages: finished templates drawn = {draws}");
        TestContext.WriteLine($"[RenderCount]   the reply's template drawn = {drawn[reply]}, BitAiMessageList renders = {list.RenderCount}");

        Assert.AreEqual(FinishedTemplatesBaseline, draws, $"Draws of the 20 finished messages' templates over {Deltas} deltas. {Lower}");
    }

    // A BitAiChatMessage holding a reasoning part and a tool call; Deltas words are appended to the reasoning, then Deltas
    // pieces to the call's arguments, the message settling after each. Counted over the deltas: the renders of the two
    // part views (BitAiMessagePartView) and of the views they host (BitAiReasoningPartView, BitAiToolCallView).
    // Before, both the part view and the view it hosts listened to the part, each on a timer of its own, so a change
    // drew the hosted view twice - once handed the part again by the part view, once on its own. Now the change is left
    // to the hosted view: the part view does not listen to a reasoning part, and draws a tool call again only when the
    // options hide or show it.
    private const int StreamedPartViewsBaseline = 0;
    private const int StreamedHostedViewsBaseline = 2 * Deltas;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Ai_StreamedReasoningAndToolArguments()
    {
        Interactive();

        var reasoning = new BitAiReasoningPart();
        reasoning.Append("Thinking");
        var call = new BitAiToolCallPart("c1", "search");
        var message = new BitAiMessage(BitAiRole.Assistant);
        message.AddPart(reasoning);
        message.AddPart(call);

        var view = RenderComponent<BitAiChatMessage>(p => p.Add(c => c.Message, message));
        Assert.HasCount(1, view.FindComponents<BitAiReasoningPartView>());
        Assert.HasCount(1, view.FindComponents<BitAiToolCallView>());
        await SettleAsync(view);

        using var log = RenderLog.Start(Renderer, view);

        for (var i = 0; i < Deltas; i++)
        {
            reasoning.Append($" step{i}");
            await SettleAsync(view);
        }

        for (var i = 0; i < Deltas; i++)
        {
            call.AppendArguments(i == 0 ? "{\"q\":\"" : "x");
            await SettleAsync(view);
        }

        var partViews = log.Of<BitAiMessagePartView>();
        var hostedViews = log.Of<BitAiReasoningPartView>() + log.Of<BitAiToolCallView>();
        TestContext.WriteLine($"[RenderCount] {Deltas} reasoning deltas and {Deltas} argument deltas: BitAiMessagePartView renders = {partViews}");
        TestContext.WriteLine($"[RenderCount]   BitAiReasoningPartView renders = {log.Of<BitAiReasoningPartView>()}, BitAiToolCallView renders = {log.Of<BitAiToolCallView>()}, BitAiChatMessage renders = {log.Of<BitAiChatMessage>()}");

        Assert.AreEqual(StreamedPartViewsBaseline, partViews, $"Renders of the two part views over {2 * Deltas} deltas. {Lower}");
        Assert.AreEqual(StreamedHostedViewsBaseline, hostedViews, $"Renders of the reasoning and tool call views over {2 * Deltas} deltas: one per delta. {Lower}");
    }

    // A streaming BitAiChatMessage holding a reasoning part, a Markdown answer and a tool call; Deltas usage reports
    // arrive (the metadata of the message merged, as the stream processor does for a provider reporting usage with every
    // chunk), the message settling after each. Counted: the renders of every component under the message, itself
    // included. Before, every merge raised the message's Changed, which re-rendered the message and handed every part
    // view its part again. Now nothing renders for a merge while the message is busy: what reads the metadata is its
    // actions, which it has none of until it is done.
    private const int UsageReportsBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Ai_UsageReportedWithEveryChunkOfAStreamingReply()
    {
        Interactive();

        var reasoning = new BitAiReasoningPart();
        reasoning.Append("Thinking");
        var message = new BitAiMessage(BitAiRole.Assistant);
        message.AddPart(reasoning);
        message.AddPart(new BitAiTextPart("The answer, with **bold**, `code` and a list:\n\n- one\n- two\n"));
        message.AddPart(new BitAiToolCallPart("c1", "search"));
        message.SetStatus(BitAiMessageStatus.Streaming);

        var view = RenderComponent<BitAiChatMessage>(p => p
            .Add(c => c.Message, message)
            .AddCascadingValue(new BitAiUiOptions { ShowUsage = true }));
        await SettleAsync(view);

        using var log = RenderLog.Start(Renderer, view);

        for (var i = 1; i <= Deltas; i++)
        {
            message.MergeMetadata(new BitAiGenerationMetadata { Usage = new BitAiTokenUsage { InputTokens = 100, OutputTokens = i } });
            await SettleAsync(view);
        }

        var renders = log.Of(typeof(IComponent));
        TestContext.WriteLine($"[RenderCount] {Deltas} usage reports while a reply streams: renders under the message = {renders}");
        TestContext.WriteLine($"[RenderCount]   BitAiChatMessage = {log.Of<BitAiChatMessage>()}, BitAiMessagePartView = {log.Of<BitAiMessagePartView>()}");

        Assert.AreEqual(UsageReportsBaseline, renders, $"Renders under a streaming message over {Deltas} usage reports. {Lower}");
    }

    // A BitAiDataTable of 100 rows (4 fields each) streaming in: Deltas more characters arrive in the last row's note, each
    // parsed as the structured part parses it (BitAiPartialJson.TryParse) and handed to the table as a new element, one
    // render each. Counted over the deltas: the rows drawn again, as the renders of the regions of 32 rows they are drawn in.
    // Before, the rows were no components: the table read every cell of every row again on each render - each delta
    // read and diffed all 100 rows, 1,000 over the deltas. Now a row whose JSON is what it was is kept with its cells
    // and drawn in a region with the rows beside it, so a delta draws the last region: 4 rows here. The table is
    // built with one region, which the first change splits into these: it is made before the count starts.
    private const int StreamedRowsBaseline = Deltas;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Ai_StreamedLastRowOfAHundredRowTable()
    {
        var json = "[" + string.Join(",", Enumerable.Range(1, 99).Select(i => $$"""{"id":{{i}},"name":"Item {{i}}","score":{{i * 1.5}},"note":"done"}""")) +
                   """,{"id":100,"name":"Item 100","score":150,"note":"Last""";

        var table = RenderComponent<BitAiDataTable>(p => p.Add(c => c.Rows, BitAiPartialJson.TryParse(json)!.Value));
        json += " words";
        table.Render(p => p.Add(c => c.Rows, BitAiPartialJson.TryParse(json)!.Value));
        Assert.HasCount(100, table.FindAll("tbody tr"));

        var region = typeof(BitAiDataTable).Assembly.GetType("Bit.BlazorUI.BitAiKeyedRegion")!;
        using var log = RenderLog.Start(Renderer, table);

        for (var i = 0; i < Deltas; i++)
        {
            json += $" t{i}";
            var rows = BitAiPartialJson.TryParse(json)!.Value;
            table.Render(p => p.Add(c => c.Rows, rows));
        }

        StringAssert.Contains(table.FindAll("tbody tr")[99].TextContent, $"t{Deltas - 1}");

        var drawn = log.Of(region);
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas in the last row of a 100-row table: regions of rows drawn = {drawn}");
        TestContext.WriteLine($"[RenderCount]   BitAiDataTable renders = {log.Of<BitAiDataTable>()}");

        Assert.AreEqual(StreamedRowsBaseline, drawn, $"Regions of rows of the table drawn over {Deltas} deltas. {Lower}");
    }

    // A CSV artifact of 100 rows whose last row streams in: before, every render split the whole content again and drew
    // every row - the rows were no components - 1,000 rows over the deltas. Now the rows that ended in a line break are
    // kept, and drawn in regions of 32 rows, so a delta draws the last region: 4 rows here. As above, the first change,
    // which splits the one region the table was built with into these, is made before the count starts.
    private const int StreamedCsvRowsBaseline = Deltas;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Ai_StreamedLastRowOfAHundredRowCsvArtifact()
    {
        var artifact = new BitAiConversation().GetOrAddArtifact("a1", BitAiArtifactKind.Table, "Items");
        artifact.Append("id,name,score,note\n" + string.Concat(Enumerable.Range(1, 99).Select(i => $"{i},Item {i},{i * 3},done\n")) + "100,Item 100,300,Last");

        var view = RenderComponent<BitAiArtifactView>(p => p.Add(c => c.Artifact, artifact));
        artifact.Append(" words");
        view.Render(p => p.Add(c => c.Artifact, artifact));
        Assert.HasCount(100, view.FindAll("tbody tr"));

        var region = typeof(BitAiArtifactView).Assembly.GetType("Bit.BlazorUI.BitAiKeyedRegion")!;
        using var log = RenderLog.Start(Renderer, view);

        for (var i = 0; i < Deltas; i++)
        {
            artifact.Append($" t{i}");
            view.Render(p => p.Add(c => c.Artifact, artifact));
        }

        StringAssert.Contains(view.FindAll("tbody tr")[99].TextContent, $"t{Deltas - 1}");

        var drawn = log.Of(region);
        TestContext.WriteLine($"[RenderCount] {Deltas} deltas in the last row of a 100-row CSV artifact: regions of rows drawn = {drawn}");

        Assert.AreEqual(StreamedCsvRowsBaseline, drawn, $"Regions of rows of the CSV table drawn over {Deltas} deltas. {Lower}");
    }

    // A finished tool result holding a JSON tree, its view rendered again by its host Deltas times with the same part,
    // as every frame of a reply streaming after it does. Before, a JsonElement parameter counted as changed on every
    // pass, so the tree was drawn again each time - every node, with a new handler for every toggle, Deltas renders.
    // Now it is drawn again only for another element, a toggle or another input.
    private const int RedrawnJsonTreesBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Ai_FinishedToolResultRenderedAgainByItsHost()
    {
        var json = "{" + string.Join(",", Enumerable.Range(1, 20).Select(i => $$"""
            "group {{i}}":{"id":{{i}},"name":"Item {{i}}","done":true}
            """)) + "}";
        var part = new BitAiToolResultPart("c1", BitAiToolOutcome.Success(System.Text.Json.JsonDocument.Parse(json).RootElement.Clone()));

        var view = RenderComponent<BitAiToolResultView>(p => p.Add(c => c.Part, part));
        Assert.HasCount(21, view.FindAll("button.bit-aijsv-tgl"));

        using var log = RenderLog.Start(Renderer, view);

        for (var i = 0; i < Deltas; i++)
        {
            view.Render(p => p.Add(c => c.Part, part));
        }

        var trees = log.Of<BitAiJsonView>();
        TestContext.WriteLine($"[RenderCount] a finished tool result rendered {Deltas} times by its host: JSON tree renders = {trees}");
        TestContext.WriteLine($"[RenderCount]   BitAiToolResultView renders = {log.Of<BitAiToolResultView>()}");

        Assert.AreEqual(RedrawnJsonTreesBaseline, trees, $"Renders of the JSON tree over {Deltas} renders of its host. {Lower}");
    }

    // Waits until nothing under the chat has rendered for a while: bUnit's RenderCount of the chat moves with every
    // render under it.
    private static async Task SettleAsync(IRenderedComponent<IComponent> chat)
    {
        int before;
        do
        {
            before = chat.RenderCount;
            await Task.Delay(Quiet);
        }
        while (chat.RenderCount != before);
    }

    /// <summary>Streams what the test sends it, one event at a time.</summary>
    private sealed class SteppedTransport : IBitAiTransport
    {
        private readonly Channel<BitAiEvent> _events = Channel.CreateUnbounded<BitAiEvent>();

        public ValueTask SendAsync(BitAiEvent evt) => _events.Writer.WriteAsync(evt);

        public void Complete() => _events.Writer.Complete();

        public async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (var evt in _events.Reader.ReadAllAsync(cancellationToken))
            {
                yield return evt;
            }
        }
    }
}
