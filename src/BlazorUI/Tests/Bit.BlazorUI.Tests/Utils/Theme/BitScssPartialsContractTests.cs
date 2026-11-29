using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Theme;

/// <summary>
/// The Sass partials the Bit.BlazorUI package ships for an app's own stylesheets (Bit.BlazorUI/scss, packed as scss\ and
/// named by the BitBlazorUIScssPath property of buildTransitive\Bit.BlazorUI.targets): _bit-css-variables.scss, every
/// global token as a $bit-* variable, and _bit-media-queries.scss, the breakpoints as media-query mixins. Apps used to
/// copy both out of the demo, and the copies fell behind the tokens; these tests keep the shipped ones in step with the
/// library instead - every token has its variable, every variable reads a token that exists, the way the library's own
/// stylesheets read it, and the mixins switch at the widths the components' own stylesheets do.
/// </summary>
[TestClass]
public sealed partial class BitScssPartialsContractTests
{
    [TestMethod]
    public void EveryGlobalTokenShouldHaveItsVariable()
    {
        // The -steps tokens are inputs the variables are computed from, not tokens a stylesheet reads: a density-aware
        // size reads its steps in its own fallback. So is a motion -full source the library's own stylesheets read no
        // $mot-*-full alias of (the duration factor's, which the reduced-motion query turns into the plain factor); every
        // other one - the unreduced durations a stylesheet reads where motion must survive the preference - has its
        // variable. A -full token outside the motion tier (the full radius) is a token like any other.
        var unreducedAliases = ReadDeclarations(SourceFiles.Read("Bit.BlazorUI", "Styles", "theme-variables.scss"))
                               .Select(d => FirstToken(d.Value))
                               .OfType<string>()
                               .ToHashSet(StringComparer.Ordinal);

        var tokens = GetGlobalTokens().Where(t => t.EndsWith("-steps", StringComparison.Ordinal) is false &&
                                                  (IsMotionFullSource(t) is false || unreducedAliases.Contains(t)));

        var aliased = ReadVariables().Select(v => v.Token).ToHashSet(StringComparer.Ordinal);

        var missing = tokens.Where(t => aliased.Contains(t) is false).Order(StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), missing,
            $"Tokens of BitCss.Var with no variable in scss/_bit-css-variables.scss: {string.Join(", ", missing)}");
    }

    [TestMethod]
    public void EveryColorTokenTheThemesDeclareShouldHaveItsVariable()
    {
        var declared = SourceFiles.EnumerateThemeStylesheets()
                                  .SelectMany(file => DeclaredColorToken().Matches(SourceFiles.StripScssComments(SourceFiles.ReadFullPath(file))))
                                  .Select(m => m.Groups["token"].Value)
                                  .ToHashSet(StringComparer.Ordinal);

        Assert.IsNotEmpty(declared, "No --bit-clr-* token was found in the theme stylesheets.");

        var aliased = ReadVariables().Select(v => v.Token).ToHashSet(StringComparer.Ordinal);

        var missing = declared.Where(t => aliased.Contains(t) is false).Order(StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), missing,
            $"Color tokens the theme stylesheets declare with no variable in scss/_bit-css-variables.scss: {string.Join(", ", missing)}");
    }

    [TestMethod]
    public void EveryEnvironmentTokenTheExtrasDeclareShouldHaveItsVariable()
    {
        var aliased = ReadVariables().Select(v => v.Token).ToHashSet(StringComparer.Ordinal);

        var missing = GetExtrasEnvironmentTokens().Where(t => aliased.Contains(t) is false).Order(StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), missing,
            $"--bit-env-* tokens of Bit.BlazorUI.Extras with no variable in scss/_bit-css-variables.scss: {string.Join(", ", missing)}");
    }

    [TestMethod]
    public void EveryVariableShouldReadTokensThatExist()
    {
        var known = GetGlobalTokens().Concat(GetExtrasEnvironmentTokens()).ToHashSet(StringComparer.Ordinal);

        // Every token the value names, the fallback's included (the spacing unit, the density, the steps).
        var unknown = ReadVariables().SelectMany(v => TokenReference().Matches(v.Value).Select(m => $"${v.Name}: {m.Groups["token"].Value}"))
                                     .Where(r => known.Contains(r[(r.IndexOf(": ", StringComparison.Ordinal) + 2)..]) is false)
                                     .ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), unknown,
            $"Variables of scss/_bit-css-variables.scss reading a token that neither BitCss.Var nor the Extras declare: {string.Join(", ", unknown)}");
    }

    [TestMethod]
    public void EveryVariableShouldReadItsTokenAsTheLibrarysOwnAliasDoes()
    {
        // theme-variables.scss is what the components read the tokens through; a token it reads with a fallback (a
        // density-aware size computed from its steps, a multiplier that is 1 where nothing sets it) reads as nothing
        // without it, so an app's variable carries the same one.
        var library = ReadDeclarations(SourceFiles.Read("Bit.BlazorUI", "Styles", "theme-variables.scss"))
                      .Where(d => FirstToken(d.Value) is not null)
                      .GroupBy(d => FirstToken(d.Value)!, StringComparer.Ordinal)
                      .ToDictionary(g => g.Key, g => g.Select(d => d.Value).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);

        var drifted = ReadVariables().Where(v => library.TryGetValue(v.Token, out var values) && values.Contains(v.Value) is false)
                                     .Select(v => $"${v.Name}: {v.Value} (the library reads {string.Join(" or ", library[v.Token])})")
                                     .ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), drifted,
            $"Variables of scss/_bit-css-variables.scss reading their token otherwise than theme-variables.scss does: {string.Join("; ", drifted)}");
    }

    [TestMethod]
    public void EveryVariableShouldBeDeclaredOnceForOneToken()
    {
        var variables = ReadVariables();

        var names = variables.GroupBy(v => v.Name, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        CollectionAssert.AreEqual(Array.Empty<string>(), names, $"Variables declared more than once: {string.Join(", ", names)}");

        var tokens = variables.GroupBy(v => v.Token, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key).ToArray();
        CollectionAssert.AreEqual(Array.Empty<string>(), tokens, $"Tokens with more than one variable: {string.Join(", ", tokens)}");

        var unprefixed = variables.Where(v => v.Name.StartsWith("bit-", StringComparison.Ordinal) is false).Select(v => v.Name).ToArray();
        CollectionAssert.AreEqual(Array.Empty<string>(), unprefixed, $"Variables an app's own could collide with, for want of the bit- prefix: {string.Join(", ", unprefixed)}");
    }

    [TestMethod]
    public void TheVariablesPartialShouldWriteNoCss()
    {
        // Imported into every stylesheet of an app, a rule or a /* */ comment of it would be written into each of them.
        Assert.IsFalse(ReadPartial("_bit-css-variables.scss").Contains("/*", StringComparison.Ordinal),
                       "scss/_bit-css-variables.scss has a /* */ comment, which Sass writes into the CSS of every stylesheet importing it.");

        var statements = SourceFiles.StripScssComments(ReadPartial("_bit-css-variables.scss"))
                                    .Split('\n')
                                    .Select(line => line.Trim())
                                    .Where(line => line.Length > 0)
                                    .ToArray();

        Assert.IsNotEmpty(statements);

        var other = statements.Where(line => VariableDeclaration().IsMatch(line) is false).ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), other,
            $"scss/_bit-css-variables.scss holds more than variable declarations: {string.Join(" | ", other)}");
    }

    [TestMethod]
    public void TheBreakpointsShouldBeTheLibrarysOwn()
    {
        var shipped = ReadDeclarations(ReadPartial("_bit-media-queries.scss"));
        var library = ReadDeclarations(SourceFiles.Read("Bit.BlazorUI", "Styles", "media-queries.scss"));

        Assert.IsTrue(shipped.All(d => d.Name.StartsWith("bit-mq-", StringComparison.Ordinal)),
                      "Every variable of scss/_bit-media-queries.scss is a $bit-mq-* one.");

        CollectionAssert.AreEquivalent(library.Select(d => $"bit-{d.Name}: {d.Value}").ToArray(),
                                       shipped.Select(d => $"{d.Name}: {d.Value}").ToArray(),
                                       "The breakpoints of scss/_bit-media-queries.scss are not those of Styles/media-queries.scss.");

        var minimums = shipped.ToDictionary(d => d.Name, d => d.Value, StringComparer.Ordinal);

        Assert.AreEqual(BitThemeBreakpointDefaults.Sm, minimums["bit-mq-sm-min"]);
        Assert.AreEqual(BitThemeBreakpointDefaults.Md, minimums["bit-mq-md-min"]);
        Assert.AreEqual(BitThemeBreakpointDefaults.Lg, minimums["bit-mq-lg-min"]);
        Assert.AreEqual(BitThemeBreakpointDefaults.Xl, minimums["bit-mq-xl-min"]);
        Assert.AreEqual(BitThemeBreakpointDefaults.Xxl, minimums["bit-mq-xxl-min"]);
    }

    [TestMethod]
    public void TheBreakpointMixinsShouldQueryAsTheLibrarysOwnDo()
    {
        var shipped = ReadMixins(ReadPartial("_bit-media-queries.scss"));
        var library = ReadMixins(SourceFiles.Read("Bit.BlazorUI", "Styles", "media-queries.scss"))
                      .ToDictionary(m => m.Key, m => m.Value.Replace("$mq-", "$bit-mq-", StringComparison.Ordinal), StringComparer.Ordinal);

        Assert.IsNotEmpty(library, "No mixin was read out of Styles/media-queries.scss.");

        CollectionAssert.AreEquivalent(library.Keys.ToArray(), shipped.Keys.ToArray(),
                                       "scss/_bit-media-queries.scss does not have the mixins of Styles/media-queries.scss.");

        foreach (var (name, query) in library)
        {
            Assert.AreEqual(query, shipped[name], $"The {name} mixin of scss/_bit-media-queries.scss queries otherwise than the library's own.");
        }

        // Variables and mixins only: with every mixin taken out - and a mixin is matched only when its media query holds
        // the caller's @content and nothing else - what is left is the $bit-mq-* variables, whatever its indentation, and
        // no comment is a /* */ one.
        Assert.IsFalse(ReadPartial("_bit-media-queries.scss").Contains("/*", StringComparison.Ordinal),
                       "scss/_bit-media-queries.scss has a /* */ comment, which Sass writes into the CSS of every stylesheet importing it.");

        var topLevel = MediaMixin().Replace(SourceFiles.StripScssComments(ReadPartial("_bit-media-queries.scss")), string.Empty)
                                   .Split('\n')
                                   .Select(line => line.Trim())
                                   .Where(line => line.Length > 0)
                                   .Where(line => line.StartsWith("$bit-mq-", StringComparison.Ordinal) is false ||
                                                  VariableDeclaration().IsMatch(line) is false)
                                   .ToArray();

        CollectionAssert.AreEqual(Array.Empty<string>(), topLevel,
            $"scss/_bit-media-queries.scss holds more than variables and mixins: {string.Join(" | ", topLevel)}");
    }

    [TestMethod]
    public void ThePartialsShouldBePackedWhereBitBlazorUIScssPathPoints()
    {
        var csproj = SourceFiles.Read("Bit.BlazorUI", "Bit.BlazorUI.csproj");
        StringAssert.Contains(csproj, @"<None Include=""scss\*.scss"" Pack=""true"" PackagePath=""scss\"" />");
        // In the package, buildTransitive\ and build\ sit beside scss\, as they do in the source tree. The targets rather
        // than a props file, whose name the static web assets SDK takes for the props it writes into the package.
        Assert.IsFalse(File.Exists(SourceFiles.GetPath("Bit.BlazorUI", "buildTransitive", "Bit.BlazorUI.props")),
                       "A buildTransitive\\Bit.BlazorUI.props of the project's own is left out of the package for the one the static web assets SDK writes.");

        var targets = SourceFiles.Read("Bit.BlazorUI", "buildTransitive", "Bit.BlazorUI.targets");
        StringAssert.Contains(targets, @"<BitBlazorUIScssPath Condition=""'$(BitBlazorUIScssPath)' == ''"">$([System.IO.Path]::GetFullPath('$(MSBuildThisFileDirectory)..\scss'))</BitBlazorUIScssPath>");

        var folder = Path.GetFullPath(Path.Combine(SourceFiles.GetDirectory("Bit.BlazorUI", "buildTransitive"), "..", "scss"));
        var partials = Directory.EnumerateFiles(folder, "*.scss").Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();

        CollectionAssert.AreEqual(new[] { "_bit-css-variables.scss", "_bit-media-queries.scss" }, partials);
    }

    [TestMethod]
    public void TheDemoShouldReadTheShippedVariablesRatherThanACopy()
    {
        var path = SourceFiles.GetPath("Demo", "Client", "Bit.BlazorUI.Demo.Client.Core", "Styles", "abstracts", "_bit-css-variables.scss");
        var demo = SourceFiles.StripScssComments(SourceFiles.ReadFullPath(path));

        Assert.IsEmpty(ReadDeclarations(demo), "The demo's _bit-css-variables.scss declares variables of its own rather than importing the shipped ones.");

        var import = Regex.Match(demo, @"@import\s+'(?<target>[^']+)';");
        Assert.IsTrue(import.Success, "The demo's _bit-css-variables.scss imports nothing.");

        var target = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, Path.GetDirectoryName(import.Groups["target"].Value)!,
                                                   "_" + Path.GetFileName(import.Groups["target"].Value) + ".scss"));

        Assert.AreEqual(GetPartialPath("_bit-css-variables.scss"), target, "The demo's _bit-css-variables.scss does not import the shipped partial.");
    }



    private sealed record Declaration(string Name, string Value);

    private sealed record Variable(string Name, string Value, string Token);

    private static string GetPartialPath(string name) => SourceFiles.GetPath("Bit.BlazorUI", "scss", name);

    private static string ReadPartial(string name) => SourceFiles.ReadFullPath(GetPartialPath(name));

    private static IReadOnlyList<Declaration> ReadDeclarations(string stylesheet)
    {
        return VariableDeclaration().Matches(SourceFiles.StripScssComments(stylesheet))
                                    .Select(m => new Declaration(m.Groups["name"].Value, m.Groups["value"].Value.Trim()))
                                    .ToArray();
    }

    private static IReadOnlyList<Variable> ReadVariables()
    {
        var declarations = ReadDeclarations(ReadPartial("_bit-css-variables.scss"));

        Assert.IsNotEmpty(declarations, "No variable was read out of scss/_bit-css-variables.scss.");

        var unread = declarations.Where(d => FirstToken(d.Value) is null).Select(d => d.Name).ToArray();
        CollectionAssert.AreEqual(Array.Empty<string>(), unread, $"Variables that are no var() of a --bit-* token: {string.Join(", ", unread)}");

        return [.. declarations.Select(d => new Variable(d.Name, d.Value, FirstToken(d.Value)!))];
    }

    private static bool IsMotionFullSource(string token) => token.StartsWith("--bit-mot-", StringComparison.Ordinal) &&
                                                            token.EndsWith("-full", StringComparison.Ordinal);

    private static string? FirstToken(string value)
    {
        var match = LeadingToken().Match(value);

        return match.Success ? match.Groups["token"].Value : null;
    }

    /// <summary>
    /// The name and the media query of every mixin of a stylesheet whose media query writes the caller's @content and
    /// nothing else: a mixin that drops or adds to it is not read, so it is missing from the mixins compared.
    /// </summary>
    private static Dictionary<string, string> ReadMixins(string stylesheet)
    {
        return MediaMixin().Matches(SourceFiles.StripScssComments(stylesheet))
                           .ToDictionary(m => m.Groups["name"].Value, m => m.Groups["query"].Value.Trim(), StringComparer.Ordinal);
    }

    /// <summary>The value of every public constant of BitCss.Var, the library's list of its global tokens.</summary>
    private static IReadOnlyList<string> GetGlobalTokens()
    {
        var tokens = new List<string>();

        void Collect(Type type)
        {
            tokens.AddRange(type.GetFields(BindingFlags.Public | BindingFlags.Static)
                                .Where(f => f.IsLiteral && f.FieldType == typeof(string))
                                .Select(f => (string)f.GetRawConstantValue()!));

            foreach (var nested in type.GetNestedTypes(BindingFlags.Public)) Collect(nested);
        }

        Collect(typeof(BitCss.Var));

        Assert.IsTrue(tokens.Count > 100, "BitCss.Var was expected to list the global tokens.");

        return tokens;
    }

    /// <summary>
    /// The --bit-env-* tokens of Bit.BlazorUI.Extras: the safe-area insets its stylesheet declares, and the window size
    /// its script writes.
    /// </summary>
    private static IReadOnlyList<string> GetExtrasEnvironmentTokens()
    {
        var stylesheet = SourceFiles.StripScssComments(SourceFiles.Read("Bit.BlazorUI.Extras", "Styles", "extra-general.scss"));
        var script = SourceFiles.Read("Bit.BlazorUI.Extras", "Scripts", "general.ts");

        var tokens = DeclaredEnvironmentToken().Matches(stylesheet).Select(m => m.Groups["token"].Value)
                     .Concat(ScriptEnvironmentToken().Matches(script).Select(m => m.Groups["token"].Value))
                     .Distinct(StringComparer.Ordinal)
                     .ToArray();

        Assert.IsNotEmpty(tokens, "No --bit-env-* token was found in Bit.BlazorUI.Extras.");

        return tokens;
    }

    [GeneratedRegex(@"^\$(?<name>[a-z0-9-]+):\s*(?<value>[^;]+);[ \t]*$", RegexOptions.Multiline)]
    private static partial Regex VariableDeclaration();

    [GeneratedRegex(@"^var\((?<token>--bit-[a-z0-9-]+)[,)]")]
    private static partial Regex LeadingToken();

    [GeneratedRegex(@"var\((?<token>--bit-[a-z0-9-]+)[,)]")]
    private static partial Regex TokenReference();

    [GeneratedRegex(@"(?<token>--bit-clr-[a-z0-9-]+)\s*:")]
    private static partial Regex DeclaredColorToken();

    [GeneratedRegex(@"(?<token>--bit-env-[a-z0-9-]+)\s*:")]
    private static partial Regex DeclaredEnvironmentToken();

    [GeneratedRegex(@"setProperty\('(?<token>--bit-env-[a-z0-9-]+)'")]
    private static partial Regex ScriptEnvironmentToken();

    [GeneratedRegex(@"@mixin (?<name>[a-z-]+) \{\s*@media (?<query>[^\n]+?)\s*\{\s*@content;\s*\}\s*\}")]
    private static partial Regex MediaMixin();
}
