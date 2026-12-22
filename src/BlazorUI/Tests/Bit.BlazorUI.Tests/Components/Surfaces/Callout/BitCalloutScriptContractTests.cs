using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Callout;

/// <summary>
/// Pins what ties Callouts.ts - which relocates every open popup into a chain of display: contents copies of the
/// ancestors it leaves - to the C# and the stylesheets around it. None of it is visible to a bUnit render, which
/// never runs the script: the arguments of the toggle are matched by position alone, the chain is styled by the
/// markers the script writes on it, and a callout opened inside another one sits under that one in the chain, so
/// it inherits every variable the outer one is given inline unless its own rule resets it.
/// </summary>
[TestClass]
public class BitCalloutScriptContractTests
{
    [TestMethod]
    public void CalloutsToggleShouldTakeItsArgumentsInTheOrderTheBridgeSendsThem()
    {
        var script = StripComments(ReadFile("Bit.BlazorUI", "Scripts", "Callouts.ts"));
        var bridge = StripComments(ReadFile("Bit.BlazorUI", "Extensions", "JsInterop", "CalloutsJsRuntimeExtensions.cs"));

        var signature = Regex.Match(script, @"export function toggle\((?<params>.*?)\)\s*\{", RegexOptions.Singleline);
        Assert.IsTrue(signature.Success, "Callouts.toggle was not found in Callouts.ts.");

        var parameters = Regex.Matches(signature.Groups["params"].Value, @"^\s*(\w+)\s*:", RegexOptions.Multiline)
                              .Select(m => m.Groups[1].Value)
                              .ToArray();

        // The toggle and the calls that toggle as one of their steps (Callouts.open, Callouts.close) all send the arguments
        // BitCalloutToggleArgs puts together.
        StringAssert.Contains(bridge, "\"BitBlazorUI.Callouts.toggle\",\n            BitCalloutToggleArgs(");

        var call = Regex.Match(bridge, @"object\?\[\] BitCalloutToggleArgs<.*?return\s*\[(?<args>.*?)\];", RegexOptions.Singleline);
        Assert.IsTrue(call.Success, "BitCalloutToggleArgs was not found in CalloutsJsRuntimeExtensions.cs.");

        // An enum crosses as its number, cast where the bridge passes it.
        var arguments = call.Groups["args"].Value.Split(',').Select(a => Regex.Replace(a.Trim(), @"^\(int\)", "")).ToArray();

        // A JS function binds its arguments by position: one added on a side alone, or two swapped, shifts every
        // value after it onto the wrong parameter - the rootId the chain copies the root by among them.
        CollectionAssert.AreEqual(parameters, arguments);
    }

