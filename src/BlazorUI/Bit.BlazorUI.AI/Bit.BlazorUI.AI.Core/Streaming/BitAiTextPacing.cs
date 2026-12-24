using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Threading.Channels;

namespace Bit.BlazorUI;

/// <summary>
/// Settings for evening out bursty text output.
/// </summary>
/// <remarks>
/// Each value is checked as it is set. Whether <see cref="MinCharsPerTick"/> exceeds
/// <see cref="MaxCharsPerTick"/> can only be judged once both are set, so that is checked when the
/// settings are handed to <see cref="BitAiChatSessionOptions.Pacing"/> or to
/// <see cref="BitAiEventStreamExtensions.Paced"/>.
/// </remarks>
public sealed record BitAiTextPacingOptions
{
    private readonly TimeSpan _interval = TimeSpan.FromMilliseconds(16);
    private readonly int _minCharsPerTick = 1;
    private readonly int _maxCharsPerTick = 48;

    /// <summary>The default settings: a 16 millisecond tick draining the buffer over 150 milliseconds.</summary>
    public static readonly BitAiTextPacingOptions Default = new();

    /// <summary>How often to release a chunk. One animation frame by default.</summary>
    /// <remarks>
    /// The rates per tick are rates per interval of time: a chunk released later than one interval after the last
    /// one (a coarse system timer, a background tab's throttled timers, a consumer slow to ask for more) carries the
    /// characters of every interval since then.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is negative.</exception>
    public TimeSpan Interval
    {
        get => _interval;
        init
        {
            // Task.Delay reads minus one millisecond as "forever", which would stall the stream.
            ArgumentOutOfRangeException.ThrowIfLessThan(value, TimeSpan.Zero);
            _interval = value;
        }
    }

    /// <summary>
    /// How long the pacer aims to take to drain whatever is buffered. Larger values look smoother
    /// and add latency; smaller values track the model more closely.
    /// </summary>
    public TimeSpan TargetDrain { get; init; } = TimeSpan.FromMilliseconds(150);

    /// <summary>The fewest characters to release per tick. At least one.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    public int MinCharsPerTick
    {
        get => _minCharsPerTick;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _minCharsPerTick = value;
        }
    }

    /// <summary>
    /// The most characters to release per tick, which caps the smoothing latency. At least one, and
    /// no less than <see cref="MinCharsPerTick"/>.
    /// </summary>
    /// <remarks>
    /// The cap gives way to a backlog that would take more than four <see cref="TargetDrain"/> windows
    /// to release at it - a model writing faster than the cap allows - which is then released in four
    /// windows, so the text never falls further behind the model than that.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">The value is less than one.</exception>
    public int MaxCharsPerTick
    {
        get => _maxCharsPerTick;
        init
        {
            // Releasing nothing per tick would never drain the buffer.
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxCharsPerTick = value;
        }
    }

    /// <summary>Checks the settings that depend on each other.</summary>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="MinCharsPerTick"/> exceeds <see cref="MaxCharsPerTick"/>.
    /// </exception>
    internal void Validate()
    {
        if (MinCharsPerTick > MaxCharsPerTick)
        {
            throw new ArgumentOutOfRangeException(
                nameof(MinCharsPerTick),
                MinCharsPerTick,
                $"{nameof(MinCharsPerTick)} ({MinCharsPerTick}) must not exceed {nameof(MaxCharsPerTick)} ({MaxCharsPerTick}).");
        }
    }
}

/// <summary>
/// Transformations over an event stream.
/// </summary>
public static class BitAiEventStreamExtensions
{
    // How many drain windows a backlog may take to drain at MaxCharsPerTick before the chunks grow past it.
    private const int BacklogWindows = 4;

