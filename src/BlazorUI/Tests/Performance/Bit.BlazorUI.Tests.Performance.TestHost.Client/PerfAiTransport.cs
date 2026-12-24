using System.Runtime.CompilerServices;
using System.Text;

namespace Bit.BlazorUI.Tests.Performance.TestHost;

/// <summary>
/// The transport of the AI performance page (/perf/ai): every turn streams <see cref="Answer"/>, about 20 KB of Markdown -
/// a numbered list of 150 items and a code block of 300 lines - in chunks of <see cref="ChunkSize"/> characters, one every
/// <see cref="ChunkDelayMs"/> ms. The answer opens with a link to <c>#perf-first-token</c> and closes with one to
/// <c>#perf-last-token</c>, which the tests wait for to see its first and its last chunk on the screen.
/// </summary>
public sealed class PerfAiTransport : IBitAiTransport
{
    /// <summary>The characters a chunk carries: about 4,000 a second at <see cref="ChunkDelayMs"/>, a fast model's pace ten times over.</summary>
    public const int ChunkSize = 64;

    /// <summary>The pause before each chunk: one frame at 60 Hz.</summary>
    public const int ChunkDelayMs = 16;

    /// <summary>What every turn streams.</summary>
    public static string Answer { get; } = BuildAnswer();

    public async IAsyncEnumerable<BitAiEvent> StreamAsync(BitAiRequest request, [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        yield return new BitAiMessageStartedEvent();

        for (var i = 0; i < Answer.Length; i += ChunkSize)
        {
            await Task.Delay(ChunkDelayMs, cancellationToken);
            yield return new BitAiTextDeltaEvent(Answer.Substring(i, Math.Min(ChunkSize, Answer.Length - i)));
        }

        yield return new BitAiMessageCompletedEvent();
    }

    /// <summary>A finished message of about 2 KB of Markdown: a heading, paragraphs, a list, inline code and a short code block.</summary>
    public static string FinishedMessage(int index)
    {
        var text = new StringBuilder();
        text.Append("### Message ").Append(index).Append("\n\n");
        for (var p = 0; p < 3; p++)
        {
            text.Append("This is paragraph ").Append(p + 1).Append(" of message ").Append(index)
                .Append(", with **bold**, *italic* and `inline code` in it, written to be about as long as a paragraph a model writes ")
                .Append("when it explains something in a few sentences, so the parser and the renderer have real work to do.\n\n");
        }

        for (var item = 1; item <= 6; item++)
        {
            text.Append("- Point ").Append(item).Append(": a list item with a [link](https://example.com/").Append(index).Append('/').Append(item).Append(") in it\n");
        }

        text.Append("\n```csharp\n");
        for (var line = 0; line < 8; line++)
        {
            text.Append("var value").Append(line).Append(" = Compute(").Append(index).Append(", ").Append(line).Append(");\n");
        }

        text.Append("```\n\nThat is all for message ").Append(index).Append('.');
        return text.ToString();
    }

    private static string BuildAnswer()
    {
        var text = new StringBuilder();
        text.Append("[Start](#perf-first-token) of the streamed answer, which lists 150 steps and then shows 300 lines of code.\n\n");

        for (var item = 1; item <= 150; item++)
        {
            text.Append(item).Append(". Step ").Append(item).Append(": do the next thing with **care** and `precision`, then check it.\n");
        }

        text.Append("\n```csharp\n");
        for (var line = 1; line <= 300; line++)
        {
            text.Append("    total += Measure(sample[").Append(line).Append("], weight: ").Append(line % 7).Append(");\n");
        }

        text.Append("```\n\nThat is the [end](#perf-last-token).");
        return text.ToString();
    }
}
