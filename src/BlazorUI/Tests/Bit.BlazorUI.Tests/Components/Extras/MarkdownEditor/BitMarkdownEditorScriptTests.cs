using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.MarkdownEditor;

/// <summary>
/// Runs the node:test suite of what BitMarkdownEditor's script reports to .NET as the text changes
/// (Scripts/changes.test.mjs) against the module Bit.BlazorUI.Extras.Editors compiles
/// (wwwroot/scripts/modules/BitMarkdownEditor.js), and fails with node's own report when any of it fails. The test is
/// inconclusive only where no Node.js can be started at all.
/// </summary>
[TestClass]
public sealed class BitMarkdownEditorScriptTests
{
    private static readonly TimeSpan RunTimeout = TimeSpan.FromMinutes(3);

    [TestMethod]
    public async Task TheScriptSuiteShouldPassAgainstTheCompiledModule()
    {
        var modules = SourceFiles.GetPath("Bit.BlazorUI.Extras.Editors", "wwwroot", "scripts", "modules");
        Assert.IsTrue(File.Exists(Path.Combine(modules, "BitMarkdownEditor.js")), $"No BitMarkdownEditor.js in {modules}; building Bit.BlazorUI.Extras.Editors compiles it.");

        var info = new ProcessStartInfo("node")
        {
            WorkingDirectory = SourceFiles.GetDirectory("Tests", "Bit.BlazorUI.Tests", "Components", "Extras", "MarkdownEditor", "Scripts"),
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.ArgumentList.Add("--test");
        info.ArgumentList.Add("--test-reporter=spec");
        info.ArgumentList.Add("changes.test.mjs");
        info.Environment["BIT_MDE_MODULES"] = modules;
        info.Environment["NO_COLOR"] = "1";
        info.Environment.Remove("FORCE_COLOR");

        using var process = new Process { StartInfo = info };
        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            Assert.Inconclusive($"node could not be started ({e.Message}); the editor's script tests need Node.js on the PATH.");
            return;
        }

        var output = process.StandardOutput.ReadToEndAsync();
        var error = process.StandardError.ReadToEndAsync();
        try
        {
            await process.WaitForExitAsync().WaitAsync(RunTimeout);
        }
        catch (TimeoutException)
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail($"node --test did not finish in {RunTimeout}.");
        }

        Assert.AreEqual(0, process.ExitCode, $"node --test exited with {process.ExitCode}.{Environment.NewLine}{await output}{await error}");
    }
}
