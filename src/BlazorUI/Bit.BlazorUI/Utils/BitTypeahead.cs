using System;
using System.Globalization;

namespace Bit.BlazorUI;

/// <summary>
/// The typeahead of a list, a menu or a tree: the keys typed in quick succession make one search term, and the keyboard
/// moves to the next item whose text starts with it. The components that move between their items by the start of
/// their text go through it, so what makes a term and what a term matches live in one place.
/// </summary>
/// <remarks>
/// <para>
/// A pause longer than <see cref="Timeout"/> starts a new term. One character typed again and again is not a term of
/// doubled letters but the cycle of the WAI-ARIA APG: each press moves on to the next item that starts with it. So a
/// term of one character, repeated or not, is looked for from the item after the one the keyboard is on, and a real
/// term from that item itself, which keeps the keyboard where it is while the term typed further still matches it.
/// </para>
/// <para>
/// The pause is the user's, not the page's. A list a key opens is drawn whole before the next key is heard, which takes
/// longer than the pause on a slow device, so a component whose list does says when it opens it and when it is in place
/// (<see cref="Opening"/>, <see cref="OpenedAsync"/>), and when it has rendered (<see cref="Rendered"/>).
/// </para>
/// <para>
/// The match follows the rules of the current culture. Case is ignored the way that culture ignores it (the dotted and
/// dotless i of Turkish), and so are the accents the culture treats as marks on a letter rather than letters of their
/// own: "e" finds "Église" in English, while in Swedish "a" does not find "Åland", since å is a letter of its own
/// there. An app that runs with invariant globalization gets the case ignored and the accents kept.
/// </para>
/// </remarks>
internal sealed class BitTypeahead
{
    /// <summary>
    /// How long a pause in typing starts a new term.
    /// </summary>
    internal static readonly TimeSpan Timeout = TimeSpan.FromMilliseconds(1000);

    private const CompareOptions Comparison = CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace;

    private readonly Func<long> _clock;

    private string _term = string.Empty;
    private string _first = string.Empty;
    private bool _repeated;
    private bool _opening;
    private bool _rendering;
    private long _typedAt;



    internal BitTypeahead() : this(static () => Environment.TickCount64) { }

    /// <summary>
    /// A typeahead that reads the time, in milliseconds, from the given clock instead of the system's.
    /// </summary>
    internal BitTypeahead(Func<long> clock)
    {
        _clock = clock;
    }



    /// <summary>
    /// Whether a term is still being typed: one has been started and the pause since its last key is not over yet. A
    /// list whose names have spaces in them reads a space typed then as part of the term rather than as a choice.
    /// </summary>
    internal bool IsTyping => _term.Length > 0 && HasPaused(_clock()) is false;

    /// <summary>
    /// Adds a typed key to the term, or starts a new term with it after a pause, and returns what to look for: the
    /// text and whether the search starts from the item after the one the keyboard is on.
    /// </summary>
    internal (string Text, bool FromNext) Type(string key)
    {
        var now = _clock();

        if (_term.Length == 0 || HasPaused(now))
        {
            _term = key;
            _first = key;
            _repeated = true;
        }
        else
        {
            _term += key;
            _repeated = _repeated && Same(key, _first);
        }

        _typedAt = now;
        _rendering = true;

        return _repeated ? (_first, true) : (_term, false);
    }

    /// <summary>
    /// Counts the pause from now when this is the first render since the last key, the one that shows what the key did: the
    /// keys typed while it was drawn are only heard after it. The renders that follow, which no key asked for, leave the
    /// pause as it is.
    /// </summary>
    internal void Rendered()
    {
        if (_rendering is false) return;

        _rendering = false;
        _typedAt = _clock();
    }

    /// <summary>
    /// No pause is counted from now until the list is in place (<see cref="OpenedAsync"/>): the keys typed while it opens carry the
    /// term on however long that takes.
    /// </summary>
    internal void Opening() => _opening = true;

    /// <summary>
    /// The list has been shown, and the pause is counted from the moment <paramref name="afterPaint"/> says the browser has
    /// painted it: laying a long list out takes longer than adding it to the page, and no key is heard meanwhile. A list
    /// opened without a letter has no term to carry on, so nothing is waited for.
    /// </summary>
    internal async Task OpenedAsync(Func<ValueTask> afterPaint)
    {
        if (IsTyping)
        {
            try
            {
                await afterPaint();
            }
            catch { } // the wait only says when the pause starts, so it starts whatever became of it
        }

        _opening = false;
        _typedAt = _clock();
    }

    /// <summary>
    /// Ends the term being typed, so the next key starts a new one whatever the pause before it: for a list whose items
    /// are gone or replaced (a menu closed, the focus moved into a submenu) before the user stopped typing.
    /// </summary>
    internal void Reset()
    {
        _term = string.Empty;
        _first = string.Empty;
        _repeated = false;
        _opening = false;
    }

    /// <summary>
    /// Adds a typed key to the term and returns the index of the item it takes the keyboard to, or -1 when no item
    /// matches. The items are walked from the one the keyboard is on (<paramref name="current"/>, -1 for none) and
    /// around the end of the list, leaving out the ones <paramref name="skip"/> names.
    /// </summary>
    internal int Find(string key, int count, int current, Func<int, string?> textAt, Func<int, bool>? skip = null)
    {
        return Find(Type(key), count, current, textAt, skip);
    }

    /// <summary>
    /// The index of the item a search returned by <see cref="Type"/> takes the keyboard to, or -1 when no item matches.
    /// </summary>
    internal static int Find((string Text, bool FromNext) search, int count, int current, Func<int, string?> textAt, Func<int, bool>? skip = null)
    {
        if (count <= 0) return -1;

        var start = current < 0 ? 0 : (search.FromNext ? current + 1 : current);

        for (var k = 0; k < count; k++)
        {
            var i = (start + k) % count;

            if (skip?.Invoke(i) is true) continue;

            if (Matches(textAt(i), search.Text)) return i;
        }

        return -1;
    }

    /// <summary>
    /// Whether the text starts with the term, by the rules of the current culture. The white space a text starts with
    /// is not part of what anyone types.
    /// </summary>
    internal static bool Matches(string? text, string term)
    {
        if (string.IsNullOrEmpty(text) || term.Length == 0) return false;

        return CultureInfo.CurrentCulture.CompareInfo.IsPrefix(text.AsSpan().TrimStart(), term, Comparison);
    }

    private bool HasPaused(long now) => _opening is false && now - _typedAt > Timeout.TotalMilliseconds;

    private static bool Same(string key, string first)
    {
        return CultureInfo.CurrentCulture.CompareInfo.Compare(key, first, Comparison) == 0;
    }
}
