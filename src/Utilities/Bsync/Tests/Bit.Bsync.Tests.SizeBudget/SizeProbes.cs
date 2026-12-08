using System.Diagnostics;
using System.Text;

namespace Bit.Bsync.Tests.SizeBudget;

/// <summary>Publishes the probes of <c>Tests/SizeProbes</c> (see its <c>Directory.Build.props</c>).</summary>
public static class SizeProbes
{
    public const string Baseline = "Baseline";
    public const string IndexedDb = "IndexedDb";
    public const string BsqliteBaseline = "BsqliteBaseline";
    public const string Bsqlite = "Bsqlite";

    /// <summary>Every probe, in publish order.</summary>
    public static readonly string[] All = [Baseline, IndexedDb, BsqliteBaseline, Bsqlite];

    /// <summary>The default variant: Release, the Blazor WebAssembly trimming defaults, InvariantGlobalization.</summary>
    public const string Trimmed = "trimmed";

    /// <summary>The trimmed variant plus <c>RunAOTCompilation</c> and <c>WasmStripILAfterAOT</c>.</summary>
    public const string Aot = "aot";

    /// <summary><c>src/Utilities/Bsync</c>, found from the test's output folder.</summary>
    public static string BsyncRoot { get; } = FindBsyncRoot();

    public static string ProbesFolder => Path.Combine(BsyncRoot, "Tests", "SizeProbes");

    public static string BudgetFile => Path.Combine(ProbesFolder, "size-budget.json");

    /// <summary>Where a variant's probes are published and its report and logs are written.</summary>
    public static string OutputFolder(string variant) => Path.Combine(AppContext.BaseDirectory, "size-probes", variant);

    /// <summary>Publishes <paramref name="probe"/> into a fresh folder and returns that folder.</summary>
    public static string Publish(string probe, string variant)
    {
        var output = Path.Combine(OutputFolder(variant), probe);
        if (Directory.Exists(output))
        {
            Directory.Delete(output, recursive: true);
        }

        var project = Path.Combine(ProbesFolder, probe, $"Bit.Bsync.SizeProbes.{probe}.csproj");
        var log = Path.Combine(OutputFolder(variant), $"{probe}.publish.log");
        Run(["publish", project, "-c", "Release", "-o", output, "-nologo", "-tl:off", $"-p:SizeProbeVariant={variant}"],
            log, variant == Aot ? TimeSpan.FromMinutes(60) : TimeSpan.FromMinutes(20));
        return output;
    }

    /// <summary>The SDK that <c>src/global.json</c> selects, as the probes are published with it.</summary>
    public static string SdkVersion() => Run(["--version"], log: null, TimeSpan.FromMinutes(2)).Trim();

    /// <summary>
    /// Whether the <c>wasm-tools</c> workload is installed. With it, the trimmed publish relinks the runtime
    /// (InvariantGlobalization turns that on) and <c>dotnet.native.wasm</c> is smaller; without it the absolute sizes
    /// differ from the recorded ones, so the gate requires it, as Boilerplate's own publish has it.
    /// </summary>
    public static bool HasWasmTools()
    {
        var list = Run(["workload", "list"], log: null, TimeSpan.FromMinutes(5));
        return list.Split('\n').Any(line => line.TrimStart().StartsWith("wasm-tools ", StringComparison.Ordinal));
    }

    private static string Run(IReadOnlyList<string> arguments, string? log, TimeSpan timeout)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            // Inside src, so src/global.json picks the SDK (and the workload band).
            WorkingDirectory = BsyncRoot,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        // A build started from a test must not join the test host's MSBuild node or inherit its test settings.
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        start.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        start.Environment["DOTNET_NOLOGO"] = "1";
        start.Environment.Remove("MSBuildExtensionsPath");
        start.Environment.Remove("MSBuildSDKsPath");
        start.Environment.Remove("MSBUILD_EXE_PATH");

        var output = new StringBuilder();
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) { lock (output) { output.AppendLine(e.Data); } } };
        process.Start();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        if (!process.WaitForExit(timeout))
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"dotnet {string.Join(' ', arguments)} did not finish in {timeout}.");
        }

        process.WaitForExit();
        string text;
        lock (output)
        {
            text = output.ToString();
        }

        if (log is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(log)!);
            File.WriteAllText(log, text);
        }

        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(
                $"dotnet {string.Join(' ', arguments)} exited with {process.ExitCode}{(log is null ? "" : $"; see {log}")}:{Environment.NewLine}{text[Math.Max(0, text.Length - 4000)..]}");
        }

        return text;
    }

    private static string FindBsyncRoot()
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            if (File.Exists(Path.Combine(folder.FullName, "Bit.Bsync.slnx")))
            {
                return folder.FullName;
            }
        }

        throw new InvalidOperationException($"No Bit.Bsync.slnx above {AppContext.BaseDirectory}: run the tests from the source tree.");
    }
}
