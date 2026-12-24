using System.Text.RegularExpressions;

namespace Bit.BlazorUI.Tests.E2E.Extras;

/// <summary>
/// BitDataGrid's data modes on /e2e/data-grid/data: row virtualization of a 5,000-row list (a bounded DOM, the full
/// scroll height, the rows of any scroll position with their absolute aria-rowindex), column virtualization of 40
/// columns following a sideways scroll (and keeping its window while hidden), OnRead with paging (the request's window, sorts, filters and search, the
/// Loading state and aria-busy, a superseded request cancelled), OnRead with virtualization (windows fetched as the
/// viewport scrolls, the result's aggregates in the footer), OnLoadMore infinite scrolling (batches appended near the
/// end, the skeleton row while one loads, the end message after a short batch, none asked for while the grid is
/// hidden or on a report of the end in reach that is out of date by the time it is handled), and an IQueryable source.
/// </summary>
[TestClass]
[E2ERetry]
public class BitDataGridDataE2ETests : BitDataGridE2ETestBase
{
    private const string Url = "/e2e/data-grid/data";

    // Records, from now on, whether the grid shows itself busy (aria-busy="true" on its table) and the part given (holding
    // the text given, if any). The page's reads are in flight for a few hundred milliseconds only, which a polled
    // assertion can miss altogether on a busy runner (it polls every half a second there), so what the grid shows
    // meanwhile is recorded as it shows; BusySeenAsync then waits for both.
    private Task WatchBusyAsync(string id, string partSelector, string partText = "") => Page.Locator($"#{id}").EvaluateAsync("""
        (grid, [part, text]) => {
            window.__e2eGridBusy = false;
            window.__e2eGridPart = false;
            new MutationObserver(() => {
                if (grid.querySelector('.bit-dtg-table')?.getAttribute('aria-busy') === 'true') window.__e2eGridBusy = true;
                if (grid.querySelector(part)?.textContent?.includes(text)) window.__e2eGridPart = true;
            }).observe(grid, { attributes: true, childList: true, characterData: true, subtree: true });
        }
        """, new[] { partSelector, partText });

    private Task BusySeenAsync() => Page.WaitForFunctionAsync("() => window.__e2eGridBusy && window.__e2eGridPart");

    // The id and aria-rowindex of the first row wholly in view under the sticky header.
    private Task<int[]> FirstRowInViewAsync(string gridId) => Viewport(gridId).EvaluateAsync<int[]>("""
        vp => {
            const view = vp.getBoundingClientRect();
            const header = vp.querySelector('.bit-dtg-header').getBoundingClientRect();
            const row = [...vp.querySelectorAll('.bit-dtg-body > .bit-dtg-row[aria-rowindex]:not(.bit-dtg-placeholder-row)')]
                .find(r => { const b = r.getBoundingClientRect(); return b.top >= header.bottom - 1 && b.bottom <= view.bottom; });
            const id = row ? parseInt(row.querySelector('[aria-colindex="1"]')?.textContent ?? '') : NaN;
            return Number.isNaN(id) ? [0, 0] : [id, parseInt(row.getAttribute('aria-rowindex'))];
        }
        """);

    // Wraps the script's initInfiniteScroll as the bundle defines it, marking each grid whose infinite-scroll watcher is
    // attached (data-e2e-watched): what a grid does not ask for is only worth asserting once it has a watcher to ask. The
    // reference each watcher reports to .NET through is kept by the grid's id (window.__e2eWatcherRefs).
    private const string InfiniteWatcherSpy = """
        (() => {
            const ns = window.BitBlazorUI || (window.BitBlazorUI = {});
            const refs = window.__e2eWatcherRefs = {};
            let dataGrid;
            Object.defineProperty(ns, 'DataGrid', {
                configurable: true,
                enumerable: true,
                get: () => dataGrid,
                set: value => {
                    const init = value.initInfiniteScroll;
                    value.initInfiniteScroll = (viewport, sentinel, dotNetRef, ...args) => {
                        const watcher = init(viewport, sentinel, dotNetRef, ...args);
                        const grid = viewport.closest('.bit-dtg');
                        if (grid) refs[grid.id] = dotNetRef;
                        grid?.setAttribute('data-e2e-watched', '');
                        return watcher;
                    };
                    dataGrid = value;
                }
            });
        })();
        """;

