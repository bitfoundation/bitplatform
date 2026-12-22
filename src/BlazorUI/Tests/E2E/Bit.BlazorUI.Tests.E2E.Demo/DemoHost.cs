namespace Bit.BlazorUI.Tests.E2E.Demo;

/// <summary>
/// The demo the suite audits: Bit.BlazorUI.Demo.Server published the way cd.blazorui.demo.yml publishes it and started
/// on a free port, once for the whole run - or one that is already running (<see cref="DemoEnvironment.BaseUrl"/>).
/// </summary>
/// <remarks>
/// A publish rather than a build output: only a publish trims the WebAssembly client, so it is the site its visitors
/// and the app stores get (src/CLAUDE.md). It runs in Production, as the site does, whatever the machine's own
/// ASPNETCORE_ENVIRONMENT says.
/// </remarks>
public sealed class DemoHost : IAsyncDisposable
{
    private const string ServerName = "Bit.BlazorUI.Demo.Server";

    private readonly ChildProcess? _process;

    private DemoHost(string baseUrl, ChildProcess? process)
    {
        BaseUrl = baseUrl;
        _process = process;
    }

    /// <summary>The URL the demo answers at, without a trailing slash.</summary>
    public string BaseUrl { get; }

    /// <summary>The last lines the demo server wrote, for failure messages; empty for a demo the suite did not start.</summary>
    public string RecentOutput => _process?.RecentOutput ?? string.Empty;

    public static async Task<DemoHost> StartAsync()
    {
        if (DemoEnvironment.BaseUrl is { } external) return new DemoHost(external, process: null);

        var directory = DemoEnvironment.DemoDirectory ?? await PublishAsync();
        var assembly = Path.Combine(directory, $"{ServerName}.dll");
        if (File.Exists(assembly) is false)
        {
            throw new FileNotFoundException($"{directory} holds no published demo server. Publish it with 'dotnet publish " +
                                            $"src/BlazorUI/Demo/{ServerName}/{ServerName}.csproj -c Release -o <folder>'.", assembly);
        }

        var baseUrl = $"http://127.0.0.1:{ChildProcess.FreePort()}";
        var process = ChildProcess.Start(DotNet, [assembly, "--urls", baseUrl], directory,
                                         new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Production" });
        try
        {
            await process.WaitForHttpAsync(baseUrl + "/", TimeSpan.FromMinutes(2));
        }
        catch
        {
            await process.DisposeAsync();
            throw;
        }

        return new DemoHost(baseUrl, process);
    }

    public ValueTask DisposeAsync() => _process?.DisposeAsync() ?? ValueTask.CompletedTask;

    /// <summary>The dotnet the run was started with where the SDK says so, else the one on the PATH.</summary>
    private static string DotNet => Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host ? host : "dotnet";

    /// <summary>
    /// cd.blazorui.demo.yml's publish of the server (less its version stamp), into a folder beside the test binaries. A
    /// Release publish includes the WebAssembly client, which needs the wasm-tools workload. Run from the server's folder,
    /// so src/global.json picks the SDK as it does for CI's step.
    /// </summary>
    private static async Task<string> PublishAsync()
    {
        var project = FindUpward(Path.Combine("Demo", ServerName, $"{ServerName}.csproj"));
        var output = Path.Combine(AppContext.BaseDirectory, "demo");

        await ChildProcess.RunToCompletionAsync(DotNet,
            ["publish", project, "-c", "Release", "-p:AspNetCoreHostingModel=OutOfProcess", "-o", output, "-nologo", "-v:m"],
            Path.GetDirectoryName(project)!, TimeSpan.FromMinutes(30));

        return output;
    }

    /// <summary>Finds a file of the repository walking up from the test binaries, whatever folder the run started in.</summary>
    private static string FindUpward(string relativePath)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, relativePath);
            if (File.Exists(candidate)) return candidate;
        }

        throw new FileNotFoundException($"Could not find {relativePath} walking up from {AppContext.BaseDirectory}.");
    }
}
