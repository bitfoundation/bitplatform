using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Lists.Sortable;

/// <summary>
/// The contract of BitSortable's browser layer with the components that drag on it without rendering a BitSortable
/// (BL-51 §6.3): today the BlockEditor, which registers its own lists. It is internal to the packages, so nothing else pins it,
/// and a rename on either side would break the BlockEditor's drag with every BitSortable test still green. Pinned here:
/// the functions the BlockEditor calls, the options it passes (all of them, every one the layer reads), the calls the
/// layer makes on a list's .NET side and the BlockEditor's answers to them, the answer to a drag's start, and the
/// markup the layer finds its lists and items by.
/// </summary>
[TestClass]
public class BitSortableLayerContractTests
{
    private static string Layer => SourceFiles.Read("Bit.BlazorUI", "Components", "Lists", "Sortable", "BitSortable.ts");

    private static string EditorScript => SourceFiles.Read("Bit.BlazorUI.Extras.Editors", "Components", "BlockEditor", "BitBlockEditor.ts");

    private static string EditorMarkup => SourceFiles.Read("Bit.BlazorUI.Extras.Editors", "Components", "BlockEditor", "BitBlockEditor.razor");

    // The members of a TypeScript interface of the layer, by name.
    private static string[] InterfaceMembers(string name)
    {
        var body = Regex.Match(Layer, $@"interface {name} \{{(?<body>.*?)\n\s*\}}", RegexOptions.Singleline);
        Assert.IsTrue(body.Success, $"BitSortable.ts declares interface {name}.");
        var withoutComments = Regex.Replace(body.Groups["body"].Value, @"/\*\*.*?\*/", "", RegexOptions.Singleline);
        return [.. Regex.Matches(withoutComments, @"^\s*(\w+)\??:", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal)];
    }

    // The options object the BlockEditor registers its lists with, by key.
    private static string[] EditorOptions()
    {
        var literal = Regex.Match(EditorScript, @"const opts = \{(?<body>.*?)\n\s*\};", RegexOptions.Singleline);
        Assert.IsTrue(literal.Success, "BitBlockEditor.ts builds its lists' options as `const opts = { ... };`.");
        var withoutComments = Regex.Replace(literal.Groups["body"].Value, @"//[^\n]*", "");
        return [.. Regex.Matches(withoutComments, @"^\s*(\w+):", RegexOptions.Multiline).Select(m => m.Groups[1].Value).Order(StringComparer.Ordinal)];
    }

    // The calls the layer makes on a list's .NET side, by method name, with how many arguments each sends.
    private static Dictionary<string, int> LayerCalls()
    {
        var calls = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (Match m in Regex.Matches(Layer, @"(?:invokeDotNet|notifyDotNet|invokeAny)(?:<[^>(]*>)?\(\s*[\w.]+\s*,\s*'(?<name>\w+)'(?<args>[^)\n]*)\)"))
        {
            var args = m.Groups["args"].Value.Trim();
            var count = args.Length == 0 ? 0 : args.TrimStart(',').Split(',').Length;
            if (calls.TryGetValue(m.Groups["name"].Value, out var known)) Assert.AreEqual(known, count, $"The layer calls {m.Groups["name"].Value} with one number of arguments.");
            calls[m.Groups["name"].Value] = count;
        }
        return calls;
    }

    // The .NET method a [JSInvokable] identifier names on a type.
    private static MethodInfo Invokable(Type type, string identifier) =>
        type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
            .SingleOrDefault(m => m.GetCustomAttribute<JSInvokableAttribute>()?.Identifier == identifier)
        ?? throw new AssertFailedException($"{type.Name} has no [JSInvokable(\"{identifier}\")].");

    private static Type Unwrapped(Type type) =>
        type.IsGenericType && (type.GetGenericTypeDefinition() == typeof(Task<>) || type.GetGenericTypeDefinition() == typeof(ValueTask<>))
            ? type.GetGenericArguments()[0]
            : type;

