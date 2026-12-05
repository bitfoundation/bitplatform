using System.Text.RegularExpressions;
using Bit.Blex.Tests.E2E.Infrastructure;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace Bit.Blex.Tests.E2E;

/// <summary>An interactive render mode of the web harness host, each test in a browser context of its own.</summary>
public abstract class WebModeTests : InteractiveHarnessTests
{
    private readonly WebSession _session = new();

    /// <summary>The BlexHarness:Mode the host is started with.</summary>
    protected abstract string Mode { get; }

    protected IBrowserContext Context => _session.Context;

    protected override string BaseUrl => _session.Host.BaseUrl;

    protected override string Framework => E2EEnvironment.Framework;

    protected override Task<IPage> OpenPageAsync() => _session.OpenAsync(Mode);

    protected override Task ClosePageAsync() => _session.CloseAsync();

    // A second page of the same browser context shares its origin storage, exactly like another tab.
    protected override Task<IPage> OpenSecondPageAsync() => Context.NewPageAsync();
}

/// <summary>What only a prerendered interactive mode has to get right: the first response, and the handover.</summary>
public abstract partial class PrerenderedWebModeTests : WebModeTests
{
    [TestMethod]
    public async Task The_first_response_already_contains_the_stores_state()
    {
        var response = await GotoAsync("/");

        var html = await response!.TextAsync();
        StringAssert.Contains(html, "id=\"count\" data-count=\"0\"");
        Assert.IsTrue(TokenRegex().IsMatch(html), "The prerendered page carries no token: the store's state never reached the first response.");
    }

    [TestMethod]
    public async Task State_produced_while_prerendering_is_handed_to_the_interactive_render()
    {
        var response = await GotoAsync("/");

        // The token is issued once, by whichever render initializes the page first and finds none. A
        // prerendered page issues it on the server; <BlexProvider> carries it across in the
        // PersistentComponentState, so the interactive render finds it set and keeps it. A new token after
        // hydration means the prerendered state was dropped and the page was initialized twice.
        var prerendered = TokenRegex().Match(await response!.TextAsync()).Groups["token"].Value;
        Assert.AreEqual(32, prerendered.Length, "The prerendered page carries no token.");

        await WaitForInteractiveAsync();
        await IncrementAsync(1);

        await Expect(Page.Locator("#token")).ToHaveAttributeAsync("data-token", prerendered);
    }

    [TestMethod]
    public async Task A_query_the_prerender_fetched_is_handed_over_rather_than_fetched_again()
    {
        var response = await GotoAsync("/query");

        // The page awaits the query while prerendering, so the first response carries the server's answer.
        var prerendered = QuoteRegex().Match(await response!.TextAsync()).Groups["quote"].Value;
        StringAssert.StartsWith(prerendered, "dotnet-", "The prerendered page carries no quote.");

        await WaitForInteractiveAsync();

        // <BlexProvider> handed the cached answer to the interactive render: it shows the same quote, and the
        // interactive runtime sent no request of its own - not at once, and not a moment later either.
        var requests = Page.Locator("#quote-requests");
        await Expect(requests).ToHaveAttributeAsync("data-requests", "0");
        await Page.WaitForTimeoutAsync(500);
        await Expect(requests).ToHaveAttributeAsync("data-requests", "0");
        await Expect(Page.Locator("#quote")).ToHaveAttributeAsync("data-quote", prerendered);
    }

    [GeneratedRegex("id=\"token\" data-token=\"(?<token>[0-9a-f]{32})\"")]
    private static partial Regex TokenRegex();

    [GeneratedRegex("id=\"quote\" data-quote=\"(?<quote>[^\"]+)\"")]
    private static partial Regex QuoteRegex();
}

[TestClass]
public class ServerModeTests : PrerenderedWebModeTests
{
    protected override string Mode => "server";

    protected override IReadOnlyList<string> ExpectedRenderers => ["Server"];

    protected override IReadOnlyList<string> ExpectedPlatforms => ["dotnet"];

    [TestMethod]
    public async Task Stores_survive_the_circuit_being_paused_and_resumed()
    {
        var jsCalls = new CircuitJSCalls(Page);

        await GotoAsync("/");
        await WaitForInteractiveAsync();
        var token = await Page.Locator("#token").GetAttributeAsync("data-token");
        Assert.AreEqual(32, token?.Length, "The page has no token to lose.");

        // Blazor.pauseCircuit() does not wait for the JS interop calls the circuit has in flight: one the browser
        // answers after the pause stopped the connection makes blazor.web.js reject its own send ("Cannot send data
        // if the connection is not in the 'Connected' State.") with nobody to catch it. Right after the first
        // interactive render those calls are <BlexProvider>'s start - reading storage, then importing the DevTools
        // and query modules, one after the other - so the pause waits, as the framework's own auto-pause does, for
        // the circuit to have no call in flight, and to stay so past that chain. .NET 10's blazor.web.js reports no
        // circuit activity, so the calls are counted on the circuit's WebSocket, the same way on both runtimes.
        await jsCalls.WaitUntilIdleAsync();

        // .NET 10 persists a paused circuit's component state and restores it into the circuit that resumes it.
        // <BlexProvider> hands its stores over through that same PersistentComponentState, so the token -
        // held by a store nothing else persists - is still the one issued before the pause.
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => Blazor.pauseCircuit()"), "The circuit did not pause.");

        // The paused circuit's last render left the page marked interactive; only the resumed circuit's first render
        // marks it again, so the wait below waits for the circuit that will handle the click, not the one that left.
        await Page.EvaluateAsync("() => document.getElementById('status').setAttribute('data-interactive', 'false')");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => Blazor.resumeCircuit()"), "The circuit did not resume.");
        await WaitForInteractiveAsync();

        await Expect(Page.Locator("#token")).ToHaveAttributeAsync("data-token", token!);
        await IncrementAsync(1);
        await ExpectCountAsync(1);
    }

