using System.Diagnostics;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace Bit.Bsync.PackageConsumer.Tests;

/// <summary>
/// One isolated cross-version run: its own directory under <c>artifacts</c>, its own package cache, and the dotnet
/// processes it starts, each with a log kept next to the evidence.
/// </summary>
internal sealed class CompatibilityRun
{
    private CompatibilityRun(string directory) => Directory = directory;

    /// <summary>The Bsync folder (<c>src/Utilities/Bsync</c>).</summary>
    public static string Root { get; } = Metadata("BsyncRoot");

    /// <summary>The version packed into <c>artifacts/packages</c> for this run.</summary>
    public static string PackageVersion { get; } = Metadata("BsyncPackageVersion");

    /// <summary>The consumers' NuGet configuration: <c>Bit.Bsync*</c> from the local feed, everything else from nuget.org.</summary>
    public static string NuGetConfig { get; } = Path.Combine(Root, "Tests", "PackageConsumers", "nuget.config");

    public string Directory { get; }

    public string Packages => Path.Combine(Directory, "packages");

    public static CompatibilityRun Create(string name)
    {
        var directory = Path.Combine(Root, "artifacts", name + "-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        return new CompatibilityRun(directory);
    }

    public static string Project(string relativePath) => Path.Combine(Root, relativePath.Replace('/', Path.DirectorySeparatorChar));

    /// <summary>Runs <c>dotnet</c> to completion and returns its output; a non-zero exit fails with the log's tail.</summary>
    public async Task<string> DotnetAsync(string label, TimeSpan timeout, params string[] arguments)
    {
        using var process = Start(arguments);
        var output = new StringBuilder();
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var cancellation = new CancellationTokenSource(timeout);
        try
        {
            await process.WaitForExitAsync(cancellation.Token);
        }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException($"{label} did not finish within {timeout}; see {Log(label)}.");
        }
        finally
        {
            process.WaitForExit();
            await File.WriteAllTextAsync(Log(label), output.ToString());
        }

        if (process.ExitCode != 0)
        {
            var text = output.ToString();
            throw new InvalidOperationException($"{label} exited with {process.ExitCode}; see {Log(label)}:{Environment.NewLine}{text[Math.Max(0, text.Length - 4000)..]}");
        }

        return output.ToString();
    }

    /// <summary>Starts a long-running <c>dotnet</c> process whose output goes to a log file; disposing stops it.</summary>
    public LoggedProcess StartLogged(string label, params string[] arguments) => new(Start(arguments), Log(label));

    public sealed class LoggedProcess : IAsyncDisposable
    {
        private readonly StringBuilder _output = new();
        private readonly string _log;

        public LoggedProcess(Process process, string log)
        {
            Process = process;
            _log = log;
            process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (_output) _output.AppendLine(e.Data); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (_output) _output.AppendLine(e.Data); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }

        public Process Process { get; }

        public async ValueTask DisposeAsync()
        {
            if (!Process.HasExited)
            {
                Process.Kill(entireProcessTree: true);
            }

            await Process.WaitForExitAsync();
            Process.WaitForExit();
            string text;
            lock (_output) text = _output.ToString();
            await File.WriteAllTextAsync(_log, text);
            Process.Dispose();
        }
    }

    public string Log(string label) => Path.Combine(Directory, label + ".log");

    public static string Sha256(string path) => Convert.ToHexStringLower(SHA256.HashData(File.ReadAllBytes(path)));

    /// <summary>The SHA-256 of every file under <paramref name="directory"/>, by relative path.</summary>
    public static SortedDictionary<string, string> Digests(string directory) =>
        new(System.IO.Directory.EnumerateFiles(directory, "*", SearchOption.AllDirectories)
            .ToDictionary(path => Path.GetRelativePath(directory, path).Replace('\\', '/'), Sha256), StringComparer.Ordinal);

    private Process Start(string[] arguments)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Root,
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
        start.Environment.Remove("MSBuildExtensionsPath");
        start.Environment.Remove("MSBuildSDKsPath");
        start.Environment.Remove("MSBUILD_EXE_PATH");
        return Process.Start(start) ?? throw new InvalidOperationException("Cannot start dotnet.");
    }

    private static string Metadata(string key) =>
        typeof(CompatibilityRun).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == key)?.Value
        ?? throw new InvalidOperationException($"The test assembly has no {key} metadata.");
}
