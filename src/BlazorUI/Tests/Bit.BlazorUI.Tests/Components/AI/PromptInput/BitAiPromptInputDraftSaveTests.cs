using System;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.PromptInput;

/// <summary>
/// When the composer writes its draft to the session storage: what is typed at most once per interval of half a second,
/// with whatever the text is by then, rather than once per keystroke - a round trip each under Blazor Server - and what
/// is waiting at once as the focus leaves, the draft key changes or the composer goes. The interval runs on the clock
/// registered with the app (a <see cref="TimeProvider"/>), which these tests advance.
/// </summary>
[TestClass]
public class BitAiPromptInputDraftSaveTests : BitAiTestBase
{
    private const string WriteDraft = "BitBlazorUI.AiPromptInput.writeDraft";
    private const string ClearDraft = "BitBlazorUI.AiPromptInput.clearDraft";

    private static readonly FieldInfo _scheduled =
        typeof(BitAiPromptInput).GetField("_draftSaveScheduled", BindingFlags.NonPublic | BindingFlags.Instance)!;

    private readonly FakeTimeProvider _clock = new();

    private IRenderedComponent<BitAiPromptInput> Composer()
    {
        Context.Services.AddSingleton<TimeProvider>(_clock);

        return RenderComponent<BitAiPromptInput>(p => p.Add(c => c.DraftKey, "k"));
    }

    private string?[] Writes() => Context.JSInterop.Invocations[WriteDraft].Select(i => (string?)i.Arguments[1]).ToArray();

    // Moves the clock on, and waits for the write it makes due, if any, to have been made.
    private void Advance(IRenderedComponent<BitAiPromptInput> composer, int milliseconds)
    {
        _clock.Advance(TimeSpan.FromMilliseconds(milliseconds));

        Assert.IsTrue(SpinWait.SpinUntil(() => (bool)_scheduled.GetValue(composer.Instance)! is false, TimeSpan.FromSeconds(10)));
    }

    [TestMethod]
    public void TypingWritesTheDraftOncePerIntervalWithWhatWasTypedByThen()
    {
        var composer = Composer();

        composer.Find("textarea").Input("a");
        composer.Find("textarea").Input("ab");
        composer.Find("textarea").Input("abc");
        Assert.IsEmpty(Writes());

        Advance(composer, 500);
        CollectionAssert.AreEqual(new[] { "abc" }, Writes());

        composer.Find("textarea").Input("abcd");
        _clock.Advance(TimeSpan.FromMilliseconds(499));
        Assert.HasCount(1, Writes());

        Advance(composer, 1);
        CollectionAssert.AreEqual(new[] { "abc", "abcd" }, Writes());
    }

    // Under Blazor Server a write is a round trip, which keystrokes can arrive during: what they typed is written next.
    [TestMethod]
    public void WhatIsTypedWhileAWriteIsOnItsWayIsWrittenNext()
    {
        // bUnit answers a void call at once, so a runtime of the test's own holds the writes back until it lets them go.
        var runtime = new HoldingJsRuntime(Context.JSInterop.JSRuntime);
        Context.Services.AddSingleton<IJSRuntime>(runtime);
        var composer = Composer();

        composer.Find("textarea").Input("a");
        _clock.Advance(TimeSpan.FromMilliseconds(500));
        composer.WaitForAssertion(() => Assert.HasCount(1, Writes()));
        Assert.IsTrue((bool)_scheduled.GetValue(composer.Instance)!, "The write of 'a' is not on its way.");

        composer.Find("textarea").Input("ab");
        runtime.Release();

        for (var i = 0; i < 100 && Writes().Length < 2; i++)
        {
            _clock.Advance(TimeSpan.FromMilliseconds(500));
            Thread.Sleep(10);
        }

        CollectionAssert.AreEqual(new[] { "a", "ab" }, Writes());
    }

    private sealed class HoldingJsRuntime(IJSRuntime inner) : IJSRuntime
    {
        private readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public void Release() => _released.TrySetResult();

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public async ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            var result = await inner.InvokeAsync<TValue>(identifier, cancellationToken, args);
            if (identifier == WriteDraft) await _released.Task;
            return result;
        }
    }

    [TestMethod]
    public void WhatWasTypedIsWrittenAtOnceAsTheFocusLeavesAndOnlyOnce()
    {
        var composer = Composer();

        composer.Find("textarea").Input("typed");
        composer.Find("textarea").Blur();
        CollectionAssert.AreEqual(new[] { "typed" }, Writes());

        Advance(composer, 500);
        CollectionAssert.AreEqual(new[] { "typed" }, Writes());
    }

    // The draft of a prompt sent is cleared, and nothing typed before it is written back after.
    [TestMethod]
    public void ASentPromptLeavesItsDraftCleared()
    {
        var composer = Composer();

        composer.Find("textarea").Input("hello");
        composer.Find("textarea").KeyDown(Key.Enter);
        Assert.AreEqual("k", Context.JSInterop.VerifyInvoke(ClearDraft).Arguments[0]);

        Advance(composer, 500);
        Assert.IsEmpty(Writes());
    }

    // Emptied and then taken off its key (drafts turned off), the composer writes nothing more under the key - but what
    // was waiting is written first, or the text typed before it was emptied would stay behind as the draft of the key.
    [TestMethod]
    public void WhatWasTypedIsWrittenUnderTheOldKeyBeforeTheKeyChanges()
    {
        var composer = Composer();

        composer.Find("textarea").Input("typed");
        Advance(composer, 500);
        composer.Find("textarea").Input(string.Empty);

        composer.Render(p => p.Add(c => c.DraftKey, (string?)null));

        CollectionAssert.AreEqual(new[] { "typed", string.Empty }, Writes());
    }

    [TestMethod]
    public async Task WhatWasTypedIsWrittenAsTheComposerGoes()
    {
        var composer = Composer();

        composer.Find("textarea").Input("typed");
        await Context.DisposeComponentsAsync();

        CollectionAssert.AreEqual(new[] { "typed" }, Writes());
    }
}
