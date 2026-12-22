using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// The engine behind the Mask of BitTextField and the patterns of BitPhoneInput: what it lays out and strips is what the
/// engine that parsed the mask on every call laid out and stripped, it tells masks, token sets and escapes apart while it
/// keeps their layouts, it hands back a text it did not change, and it allocates nothing but the text it makes.
/// </summary>
[TestClass]
public class BitMaskTests
{
    private static readonly string[] Masks =
    [
        "##/##/####", "(###) ###-####", "0## ### ####", "AA-####-**", @"\A\B-###", @"##\", @"\\##", "+1 (###) ###", "####", "-", "",
    ];

    private static readonly string[] Texts =
    [
        "", "1", "12", "123", "12312025", "12/31/2025", "(555) 123-4567", "0912 345 6789", "AB-1234-X9", "ab12cd34",
        "x7k2!9qpl", "AB-123", "1-2-3", "   ", "١٢٣٤", "555-1234-56789012", "+1 (415) 555", @"\12", "--12--",
    ];

    private static readonly IReadOnlyDictionary<char, Func<char, bool>>[] TokenSets = [BitMask.TextTokens, BitMask.DigitTokens];

    private static readonly char?[] Escapes = [null, BitMask.Escape];

    [TestMethod]
    public void ApplyAndStrip_GiveWhatTheEngineThatParsedEveryCallGave()
    {
        // Twice over, so the second pass reads every layout the first one kept, in an order that changes masks between
        // each two calls.
        for (var pass = 0; pass < 2; pass++)
        {
            foreach (var mask in Masks)
            foreach (var tokens in TokenSets)
            foreach (var escape in Escapes)
            foreach (var text in Texts)
            {
                var name = $"mask '{mask}', text '{text}', {(tokens == BitMask.TextTokens ? "text" : "digit")} tokens, escape {escape?.ToString() ?? "none"}";

                Assert.AreEqual(Reference.Strip(text, mask, tokens, escape), BitMask.Strip(text, mask, tokens, escape), $"Strip of {name}");
                Assert.AreEqual(Reference.Apply(text, mask, tokens, false, escape), BitMask.Apply(text, mask, tokens, false, escape), $"Apply of {name}");
                Assert.AreEqual(Reference.Apply(text, mask, tokens, true, escape), BitMask.Apply(text, mask, tokens, true, escape), $"Apply with the overflow of {name}");
            }
        }
    }

    [TestMethod]
    public void ALayoutIsKeptForItsMask_ItsTokensAndItsEscape()
    {
        // The same mask read with the other token set: 'A' is a slot for a letter in one and a literal in the other.
        Assert.AreEqual(string.Empty, BitMask.Apply("12", "A#", BitMask.TextTokens, false));
        Assert.AreEqual("A1", BitMask.Apply("12", "A#", BitMask.DigitTokens, false));
        Assert.AreEqual(string.Empty, BitMask.Apply("12", "A#", BitMask.TextTokens, false));

        // ...and with and without its escape: the backslash makes the first '#' a literal, or is a literal of its own.
        Assert.AreEqual("#5", BitMask.Apply("5", @"\##", BitMask.TextTokens, false, BitMask.Escape));
        Assert.AreEqual(@"\5", BitMask.Apply("5", @"\##", BitMask.TextTokens, false));
        Assert.AreEqual("#5", BitMask.Apply("5", @"\##", BitMask.TextTokens, false, BitMask.Escape));

        // A mask equal to one already used, as another string, is the same mask.
        var copy = new string("(###) ###-####".AsSpan());
        Assert.AreEqual("(555) 123-4567", BitMask.Apply("5551234567", "(###) ###-####", BitMask.DigitTokens, false));
        Assert.AreEqual("(555) 123-4567", BitMask.Apply("5551234567", copy, BitMask.DigitTokens, false));
    }

    [TestMethod]
    public void MasksMadeAtRunTime_PastTheOnesKept_AreStillLaidOut()
    {
        // More masks than the engine keeps layouts for: the ones past the cap are parsed for their call alone.
        for (var i = 0; i < 1500; i++)
        {
            var mask = $"{i}-##";

            Assert.AreEqual($"{i}-55", BitMask.Apply("55", mask, BitMask.TextTokens, false), mask);
            Assert.AreEqual("55", BitMask.Strip($"{i}-55", mask, BitMask.TextTokens), mask);
        }
    }

