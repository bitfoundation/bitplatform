namespace Bit.BlazorUI;

/// <summary>
/// Hands the parts of a class or style string to the <see cref="ElementAttributeBuilder"/> that is building it, in the
/// order they are added, a part without a value (null, empty or white space) left out, just as the builder treats what its
/// registrars return. A component whose class string has many optional parts registers one method that adds them all here
/// rather than one delegate per part, which every instance allocated and every build called, so it costs one delegate
/// however many parts it has. The parts go straight into the list the builder joins, so the only string a build makes is
/// the final one, and it is the same string those registrars gave.
/// </summary>
internal readonly ref struct BitCssParts
{
    private readonly List<string?> _parts;

    internal BitCssParts(List<string?> parts) => _parts = parts;

    /// <summary>Adds the part, unless it has no value.</summary>
    public void Add(string? part)
    {
        if (part.HasValue())
        {
            _parts.Add(part);
        }
    }

    /// <summary>Adds the part when the condition holds.</summary>
    public void Add(bool condition, string part)
    {
        if (condition) Add(part);
    }
}

/// <summary>A registrar that adds its parts to the build through <see cref="BitCssParts"/>.</summary>
internal delegate void BitCssPartsRegistrar(BitCssParts parts);