    [TestMethod]
    public void TheFunctionsTheBlockEditorCalls_AreTheLayersExports()
    {
        var used = Regex.Matches(EditorScript, @"\bSortable\.(\w+)\(").Select(m => m.Groups[1].Value).Distinct().Order().ToArray();
        CollectionAssert.AreEqual(new[] { "configure", "register", "unregister" }, used);

        foreach (var name in used)
        {
            StringAssert.Matches(Layer, new Regex($@"export function {name}\("), $"BitSortable.ts exports {name}.");
        }
        StringAssert.Contains(Layer, "export function register(listEl: HTMLElement | null, ref: DotNetObject, opts: ListOptions)");
        StringAssert.Contains(Layer, "export function configure(listEl: HTMLElement | null, opts: ListOptions)");
    }

    [TestMethod]
    public void TheOptionsTheBlockEditorPasses_AreEveryOneTheLayerReads()
    {
        // All of them: an option left out would be read as undefined.
        CollectionAssert.AreEqual(InterfaceMembers("ListOptions"), EditorOptions());
        // Its lists take no keyboard drag (Alt+Shift and the arrows move blocks), so the layer's keyboard calls never reach it.
        StringAssert.Matches(EditorScript, new Regex(@"\bkeyboard: false,"));
    }

    [TestMethod]
    public void TheCallsAboutADrag_AreAnsweredByTheBlockEditor_WithItsListFirst()
    {
        var calls = LayerCalls();
        var bridge = Regex.Match(EditorScript, @"const methods: \{[^}]*\} = \{(?<body>[^}]*)\};");
        Assert.IsTrue(bridge.Success, "BitBlockEditor.ts maps the layer's calls to its own in `const methods = { ... };`.");
        var mapped = Regex.Matches(bridge.Groups["body"].Value, @"(\w+): '(\w+)'").ToDictionary(m => m.Groups[1].Value, m => m.Groups[2].Value);

        CollectionAssert.AreEquivalent(new[] { "OnDragStart", "OnDragOver", "OnDragEnd" }, mapped.Keys.ToArray());
        var sortable = typeof(BitSortable<string>);
        foreach (var (call, own) in mapped)
        {
            Assert.IsTrue(calls.TryGetValue(call, out var count), $"The layer makes the call {call}.");

            var layerSide = Invokable(sortable, call).GetParameters();
            var editor = Invokable(typeof(BitBlockEditor), own);
            var editorSide = editor.GetParameters();
            Assert.AreEqual(count, layerSide.Length, $"BitSortable's {call} takes what the layer sends.");
            Assert.AreEqual(count + 1, editorSide.Length, $"The BlockEditor's {own} takes the list, then what the layer sends.");
            Assert.AreEqual(typeof(string), editorSide[0].ParameterType, $"The BlockEditor's {own} takes the list's parent first.");
            CollectionAssert.AreEqual(
                layerSide.Select(p => p.ParameterType).ToArray(),
                editorSide.Skip(1).Select(p => p.ParameterType).ToArray(),
                $"The BlockEditor's {own} takes what BitSortable's {call} takes.");
            Assert.AreEqual(Unwrapped(Invokable(sortable, call).ReturnType), Unwrapped(editor.ReturnType), $"The BlockEditor's {own} answers what BitSortable's {call} does.");
        }
    }

    [TestMethod]
    public void TheAnswerToADragsStart_IsOneShapeOnBothSides()
    {
        var members = typeof(BitSortableStartResult).GetProperties()
            .Select(p => char.ToLowerInvariant(p.Name[0]) + p.Name[1..])
            .Order(StringComparer.Ordinal)
            .ToArray();
        CollectionAssert.AreEqual(InterfaceMembers("StartResult"), members);

        var start = Invokable(typeof(BitBlockEditor), "OnBlockDragStart");
        Assert.IsTrue(start.GetCustomAttributes<System.Diagnostics.CodeAnalysis.DynamicDependencyAttribute>().Any(d => d.Type == typeof(BitSortableStartResult)),
            "The BlockEditor keeps BitSortableStartResult's members from being trimmed, as it answers with one.");
    }

    [TestMethod]
    public void TheMarkupTheLayerFindsListsAndItemsBy_IsWhatTheBlockEditorRenders()
    {
        foreach (var (constant, attribute) in new[] { ("LIST", "data-bit-srt-list"), ("ITEM", "data-bit-srt-item"), ("KEY", "data-bit-srt-key") })
        {
            StringAssert.Contains(Layer, $"const {constant} = '{attribute}';");
            StringAssert.Contains(EditorMarkup, $"{attribute}=\"");
        }
        StringAssert.Contains(EditorMarkup, "data-bit-srt-item=\"true\"");
    }
}
