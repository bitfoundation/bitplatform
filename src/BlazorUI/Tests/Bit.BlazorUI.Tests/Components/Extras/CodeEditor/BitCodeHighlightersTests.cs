using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CodeEditor;

/// <summary>
/// The packages highlight code with one description of every language (BitCodeLanguages in the core) and two engines over
/// it: the .NET one BitCodeBlock and the AI code block draw with, and BitCodeEditor's tokenizer, which runs in the browser
/// a line at a time as it is typed and is handed the same description by the editor. These hold the two to the same tokens
/// for code both of them read alike - every language the editor is handed - by running the compiled tokenizer under Node.js
/// (Scripts/tokenize.mjs) and the .NET one beside it. What only one engine knows (the C# of a Razor file, Markdown) is left
/// out of the samples on purpose. Inconclusive only where no Node.js can be started at all.
/// </summary>
[TestClass]
public sealed class BitCodeHighlightersTests
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(2);

    // Each kind as both engines name its class (bit-cdb-kwd, bit-cde-kwd).
    private static readonly Dictionary<BitAiTokenKind, string> Kinds = new()
    {
        [BitAiTokenKind.Keyword] = "kwd", [BitAiTokenKind.Type] = "typ", [BitAiTokenKind.String] = "str",
        [BitAiTokenKind.Number] = "num", [BitAiTokenKind.Comment] = "cmt", [BitAiTokenKind.Function] = "fnc",
        [BitAiTokenKind.Operator] = "opr", [BitAiTokenKind.Punctuation] = "pnc", [BitAiTokenKind.Property] = "prp",
        [BitAiTokenKind.Tag] = "tag", [BitAiTokenKind.Attribute] = "atr", [BitAiTokenKind.Constant] = "cst",
        [BitAiTokenKind.Inserted] = "ins", [BitAiTokenKind.Deleted] = "del", [BitAiTokenKind.Meta] = "met",
        [BitAiTokenKind.Label] = "lab", [BitAiTokenKind.Variable] = "vrb",
    };

    private static readonly (string Language, string Code)[] Samples =
    [
        ("csharp", """
            using System.Text;

            namespace Demo;

            // A counter.
            public sealed class Counter : IDisposable
            {
                /* The count,
                   so far. */
                private int _count = 0x1F;
                private readonly double _rate = 1.5e3;

                [Parameter] public string? Name { get; set; } = "a \"quoted\" name";

                public async Task<bool> RunAsync(List<int> items)
                {
                    var sum = items.Where(i => i > 0).Sum();
                    if (sum >= 10 && Name is not null) return true;
                    return await Task.FromResult(false);
                }

                public void Dispose() => _count = default;
            }
            """),
        ("csharp", """"
            var path = @"C:\temp\""quoted""";
            var text = $"{Name} has {count} items";
            var both = $@"{path}\file";
            var raw = """
                a "raw" string
                """;
            #if DEBUG
            char c = 'x';
            #endif
            """"),
        ("powershell", """
            # The files.
            <# A block
               comment #>
            param([string]$Path = "C:\temp")
            Get-ChildItem -Path $Path -Recurse | Where-Object { $_.Length -gt 1kb -and $true }
            $env:Path += ";`"quoted`""
            $n = [int]$Count + [datetime]::Now.Day
            dotnet build -c Release; git status
            $q = '''' + 'it''s'
            """),
        ("bash", """
            #!/usr/bin/env bash
            # Builds the app.
            export NAME=demo
            cd /app && echo "building $NAME" | tee build.log
            if [ -f build.log ]; then
                npm run build --prod -v 2>/dev/null
            fi
            VERSION=1.2 ./deploy.sh "$NAME" \
                --force # and done
            """),
        ("javascript", """
            import { load } from './data.js';

            // Loads and counts.
            export async function count(items) {
                const total = items.filter(i => i > 0).length;
                let label = 'items';
                return { total, label, done: true, missing: null, nan: NaN };
            }

            /* A class,
               with a decorator. */
            @sealed
            class Box extends Array {
                constructor(size) { super(); this.size = size ?? 4; }
            }
            """),
        ("python", """"
            import os

            """The files,
            counted. It's quick."""

            # Counts the files.
            @cache
            def count(path: str) -> int:
                total = 0
                for name in os.listdir(path):
                    if name.endswith('.py') and not name.startswith("_"):
                        total += 1
                return total if total > 0 else None
            """"),
        ("json", """
            {
              "name": "bit",
              "version": 10.6,
              "private": true,
              "tags": ["ui", "blazor"],
              "license": null
            }
            """),
        ("html", """
            <!DOCTYPE html>
            <html lang="en">
            <!-- A page,
                 with a comment. -->
            <body class="page" hidden>
                <a href="https://bitplatform.dev" title='bit'>bit &amp; more</a>
                <input type="text" disabled />
            </body>
            </html>
            """),
        ("css", """
            /* The page. */
            .page > a:hover {
                font-size: 1.25rem;
                margin: 0 auto !important;
                background: url(https://bitplatform.dev/x.png) no-repeat;
                color: currentColor;
            }

            @media (min-width: 600px) {
                .page { display: none; }
            }
            """),
        ("sql", """
            -- The active users.
            SELECT u.id, u.name, COUNT(*) AS total
            FROM users u
            INNER JOIN orders o ON o.user_id = u.id
            WHERE u.active = true AND u.name LIKE 'a%'
            GROUP BY u.id, u.name
            HAVING COUNT(*) > 5
            ORDER BY total DESC;
            SELECT '''' AS quote, 'it''s' AS word FROM dual WHERE id = 1;
            """),
        ("go", """
            package main

            import "fmt"

            // main prints.
            func main() {
                var count int = 42
                for i := 0; i < count; i++ {
                    fmt.Println("go", i, nil)
                }
            }
            """),
        ("rust", """
            use std::fmt;

            // A point.
            #![allow(dead_code)]
            #[derive(Debug)]
            pub struct Point {
                x: i32,
                y: i32,
            }

            impl Point {
                pub fn new(x: i32, y: i32) -> Self {
                    let sum = x + y;
                    Point { x, y }
                }
            }

            #[tokio::main]
            async fn main() {}

            fn longest<'a>(x: &'a str, y: &'a str) -> &'static str {
                let c = 'x';
                'outer: loop { break 'outer; }
                x
            }
            """),
        ("java", """
            package demo;

            // A greeter.
            @Service
            public final class Greeter {
                private static final int COUNT = 3;

                public String greet(String name) {
                    if (name == null) return "nobody";
                    return "hello " + name;
                }
            }
            """),
        ("yaml", """
            # The build.
            name: build
            on:
              push:
                branches: [ develop ]
            jobs:
              build:
                runs-on: ubuntu-latest
                timeout-minutes: 30
                steps:
                  - uses: actions/checkout
                    with:
                      fetch-depth: 0
                      lfs: true
            """),
        ("toml", """
            # The settings.
            [server]
            host = "localhost"
            port = 8080
            debug = true
            """),
        // A hunk's own "--- note" and "+++ note" are a deletion and an insertion, and the headers after it name files again;
        // outside a hunk "---" and "+++" are headers only before a space or the end of the line, and "@" only as "@@".
        ("diff", """
            diff --git a/a.sql b/a.sql
            old mode 100644
            new mode 100755
            index 83db48f..f735c20
            --- a/a.sql
            +++ b/a.sql
            @@ -1,3 +1,3 @@
             select 1;
            --- old note
            +++ new note
             select 2;
            diff --git a/old.txt b/b.txt
            similarity index 90%
            rename from old.txt
            rename to b.txt
            --- a/b.txt
            +++ b/b.txt
            @@ -1 +1 @@
            -two
            +three
            ---
            +++x
            ---y
            @ not a header
            diff --git a/c.txt b/c.txt
            new file mode 100644
            index 0000000..e69de29
            diff --git a/logo.png b/logo.png
            index 1f2e3d4..5a6b7c8 100644
            Binary files a/logo.png and b/logo.png differ
            binary files are lower case here
            diff --git a/icon.png b/icon.png
            index 1f2e3d4..5a6b7c8 100644
            GIT binary patch
            literal 12
            Tcmd1QD9cDzXJ%<-WN8EL

            delta 7
            OcmZ3+-UW!-+uRd

            literal 12 not a block
            diff --git a/d.txt b/d.txt
            deleted file mode 100644
            diff --git a/e.txt b/f.txt
            dissimilarity index 60%
            copy from e.txt
            copy to f.txt
            renamed nothing
            """),
    ];

    [TestMethod]
    public void TheEditorsTokenizerShouldDrawTheTokensTheDotNetHighlighterDraws()
    {
        var cases = new JsonArray();
        foreach (var (language, code) in Samples)
        {
            var data = BitCodeEditorLanguage.BuiltInScript(language);
            Assert.IsNotNull(data, $"{language} is not a built-in language of the editor.");
            cases.Add(new JsonObject { ["language"] = language, ["data"] = data, ["code"] = Normalize(code) });
        }

        var scripts = SourceFiles.GetDirectory("Tests", "Bit.BlazorUI.Tests", "Components", "Extras", "CodeEditor", "Scripts");
        var modules = SourceFiles.GetPath("Bit.BlazorUI.Extras", "wwwroot", "scripts", "modules");
        var tokenizer = Path.Combine(modules, "BitCodeEditorTokenizer.js");

        Assert.IsTrue(File.Exists(tokenizer), $"Missing {tokenizer}; building Bit.BlazorUI.Extras compiles the tokenizer's TypeScript into it.");

        var input = Path.Combine(Path.GetTempPath(), $"bit-cde-tokenize-{Guid.NewGuid():N}.json");
        File.WriteAllText(input, cases.ToJsonString());

        string[][] editor;
        try
        {
            editor = Run(scripts, modules, input);
        }
        finally
        {
            File.Delete(input);
        }

        var failures = new StringBuilder();
        for (var i = 0; i < Samples.Length; i++)
        {
            var (language, code) = Samples[i];
            var expected = DotNetTokens(Normalize(code), language);
            var actual = editor[i];

            if (expected.SequenceEqual(actual)) continue;

            failures.AppendLine($"{language}:");
            foreach (var line in Diff(expected, actual)) failures.AppendLine($"    {line}");
        }

        Assert.AreEqual(0, failures.Length, $"The engines drew different tokens (- .NET, + the editor's tokenizer):{Environment.NewLine}{failures}");
    }

    // The .NET highlighter's tokens as the editor draws them: split at the ends of lines, as "line:kind:text".
    private static List<string> DotNetTokens(string code, string language)
    {
        var lineStarts = new List<int> { 0 };
        for (var i = 0; i < code.Length; i++) if (code[i] == '\n') lineStarts.Add(i + 1);

        var result = new List<string>();
        foreach (var token in BitAiSyntaxHighlighter.Highlight(code, language))
        {
            var start = token.Start;
            var end = token.Start + token.Length;

            while (start < end)
            {
                var line = lineStarts.FindLastIndex(s => s <= start);
                var lineEnd = line + 1 < lineStarts.Count ? lineStarts[line + 1] - 1 : code.Length;
                var to = Math.Min(end, lineEnd);

                if (to > start) result.Add($"{line}:{Kinds[token.Kind]}:{code[start..to]}");

                start = Math.Max(to, lineEnd + 1);
            }
        }

        return result;
    }

    // The tokens of one engine and not the other, in order, as a reader would compare them.
    private static IEnumerable<string> Diff(List<string> expected, string[] actual)
    {
        var missing = expected.Except(actual).Select(t => $"- {t}");
        var extra = actual.Except(expected).Select(t => $"+ {t}");
        var lines = missing.Concat(extra).OrderBy(l => int.Parse(l[2..l.IndexOf(':')])).ToList();
        return lines.Count > 0 ? lines : ["(the same tokens, in another order)"];
    }

    private static string Normalize(string code) => code.Replace("\r\n", "\n");

    private static string[][] Run(string scripts, string modules, string input)
    {
        var info = new ProcessStartInfo("node")
        {
            WorkingDirectory = scripts,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
            StandardOutputEncoding = Encoding.UTF8,
        };
        info.ArgumentList.Add("tokenize.mjs");
        info.ArgumentList.Add(input);
        info.Environment["BIT_CDE_MODULES"] = modules;
        info.Environment["NO_COLOR"] = "1";

        var output = new StringBuilder();
        var errors = new StringBuilder();
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.Append(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (errors) errors.AppendLine(e.Data); };

        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            Assert.Inconclusive($"node could not be started ({e.Message}); the tokenizer's script tests need Node.js on the PATH.");
            throw;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (process.WaitForExit(RunTimeout) is false)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            process.WaitForExit();
            Assert.Fail($"node did not finish in {RunTimeout}.{Environment.NewLine}{errors}");
        }

        // The timed wait returns before the redirected streams are drained; this one waits for them too.
        process.WaitForExit();

        Assert.AreEqual(0, process.ExitCode, $"node exited with {process.ExitCode}.{Environment.NewLine}{errors}");

        return JsonSerializer.Deserialize<string[][]>(output.ToString())!;
    }
}