    // Waits for a shown infinite grid to fill its viewport - for its rows to reach past the 200px below the viewport's
    // bottom within which the next batch is asked for - and checks it then stops, at most a batch short of reaching past.
    private async Task ExpectFilledAsync(string id, int batch)
    {
        await Expect(Viewport(id)).ToBeVisibleAsync();
        var fill = await Viewport(id).EvaluateAsync<int>("""
            vp => {
                const header = vp.querySelector(':scope > .bit-dtg-table > .bit-dtg-header').offsetHeight;
                const row = vp.querySelector(':scope > .bit-dtg-table > .bit-dtg-body > .bit-dtg-row').offsetHeight;
                return Math.ceil((vp.clientHeight + 200 - header) / row);
            }
            """);
        await UntilAsync(async () => await DataRows(id).CountAsync() >= fill, $"The grid did not load the {fill} rows that fill its viewport.");
        await Page.WaitForTimeoutAsync(500);
        var rows = await DataRows(id).CountAsync();
        Assert.IsTrue(rows < fill + batch, $"The grid loaded {rows} rows, more than a batch past the {fill} that fill its viewport.");
    }

    [TestMethod]
    public async Task Virtualize_ATallList_RendersOnlyTheRowsInView()
    {
        await OpenAsync(Url);

        const string id = "grid-virtual";
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0001");
        await Expect(Table(id)).ToHaveAttributeAsync("aria-rowcount", "5001");
        // Virtualize's spacers sit among the rows, so the body drops the rowgroup role.
        await Expect(Page.Locator($"#{id} .bit-dtg-body")).Not.ToHaveAttributeAsync("role", new Regex(".*"));

        var rendered = await DataRows(id).CountAsync();
        Assert.IsTrue(rendered < 80, $"{rendered} of 5,000 rows are in the DOM.");

        var scrollHeight = await Viewport(id).EvaluateAsync<double>("el => el.scrollHeight");
        Assert.IsTrue(scrollHeight > 5000 * 36 * 0.95, $"The scroll height ({scrollHeight}px) does not reserve every row.");

        // Halfway down, the rows of halfway down are in view, numbered by their place in the whole list.
        await Viewport(id).EvaluateAsync("el => el.scrollTop = el.scrollHeight / 2");
        int[] first = [];
        await UntilAsync(async () => (first = await FirstRowInViewAsync(id))[0] is > 2300 and < 2700, "The rows halfway down the list were not rendered in view.");
        Assert.AreEqual(first[0] + 1, first[1], "A row's aria-rowindex is not its place in the whole list.");
        Assert.IsTrue(await DataRows(id).CountAsync() < 80, "Scrolling piled rows up in the DOM.");

        // And at the end, the last row, in view and numbered last. Read in one go, since the virtualizer may still be
        // settling its window while the viewport takes its last scroll position.
        string? lastRow = null;
        await UntilAsync(async () =>
        {
            lastRow = await Viewport(id).EvaluateAsync<string?>("""
                vp => {
                    vp.scrollTop = vp.scrollHeight;
                    const view = vp.getBoundingClientRect();
                    const row = [...vp.querySelectorAll('.bit-dtg-body > .bit-dtg-row')].find(r => r.textContent.includes('Item 5000'));
                    if (!row) return null;
                    const box = row.getBoundingClientRect();
                    return box.top >= view.top && box.bottom <= view.bottom + 1 ? row.getAttribute('aria-rowindex') : null;
                }
                """);
            return lastRow is not null;
        }, "The last row was never rendered in view at the end of the list.");
        Assert.AreEqual("5001", lastRow);
        Assert.IsTrue(await DataRows(id).CountAsync() < 80, "Scrolling to the end piled rows up in the DOM.");
    }

    [TestMethod]
    public async Task VirtualizeColumns_ManyColumns_RenderOnlyTheOnesInViewAndFollowTheScroll()
    {
        await OpenAsync(Url);

        const string id = "grid-virtual-columns";
        var renderedHeaders = HeaderRow(id).Locator("> [role=columnheader]:not([aria-hidden=true])");
        await UntilAsync(async () => await renderedHeaders.CountAsync() < 20, "The columns out of view were rendered.");
        await Expect(HeaderRow(id).Locator("> [aria-colindex='3']")).ToHaveTextAsync("C02");
        await Expect(HeaderRow(id).GetByText("C40")).ToHaveCountAsync(0);
        await Expect(Table(id)).ToHaveAttributeAsync("aria-colcount", "41");

        await Viewport(id).EvaluateAsync("el => el.scrollLeft = el.scrollWidth");

        await Expect(HeaderRow(id).GetByText("C40")).ToHaveCountAsync(1);
        await Expect(HeaderRow(id).GetByText("C02", new() { Exact = true })).ToHaveCountAsync(0);
        // The frozen column stays rendered and the row cells follow their headers.
        await Expect(HeaderRow(id).Locator("> [aria-colindex='1']")).ToHaveTextAsync("Id");
        await Expect(Cell(id, 0, 41)).ToHaveTextAsync("140");
        Assert.IsTrue(await renderedHeaders.CountAsync() < 20);
    }

