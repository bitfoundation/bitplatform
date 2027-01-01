using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests;

/// <summary>
/// Runs the node:test files (*.test.mjs) of a component's Scripts folder against the lazy ES modules a package compiles
/// its TypeScript into, whose folder the files read from the BIT_MODULES environment variable, and fails with node's own
/// report when any of them fails. Inconclusive only where no Node.js can be started at all.
/// </summary>
internal static class NodeScriptTests
{
    private static readonly TimeSpan _runTimeout = TimeSpan.FromMinutes(3);

    public static void Run(string package, params string[] scriptsFolder)
    {
        var scripts = SourceFiles.GetDirectory(["Tests", "Bit.BlazorUI.Tests", .. scriptsFolder]);
        var files = Directory.GetFiles(scripts, "*.test.mjs").OrderBy(f => f, StringComparer.Ordinal).ToArray();
        Assert.IsTrue(files.Length > 0, $"No *.test.mjs file in {scripts}.");

        var info = new ProcessStartInfo("node")
        {
            WorkingDirectory = scripts,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        info.ArgumentList.Add("--test");
        info.ArgumentList.Add("--test-reporter=spec");
        foreach (var file in files) info.ArgumentList.Add(file);
        info.Environment["BIT_MODULES"] = SourceFiles.GetPath(package, "wwwroot", "scripts", "modules");
        info.Environment["NO_COLOR"] = "1";
        info.Environment.Remove("FORCE_COLOR");

        var output = new StringBuilder();
        using var process = new Process { StartInfo = info };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };

        try
        {
            process.Start();
        }
        catch (Win32Exception e)
        {
            Assert.Inconclusive($"node could not be started ({e.Message}); the script tests need Node.js on the PATH.");
            return;
        }

        process.BeginOutputReadLine();
        process.BeginErrorReadLine();

        if (process.WaitForExit(_runTimeout) is false)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            process.WaitForExit();
            Assert.Fail($"node --test did not finish in {_runTimeout}.{Environment.NewLine}{Report()}");
        }

        // The timed wait returns before the redirected streams are drained; this one waits for them too.
        process.WaitForExit();

        Assert.AreEqual(0, process.ExitCode, $"node --test exited with {process.ExitCode}.{Environment.NewLine}{Report()}");

        string Report()
        {
            lock (output) return output.ToString();
        }
    }
}
