using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Extensions;

/// <summary>
/// The calls made in process on WebAssembly (InvokeSync, InvokeVoidSync and the others of their kind, FastInvoke among
/// them) take the answer the moment the script function returns: one that returned a promise would be left running, its
/// result and its error lost, on WebAssembly alone. This holds the functions they name to being synchronous.
/// </summary>
[TestClass]
public sealed partial class InvokeSyncContractTests
{
    private static readonly string[] Packages = ["Bit.BlazorUI", "Bit.BlazorUI.Extras", "Bit.BlazorUI.Legacy", "Bit.BlazorUI.AI"];

    [TestMethod]
    public void EveryFunctionCalledSynchronouslyShouldBeSynchronous()
    {
        var functions = ReadFunctions();
        var calls = Packages.SelectMany(p => EnumerateFiles(p, "*.cs"))
                            .SelectMany(f => SyncCall().Matches(File.ReadAllText(f)).Select(m => (File: Path.GetFileName(f), Identifier: m.Groups["id"].Value)))
                            .ToList();

        Assert.IsGreaterThan(300, calls.Count, "The synchronous calls were not found; the scan is broken.");

        var problems = new List<string>();
        foreach (var (file, identifier) in calls)
        {
            // The last two segments, the owner and the function: BitBlazorUI.Legacy.PdfReader.setup is PdfReader.setup.
            var name = string.Join('.', identifier.Split('.')[^2..]);

            if (functions.TryGetValue(name, out var returnsPromise) is false) problems.Add($"{file}: {identifier} was not found in the scripts");
            else if (returnsPromise) problems.Add($"{file}: {identifier} returns a promise, so it is called with Invoke or InvokeVoid");
        }

        Assert.AreEqual(0, problems.Count, string.Join(Environment.NewLine, problems));
    }

    [TestMethod]
    [DataRow("Utils.waitForAnimations")]
    [DataRow("FileUpload.setup")]
    [DataRow("ResourceTimeline.whenRendered")]
    public void AFunctionReturningAPromiseShouldBeRecognized(string name)
    {
        Assert.IsTrue(ReadFunctions()[name], $"{name} was read as a synchronous function.");
    }

    // Every exported function and static method of the scripts by its owner and name, with whether it returns a promise: it
    // is async, declares one or returns one from its own body (one level of nesting in, short of the functions inside it).
    private static Dictionary<string, bool> ReadFunctions()
    {
        var functions = new Dictionary<string, bool>(StringComparer.Ordinal);

        foreach (var file in Packages.SelectMany(p => EnumerateFiles(p, "*.ts")).Where(f => f.EndsWith(".d.ts", StringComparison.Ordinal) is false))
        {
            var lines = File.ReadAllText(file).ReplaceLineEndings("\n").Split('\n');
            var owner = "";

            for (var i = 0; i < lines.Length; i++)
            {
                if (Owner().Match(lines[i]) is { Success: true } type)
                {
                    owner = type.Groups["name"].Value.Split('.')[^1];
                    continue;
                }

                if (Function().Match(lines[i]) is not { Success: true } function) continue;

                var indent = function.Groups["indent"].Value;
                var end = Array.FindIndex(lines, i + 1, l => l.StartsWith(indent + "}", StringComparison.Ordinal));
                var text = string.Join('\n', lines[i..(end < 0 ? lines.Length : end + 1)]);
                var signature = text.IndexOf("{\n", StringComparison.Ordinal) is var body and >= 0 ? text[..body] : text;

                var returnsPromise = function.Groups["async"].Success
                                  || DeclaredPromise().IsMatch(signature)
                                  || Regex.IsMatch(text, $@"^ {{0,{indent.Length + 8}}}return [^;\n]*\bPromise\b", RegexOptions.Multiline);

                var name = $"{owner}.{function.Groups["name"].Value}";
                functions[name] = returnsPromise || functions.GetValueOrDefault(name);
            }
        }

        return functions;
    }

    private static IEnumerable<string> EnumerateFiles(string package, string pattern) =>
        Directory.EnumerateFiles(SourceFiles.GetDirectory(package), pattern, SearchOption.AllDirectories)
                 .Where(f => Path.GetRelativePath(SourceFiles.Root, f).Split(Path.DirectorySeparatorChar).Any(s => s is "obj" or "bin" or "node_modules" or "wwwroot") is false);

    [GeneratedRegex(@"\.(?:Invoke(?:Void|Script|ScriptVoid|Json|Array)?Sync|FastInvoke(?:Void)?)\s*(?:<(?:[^<>]|<[^<>]*>)*>)?\(\s*""(?<id>BitBlazorUI\.[\w.]+)""")]
    private static partial Regex SyncCall();

    [GeneratedRegex(@"^ *(?:export +)?(?:abstract +)?(?:class|namespace) +(?<name>[\w.]+)")]
    private static partial Regex Owner();

    [GeneratedRegex(@"^(?<indent> *)(?:public +)?(?:static|export) +(?<async>async +)?(?:function +)?(?<name>\w+) *(?:<[^(]*>)?\(")]
    private static partial Regex Function();

    [GeneratedRegex(@"\) *: *Promise<")]
    private static partial Regex DeclaredPromise();
}
