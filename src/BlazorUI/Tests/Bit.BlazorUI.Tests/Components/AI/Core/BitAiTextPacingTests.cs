using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.Core;

[TestClass]
public class BitAiTextPacingTests
{
    [TestMethod]
    public async Task PacingPreservesTheCompleteTextAndTheOrderOfOtherEvents()
    {
        var source = new BitAiEvent[]
        {
            new BitAiMessageStartedEvent(),
            new BitAiTextDeltaEvent("Hello there, "),
            new BitAiTextDeltaEvent("this is a longer burst of output."),
            new BitAiToolCallStartedEvent("c1", "t"),
            new BitAiTextDeltaEvent("And more after the tool."),
            new BitAiMessageCompletedEvent(),
        };

        var options = new BitAiTextPacingOptions
        {
            Interval = TimeSpan.FromMilliseconds(1),
            TargetDrain = TimeSpan.FromMilliseconds(4),
            MaxCharsPerTick = 8,
        };

        var received = new List<BitAiEvent>();
        await foreach (var evt in Replay(source).Paced(options)) received.Add(evt);

        var text = string.Concat(received.OfType<BitAiTextDeltaEvent>().Select(e => e.Delta));
        Assert.AreEqual("Hello there, this is a longer burst of output.And more after the tool.", text);

        Assert.IsExactInstanceOfType<BitAiMessageStartedEvent>(received[0]);
        Assert.IsExactInstanceOfType<BitAiMessageCompletedEvent>(received[^1]);

        var toolIndex = received.FindIndex(e => e is BitAiToolCallStartedEvent);
        var afterTool = received.Skip(toolIndex).OfType<BitAiTextDeltaEvent>().Select(e => e.Delta);
        Assert.AreEqual("And more after the tool.", string.Concat(afterTool));
    }

    [TestMethod]
    public async Task PacingSplitsABurstIntoSeveralDeltas()
    {
        var source = new BitAiEvent[] { new BitAiTextDeltaEvent(new string('x', 200)) };
        var options = new BitAiTextPacingOptions
        {
            Interval = TimeSpan.FromMilliseconds(1),
            TargetDrain = TimeSpan.FromMilliseconds(20),
            MaxCharsPerTick = 16,
        };

        var count = 0;
        await foreach (var _ in Replay(source).Paced(options)) count++;

        Assert.IsTrue(count > 1, "A 200 character burst should be released over several ticks.");
    }

    [TestMethod]
    public async Task ABurstDrainsWithinOneDrainWindowRatherThanTricklingOutItsTail()
    {
        // Nine ticks to drain: a 68 character burst goes out in nine chunks of eight at most, and the event queued
        // behind it right after them - not a tail released a character a tick as the buffer shrinks.
        var source = new BitAiEvent[] { new BitAiTextDeltaEvent(new string('x', 68)), new BitAiMessageCompletedEvent() };
        var options = new BitAiTextPacingOptions
        {
            Interval = TimeSpan.FromMilliseconds(1),
            TargetDrain = TimeSpan.FromMilliseconds(9),
        };

        var received = new List<BitAiEvent>();
        await foreach (var evt in Replay(source).Paced(options)) received.Add(evt);

        var deltas = received.OfType<BitAiTextDeltaEvent>().ToList();
        Assert.AreEqual(68, deltas.Sum(d => d.Delta.Length));
        Assert.IsLessThanOrEqualTo(9, deltas.Count, $"The burst took {deltas.Count} ticks to drain.");
        Assert.IsExactInstanceOfType<BitAiMessageCompletedEvent>(received[^1]);
    }

    // No interval, and a drain window of ten ticks: the chunks are sized by the backlog alone, with no time in them.
    private static readonly BitAiTextPacingOptions _untimed = new()
    {
        Interval = TimeSpan.Zero,
        TargetDrain = TimeSpan.FromTicks(10),
        MaxCharsPerTick = 8,
    };

    [TestMethod]
    public async Task TheCapHoldsForABacklogThatDrainsWithinFourWindowsAtIt()
    {
        // 320 characters take four windows at eight a tick.
        var received = await Receive(Replay([new BitAiTextDeltaEvent(new string('x', 320))]).Paced(_untimed));
        var deltas = Deltas(received);

        Assert.AreEqual(320, deltas.Sum(d => d.Length));
        Assert.AreEqual(40, deltas.Count);
        Assert.IsTrue(deltas.All(d => d.Length == 8), $"A chunk of {deltas.Max(d => d.Length)} went past the cap.");
    }

