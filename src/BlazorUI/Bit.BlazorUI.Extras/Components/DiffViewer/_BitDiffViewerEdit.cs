using System.Text;

namespace Bit.BlazorUI;

// Edits the texts of a BitDiffViewer by whole lines: the lines of a change copied from one text into the other (a revert or
// a take), and the text of a change's lines. A text is split as BitDiff.SplitLines splits it - \r\n, \n and \r each end a
// line, and a break at the very end starts no line after it - and every line keeps the break it was written with.
internal static class _BitDiffViewerEdit
{
    // Where each line of the text starts, and where its break starts (the end of the text for a last line with none);
    // Starts has one more entry, the end of the text, so the break of line i runs from Ends[i] to Starts[i + 1].
    internal static (int[] Starts, int[] Ends) Lines(string? text)
    {
        text ??= string.Empty;

        var starts = new List<int>();
        var ends = new List<int>();
        var start = 0;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c != '\n' && c != '\r') continue;

            starts.Add(start);
            ends.Add(i);
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n') i++;
            start = i + 1;
        }

        if (start < text.Length)
        {
            starts.Add(start);
            ends.Add(text.Length);
        }

        starts.Add(text.Length);

        return (starts.ToArray(), ends.ToArray());
    }

    // The text of count lines from start, with the breaks between them as written, and none after the last.
    internal static string Text(string? text, int start, int count)
    {
        if (string.IsNullOrEmpty(text) || count <= 0) return string.Empty;

        var (starts, ends) = Lines(text);
        var lineCount = ends.Length;
        if (start < 0 || start >= lineCount) return string.Empty;

        var last = Math.Min(start + count, lineCount) - 1;

        return text[starts[start]..ends[last]];
    }

    // The target with its targetCount lines from targetStart replaced by the source's sourceCount lines from sourceStart.
    // The lines put in are written with the target's line break (the one of the lines they replace, else of the line
    // before them, else the first the target has, else the source's), so a revert never brings \r\n into a text written
    // with \n. Where the lines replaced run to the end of the target, the source's lines run to the end of the source too
    // (a change is followed by the same unchanged lines on both sides), and the text then ends with a break exactly where
    // the source does.
    internal static string Replace(string? target, int targetStart, int targetCount, string? source, int sourceStart, int sourceCount)
    {
        target ??= string.Empty;
        source ??= string.Empty;

        var (tStarts, tEnds) = Lines(target);
        var (sStarts, sEnds) = Lines(source);
        var tLines = tEnds.Length;
        var sLines = sEnds.Length;

        targetStart = Math.Clamp(targetStart, 0, tLines);
        targetCount = Math.Clamp(targetCount, 0, tLines - targetStart);
        sourceStart = Math.Clamp(sourceStart, 0, sLines);
        sourceCount = Math.Clamp(sourceCount, 0, sLines - sourceStart);

        var newline = Break(target, tStarts, tEnds, targetStart) ??
                      Break(target, tStarts, tEnds, targetStart - 1) ??
                      FirstBreak(target, tStarts, tEnds) ??
                      FirstBreak(source, sStarts, sEnds) ??
                      "\n";

        var atEnd = targetStart + targetCount == tLines;
        var sourceEndsWithBreak = sLines > 0 && sEnds[sLines - 1] < source.Length;

        var sb = new StringBuilder(target.Length + source.Length);
        sb.Append(target, 0, tStarts[targetStart]);

        // Lines put in after a last line that has no break start on a line of their own.
        if (sourceCount > 0 && targetStart == tLines && tLines > 0 && tEnds[tLines - 1] == target.Length)
        {
            sb.Append(newline);
        }

        for (var k = 0; k < sourceCount; k++)
        {
            var line = sourceStart + k;
            sb.Append(source, sStarts[line], sEnds[line] - sStarts[line]);

            if (k < sourceCount - 1 || atEnd is false || sourceEndsWithBreak)
            {
                sb.Append(newline);
            }
        }

        if (atEnd is false)
        {
            var rest = tStarts[targetStart + targetCount];
            sb.Append(target, rest, target.Length - rest);
        }
        else if (sourceCount == 0 && targetStart > 0 && sourceEndsWithBreak is false)
        {
            // The last lines removed: the line before them is the last one now, and ends as the source's last line does.
            sb.Length = tEnds[targetStart - 1];
        }

        return sb.ToString();
    }

    private static string? Break(string text, int[] starts, int[] ends, int line)
    {
        if (line < 0 || line >= ends.Length || ends[line] == starts[line + 1]) return null;

        return text[ends[line]..starts[line + 1]];
    }

    private static string? FirstBreak(string text, int[] starts, int[] ends)
    {
        for (var i = 0; i < ends.Length; i++)
        {
            if (ends[i] < starts[i + 1]) return text[ends[i]..starts[i + 1]];
        }

        return null;
    }
}