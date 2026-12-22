using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.RenderTree;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI;

/// <summary>
/// The frame clock every component asking for a render waits on (A7 of <c>docs/plans/Performance/06-ai.md</c>): the
/// components that ask within an interval are drawn together, in one render batch. Driven through a renderer of its own,
/// which counts the batches - what a Blazor Server circuit sends one message for.
/// </summary>
[TestClass]
public class BitAiFrameClockTests : BitAiTestBase
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    // A reasoning part, three tool calls and the text streaming at once: each part's view asks for a render on every
    // delta, and one tick draws them all in one batch, where each of them drew a batch of its own.
    [TestMethod]
    public async Task PartsStreamingTogetherAreDrawnInOneBatch()
    {
        var (message, appends) = StreamingMessage();
        using var renderer = await RenderAsync(message);

        foreach (var append in appends) append("first ");
        await Task.Delay(Interval * 4);

        Assert.AreEqual(1, renderer.Batches, "One batch for the five parts.");
        StringAssert.Contains(renderer.Text, "first");
    }

    // A component asking again and again before the tick is drawn once in it.
    [TestMethod]
    public async Task AComponentAskingManyTimesInAnIntervalIsDrawnOnce()
    {
        var (message, appends) = StreamingMessage();
        using var renderer = await RenderAsync(message);

        foreach (var append in appends) append("once ");
        await Task.Delay(Interval * 4);
        var once = renderer.Components;
        renderer.Reset();

        for (var i = 0; i < 3; i++)
        {
            foreach (var append in appends) append($"again{i} ");
        }
        await Task.Delay(Interval * 4);

        Assert.AreEqual(1, renderer.Batches);
        Assert.AreEqual(once, renderer.Components, "Each view drew once for its three requests.");
    }

    // What is asked for after a tick waits for the next one: a stream that goes on is drawn once an interval.
    [TestMethod]
    public async Task AStreamIsDrawnOnceAnInterval()
    {
        var (message, appends) = StreamingMessage();
        using var renderer = await RenderAsync(message);

        var until = DateTime.UtcNow + Interval * 10;
        var deltas = 0;
        while (DateTime.UtcNow < until)
        {
            foreach (var append in appends) append($"w{deltas} ");
            deltas++;
            await Task.Delay(5);
        }
        await Task.Delay(Interval * 3);

        Assert.IsGreaterThan(20, deltas);
        Assert.IsTrue(renderer.Batches is >= 4 and <= 12, $"{renderer.Batches} batches for ten intervals of {deltas} deltas.");
    }

    // A component taken off the page before its tick is not drawn by it, and nothing throws.
    [TestMethod]
    public async Task AComponentGoneBeforeItsTickIsNotDrawn()
    {
        var (message, appends) = StreamingMessage();
        using var renderer = await RenderAsync(message);

        foreach (var append in appends) append("late ");
        await renderer.Dispatcher.InvokeAsync(() => renderer.Show(false));
        renderer.Reset();

        await Task.Delay(Interval * 4);

        Assert.AreEqual(0, renderer.Batches);
        Assert.IsEmpty(renderer.Errors);
    }

    // The interval in force when a render is asked for is the one it waits: options changed on the way are followed.
    [TestMethod]
    public async Task TheIntervalInForceIsTheOneWaited()
    {
        var (message, appends) = StreamingMessage();
        using var renderer = await RenderAsync(message, TimeSpan.FromHours(1));

        foreach (var append in appends) append("slow ");
        await Task.Delay(Interval * 3);
        Assert.AreEqual(0, renderer.Batches, "An hour has not passed.");

        await renderer.Dispatcher.InvokeAsync(() => renderer.SetInterval(TimeSpan.FromMilliseconds(10)));
        renderer.Reset();

        foreach (var append in appends) append("fast ");
        await Task.Delay(Interval * 3);

        Assert.AreEqual(1, renderer.Batches);
        StringAssert.Contains(renderer.Text, "fast");
    }

    private static (BitAiMessage Message, List<Action<string>> Appends) StreamingMessage()
    {
        var message = new BitAiMessage(BitAiRole.Assistant);
        var appends = new List<Action<string>>();

        var reasoning = new BitAiReasoningPart();
        message.AddPart(reasoning);
        appends.Add(reasoning.Append);

        for (var i = 0; i < 3; i++)
        {
            var call = new BitAiToolCallPart($"call{i}", "search");
            message.AddPart(call);
            appends.Add(call.AppendArguments);
        }

        var text = new BitAiTextPart();
        message.AddPart(text);
        appends.Add(text.Append);

        return (message, appends);
    }

    private async Task<CountingRenderer> RenderAsync(BitAiMessage message, TimeSpan? interval = null)
    {
        Interactive();

        var renderer = new CountingRenderer(Services);
        var host = new Host { Message = message, Options = BitAiUiOptions.Default with { RenderInterval = interval ?? Interval } };
        await renderer.Dispatcher.InvokeAsync(() => renderer.Start(host));
        await Task.Delay(Interval * 3);
        renderer.Reset();
        return renderer;
    }

    private sealed class Host : ComponentBase
    {
        public BitAiMessage Message = default!;
        public BitAiUiOptions Options = default!;
        public bool Shown = true;

        public void Refresh() => StateHasChanged();

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            if (Shown is false) return;

            builder.OpenComponent<BitAiOptionsProvider>(0);
            builder.AddComponentParameter(1, nameof(BitAiOptionsProvider.UiOptions), Options);
            builder.AddComponentParameter(2, nameof(BitAiOptionsProvider.ChildContent), (RenderFragment)(b =>
            {
                b.OpenComponent<BitAiChatMessage>(0);
                b.AddComponentParameter(1, nameof(BitAiChatMessage.Message), Message);
                b.CloseComponent();
            }));
            builder.CloseComponent();
        }
    }

    // A renderer counting the batches it is handed, and the text of the frames they carry.
    private sealed class CountingRenderer(IServiceProvider services) : Renderer(services, NullLoggerFactory.Instance)
    {
        private Host _host = default!;
        private int _batches;
        private int _components;
        private string _text = string.Empty;

        public List<Exception> Errors { get; } = [];

        public int Batches => Volatile.Read(ref _batches);

        public int Components => Volatile.Read(ref _components);

        public string Text { get { lock (Errors) return _text; } }

        public override Dispatcher Dispatcher { get; } = Dispatcher.CreateDefault();

        public Task Start(Host host)
        {
            _host = host;
            return RenderRootComponentAsync(AssignRootComponentId(host), ParameterView.Empty);
        }

        public void Show(bool shown)
        {
            _host.Shown = shown;
            _host.Refresh();
        }

        public void SetInterval(TimeSpan interval)
        {
            _host.Options = _host.Options with { RenderInterval = interval };
            _host.Refresh();
        }

        public void Reset()
        {
            Volatile.Write(ref _batches, 0);
            Volatile.Write(ref _components, 0);
            lock (Errors) _text = string.Empty;
        }

        protected override void HandleException(Exception exception)
        {
            lock (Errors) Errors.Add(exception);
        }

        protected override Task UpdateDisplayAsync(in RenderBatch batch)
        {
            Interlocked.Increment(ref _batches);
            Interlocked.Add(ref _components, batch.UpdatedComponents.Count);

            var frames = batch.ReferenceFrames;
            var text = new System.Text.StringBuilder();
            for (var i = 0; i < frames.Count; i++)
            {
                if (frames.Array[i].FrameType is RenderTreeFrameType.Text or RenderTreeFrameType.Markup) text.Append(frames.Array[i].TextContent);
            }

            lock (Errors) _text += text;
            return Task.CompletedTask;
        }
    }
}
