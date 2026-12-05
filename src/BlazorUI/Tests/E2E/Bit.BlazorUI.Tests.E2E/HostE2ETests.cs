using System.Threading;

namespace Bit.BlazorUI.Tests.E2E;

/// <summary>
/// Pins the host itself: it answers, every page it lists becomes interactive, and a page's errors reach the test.
/// </summary>
[TestClass]
[E2ERetry]
public partial class HostE2ETests : E2ETestBase
{
    [TestMethod]
    public async Task TheHomePageBecomesInteractive()
    {
        await OpenAsync("/");

        await Expect(Page.Locator("h1")).ToHaveTextAsync("Bit.BlazorUI E2E Test Host");
        Assert.IsFalse(await IsCircuitDeadAsync());
    }

    [TestMethod]
    public async Task EveryListedPageBecomesInteractiveWithoutAnError()
    {
        await OpenAsync("/");

        var routes = await Page.Locator("#pages a").EvaluateAllAsync<string[]>("links => links.map(a => a.getAttribute('href'))");

        Assert.IsTrue(routes.Length > 0, "The host lists no E2E page.");

        // A few pages show images from made-up hosts (images.e2e.test, other.e2e.test), which their own tests answer
        // through Page.RouteAsync. Unanswered here, each would log a failed request - or not, depending on whether the
        // request fails before the page is left - so they are answered with an image of nothing.
        await Page.RouteAsync(new System.Text.RegularExpressions.Regex(@"^https?://[^/]+\.test(/|$)"), route => route.FulfillAsync(new()
        {
            ContentType = "image/svg+xml",
            Body = """<svg xmlns="http://www.w3.org/2000/svg" width="1" height="1"/>"""
        }));

        // Every page's errors are told apart here, so the run-wide check of the base is not the one to fail the test. What
        // a page raises before the next one commits is raised while it is left, rather than by the page being opened:
        // Firefox closes the connection of the page it leaves first and keeps running its scripts until the next page
        // commits, so every call to .NET a page makes in that time fails - an error that only says the connection is gone
        // (some of which Firefox reports only after the next page has committed), and the requests it has under way are
        // cut off. None of those is a page's own: a page whose own circuit has gone is what the circuit check is for, and
        // one whose own connection dropped - which raises the very same errors - the connection check.
        AllowConsoleErrors = AllowPageErrors = true;
        (int Console, int Page) atCommit = (0, 0);

        // The requests a navigation cut off: issued by the page on screen and failed once the navigation away from it had
        // started. WebKit reports the fetches among them in words it also uses for a real failure (see
        // IsCutOffByLeaving), so only a failure of one of these - read off the browser's own record of the request, never
        // off how the host's address happens to be spelled - is taken for one cut off. A navigation is counted as started
        // by the test, as it sets off (BeginLeavingAsync), as well as by the browser's request for the next page: WebKit
        // stops the loads of the page being left before it reports that request, so a failure it reports first would
        // otherwise be taken for one the page saw while still on screen.
        //
        // A request is taken for one cut off when it failed in a later stretch than the one it was issued in (Firefox
        // reports some only after the next page committed), or when it failed while the page was being left - from the
        // moment the test set off until the next page committed - whenever it was issued. The page on screen keeps
        // issuing requests while it is left: a WebAssembly page still loading on a slow runner (the PDF viewer fetching
        // its samples one after the other) issues one after the test set off, and WebKit cuts it off before it reports
        // the request for the next page, so it fails in the very stretch it was issued in.
        var navigations = 0;
        // The stretch of the page on screen: the one its navigation request opened. Once the count has gone past it,
        // the page is being left; it is moved on only by the commit of the page a navigation request asked for, never by
        // a same-document navigation (a pushState), which the browser reports as a commit too.
        var requested = 0;
        var onScreen = 0;
        var issuedDuring = new Dictionary<IRequest, int>();
        var cutOff = new HashSet<string>(StringComparer.Ordinal);
        // The fetches WebKit refused to start because the page was being left. Once the navigation away is under way
        // (its frame loader is provisional), WebKit fails every load the page being left starts before it reaches the
        // network (CachedResource::load, "Failed security check -- state is provisional") and turns that cancellation
        // into an access control failure (CachedResourceLoader::requestResource, "Synchronous cancellations are likely
        // due to access control"): it says the fetch "cannot load ... due to access control checks" - which Playwright
        // hands over as a page error, even when the page catches the rejection - and reports no request for it, so it
        // is never among the requests cut off. A WebAssembly page still loading on a slow runner (the PDF viewer fetching
        // its samples) starts one in that window. Such an error is taken for one only when it is raised while the page
        // is being left and the browser reported no request for its address since the test set off: a fetch that failed
        // for real went to the network, and was reported.
        var lastIssued = new Dictionary<string, int>(StringComparer.Ordinal);
        var refusedWhileLeaving = (Console: new HashSet<int>(), Page: new HashSet<int>());
        // Marks the error the base's own handler has just added to its list when WebKit raised it for a fetch it refused
        // to start while the page was being left.
        void NoteIfRefusedWhileLeaving(string error, IReadOnlyList<string> errors, HashSet<int> refused)
        {
            var onScreenNow = Volatile.Read(ref onScreen);
            if (Volatile.Read(ref navigations) <= onScreenNow) return;
            if (WebKitCutOffFetch().Match(error) is not { Success: true } fetch) return;
            if (lastIssued.TryGetValue(NormalizeUrl(fetch.Groups[1].Value), out var issued) && issued > onScreenNow) return;

            lock (cutOff)
            {
                var index = errors.Count - 1;
                if (index >= 0 && errors[index] == error) refused.Add(index);
            }
        }
        Page.Request += (_, request) =>
        {
            if (request.IsNavigationRequest && request.Frame == Page.MainFrame) Volatile.Write(ref requested, Interlocked.Increment(ref navigations));
            else lastIssued[NormalizeUrl(request.Url)] = issuedDuring[request] = Volatile.Read(ref navigations);
        };
        Page.Console += (_, message) =>
        {
            if (message.Type == "error") NoteIfRefusedWhileLeaving(message.Text, ConsoleErrors, refusedWhileLeaving.Console);
        };
        Page.PageError += (_, error) => NoteIfRefusedWhileLeaving(error, PageErrors, refusedWhileLeaving.Page);
        Page.RequestFailed += (_, request) =>
        {
            var now = Volatile.Read(ref navigations);
            if (issuedDuring.Remove(request, out var issued) && (issued < now || now > Volatile.Read(ref onScreen)))
            {
                lock (cutOff) cutOff.Add(NormalizeUrl(request.Url));
            }
        };
        Page.RequestFinished += (_, request) => issuedDuring.Remove(request);
        // How many times a page committed in the main frame, which tells a visit whose page committed before it failed from
        // one whose navigation never got that far (see the retry below).
        var commits = 0;
        Page.FrameNavigated += (_, frame) =>
        {
            if (frame.ParentFrame is null)
            {
                atCommit = (ConsoleErrors.Count, PageErrors.Count);
                Volatile.Write(ref onScreen, Volatile.Read(ref requested));
                Interlocked.Increment(ref commits);
            }
        };

        var failures = new List<string>();
        // Where the errors already read end: what a page raises after its own check is read once it has been left.
        (int Console, int Page) checkedTo = (ConsoleErrors.Count, PageErrors.Count);

        // Moves on to the next navigation once every event the page raised so far is in (the answer to an evaluation comes
        // after them), so a request that failed while the page was still on screen is not taken for one cut off. A page
        // that does not answer in time is left as it is (see CatchUpWithThePageAsync), so the walk never hangs on it.
        async Task BeginLeavingAsync()
        {
            await CatchUpWithThePageAsync();

            Interlocked.Increment(ref navigations);
        }

        // What the page just left raised from the end of its own check until the next page committed.
        string? CheckLeaving(string page)
        {
            var commit = atCommit;
            List<string> leaving;
            lock (cutOff)
            {
                leaving = Enumerable.Range(checkedTo.Console, Math.Max(0, commit.Console - checkedTo.Console))
                                    .Where(index => refusedWhileLeaving.Console.Contains(index) is false)
                                    .Select(index => ConsoleErrors[index])
                                    .Concat(Enumerable.Range(checkedTo.Page, Math.Max(0, commit.Page - checkedTo.Page))
                                                      .Where(index => refusedWhileLeaving.Page.Contains(index) is false)
                                                      .Select(index => PageErrors[index]))
                                    .Where(error => IsTheConnectionGone(error) is false && IsCutOffByLeaving(error, cutOff) is false)
                                    .ToList();
            }

            checkedTo = (Math.Max(checkedTo.Console, commit.Console), Math.Max(checkedTo.Page, commit.Page));

            return leaving.Count > 0 ? $"{page}: raised an error while it was left ({leaving[0].Split('\n')[0]})" : null;
        }

        // Takes the page on screen to the route and reads what that page did itself: whether it became ready, whether its
        // circuit is alive, what it raised up to its check, and - read right before it is left - whether it lost its
        // connection at any point of its stay. What the page it left raised on the way out is that page's, handed back
        // apart, with whether the route's page committed at all.
        async Task<(List<string> Own, string? Leaving, bool Committed)> VisitAsync(string route, string left)
        {
            var own = new List<string>();

            await BeginLeavingAsync();

            var commitsBefore = Volatile.Read(ref commits);

            try
            {
                await OpenAsync(route);
            }
            catch (Exception ex)
            {
                own.Add($"{route}: never became ready ({ex.Message.Split(Environment.NewLine)[0]})");
                return (own, CheckLeaving(left), Volatile.Read(ref commits) > commitsBefore);
            }

            var leaving = CheckLeaving(left);

            if (await IsCircuitDeadAsync()) own.Add($"{route}: the circuit died");

            (int Console, int Page) now = (ConsoleErrors.Count, PageErrors.Count);
            var raised = ConsoleErrors.Skip(atCommit.Console).Take(now.Console - atCommit.Console)
                                      .Concat(PageErrors.Skip(atCommit.Page).Take(now.Page - atCommit.Page))
                                      .Where(error => IsTheConnectionGone(error) is false)
                                      .ToList();
            if (raised.Count > 0) own.Add($"{route}: raised an error ({raised[0].Split('\n')[0]})");

            checkedTo = now;

            if (await HasLostItsConnectionAsync()) own.Add($"{route}: lost its connection to the server");

            return (own, leaving, true);
        }

        var previous = "/";
        foreach (var route in routes)
        {
            var (own, leaving, committed) = await VisitAsync(route, previous);
            if (leaving is not null) failures.Add(leaving);

            // A page whose own visit failed is visited once more, and only fails the test if it fails again: one page after
            // another for a quarter of an hour on a loaded runner, beside the test classes running with it, now and then a
            // navigation is aborted on the way or a circuit drops (Firefox), which says nothing about the page - and a page
            // that fails on its own does so on the second visit too. What the failed visit raised as it was left goes with
            // it; the second visit is left like any other. A failed visit whose page never committed left the previous page
            // on screen, so what the second visit reads as it leaves is still that page's, and is checked as such.
            if (own.Count > 0)
            {
                (own, var retryLeaving, _) = await VisitAsync(route, committed ? route : previous);
                if (committed is false && retryLeaving is not null) failures.Add(retryLeaving);
            }

            failures.AddRange(own);
            previous = route;
        }

        // The last page is left as well, so what it raises after its own check - and while it is left - is read like
        // every other page's.
        await BeginLeavingAsync();
        await OpenAsync("/");
        if (CheckLeaving(previous) is { } last) failures.Add(last);

        Assert.AreEqual(0, failures.Count, string.Join(Environment.NewLine, failures));
    }

