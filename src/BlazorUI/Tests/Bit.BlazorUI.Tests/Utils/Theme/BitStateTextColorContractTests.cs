using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils.Theme;

/// <summary>
/// Pins that what a component says about a state (an error message, a counter past its limit, the status of a file) is
/// written in the readable shade of that state's color.
/// </summary>
/// <remarks>
/// The main color of a role (<c>$clr-err</c>) is picked to fill a surface: as text it is 3.55:1 on the page of the light
/// Cupertino palette and 4.39:1 on a secondary surface of the light Fluent one, under the 4.5:1 text needs. The role's
/// foreground (<c>$clr-err-fg</c>) is the shade <see cref="BitThemePaletteContrastTests"/> measures on every surface of
/// every packaged palette.
/// </remarks>
[TestClass]
public sealed class BitStateTextColorContractTests
{
    // The main color of a role, straight or as the default of a variable. A main color used otherwise (mixed into another,
    // as the terminal of BitCodeBlock does) is not read as one.
    private const string StateColor = @"(?:\$clr-(?:err|suc|wrn|swr)|var\(\s*--bit-[A-Za-z0-9-]+\s*,\s*#\{\$clr-(?:err|suc|wrn|swr)\}\s*\))";

    private static readonly Regex PlainStateColor = new($@"^\s*color:\s*{StateColor}\s*;", RegexOptions.Compiled | RegexOptions.Multiline);

    // A Sass variable of the stylesheet that stands for one ($rte-error), which a text may be written in by its name.
    private static readonly Regex StateColorAlias = new($@"^\s*(?<name>\$[A-Za-z0-9_-]+):\s*(?<color>{StateColor})\s*;", RegexOptions.Compiled | RegexOptions.Multiline);

    // What is drawn with a text color but is a graphic, which needs 3:1: the component, and how many there are of it.
    private static readonly Dictionary<string, int> Graphics = new()
    {
        ["BitCommandPalette"] = 1, // the icon over the error state
        ["BitErrorBoundary"] = 1, // the icon over the title
        ["BitFileManager"] = 1, // the glyph of a folder, beside its name
        ["BitFileUpload"] = 1, // the icon of a drop zone a file is refused by
        ["BitRating"] = 1, // the stars of an invalid rating
    };

    [TestMethod]
    public void TheTextOfAStateShouldBeWrittenInTheReadableShadeOfItsColor()
    {
        var found = new[] { "Bit.BlazorUI", "Bit.BlazorUI.Extras", "Bit.BlazorUI.AI" }
            .SelectMany(project => Directory.EnumerateFiles(SourceFiles.GetDirectory(project, "Components"), "*.scss", SearchOption.AllDirectories))
            .Select(path => (Component: Path.GetFileNameWithoutExtension(path), Count: PlainStateColor.Count(ResolveAliases(SourceFiles.StripScssComments(SourceFiles.ReadFullPath(path))))))
            .Where(file => file.Count > 0)
            .ToDictionary(file => file.Component, file => file.Count);

        var failures = found.Keys.Union(Graphics.Keys)
            .Where(component => found.GetValueOrDefault(component) != Graphics.GetValueOrDefault(component))
            .Select(component => $"{component}: {found.GetValueOrDefault(component)} found, {Graphics.GetValueOrDefault(component)} listed as graphics")
            .ToList();

        Assert.AreEqual(0, failures.Count,
            "Text takes the readable shade of a role ($clr-err-fg), never its main color ($clr-err). A graphic is listed in Graphics:" +
            Environment.NewLine + string.Join(Environment.NewLine, failures));
    }

    private static string ResolveAliases(string stylesheet)
    {
        foreach (Match alias in StateColorAlias.Matches(stylesheet))
        {
            stylesheet = Regex.Replace(stylesheet, $@"{Regex.Escape(alias.Groups["name"].Value)}(?![A-Za-z0-9_-])", _ => alias.Groups["color"].Value);
        }

        return stylesheet;
    }
}