    [TestMethod]
    public async Task ABacklogTooLargeForFourWindowsAtTheCapIsReleasedInFour()
    {
        // 4,000 characters would take fifty windows at eight a tick, so a model writing that fast would leave the text
        // further behind for as long as it wrote: they go out in four windows instead, a hundred a tick, and the event
        // queued behind them right after.
        var received = await Receive(Replay([new BitAiTextDeltaEvent(new string('x', 4_000)), new BitAiMessageCompletedEvent()]).Paced(_untimed));
        var deltas = Deltas(received);

        Assert.AreEqual(4_000, deltas.Sum(d => d.Length));
        Assert.AreEqual(40, deltas.Count, $"The backlog took {deltas.Count} ticks to drain.");
        Assert.IsExactInstanceOfType<BitAiMessageCompletedEvent>(received[^1]);
    }

    [TestMethod]
    public async Task AChunkReleasedLateCarriesTheCharactersOfEveryIntervalSinceTheLastOne()
    {
        // Four characters a 5 ms tick (400 characters over a 500 ms window), and a consumer taking 50 ms over each chunk:
        // every chunk after the first spans ten ticks or more, so the text keeps its rate rather than going out four
        // characters a wake-up - a hundred chunks, five seconds - as it would with a timer that wakes the pacer late.
        var options = new BitAiTextPacingOptions
        {
            Interval = TimeSpan.FromMilliseconds(5),
            TargetDrain = TimeSpan.FromMilliseconds(500),
        };

        var deltas = new List<string>();
        await foreach (var evt in Replay([new BitAiTextDeltaEvent(new string('x', 400))]).Paced(options))
        {
            if (evt is not BitAiTextDeltaEvent text) continue;

            deltas.Add(text.Delta);
            await Task.Delay(50);
        }

        Assert.AreEqual(400, deltas.Sum(d => d.Length));

        // Nothing went out before the first chunk, so it spans one tick.
        Assert.AreEqual(4, deltas[0].Length);
        Assert.IsLessThanOrEqualTo(15, deltas.Count, $"The text went out in {deltas.Count} chunks.");
    }

    [TestMethod]
    public async Task TextComingAfterTheBufferRanDryStartsFromOneTick()
    {
        // The pause before the second burst is no time the pacer owes text for: its first chunk spans one tick, as the
        // first chunk of the reply did, rather than every tick of the pause.
        var options = new BitAiTextPacingOptions
        {
            Interval = TimeSpan.FromMilliseconds(5),
            TargetDrain = TimeSpan.FromMilliseconds(500),
        };

        var received = await Receive(Paused(new string('x', 8), TimeSpan.FromMilliseconds(400), new string('y', 400)).Paced(options));
        var deltas = Deltas(received);

        Assert.AreEqual(new string('x', 8) + new string('y', 400), string.Concat(deltas));
        Assert.AreEqual(new string('y', 4), deltas.First(d => d.Contains('y')));
    }

    private static async IAsyncEnumerable<BitAiEvent> Paused(string first, TimeSpan pause, string second)
    {
        yield return new BitAiTextDeltaEvent(first);
        await Task.Delay(pause);
        yield return new BitAiTextDeltaEvent(second);
    }

    [TestMethod]
    public async Task TextComingInWhileItIsReleasedComesOutWholeAndInOrder()
    {
        // Deltas of every size, surrogate pairs among them, arriving while the text before them drains: the buffer grows,
        // moves what is left of its text down to make room, and runs dry, and every character comes out once, in order.
        var random = new Random(4);
        var parts = new List<string>();
        for (var i = 0; i < 400; i++) parts.Add(RandomText(random, random.Next(1, i % 40 == 0 ? 3_000 : 120)));

        var received = await Receive(Replay(parts.Select(p => new BitAiTextDeltaEvent(p))).Paced(_untimed));
        var deltas = Deltas(received);

        Assert.AreEqual(string.Concat(parts), string.Concat(deltas));
        foreach (var delta in deltas)
        {
            Assert.IsFalse(char.IsHighSurrogate(delta[^1]), "A delta ended with half a surrogate pair.");
            Assert.IsFalse(char.IsLowSurrogate(delta[0]), "A delta started with half a surrogate pair.");
        }
    }

    [TestMethod]
    public async Task TextComingInBehindAPartlyReleasedBacklogIsKeptBehindIt()
    {
        // Each part is let in once the consumer has taken so many chunks of the one before, with text of it still to go:
        // the second fits once what is left is moved down to the start of the buffer, the third only in a larger one.
        var random = new Random(7);
        var parts = new[] { RandomText(random, 200), RandomText(random, 80), RandomText(random, 600) };
        var gates = new[] { new TaskCompletionSource(), new TaskCompletionSource() };

        var deltas = new List<string>();
        await foreach (var evt in Gated(parts, gates).Paced(_untimed))
        {
            if (evt is not BitAiTextDeltaEvent text) continue;

            deltas.Add(text.Delta);
            var gate = deltas.Count switch { 20 => gates[0], 25 => gates[1], _ => null };
            if (gate is null) continue;

            gate.SetResult();
            await Task.Delay(100);
        }

        Assert.AreEqual(string.Concat(parts), string.Concat(deltas));
    }

