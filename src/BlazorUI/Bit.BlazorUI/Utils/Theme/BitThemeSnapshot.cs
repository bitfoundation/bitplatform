namespace Bit.BlazorUI;

/// <summary>
/// The token values a theme and its parent had when they were last looked at, to tell whether a mutable
/// <see cref="BitTheme"/> was changed since: reading them again compares strings, most by reference, and allocates nothing.
/// </summary>
internal sealed class BitThemeSnapshot
{
    // Only the tokens that are set, each with its place among all of them: most themes set few of the hundreds there are.
    private readonly List<(string Value, int Position)> _tokens = [];
    private int _position;
    private int _next;
    private bool _changed;

    /// <summary>
    /// Takes the values <paramref name="theme"/> and <paramref name="parentTheme"/> have now, and tells whether any of
    /// them is not what it was the last time. No parent theme is the same as one with no token set.
    /// </summary>
    public bool Update(BitTheme theme, BitTheme? parentTheme)
    {
        _position = 0;
        _next = 0;
        _changed = false;

        // Every theme hands over all of its tokens, set or not, so the parent's have places of their own.
        BitThemeMapper.ReadTokens(theme, null, this);
        if (parentTheme is not null)
        {
            BitThemeMapper.ReadTokens(parentTheme, null, this);
        }

        // The last ones that were set no longer are.
        if (_changed is false && _next < _tokens.Count) DropRest();

        if (_changed) _tokens.Capacity = _tokens.Count;

        return _changed;
    }

    /// <summary>The next token's value, in the one order <see cref="BitThemeMapper.ReadTokens"/> hands them over in.</summary>
    internal void Read(string? value)
    {
        var position = _position++;

        // One that was set before is missed at the next token that is, or at the end.
        if (value is null) return;

        if (_changed is false)
        {
            if (_next < _tokens.Count
                && _tokens[_next].Position == position
                && string.Equals(_tokens[_next].Value, value, StringComparison.Ordinal))
            {
                _next++;
                return;
            }

            DropRest();
        }

        _tokens.Add((value, position));
    }

    /// <summary>From the first difference on, the tokens are taken anew.</summary>
    private void DropRest()
    {
        _tokens.RemoveRange(_next, _tokens.Count - _next);
        _changed = true;
    }
}