    [TestMethod]
    public void ATextThatComesOutTheSame_IsHandedBackAsItIs()
    {
        const string raw = "5551234567";

        Assert.AreSame(raw, BitMask.Strip(raw, "(###) ###-####", BitMask.DigitTokens), "a raw value has nothing to strip");
        Assert.AreSame(raw, BitMask.Apply(raw, "##########", BitMask.DigitTokens, false), "a mask of slots alone adds nothing");
        Assert.AreSame(string.Empty, BitMask.Strip(string.Empty, "##", BitMask.DigitTokens));
    }

    [TestMethod]
    public void ATextLongerThanTheStackBuffer_IsLaidOutAndStripped()
    {
        var mask = string.Concat(Enumerable.Repeat("#-", 200));
        var raw = string.Concat(Enumerable.Range(0, 300).Select(i => (char)('0' + i % 10)));

        var laidOut = BitMask.Apply(raw, mask, BitMask.DigitTokens, true);

        Assert.AreEqual(Reference.Apply(raw, mask, BitMask.DigitTokens, true, null), laidOut);
        Assert.AreEqual(500, laidOut.Length, "the 200 slots with their literals, then the 100 digits past the mask");
        Assert.AreEqual(raw, BitMask.Strip(laidOut, mask, BitMask.DigitTokens));
    }

    [TestMethod]
    public void AKeystrokeAllocatesNothingButTheTextsItMakes()
    {
        const string mask = "(###) ###-####";
        const string formatted = "(555) 123-4567";
        const string raw = "5551234567";

        // A text of 10 characters is 42 bytes, rounded to 48; one of 14, 56.
        Assert.IsLessThanOrEqualTo(48L, AllocatedPerCall(() => BitMask.Strip(formatted, mask, BitMask.TextTokens, BitMask.Escape)), "strip");
        Assert.IsLessThanOrEqualTo(56L, AllocatedPerCall(() => BitMask.Apply(raw, mask, BitMask.TextTokens, false, BitMask.Escape)), "apply");
        Assert.AreEqual(0L, AllocatedPerCall(() => BitMask.Strip(raw, mask, BitMask.TextTokens, BitMask.Escape)), "a strip that changes nothing");
    }

    private static long AllocatedPerCall(Func<string> call)
    {
        const int calls = 1000;

        for (var i = 0; i < 100; i++) call();

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < calls; i++) call();
        return (GC.GetAllocatedBytesForCurrentThread() - before) / calls;
    }

    // The engine as it was before it kept the layouts: the mask parsed on every call, the text put together in a
    // StringBuilder. What it gives is what the components have always shown.
    private static class Reference
    {
        public static string Apply(string raw, string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, bool appendOverflow, char? escape)
        {
            if (raw.Length == 0) return raw;

            var units = Parse(mask, tokens, escape);
            var builder = new StringBuilder();
            var next = 0;

            foreach (var (c, accepts) in units)
            {
                if (next >= raw.Length) break;

                if (accepts is not null)
                {
                    while (next < raw.Length && accepts(raw[next]) is false) next++;

                    if (next >= raw.Length) break;

                    builder.Append(raw[next++]);
                }
                else
                {
                    builder.Append(c);
                }
            }

            if (appendOverflow && next < raw.Length) builder.Append(raw, next, raw.Length - next);

            return builder.ToString();
        }

        public static string Strip(string text, string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, char? escape)
        {
            var units = Parse(mask, tokens, escape);
            var builder = new StringBuilder();
            var maskIndex = 0;
            var textIndex = 0;

            while (textIndex < text.Length)
            {
                var c = text[textIndex];

                if (maskIndex >= units.Length)
                {
                    if (tokens.Values.Any(accepts => accepts(c))) builder.Append(c);
                    textIndex++;
                }
                else if (units[maskIndex].Accepts is { } accepts)
                {
                    if (accepts(c))
                    {
                        builder.Append(c);
                        maskIndex++;
                    }

                    textIndex++;
                }
                else if (c == units[maskIndex].Char)
                {
                    textIndex++;
                    maskIndex++;
                }
                else if (tokens.Values.Any(accepts => accepts(c)))
                {
                    maskIndex++;
                }
                else
                {
                    textIndex++;
                }
            }

            return builder.ToString();
        }

        private static (char Char, Func<char, bool>? Accepts)[] Parse(string mask, IReadOnlyDictionary<char, Func<char, bool>> tokens, char? escape)
        {
            var units = new List<(char, Func<char, bool>?)>();

            for (var i = 0; i < mask.Length; i++)
            {
                var c = mask[i];

                if (escape is { } e && c == e && i + 1 < mask.Length)
                {
                    units.Add((mask[++i], null));
                }
                else
                {
                    units.Add((c, tokens.TryGetValue(c, out var accepts) ? accepts : null));
                }
            }

            return [.. units];
        }
    }
}