    /// <summary>
    /// Evens out text deltas so output appears at a steady rate instead of in bursts.
    /// </summary>
    /// <param name="source">The stream to pace.</param>
    /// <param name="options">Pacing settings. Defaults to <see cref="BitAiTextPacingOptions.Default"/>.</param>
    /// <param name="cancellationToken">Cancels pacing and the underlying stream.</param>
    /// <returns>The paced stream.</returns>
    /// <remarks>
    /// <para>
    /// Providers deliver text in uneven bursts: nothing for two hundred milliseconds, then a
    /// paragraph. Rendering that verbatim reads as stuttering, which users perceive as slowness even
    /// when the total time is identical. This operator buffers text and releases it at a steady rate
    /// while passing every other event through immediately and in order.
    /// </para>
    /// <para>
    /// It never delays the end of a stream by more than one drain window while the text comes no
    /// faster than <see cref="BitAiTextPacingOptions.MaxCharsPerTick"/> allows, nor by more than four
    /// when it comes faster, and it adds no latency at all when the model is slower than the pacer,
    /// which is the common case.
    /// </para>
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">
    /// <see cref="BitAiTextPacingOptions.MinCharsPerTick"/> exceeds <see cref="BitAiTextPacingOptions.MaxCharsPerTick"/>.
    /// </exception>
    public static IAsyncEnumerable<BitAiEvent> Paced(
        this IAsyncEnumerable<BitAiEvent> source,
        BitAiTextPacingOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        // Checked here rather than in the iterator, so a bad setting fails at the call site instead
        // of on the first read.
        ArgumentNullException.ThrowIfNull(source);
        var settings = options ?? BitAiTextPacingOptions.Default;
        settings.Validate();

        return PacedIterator(source, settings, cancellationToken);
    }