    // Whether the circuit of the page on screen has lost its connection at some point: Blazor adds its reconnect UI to
    // the page the first time the connection drops (blazor.web.js, DefaultReconnectDisplay.show) and only hides it once
    // the connection is back, so the element stays for as long as the page does. A page running in the browser has no
    // circuit to lose.
    private Task<bool> HasLostItsConnectionAsync()
    {
        return Page.EvaluateAsync<bool>("() => document.getElementById('components-reconnect-modal') !== null");
    }

    // A request of the page being left that the navigation cut off, which Firefox reports as failed with the status of a
    // load aborted (NS_BINDING_ABORTED, 0x804B0002) - a font it was still downloading, say - and WebKit as a fetch that
    // "cannot load ... due to access control checks" (the PDF viewer's sample it was still fetching). WebKit says the
    // same of a request a real CORS check refused, or one that failed for real (a refused connection, an aborted
    // response), so the WebKit one is only taken for one cut off when the request it names is one the browser saw fail
    // after the navigation away had started (cutOff). One WebKit refused to start while the page was left, which the
    // browser never reports as a request, is told apart as it is raised (refusedWhileLeaving).
    private static bool IsCutOffByLeaving(string error, IReadOnlySet<string> cutOff)
    {
        if (error.Contains("status=2152398850", StringComparison.Ordinal)) return true;

        var fetch = WebKitCutOffFetch().Match(error);

        return fetch.Success && cutOff.Contains(NormalizeUrl(fetch.Groups[1].Value));
    }

    // One spelling of an address, so the one in a console message and the one of a request compare equal: scheme and
    // host in lower case, the default port dropped.
    private static string NormalizeUrl(string url)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out var uri) ? uri.AbsoluteUri : url;
    }

    [System.Text.RegularExpressions.GeneratedRegex(@"Fetch API cannot load (\S+) due to access control checks")]
    private static partial System.Text.RegularExpressions.Regex WebKitCutOffFetch();
}