    /// <summary>
    /// The JS interop calls a circuit has in flight, read off its WebSocket: each <c>JS.BeginInvokeJS</c> the server
    /// sends is one until the page answers it with <c>EndInvokeJSFromDotNet</c> - the messages .NET 11's
    /// blazor.web.js counts for its 'circuitactivitychanged' event. Their names are plain strings in blazorpack's
    /// frames. Made before the page navigates, so the circuit's socket is watched from its first frame.
    /// </summary>
    private sealed class CircuitJSCalls
    {
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(500);
        private static readonly TimeSpan Limit = TimeSpan.FromSeconds(30);

        private readonly object _lock = new();
        private int _inFlight;
        private DateTime _since = DateTime.UtcNow;

        public CircuitJSCalls(IPage page)
        {
            page.WebSocket += (_, socket) =>
            {
                socket.FrameReceived += (_, frame) => Change(Count(frame, "JS.BeginInvokeJS"u8));
                socket.FrameSent += (_, frame) => Change(-Count(frame, "EndInvokeJSFromDotNet"u8));
            };
        }

        public async Task WaitUntilIdleAsync()
        {
            var deadline = DateTime.UtcNow + Limit;
            while (true)
            {
                lock (_lock)
                {
                    if (_inFlight == 0 && DateTime.UtcNow - _since >= Quiet) return;

                    if (DateTime.UtcNow > deadline)
                        Assert.Fail($"The circuit still had {_inFlight} JS interop call(s) in flight after {Limit.TotalSeconds} s.");
                }

                await Task.Delay(50);
            }
        }

        private void Change(int delta)
        {
            if (delta == 0) return;

            lock (_lock)
            {
                _inFlight += delta;
                _since = DateTime.UtcNow;
            }
        }

        private static int Count(IWebSocketFrame frame, ReadOnlySpan<byte> name)
        {
            ReadOnlySpan<byte> payload = frame.Binary ?? System.Text.Encoding.UTF8.GetBytes(frame.Text ?? string.Empty);
            var count = 0;
            int at;
            while ((at = payload.IndexOf(name)) >= 0)
            {
                count++;
                payload = payload[(at + name.Length)..];
            }

            return count;
        }
    }
}

[TestClass]
public class WebAssemblyModeTests : PrerenderedWebModeTests
{
    protected override string Mode => "wasm";

    protected override IReadOnlyList<string> ExpectedRenderers => ["WebAssembly"];

    protected override IReadOnlyList<string> ExpectedPlatforms => ["browser"];
}

[TestClass]
public class AutoModeTests : PrerenderedWebModeTests
{
    protected override string Mode => "auto";

    // Auto picks per visit: Server until the WebAssembly runtime is available, which on a fast connection
    // can already be the first visit.
    protected override IReadOnlyList<string> ExpectedRenderers => ["Server", "WebAssembly"];

    protected override IReadOnlyList<string> ExpectedPlatforms => ["dotnet", "browser"];

    [TestMethod]
    public async Task A_later_visit_on_WebAssembly_rehydrates_what_the_server_visit_persisted()
    {
        await GotoAsync("/");
        await WaitForInteractiveAsync();
        await IncrementAsync(2);

        // The first visit downloads the WebAssembly runtime in the background; a later visit in the same
        // browser finds it cached and starts on WebAssembly - a different runtime, with stores of its own,
        // which only get the count back from localStorage.
        IPage? later;
        var deadline = DateTime.UtcNow.AddMinutes(2);
        while (true)
        {
            later = await Context.NewPageAsync();
            await later.GotoAsync(BaseUrl + "/", new() { WaitUntil = WaitUntilState.DOMContentLoaded, Timeout = 90_000 });
            await WaitForInteractiveAsync(later);

            if (await later.Locator("#status").GetAttributeAsync("data-platform") == "browser") break;

            await later.CloseAsync();
            if (DateTime.UtcNow > deadline) Assert.Fail("Auto never switched a later visit to WebAssembly.");
            await Task.Delay(2000);
        }

        await ExpectCountAsync(later, 2);
    }
}

[TestClass]
public class ServerNoPrerenderModeTests : WebModeTests
{
    protected override string Mode => "server-noprerender";

    protected override IReadOnlyList<string> ExpectedRenderers => ["Server"];

    protected override IReadOnlyList<string> ExpectedPlatforms => ["dotnet"];
}

[TestClass]
public class WebAssemblyNoPrerenderModeTests : WebModeTests
{
    protected override string Mode => "wasm-noprerender";

    protected override IReadOnlyList<string> ExpectedRenderers => ["WebAssembly"];

    protected override IReadOnlyList<string> ExpectedPlatforms => ["browser"];
}

[TestClass]
public class AutoNoPrerenderModeTests : WebModeTests
{
    protected override string Mode => "auto-noprerender";

    protected override IReadOnlyList<string> ExpectedRenderers => ["Server", "WebAssembly"];

    protected override IReadOnlyList<string> ExpectedPlatforms => ["dotnet", "browser"];
}
