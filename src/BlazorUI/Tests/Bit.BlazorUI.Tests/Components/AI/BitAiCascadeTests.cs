using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI;

/// <summary>
/// What the chat and the options provider cascade - the options, the services, what reads aloud - is told to the
/// components reading it only when it is another instance (<c>BitAiCascade</c>), and a message draws a turn starting or
/// ending only where it draws from it. Each render of the chat (a turn starting, a turn ending) handed the options to every
/// AI component in it, and every finished reply drew itself again: in a browser running .NET, the two longest tasks of
/// a turn, 130 and 75 ms with 60 messages in the chat as it started.
/// </summary>
[TestClass]
public class BitAiCascadeTests : BitAiTestBase
{
    // A turn starting and ending draws none of the finished replies again - their parts, their actions, their copy
    // buttons - where a reply the conversation has moved past draws nothing of it.
    [TestMethod]
    public async Task ATurnDrawsNoneOfTheFinishedRepliesAgain()
    {
        Interactive();
        var transport = new HeldTransport();
        var session = new BitAiChatSession(transport, Conversation(10), new BitAiChatSessionOptions { Pacing = null });

        var chat = RenderComponent<BitAiChat>(p => p.Add(c => c.Session, session));
        var replies = chat.FindComponents<BitAiChatMessage>().Where(m => m.Instance.Message.Role.IsAssistant).ToList();
        var drawn = Drawn(replies);

        var submit = chat.InvokeAsync(() => session.SubmitAsync("And now?"));
        await transport.Started.Task;
        chat.WaitForAssertion(() => Assert.IsTrue(session.IsGenerating));
        await Task.Delay(200);

        transport.Finish.TrySetResult();
        await submit;
        chat.WaitForAssertion(() => Assert.IsFalse(session.IsGenerating));
        await Task.Delay(200);

        // The newest of them stops being the newest, which it draws (its follow-ups, its regenerate); the others draw nothing.
        var after = Drawn(replies);
        CollectionAssert.AreEqual(drawn.SkipLast(1).ToList(), after.SkipLast(1).ToList(), "A finished reply was drawn again.");
    }

    // A user message's edit is taken away while a reply is generated and given back after, as before.
    [TestMethod]
    public async Task AUserMessageStillDrawsItsEditAsATurnStartsAndEnds()
    {
        Interactive();
        var transport = new HeldTransport();
        var session = new BitAiChatSession(transport, Conversation(4), new BitAiChatSessionOptions { Pacing = null });

        var chat = RenderComponent<BitAiChat>(p => p.Add(c => c.Session, session));
        var edit = () => chat.FindAll(".bit-aicms-act button[aria-label='Edit']").First();
        Assert.IsNull(edit().GetAttribute("aria-disabled"));

        var submit = chat.InvokeAsync(() => session.SubmitAsync("And now?"));
        await transport.Started.Task;
        chat.WaitForAssertion(() => Assert.AreEqual("true", edit().GetAttribute("aria-disabled")), TimeSpan.FromSeconds(5));

        transport.Finish.TrySetResult();
        await submit;
        chat.WaitForAssertion(() => Assert.IsNull(edit().GetAttribute("aria-disabled")), TimeSpan.FromSeconds(5));
    }

