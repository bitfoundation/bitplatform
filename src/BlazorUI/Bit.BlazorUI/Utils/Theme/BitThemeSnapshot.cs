namespace Bit.BlazorUI;

/// <summary>
/// The token values a theme had when it was last looked at, to tell whether a mutable <see cref="BitTheme"/> was changed
/// since: reading them again compares strings, most by reference, and allocates nothing.
/// </summary>
internal sealed class BitThemeSnapshot
{
    // How many tokens a theme has, known once one was read: a snapshot then makes a list of just that many.
    private static int _tokenCount;

    // Made with the first theme there is a value to keep of: most providers have no parent theme.
    private List<string?>? _values;
    private bool _hasTheme;
    private bool _changed;
    private int _position;

    /// <summary>
    /// Takes the values <paramref name="theme"/> has now, and tells whether any of them, or there being a theme at all, is
    /// not what it was the last time.
    /// </summary>
    public bool Update(BitTheme? theme)
    {
        _changed = _hasTheme != (theme is not null);
        _hasTheme = theme is not null;

        if (theme is null) return _changed;

        _values ??= new(_tokenCount);
        _position = 0;
        BitThemeMapper.ReadTokens(theme, null, this);
        _tokenCount = _position;

        return _changed;
    }

    /// <summary>The next token's value, in the one order <see cref="BitThemeMapper.ReadTokens"/> hands them over in.</summary>
    internal void Read(string? value)
    {
        if (_position == _values!.Count)
        {
            _values.Add(value);
            _changed = true;
        }
        else if (string.Equals(_values[_position], value, StringComparison.Ordinal) is false)
        {
            _values[_position] = value;
            _changed = true;
        }

        _position++;
    }
}