    private static async IAsyncEnumerable<BitAiEvent> PacedIterator(
        IAsyncEnumerable<BitAiEvent> source,
        BitAiTextPacingOptions settings,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = Channel.CreateUnbounded<BitAiEvent>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = true,
        });

        // The pump gets its own token so that a consumer that stops early, or throws, also stops the
        // source. Otherwise the transport keeps streaming into the channel with nobody reading it.
        using var pumpCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _ = PumpAsync(source, channel.Writer, pumpCts.Token);

        // Text deltas for the part currently being paced accumulate in `pending`; every other event
        // waits in `deferred` until that text has drained. Order is preserved, and a MessageCompleted
        // that arrives right behind the last token no longer dumps the whole backlog in one frame.
        var pending = new PendingText();
        var deferred = new Queue<BitAiEvent>();
        string? pendingPartId = null;
        string? pendingMessageId = null;
        var completed = false;
        var ticksToDrain = Math.Max(1, (int)(settings.TargetDrain.Ticks / Math.Max(1, settings.Interval.Ticks)));

        // The chunk size is kept at the rate the largest backlog since the buffer last ran dry called for. Recomputed
        // from what is left on every tick instead, it would shrink with the buffer, and the tail of a burst would
        // trickle out a character a tick - holding every event queued behind it far longer than one drain window.
        var rate = 0;

        // When the last chunk went out, while the buffer has not run dry since. A tick is sized by the time that has
        // passed since then: a delay that lasts longer than the interval (a timer that ticks in steps of 15.6 ms, a
        // background tab that fires timers once a second, a consumer slow to ask for the next event) releases as much
        // as the ticks that fitted in it would have, so the rate is per second rather than per wake-up.
        var releasedAt = 0L;

        try
        {
            while (true)
            {
                while (channel.Reader.TryRead(out var evt))
                {
                    if (evt is BitAiTextDeltaEvent text && deferred.Count == 0
                        && (pending.Length == 0 || (text.PartId == pendingPartId && text.MessageId == pendingMessageId)))
                    {
                        pendingPartId = text.PartId;
                        pendingMessageId = text.MessageId;
                        pending.Append(text.Delta);
                        continue;
                    }

                    if (pending.Length == 0)
                    {
                        yield return evt;
                        continue;
                    }

                    // A terminal error outranks smoothness: flush everything and surface it now.
                    if (evt is BitAiErrorEvent { IsTerminal: true })
                    {
                        while (pending.Length > 0) yield return Take(pending, pending.Length, pendingPartId, pendingMessageId);
                        rate = 0;
                        releasedAt = 0;
                        while (deferred.TryDequeue(out var queued)) yield return queued;
                        yield return evt;
                        continue;
                    }

                    deferred.Enqueue(evt);
                }

                if (pending.Length > 0)
                {
                    rate = Math.Max(rate, (pending.Length + ticksToDrain - 1) / ticksToDrain);

                    // The cap holds while the backlog drains within a few windows at it. Past that the model outruns
                    // the pacer, and a capped rate would let the text fall further behind for as long as the reply
                    // lasts: the chunk grows instead, so the largest backlog still drains in that many windows.
                    var perTick = Math.Max(
                        Math.Clamp(rate, settings.MinCharsPerTick, settings.MaxCharsPerTick),
                        (rate + BacklogWindows - 1) / BacklogWindows);

                    var now = Stopwatch.GetTimestamp();
                    var ticks = releasedAt == 0 || settings.Interval <= TimeSpan.Zero
                        ? 1d
                        : Math.Max(1d, Stopwatch.GetElapsedTime(releasedAt, now).Ticks / (double)settings.Interval.Ticks);
                    releasedAt = now;

                    var size = (int)Math.Min(pending.Length, Math.Round(perTick * ticks));

                    yield return Take(pending, size, pendingPartId, pendingMessageId);

                    if (pending.Length == 0)
                    {
                        rate = 0;
                        releasedAt = 0;

                        // Drained: release what queued behind the text, then look for more input
                        // straight away so a following part starts pacing without a gap.
                        while (deferred.TryDequeue(out var queued)) yield return queued;
                        continue;
                    }

                    await Task.Delay(settings.Interval, cancellationToken).ConfigureAwait(false);
                    continue;
                }

                while (deferred.TryDequeue(out var queued)) yield return queued;

                if (completed) yield break;
                if (!await channel.Reader.WaitToReadAsync(cancellationToken).ConfigureAwait(false)) completed = true;
            }
        }
        finally
        {
            pumpCts.Cancel();
        }
    }

    private static BitAiTextDeltaEvent Take(PendingText pending, int count, string? partId, string? messageId)
    {
        // At least one character, so the drain loop always makes progress.
        count = Math.Clamp(count, 1, pending.Length);

        // Never split a surrogate pair: each half alone renders as a replacement character.
        if (count < pending.Length && char.IsHighSurrogate(pending[count - 1])) count++;

        return new BitAiTextDeltaEvent(pending.Take(count)) { PartId = partId, MessageId = messageId };
    }

    /// <summary>
    /// The text waiting to be released: read from the front through an index, so a chunk taken off it moves nothing
    /// that is left, and moved down to the start of its array only once the array has no room at the end.
    /// </summary>
    private sealed class PendingText
    {
        private char[] _chars = new char[256];
        private int _start;
        private int _end;

        public int Length => _end - _start;

        public char this[int index] => _chars[_start + index];

        public void Append(string text)
        {
            if (_end + text.Length > _chars.Length)
            {
                var length = Length;
                var chars = length + text.Length > _chars.Length / 2
                    ? new char[Math.Max(_chars.Length * 2, length + text.Length)]
                    : _chars;

                Array.Copy(_chars, _start, chars, 0, length);
                _chars = chars;
                _start = 0;
                _end = length;
            }

            text.CopyTo(0, _chars, _end, text.Length);
            _end += text.Length;
        }

        public string Take(int count)
        {
            var chunk = new string(_chars, _start, count);
            _start += count;
            if (_start == _end) _start = _end = 0;
            return chunk;
        }
    }

    private static async Task PumpAsync(
        IAsyncEnumerable<BitAiEvent> source,
        ChannelWriter<BitAiEvent> writer,
        CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var evt in source.WithCancellation(cancellationToken).ConfigureAwait(false))
            {
                await writer.WriteAsync(evt, cancellationToken).ConfigureAwait(false);
            }

            writer.TryComplete();
        }
        catch (Exception exception)
        {
            writer.TryComplete(exception);
        }
    }
}
