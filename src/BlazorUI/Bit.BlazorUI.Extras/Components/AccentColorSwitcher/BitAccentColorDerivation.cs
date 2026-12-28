using System.Text;

namespace Bit.BlazorUI;

/// <summary>
/// How the tokens of an accent are derived and which pages each result is for: the
/// <see cref="BitAccentColorConfig.DeriveTokens"/> of a configuration and the design systems it tells apart.
/// Both halves of the feature go through it, so the first-paint CSS paints a page as the design system the
/// runtime then applies the accent for.
/// </summary>
internal sealed class BitAccentColorDerivation
{
    /// <summary>The derivation of <see cref="BitThemeFactory"/>, the same for every page.</summary>
    public static readonly BitAccentColorDerivation Factory = new(null, null, []);

    private readonly string[] _designSystems;

    private BitAccentColorDerivation(Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?>? deriveTokens, string? attribute, string[] designSystems)
    {
        DeriveTokens = deriveTokens;
        Attribute = attribute;
        _designSystems = designSystems;

        // The pages of no listed design system come last, and match none of the others' rules.
        Scopes = [.. designSystems.Select(d => new Scope(d, AttributeSelector(d))),
                  new Scope(null, string.Concat(designSystems.Select(d => $":not({AttributeSelector(d)})")))];
    }

    /// <summary>The app's own derivation, null for the one of <see cref="BitThemeFactory"/>.</summary>
    public Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?>? DeriveTokens { get; }

    /// <summary>The root attribute naming the design system, null when the derivation does not tell them apart.</summary>
    public string? Attribute { get; }

    /// <summary>
    /// The design systems the CSS is built for, each with the selector its pages match on the root element.
    /// Every page matches exactly one; without design systems there is the one, with an empty selector.
    /// </summary>
    public IReadOnlyList<Scope> Scopes { get; }

    public static BitAccentColorDerivation Create(BitAccentColorConfig? config)
    {
        return Create(config?.DeriveTokens, config?.DesignSystemAttribute, config?.DesignSystems);
    }

    /// <exception cref="ArgumentException"><paramref name="attribute"/> is not an attribute name.</exception>
    public static BitAccentColorDerivation Create(Func<BitAccentColorDerivationContext, IReadOnlyDictionary<string, string>?>? deriveTokens, string? attribute, IEnumerable<string>? designSystems)
    {
        // The factory palette is the same for all of them, so there is nothing to tell apart.
        if (deriveTokens is null) return Factory;

        var names = designSystems?.Where(d => string.IsNullOrEmpty(d) is false).Distinct(StringComparer.Ordinal).ToArray() ?? [];

        if (string.IsNullOrWhiteSpace(attribute) || names.Length is 0) return new(deriveTokens, null, []);

        // It is written into a selector, and dropping a misspelled one would paint every design system alike.
        if (char.IsAsciiLetter(attribute[0]) is false || attribute.All(ch => char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_') is false)
        {
            throw new ArgumentException($"'{attribute}' cannot be the {nameof(BitAccentColorConfig.DesignSystemAttribute)}: it has to start with an ASCII letter and hold only ASCII letters, digits, '-' and '_'.", nameof(attribute));
        }

        return new(deriveTokens, attribute, names);
    }

    /// <summary>
    /// The design system of a page whose root element carries <paramref name="attributeValue"/>: null for a
    /// value that is not listed, as the first-paint CSS has no rules of its own for it.
    /// </summary>
    public string? ResolveDesignSystem(string? attributeValue)
    {
        return _designSystems.Contains(attributeValue, StringComparer.Ordinal) ? attributeValue : null;
    }

    private string AttributeSelector(string designSystem)
    {
        var builder = new StringBuilder($"[{Attribute}=\"");

        foreach (var ch in designSystem)
        {
            // Escaped by code point, so a quote cannot end the string nor a '<' end the style element.
            if (char.IsAsciiLetterOrDigit(ch) || ch is '-' or '_' or >= '\u0080') builder.Append(ch);
            else builder.Append($"\\{(int)ch:x} ");
        }

        return builder.Append("\"]").ToString();
    }

    /// <summary>One design system of a derivation, and the selector of its pages.</summary>
    public readonly record struct Scope(string? DesignSystem, string Selector);
}
