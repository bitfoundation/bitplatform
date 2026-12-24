namespace Bit.BlazorUI;

/// <summary>
/// Myers' O(ND) difference algorithm in its linear-space form (the middle snake, recursively), over two sequences of
/// integers: the ids of lines, or of the words of a changed line. It marks the elements that are not in a longest common
/// subsequence of the two, and gives up on a span past its <see cref="BitDiffBudget"/>, marking the whole span.
/// </summary>
/// <remarks>
/// The middle snake follows Neil Fraser's diff-match-patch (<c>diff_bisect</c>), with the ends of each span cut first.
/// An element that occurs in only one of the sequences can never be common, so it is marked before the search and left
/// out of it, which makes two texts with little in common cheap to compare.
/// </remarks>
internal sealed class BitDiffMyers
{
    private enum Split { Found, NoCommon, Exhausted }

    private readonly int[] _a;
    private readonly int[] _b;
    private readonly int[] _aMap;
    private readonly int[] _bMap;
    private readonly bool[] _aChanged;
    private readonly bool[] _bChanged;
    private readonly BitDiffBudget _budget;
    private int[] _v1 = [];
    private int[] _v2 = [];
    private bool _approximate;

    private BitDiffMyers(int[] a, int[] aMap, int[] b, int[] bMap, bool[] aChanged, bool[] bChanged, BitDiffBudget budget)
    {
        _a = a;
        _b = b;
        _aMap = aMap;
        _bMap = bMap;
        _aChanged = aChanged;
        _bChanged = bChanged;
        _budget = budget;
    }



    /// <summary>
    /// Marks in <paramref name="aChanged"/> and <paramref name="bChanged"/> the elements of <paramref name="a"/> and
    /// <paramref name="b"/> outside a longest common subsequence of the two. The ids run from 0 to
    /// <paramref name="idCount"/> - 1. Returns false when the budget ran out and some span was marked whole instead.
    /// </summary>
    internal static bool Compare(int[] a, int[] b, int idCount, bool[] aChanged, bool[] bChanged, BitDiffBudget budget)
    {
        var inA = new bool[idCount];
        var inB = new bool[idCount];
        foreach (var id in a) inA[id] = true;
        foreach (var id in b) inB[id] = true;

        var (ra, raMap) = Keep(a, inB, aChanged);
        var (rb, rbMap) = Keep(b, inA, bChanged);

        var myers = new BitDiffMyers(ra, raMap, rb, rbMap, aChanged, bChanged, budget);
        myers.Run(0, ra.Length, 0, rb.Length);

        return myers._approximate is false;
    }

    // The elements whose id the other sequence has, with their indexes; the rest are marked changed.
    private static (int[] Kept, int[] Map) Keep(int[] items, bool[] inOther, bool[] changed)
    {
        var count = 0;
        foreach (var id in items) if (inOther[id]) count++;

        var kept = new int[count];
        var map = new int[count];
        var k = 0;
        for (var i = 0; i < items.Length; i++)
        {
            if (inOther[items[i]])
            {
                kept[k] = items[i];
                map[k++] = i;
            }
            else
            {
                changed[i] = true;
            }
        }

        return (kept, map);
    }

    private void Run(int aLo, int aHi, int bLo, int bHi)
    {
        var length = aHi - aLo;
        while (aLo < aHi && bLo < bHi && _a[aLo] == _b[bLo]) { aLo++; bLo++; }
        while (aLo < aHi && bLo < bHi && _a[aHi - 1] == _b[bHi - 1]) { aHi--; bHi--; }

        // Cutting the common ends is linear and costs nothing of the budget, but it still counts towards checking the
        // cancellation, since it is all two equal texts need.
        _budget.Observe(length - (aHi - aLo));

        if (aLo == aHi)
        {
            MarkB(bLo, bHi);
            return;
        }

        if (bLo == bHi)
        {
            MarkA(aLo, aHi);
            return;
        }

        // One element on a side: it is common if the other side has it, and the rest of both is not.
        if (aHi - aLo == 1 || bHi - bLo == 1)
        {
            RunSingle(aLo, aHi, bLo, bHi);
            return;
        }

        if (_budget.Exhausted)
        {
            MarkA(aLo, aHi);
            MarkB(bLo, bHi);
            _approximate = true;
            return;
        }

        switch (Bisect(aLo, aHi, bLo, bHi, out var x, out var y))
        {
            case Split.Found:
                Run(aLo, x, bLo, y);
                Run(x, aHi, y, bHi);
                break;

            case Split.Exhausted:
                MarkA(aLo, aHi);
                MarkB(bLo, bHi);
                _approximate = true;
                break;

            default:
                MarkA(aLo, aHi);
                MarkB(bLo, bHi);
                break;
        }
    }

    private void RunSingle(int aLo, int aHi, int bLo, int bHi)
    {
        if (aHi - aLo == 1)
        {
            var at = Array.IndexOf(_b, _a[aLo], bLo, bHi - bLo);
            _budget.Spend(bHi - bLo);
            if (at < 0)
            {
                MarkA(aLo, aHi);
                MarkB(bLo, bHi);
            }
            else
            {
                MarkB(bLo, at);
                MarkB(at + 1, bHi);
            }
        }
        else
        {
            var at = Array.IndexOf(_a, _b[bLo], aLo, aHi - aLo);
            _budget.Spend(aHi - aLo);
            if (at < 0)
            {
                MarkA(aLo, aHi);
                MarkB(bLo, bHi);
            }
            else
            {
                MarkA(aLo, at);
                MarkA(at + 1, aHi);
            }
        }
    }