    private static async IAsyncEnumerable<BitAiEvent> Gated(string[] parts, TaskCompletionSource[] gates)
    {
        for (var i = 0; i < parts.Length; i++)
        {
            if (i > 0) await gates[i - 1].Task;
            yield return new BitAiTextDeltaEvent(parts[i]);
        }
    }

    private static string RandomText(Random random, int length)
    {
        var text = new StringBuilder(length + 1);
        while (text.Length < length) text.Append(random.Next(8) == 0 ? "\U0001F600" : ((char)('a' + random.Next(26))).ToString());
        return text.ToString();
    }

    private static async Task<List<BitAiEvent>> Receive(IAsyncEnumerable<BitAiEvent> stream)
    {
        var received = new List<BitAiEvent>();
        await foreach (var evt in stream) received.Add(evt);
        return received;
    }

    private static List<string> Deltas(List<BitAiEvent> received) => received.OfType<BitAiTextDeltaEvent>().Select(d => d.Delta).ToList();

    [TestMethod]
    public async Task PacingNeverSplitsASurrogatePair()
    {
        var source = new BitAiEvent[] { new BitAiTextDeltaEvent(string.Concat(Enumerable.Repeat("a\U0001F600", 20))) };
        var options = new BitAiTextPacingOptions
        {
            Interval = TimeSpan.FromMilliseconds(1),
            TargetDrain = TimeSpan.FromMilliseconds(100),
            MaxCharsPerTick = 2,
        };

        var deltas = new List<string>();
        await foreach (var evt in Replay(source).Paced(options))
        {
            if (evt is BitAiTextDeltaEvent text) deltas.Add(text.Delta);
        }

        Assert.IsTrue(deltas.Count > 1);
        foreach (var delta in deltas)
        {
            Assert.IsFalse(char.IsHighSurrogate(delta[^1]), "A delta ended with half a surrogate pair.");
            Assert.IsFalse(char.IsLowSurrogate(delta[0]), "A delta started with half a surrogate pair.");
        }
    }

    [TestMethod]
    public void PacingSettingsThatWouldStallTheStreamAreRejected()
    {
        // Zero characters per tick never drains the buffer; minus one millisecond is Task.Delay's "forever".
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BitAiTextPacingOptions { MaxCharsPerTick = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BitAiTextPacingOptions { MinCharsPerTick = 0 });
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BitAiTextPacingOptions { Interval = TimeSpan.FromMilliseconds(-1) });
    }

    [TestMethod]
    public void AMinimumAboveTheMaximumIsRejectedWhereTheSettingsAreUsed()
    {
        var inverted = new BitAiTextPacingOptions { MinCharsPerTick = 10, MaxCharsPerTick = 5 };

        var error = Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => Replay([]).Paced(inverted));
        Assert.Contains(nameof(BitAiTextPacingOptions.MaxCharsPerTick), error.Message, StringComparison.Ordinal);
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => new BitAiChatSessionOptions { Pacing = inverted });
    }

    [TestMethod]
    public async Task AMinimumAboveTheDefaultMaximumIsFineOnceTheMaximumIsRaised()
    {
        // Set in this order, the minimum briefly exceeds the default maximum, which must not throw.
        var options = new BitAiTextPacingOptions
        {
            MinCharsPerTick = 60,
            MaxCharsPerTick = 100,
            Interval = TimeSpan.FromMilliseconds(1),
        };

        var text = new System.Text.StringBuilder();
        await foreach (var evt in Replay([new BitAiTextDeltaEvent(new string('x', 250))]).Paced(options))
        {
            if (evt is BitAiTextDeltaEvent delta) text.Append(delta.Delta);
        }

        Assert.AreEqual(250, text.Length);
        Assert.AreEqual(options, new BitAiChatSessionOptions { Pacing = options }.Pacing);
    }

    [TestMethod]
    public async Task AConsumerThatStopsEarlyAlsoStopsTheSource()
    {
        var stopped = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await foreach (var _ in Endless(stopped).Paced(BitAiTextPacingOptions.Default))
        {
            break;
        }

        var finished = await Task.WhenAny(stopped.Task, Task.Delay(10_000));
        Assert.AreSame(stopped.Task, finished);
    }

    private static async IAsyncEnumerable<BitAiEvent> Endless(
        TaskCompletionSource stopped,
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        try
        {
            while (true)
            {
                await Task.Delay(5, cancellationToken);
                yield return new BitAiStatusEvent("working");
            }
        }
        finally
        {
            stopped.TrySetResult();
        }
    }

    private static async IAsyncEnumerable<BitAiEvent> Replay(IEnumerable<BitAiEvent> events)
    {
        foreach (var evt in events)
        {
            await Task.Yield();
            yield return evt;
        }
    }
}