    [TestMethod]
    [DataRow("open")]
    [DataRow("close")]
    public void CalloutsOpenAndCloseShouldTakeTheirArgumentsInTheOrderTheBridgeSendsThem(string name)
    {
        var script = StripComments(ReadFile("Bit.BlazorUI", "Scripts", "Callouts.Surface.ts"));
        var bridge = StripComments(ReadFile("Bit.BlazorUI", "Extensions", "JsInterop", "CalloutsJsRuntimeExtensions.cs"));

        var signature = Regex.Match(script, $@"export function {name}\((?<params>.*?)\)\s*:\s*number\s*\{{", RegexOptions.Singleline);
        Assert.IsTrue(signature.Success, $"Callouts.{name} was not found in Callouts.Surface.ts.");

        var parameters = Regex.Matches(signature.Groups["params"].Value, @"^\s*(\.\.\.)?(\w+)\s*:", RegexOptions.Multiline)
                              .Select(m => m.Groups[1].Value + m.Groups[2].Value)
                              .ToArray();

        var call = Regex.Match(bridge, $@"""BitBlazorUI\.Callouts\.{name}"",\s*\[(?<args>.*?)\]\);", RegexOptions.Singleline);
        Assert.IsTrue(call.Success, $"The call of BitBlazorUI.Callouts.{name} was not found in CalloutsJsRuntimeExtensions.cs.");

        // The arguments of the toggle are spread in last, where the script gathers them up again.
        var arguments = call.Groups["args"].Value.Split(',').Select(a => Regex.Replace(a.Trim(), @"^\.\.\s*", "...")).ToArray();

        CollectionAssert.AreEqual(parameters, arguments);
        Assert.AreEqual("...toggleArgs", parameters[^1]);
    }

    [TestMethod]
    public void CalloutsChainShouldBeMarkedTheWayTheStylesheetSelectsIt()
    {
        var script = ReadFile("Bit.BlazorUI", "Scripts", "Callouts.ts");
        var general = ReadFile("Bit.BlazorUI", "Styles", "general.scss");

        // Every link of the chain copies the classes of what it stands for, so it is kept from drawing their
        // ::before and ::after loose in the body; the element the parts sit in pins their fixed positioning
        // against a descendant rule of the page that now matches them.
        StringAssert.Contains(script, "wanted.set('data-bit-callout-link', '')");
        StringAssert.Contains(script, "holder.setAttribute('data-bit-callout-holder', '')");

        StringAssert.Contains(general, "[data-bit-callout-link]::before,\n[data-bit-callout-link]::after {\n    content: none !important;");
        StringAssert.Contains(general, "[data-bit-callout-holder] > * {\n    position: fixed !important;");
    }

    [TestMethod]
    public void CalloutsOverlayClickShouldBeHeardAheadOfBlazor()
    {
        var script = StripComments(ReadFile("Bit.BlazorUI", "Scripts", "Callouts.ts"));

        StringAssert.Contains(script, "export function dismissOnOverlayClick(");

        // The overlay's own Blazor handler dismisses the innermost callout on the same click, so the listener that
        // dismisses the ones under it too has to run first and keep the click from reaching that handler: on the
        // window, in the capture phase, added as the script loads: at the top level of the file, or of a namespace block of
        // it (one level in), never inside a function.
        var listener = Regex.Match(script, @"\n(?:    )?window\.addEventListener\('click',(?<body>.*?)\},\s*true\);", RegexOptions.Singleline);
        Assert.IsTrue(listener.Success, "The capture-phase click listener on the window was not found in Callouts.ts.");
        StringAssert.Contains(listener.Groups["body"].Value, "Callouts.dismissOnOverlayClick(");
        StringAssert.Contains(listener.Groups["body"].Value, "stopImmediatePropagation()");
    }

    [TestMethod]
    public void BitCalloutShouldResetEveryPrivateVariableItWritesInline()
    {
        var component = ReadFile("Bit.BlazorUI", "Components", "Surfaces", "Callout", "BitCallout.razor.cs");
        var stylesheet = SourceFiles.ReadStylesheet("Bit.BlazorUI", "Components", "Surfaces", "Callout", "BitCallout.scss");

        var written = Regex.Matches(component, @"\$""(--bit-clo-[a-z-]+):")
                           .Select(m => m.Groups[1].Value)
                           .Distinct()
                           .ToArray();

        Assert.IsTrue(written.Length > 0, "BitCallout no longer writes a private variable inline; this test has nothing left to pin.");

        // A callout opened inside another one is its descendant - in the page, and in the chain it is relocated
        // into - so without a reset in its own rule it would be sized by the outer one's parameters.
        foreach (var variable in written)
        {
            StringAssert.Contains(stylesheet, $"{variable}: initial;", $"{variable} is written inline but never reset, so it inherits into a nested callout.");
        }
    }

    [TestMethod]
    public void TheChainShouldCopyAsADivEveryElementThatPermitsNoRoleNone()
    {
        var script = StripComments(ReadFile("Bit.BlazorUI", "Scripts", "Callouts.ts"));

        var list = Regex.Match(script, @"MIRRORED_TAGS\s*=\s*\[(?<tags>[^\]]*)\]");
        Assert.IsTrue(list.Success, "MIRRORED_TAGS was not found in Callouts.ts.");

        var tags = Regex.Matches(list.Groups["tags"].Value, "'(?<tag>[a-z0-9]+)'").Select(m => m.Groups["tag"].Value).ToArray();

        // A copy of any other tag than div takes role="none" to stay out of the accessibility tree, which these do
        // not allow (a <main role="none"> fails aria-allowed-role), so they are copied as a div.
        foreach (var tag in new[] { "main", "dt", "dd", "caption" })
        {
            CollectionAssert.DoesNotContain(tags, tag, $"A copy of <{tag}> would carry a role it does not permit.");
        }

        CollectionAssert.Contains(tags, "nav");
        CollectionAssert.Contains(tags, "section");
    }

    private static string StripComments(string source)
    {
        return Regex.Replace(source, @"//[^\n]*", string.Empty);
    }

    // The path is relative to the BlazorUI folder this test file sits five levels under.
    private static string ReadFile(params string[] segments)
    {
        var path = Path.GetFullPath(Path.Combine([Path.GetDirectoryName(GetThisFile())!, "..", "..", "..", "..", "..", .. segments]));

        Assert.IsTrue(File.Exists(path), $"Missing {path}.");

        return File.ReadAllText(path).Replace("\r\n", "\n");
    }

    private static string GetThisFile([CallerFilePath] string thisFile = "") => thisFile;
}
