using System.Runtime.CompilerServices;

namespace Bit.BlazorUI;

/// <summary>
/// Turns source code into coloured spans.
/// </summary>
/// <remarks>
/// <para>
/// Lexical rather than syntactic, and therefore total: it produces sensible output for a fragment
/// that is still being written, which a grammar-based highlighter cannot. That matters more here
/// than perfect fidelity, because most code this framework renders is half-finished most of the time.
/// </para>
/// <para>
/// Only non-plain spans are returned, in ascending order and never overlapping. A renderer walks
/// the tokens and emits the gaps between them as unstyled text, so whitespace and ordinary
/// identifiers cost nothing.
/// </para>
/// <para>
/// It is the highlighter of the core package's BitCodeBlock, run over the language registered in
/// <see cref="BitAiLanguageRegistry"/>, so a snippet colors alike in a chat and in a code block.
/// </para>
/// </remarks>
public static class BitAiSyntaxHighlighter
{
    // The language each registered definition reads as, made once per registration: one made from it
    // with "with" is another instance with its own entry, and registering a definition again drops its
    // entry, so a word set the app changed in place (and registered again) is read anew.
    private static readonly ConditionalWeakTable<BitAiLanguageDefinition, BitCodeLanguage> Languages = new();

    // The token kind of each kind of the shared highlighter, indexed by its number (BitCodeHighlighter numbers its kinds
    // in the order of the editor's classes, which puts Function before Operator and Punctuation).
    private static readonly BitAiTokenKind[] Kinds =
    [
        BitAiTokenKind.Plain, BitAiTokenKind.Keyword, BitAiTokenKind.Type, BitAiTokenKind.String, BitAiTokenKind.Number,
        BitAiTokenKind.Comment, BitAiTokenKind.Function, BitAiTokenKind.Operator, BitAiTokenKind.Punctuation,
        BitAiTokenKind.Property, BitAiTokenKind.Tag, BitAiTokenKind.Attribute, BitAiTokenKind.Constant,
        BitAiTokenKind.Inserted, BitAiTokenKind.Deleted, BitAiTokenKind.Meta, BitAiTokenKind.Label, BitAiTokenKind.Variable,
    ];

    /// <summary>
    /// Highlights source code.
    /// </summary>
    /// <param name="code">The source.</param>
    /// <param name="language">The language name from the fence info string.</param>
    /// <returns>
    /// The non-plain spans, in order. Empty when the language is unknown, which renders as plain text.
    /// </returns>
    public static IReadOnlyList<BitAiCodeToken> Highlight(string? code, string? language)
    {
        if (string.IsNullOrEmpty(code)) return [];

        var definition = BitAiLanguageRegistry.Find(language);
        if (definition is null) return [];

        var tokens = BitCodeHighlighter.Highlight(code, Languages.GetValue(definition, static d => d.ToCodeLanguage()));

        var result = new BitAiCodeToken[tokens.Count];
        for (var i = 0; i < tokens.Count; i++)
        {
            var token = tokens[i];
            result[i] = new BitAiCodeToken(Kinds[token.Kind], token.Start, token.Length);
        }

        return result;
    }

    // Drops the language a definition was read as, for it to be read again from its current word sets.
    internal static void Forget(BitAiLanguageDefinition definition) => Languages.Remove(definition);
}
