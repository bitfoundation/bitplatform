using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.Bsync.PackageConsumer.Tests;

/// <summary>
/// Published 0.2.0 and the packed packages as separate processes over HTTP: the blob routes keep working between an
/// old client and a new server and the other way round, and a new client that opts into download tickets is refused
/// explicitly by an old server without losing what it had already downloaded. Each side is built from its own packages
/// into its own folder, so neither process can load the other's assemblies.
/// </summary>
[TestClass]
[DoNotParallelize]
public sealed class CrossVersionHttpTests
{
    private const string Published = "0.2.0";
    private const string Fixture = "Tests/Fixtures/Bsync.Fixtures.Http/Bsync.Fixtures.Http.csproj";

    [TestMethod(DisplayName = "Published 0.2.0 and the packed packages exchange blobs over HTTP in both directions")]
    [Timeout(1_200_000)]
    public async Task OldAndNewClientsAndServersInteroperate()
    {
        var run = CompatibilityRun.Create("http-compatibility");
        var builds = new Dictionary<string, string>();
        foreach (var (label, version) in new[] { ("old", Published), ("new", CompatibilityRun.PackageVersion) })
        {
            var output = Path.Combine(run.Directory, label);
            await run.DotnetAsync(label + "-build", TimeSpan.FromMinutes(8),
                "build", CompatibilityRun.Project(Fixture), "-c", "Release", "-o", output,
                "-p:BsyncFixtureVersion=" + version,
                "-p:BaseIntermediateOutputPath=" + Path.Combine(output, "obj") + Path.DirectorySeparatorChar,
                "-p:RestorePackagesPath=" + run.Packages,
                "--configfile", CompatibilityRun.NuGetConfig);
            builds[label] = Path.Combine(output, "Bsync.Fixtures.Http.dll");
        }

        var results = new List<object>();
        foreach (var server in new[] { "old", "new" })
        {
            var address = $"http://127.0.0.1:{FreePort()}/";
            await using var process = run.StartLogged(server + "-server", builds[server], "server", address, Path.Combine(run.Directory, server + "-data"));
            var serverAssembly = await WaitForHealthAsync(process, address, server);
            (string Client, string Mode)[] cases = server == "old"
                ? [("new", "legacy"), ("new", "unsupported")]
                : [("old", "legacy"), ("new", "tickets")];
            foreach (var (client, mode) in cases)
            {
                var name = $"{client}-to-{server}-{mode}";
                string[] arguments = mode == "legacy"
                    ? [builds[client], "client", address, Path.Combine(run.Directory, name)]
                    : [builds[client], "client", address, Path.Combine(run.Directory, name), mode];
                var output = await run.DotnetAsync(name, TimeSpan.FromMinutes(1), arguments);
                StringAssert.Contains(output, "PASS", $"{name}: {output}");
                results.Add(new { client, server, serverAssembly, mode, result = output.Trim() });
            }
        }

        await File.WriteAllTextAsync(Path.Combine(run.Directory, "results.json"),
            JsonSerializer.Serialize(new { candidate = CompatibilityRun.PackageVersion, published = Published, cases = results }, new JsonSerializerOptions { WriteIndented = true }));
        Assert.HasCount(4, results);
    }

    private static int FreePort()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return ((IPEndPoint)listener.LocalEndpoint).Port;
    }

    private static async Task<string> WaitForHealthAsync(CompatibilityRun.LoggedProcess server, string address, string label)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(1) };
        var deadline = DateTime.UtcNow.AddSeconds(30);
        while (true)
        {
            if (server.Process.HasExited)
            {
                Assert.Fail($"The {label} server exited with {server.Process.ExitCode}; see its log.");
            }

            try
            {
                return await http.GetStringAsync(address + "health");
            }
            catch (Exception error) when (error is HttpRequestException or TaskCanceledException)
            {
                if (DateTime.UtcNow >= deadline)
                {
                    Assert.Fail($"The {label} server did not start within 30 seconds.");
                }

                await Task.Delay(100);
            }
        }
    }
}