    // Finds where a shortest edit path crosses the middle of the span: the forward path from its start and the reverse
    // path from its end, grown a step of d edits at a time, until they overlap on a diagonal. Both halves of the split are
    // then smaller than the span, since its ends were cut and so it needs two edits or more.
    private Split Bisect(int aLo, int aHi, int bLo, int bHi, out int splitA, out int splitB)
    {
        splitA = splitB = 0;

        var n = aHi - aLo;
        var m = bHi - bLo;
        var maxD = (n + m + 1) / 2;
        var vOffset = maxD;
        var vLength = 2 * maxD;

        if (_v1.Length < vLength)
        {
            _v1 = new int[vLength];
            _v2 = new int[vLength];
        }

        Array.Fill(_v1, -1, 0, vLength);
        Array.Fill(_v2, -1, 0, vLength);
        _v1[vOffset + 1] = 0;
        _v2[vOffset + 1] = 0;

        var delta = n - m;
        // With an odd delta the forward path meets the reverse one; with an even one the other way round.
        var front = (delta & 1) != 0;
        int k1Start = 0, k1End = 0, k2Start = 0, k2End = 0;

        for (var d = 0; d < maxD; d++)
        {
            for (var k1 = -d + k1Start; k1 <= d - k1End; k1 += 2)
            {
                var k1Offset = vOffset + k1;
                var x1 = k1 == -d || (k1 != d && _v1[k1Offset - 1] < _v1[k1Offset + 1])
                    ? _v1[k1Offset + 1]
                    : _v1[k1Offset - 1] + 1;
                var y1 = x1 - k1;
                var from = x1;
                while (x1 < n && y1 < m && _a[aLo + x1] == _b[bLo + y1])
                {
                    x1++;
                    y1++;
                }

                if (_budget.Spend(1 + x1 - from) is false) return Split.Exhausted;

                _v1[k1Offset] = x1;
                if (x1 > n)
                {
                    k1End += 2;
                }
                else if (y1 > m)
                {
                    k1Start += 2;
                }
                else if (front)
                {
                    var k2Offset = vOffset + delta - k1;
                    if (k2Offset >= 0 && k2Offset < vLength && _v2[k2Offset] != -1 && x1 >= n - _v2[k2Offset])
                    {
                        splitA = aLo + x1;
                        splitB = bLo + y1;
                        return Split.Found;
                    }
                }
            }

            for (var k2 = -d + k2Start; k2 <= d - k2End; k2 += 2)
            {
                var k2Offset = vOffset + k2;
                var x2 = k2 == -d || (k2 != d && _v2[k2Offset - 1] < _v2[k2Offset + 1])
                    ? _v2[k2Offset + 1]
                    : _v2[k2Offset - 1] + 1;
                var y2 = x2 - k2;
                var from = x2;
                while (x2 < n && y2 < m && _a[aHi - x2 - 1] == _b[bHi - y2 - 1])
                {
                    x2++;
                    y2++;
                }

                if (_budget.Spend(1 + x2 - from) is false) return Split.Exhausted;

                _v2[k2Offset] = x2;
                if (x2 > n)
                {
                    k2End += 2;
                }
                else if (y2 > m)
                {
                    k2Start += 2;
                }
                else if (front is false)
                {
                    var k1Offset = vOffset + delta - k2;
                    if (k1Offset >= 0 && k1Offset < vLength && _v1[k1Offset] != -1)
                    {
                        var x1 = _v1[k1Offset];
                        var y1 = vOffset + x1 - k1Offset;
                        if (x1 >= n - x2)
                        {
                            splitA = aLo + x1;
                            splitB = bLo + y1;
                            return Split.Found;
                        }
                    }
                }
            }
        }

        return Split.NoCommon;
    }

    private void MarkA(int from, int to)
    {
        for (var i = from; i < to; i++) _aChanged[_aMap[i]] = true;
    }

    private void MarkB(int from, int to)
    {
        for (var i = from; i < to; i++) _bChanged[_bMap[i]] = true;
    }
}

/// <summary>
/// How much work a comparison may still do (<see cref="BitDiffOptions.MaxCost"/>), and the token that cancels it, which
/// is checked every few thousand steps.
/// </summary>
internal sealed class BitDiffBudget
{
    private const int CheckEvery = 4096;

    private readonly bool _unlimited;
    private readonly CancellationToken _cancellationToken;
    private long _left;
    private long _sinceCheck;

    internal BitDiffBudget(long maxCost, CancellationToken cancellationToken)
    {
        _unlimited = maxCost <= 0;
        _left = maxCost;
        _cancellationToken = cancellationToken;
    }



    /// <summary>
    /// The steps still left to take, none once the limit is passed.
    /// </summary>
    internal long Left => Math.Max(0, _left);

    internal bool Exhausted => _unlimited is false && _left < 0;

    /// <summary>
    /// Counts steps towards checking the cancellation only, for linear work the limit does not bound.
    /// </summary>
    internal void Observe(long steps)
    {
        _sinceCheck += steps;
        if (_sinceCheck < CheckEvery) return;

        _sinceCheck = 0;
        _cancellationToken.ThrowIfCancellationRequested();
    }

    /// <summary>
    /// Counts the steps taken, and returns false once they are past the limit.
    /// </summary>
    internal bool Spend(long steps)
    {
        Observe(steps);

        if (_unlimited) return true;

        _left -= steps;
        return _left >= 0;
    }
}