    [TestMethod]
    public async Task VirtualizeColumns_AHiddenGrid_KeepsRenderingOnlyItsWindow()
    {
        await OpenAsync(Url);

        const string id = "grid-virtual-columns";
        var renderedHeaders = HeaderRow(id).Locator("> [role=columnheader]:not([aria-hidden=true])");
        await UntilAsync(async () => await renderedHeaders.CountAsync() < 20, "The columns out of view were rendered.");

        // Its viewport measures 0 wide while an ancestor hides it, which must not read as one too narrow to window: that
        // would render all 41 columns into a grid nobody can see.
        await Page.Locator("#btn-toggle-columns").ClickAsync();
        await Expect(Viewport(id)).ToBeHiddenAsync();
        await Page.WaitForTimeoutAsync(500);
        var hidden = await renderedHeaders.CountAsync();
        Assert.IsTrue(hidden < 20, $"The hidden grid rendered {hidden} of its 41 columns.");

        await Page.Locator("#btn-toggle-columns").ClickAsync();
        await Expect(HeaderRow(id).Locator("> [aria-colindex='3']")).ToHaveTextAsync("C02");
        Assert.IsTrue(await renderedHeaders.CountAsync() < 20);
    }

    [TestMethod]
    public async Task Server_OnRead_IsAskedForEachPageWithTheView()
    {
        await OpenAsync(Url);

        const string id = "grid-server";
        await Expect(Text("server-last")).ToHaveTextAsync("skip 0, take 10, sorts , filters 0, search , total 95");
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0001");
        await Expect(Pagers(id).Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("1–10 of 95");
        await Expect(Table(id)).ToHaveAttributeAsync("aria-rowcount", "97");

        await Pagers(id).Locator("button[aria-label='Next page']").ClickAsync();
        await Expect(Text("server-last")).ToHaveTextAsync(new Regex("^skip 10, take 10,"));
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0011");

        await HeaderButton(id, "Name").ClickAsync();
        await HeaderButton(id, "Name").ClickAsync();
        await Expect(Text("server-last")).ToHaveTextAsync(new Regex("sorts Name:Descending,"));
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync(new Regex("^Item 00(95|85)$"));

        await FilterRow(id).Locator("[aria-label='Filter by Name']").FillAsync("Item 004");
        await Expect(Text("server-last")).ToHaveTextAsync(new Regex("^skip 0, take 10, sorts Name:Descending, filters 1, search , total 10$"));
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0049");

        await Toolbar(id).Locator("input.bit-dtg-search-input").FillAsync("0045");
        await Expect(Text("server-last")).ToHaveTextAsync(new Regex("search 0045, total 1$"));
        await ExpectColumnAsync(id, 2, "Item 0045");
    }

    [TestMethod]
    public async Task Server_TheLoadingParameter_ShowsTheSpinnerWhileARequestIsInFlight()
    {
        await OpenAsync(Url);

        const string id = "grid-server";
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0001");
        await Expect(Table(id)).Not.ToHaveAttributeAsync("aria-busy", new Regex(".*"));

        await WatchBusyAsync(id, ".bit-dtg-loading", "Loading…");

        await Pagers(id).Locator("button[aria-label='Last page']").ClickAsync();

        await BusySeenAsync();

        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0091");
        await Expect(Table(id)).Not.ToHaveAttributeAsync("aria-busy", new Regex(".*"));
        await Expect(DataRows(id)).ToHaveCountAsync(5);
    }

    [TestMethod]
    public async Task Server_ANewerRequest_CancelsTheOneInFlight()
    {
        await OpenAsync(Url);

        const string id = "grid-server";
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0001");

        // A second filter while the first one's request is still in flight supersedes it: the two input events are
        // dispatched together, so the first request is in flight for certain when the second arrives.
        await FilterRow(id).Locator("[aria-label='Filter by Name']").EvaluateAsync("""
            el => {
                for (const value of ['Item 00', 'Item 007']) {
                    el.value = value;
                    el.dispatchEvent(new Event('input', { bubbles: true }));
                }
            }
            """);

        await Expect(Text("server-last")).ToHaveTextAsync(new Regex("filters 1, search , total 10$"));
        await ExpectColumnAsync(id, 2, Enumerable.Range(70, 10).Select(i => $"Item {i:0000}").ToArray());
        var cancelled = int.Parse(await Text("server-cancelled").InnerTextAsync());
        Assert.IsTrue(cancelled >= 1, "No superseded request was cancelled.");
    }

    [TestMethod]
    public async Task Server_TypingFastIntoTheFilterAndTheSearchBox_KeepsEveryCharacter()
    {
        await OpenAsync(Url);

        const string id = "grid-server";
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0001");

        // FilterDebounce and SearchDebounce are 0, so every keystroke starts a request and the page renders as each one
        // comes and goes: none of those renders may write the text of an earlier keystroke back over the ones typed
        // since.
        var filter = FilterRow(id).Locator("[aria-label='Filter by Name']");
        await filter.PressSequentiallyAsync("Item 0072");
        await ExpectColumnAsync(id, 2, "Item 0072");
        await Expect(filter).ToHaveValueAsync("Item 0072");

        await filter.FillAsync("");
        await ExpectColumnAsync(id, 2, Enumerable.Range(1, 10).Select(i => $"Item {i:0000}").ToArray());

        var search = Toolbar(id).Locator("input.bit-dtg-search-input");
        await search.PressSequentiallyAsync("Item 0035");
        await ExpectColumnAsync(id, 2, "Item 0035");
        await Expect(search).ToHaveValueAsync("Item 0035");
    }

    [TestMethod]
    public async Task ServerVirtualize_Scrolling_FetchesTheWindowsInViewAndTheFooterShowsTheServersTotals()
    {
        await OpenAsync(Url);

        const string id = "grid-server-virtual";
        await Expect(Cell(id, 0, 2)).ToHaveTextAsync("Item 0001");
        await Expect(FooterRow(id).Locator("> [aria-colindex='3']")).ToHaveTextAsync("Σ 2001000 in all");
        await Expect(Table(id)).ToHaveAttributeAsync("aria-rowcount", "2002");
        Assert.IsTrue(await DataRows(id).CountAsync() < 100);

        // Aimed again on every try: the list measures its rows again as each window of them lands, which changes how
        // tall it is - on a loaded host after this scroll as well as before it - and so which rows three quarters of
        // the way down are, which a scroll aimed once at the old height would no longer be looking at.
        int[] first = [];
        await UntilAsync(async () =>
        {
            await Viewport(id).EvaluateAsync("el => { const top = el.scrollHeight * 0.75; if (Math.abs(el.scrollTop - top) > 1) el.scrollTop = top; }");
            return (first = await FirstRowInViewAsync(id))[0] is > 1300 and < 1700;
        }, "The rows three quarters down were not fetched into view.");
        Assert.AreEqual(first[0] + 1, first[1], "A row's aria-rowindex is not its place in the whole set.");
        Assert.IsTrue(int.Parse(await Text("virtual-max-skip").InnerTextAsync()) > 1000, "No window of the scrolled-to rows was asked for.");
        Assert.IsTrue(await DataRows(id).CountAsync() < 100, "The scrolled-past rows piled up in the DOM.");
    }

    [TestMethod]
    public async Task Infinite_ScrollingToTheEnd_LoadsTheNextBatchUntilAShortOneEndsTheList()
    {
        await OpenAsync(Url);

        const string id = "grid-infinite";
        await Expect(DataRows(id)).ToHaveCountAsync(20);
        await Expect(Text("infinite-last")).ToHaveTextAsync("skip 0, take 20, got 20");
        await Expect(Pagers(id)).ToHaveCountAsync(0);

        await WatchBusyAsync(id, ".bit-dtg-placeholder-row");
        await Viewport(id).EvaluateAsync("el => el.scrollTop = el.scrollHeight");
        await BusySeenAsync();
        await Expect(DataRows(id)).ToHaveCountAsync(40);
        await Expect(Text("infinite-last")).ToHaveTextAsync("skip 20, take 20, got 20");
        await Expect(Table(id)).Not.ToHaveAttributeAsync("aria-busy", new Regex(".*"));

        await Viewport(id).EvaluateAsync("el => el.scrollTop = el.scrollHeight");
        await Expect(DataRows(id)).ToHaveCountAsync(55);
        await Expect(Text("infinite-last")).ToHaveTextAsync("skip 40, take 20, got 15");
        await Expect(Page.Locator($"#{id} .bit-dtg-infinite-end")).ToHaveTextAsync("- End of results -");
        // The watcher's sentinel is marked too, so it stops asking .NET at all rather than asking for nothing.
        await Expect(Page.Locator($"#{id} .bit-dtg-infinite-sentinel")).ToHaveAttributeAsync("data-bit-dtg-end", "true");

        // A short batch was the last one: scrolling on asks for nothing more.
        await Viewport(id).EvaluateAsync("el => el.scrollTop = el.scrollHeight");
        await NextFramesAsync();
        await Expect(Text("infinite-batches")).ToHaveTextAsync("3");
        await Expect(Cell(id, 54, 2)).ToHaveTextAsync("Item 0055");
    }

    [TestMethod]
    public async Task Infinite_AReportOfTheEndInReachOutOfDateWhenHandled_LoadsNothing()
    {
        await Page.AddInitScriptAsync(InfiniteWatcherSpy);
        await OpenAsync(Url);

        const string id = "grid-infinite";
        await Expect(DataRows(id)).ToHaveCountAsync(20);
        await Expect(Grid(id)).ToHaveAttributeAsync("data-e2e-watched", "");
        await Expect(Text("infinite-batches")).ToHaveTextAsync("1");

        // On Blazor Server the watcher's first look can find the end in reach on a body still waiting for the first batch,
        // and its report then reaches .NET once that batch has landed and filled the viewport (#15657). That report, sent
        // now that it is out of date, loads no batch nobody scrolled to.
        await Page.EvaluateAsync("id => window.__e2eWatcherRefs[id].invokeMethodAsync('OnInfiniteScrollNearEndAsync')", id);
        await Expect(Text("infinite-batches")).ToHaveTextAsync("1");
        await Expect(DataRows(id)).ToHaveCountAsync(20);

        // Scrolled to the end, it loads the next batch.
        await Viewport(id).EvaluateAsync("el => el.scrollTop = el.scrollHeight");
        await Expect(DataRows(id)).ToHaveCountAsync(40);
        await Expect(Text("infinite-batches")).ToHaveTextAsync("2");
    }

    [TestMethod]
    public async Task Infinite_AHiddenGrid_LoadsNothingPastItsFirstBatchUntilItIsShown()
    {
        await Page.AddInitScriptAsync(InfiniteWatcherSpy);
        await OpenAsync(Url);

        const string id = "grid-infinite-hidden";
        await Expect(Text("hidden-batches")).ToHaveTextAsync("1");
        // Its viewport measures 0 while an ancestor hides it, which must not read as scrolled to the end: once its watcher
        // is attached, batches that come at once would otherwise run through all 55 rows well within the wait.
        await Expect(Page.Locator($"#{id}")).ToHaveAttributeAsync("data-e2e-watched", "");
        await Page.WaitForTimeoutAsync(500);
        await Expect(Text("hidden-batches")).ToHaveTextAsync("1");
        await Expect(DataRows(id)).ToHaveCountAsync(3);

        await Page.Locator("#btn-toggle-hidden").ClickAsync();
        await ExpectFilledAsync(id, batch: 3);
        await Expect(Page.Locator($"#{id} .bit-dtg-infinite-end")).ToHaveCountAsync(0);
    }

    [TestMethod]
    public async Task Infinite_AGridHiddenWhileABatchLoads_LoadsNoMoreUntilItIsShownAgain()
    {
        await OpenAsync(Url);

        const string id = "grid-infinite-hidden";
        await Expect(DataRows(id)).ToHaveCountAsync(3);

        // Shown with its next batch held, it asks for that batch, and is hidden again while the batch is still loading.
        await Page.Locator("#btn-hold-hidden").ClickAsync();
        await Page.Locator("#btn-toggle-hidden").ClickAsync();
        await Expect(Text("hidden-held")).ToHaveTextAsync("yes");
        await Page.Locator("#btn-toggle-hidden").ClickAsync();
        await Expect(Viewport(id)).ToBeHiddenAsync();
        await Page.Locator("#btn-release-hidden").ClickAsync();
        await Expect(DataRows(id)).ToHaveCountAsync(6);

        // What follows the batch landing finds the grid hidden: it asks for no more, where batches that come at once would
        // otherwise run through all 55 rows well within the wait.
        await Page.WaitForTimeoutAsync(500);
        await Expect(Text("hidden-batches")).ToHaveTextAsync("2");
        await Expect(DataRows(id)).ToHaveCountAsync(6);

        // Shown again, it picks up where it stopped.
        await Page.Locator("#btn-toggle-hidden").ClickAsync();
        await ExpectFilledAsync(id, batch: 3);
    }

    [TestMethod]
    public async Task Queryable_AnIQueryableSource_FiltersAndPagesAtTheSource()
    {
        await OpenAsync(Url);

        const string id = "grid-queryable";
        await Expect(Pagers(id).Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("1–5 of 23");
        await Expect(Pagers(id).Locator(".bit-dtg-pager-current")).ToHaveTextAsync("Page 1 of 5");

        await FilterRow(id).Locator("[aria-label='Filter by Name']").FillAsync("Item 001");
        await Expect(Pagers(id).Locator(".bit-dtg-pager-info > span")).ToHaveTextAsync("1–5 of 10");
        await ExpectColumnAsync(id, 2, "Item 0010", "Item 0011", "Item 0012", "Item 0013", "Item 0014");

        await Pagers(id).Locator("button[aria-label='Next page']").ClickAsync();
        await ExpectColumnAsync(id, 2, "Item 0015", "Item 0016", "Item 0017", "Item 0018", "Item 0019");

        await HeaderButton(id, "Name").ClickAsync();
        await HeaderButton(id, "Name").ClickAsync();
        await Pagers(id).Locator("button[aria-label='First page']").ClickAsync();
        await ExpectColumnAsync(id, 2, "Item 0019", "Item 0018", "Item 0017", "Item 0016", "Item 0015");
    }

    // How long, in seconds, the arrow an unsorted header shows under the pointer takes to fade in.
    private Task<double> SortHintTransitionAsync(string gridId, string title)
        => HeaderButton(gridId, title).EvaluateAsync<double>("""
            el => {
                const d = getComputedStyle(el, '::after').transitionDuration;
                return d.endsWith('ms') ? parseFloat(d) / 1000 : parseFloat(d);
            }
            """);

    [TestMethod]
    public async Task Motion_TheSkeletonShimmersAndTheSortHintFades()
    {
        await OpenAsync(Url);

        var skeleton = Page.Locator("#grid-skeleton .bit-dtg-placeholder-row .bit-dtg-skeleton");
        await Expect(skeleton).ToBeVisibleAsync();
        await Expect(Table("grid-skeleton")).ToHaveAttributeAsync("aria-busy", "true");
        // The shimmer is a band of its own crossing the bar.
        Assert.AreEqual("bit-dtg-shimmer", await skeleton.First.EvaluateAsync<string>("el => getComputedStyle(el, '::after').animationName"));
        Assert.IsTrue(await SortHintTransitionAsync("grid-server", "Name") >= 0.05, "The sort hint does not fade in.");

        await Page.Locator("#btn-release-skeleton").ClickAsync();
        await Expect(DataRows("grid-skeleton")).ToHaveCountAsync(8);
        await Expect(skeleton).ToHaveCountAsync(0);
        await Expect(Page.Locator("#grid-skeleton .bit-dtg-infinite-end")).ToBeVisibleAsync();
    }

    [TestMethod]
    public async Task ReducedMotion_TheSkeletonStopsAndTheSortHintNoLongerFades_UnlessForced()
    {
        await Page.EmulateMediaAsync(new() { ReducedMotion = ReducedMotion.Reduce });
        await OpenAsync(Url);

        var skeleton = Page.Locator("#grid-skeleton .bit-dtg-placeholder-row .bit-dtg-skeleton");
        await Expect(skeleton).ToBeVisibleAsync();
        // The band is gone, leaving the plain bar.
        Assert.AreEqual("none", await skeleton.First.EvaluateAsync<string>("el => getComputedStyle(el, '::after').display"));
        var duration = await SortHintTransitionAsync("grid-server", "Name");
        Assert.IsTrue(duration < 0.01, $"The sort hint still fades in over {duration}s under reduced motion.");

        // ForceAnimation (the bit-fam class it puts on the root) brings the shimmer back.
        await Expect(Grid("grid-skeleton-fam")).ToHaveClassAsync(HasClass("bit-fam"));
        var forced = Page.Locator("#grid-skeleton-fam .bit-dtg-skeleton").First;
        await Expect(forced).ToBeVisibleAsync();
        Assert.AreEqual("bit-dtg-shimmer", await forced.EvaluateAsync<string>("el => getComputedStyle(el, '::after').animationName"));
        Assert.AreNotEqual("none", await forced.EvaluateAsync<string>("el => getComputedStyle(el, '::after').display"));
    }
}
