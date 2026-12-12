using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// Puts the parts of a class or style string together the way <see cref="ElementAttributeBuilder"/> joins its registrars'
/// parts: in the order they are added, a part without a value (null, empty or white space) left out, joined by the
/// separator. A component whose class string has many optional parts registers one method that adds them all here rather
/// than one delegate per part, which every instance allocated and every build called, so it costs one delegate however
/// many parts it has. The string it builds is the same one those registrars gave.
/// </summary>
internal ref struct BitCssParts(char separator)
{
    private readonly char _separator = separator;
    private StringBuilder? _builder;
    private string? _single;

    /// <summary>Adds the part, unless it has no value.</summary>
    public void Add(string? part)
    {
        if (part.HasValue() is false) return;

        if (_builder is null)
        {
            if (_single is null)
            {
                _single = part;
                return;
            }

            _builder = new StringBuilder(_single);
            _single = null;
        }

        _builder.Append(_separator).Append(part);
    }

    /// <summary>Adds the part when the condition holds.</summary>
    public void Add(bool condition, string part)
    {
        if (condition) Add(part);
    }

    /// <summary>The parts joined by the separator, or null when none of them had a value.</summary>
    public readonly string? Build() => _builder?.ToString() ?? _single;
}