    // An app's actions template may read anything of the page, the turn included, so a message drawing one is drawn as a
    // turn starts and ends, finished or not.
    [TestMethod]
    public async Task AnActionsTemplateIsDrawnAgainAsATurnStartsAndEnds()
    {
        Interactive();
        var transport = new HeldTransport();
        var session = new BitAiChatSession(transport, Conversation(4), new BitAiChatSessionOptions { Pacing = null });

        var chat = RenderComponent<BitAiChat>(p => p
            .Add(c => c.Session, session)
            .Add(c => c.MessageActionsTemplate, message => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "app-turn");
                builder.AddContent(2, session.IsGenerating ? "busy" : "idle");
                builder.CloseElement();
            }));

        var first = () => chat.FindAll(".app-turn").First().TextContent;
        Assert.AreEqual("idle", first());

        var submit = chat.InvokeAsync(() => session.SubmitAsync("And now?"));
        await transport.Started.Task;
        chat.WaitForAssertion(() => Assert.AreEqual("busy", first()), TimeSpan.FromSeconds(5));

        transport.Finish.TrySetResult();
        await submit;
        chat.WaitForAssertion(() => Assert.AreEqual("idle", first()), TimeSpan.FromSeconds(5));
    }

    // The same for a reply drawn on its own, outside a chat, and not the newest, which hears the turn from its session alone.
    [TestMethod]
    public async Task AnActionsTemplateOfAMessageOnItsOwnIsDrawnAgainAsATurnStartsAndEnds()
    {
        Interactive();
        var transport = new HeldTransport();
        var conversation = Conversation(4);
        var session = new BitAiChatSession(transport, conversation, new BitAiChatSessionOptions { Pacing = null });

        var message = RenderComponent<BitAiChatMessage>(p => p
            .Add(c => c.Message, conversation.Messages[1])
            .Add(c => c.Latest, false)
            .Add(c => c.Session, session)
            .Add(c => c.MessageActionsTemplate, _ => builder => builder.AddContent(0, session.IsGenerating ? "busy" : "idle")));

        StringAssert.Contains(message.Markup, "idle");

        var submit = message.InvokeAsync(() => session.SubmitAsync("And now?"));
        await transport.Started.Task;
        message.WaitForAssertion(() => StringAssert.Contains(message.Markup, "busy"), TimeSpan.FromSeconds(5));

        transport.Finish.TrySetResult();
        await submit;
        message.WaitForAssertion(() => StringAssert.Contains(message.Markup, "idle"), TimeSpan.FromSeconds(5));
    }

    // Another options record reaches every component of the chat, however deep; the chat's own content follows its
    // parameters under the same options.
    [TestMethod]
    public void AnotherOptionsRecordReachesEveryComponentAndTheContentFollowsItsParameters()
    {
        var session = new BitAiChatSession(new HeldTransport(), Conversation(4));

        var chat = RenderComponent<BitAiChat>(p => p
            .Add(c => c.Session, session)
            .Add(c => c.UiOptions, BitAiUiOptions.Default)
            .Add(c => c.HeaderTemplate, (RenderFragment)(b => b.AddContent(0, "first header"))));

        Assert.IsNotEmpty(chat.FindAll(".bit-aimac-act"));
        StringAssert.Contains(chat.Markup, "first header");

        chat.Render(p => p
            .Add(c => c.Session, session)
            .Add(c => c.UiOptions, BitAiUiOptions.Default)
            .Add(c => c.HeaderTemplate, (RenderFragment)(b => b.AddContent(0, "second header"))));

        StringAssert.Contains(chat.Markup, "second header");

        chat.Render(p => p
            .Add(c => c.Session, session)
            .Add(c => c.UiOptions, BitAiUiOptions.Default with { ShowMessageActions = false })
            .Add(c => c.HeaderTemplate, (RenderFragment)(b => b.AddContent(0, "second header"))));

        Assert.IsEmpty(chat.FindAll(".bit-aimac-act"));
        Assert.IsEmpty(chat.FindAll(".bit-aicms-act"));
    }

    // A render of the page around an options provider hands the options to the components in it only when they are
    // another record; the content the page hands it is drawn as it changes.
    [TestMethod]
    public void AnOptionsProviderHandsItsOptionsDownOnlyWhenTheyChange()
    {
        var options = BitAiUiOptions.Default;
        RenderFragment Content(string label) => b =>
        {
            b.AddContent(0, label);
            b.OpenComponent<BitAiCopyButton>(1);
            b.AddComponentParameter(2, nameof(BitAiCopyButton.Content), "text");
            b.CloseComponent();
        };

        var provider = RenderComponent<BitAiOptionsProvider>(p => p.Add(c => c.UiOptions, options).Add(c => c.ChildContent, Content("one")));
        var copy = provider.FindComponent<BitAiCopyButton>();
        var renders = copy.RenderCount;

        provider.Render(p => p.Add(c => c.UiOptions, options).Add(c => c.ChildContent, Content("two")));

        StringAssert.Contains(provider.Markup, "two");
        Assert.AreEqual(renders, copy.RenderCount, "The same options were handed down again.");

        provider.Render(p => p.Add(c => c.UiOptions, options with { ShowCodeCopy = false }).Add(c => c.ChildContent, Content("two")));

        Assert.IsGreaterThan(renders, copy.RenderCount, "Another options record was not handed down.");
    }

    // The cascade is the CascadingValue it hands its value to, so a provider is as many components as with a plain one.
    [TestMethod]
    public void AnOptionsProviderAddsOneComponentBesideItself()
    {
        var provider = RenderComponent<BitAiOptionsProvider>(p => p.AddChildContent<BitAiCopyButton>());

        var cascade = provider.FindComponents<IComponent>().Select(c => c.Instance).Where(c => c is CascadingValue<BitAiUiOptions>).ToList();

        Assert.HasCount(1, cascade);
        Assert.AreEqual(BitAiUiOptions.Default, ((CascadingValue<BitAiUiOptions>)cascade[0]).Value);
    }

    private static List<int> Drawn(IEnumerable<IRenderedComponent<BitAiChatMessage>> messages) =>
        [.. messages.Select(m => m.RenderCount
                               + m.FindComponents<BitAiMessagePartView>().Sum(p => p.RenderCount)
                               + m.FindComponents<BitAiMessageActions>().Sum(a => a.RenderCount)
                               + m.FindComponents<BitAiCopyButton>().Sum(c => c.RenderCount))];

    private static BitAiConversation Conversation(int count)
    {
        var conversation = new BitAiConversation();
        for (var i = 0; i < count; i++)
        {
            conversation.AddMessage(i % 2 == 0 ? BitAiRole.User : BitAiRole.Assistant, $"Message {i} with **bold** text.");
        }

        return conversation;
    }

    private sealed class HeldTransport : IBitAiTransport
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource Finish { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            yield return new BitAiMessageStartedEvent();
            Started.TrySetResult();
            yield return new BitAiTextDeltaEvent("Hello.");
            await Finish.Task.WaitAsync(cancellationToken);
            yield return new BitAiMessageCompletedEvent();
        }
    }
}
