using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

[TestClass]
public class BitDataGridTests : BunitTestContext
{
    public class TestRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public double Price { get; set; }
        public DateTime Released { get; set; }
    }

    private static List<TestRow> CreateRows() => new()
    {
        // 2024-01-01 is Excel serial 45292; the second row deliberately carries a time of day so the
        // export can be checked for both the date-only and the date+time cell formats.
        new TestRow { Id = 1, Name = "Banana", Price = 2.5, Released = new DateTime(2024, 1, 1) },
        new TestRow { Id = 2, Name = "Apple", Price = -5, Released = new DateTime(2024, 1, 2, 12, 0, 0) },
        new TestRow { Id = 3, Name = "Cherry", Price = 10, Released = new DateTime(2024, 2, 1) },
        new TestRow { Id = 4, Name = "Date", Price = 7, Released = new DateTime(2024, 3, 1) },
        new TestRow { Id = 5, Name = "Elderberry", Price = 1, Released = new DateTime(2024, 4, 1) },
    };

    private static RenderFragment DefaultColumns() => builder =>
    {
        builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
        builder.AddComponentParameter(1, "Field", "Name");
        builder.CloseComponent();
        builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
        builder.AddComponentParameter(3, "Field", "Price");
        builder.CloseComponent();
    };

    private IRenderedComponent<BitDataGrid<TestRow>> RenderGrid(
        List<TestRow>? items = null,
        Action<ComponentParameterCollectionBuilder<BitDataGrid<TestRow>>>? configure = null)
    {
        return RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items ?? CreateRows());
            parameters.Add(p => p.ChildContent, DefaultColumns());
            configure?.Invoke(parameters);
        });
    }

    private static IReadOnlyList<string> FirstCellTexts(IRenderedComponent<BitDataGrid<TestRow>> component)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row):not(.bit-dtg-placeholder-row)")
            .Select(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim())
            .ToList();

    // The CSV, the clipboard and a value's display text are written in the culture the app runs under
    // (BitDataGridColumn.FormatValue), so a test reading a fractional or a negative number, or a formatted date, back
    // pins one: under de-DE 2.5 is written "2,5", several cultures write -5 with a real minus sign, and fa-IR writes a
    // date in its own calendar. Both cultures, because the renderer does its work on a dispatcher thread of its own:
    // the current culture covers this thread, and the default thread culture is what the other one picks up.
    private static IDisposable UseInvariantCulture() => new CultureScope(CultureInfo.InvariantCulture);

    private sealed class CultureScope : IDisposable
    {
        private readonly CultureInfo _culture = CultureInfo.CurrentCulture;
        private readonly CultureInfo? _defaultCulture = CultureInfo.DefaultThreadCurrentCulture;

        public CultureScope(CultureInfo culture)
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.DefaultThreadCurrentCulture = culture;
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _culture;
            CultureInfo.DefaultThreadCurrentCulture = _defaultCulture;
        }
    }

    [TestMethod]
    public void RendersOneRowPerItemWithHumanizedHeaders()
    {
        var component = RenderGrid();

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        Assert.AreEqual(5, rows.Count);

        var headers = component.FindAll(".bit-dtg-header-row .bit-dtg-htext").Select(h => h.TextContent.Trim()).ToList();
        CollectionAssert.Contains(headers, "Name");
        CollectionAssert.Contains(headers, "Price");
    }

    [TestMethod]
    public void ShowsEmptyMessageWhenNoItems()
    {
        var component = RenderGrid(new List<TestRow>());

        var empty = component.Find(".bit-dtg-empty");
        StringAssert.Contains(empty.TextContent, "No items found");
    }

    [TestMethod]
    public void StringsParameterLocalizesUi()
    {
        var component = RenderGrid(new List<TestRow>(), parameters =>
        {
            parameters.Add(p => p.Strings, new BitDataGridStrings { EmptyText = "Keine Daten." });
        });

        var empty = component.Find(".bit-dtg-empty");
        StringAssert.Contains(empty.TextContent, "Keine Daten.");
    }

    [TestMethod]
    public void HeaderClickSortsAscendingThenDescending()
    {
        var component = RenderGrid();

        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0].Click();
        Assert.AreEqual("Apple", FirstCellTexts(component)[0]);

        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0].Click();
        Assert.AreEqual("Elderberry", FirstCellTexts(component)[0]);
    }

    [TestMethod]
    public async Task SortByAsyncSortsProgrammatically()
    {
        var component = RenderGrid();

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));

        Assert.AreEqual("Cherry", FirstCellTexts(component)[0]);
        Assert.AreEqual(1, component.Instance.ActiveSorts.Count);
    }

    [TestMethod]
    public async Task TemplateOnlyColumnSortsViaSortBy()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, TemplateOnlyColumn("custom", sortBy: r => r.Price));
        });

        await component.InvokeAsync(() => component.Instance.SortByAsync("custom", BitDataGridSortDirection.Ascending));

        // Ascending by price: Apple (-5) first, Cherry (10) last.
        Assert.AreEqual("Apple", FirstCellTexts(component)[0]);
        Assert.AreEqual("Cherry", FirstCellTexts(component)[^1]);
    }

    [TestMethod]
    public async Task SortingNumbersPutsAMissingValueFirstAscendingAndLastDescending()
    {
        // Numbers of one type are sorted through a comparer picked for them (BitDataGridValueComparer.For); a key
        // that is null still sorts below every number.
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, TemplateOnlyColumn("custom", sortBy: r => r.Name == "Cherry" ? null : r.Price));
        });

        // The column's template writes each row's name.
        await component.InvokeAsync(() => component.Instance.SortByAsync("custom", BitDataGridSortDirection.Ascending));
        CollectionAssert.AreEqual(new[] { "Cherry", "Apple", "Elderberry", "Banana", "Date" }, FirstCellTexts(component).ToArray());

        await component.InvokeAsync(() => component.Instance.SortByAsync("custom", BitDataGridSortDirection.Descending));
        CollectionAssert.AreEqual(new[] { "Date", "Banana", "Elderberry", "Apple", "Cherry" }, FirstCellTexts(component).ToArray());
    }

    // ------------------------------------------- A re-render over a list changed in place

    // A grid over a list refreshes on every render of its parent, and hands the last sort back when the rows and their
    // keys are what they were (BitDataGridSortCache). These change the list in place - the same instance - and render the
    // grid again, as a parent does: the order has to follow every change the sort would see.

    private async Task<IRenderedComponent<BitDataGrid<TestRow>>> RenderSortedByPriceAsync(List<TestRow> items,
        Action<ComponentParameterCollectionBuilder<BitDataGrid<TestRow>>>? configure = null)
    {
        var component = RenderGrid(items, configure);
        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Ascending));
        return component;
    }

    // The page renders again with the list it changed in place, and asks the grid for its view again: a grid works its
    // view out again on its own only for another list or another count.
    private static void RenderAndRefresh(IRenderedComponent<BitDataGrid<TestRow>> component, List<TestRow> items)
    {
        component.Render(parameters => parameters.Add(p => p.Items, items));
        component.InvokeAsync(() => component.Instance.RefreshAsync()).Wait();
    }

    [TestMethod]
    public async Task ARowWhoseSortKeyIsEditedInPlaceMovesOnRefresh()
    {
        var items = CreateRows();
        var component = await RenderSortedByPriceAsync(items);
        CollectionAssert.AreEqual(new[] { "Apple", "Elderberry", "Banana", "Date", "Cherry" }, FirstCellTexts(component).ToArray());

        items.Single(r => r.Name == "Apple").Price = 100;
        RenderAndRefresh(component, items);

        CollectionAssert.AreEqual(new[] { "Elderberry", "Banana", "Date", "Cherry", "Apple" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    public async Task RowsOfEqualKeysTakeTheOrderTheyAreMovedToInPlace()
    {
        // Every price equal: the stable sort keeps the list's order, whichever it is now.
        var items = CreateRows();
        foreach (var row in items) row.Price = 1;
        var component = await RenderSortedByPriceAsync(items);
        CollectionAssert.AreEqual(new[] { "Banana", "Apple", "Cherry", "Date", "Elderberry" }, FirstCellTexts(component).ToArray());

        items.Reverse();
        RenderAndRefresh(component, items);

        CollectionAssert.AreEqual(new[] { "Elderberry", "Date", "Cherry", "Apple", "Banana" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    public async Task ARowAddedOrRemovedInPlaceIsSortedInOrOut()
    {
        var items = CreateRows();
        var component = await RenderSortedByPriceAsync(items);

        items.Add(new TestRow { Id = 6, Name = "Fig", Price = 3 });
        items.RemoveAll(r => r.Name == "Date");
        RenderAndRefresh(component, items);

        CollectionAssert.AreEqual(new[] { "Apple", "Elderberry", "Banana", "Fig", "Cherry" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    public async Task ARowReplacedInPlaceByAnotherInstanceWithTheSameKeyIsTheOneShown()
    {
        // The view hands the row instances on: an instance put in the place of another one shows, even with the same key.
        var items = CreateRows();
        var component = await RenderSortedByPriceAsync(items);

        var index = items.FindIndex(r => r.Name == "Cherry");
        items[index] = new TestRow { Id = 3, Name = "Cherry (new)", Price = 10 };
        RenderAndRefresh(component, items);

        Assert.AreEqual("Cherry (new)", FirstCellTexts(component)[^1]);
    }

    // A client grid works its view out again for another list or another count, not on every parent render: an item
    // edited in place, the count kept, shows once the grid is refreshed.
    [TestMethod]
    public async Task AnItemEditedInPlaceShowsOnRefreshNotOnAParentRender()
    {
        var items = CreateRows();
        var component = RenderGrid(items);
        Assert.AreEqual("Banana", FirstCellTexts(component)[0]);

        items[0].Name = "Blueberry";
        component.Render(parameters => parameters.Add(p => p.Items, items));

        Assert.AreEqual("Banana", FirstCellTexts(component)[0], "the same list and count: the view is not worked out again");

        await component.InvokeAsync(() => component.Instance.RefreshAsync());

        Assert.AreEqual("Blueberry", FirstCellTexts(component)[0]);
    }

    [TestMethod]
    public void AnItemAddedToTheSameListShowsOnTheNextParentRender()
    {
        var items = CreateRows();
        var component = RenderGrid(items);

        items.Add(new TestRow { Id = 6, Name = "Fig", Price = 3 });
        component.Render(parameters => parameters.Add(p => p.Items, items));

        Assert.HasCount(6, FirstCellTexts(component));
    }

    [TestMethod]
    public async Task AParentRenderWithTheSameItemsSortsNothingAndRendersNoRow()
    {
        var items = CreateRows();
        var comparer = new CountingComparer();
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
                builder.AddComponentParameter(1, "Field", "Name");
                builder.CloseComponent();
                builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
                builder.AddComponentParameter(3, "Field", "Price");
                builder.AddComponentParameter(4, "Comparer", comparer);
                builder.CloseComponent();
            }));
        });
        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Ascending));
        comparer.Calls = 0;

        using var log = Bit.BlazorUI.Tests.Performance.RenderLog.Start(Renderer, component);
        component.Render(parameters => parameters.Add(p => p.Items, items));

        Assert.AreEqual(0, comparer.Calls, "the view is not sorted again");
        Assert.AreEqual(0, log.Of(typeof(_BitDataGridRow<>)), "no row draws anything new");
        Assert.AreEqual(0, log.Of(typeof(_BitDataGridCell<>)));
    }

    private sealed class CountingComparer : IComparer<object?>
    {
        public int Calls { get; set; }

        public int Compare(object? x, object? y)
        {
            Calls++;
            return Comparer<double>.Default.Compare((double)x!, (double)y!);
        }
    }

    // A cell writes its value in the culture of the moment, so the rows render again for another culture, even where
    // the view is not worked out again (a server grid reads again only for another request).
    [TestMethod, DoNotParallelize]
    public void AServerGridsCellsFollowTheCultureOnAParentRender()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            RenderFragment columns = builder =>
            {
                builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
                builder.AddComponentParameter(1, "Field", "Price");
                builder.CloseComponent();
            };
            var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
            {
                parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
                    Task.FromResult(new BitDataGridReadResult<TestRow>(CreateRows().Take(1).ToList(), 1))));
                parameters.Add(p => p.ChildContent, columns);
            });
            Assert.AreEqual("2.5", FirstCellTexts(component)[0]);

            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

            Assert.AreEqual("2,5", FirstCellTexts(component)[0]);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    // A template may read anything of the page, so a parent render renders the rows of a grid that has one.
    [TestMethod]
    public void ATemplateColumnFollowsThePageOnAParentRender()
    {
        var suffix = "a";
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "ColumnId", "Label");
            builder.AddComponentParameter(2, "Template", (RenderFragment<TestRow>)(row => b => b.AddContent(0, row.Name + suffix)));
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters => parameters.Add(p => p.Items, CreateRows()).Add(p => p.ChildContent, columns));
        Assert.AreEqual("Bananaa", FirstCellTexts(component)[0]);

        suffix = "b";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        Assert.AreEqual("Bananab", FirstCellTexts(component)[0]);
    }

    // A move of the focus renders the two rows, and the two cells, it moves between.
    [TestMethod]
    public void AnArrowKeyRendersOnlyTheRowsAndCellsTheFocusMovesBetween()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.CellNavigation, true));
        DataCell(component, 1, 0).FocusIn();

        using var log = Bit.BlazorUI.Tests.Performance.RenderLog.Start(Renderer, component);
        DataCell(component, 1, 0).KeyDown(Key.Down);

        Assert.AreEqual("0", DataCell(component, 2, 0).GetAttribute("tabindex"));
        Assert.AreEqual("-1", DataCell(component, 1, 0).GetAttribute("tabindex"));
        Assert.AreEqual(2, log.Of(typeof(_BitDataGridRow<>)));
        Assert.AreEqual(2, log.Of(typeof(_BitDataGridCell<>)));
    }

    // A sort key of a type the grid does not trust to stay as it is: an instance, changed in place, that orders by its text.
    private sealed class Rank(int value)
    {
        public int Value { get; set; } = value;

        public override string ToString() => Value.ToString("D3", CultureInfo.InvariantCulture);
    }

    [TestMethod]
    public async Task AKeyOfAnotherTypeChangedInPlaceIsSortedByAgain()
    {
        var items = CreateRows();
        var ranks = items.ToDictionary(r => r.Id, r => new Rank(r.Id));
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ChildContent, TemplateOnlyColumn("rank", sortBy: r => ranks[r.Id]));
        });
        await component.InvokeAsync(() => component.Instance.SortByAsync("rank", BitDataGridSortDirection.Ascending));
        CollectionAssert.AreEqual(new[] { "Banana", "Apple", "Cherry", "Date", "Elderberry" }, FirstCellTexts(component).ToArray());

        // The same Rank instances, the first one now ranked last.
        ranks[1].Value = 9;
        RenderAndRefresh(component, items);

        CollectionAssert.AreEqual(new[] { "Apple", "Cherry", "Date", "Elderberry", "Banana" }, FirstCellTexts(component).ToArray());
    }

    // A column's own comparer, whose order the app turns around.
    private sealed class TurnableComparer : IComparer<object?>
    {
        public bool Reversed { get; set; }

        public int Compare(object? x, object? y) => (Reversed ? -1 : 1) * Comparer<double>.Default.Compare((double)x!, (double)y!);
    }

    [TestMethod]
    public async Task AColumnsOwnComparerIsAskedAgainOnRefresh()
    {
        var items = CreateRows();
        var comparer = new TurnableComparer();
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
                builder.AddComponentParameter(1, "Field", "Name");
                builder.CloseComponent();
                builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
                builder.AddComponentParameter(3, "Field", "Price");
                builder.AddComponentParameter(4, "Comparer", comparer);
                builder.CloseComponent();
            }));
        });
        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Ascending));
        Assert.AreEqual("Apple", FirstCellTexts(component)[0]);

        comparer.Reversed = true;
        RenderAndRefresh(component, items);

        Assert.AreEqual("Cherry", FirstCellTexts(component)[0]);
    }

    // A template-only column: no Field, so it has a sort key only through SortBy (in memory) or ServerSortable (server).
    private static RenderFragment TemplateOnlyColumn(string? columnId, Func<TestRow, object?>? sortBy = null, bool? sortable = null,
        bool serverSortable = false) => builder =>
    {
        builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
        builder.AddComponentParameter(1, "ColumnId", columnId);
        builder.AddComponentParameter(2, "Title", "Custom");
        builder.AddComponentParameter(3, "SortBy", sortBy);
        builder.AddComponentParameter(4, "Sortable", sortable);
        builder.AddComponentParameter(5, "ServerSortable", serverSortable);
        builder.AddComponentParameter(6, "Template", (RenderFragment<TestRow>)(row => b => b.AddContent(0, row.Name)));
        builder.CloseComponent();
    };

    // A server (OnRead) grid, or an infinite (OnLoadMore) one, recording every read request it makes.
    private IRenderedComponent<BitDataGrid<TestRow>> RenderRemoteGrid(bool infinite, RenderFragment columns, List<BitDataGridReadRequest> reads)
        => RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            if (infinite)
            {
                parameters.Add(p => p.Height, "300px");
                parameters.Add(p => p.OnLoadMore, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
                {
                    reads.Add(request);
                    return Task.FromResult(new BitDataGridReadResult<TestRow>(request.Skip == 0 ? CreateRows() : [], 0));
                }));
            }
            else
            {
                parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
                {
                    reads.Add(request);
                    return Task.FromResult(new BitDataGridReadResult<TestRow>(CreateRows(), 5));
                }));
            }
            parameters.Add(p => p.ChildContent, columns);
        });

    // A template-only column with a Sortable="true" but no SortBy has nothing an in-memory source could order it by,
    // and ServerSortable means nothing there.
    [TestMethod]
    [DataRow(true, false, DisplayName = "Sortable=true")]
    [DataRow(null, true, DisplayName = "ServerSortable")]
    public async Task ClientModeLeavesATemplateOnlyColumnWithoutSortByUnsortable(bool? sortable, bool serverSortable)
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, TemplateOnlyColumn("custom", sortable: sortable, serverSortable: serverSortable));
        });

        Assert.AreEqual(0, component.FindAll("button.bit-dtg-htext").Count);

        await component.InvokeAsync(() => component.Instance.SortByAsync("custom", BitDataGridSortDirection.Ascending));

        Assert.AreEqual(0, component.Instance.ActiveSorts.Count);
    }

    // In server and infinite mode the grid forwards the sorted column's id, never its SortBy delegate, so a
    // template-only column the app opted in with ServerSortable and named with a ColumnId sorts there: the server
    // orders by that id (issue #14153).
    [TestMethod]
    [DataRow(false, false, null, DisplayName = "Server mode")]
    [DataRow(false, true, true, DisplayName = "Server mode, with a SortBy and Sortable=true")]
    [DataRow(true, false, null, DisplayName = "Infinite mode")]
    [DataRow(true, true, true, DisplayName = "Infinite mode, with a SortBy and Sortable=true")]
    public void RemoteModesSortAServerSortableTemplateOnlyColumnByItsId(bool infinite, bool withSortBy, bool? sortable)
    {
        var reads = new List<BitDataGridReadRequest>();
        var component = RenderRemoteGrid(infinite,
            TemplateOnlyColumn("UsedPercent", withSortBy ? r => r.Price : null, sortable, serverSortable: true), reads);

        Assert.IsTrue(component.Find(".bit-dtg-hcell").ClassList.Contains("bit-dtg-sortable"));

        component.Find("button.bit-dtg-htext").Click();

        component.WaitForAssertion(() =>
        {
            var sort = reads[^1].Sorts.Single();
            Assert.AreEqual("UsedPercent", sort.ColumnId);
            Assert.AreEqual(BitDataGridSortDirection.Ascending, sort.Direction);
        });
    }

    // A generated id means nothing to a server, and a template-only column the app did not opt in with ServerSortable
    // stays as it always was: neither a SortBy nor a Sortable="true" makes a sort button of it, so a server is never
    // sent an id it was not told to expect.
    [TestMethod]
    [DataRow(false, null, false, null, true, DisplayName = "Server mode, no ColumnId")]
    [DataRow(false, "  ", false, null, true, DisplayName = "Server mode, a blank ColumnId")]
    [DataRow(false, "UsedPercent", true, null, false, DisplayName = "Server mode, a SortBy without ServerSortable")]
    [DataRow(false, "UsedPercent", false, true, false, DisplayName = "Server mode, Sortable=true without ServerSortable")]
    [DataRow(false, "UsedPercent", false, false, true, DisplayName = "Server mode, Sortable=false")]
    [DataRow(true, null, false, null, true, DisplayName = "Infinite mode, no ColumnId")]
    [DataRow(true, "  ", false, null, true, DisplayName = "Infinite mode, a blank ColumnId")]
    [DataRow(true, "UsedPercent", true, null, false, DisplayName = "Infinite mode, a SortBy without ServerSortable")]
    [DataRow(true, "UsedPercent", false, true, false, DisplayName = "Infinite mode, Sortable=true without ServerSortable")]
    [DataRow(true, "UsedPercent", false, false, true, DisplayName = "Infinite mode, Sortable=false")]
    public void RemoteModesLeaveATemplateOnlyColumnUnsortableWithoutAnOptInOrAnId(bool infinite, string? columnId, bool withSortBy,
        bool? sortable, bool serverSortable)
    {
        var reads = new List<BitDataGridReadRequest>();
        var component = RenderRemoteGrid(infinite,
            TemplateOnlyColumn(columnId, withSortBy ? r => r.Price : null, sortable, serverSortable), reads);

        Assert.IsFalse(component.Find(".bit-dtg-hcell").ClassList.Contains("bit-dtg-sortable"));
        Assert.AreEqual(0, component.FindAll("button.bit-dtg-htext").Count);
    }

    // The programmatic paths follow the header's rule: a server is not asked to order by an id it was not told to
    // expect, and the header does not show a sort it offers no button to clear.
    [TestMethod]
    public async Task ProgrammaticSortsSkipATemplateOnlyColumnWithoutASortKey()
    {
        var reads = new List<BitDataGridReadRequest>();
        var component = RenderRemoteGrid(false, TemplateOnlyColumn("actions"), reads);

        await component.InvokeAsync(() => component.Instance.SortByAsync("actions", BitDataGridSortDirection.Ascending));

        Assert.AreEqual(0, component.Instance.ActiveSorts.Count);

        var state = component.Instance.GetState();
        state.Sorts.Add(new BitDataGridSortDescriptor { ColumnId = "actions", Direction = BitDataGridSortDirection.Ascending, Priority = 1 });
        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(state));

        Assert.AreEqual(0, component.Instance.ActiveSorts.Count);
        Assert.IsTrue(reads.All(r => r.Sorts.Count == 0));
    }

    // A sorted column that loses its sort key from the parent - its ColumnId (falling back to a generated id) or its
    // ServerSortable - drops the sort instead of having the server order by an id it does not know, behind a header
    // that no longer offers a button to clear it.
    [TestMethod]
    [DataRow(null, true, DisplayName = "ColumnId cleared")]
    [DataRow("UsedPercent", false, DisplayName = "ServerSortable cleared")]
    public void ServerModeDropsTheSortOfATemplateOnlyColumnThatLosesItsSortKey(string? columnId, bool serverSortable)
    {
        var reads = new List<BitDataGridReadRequest>();
        IReadOnlyList<BitDataGridSortDescriptor>? reported = null;
        var component = RenderRemoteGrid(false, TemplateOnlyColumn("UsedPercent", serverSortable: true), reads);
        component.Render(parameters => parameters.Add(p => p.OnSortChange, (IReadOnlyList<BitDataGridSortDescriptor> s) => reported = s));

        component.Find("button.bit-dtg-htext").Click();
        Assert.AreEqual("UsedPercent", reads[^1].Sorts.Single().ColumnId);

        component.Render(parameters => parameters.Add(p => p.ChildContent, TemplateOnlyColumn(columnId, serverSortable: serverSortable)));

        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, reads[^1].Sorts.Count);
            Assert.AreEqual(0, component.Instance.ActiveSorts.Count);
            Assert.AreEqual(0, reported!.Count);
            Assert.AreEqual(0, component.FindAll("button.bit-dtg-htext").Count);
        });
    }

    // The grid renders its header before its columns take their new parameters, so a SortBy coming or going from the
    // parent has the header render again by itself, and a sort the column loses its key to goes, restoring the order.
    [TestMethod]
    public void ClientModeHeaderFollowsARuntimeSortByChange()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, TemplateOnlyColumn("custom"));
        });
        Assert.AreEqual(0, component.FindAll("button.bit-dtg-htext").Count);

        component.Render(parameters => parameters.Add(p => p.ChildContent, TemplateOnlyColumn("custom", sortBy: r => r.Price)));
        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll("button.bit-dtg-htext").Count));

        component.Find("button.bit-dtg-htext").Click();
        Assert.AreEqual("Apple", FirstCellTexts(component)[0]);

        component.Render(parameters => parameters.Add(p => p.ChildContent, TemplateOnlyColumn("custom")));
        component.WaitForAssertion(() =>
        {
            Assert.AreEqual(0, component.FindAll("button.bit-dtg-htext").Count);
            Assert.AreEqual(0, component.Instance.ActiveSorts.Count);
            Assert.AreEqual("Banana", FirstCellTexts(component)[0]);
        });
    }

    // A queryable source composes an expression tree, which a SortBy delegate cannot give it, so a template-only
    // column stays unsortable there whatever it asks for.
    [TestMethod]
    public void QueryableModeLeavesANamedTemplateOnlyColumnUnsortable()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows().AsQueryable());
            parameters.Add(p => p.ChildContent, TemplateOnlyColumn("UsedPercent", r => r.Price, true, serverSortable: true));
        });

        Assert.AreEqual(0, component.FindAll("button.bit-dtg-htext").Count);
    }

    [TestMethod]
    public async Task ApplyFilterAsyncFiltersRows()
    {
        var component = RenderGrid();

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "err"));

        var names = FirstCellTexts(component);
        Assert.AreEqual(2, names.Count); // Cherry, Elderberry
        CollectionAssert.Contains(names.ToList(), "Cherry");
        CollectionAssert.Contains(names.ToList(), "Elderberry");

        await component.InvokeAsync(() => component.Instance.ClearFilterAsync("Name"));
        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public async Task PagingSlicesRowsAndNavigates()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        Assert.AreEqual(2, FirstCellTexts(component).Count);
        Assert.AreEqual(3, component.Instance.TotalPages);

        await component.InvokeAsync(() => component.Instance.GoToPageAsync(3));

        Assert.AreEqual(1, FirstCellTexts(component).Count);
        Assert.AreEqual(3, component.Instance.CurrentPage);
    }

    [TestMethod]
    public async Task SetPageSizeAsyncDoesNotMutatePageSizeParameter()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        await component.InvokeAsync(() => component.Instance.SetPageSizeAsync(4));

        // The parameter itself must stay untouched; only the effective page size changes.
        Assert.AreEqual(2, component.Instance.PageSize);
        Assert.AreEqual(4, FirstCellTexts(component).Count);
        Assert.AreEqual(2, component.Instance.TotalPages);
    }

    [TestMethod]
    public void RowSelectionRaisesSelectedItemsChanged()
    {
        IReadOnlyList<TestRow>? selected = null;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyList<TestRow>>(this, v => selected = v));
        });

        var rowCheckboxes = component.FindAll(".bit-dtg-cell-select input");
        Assert.AreEqual(5, rowCheckboxes.Count);

        rowCheckboxes[0].Change(true);
        Assert.IsNotNull(selected);
        Assert.AreEqual(1, selected!.Count);
        Assert.AreEqual("Banana", selected[0].Name);
    }

    [TestMethod]
    public void SelectAllSelectsAllPageRows()
    {
        IReadOnlyList<TestRow>? selected = null;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyList<TestRow>>(this, v => selected = v));
        });

        component.Find(".bit-dtg-header-row .bit-dtg-cell-select input, .bit-dtg-header-row input[type=checkbox]").Change(true);

        Assert.IsNotNull(selected);
        Assert.AreEqual(5, selected!.Count);
    }

    [TestMethod]
    public async Task GetStateAndApplyStateRoundTrip()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        await component.InvokeAsync(async () =>
        {
            await component.Instance.SortByAsync("Name", BitDataGridSortDirection.Descending);
            await component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "e");
            await component.Instance.SetPageSizeAsync(4);
        });
        var state = component.Instance.GetState();

        Assert.AreEqual(1, state.Sorts.Count);
        Assert.AreEqual(1, state.Filters.Count);
        Assert.AreEqual(4, state.PageSize);
        Assert.AreEqual(2, state.Columns.Count);

        // A fresh grid restored from the snapshot reproduces the same view.
        var restored = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });
        await restored.InvokeAsync(() => restored.Instance.ApplyStateAsync(state));

        var names = FirstCellTexts(restored);
        var expected = CreateRows()
            .Where(r => r.Name.Contains('e', StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase)
            .Select(r => r.Name)
            .ToList();
        CollectionAssert.AreEqual(expected, names.ToList());
    }

    [TestMethod]
    public void ToCsvDoesNotCorruptNegativeNumbersButEscapesFormulas()
    {
        using var invariant = UseInvariantCulture();

        var items = new List<TestRow>
        {
            new() { Id = 1, Name = "=cmd()", Price = -5 },
        };
        var component = RenderGrid(items);

        var csv = component.Instance.ToCsv();

        StringAssert.Contains(csv, "'=cmd()");
        StringAssert.Contains(csv, "-5");
        Assert.IsFalse(csv.Contains("'-5"), "negative numbers must not get a formula-guard prefix");
    }

    [TestMethod]
    public void HidingColumnViaParameterUpdatesRenderedColumns()
    {
        var visible = true;
        RenderFragment Columns() => builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "Visible", visible);
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, Columns());
        });

        Assert.AreEqual(2, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell").Count);

        visible = false;
        component.Render(parameters => parameters.Add(p => p.ChildContent, Columns()));

        Assert.AreEqual(1, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell").Count);
    }

    [TestMethod]
    public void EditingBuffersChangesUntilSave()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters => parameters.Add(p => p.Editable, true));

        // Enter edit mode on the first row and type into the Name editor.
        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        component.Find("input.bit-dtg-editor[type=text]").Input("Changed");

        // The live object must stay untouched while the edit is in progress.
        Assert.AreEqual("Banana", items[0].Name);

        // Save applies the buffer.
        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        Assert.AreEqual("Changed", items[0].Name);
    }

    [TestMethod]
    public void CancelDiscardsBufferedEdits()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters => parameters.Add(p => p.Editable, true));

        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        component.Find("input.bit-dtg-editor[type=text]").Input("Changed");
        component.FindAll(".bit-dtg-cell-command button")[1].Click(); // Cancel

        Assert.AreEqual("Banana", items[0].Name);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-editing").Count, "edit mode should have ended");
    }

    [TestMethod]
    public void InvalidEditShowsErrorAndBlocksSave()
    {
        var items = CreateRows();
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "Validate",
                (Func<TestRow, object?, string?>)((_, v) => string.IsNullOrEmpty(v as string) ? "Required" : null));
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.ChildContent, columns);
        });

        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        component.Find("input.bit-dtg-editor[type=text]").Input("");

        var error = component.Find(".bit-dtg-editor-error");
        Assert.AreEqual("Required", error.TextContent.Trim());

        var save = component.FindAll(".bit-dtg-cell-command button")[0];
        Assert.IsTrue(save.HasAttribute("disabled"), "Save must be disabled while invalid");

        // Even a forced click must not commit or leave edit mode.
        save.Click();
        Assert.AreEqual("Banana", items[0].Name);
        Assert.AreEqual(1, component.FindAll(".bit-dtg-editing").Count, "row must stay in edit mode");
    }

    [TestMethod]
    public void FilterOperatorMenuAppliesChosenOperator()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterOperators, true);
        });

        // Two operator dropdowns render (Name: text ops, Price: comparison ops).
        var opSelects = component.FindAll(".bit-dtg-filter-op");
        Assert.AreEqual(2, opSelects.Count);

        // Price > 2 → Banana (2.5), Cherry (10), Date (7).
        component.FindAll(".bit-dtg-filter-op")[1].Change("GreaterThan");
        component.Find("input.bit-dtg-filter-input[inputmode=decimal]").Change("2");
        Assert.AreEqual(3, FirstCellTexts(component).Count);

        // Switching the operator re-applies the same filter text: Price < 2 → Apple (-5), Elderberry (1).
        component.FindAll(".bit-dtg-filter-op")[1].Change("LessThan");
        Assert.AreEqual(2, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public void TextFilterOperatorStartsWithFilters()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterOperators, true);
        });

        component.FindAll(".bit-dtg-filter-op")[0].Change("StartsWith");
        component.Find("input.bit-dtg-filter-input:not([inputmode=decimal])").Change("ba");

        var names = FirstCellTexts(component);
        Assert.AreEqual(1, names.Count);
        Assert.AreEqual("Banana", names[0]);
    }

    [TestMethod]
    public void FrozenEndColumnIsStickyWithEndOffset()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "FrozenEnd", true);
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        var headerCells = component.FindAll(".bit-dtg-header-row .bit-dtg-hcell");
        Assert.IsFalse(headerCells[0].ClassList.Contains("bit-dtg-sticky"));
        Assert.IsTrue(headerCells[1].ClassList.Contains("bit-dtg-sticky"));
        StringAssert.Contains(headerCells[1].GetAttribute("style") ?? "", "inset-inline-end:0px");

        var firstRowCells = component.FindAll(".bit-dtg-body > .bit-dtg-row")[0].QuerySelectorAll(".bit-dtg-cell");
        Assert.IsTrue(firstRowCells[1].ClassList.Contains("bit-dtg-sticky"));
    }

    [TestMethod]
    public void WritesNoDirAttributeWhenNoDirectionIsSet()
    {
        // Writing dir="ltr" by default would override the direction the grid inherits from the page.
        var component = RenderGrid();

        var root = component.Find(".bit-dtg");
        Assert.IsNull(root.GetAttribute("dir"));
        Assert.IsFalse(root.ClassList.Contains("bit-dtg-rtl"));
    }

    [TestMethod]
    public void FollowsTheCascadedDir()
    {
        var component = RenderComponent<CascadingValue<BitDir?>>(parameters =>
        {
            parameters.Add(p => p.Value, BitDir.Rtl);
            parameters.AddChildContent<BitDataGrid<TestRow>>(grid =>
            {
                grid.Add(p => p.Items, CreateRows());
                grid.Add(p => p.ChildContent, DefaultColumns());
            });
        });

        var root = component.Find(".bit-dtg");
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.ClassList.Contains("bit-dtg-rtl"));
    }

    [TestMethod]
    public void ExplicitDirWinsOverTheCascadedOne()
    {
        var component = RenderComponent<CascadingValue<BitDir?>>(parameters =>
        {
            parameters.Add(p => p.Value, BitDir.Rtl);
            parameters.AddChildContent<BitDataGrid<TestRow>>(grid =>
            {
                grid.Add(p => p.Items, CreateRows());
                grid.Add(p => p.ChildContent, DefaultColumns());
                grid.Add(p => p.Dir, BitDir.Ltr);
            });
        });

        var root = component.Find(".bit-dtg");
        Assert.AreEqual("ltr", root.GetAttribute("dir"));
        Assert.IsFalse(root.ClassList.Contains("bit-dtg-rtl"));
        // A named direction is the one the root is written in, so there is nothing to read off the page.
        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.Utils.isRtl");
    }

    [TestMethod]
    public void InheritedRtlFlipsTheHorizontalArrowKeys()
    {
        // No Dir and no cascade: the grid inherits the page's direction, which is read off the root.
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.CellNavigation, true));

        var root = component.Find(".bit-dtg");
        Assert.IsNull(root.GetAttribute("dir"));
        // Rendering never asks: only a key or a drag that depends on the direction reads it.
        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.Utils.isRtl");

        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell")
            .KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" });

        // Right to left, the left arrow moves toward the end of the row: to the second column.
        var cells = component.Find(".bit-dtg-body > .bit-dtg-row").QuerySelectorAll(".bit-dtg-cell");
        Assert.AreEqual("-1", cells[0].GetAttribute("tabindex"));
        Assert.AreEqual("0", cells[1].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void InheritedDirectionIsReadAgainOnEveryHorizontalArrowKey()
    {
        // The page switching direction under the grid (a language change flipping <html dir>) must be
        // picked up by the very next key, without the grid re-rendering in between.
        var isRtl = Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true);
        isRtl.SetResult(false);
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.CellNavigation, true));

        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell")
            .KeyDown(new KeyboardEventArgs { Key = "ArrowRight" });
        var cells = component.Find(".bit-dtg-body > .bit-dtg-row").QuerySelectorAll(".bit-dtg-cell");
        Assert.AreEqual("0", cells[1].GetAttribute("tabindex"));

        isRtl.SetResult(true);
        component.Find(".bit-dtg-body > .bit-dtg-row").QuerySelectorAll(".bit-dtg-cell")[1]
            .KeyDown(new KeyboardEventArgs { Key = "ArrowLeft" });

        // Now right to left, the left arrow keeps moving toward the end of the row - nowhere to go past
        // the last column, so the focus stays on it rather than travelling back to the first.
        cells = component.Find(".bit-dtg-body > .bit-dtg-row").QuerySelectorAll(".bit-dtg-cell");
        Assert.AreEqual("-1", cells[0].GetAttribute("tabindex"));
        Assert.AreEqual("0", cells[1].GetAttribute("tabindex"));
        Assert.AreEqual(2, isRtl.Invocations.Count);
    }

    [TestMethod]
    public void VerticalArrowKeysDoNotReadTheDirection()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.CellNavigation, true));

        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell")
            .KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.Utils.isRtl");
    }

    [TestMethod]
    public void InheritedRtlMirrorsTheResizeDrag()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.getWidth", _ => true).SetResult(150);
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));

        component.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 100 });
        component.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = 80 });

        // Right to left the resizer sits on the column's left edge, so dragging it left widens it.
        StringAssert.Contains(component.Markup, "170px");
    }

    [TestMethod]
    public void AggregateByComputesCustomFooterValue()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "AggregateBy",
                (Func<IReadOnlyList<TestRow>, object?>)(rows => rows.Select(r => r.Name[0]).Distinct().Count()));
            // Render the aggregate's Type so the test can assert an AggregateBy result reaches the
            // FooterTemplate marked Custom (distinguishable from both built-ins and no aggregation).
            builder.AddComponentParameter(3, "FooterTemplate",
                (RenderFragment<BitDataGridAggregateResult>)(agg => b => b.AddContent(0, $"{agg.Type}:{agg.FormattedValue}")));
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ShowFooter, true);
            parameters.Add(p => p.ChildContent, columns);
        });

        // Five products with five distinct first letters.
        var footer = component.Find(".bit-dtg-footer-row .bit-dtg-cell");
        StringAssert.Contains(footer.TextContent, "Custom:5");
    }

    [TestMethod]
    public void DeleteKeyDeletesTheFocusedRowAndKeepsFocusInGrid()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.OnRowDelete, (TestRow r) => { items.Remove(r); });
        });

        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell")
            .KeyDown(new KeyboardEventArgs { Key = "Delete" });

        var texts = FirstCellTexts(component);
        Assert.AreEqual(4, texts.Count);
        Assert.IsFalse(texts.Contains("Banana"), "the focused row must be deleted");
        // The row that took the deleted row's place now holds the roving tab stop.
        var newFirstCell = component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell");
        Assert.AreEqual("0", newFirstCell.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void DeleteKeyIsIgnoredWhenGridIsNotEditable()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.OnRowDelete, (TestRow r) => { items.Remove(r); });
        });

        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell")
            .KeyDown(new KeyboardEventArgs { Key = "Delete" });

        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public void ServerProvidedAggregatesShowInFooter()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Price");
            builder.AddComponentParameter(2, "Aggregate", BitDataGridAggregateType.Sum);
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
                Task.FromResult(new BitDataGridReadResult<TestRow>(CreateRows().Take(2).ToList(), 5)
                {
                    Aggregates = new List<BitDataGridAggregateResult>
                    {
                        new() { ColumnId = "Price", Type = BitDataGridAggregateType.Sum, Value = 15.5m, FormattedValue = "15.5 (all rows)" },
                    },
                })));
            parameters.Add(p => p.ShowFooter, true);
            parameters.Add(p => p.ChildContent, columns);
        });

        var footer = component.Find(".bit-dtg-footer-row .bit-dtg-cell");
        StringAssert.Contains(footer.TextContent, "15.5 (all rows)");
    }

    // A keystroke typed while the search of an earlier one is still being read holds the newer text: the earlier search
    // finishing must not write its own text back into the box, over what was typed since.
    [TestMethod]
    public async Task TypedSearchKeepsTheNewerTextWhenAnEarlierSearchFinishesLate()
    {
        var reads = new List<TaskCompletionSource<BitDataGridReadResult<TestRow>>>();
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
            {
                if (reads.Count == 0 && request.Search is null)
                {
                    reads.Add(new());
                    return Task.FromResult(new BitDataGridReadResult<TestRow>(CreateRows(), 5));
                }

                var read = new TaskCompletionSource<BitDataGridReadResult<TestRow>>();
                reads.Add(read);
                return read.Task;
            }));
            parameters.Add(p => p.ChildContent, DefaultColumns());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        });

        // Both keystrokes are typed in one turn of the renderer's dispatcher, so each one's read has been asked for by
        // the time the reads are answered below.
        Task earlier = Task.CompletedTask;
        Task newer = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            earlier = component.Find("input.bit-dtg-search-input").InputAsync(new ChangeEventArgs { Value = "Al" });
            newer = component.Find("input.bit-dtg-search-input").InputAsync(new ChangeEventArgs { Value = "Alp" });
        });

        // The newer read lands first, the earlier one late.
        foreach (var read in reads.Skip(1).Reverse().ToList()) read.TrySetResult(new BitDataGridReadResult<TestRow>(CreateRows().Take(1).ToList(), 1));

        // The searches resume on the renderer's dispatcher after their reads land, so the box reads "Alp" before the late
        // one has run at all: a wait for it would pass right away, before what it guards against could happen. Each
        // keystroke's handler returns once its search has finished and rendered, so the box is read after both have.
        await Task.WhenAll(earlier, newer);
        Assert.AreEqual("Alp", component.Find("input.bit-dtg-search-input").GetAttribute("value"));
    }

    // A box typed into shows what was typed without the grid, so a keystroke - and a wait a later keystroke superseded
    // - renders nothing; the grid renders when the term or the filter applies.
    [TestMethod]
    public async Task TypingIntoTheSearchBoxRendersTheGridOnlyWhenTheTermApplies()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 50);
        });
        var before = component.RenderCount;

        Task[] keys = [];
        await component.InvokeAsync(() =>
        {
            var box = component.Find("input.bit-dtg-search-input");
            keys = [box.InputAsync(new ChangeEventArgs { Value = "b" }), box.InputAsync(new ChangeEventArgs { Value = "ba" }), box.InputAsync(new ChangeEventArgs { Value = "ban" })];
        });

        Assert.AreEqual(before, component.RenderCount, "a keystroke renders nothing");

        await Task.WhenAll(keys);

        Assert.AreEqual(1, FirstCellTexts(component).Count, "the last term applies");
        Assert.AreEqual(before + SearchRenders, component.RenderCount, "only the search renders, once it applies");
    }

    [TestMethod]
    public async Task TypingIntoAFilterBoxRendersTheGridOnlyWhenTheFilterApplies()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterDebounce, 50);
        });
        var before = component.RenderCount;

        Task[] keys = [];
        await component.InvokeAsync(() =>
        {
            var box = component.Find(".bit-dtg-filter-input:not([inputmode=decimal])");
            keys = [box.InputAsync(new ChangeEventArgs { Value = "b" }), box.InputAsync(new ChangeEventArgs { Value = "ba" }), box.InputAsync(new ChangeEventArgs { Value = "ban" })];
        });

        Assert.AreEqual(before, component.RenderCount, "a keystroke renders nothing");

        await Task.WhenAll(keys);

        Assert.AreEqual(1, FirstCellTexts(component).Count, "the last filter applies");
        Assert.AreEqual(before + SearchRenders, component.RenderCount, "only the filter renders, once it applies");
    }

    // What applying a term or a filter renders of the grid: the refresh, then the announcement of the rows it left.
    private const int SearchRenders = 2;

    [TestMethod]
    public async Task AriaIndicesReflectDatasetPositions()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        // 5 data rows + 1 header row: aria-rowcount spans the whole grid, headers included.
        Assert.AreEqual("6", component.Find(".bit-dtg-table").GetAttribute("aria-rowcount"));
        Assert.AreEqual("2", component.Find(".bit-dtg-table").GetAttribute("aria-colcount"));
        Assert.AreEqual("1", component.Find(".bit-dtg-header-row").GetAttribute("aria-rowindex"));

        // Page 2 starts at dataset position 3 → aria-rowindex 4 (header row occupies index 1).
        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row)");
        Assert.AreEqual("4", rows[0].GetAttribute("aria-rowindex"));
        Assert.AreEqual("5", rows[1].GetAttribute("aria-rowindex"));
        Assert.AreEqual("1", rows[0].QuerySelectorAll(".bit-dtg-cell")[0].GetAttribute("aria-colindex"));
        Assert.AreEqual("2", rows[0].QuerySelectorAll(".bit-dtg-cell")[1].GetAttribute("aria-colindex"));
    }

    [TestMethod]
    public void AriaRowIndicesStaySequentialWithGroupHeaderAndFilterRows()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
                builder.AddComponentParameter(1, "Field", "Name");
                builder.AddComponentParameter(2, "Group", "Info");
                builder.CloseComponent();
                builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
                builder.AddComponentParameter(4, "Field", "Price");
                builder.AddComponentParameter(5, "Group", "Info");
                builder.CloseComponent();
            }));
        });

        // 3 header rows (group header, header, filter) + 5 data rows, indexed as one sequence.
        Assert.AreEqual("8", component.Find(".bit-dtg-table").GetAttribute("aria-rowcount"));
        Assert.AreEqual("1", component.Find(".bit-dtg-group-header-row").GetAttribute("aria-rowindex"));
        Assert.AreEqual("2", component.Find(".bit-dtg-header-row").GetAttribute("aria-rowindex"));
        Assert.AreEqual("3", component.Find(".bit-dtg-filter-row").GetAttribute("aria-rowindex"));
        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row)");
        Assert.AreEqual("4", rows[0].GetAttribute("aria-rowindex"));
    }

    [TestMethod]
    public void SortAndPageChangesAreAnnounced()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0].Click();
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Sorted by Name, ascending");

        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0].Click();
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Sorted by Name, descending");

        component.Find("button[aria-label='Next page']").Click();
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Page 2 of 3");
    }

    [TestMethod]
    public async Task ExcelExportProducesValidWorkbookWithNativeValues()
    {
        var component = RenderGrid();

        byte[] bytes = null!;
        await component.InvokeAsync(async () => bytes = await component.Instance.ToExcelAsync());

        using var stream = new System.IO.MemoryStream(bytes);
        using var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
        Assert.IsNotNull(zip.GetEntry("[Content_Types].xml"));
        Assert.IsNotNull(zip.GetEntry("xl/workbook.xml"));
        Assert.IsNotNull(zip.GetEntry("xl/styles.xml"));
        var sheetEntry = zip.GetEntry("xl/worksheets/sheet1.xml");
        Assert.IsNotNull(sheetEntry);

        using var reader = new System.IO.StreamReader(sheetEntry!.Open());
        var sheet = reader.ReadToEnd();
        StringAssert.Contains(sheet, "<t xml:space=\"preserve\">Banana</t>");
        StringAssert.Contains(sheet, "<v>-5</v>", "numbers must be native cells, not text");
        StringAssert.Contains(sheet, "<c t=\"inlineStr\" s=\"1\">", "header cells must use the bold style");
        StringAssert.Contains(sheet, "<pane ySplit=\"1\" topLeftCell=\"A2\" activePane=\"bottomLeft\" state=\"frozen\"/>",
            "the header row must be frozen (the grid header is always sticky)");
        StringAssert.Contains(sheet, "<cols>", "grid column widths must carry over");
    }

    private static async Task<string> ExportSheetXmlAsync(IRenderedComponent<BitDataGrid<TestRow>> component)
    {
        byte[] bytes = null!;
        await component.InvokeAsync(async () => bytes = await component.Instance.ToExcelAsync());
        using var stream = new System.IO.MemoryStream(bytes);
        using var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
        using var reader = new System.IO.StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        return reader.ReadToEnd();
    }

    [TestMethod]
    public async Task ExcelExportStyledBakesRenderedThemeIntoWorkbook()
    {
        // The grid samples its rendered theme via JS; simulate what getExportStyles returns.
        Context.JSInterop.Setup<BitDataGridExcelStyle?>("BitBlazorUI.DataGrid.getExportStyles", _ => true)
            .SetResult(new BitDataGridExcelStyle
            {
                HeaderBackground = "#112233",
                HeaderForeground = "#ffffff",
                HeaderBold = true,
                RowForeground = "#010203",
                RowItalic = true,
                StripeBackground = "#f4f4f4",
                BorderColor = "#dddddd",
            });
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ExcelExportStyled, true);
            parameters.Add(p => p.Striped, true);
            parameters.Add(p => p.Bordered, true);
        });

        byte[] bytes = null!;
        await component.InvokeAsync(async () => bytes = await component.Instance.ToExcelAsync());

        using var stream = new System.IO.MemoryStream(bytes);
        using var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
        using var stylesReader = new System.IO.StreamReader(zip.GetEntry("xl/styles.xml")!.Open());
        var styles = stylesReader.ReadToEnd();
        StringAssert.Contains(styles, "<fgColor rgb=\"FF112233\"/>", "header fill must carry the sampled background");
        StringAssert.Contains(styles, "<color rgb=\"FFFFFFFF\"/>", "header font must carry the sampled foreground");
        StringAssert.Contains(styles, "<i/>", "the sampled italic row font must be written");
        StringAssert.Contains(styles, "<fgColor rgb=\"FFF4F4F4\"/>", "the stripe fill must be written");
        StringAssert.Contains(styles, "<left style=\"thin\"><color rgb=\"FFDDDDDD\"/></left>",
            "Bordered mode must produce vertical borders in the sampled color");

        using var sheetReader = new System.IO.StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var sheet = sheetReader.ReadToEnd();
        // Data rows alternate between the default format (implicit) and the stripe format s="2",
        // matching the grid's nth-child(even) striping; Apple is the second data row.
        StringAssert.Contains(sheet, "<c t=\"inlineStr\" s=\"2\"><is><t xml:space=\"preserve\">Apple</t>");
        Assert.IsFalse(sheet.Contains("<c t=\"inlineStr\" s=\"2\"><is><t xml:space=\"preserve\">Banana</t>"),
            "odd data rows must keep the default (non-stripe) format");
    }

    [TestMethod]
    public async Task ExcelExportRepresentsColumnSpansAsMergedCells()
    {
        using var invariant = UseInvariantCulture();

        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "ColSpan", (Func<TestRow, int?>)(r => r.Id == 1 ? 2 : null));
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
            builder.AddComponentParameter(4, "Field", "Price");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        // The span is really active: Banana's row renders one field cell (Name covering Price).
        Assert.IsNotNull(component.Find(".bit-dtg-cell[style*='span 2']"));

        var sheet = await ExportSheetXmlAsync(component);

        // Banana is the first data row (sheet row 2): its Name cell merges over the Price column,
        // and the covered Price value is omitted (a merged region keeps only its top-left value).
        StringAssert.Contains(sheet, "<mergeCells count=\"1\"><mergeCell ref=\"A2:B2\"/></mergeCells>");
        Assert.IsFalse(sheet.Contains("<v>2.5</v>"), "the value covered by a merged cell must not be written");
        // Other rows keep their Price values (their spans are inactive).
        StringAssert.Contains(sheet, "<v>-5</v>");

        // CSV has no merge concept and stays flat, covered values included.
        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync());
        StringAssert.Contains(csv, "2.5");
    }

    [TestMethod]
    public async Task ExportKeepsDeclaredColumnOrderWithFrozenColumns()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Id");
            builder.AddComponentParameter(2, "Frozen", true);
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
            builder.AddComponentParameter(4, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(5);
            builder.AddComponentParameter(6, "Field", "Price");
            builder.AddComponentParameter(7, "FrozenEnd", true);
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        // Pinning is really active on both edges.
        Assert.IsTrue(component.FindAll(".bit-dtg-header-row .bit-dtg-sticky").Count >= 2);

        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync());
        StringAssert.StartsWith(csv, "Id,Name,Price", "frozen columns keep the declared order");

        var sheet = await ExportSheetXmlAsync(component);
        var headerRow = sheet[..sheet.IndexOf("</row>", StringComparison.Ordinal)];
        Assert.IsTrue(
            headerRow.IndexOf(">Id<", StringComparison.Ordinal) < headerRow.IndexOf(">Name<", StringComparison.Ordinal)
            && headerRow.IndexOf(">Name<", StringComparison.Ordinal) < headerRow.IndexOf(">Price<", StringComparison.Ordinal),
            "the Excel header row must keep the declared column order");

        // The leading Frozen column becomes an Excel freeze pane (together with the header row);
        // FrozenEnd has no workbook equivalent and must not affect the pane.
        StringAssert.Contains(sheet, "<pane xSplit=\"1\" ySplit=\"1\" topLeftCell=\"B2\" activePane=\"bottomRight\" state=\"frozen\"/>");
    }

    [TestMethod]
    public async Task ExcelExportCoversMasterRowsOnlyWithDetailTemplate()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            // A template-only column (no Field) has no exportable value and must be skipped.
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "ColumnId", "Computed");
            builder.AddComponentParameter(4, "Title", "Computed");
            builder.AddComponentParameter(5, "Template", (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"{r.Name}-{r.Price}")));
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, "DETAIL-CONTENT")));
        });

        // Expand a detail row so its content is actually rendered when the export runs.
        component.FindAll(".bit-dtg-cell-detail button")[0].Click();
        Assert.IsNotNull(component.Find(".bit-dtg-detail-row"));

        var sheet = await ExportSheetXmlAsync(component);

        Assert.AreEqual(6, sheet.Split("<row>").Length - 1, "export must cover the header plus one row per master item");
        Assert.IsFalse(sheet.Contains("DETAIL-CONTENT"), "detail template content must not be exported");
        Assert.IsFalse(sheet.Contains("Computed"), "template-only columns have no field and must be skipped");
    }

    [TestMethod]
    public async Task ExportCoversAllRowsInInfiniteScrollingMode()
    {
        var all = CreateRows();
        BitDataGridReadRequest? exportRequest = null;
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Height, "300px");
            parameters.Add(p => p.LoadMoreBatchSize, 2);
            parameters.Add(p => p.OnLoadMore, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(req =>
            {
                IEnumerable<TestRow> rows = all.Skip(req.Skip);
                if (req.Take is { } take) rows = rows.Take(take);
                else exportRequest = req;
                return Task.FromResult(new BitDataGridReadResult<TestRow>(rows.ToList(), 0));
            }));
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });

        // Only the first batch is loaded/rendered.
        component.WaitForAssertion(() => Assert.AreEqual(2, FirstCellTexts(component).Count));

        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync());

        Assert.IsNotNull(exportRequest, "export must request all rows (Take = null) through OnLoadMore");
        Assert.AreEqual(0, exportRequest!.Skip);
        foreach (var row in all) StringAssert.Contains(csv, row.Name);
    }

    [TestMethod]
    public async Task ExportIncludesCollapsedTreeBranches()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        var roots = new List<TreeNode>
        {
            new()
            {
                Id = 1, Name = "root",
                Children = new() { new() { Id = 11, Name = "child-a" }, new() { Id = 12, Name = "child-b" } },
            },
        };

        var component = RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, roots);
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.ChildrenSelector, (Func<TreeNode, IEnumerable<TreeNode>?>)(n => n.Children));
            parameters.Add(p => p.ChildContent, columns);
        });

        // The tree renders collapsed: only the root row is visible.
        Assert.AreEqual(1, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count);

        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync());

        StringAssert.Contains(csv, "root");
        StringAssert.Contains(csv, "child-a");
        StringAssert.Contains(csv, "child-b");

        // The synchronous ToCsv resolves the same rows without a provider round-trip.
        string syncCsv = null!;
        await component.InvokeAsync(() => syncCsv = component.Instance.ToCsv());
        Assert.AreEqual(csv, syncCsv);
    }

    [TestMethod]
    public async Task QueryableSourcePagesSortsAndFilters()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows().AsQueryable());
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });

        Assert.AreEqual(2, FirstCellTexts(component).Count);
        Assert.AreEqual(5, component.Instance.TotalCount);
        Assert.AreEqual(3, component.Instance.TotalPages);

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));
        Assert.AreEqual("Cherry", FirstCellTexts(component)[0]);

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.GreaterThan, 2.0));
        Assert.AreEqual(3, component.Instance.TotalCount); // Banana 2.5, Cherry 10, Date 7
        Assert.AreEqual("Cherry", FirstCellTexts(component)[0]);
    }

    public class DatedRow
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public DateTime Created { get; set; }
        public DateTimeOffset? Shipped { get; set; }
    }

    [TestMethod]
    public async Task QueryableDateEqualsFiltersCompareCalendarDays()
    {
        var rows = new List<DatedRow>
        {
            new() { Id = 1, Name = "Morning", Created = new DateTime(2024, 5, 1, 8, 30, 0), Shipped = new DateTimeOffset(2024, 5, 1, 23, 0, 0, TimeSpan.FromHours(2)) },
            new() { Id = 2, Name = "Evening", Created = new DateTime(2024, 5, 1, 22, 15, 0), Shipped = null },
            new() { Id = 3, Name = "NextDay", Created = new DateTime(2024, 5, 2, 0, 0, 0), Shipped = new DateTimeOffset(2024, 5, 2, 1, 0, 0, TimeSpan.Zero) },
        };

        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<DatedRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<DatedRow>>(2);
            builder.AddComponentParameter(3, "Field", "Created");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<DatedRow>>(4);
            builder.AddComponentParameter(5, "Field", "Shipped");
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<DatedRow>>(parameters =>
        {
            parameters.Add(p => p.Items, rows.AsQueryable());
            parameters.Add(p => p.ChildContent, columns);
        });

        // A midnight DateTime operand means "the whole calendar day" - matching the in-memory pipeline
        // - so both 2024-05-01 rows match regardless of their time-of-day.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Created", BitDataGridFilterOperator.Equals, new DateTime(2024, 5, 1)));
        Assert.AreEqual(2, component.Instance.TotalCount);

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Created", BitDataGridFilterOperator.NotEquals, new DateTime(2024, 5, 1)));
        Assert.AreEqual(1, component.Instance.TotalCount);
        Assert.AreEqual("NextDay", FirstDatedCellTexts(component)[0]);

        // Nullable DateTimeOffset compares each row's own calendar date (23:00 +02:00 is still May 1);
        // a null value is never equal to a day and always not-equal, like the in-memory comparer.
        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Shipped", BitDataGridFilterOperator.Equals, new DateTimeOffset(2024, 5, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.AreEqual(1, component.Instance.TotalCount);
        Assert.AreEqual("Morning", FirstDatedCellTexts(component)[0]);

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Shipped", BitDataGridFilterOperator.NotEquals, new DateTimeOffset(2024, 5, 1, 0, 0, 0, TimeSpan.Zero)));
        Assert.AreEqual(2, component.Instance.TotalCount);
    }

    public class OffsetDatedRow
    {
        public string Name { get; set; } = string.Empty;
        public DateTime? Created { get; set; }
        public DateTimeOffset Shipped { get; set; }
    }

    // The other two shapes a date member takes: a nullable DateTime, whose null never falls on a day, and a plain
    // DateTimeOffset, whose day is read in the row's own offset. Each is built from members named on its own closed
    // type (BitDataGridQueryableProcessor.BuildDayEquality), so the four shapes are pinned apart.
    [TestMethod]
    public async Task QueryableDateEqualsFiltersCoverNullableDateTimeAndPlainDateTimeOffset()
    {
        var rows = new List<OffsetDatedRow>
        {
            new() { Name = "Morning", Created = new DateTime(2024, 5, 1, 8, 30, 0), Shipped = new DateTimeOffset(2024, 5, 1, 23, 0, 0, TimeSpan.FromHours(2)) },
            new() { Name = "Unknown", Created = null, Shipped = new DateTimeOffset(2024, 5, 2, 1, 0, 0, TimeSpan.Zero) },
            new() { Name = "NextDay", Created = new DateTime(2024, 5, 2, 0, 0, 0), Shipped = new DateTimeOffset(2024, 5, 2, 10, 0, 0, TimeSpan.Zero) },
        };

        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<OffsetDatedRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<OffsetDatedRow>>(2);
            builder.AddComponentParameter(3, "Field", "Created");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<OffsetDatedRow>>(4);
            builder.AddComponentParameter(5, "Field", "Shipped");
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<OffsetDatedRow>>(parameters =>
        {
            parameters.Add(p => p.Items, rows.AsQueryable());
            parameters.Add(p => p.ChildContent, columns);
        });

        string[] Names() => component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row)")
            .Select(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim()).ToArray();

        // A nullable DateTime: the whole day matches, and a null is never equal to a day and always not-equal.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Created", BitDataGridFilterOperator.Equals, new DateTime(2024, 5, 1)));
        CollectionAssert.AreEqual(new[] { "Morning" }, Names());

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Created", BitDataGridFilterOperator.NotEquals, new DateTime(2024, 5, 1)));
        CollectionAssert.AreEqual(new[] { "Unknown", "NextDay" }, Names());

        // A plain DateTimeOffset: the day is the row's own (23:00 +02:00 is still May 1), with no null to leave out.
        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Shipped", BitDataGridFilterOperator.Equals, new DateTimeOffset(2024, 5, 2, 0, 0, 0, TimeSpan.Zero)));
        CollectionAssert.AreEqual(new[] { "Unknown", "NextDay" }, Names());

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Shipped", BitDataGridFilterOperator.NotEquals, new DateTimeOffset(2024, 5, 2, 0, 0, 0, TimeSpan.Zero)));
        CollectionAssert.AreEqual(new[] { "Morning" }, Names());

        // A set of days takes the same path once per member.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Shipped", BitDataGridFilterOperator.In, new[] { new DateTimeOffset(2024, 5, 1, 0, 0, 0, TimeSpan.Zero) }));
        CollectionAssert.AreEqual(new[] { "Morning" }, Names());
    }

    private static IReadOnlyList<string> FirstDatedCellTexts(IRenderedComponent<BitDataGrid<DatedRow>> component)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row):not(.bit-dtg-placeholder-row)")
            .Select(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim())
            .ToList();

    public class TreeNode
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public bool IsFolder { get; set; }
        public List<TreeNode>? Children { get; set; }
    }

    [TestMethod]
    public void LazyTreeLoadsChildrenOnceOnFirstExpand()
    {
        var providerCalls = 0;
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        var roots = new List<TreeNode> { new() { Id = 1, Name = "root", IsFolder = true } };

        var component = RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, roots);
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.HasChildrenSelector, (Func<TreeNode, bool>)(n => n.IsFolder));
            parameters.Add(p => p.ChildrenProvider, (Func<TreeNode, Task<IEnumerable<TreeNode>?>>)(parent =>
            {
                providerCalls++;
                return Task.FromResult<IEnumerable<TreeNode>?>(new[]
                {
                    new TreeNode { Id = parent.Id * 10 + 1, Name = $"{parent.Name}-child" },
                });
            }));
            parameters.Add(p => p.ChildContent, columns);
        });

        Assert.AreEqual(1, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count);

        // First expand fetches and renders the child.
        component.Find(".bit-dtg-tree-toggle").Click();
        component.WaitForAssertion(() => Assert.AreEqual(2, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count));
        Assert.AreEqual(1, providerCalls);

        // Collapse and re-expand: served from the cache, no second fetch.
        component.Find(".bit-dtg-tree-toggle").Click();
        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count));
        component.Find(".bit-dtg-tree-toggle").Click();
        component.WaitForAssertion(() => Assert.AreEqual(2, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count));
        Assert.AreEqual(1, providerCalls);
    }

    // A lazy tree whose every fetch waits for the test to answer it, over one folder root (Id 1) keyed by its id.
    private IRenderedComponent<BitDataGrid<TreeNode>> RenderPendingLazyTree(List<TaskCompletionSource<IEnumerable<TreeNode>?>> fetches)
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };

        return RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, new List<TreeNode> { new() { Id = 1, Name = "root", IsFolder = true } });
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.HasChildrenSelector, (Func<TreeNode, bool>)(n => n.IsFolder));
            parameters.Add(p => p.ChildrenProvider, (Func<TreeNode, Task<IEnumerable<TreeNode>?>>)(_ =>
            {
                var fetch = new TaskCompletionSource<IEnumerable<TreeNode>?>();
                fetches.Add(fetch);
                return fetch.Task;
            }));
            parameters.Add(p => p.ChildContent, columns);
        });
    }

    [TestMethod]
    public async Task LazyTreeFetchOutlivedByNewItemsDoesNotCacheTheOldHierarchysChildren()
    {
        var fetches = new List<TaskCompletionSource<IEnumerable<TreeNode>?>>();
        var component = RenderPendingLazyTree(fetches);

        // The root is expanded, and the app reloads its rows (a new list, the same ids) while the children are on their way.
        // Each click is started on the renderer's dispatcher and its task kept rather than awaited there (a statement
        // lambda, not an expression one, which would hand InvokeAsync the task to await): the handler waits on a fetch
        // this test only answers further down.
        Task oldExpand = Task.CompletedTask;
        await component.InvokeAsync(() => { oldExpand = component.Find(".bit-dtg-tree-toggle").ClickAsync(new MouseEventArgs()); });
        component.Render(p => p.Add(x => x.Items, new List<TreeNode> { new() { Id = 1, Name = "root", IsFolder = true } }));

        fetches[0].SetResult([new TreeNode { Id = 11, Name = "stale-child" }]);
        await oldExpand;

        // Expanding the reloaded root fetches its children, rather than showing what the old hierarchy brought back.
        Task newExpand = Task.CompletedTask;
        await component.InvokeAsync(() => { newExpand = component.Find(".bit-dtg-tree-toggle").ClickAsync(new MouseEventArgs()); });
        Assert.AreEqual(2, fetches.Count);
        fetches[1].SetResult([new TreeNode { Id = 11, Name = "fresh-child" }]);
        await newExpand;

        component.WaitForAssertion(() => Assert.AreEqual(2, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count));
        StringAssert.Contains(component.Markup, "fresh-child");
        Assert.IsFalse(component.Markup.Contains("stale-child"));
    }

    [TestMethod]
    public async Task LazyTreeFetchOutlivedByNewItemsLeavesTheNewHierarchysFetchLoading()
    {
        var fetches = new List<TaskCompletionSource<IEnumerable<TreeNode>?>>();
        var component = RenderPendingLazyTree(fetches);

        Task oldExpand = Task.CompletedTask;
        await component.InvokeAsync(() => { oldExpand = component.Find(".bit-dtg-tree-toggle").ClickAsync(new MouseEventArgs()); });
        component.Render(p => p.Add(x => x.Items, new List<TreeNode> { new() { Id = 1, Name = "root", IsFolder = true } }));

        // The reloaded root is expanded too, and its own fetch is still out when the old one lands.
        Task newExpand = Task.CompletedTask;
        await component.InvokeAsync(() => { newExpand = component.Find(".bit-dtg-tree-toggle").ClickAsync(new MouseEventArgs()); });
        Assert.AreEqual(2, fetches.Count);

        fetches[0].SetResult([new TreeNode { Id = 11, Name = "stale-child" }]);
        await oldExpand;

        // The old fetch ending must not end the new one's loading state.
        component.WaitForAssertion(() => Assert.AreEqual("true", component.Find(".bit-dtg-tree-toggle").GetAttribute("aria-busy")));

        fetches[1].SetResult([new TreeNode { Id = 11, Name = "fresh-child" }]);
        await newExpand;

        component.WaitForAssertion(() => Assert.IsNull(component.Find(".bit-dtg-tree-toggle").GetAttribute("aria-busy")));
        StringAssert.Contains(component.Markup, "fresh-child");
        Assert.IsFalse(component.Markup.Contains("stale-child"));
    }

    [TestMethod]
    public async Task PointerDropHandlersReorderRowsAndColumns()
    {
        // Rows: the JS touch bridge reports dataset indices; the handler drives the same pipeline.
        var items = CreateRows();
        var rowGrid = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.RowReorderable, true);
        });
        await rowGrid.InvokeAsync(() => rowGrid.Instance.OnPointerRowDropAsync(0, 2));
        Assert.AreEqual("Banana", items[2].Name);
        Assert.AreEqual("Apple", items[0].Name);

        // Columns: reported by column id.
        var colGrid = RenderGrid(configure: parameters => parameters.Add(p => p.Reorderable, true));
        await colGrid.InvokeAsync(() => colGrid.Instance.OnPointerColumnDropAsync("Name", "Price"));
        var headers = colGrid.FindAll(".bit-dtg-header-row .bit-dtg-htext").Select(h => h.TextContent.Trim()).ToList();
        Assert.AreEqual("Price", headers[0]);
        Assert.AreEqual("Name", headers[1]);
    }

    [TestMethod]
    public void AJsBridgeWhoseCallTimesOutIsAttachedAgainOnALaterRender()
    {
        // The bridge is claimed before its call is awaited, so a call that fails in any way - here one that timed out,
        // as a slow circuit's does - has to release it again: the render goes on, and the next one attaches the bridge.
        Context.JSInterop.SetupVoid("BitBlazorUI.DataGrid.watchNestedTargets", _ => true)
                         .SetException(new TaskCanceledException("interop call timed out"));

        var grid = RenderGrid();
        var attempts = Context.JSInterop.Invocations["BitBlazorUI.DataGrid.watchNestedTargets"].Count;

        Assert.IsTrue(attempts >= 1);

        grid.Render();

        Assert.AreEqual(attempts + 1, Context.JSInterop.Invocations["BitBlazorUI.DataGrid.watchNestedTargets"].Count);
    }

    [TestMethod]
    public async Task ColumnVirtualizationRendersOnlyViewportWindow()
    {
        RenderFragment columns = builder =>
        {
            var seq = 0;
            for (var i = 0; i < 30; i++)
            {
                var index = i;
                builder.OpenComponent<BitDataGridColumn<TestRow>>(seq++);
                builder.AddComponentParameter(seq++, "ColumnId", $"c{index}");
                builder.AddComponentParameter(seq++, "Title", $"C{index}");
                builder.AddComponentParameter(seq++, "Width", "100px");
                builder.AddComponentParameter(seq++, "Template", (RenderFragment<TestRow>)(row => b => b.AddContent(0, $"{row.Id}-{index}")));
                builder.CloseComponent();
            }
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.VirtualizeColumns, true);
            parameters.Add(p => p.ChildContent, columns);
        });

        // Before the viewport is measured, everything renders (plain unvirtualized fallback).
        Assert.AreEqual(30, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell:not([aria-hidden])").Count);

        // 400px viewport at scroll 0 (+200px overscan) → columns starting before x=600 → 7 columns.
        await component.InvokeAsync(() => component.Instance.OnHorizontalScrollAsync(0, 400));
        Assert.AreEqual(7, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell:not([aria-hidden])").Count);
        Assert.AreEqual(1, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell[aria-hidden]").Count, "one trailing spacer");
        // Data rows follow the same window: 7 cells + 1 spacer per row.
        var firstRow = component.FindAll(".bit-dtg-body > .bit-dtg-row")[0];
        Assert.AreEqual(7, firstRow.QuerySelectorAll(".bit-dtg-cell:not([aria-hidden])").Length);

        // Mid-scroll: window 1800..2600 → columns 16..25 (10) with spacers on both sides.
        await component.InvokeAsync(() => component.Instance.OnHorizontalScrollAsync(2000, 400));
        Assert.AreEqual(10, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell:not([aria-hidden])").Count);
        Assert.AreEqual(2, component.FindAll(".bit-dtg-header-row .bit-dtg-hcell[aria-hidden]").Count, "leading and trailing spacers");
    }

    [TestMethod]
    public void ReplacedItemsPruneStaleSelection()
    {
        IReadOnlyList<TestRow>? selected = null;
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyList<TestRow>>(this, v => selected = v));
        });

        component.FindAll(".bit-dtg-cell-select input")[0].Change(true); // selects Id 1
        Assert.AreEqual(1, selected!.Count);

        // Replace the source with a list that no longer contains Id 1.
        var replacement = CreateRows().Where(r => r.Id != 1).ToList();
        component.Render(parameters => parameters.Add(p => p.Items, replacement));

        Assert.AreEqual(0, selected!.Count, "selection must not keep rows that left the data source");
    }

    [TestMethod]
    public void ARenderWithNothingSelectedOrExpandedReadsTheKeysOfTheRowsShownOnly()
    {
        // A grid over a list refreshes on every render of its parent; the rows it keeps selected or expanded are pruned
        // of the ones the list lost, which reads the key of every row of the list - only worth it when there are some.
        var keyReads = 0;
        var items = Enumerable.Range(1, 1000).Select(i => new TestRow { Id = i, Name = $"Row {i}", Price = i }).ToList();
        IReadOnlyList<TestRow>? selected = null;
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => { keyReads++; return r.Id; }));
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 10);
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, EventCallback.Factory.Create<IReadOnlyList<TestRow>>(this, v => selected = v));
        });

        keyReads = 0;
        component.Render(parameters => parameters.Add(p => p.Items, items));
        Assert.IsTrue(keyReads < items.Count, $"a render with nothing to prune read {keyReads} keys of the {items.Count} rows");

        // With a row selected there is something to prune: the row removed in place leaves the selection.
        component.FindAll(".bit-dtg-cell-select input")[0].Change(true);
        Assert.AreEqual(1, selected!.Count);
        items.RemoveAt(0);
        component.Render(parameters => parameters.Add(p => p.Items, items));
        Assert.AreEqual(0, selected!.Count, "a row removed in place must not stay selected");
    }

    [TestMethod]
    public async Task InPlaceItemRemovalPrunesStaleExpandedDetailsOnRefresh()
    {
        IReadOnlyList<TestRow>? expanded = null;
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ExpandedDetailItemsChanged, EventCallback.Factory.Create<IReadOnlyList<TestRow>>(this, v => expanded = v));
        });

        await component.InvokeAsync(() => component.Instance.ExpandDetailAsync(items[0]));
        await component.InvokeAsync(() => component.Instance.ExpandDetailAsync(items[1]));
        CollectionAssert.AreEquivalent(new[] { 1, 2 }, expanded!.Select(r => r.Id).ToArray());

        // The row leaves through the same list instance, so the Items reference never changes and only
        // the explicit refresh can notice it.
        items.RemoveAt(0);
        await component.InvokeAsync(() => component.Instance.RefreshAsync());

        CollectionAssert.AreEquivalent(new[] { 2 }, expanded!.Select(r => r.Id).ToArray(),
            "a row removed in place must not stay expanded");
        Assert.IsFalse(component.Instance.IsDetailExpanded(new TestRow { Id = 1 }));
    }

    [TestMethod]
    public async Task PrunedRowsReportTheirCollapseThroughOnDetailToggle()
    {
        var toggles = new List<BitDataGridDetailEventArgs<TestRow>>();
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.OnDetailToggle, EventCallback.Factory.Create<BitDataGridDetailEventArgs<TestRow>>(this, toggles.Add));
        });

        await component.InvokeAsync(() => component.Instance.ExpandDetailAsync(items[0]));
        await component.InvokeAsync(() => component.Instance.ExpandDetailAsync(items[1]));
        toggles.Clear();

        // Path 1: a replaced materialized source prunes only the rows that left it.
        component.Render(parameters => parameters.Add(p => p.Items, CreateRows().Where(r => r.Id != 1).ToList()));

        CollectionAssert.AreEqual(new[] { 1 }, toggles.Select(t => t.Item.Id).ToArray(),
            "only the removed row collapsed");
        Assert.IsTrue(toggles.All(t => t.Expanded == false));

        // Path 2: a cleared source drops every row, so everything still expanded collapses.
        toggles.Clear();
        component.Render(parameters => parameters.Add(p => p.Items, (IEnumerable<TestRow>?)null));

        CollectionAssert.AreEqual(new[] { 2 }, toggles.Select(t => t.Item.Id).ToArray());
        Assert.IsTrue(toggles.All(t => t.Expanded == false));

        // Nothing is left expanded, so a further prune stays silent.
        toggles.Clear();
        component.Render(parameters => parameters.Add(p => p.Items, CreateRows()));
        Assert.AreEqual(0, toggles.Count);
    }

    [TestMethod]
    public async Task PropertyExpressionBindsColumnLikeField()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Property", (Expression<Func<TestRow, object?>>)(r => r.Name));
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Property", (Expression<Func<TestRow, object?>>)(r => r.Price));
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        // Titles humanize from the resolved path, values render through the same accessor as Field.
        var headers = component.FindAll(".bit-dtg-header-row .bit-dtg-htext").Select(h => h.TextContent.Trim()).ToList();
        CollectionAssert.AreEqual(new[] { "Name", "Price" }, headers);
        Assert.AreEqual("Banana", FirstCellTexts(component)[0]);

        // The column id falls back to the resolved path, so the programmatic state API keys still work.
        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));
        Assert.AreEqual("Cherry", FirstCellTexts(component)[0]);
    }

    [TestMethod]
    public void PropertyExpressionTakesPrecedenceOverField()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "Property", (Expression<Func<TestRow, object?>>)(r => r.Id));
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        Assert.AreEqual("Id", component.Find(".bit-dtg-header-row .bit-dtg-htext").TextContent.Trim());
        Assert.AreEqual("1", FirstCellTexts(component)[0]);
    }

    [TestMethod]
    public async Task DetailsStayExpandableWhileTheToggleColumnIsHidden()
    {
        var rows = CreateRows();
        var component = RenderGrid(rows, parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ShowDetailToggle, false);
        });

        Assert.AreEqual(0, component.FindAll(".bit-dtg-cell-detail").Count, "the toggle column must not render");

        await component.InvokeAsync(() => component.Instance.ExpandDetailAsync(rows[1]));

        Assert.AreEqual("DETAIL-2", component.Find(".bit-dtg-detail-content").TextContent.Trim());
        Assert.IsTrue(component.Instance.IsDetailExpanded(rows[1]));

        await component.InvokeAsync(() => component.Instance.CollapseDetailAsync(rows[1]));

        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count);
    }

    [TestMethod]
    public void RowClickTogglesDetailOnlyWhenEnabled()
    {
        var toggles = new List<BitDataGridDetailEventArgs<TestRow>>();
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
        });

        // Without ExpandDetailOnRowClick the row click is inert: only the toggle button expands.
        component.Find(".bit-dtg-body > .bit-dtg-row").Click();
        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
            parameters.Add(p => p.OnDetailToggle, EventCallback.Factory.Create<BitDataGridDetailEventArgs<TestRow>>(this, toggles.Add));
        });

        component.Find(".bit-dtg-body > .bit-dtg-row").Click();
        Assert.AreEqual("DETAIL-1", component.Find(".bit-dtg-detail-content").TextContent.Trim());

        component.Find(".bit-dtg-body > .bit-dtg-row").Click();
        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count);

        CollectionAssert.AreEqual(new[] { true, false }, toggles.Select(t => t.Expanded).ToArray());
        Assert.IsTrue(toggles.All(t => t.Item.Id == 1));
    }

    [TestMethod]
    [DataRow("Enter")]
    [DataRow(" ")]
    public void RowIsKeyboardOperableWhenItIsTheOnlyDetailToggle(string key)
    {
        // Hidden toggle column + no cell navigation leaves the row as the only detail affordance, so it
        // has to be focusable and activate on Enter/Space - otherwise the expansion is pointer-only.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ShowDetailToggle, false);
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
        });

        var row = component.Find(".bit-dtg-body > .bit-dtg-row");
        Assert.AreEqual("0", row.GetAttribute("tabindex"), "the row must be reachable by Tab");
        Assert.AreEqual("false", row.GetAttribute("aria-expanded"));

        row.KeyDown(key);
        Assert.AreEqual("DETAIL-1", component.Find(".bit-dtg-detail-content").TextContent.Trim());
        Assert.AreEqual("true", component.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("aria-expanded"));

        component.Find(".bit-dtg-body > .bit-dtg-row").KeyDown(key);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count);
        Assert.AreEqual("false", component.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void RowIsNotAKeyboardToggleWhenAnotherOneExists()
    {
        // The toggle column is a button of its own, so the row must not double as a tab stop.
        var withToggle = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
        });
        Assert.IsNull(withToggle.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("tabindex"));
        // The toggle button carries the state: aria-expanded is not an attribute of a grid's or a table's row.
        Assert.IsNull(withToggle.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("aria-expanded"));
        Assert.AreEqual("false", withToggle.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell-detail button").GetAttribute("aria-expanded"));

        // Cell navigation already routes Enter through the focused cell (HandleCellKeyDownAsync).
        var withCellNav = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ShowDetailToggle, false);
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
            parameters.Add(p => p.CellNavigation, true);
        });
        var navRow = withCellNav.Find(".bit-dtg-body > .bit-dtg-row");
        Assert.IsNull(navRow.GetAttribute("tabindex"));

        // ...and the row binds no keydown there, so the cell's Enter can't toggle twice.
        Assert.IsFalse(navRow.HasAttribute("blazor:onkeydown"));
        Assert.AreEqual(0, withCellNav.FindAll(".bit-dtg-detail-row").Count);

        // The row is no treegrid row and has no toggle button there, so the cells Enter toggles carry the state.
        Assert.IsNull(navRow.GetAttribute("aria-expanded"));
        var navCells = navRow.Children.Where(c => c.GetAttribute("role") is "gridcell" or "rowheader").ToList();
        Assert.IsTrue(navCells.Count > 0);
        Assert.IsTrue(navCells.All(c => c.GetAttribute("aria-expanded") == "false"));
        navCells[0].KeyDown("Enter");
        Assert.AreEqual(1, withCellNav.FindAll(".bit-dtg-detail-row").Count);
        Assert.IsTrue(withCellNav.Find(".bit-dtg-body > .bit-dtg-row").Children.Where(c => c.GetAttribute("role") is "gridcell" or "rowheader").All(c => c.GetAttribute("aria-expanded") == "true"));
    }

    [TestMethod]
    public void RowKeyboardToggleDoesNotFireWhileARowIsEdited()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ShowDetailToggle, false);
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
        });

        component.FindAll(".bit-dtg-cell-command button")[0].Click();

        // The edited row must not advertise a toggle it refuses to perform.
        var editedRow = component.Find(".bit-dtg-body > .bit-dtg-row");
        Assert.IsNull(editedRow.GetAttribute("tabindex"));
        Assert.IsNull(editedRow.GetAttribute("aria-expanded"));
        Assert.IsFalse(editedRow.ClassList.Contains("bit-dtg-row-expandable"));

        // Nor does it bind a keydown, so an Enter on it cannot reach the toggle.
        Assert.IsFalse(editedRow.HasAttribute("blazor:onkeydown"));
        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count, "expanding would shift the editors mid-edit");
    }

    [TestMethod]
    public void RowClickDoesNotToggleDetailWhileARowIsEdited()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
        });

        // Entering edit mode and then clicking the row must leave the editors where they are.
        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        component.Find(".bit-dtg-body > .bit-dtg-row").Click();

        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count);
    }

    [TestMethod]
    public async Task ExpandAllDetailsCoversTheWholeViewAndCollapseAllClearsIt()
    {
        var toggles = new List<BitDataGridDetailEventArgs<TestRow>>();
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.OnDetailToggle, EventCallback.Factory.Create<BitDataGridDetailEventArgs<TestRow>>(this, toggles.Add));
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        await component.InvokeAsync(() => component.Instance.ExpandAllDetailsAsync());

        // Only the current page is rendered, but every row of the view is expanded - paging to the
        // next page shows its details already open.
        Assert.AreEqual(2, component.FindAll(".bit-dtg-detail-row").Count);
        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));
        Assert.AreEqual(2, component.FindAll(".bit-dtg-detail-row").Count);

        // The bulk operation reports each row it expanded, not just the rendered page.
        CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4, 5 }, toggles.Select(t => t.Item.Id).ToArray());
        Assert.IsTrue(toggles.All(t => t.Expanded));

        toggles.Clear();
        await component.InvokeAsync(() => component.Instance.CollapseAllDetailsAsync());
        Assert.AreEqual(0, component.FindAll(".bit-dtg-detail-row").Count);

        CollectionAssert.AreEquivalent(new[] { 1, 2, 3, 4, 5 }, toggles.Select(t => t.Item.Id).ToArray());
        Assert.IsTrue(toggles.All(t => t.Expanded == false));

        // Nothing left to change: a second bulk call is a no-op and raises no callback.
        toggles.Clear();
        await component.InvokeAsync(() => component.Instance.CollapseAllDetailsAsync());
        Assert.AreEqual(0, toggles.Count);
    }

    [TestMethod]
    public void ExpandedDetailItemsBindingDrivesTheDetailRows()
    {
        var rows = CreateRows();
        IReadOnlyList<TestRow> expanded = new List<TestRow>();
        var component = RenderGrid(rows, parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
            parameters.Add(p => p.ExpandedDetailItems, expanded);
            parameters.Add(p => p.ExpandedDetailItemsChanged, EventCallback.Factory.Create<IReadOnlyList<TestRow>>(this, v => expanded = v));
        });

        // Incoming state expands rows without any user interaction.
        component.Render(parameters => parameters.Add(p => p.ExpandedDetailItems, new List<TestRow> { rows[2] }));
        Assert.AreEqual("DETAIL-3", component.Find(".bit-dtg-detail-content").TextContent.Trim());

        // Outgoing changes are reported back through the binding.
        component.FindAll(".bit-dtg-body > .bit-dtg-row")[0].Click();
        CollectionAssert.AreEquivalent(new[] { 3, 1 }, expanded.Select(r => r.Id).ToArray());
    }

    [TestMethod]
    [DataRow(BitPlacement.Bottom, 0, 1)]
    [DataRow(BitPlacement.Top, 1, 0)]
    [DataRow(BitPlacement.TopAndBottom, 1, 1)]
    // A side the grid has no physical place for still leaves the pager under the grid,
    // rather than dropping it from a pageable grid altogether.
    [DataRow(BitPlacement.Start, 0, 1)]
    [DataRow(BitPlacement.End, 0, 1)]
    [DataRow(BitPlacement.Left, 0, 1)]
    [DataRow(BitPlacement.Right, 0, 1)]
    [DataRow(BitPlacement.StartAndEnd, 0, 1)]
    public void PagerPlacementFallsBackToUnderTheGrid(BitPlacement position, int expectedAbove, int expectedBelow)
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.PagerPlacement, position);
        });

        // Both matches in document order, so the viewport's index says which side each pager is on.
        var parts = component.FindAll(".bit-dtg-pager, .bit-dtg-viewport")
            .Select(e => e.ClassList.Contains("bit-dtg-pager") ? "pager" : "viewport")
            .ToList();
        var viewportIndex = parts.IndexOf("viewport");

        Assert.AreEqual(expectedAbove + expectedBelow + 1, parts.Count);
        Assert.AreEqual(expectedAbove, viewportIndex);
        Assert.AreEqual(expectedBelow, parts.Count - viewportIndex - 1);
    }

    [TestMethod]
    public void ColumnsParameterAliasesChildContent()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.Columns, DefaultColumns());
        });

        var headers = component.FindAll(".bit-dtg-header-row .bit-dtg-htext").Select(h => h.TextContent.Trim()).ToList();
        CollectionAssert.AreEqual(new[] { "Name", "Price" }, headers);
        Assert.AreEqual(5, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count);
    }

    // ------------------------------------------------------------ Quick search

    [TestMethod]
    public void SearchBoxFiltersAcrossEverySearchableColumn()
    {
        // A zero debounce applies every keystroke immediately, so the assertions need no waiting.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        });

        // "err" only appears in names (Cherry, Elderberry), so the text column drives the match.
        component.Find(".bit-dtg-search-input").Input("err");
        CollectionAssert.AreEqual(new[] { "Cherry", "Elderberry" }, FirstCellTexts(component).ToArray());

        // A term that only the numeric Price column can satisfy still matches: search runs over each
        // column's rendered text, not just the string ones.
        component.Find(".bit-dtg-search-input").Input("10");
        CollectionAssert.AreEqual(new[] { "Cherry" }, FirstCellTexts(component).ToArray());

        component.Find(".bit-dtg-search-clear").Click();
        Assert.AreEqual(5, FirstCellTexts(component).Count);
        Assert.IsNull(component.Instance.ActiveSearch);
    }

    [TestMethod]
    public void SearchSkipsColumnsThatOptOut()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "Searchable", (bool?)false);
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        });

        // "10" is only Cherry's price, and that column opted out - so nothing matches.
        component.Find(".bit-dtg-search-input").Input("10");
        Assert.AreEqual(0, FirstCellTexts(component).Count);
        component.Find(".bit-dtg-empty");
    }

    [TestMethod]
    public async Task SearchAsyncResetsToFirstPageAndReportsThroughBinding()
    {
        string? reported = null;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.SearchTextChanged, (string? s) => reported = s);
        });

        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));
        Assert.AreEqual(2, component.Instance.CurrentPage);

        await component.InvokeAsync(() => component.Instance.SearchAsync("err"));

        Assert.AreEqual("err", reported);
        Assert.AreEqual("err", component.Instance.ActiveSearch);
        Assert.AreEqual(1, component.Instance.CurrentPage, "a new search must return to the first page");
        Assert.AreEqual(2, component.Instance.TotalCount);
    }

    [TestMethod]
    public void SearchTextParameterDrivesTheSearchWithoutClobberingUserInput()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
            parameters.Add(p => p.SearchText, "Cherry");
        });
        CollectionAssert.AreEqual(new[] { "Cherry" }, FirstCellTexts(component).ToArray());

        // The parent never binds SearchText back, so a re-render with the same parameter value must not
        // reset the term the user just typed into the box.
        component.Find(".bit-dtg-search-input").Input("Date");
        component.Render(parameters => parameters.Add(p => p.Striped, false));
        CollectionAssert.AreEqual(new[] { "Date" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    public async Task QueryableSearchTranslatesToTheProvider()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows().AsQueryable());
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });

        // Only the string column is translatable, so the term matches on Name.
        await component.InvokeAsync(() => component.Instance.SearchAsync("an"));
        CollectionAssert.AreEqual(new[] { "Banana" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    public async Task ServerModeForwardsTheSearchTermInTheReadRequest()
    {
        string? seen = null;
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.ChildContent, DefaultColumns());
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
            {
                seen = request.Search;
                var rows = CreateRows();
                if (request.Search is { Length: > 0 } term)
                    rows = rows.Where(r => r.Name.Contains(term, StringComparison.OrdinalIgnoreCase)).ToList();
                return Task.FromResult(new BitDataGridReadResult<TestRow>(rows, rows.Count));
            }));
        });

        await component.InvokeAsync(() => component.Instance.SearchAsync("err"));

        Assert.AreEqual("err", seen);
        CollectionAssert.AreEqual(new[] { "Cherry", "Elderberry" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    public async Task StateSnapshotCarriesTheSearchTerm()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.ShowSearchBox, true));

        await component.InvokeAsync(() => component.Instance.SearchAsync("err"));
        var state = component.Instance.GetState();
        Assert.AreEqual("err", state.Search);

        await component.InvokeAsync(() => component.Instance.SearchAsync(null));
        Assert.AreEqual(5, FirstCellTexts(component).Count);

        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(state));
        CollectionAssert.AreEqual(new[] { "Cherry", "Elderberry" }, FirstCellTexts(component).ToArray());
    }

    // ------------------------------------------------------------------ Pager

    [TestMethod]
    public void PagerOffersThePageSizeActuallyInEffect()
    {
        // 8 is not one of the declared options, so without merging it in the select would show "10"
        // while the grid pages by 8.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 8);
        });

        var options = component.FindAll(".bit-dtg-page-size option");
        var selected = options.Single(o => o.HasAttribute("selected"));
        Assert.AreEqual("8", selected.GetAttribute("value"));
        CollectionAssert.AreEqual(new[] { "8", "10", "20", "50", "100" },
            options.Select(o => o.GetAttribute("value")).ToArray());
    }

    // ----------------------------------------------------------- Filter row

    [TestMethod]
    public void FilterRowIsNotRenderedWhenEveryColumnOptsOut()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "Filterable", (bool?)false);
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.Filterable, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-dtg-filter-row").Count,
            "an empty filter row must not be reserved when no column can be filtered");
    }

    // -------------------------------------------------------- Column chooser

    [TestMethod]
    public void ColumnChooserRefusesToHideTheLastVisibleColumn()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowToolbar, true);
            parameters.Add(p => p.ShowColumnChooser, true);
        });

        component.Find(".bit-dtg-toolbar-end .bit-dtg-btn").Click();
        var boxes = component.FindAll(".bit-dtg-chooser-item input");
        Assert.AreEqual(2, boxes.Count);

        boxes[1].Change(false);
        Assert.AreEqual(1, component.FindAll(".bit-dtg-header-row .bit-dtg-htext").Count);

        // Only one column is left, so its checkbox is disabled and unchecking it is a no-op.
        var remaining = component.FindAll(".bit-dtg-chooser-item input")[0];
        Assert.IsTrue(remaining.HasAttribute("disabled"));
        remaining.Change(false);
        Assert.AreEqual(1, component.FindAll(".bit-dtg-header-row .bit-dtg-htext").Count,
            "the grid must never be left with no columns");
    }

    [TestMethod]
    public void EscapeClosesTheColumnChooser()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowToolbar, true);
            parameters.Add(p => p.ShowColumnChooser, true);
        });

        component.Find(".bit-dtg-toolbar-end .bit-dtg-btn").Click();
        Assert.AreEqual(1, component.FindAll(".bit-dtg-column-chooser").Count);

        component.Find(".bit-dtg-column-chooser").KeyDown("Escape");
        Assert.AreEqual(0, component.FindAll(".bit-dtg-column-chooser").Count);
        Assert.AreEqual("false", component.Find(".bit-dtg-toolbar-end .bit-dtg-btn").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void TheOpenColumnChooserClaimsEscape()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowToolbar, true);
            parameters.Add(p => p.ShowColumnChooser, true);
        });

        component.Find(".bit-dtg-toolbar-end .bit-dtg-btn").Click();
        Assert.AreEqual("claim", component.Find(".bit-dtg-column-chooser").GetAttribute("data-bit-esc"));
    }

    // ------------------------------------------------------- Row appearance

    [TestMethod]
    public void RowClassAndRowStyleDecorateTheirRows()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.RowClass, (Func<TestRow, string?>)(r => r.Price < 0 ? "negative" : null));
            parameters.Add(p => p.RowStyle, (Func<TestRow, string?>)(r => r.Price < 0 ? "color:red" : null));
        });

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        // Apple is the only row with a negative price.
        Assert.IsTrue(rows[1].ClassList.Contains("negative"));
        StringAssert.Contains(rows[1].GetAttribute("style"), "color:red;");
        StringAssert.Contains(rows[1].GetAttribute("style"), "grid-template-columns:",
            "the caller's style must be appended to the layout style, not replace it");
        Assert.IsFalse(rows[0].ClassList.Contains("negative"));
    }

    [TestMethod]
    [DataRow("RowClass")]
    [DataRow("RowStyle")]
    [DataRow("IsRowSelectionDisabled")]
    public void ASelectorTakenAwayLeavesNothingOfItselfOnTheRows(string selector)
    {
        void Set(ComponentParameterCollectionBuilder<BitDataGrid<TestRow>> parameters, bool on)
        {
            switch (selector)
            {
                case "RowClass": parameters.Add(p => p.RowClass, on ? _ => "taken-away" : null); break;
                case "RowStyle": parameters.Add(p => p.RowStyle, on ? _ => "color:red" : null); break;
                case "IsRowSelectionDisabled": parameters.Add(p => p.IsRowSelectionDisabled, on ? _ => true : null); break;
            }
        }
        var columns = DefaultColumns();
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
        });
        string Rows() => string.Join("|", component.FindAll(".bit-dtg-body > .bit-dtg-row").Select(r =>
            $"{r.ClassName};{r.GetAttribute("style")};{r.QuerySelectorAll("input[disabled], [aria-disabled=true]").Length}"));
        var plain = Rows();

        component.Render(parameters => Set(parameters, true));
        Assert.AreNotEqual(plain, Rows());

        component.Render(parameters => Set(parameters, false));
        Assert.AreEqual(plain, Rows());
    }

    [TestMethod]
    public void LoadingTemplateReplacesTheBuiltInSpinner()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(b => b.AddMarkupContent(0, "<span class=\"my-loader\">Fetching…</span>")));
        });

        component.Find(".bit-dtg-loading .my-loader");
        Assert.AreEqual(0, component.FindAll(".bit-dtg-spinner").Count);
        Assert.AreEqual("true", component.Find(".bit-dtg-table").GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void CellTooltipsCarryTheFullValueAndRespectPerColumnOptOut()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "ShowTooltip", (bool?)false);
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.ShowCellTooltips, true);
        });

        var cells = component.FindAll(".bit-dtg-body > .bit-dtg-row")[0].QuerySelectorAll(".bit-dtg-cell");
        Assert.AreEqual("Banana", cells[0].GetAttribute("title"));
        Assert.IsNull(cells[1].GetAttribute("title"), "a column can opt out of the grid-level tooltips");
    }

    // ------------------------------------------------------------- Selection

    [TestMethod]
    public void ShiftClickSelectsTheRangeFromTheLastClickedRow()
    {
        IReadOnlyList<TestRow> selected = [];
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> s) => selected = s);
        });

        var boxes = component.FindAll(".bit-dtg-cell-select input");
        boxes[0].Change(true);
        CollectionAssert.AreEqual(new[] { 1 }, selected.Select(r => r.Id).OrderBy(i => i).ToArray());

        // Shift is read on mousedown, which precedes the change event carrying the new value.
        var third = component.FindAll(".bit-dtg-cell-select input")[2];
        third.MouseDown(new MouseEventArgs { ShiftKey = true });
        third.Change(true);

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, selected.Select(r => r.Id).OrderBy(i => i).ToArray());
    }

    [TestMethod]
    public void ShiftFlagDoesNotLeakIntoTheNextPlainClick()
    {
        IReadOnlyList<TestRow> selected = [];
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> s) => selected = s);
        });

        var boxes = component.FindAll(".bit-dtg-cell-select input");
        boxes[0].MouseDown(new MouseEventArgs { ShiftKey = true });
        boxes[0].Change(true);

        // No modifier this time: only the clicked row may be added.
        var fifth = component.FindAll(".bit-dtg-cell-select input")[4];
        fifth.MouseDown(new MouseEventArgs());
        fifth.Change(true);

        CollectionAssert.AreEqual(new[] { 1, 5 }, selected.Select(r => r.Id).OrderBy(i => i).ToArray());
    }

    [TestMethod]
    public void AnAbandonedShiftMouseDownDoesNotArmALaterSelection()
    {
        IReadOnlyList<TestRow> selected = [];
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> s) => selected = s);
        });

        component.FindAll(".bit-dtg-cell-select input")[0].Change(true);

        // A Shift+mousedown released away from the checkbox never produces a change event, so the
        // modifier it captured must not survive to arm the next selection - here a keyboard one, which
        // isn't preceded by a mousedown of its own that would otherwise overwrite it.
        component.FindAll(".bit-dtg-cell-select input")[4].MouseDown(new MouseEventArgs { ShiftKey = true });

        FirstCellOfRow(component, 2).KeyDown(new KeyboardEventArgs { Key = " " });

        CollectionAssert.AreEqual(new[] { 1, 3 }, selected.Select(r => r.Id).OrderBy(i => i).ToArray());
    }

    private static IElement FirstCellOfRow(IRenderedComponent<BitDataGrid<TestRow>> component, int rowIndex)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row")[rowIndex]
            .QuerySelector(".bit-dtg-cell:not(.bit-dtg-cell-select)")!;

    [TestMethod]
    public void ShiftSpaceExtendsTheSelectionFromTheKeyboard()
    {
        IReadOnlyList<TestRow> selected = [];
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> s) => selected = s);
        });

        FirstCellOfRow(component, 0).KeyDown(new KeyboardEventArgs { Key = " " });
        FirstCellOfRow(component, 2).KeyDown(new KeyboardEventArgs { Key = " ", ShiftKey = true });

        CollectionAssert.AreEqual(new[] { 1, 2, 3 }, selected.Select(r => r.Id).OrderBy(i => i).ToArray());
    }

    [TestMethod]
    public void CtrlAAndSpaceDriveSelectionFromTheKeyboard()
    {
        IReadOnlyList<TestRow> selected = [];
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> s) => selected = s);
        });

        var cell = component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell:not(.bit-dtg-cell-select)");
        cell.KeyDown(new KeyboardEventArgs { Key = " " });
        CollectionAssert.AreEqual(new[] { 1 }, selected.Select(r => r.Id).ToArray());

        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell:not(.bit-dtg-cell-select)")
            .KeyDown(new KeyboardEventArgs { Key = "a", CtrlKey = true });
        CollectionAssert.AreEqual(new[] { 1, 2, 3, 4, 5 }, selected.Select(r => r.Id).OrderBy(i => i).ToArray());
    }

    [TestMethod]
    public async Task SelectAllAndClearSelectionCoverTheWholeView()
    {
        IReadOnlyList<TestRow> selected = [];
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> s) => selected = s);
        });

        // The header checkbox covers the page; SelectAllAsync covers every row of the view.
        await component.InvokeAsync(() => component.Instance.SelectAllAsync());
        Assert.AreEqual(5, selected.Count);

        await component.InvokeAsync(() => component.Instance.ClearSelectionAsync());
        Assert.AreEqual(0, selected.Count);
    }

    [TestMethod]
    public void MultipleSelectionIsAnnouncedThroughAriaMultiselectable()
    {
        var single = RenderGrid(configure: parameters => parameters.Add(p => p.SelectionMode, BitSelectionMode.Single));
        Assert.IsNull(single.Find(".bit-dtg-table").GetAttribute("aria-multiselectable"));

        var multiple = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.CellNavigation, true);
        });
        Assert.AreEqual("true", multiple.Find(".bit-dtg-table").GetAttribute("aria-multiselectable"));

        // A table may not carry it: without cell navigation the grid is one, and its rows tell the selection through
        // aria-selected and their checkboxes.
        var table = RenderGrid(configure: parameters => parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple));
        Assert.AreEqual("table", table.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.IsNull(table.Find(".bit-dtg-table").GetAttribute("aria-multiselectable"));
        Assert.AreEqual("false", table.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("aria-selected"));
        Assert.IsNotNull(table.Find(".bit-dtg-body .bit-dtg-cell-select input[type=checkbox]"));
    }

    // ------------------------------------------------------------ Clipboard

    [TestMethod]
    public async Task ClipboardCopyWritesTheSelectedRowsAsTabSeparatedText()
    {
        using var invariant = UseInvariantCulture();
        Context.JSInterop.Setup<bool>("BitBlazorUI.DataGrid.copyToClipboard", _ => true).SetResult(true);

        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.ClipboardCopy, true);
            parameters.Add(p => p.SelectedItems, new List<TestRow> { items[0], items[2] });
        });

        var copied = 0;
        await component.InvokeAsync(async () => copied = await component.Instance.CopyToClipboardAsync());

        Assert.AreEqual(2, copied);
        var payload = (string)Context.JSInterop.Invocations["BitBlazorUI.DataGrid.copyToClipboard"].Single().Arguments[0]!;
        Assert.AreEqual("Name\tPrice\r\nBanana\t2.5\r\nCherry\t10\r\n", payload);
    }

    [TestMethod]
    public async Task ClipboardCopyFallsBackToTheFocusedRowAndReportsFailure()
    {
        using var invariant = UseInvariantCulture();
        Context.JSInterop.Setup<bool>("BitBlazorUI.DataGrid.copyToClipboard", _ => true).SetResult(false);

        var items = CreateRows();
        var component = RenderGrid(items, parameters => parameters.Add(p => p.ClipboardCopy, true));

        var copied = -1;
        await component.InvokeAsync(async () => copied = await component.Instance.CopyToClipboardAsync(items[1]));

        Assert.AreEqual(0, copied, "a clipboard the browser refused must be reported as nothing copied");
        var payload = (string)Context.JSInterop.Invocations["BitBlazorUI.DataGrid.copyToClipboard"].Single().Arguments[0]!;
        StringAssert.Contains(payload, "Apple\t-5");
    }

    // --------------------------------------------------------------- Export

    [TestMethod]
    public void ExportableAndExportValueDecideWhatTheCsvCarries()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "Exportable", (bool?)false);
            builder.CloseComponent();
            // A template-only column has nothing to export until ExportValue supplies it.
            builder.OpenComponent<BitDataGridColumn<TestRow>>(5);
            builder.AddComponentParameter(6, "ColumnId", "double");
            builder.AddComponentParameter(7, "Title", "Double");
            builder.AddComponentParameter(8, "ExportValue", (Func<TestRow, object?>)(r => r.Price * 2));
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        var csv = component.Instance.ToCsv();
        StringAssert.StartsWith(csv, "Name,Double\r\n");
        StringAssert.Contains(csv, "Banana,5\r\n");
        Assert.IsFalse(csv.Contains("Price"), "an Exportable=false column must stay out of the file");
    }

    [TestMethod]
    public void CsvRowsEndWithCrLf()
    {
        var csv = RenderGrid().Instance.ToCsv();
        StringAssert.Contains(csv, "\r\n");
        Assert.AreEqual(6, csv.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length,
            "a header line plus one line per row");
    }

    [TestMethod]
    public async Task ExportValueLandsInExcelAsANativeNumber()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "ColumnId", "double");
            builder.AddComponentParameter(2, "Title", "Double");
            builder.AddComponentParameter(3, "ExportValue", (Func<TestRow, object?>)(r => r.Id * 2));
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        byte[] bytes = null!;
        await component.InvokeAsync(async () => bytes = await component.Instance.ToExcelAsync());
        using var stream = new System.IO.MemoryStream(bytes);
        using var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
        using var reader = new System.IO.StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        var sheet = reader.ReadToEnd();

        StringAssert.Contains(sheet, "<c><v>2</v></c>", "the computed value must be a native numeric cell");
        StringAssert.Contains(sheet, "<t xml:space=\"preserve\">Double</t>");
    }

    [TestMethod]
    public async Task ExportFileNameNamesTheDownloadedFiles()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.ExportFileName, "orders"));

        await component.InvokeAsync(() => component.Instance.ExportCsvAsync());

        var args = Context.JSInterop.Invocations["BitBlazorUI.DataGrid.download"].Single().Arguments;
        Assert.AreEqual("orders.csv", args[0]);
        // Excel decodes a BOM-less CSV with the system code page, so the download carries one.
        StringAssert.StartsWith((string)args[1]!, "﻿");
    }

    // ----------------------------------------------------- Toolbar buttons

    // Every button the toolbar has: Add row (Editable with a NewItemFactory), Clear filters (a filter on), the two
    // exports and Columns, in the order they render.
    private IRenderedComponent<BitDataGrid<TestRow>> RenderFullToolbar(Action<ComponentParameterCollectionBuilder<BitDataGrid<TestRow>>>? configure = null)
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.NewItemFactory, () => new TestRow());
            parameters.Add(p => p.ShowCsvExport, true);
            parameters.Add(p => p.ShowExcelExport, true);
            parameters.Add(p => p.ShowColumnChooser, true);
            configure?.Invoke(parameters);
        });

        component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "e")).GetAwaiter().GetResult();

        return component;
    }

    private static IReadOnlyList<IElement> ToolbarButtons(IRenderedComponent<BitDataGrid<TestRow>> component)
        => component.FindAll(".bit-dtg-toolbar .bit-dtg-btn");

    private static readonly string[] ToolbarTexts = ["+ Add", "Clear filters", "Export CSV", "Export Excel", "Columns"];

    [TestMethod]
    public void ToolbarButtonsShowTheirTextByDefault()
    {
        var component = RenderFullToolbar();

        var buttons = ToolbarButtons(component);
        CollectionAssert.AreEqual(ToolbarTexts, buttons.Select(b => b.TextContent.Replace("▾", "").Trim()).ToArray());
        Assert.AreEqual(0, component.FindAll(".bit-dtg-toolbar .bit-ttp").Count, "a button showing its text needs no tooltip");

        foreach (var button in buttons)
        {
            Assert.IsNull(button.QuerySelector("i"), "a text button gets no icon it was not given");
            Assert.IsFalse(button.ClassList.Contains("bit-dtg-btn-compact"));
        }

        // The visible text already names every button but Columns, whose name leaves its decorative arrow out.
        CollectionAssert.AreEqual(new[] { null, null, null, null, "Columns" }, buttons.Select(b => b.GetAttribute("aria-label")).ToArray());
        Assert.IsTrue(buttons[0].ClassList.Contains("bit-dtg-btn-primary"));
    }

    [TestMethod]
    public void ToolbarIconOnlyNamesEveryButtonWithItsLocalizedText()
    {
        var names = new[] { "Zeile hinzufügen", "Filter löschen", "CSV herunterladen", "Excel herunterladen", "Spalten" };
        var component = RenderFullToolbar(parameters =>
        {
            parameters.Add(p => p.ToolbarIconOnly, true);
            parameters.Add(p => p.Strings, new BitDataGridStrings
            {
                AddRowText = names[0],
                ClearFiltersText = names[1],
                ExportCsvText = names[2],
                ExportExcelText = names[3],
                ColumnsText = names[4],
            });
        });

        var buttons = ToolbarButtons(component);
        Assert.AreEqual(5, buttons.Count);

        var glyphs = new[] { "bit-icon--Add", "bit-icon-ex--ClearFilter", "bit-icon-ex--TextDocument", "bit-icon-ex--ExcelDocument", "bit-icon-ex--ColumnOptions" };
        for (var i = 0; i < buttons.Count; i++)
        {
            Assert.AreEqual(names[i], buttons[i].GetAttribute("aria-label"));
            Assert.IsNull(buttons[i].GetAttribute("title"), "the tooltip shows the name, to the keyboard and a touch as well");
            Assert.AreEqual(i == 4 ? "▾" : string.Empty, buttons[i].TextContent.Trim(), "the text is hidden");
            Assert.IsTrue(buttons[i].ClassList.Contains("bit-dtg-btn-compact"));

            // No icon was given, so the built-in glyph keeps the button from rendering empty - hidden from assistive tech.
            var glyph = buttons[i].QuerySelector("i.bit-dtg-btn-ico")!;
            Assert.IsNotNull(glyph);
            Assert.IsTrue(glyph.ClassList.Contains(glyphs[i]), glyph.ClassName);
            Assert.AreEqual("true", glyph.GetAttribute("aria-hidden"));

            // The tooltip around it shows the same text, and stays out of the accessibility tree that has it already.
            var tooltip = buttons[i].Closest(".bit-ttp")!;
            Assert.IsNotNull(tooltip);
            Assert.AreEqual(names[i], tooltip.QuerySelector("[role=tooltip]")!.TextContent.Trim());
            Assert.IsNull(tooltip.GetAttribute("aria-describedby"));
            Assert.IsNull(tooltip.GetAttribute("aria-labelledby"));
        }

        // Columns is still the disclosure of the chooser panel.
        Assert.AreEqual("false", buttons[4].GetAttribute("aria-expanded"));
        buttons[4].Click();
        var chooser = ToolbarButtons(component)[4];
        Assert.AreEqual("true", chooser.GetAttribute("aria-expanded"));
        Assert.IsNotNull(component.Find($"#{chooser.GetAttribute("aria-controls")}"));
    }

    [TestMethod]
    public void ToolbarIconsShowBesideTheTextOrInPlaceOfIt()
    {
        var component = RenderFullToolbar(parameters =>
        {
            parameters.Add(p => p.AddRowIcon, BitIconInfo.Mi("add_circle"));
            parameters.Add(p => p.ClearFiltersIconName, "FilterSolid");
            parameters.Add(p => p.CsvExportIconName, "Download");
            parameters.Add(p => p.ExcelExportIcon, BitIconInfo.Css("fa-solid fa-file-excel"));
            parameters.Add(p => p.ColumnChooserIconName, "TripleColumn");
        });

        var buttons = ToolbarButtons(component);
        CollectionAssert.AreEqual(ToolbarTexts, buttons.Select(b => b.TextContent.Replace("▾", "").Replace("add_circle", "").Trim()).ToArray());

        var icons = buttons.Select(b => b.QuerySelector("i.bit-dtg-btn-ico")!).ToArray();
        CollectionAssert.AreEqual(new[]
        {
            "bit-dtg-btn-ico material-icons",
            "bit-dtg-btn-ico bit-icon bit-icon--FilterSolid",
            "bit-dtg-btn-ico bit-icon bit-icon--Download",
            "bit-dtg-btn-ico fa-solid fa-file-excel",
            "bit-dtg-btn-ico bit-icon bit-icon--TripleColumn",
        }, icons.Select(i => i.ClassName).ToArray());

        // A ligature set names its glyph in the element's text, so it is written inside the icon, which its classes alone
        // would leave empty.
        Assert.AreEqual("add_circle", icons[0].TextContent);
        Assert.AreEqual(string.Empty, icons[1].TextContent);

        component.Render(parameters => parameters.Add(p => p.ToolbarIconOnly, true));

        buttons = ToolbarButtons(component);
        Assert.AreEqual("add_circle", buttons[0].QuerySelector("i.material-icons")!.TextContent);
        Assert.IsNotNull(buttons[2].QuerySelector("i.bit-icon--Download"));
        Assert.IsNull(buttons[2].QuerySelector(".bit-icon-ex--TextDocument"), "the given icon replaces the built-in glyph");
        Assert.AreEqual(string.Empty, buttons[2].TextContent.Trim());
        Assert.AreEqual("Export CSV", buttons[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void AnEmptyToolbarIconFallsBackToItsNameOrTheBuiltInGlyph()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowCsvExport, true);
            parameters.Add(p => p.ShowExcelExport, true);
            parameters.Add(p => p.CsvExportIcon, new BitIconInfo());
            parameters.Add(p => p.CsvExportIconName, "Download");
            parameters.Add(p => p.ExcelExportIcon, new BitIconInfo { Prefix = "fa-" });
        });

        var buttons = ToolbarButtons(component);

        // An instance naming no glyph is no icon: the name beside it is drawn, and a text button with nothing else shows none.
        Assert.AreEqual("bit-dtg-btn-ico bit-icon bit-icon--Download", buttons[0].QuerySelector("i")!.ClassName);
        Assert.IsNull(buttons[1].QuerySelector("i"));

        component.Render(parameters => parameters.Add(p => p.ToolbarIconOnly, true));

        // An icon-only button given an empty icon draws the built-in glyph rather than an empty square.
        buttons = ToolbarButtons(component);
        Assert.IsNotNull(buttons[0].QuerySelector("i.bit-icon--Download"));
        Assert.AreEqual("bit-dtg-btn-ico bit-icon-ex bit-icon-ex--ExcelDocument", buttons[1].QuerySelector("i")!.ClassName);
    }

    [TestMethod]
    public void TheToolbarIconsFollowTheirParameters()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowCsvExport, true);
            parameters.Add(p => p.ToolbarIconOnly, true);
            parameters.Add(p => p.CsvExportIconName, "Download");
        });

        component.Render(parameters => parameters.Add(p => p.CsvExportIconName, "CloudDownload"));
        Assert.IsNotNull(ToolbarButtons(component).Single().QuerySelector("i.bit-icon--CloudDownload"));

        component.Render(parameters => parameters.Add(p => p.CsvExportIconName, (string?)null));
        Assert.IsNotNull(ToolbarButtons(component).Single().QuerySelector("i.bit-icon-ex--TextDocument"));
    }

    [TestMethod]
    public void AnIconOnlyExportButtonStillExports()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowCsvExport, true);
            parameters.Add(p => p.ToolbarIconOnly, true);
            parameters.Add(p => p.ExportFileName, "orders");
        });

        ToolbarButtons(component).Single().Click();

        var args = Context.JSInterop.Invocations["BitBlazorUI.DataGrid.download"].Single().Arguments;
        Assert.AreEqual("orders.csv", args[0]);
    }

    [TestMethod]
    public void ADisabledGridDisablesItsIconOnlyToolbarButtons()
    {
        var component = RenderFullToolbar(parameters =>
        {
            parameters.Add(p => p.ToolbarIconOnly, true);
            parameters.Add(p => p.Disabled, true);
        });

        var buttons = ToolbarButtons(component);
        Assert.AreEqual(5, buttons.Count);

        foreach (var button in buttons)
        {
            Assert.IsTrue(button.HasAttribute("disabled"));
            Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
        }
    }

    // -------------------------------------------------------------- Sorting

    [TestMethod]
    public async Task ColumnComparerOverridesTheDefaultOrdering()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            // Orders by absolute value, which the default value comparer cannot express.
            builder.AddComponentParameter(4, "Comparer", (IComparer<object?>)new AbsComparer());
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Ascending));

        // |1| < |2.5| < |-5| < |7| < |10|
        CollectionAssert.AreEqual(new[] { "Elderberry", "Banana", "Apple", "Date", "Cherry" },
            FirstCellTexts(component).ToArray());
    }

    private sealed class AbsComparer : IComparer<object?>
    {
        public int Compare(object? x, object? y) => Math.Abs((double)(x ?? 0d)).CompareTo(Math.Abs((double)(y ?? 0d)));
    }

    // ------------------------------------------------------------- Grouping

    [TestMethod]
    public async Task GroupsInitiallyCollapsedAndExpandCollapseAllFlipEveryLevel()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.GroupsInitiallyCollapsed, true);
        });

        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));

        // Every row is its own group here; collapsed groups render headers but no rows.
        Assert.AreEqual(5, component.FindAll(".bit-dtg-group-row").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)").Count);

        await component.InvokeAsync(() => component.Instance.ExpandAllGroupsAsync());
        Assert.AreEqual(5, component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)").Count);

        await component.InvokeAsync(() => component.Instance.CollapseAllGroupsAsync());
        Assert.AreEqual(0, component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)").Count);
    }

    [TestMethod]
    public async Task ExpandAllGroupsSurvivesARegrouping()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.GroupsInitiallyCollapsed, true);
        });

        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));
        await component.InvokeAsync(() => component.Instance.ExpandAllGroupsAsync());
        await component.InvokeAsync(() => component.Instance.UngroupAsync("Name"));
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Price"));

        Assert.AreEqual(5, component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)").Count,
            "expand-all flips the default every group follows, including groups built later");
    }

    // --------------------------------------------------------- View events

    [TestMethod]
    public async Task ViewChangesAreReportedThroughTheirCallbacks()
    {
        IReadOnlyList<BitDataGridSortDescriptor>? sorts = null;
        IReadOnlyList<BitDataGridFilterDescriptor>? filters = null;
        IReadOnlyList<BitDataGridGroupDescriptor>? groups = null;
        var page = 0;

        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.OnSortChange, (IReadOnlyList<BitDataGridSortDescriptor> s) => sorts = s);
            parameters.Add(p => p.OnFilterChange, (IReadOnlyList<BitDataGridFilterDescriptor> f) => filters = f);
            parameters.Add(p => p.OnGroupChange, (IReadOnlyList<BitDataGridGroupDescriptor> g) => groups = g);
            parameters.Add(p => p.OnPageChange, (int p2) => page = p2);
        });

        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0].Click();
        Assert.AreEqual(1, sorts!.Count);
        Assert.AreEqual("Name", sorts![0].ColumnId);

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "e"));
        Assert.AreEqual(1, filters!.Count);

        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));
        Assert.AreEqual(1, groups!.Count);
        await component.InvokeAsync(() => component.Instance.ClearGroupsAsync());
        Assert.AreEqual(0, groups!.Count);

        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));
        Assert.AreEqual(2, page);

        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        Assert.AreEqual(0, filters!.Count);
    }

    [TestMethod]
    public async Task ASourceTurnedQueryableDropsTheGroupsAndDelegateSortsItCannotApply()
    {
        IReadOnlyList<BitDataGridSortDescriptor>? sorts = null;
        IReadOnlyList<BitDataGridGroupDescriptor>? groups = null;
        var rows = CreateRows();

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, rows);
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.OnSortChange, (IReadOnlyList<BitDataGridSortDescriptor> s) => sorts = s);
            parameters.Add(p => p.OnGroupChange, (IReadOnlyList<BitDataGridGroupDescriptor> g) => groups = g);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder =>
            {
                builder.AddContent(0, DefaultColumns());
                builder.AddContent(1, TemplateOnlyColumn("custom", row => row.Name));
            }));
        });

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Ascending));
        await component.InvokeAsync(() => component.Instance.SortByAsync("custom", BitDataGridSortDirection.Descending, additive: true));
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));
        Assert.AreEqual(2, sorts!.Count);
        Assert.AreEqual(1, groups!.Count);
        Assert.AreEqual(1, component.Instance.TotalPages);

        component.Render(parameters => parameters.Add(p => p.Items, rows.AsQueryable()));

        // A queryable source neither groups nor sorts by a delegate, so both go and are reported, the field-backed sort
        // stays, and the flat view pages again.
        Assert.AreEqual(1, sorts!.Count);
        Assert.AreEqual("Price", sorts![0].ColumnId);
        Assert.AreEqual(0, groups!.Count);
        Assert.AreEqual(3, component.Instance.TotalPages);
        Assert.AreEqual(2, FirstCellTexts(component).Count);
    }

    // ------------------------------------------------------------- View rows

    [TestMethod]
    public async Task GetViewItemsReturnsTheFilteredSortedRowsOfEveryPage()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.GreaterThan, 2.0));
        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));

        Assert.AreEqual(2, FirstCellTexts(component).Count, "the page holds two rows");
        CollectionAssert.AreEqual(new[] { "Cherry", "Date", "Banana" }, component.Instance.GetViewItems().Select(r => r.Name).ToList());
    }

    [TestMethod]
    public async Task OnViewChangeReportsTheViewOnlyWhenItsRowsChange()
    {
        var items = CreateRows();
        var views = new List<IReadOnlyList<TestRow>>();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.OnViewChange, (IReadOnlyList<TestRow> rows) => views.Add(rows));
        });

        Assert.AreEqual(1, views.Count, "the first view is reported");
        Assert.AreEqual(5, views[0].Count);

        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));
        component.Render(parameters => parameters.Add(p => p.Striped, false));
        Assert.AreEqual(1, views.Count, "neither another page nor a render of the parent changes the view");

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.GreaterThan, 2.0));
        Assert.AreEqual(2, views.Count);
        CollectionAssert.AreEqual(new[] { "Banana", "Cherry", "Date" }, views[1].Select(r => r.Name).ToList());

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));
        Assert.AreEqual(3, views.Count, "a new order is a new view");
        CollectionAssert.AreEqual(new[] { "Cherry", "Date", "Banana" }, views[2].Select(r => r.Name).ToList());

        // A row added to the same list in place reaches the view on the parent's next render.
        items.Add(new TestRow { Id = 6, Name = "Fig", Price = 20 });
        component.Render(parameters => parameters.Add(p => p.Striped, true));
        Assert.AreEqual(4, views.Count);
        CollectionAssert.AreEqual(new[] { "Fig", "Cherry", "Date", "Banana" }, views[3].Select(r => r.Name).ToList());
    }

    [TestMethod]
    public async Task ServerModeReadsTheWholeViewOnRequestAndRevealsOnlyLoadedRows()
    {
        BitDataGridReadRequest? lastRequest = null;
        var views = 0;
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
            {
                lastRequest = request;
                var rows = CreateRows();
                return Task.FromResult(new BitDataGridReadResult<TestRow>(
                    rows.Skip(request.Skip).Take(request.Take ?? rows.Count).ToList(), rows.Count));
            }));
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.OnViewChange, (IReadOnlyList<TestRow> _) => views++);
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });

        Assert.AreEqual(2, component.Instance.GetViewItems().Count, "only the loaded page is at hand synchronously");

        IReadOnlyList<TestRow> all = null!;
        await component.InvokeAsync(async () => all = await component.Instance.GetViewItemsAsync());
        Assert.AreEqual(5, all.Count);
        Assert.IsNull(lastRequest!.Take);
        Assert.AreEqual(0, views, "server mode holds only a window of the view, so it never reports one");

        var rows = CreateRows();
        var revealed = false;
        await component.InvokeAsync(async () => revealed = await component.Instance.RevealItemAsync(rows[1]));
        Assert.IsTrue(revealed, "a row of the loaded page can be revealed");

        await component.InvokeAsync(async () => revealed = await component.Instance.RevealItemAsync(rows[4]));
        Assert.IsFalse(revealed, "where an unloaded row is, only the server knows");
        Assert.AreEqual(1, component.Instance.CurrentPage);
    }

    [TestMethod]
    public async Task RevealItemAsyncGoesToThePageThatHoldsTheRowAndScrollsToIt()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        var revealed = false;
        await component.InvokeAsync(async () => revealed = await component.Instance.RevealItemAsync(items[3]));

        Assert.IsTrue(revealed);
        Assert.AreEqual(2, component.Instance.CurrentPage);
        CollectionAssert.AreEqual(new[] { "Cherry", "Date" }, FirstCellTexts(component).ToList());
        var args = Context.JSInterop.Invocations["BitBlazorUI.DataGrid.revealRow"].Single().Arguments;
        Assert.AreEqual(5, args[1], "the header row, then the fourth row of the view");
        Assert.AreEqual(-1, args[2], "a row that is not virtualized is rendered, so no position is needed");

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "an"));
        await component.InvokeAsync(async () => revealed = await component.Instance.RevealItemAsync(items[3]));
        Assert.IsFalse(revealed, "a row the filter leaves out is not in the view");
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.DataGrid.revealRow"].Count);
    }

    [TestMethod]
    public async Task RevealItemAsyncPassesTheRowsPlaceInAVirtualizedBody()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.Height, "200px");
        });

        await component.InvokeAsync(() => component.Instance.RevealItemAsync(items[4]));

        var args = Context.JSInterop.Invocations["BitBlazorUI.DataGrid.revealRow"].Single().Arguments;
        Assert.AreEqual(4, args[2]);
        Assert.AreEqual(36f, args[3]);
    }

    [TestMethod]
    public async Task RevealItemAsyncOpensTheCollapsedGroupsTheRowIsIn()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.GroupsInitiallyCollapsed, true);
        });
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));
        Assert.AreEqual(0, component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)").Count);

        await component.InvokeAsync(() => component.Instance.RevealItemAsync(items[2]));

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)");
        Assert.AreEqual(1, rows.Count, "only the group holding the row opens");
        Assert.AreEqual("Cherry", rows[0].QuerySelector(".bit-dtg-cell")!.TextContent.Trim());
    }

    [TestMethod]
    public async Task RevealItemAsyncExpandsTheTreeBranchesTheRowIsUnder()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        var leaf = new TreeNode { Id = 111, Name = "leaf" };
        var roots = new List<TreeNode>
        {
            new()
            {
                Id = 1, Name = "root",
                Children = [new() { Id = 11, Name = "branch", Children = [leaf] }, new() { Id = 12, Name = "other" }],
            },
        };
        var component = RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, roots);
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.ChildrenSelector, (Func<TreeNode, IEnumerable<TreeNode>?>)(n => n.Children));
            parameters.Add(p => p.ChildContent, columns);
        });
        Assert.AreEqual(1, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count);

        var revealed = false;
        await component.InvokeAsync(async () => revealed = await component.Instance.RevealItemAsync(leaf));

        Assert.IsTrue(revealed);
        Assert.AreEqual(4, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count, "root, branch, leaf and branch's sibling");

        await component.InvokeAsync(async () => revealed = await component.Instance.RevealItemAsync(new TreeNode { Id = 99 }));
        Assert.IsFalse(revealed, "a node that is not in the tree");
    }

    [TestMethod]
    public async Task OnViewChangeTellsRowsApartByKeyRatherThanByInstance()
    {
        // Every read of the source makes new instances of the same rows, the way an untracked EF query does.
        IQueryable<TestRow> Source() => CreateRows().AsQueryable().Select(r => new TestRow { Id = r.Id, Name = r.Name, Price = r.Price });
        var views = 0;
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, Source());
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.OnViewChange, (IReadOnlyList<TestRow> _) => views++);
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });
        Assert.AreEqual(1, views, "the first view is reported once, however many columns register after it");

        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));
        await component.InvokeAsync(() => component.Instance.SetPageSizeAsync(3));
        component.Render(parameters => parameters.Add(p => p.Items, Source()));
        Assert.AreEqual(1, views, "another page, another page size or new instances of the same rows are not a new view");

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));
        Assert.AreEqual(2, views);
    }

    [TestMethod]
    public void OnViewChangeHandsOverAReadOnlyListAndTellsAHandlerBoundAgain()
    {
        var views = new List<IReadOnlyList<TestRow>>();
        Action<IReadOnlyList<TestRow>> handler = rows => views.Add(rows);
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.OnViewChange, handler));

        Assert.AreEqual(1, views.Count);
        Assert.ThrowsExactly<NotSupportedException>(() => ((IList<TestRow>)views[0])[0] = new TestRow(),
            "the list the grid compares the next view with cannot be changed by the handler");

        component.Render(parameters => parameters.Add(p => p.OnViewChange, default(EventCallback<IReadOnlyList<TestRow>>)));
        component.Render(parameters => parameters.Add(p => p.OnViewChange, handler));

        Assert.AreEqual(2, views.Count, "a handler bound again is told the view it has not seen");
        Assert.AreEqual(5, views[1].Count);
    }

    [TestMethod]
    public void OnViewChangeWalksASelfReferencingTreeOnce()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        var root = new TreeNode { Id = 1, Name = "root" };
        root.Children = [new() { Id = 2, Name = "child", Children = [root] }];
        IReadOnlyList<TreeNode>? view = null;

        RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, new List<TreeNode> { root });
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.ChildrenSelector, (Func<TreeNode, IEnumerable<TreeNode>?>)(n => n.Children));
            parameters.Add(p => p.OnViewChange, (IReadOnlyList<TreeNode> rows) => view = rows);
            parameters.Add(p => p.ChildContent, columns);
        });

        CollectionAssert.AreEqual(new[] { "root", "child" }, view!.Select(n => n.Name).ToList(), "the root beneath its child is the cycle, not a row");
    }

    [TestMethod]
    public void OnViewChangeReportsTheChildrenALazyTreeLoadsButNotABranchOpeningOrClosing()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        var views = new List<IReadOnlyList<TreeNode>>();
        var component = RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, new List<TreeNode> { new() { Id = 1, Name = "root", IsFolder = true } });
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.HasChildrenSelector, (Func<TreeNode, bool>)(n => n.IsFolder));
            parameters.Add(p => p.ChildrenProvider, (Func<TreeNode, Task<IEnumerable<TreeNode>?>>)(_ =>
                Task.FromResult<IEnumerable<TreeNode>?>(new[] { new TreeNode { Id = 11, Name = "child" } })));
            parameters.Add(p => p.OnViewChange, (IReadOnlyList<TreeNode> rows) => views.Add(rows));
            parameters.Add(p => p.ChildContent, columns);
        });
        Assert.AreEqual(1, views.Count);

        component.Find(".bit-dtg-tree-toggle").Click();
        component.WaitForAssertion(() => Assert.AreEqual(2, views.Count));
        Assert.AreEqual(2, views[1].Count, "the loaded child joins the view");

        component.Find(".bit-dtg-tree-toggle").Click();
        component.WaitForAssertion(() => Assert.AreEqual(1, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count));
        Assert.AreEqual(2, views.Count, "a collapsed branch is still in the view");
    }

    [TestMethod]
    public async Task GetViewItemsAsyncReadsWithATokenTheCallerAndTheGridsDisposalCancel()
    {
        var tokens = new List<CancellationToken>();
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(request =>
            {
                if (request.Take is not null) return Task.FromResult(new BitDataGridReadResult<TestRow>(CreateRows().Take(2).ToList(), 5));
                // A read of the whole view that is still running.
                tokens.Add(request.CancellationToken);
                return new TaskCompletionSource<BitDataGridReadResult<TestRow>>().Task;
            }));
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });

        using var cts = new CancellationTokenSource();
        await component.InvokeAsync(() => { _ = component.Instance.GetViewItemsAsync(cts.Token); });
        await component.InvokeAsync(() => { _ = component.Instance.GetViewItemsAsync(); });
        Assert.AreEqual(2, tokens.Count);

        cts.Cancel();
        Assert.IsTrue(tokens[0].IsCancellationRequested, "the caller's token reaches the provider");
        Assert.IsFalse(tokens[1].IsCancellationRequested);

        await component.InvokeAsync(async () => await component.Instance.DisposeAsync());
        Assert.IsTrue(tokens[1].IsCancellationRequested, "a read still running goes with the grid");
    }

    // ------------------------------------------------------- Column auto-fit

    [TestMethod]
    public async Task AutoFitSizesTheColumnToItsMeasuredContent()
    {
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(240d);

        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));

        await component.InvokeAsync(() => component.Instance.AutoFitColumnAsync("Name"));

        var template = component.Find(".bit-dtg-table").GetAttribute("style");
        StringAssert.Contains(template, "240px", "the measured width must become the column's track");
    }

    // The second press of a double click on a handle fits the column, read off the press's click count: the press opens
    // the drag overlay, which takes the release - and the dblclick with it - wherever it renders before the button is up.
    [TestMethod]
    public void AutoFitRunsOnTheSecondPressOfADoubleClickOnTheResizeHandle()
    {
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(240d);

        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));
        var measures = () => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.measureColumnContentWidth");

        component.Find(".bit-dtg-resizer").MouseDown(new MouseEventArgs { Detail = 1, Button = 0 });
        Assert.AreEqual(0, measures());

        component.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 100, Detail = 2 });
        component.Find(".bit-dtg-resizer").MouseDown(new MouseEventArgs { Detail = 2, Button = 0 });

        Assert.AreEqual(1, measures());
        StringAssert.Contains(component.Find(".bit-dtg-table").GetAttribute("style"), "240px");
        Assert.AreEqual(0, component.FindAll(".bit-dtg-resize-overlay").Count, "the press of a double click starts no drag");
    }

    // Over a fast link the overlay of the first press can reach the browser before that press is released, and it goes
    // away only a round trip after the release: the second press then lands on the overlay rather than on the handle -
    // on the overlay the grid has already taken down by the time that press reaches it, through the handler it had.
    [TestMethod]
    public async Task AutoFitRunsOnTheSecondPressOfADoubleClickThatLandsOnTheDragOverlay()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(false);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.getWidth", _ => true).SetResult(150);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(240d);

        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));
        var measures = () => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.measureColumnContentWidth");
        var overlayPress = OverlayMouseDown(component);

        component.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 100 });
        component.Find(".bit-dtg-resizer").MouseDown(new MouseEventArgs { Detail = 1, Button = 0 });

        // The pointer shakes a pixel between the two presses, which is still a double click, and the release of the first
        // press lands on the overlay, which the grid takes down.
        component.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = 101 });
        component.Find(".bit-dtg-resize-overlay").PointerUp();
        Assert.AreEqual(0, component.FindAll(".bit-dtg-resize-overlay").Count);

        await component.InvokeAsync(() => overlayPress(new MouseEventArgs { Detail = 2, Button = 0 }));

        Assert.AreEqual(1, measures());
        StringAssert.Contains(component.Find(".bit-dtg-table").GetAttribute("style"), "240px");
        Assert.AreEqual(0, component.FindAll(".bit-dtg-resize-overlay").Count, "the double click leaves no drag behind");
    }

    // A column whose handle is gone by the time the second press reaches the overlay - the grid turned off resizing in
    // between - is fitted by no press, as the press of its handle could not have reached it either.
    [TestMethod]
    public async Task AutoFitIgnoresADoubleClickOnTheDragOverlayOfAColumnNoLongerResizable()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(false);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.getWidth", _ => true).SetResult(150);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(240d);

        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));
        var measures = () => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.measureColumnContentWidth");
        var overlayPress = OverlayMouseDown(component);

        component.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 100 });
        component.Find(".bit-dtg-resizer").MouseDown(new MouseEventArgs { Detail = 1, Button = 0 });
        component.Find(".bit-dtg-resize-overlay").PointerUp();

        component.Render(parameters => parameters.Add(p => p.Resizable, false));
        Assert.AreEqual(0, component.FindAll(".bit-dtg-resizer").Count);

        await component.InvokeAsync(() => overlayPress(new MouseEventArgs { Detail = 2, Button = 0 }));

        Assert.AreEqual(0, measures());
    }

    // The handler of the drag overlay's mousedown, which a press on an overlay the grid has already taken down still
    // reaches (the browser holds the handler until the render that removed it has arrived) and bUnit no longer can.
    private static Func<MouseEventArgs, Task> OverlayMouseDown(IRenderedComponent<BitDataGrid<TestRow>> component)
    {
        return typeof(BitDataGrid<TestRow>).GetMethod("OnResizeOverlayMouseDownAsync", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic)!
                                           .CreateDelegate<Func<MouseEventArgs, Task>>(component.Instance);
    }

    // A double click that starts on the overlay - a cell double-clicked under an overlay a slow link keeps up after a
    // click on a handle - pairs its presses with each other, not with the handle's.
    [TestMethod]
    public void AutoFitIgnoresADoubleClickWhoseFirstPressLandsOnTheDragOverlay()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(false);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.getWidth", _ => true).SetResult(150);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(240d);

        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));
        var measures = () => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.measureColumnContentWidth");

        component.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 100 });
        component.Find(".bit-dtg-resizer").MouseDown(new MouseEventArgs { Detail = 1, Button = 0 });

        component.Find(".bit-dtg-resize-overlay").MouseDown(new MouseEventArgs { Detail = 1, Button = 0 });
        component.Find(".bit-dtg-resize-overlay").MouseDown(new MouseEventArgs { Detail = 2, Button = 0 });

        Assert.AreEqual(0, measures());
    }

    // A press that has dragged the edge is no first press of a double click: a double click under the overlay the drag
    // leaves up for a round trip fits nothing.
    [TestMethod]
    public void AutoFitIgnoresADoubleClickOnTheDragOverlayAfterADrag()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(false);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.getWidth", _ => true).SetResult(150);
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(240d);

        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Resizable, true));
        var measures = () => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.measureColumnContentWidth");

        component.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 100 });
        component.Find(".bit-dtg-resizer").MouseDown(new MouseEventArgs { Detail = 1, Button = 0 });

        component.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = 160 });
        component.Find(".bit-dtg-resize-overlay").MouseDown(new MouseEventArgs { Detail = 2, Button = 0 });

        Assert.AreEqual(0, measures());
    }

    [TestMethod]
    public async Task AutoFitStaysWithinTheColumnsWidthBounds()
    {
        Context.JSInterop.Setup<double>("BitBlazorUI.DataGrid.measureColumnContentWidth", _ => true).SetResult(1000d);

        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "MaxWidth", (int?)180);
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.Resizable, true);
        });

        await component.InvokeAsync(() => component.Instance.AutoFitColumnAsync("Name"));

        StringAssert.Contains(component.Find(".bit-dtg-table").GetAttribute("style"), "180px");
    }

    // --------------------------------------------------- Blank filter operators

    [TestMethod]
    public void BlankOperatorsFilterWithoutAValueAndHideTheEditor()
    {
        var rows = CreateRows();
        rows[2].Name = string.Empty;

        var component = RenderGrid(rows, parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterOperators, true);
        });

        var operators = component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0]
            .QuerySelectorAll("option").Select(o => o.GetAttribute("value")).ToList();
        CollectionAssert.Contains(operators, "IsEmpty");
        CollectionAssert.Contains(operators, "IsNotEmpty");

        // Choosing a value-less operator applies immediately - there is no value left to enter.
        component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0].Change("IsEmpty");

        CollectionAssert.AreEqual(new[] { "" }, FirstCellTexts(component).ToArray());
        // The Price column keeps its own editor; only the column that took the blank operator loses one.
        var nameCell = component.FindAll(".bit-dtg-filter-row .bit-dtg-hcell")[0];
        Assert.AreEqual(0, nameCell.QuerySelectorAll(".bit-dtg-filter-input").Length,
            "a value-less operator must not leave an editor that collects nothing");

        component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0].Change("IsNotEmpty");
        Assert.AreEqual(4, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public void SwitchingAwayFromABlankOperatorClearsTheFilter()
    {
        var rows = CreateRows();
        rows[2].Name = string.Empty;

        var component = RenderGrid(rows, parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterOperators, true);
        });

        component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0].Change("IsEmpty");
        Assert.AreEqual(1, component.Instance.ActiveFilters.Count);

        // No text was ever typed, so the descriptor has nothing to re-apply under the new operator.
        component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0].Change("Contains");
        Assert.AreEqual(0, component.Instance.ActiveFilters.Count);
        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public async Task ClearingFiltersAlsoResetsTheChosenOperators()
    {
        var rows = CreateRows();
        rows[2].Name = string.Empty;

        var component = RenderGrid(rows, parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterOperators, true);
        });

        component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0].Change("IsEmpty");
        Assert.AreEqual(1, FirstCellTexts(component).Count);

        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());

        // A value-less operator left selected would show a criterion that is no longer applied, with no
        // editor to type into - so clearing the filters resets the operator to the column's default too.
        Assert.AreEqual("Contains", component.FindAll(".bit-dtg-filter-row .bit-dtg-filter-op")[0].GetAttribute("value"));
        var nameCell = component.FindAll(".bit-dtg-filter-row .bit-dtg-hcell")[0];
        Assert.AreEqual(1, nameCell.QuerySelectorAll(".bit-dtg-filter-input").Length);
        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    // ------------------------------------------------------------- Tree ARIA

    [TestMethod]
    public void TreeModeReportsItselfAsATreegridWithLevelledRows()
    {
        var child = new TestRow { Id = 10, Name = "Child", Price = 1 };
        var root = new TestRow { Id = 1, Name = "Root", Price = 2 };
        var children = new Dictionary<int, List<TestRow>> { [1] = [child] };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, new List<TestRow> { root });
            parameters.Add(p => p.ChildContent, DefaultColumns());
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
            parameters.Add(p => p.ChildrenSelector, (Func<TestRow, IEnumerable<TestRow>?>)(r =>
                children.TryGetValue(r.Id, out var c) ? c : null));
        });

        Assert.AreEqual("treegrid", component.Find(".bit-dtg-table").GetAttribute("role"));

        var rootRow = component.Find(".bit-dtg-body > .bit-dtg-row");
        Assert.AreEqual("1", rootRow.GetAttribute("aria-level"));
        Assert.AreEqual("false", rootRow.GetAttribute("aria-expanded"),
            "a collapsed node must report its expandable state on the row itself");

        component.Find(".bit-dtg-tree-toggle").Click();

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        Assert.AreEqual("true", rows[0].GetAttribute("aria-expanded"));
        Assert.AreEqual("2", rows[1].GetAttribute("aria-level"));
        Assert.IsNull(rows[1].GetAttribute("aria-expanded"), "a leaf must not advertise an expandable state");
    }

    [TestMethod]
    public void FlatGridIsNoTreegridAndHasNoRowLevels()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.CellNavigation, true));

        Assert.AreEqual("grid", component.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.IsNull(component.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("aria-level"));

        var table = RenderGrid();

        Assert.AreEqual("table", table.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.IsNull(table.Find(".bit-dtg-body > .bit-dtg-row").GetAttribute("aria-level"));
    }

    // ------------------------------------------------------- Table or grid

    // The grid role promises the keyboard of the ARIA grid pattern, a cell that takes the focus and arrow keys that move
    // it; a grid none of whose cells can be focused is a table, whose rows, headers and cells a screen reader walks with
    // its own table commands.
    [TestMethod]
    public void AGridNoCellOfWhichTakesTheFocusIsATable()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.ShowRowNumbers, true);
            parameters.Add(p => p.Filterable, true);
        });
        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[1].Click();

        var table = component.Find(".bit-dtg-table");
        Assert.AreEqual("table", table.GetAttribute("role"));
        Assert.AreEqual("7", table.GetAttribute("aria-rowcount"), "a header row, a filter row and five data rows");
        Assert.IsNotNull(table.GetAttribute("aria-colcount"));
        Assert.AreEqual(0, component.FindAll("[role=gridcell]").Count, "no cell of a table is a grid cell");
        Assert.AreEqual(0, component.FindAll("[tabindex='0'][role=cell], [tabindex='-1'][role=cell]").Count, "and none takes the focus");

        var headers = component.FindAll(".bit-dtg-header-row > [role=columnheader]");
        Assert.IsTrue(headers.Count > 0);
        Assert.AreEqual(1, headers.Count(h => h.GetAttribute("aria-sort") == "ascending"), "a table's column header carries its sort as well");

        var firstRow = component.Find(".bit-dtg-body > .bit-dtg-row");
        Assert.IsTrue(firstRow.QuerySelectorAll(":scope > [aria-colindex]").All(c => c.GetAttribute("role") == "cell"),
            "the row number, the checkbox and every data cell of a row");
        var filterCells = component.FindAll(".bit-dtg-filter-row > [aria-colindex]");
        Assert.IsTrue(filterCells.Count > 0 && filterCells.All(c => c.GetAttribute("role") == "cell"));
    }

    [TestMethod]
    [DataRow("CellNavigation")]
    [DataRow("Single selection")]
    [DataRow("Cell editing")]
    public void AGridWhoseCellsTakeTheFocusStaysAGrid(string by)
    {
        var component = RenderGrid(configure: parameters =>
        {
            switch (by)
            {
                case "CellNavigation":
                    parameters.Add(p => p.CellNavigation, true);
                    break;
                case "Single selection":
                    parameters.Add(p => p.SelectionMode, BitSelectionMode.Single);
                    break;
                case "Cell editing":
                    parameters.Add(p => p.Editable, true);
                    parameters.Add(p => p.EditMode, BitDataGridEditMode.Cell);
                    break;
            }
        });

        Assert.AreEqual("grid", component.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.AreEqual(0, component.FindAll("[role=cell]").Count);
        Assert.AreEqual(1, component.FindAll("[role=gridcell][tabindex='0']").Count, "one cell is the grid's tab stop");
    }

    // A detail row is no reason for the grid role: the toggle column's button says whether the detail is open, and a row
    // that opens it on a click is no cell taking the focus either.
    [TestMethod]
    public void AGridWithDetailRowsIsATableToo()
    {
        var toggled = RenderGrid(configure: parameters =>
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}"))));

        Assert.AreEqual("table", toggled.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.AreEqual("cell", toggled.Find(".bit-dtg-body .bit-dtg-cell-detail").GetAttribute("role"));
        Assert.AreEqual("false", toggled.Find(".bit-dtg-body .bit-dtg-cell-detail button").GetAttribute("aria-expanded"));

        var rowClick = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
        });

        Assert.AreEqual("table", rowClick.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.AreEqual(0, rowClick.FindAll("[role=gridcell]").Count);
    }

    [TestMethod]
    public void TheRoleFollowsCellNavigationAsItChanges()
    {
        var component = RenderGrid();
        Assert.AreEqual("table", component.Find(".bit-dtg-table").GetAttribute("role"));

        component.Render(parameters => parameters.Add(p => p.CellNavigation, true));
        Assert.AreEqual("grid", component.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.AreEqual(0, component.FindAll("[role=cell]").Count);

        component.Render(parameters => parameters.Add(p => p.CellNavigation, false));
        Assert.AreEqual("table", component.Find(".bit-dtg-table").GetAttribute("role"));
        Assert.AreEqual(0, component.FindAll("[role=gridcell]").Count);
    }

    // -------------------------------------------------------- Multi-sorting

    [TestMethod]
    public void ShiftClickAddsToTheSortLikeCtrlClick()
    {
        var component = RenderGrid();

        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0].Click();
        component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[1]
            .Click(new MouseEventArgs { ShiftKey = true });

        var sorts = component.Instance.ActiveSorts;
        Assert.AreEqual(2, sorts.Count, "Shift+click must extend the sort rather than replace it");
        CollectionAssert.AreEqual(new[] { "Name", "Price" }, sorts.Select(s => s.ColumnId).ToArray());
    }

    // ------------------------------------------------------- Range filtering

    [TestMethod]
    public async Task ApplyRangeFilterKeepsBothBoundsAsOrdinaryDescriptors()
    {
        var component = RenderGrid();

        await component.InvokeAsync(() => component.Instance.ApplyRangeFilterAsync("Price", 1d, 7d));

        // Half-open: 1 and 2.5 are in, 7 and 10 are out, -5 is below the lower bound.
        CollectionAssert.AreEqual(new[] { "Banana", "Elderberry" }, FirstCellTexts(component).OrderBy(t => t).ToArray());

        var filters = component.Instance.ActiveFilters;
        Assert.AreEqual(2, filters.Count, "a range must travel as two ordinary comparisons");
        CollectionAssert.AreEqual(
            new[] { BitDataGridFilterOperator.GreaterThanOrEqual, BitDataGridFilterOperator.LessThan },
            filters.Select(f => f.Operator).ToArray());

        // A missing bound clears the column instead of applying half a range.
        await component.InvokeAsync(() => component.Instance.ApplyRangeFilterAsync("Price", null, null));
        Assert.AreEqual(0, component.Instance.ActiveFilters.Count);
        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public async Task RestoringStateDoesNotEchoBackThroughTheChangeCallbacks()
    {
        var sortReports = 0;
        var component = RenderGrid(configure: parameters =>
            parameters.Add(p => p.OnSortChange, (IReadOnlyList<BitDataGridSortDescriptor> _) => sortReports++));

        await component.InvokeAsync(() => component.Instance.SortByAsync("Price", BitDataGridSortDirection.Descending));
        Assert.AreEqual(1, sortReports);

        var state = component.Instance.GetState();
        await component.InvokeAsync(() => component.Instance.ClearSortsAsync());
        Assert.AreEqual(2, sortReports);

        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(state));
        Assert.AreEqual(2, sortReports, "a restore must not feed a persistence handler the state it just supplied");
        Assert.AreEqual(1, component.Instance.ActiveSorts.Count);
    }

    // ------------------------------------------------------- Accessible name

    [TestMethod]
    public void GridCarriesAnAccessibleNameAndAriaLabelOverridesIt()
    {
        var component = RenderGrid();
        Assert.AreEqual("Data grid", component.Find(".bit-dtg-table").GetAttribute("aria-label"),
            "a role=grid element needs a name for assistive tech to announce it");

        component = RenderGrid(configure: parameters => parameters.Add(p => p.AriaLabel, "Products"));
        Assert.AreEqual("Products", component.Find(".bit-dtg-table").GetAttribute("aria-label"));
    }

    // ---------------------------------------------------------- Text wrapping

    [TestMethod]
    public void WrapCellTextWrapsEveryColumnAndAColumnCanOptOut()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "WrapText", (bool?)false);
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.WrapCellText, true);
        });

        var firstRow = component.FindAll(".bit-dtg-body > .bit-dtg-row")[0];
        var cells = firstRow.QuerySelectorAll(".bit-dtg-cell");
        Assert.IsTrue(cells[0].ClassList.Contains("bit-dtg-cell-wrap"));
        Assert.IsFalse(cells[1].ClassList.Contains("bit-dtg-cell-wrap"), "a column may opt out of wrapping");

        var headers = component.FindAll(".bit-dtg-header-row .bit-dtg-hcell");
        Assert.IsTrue(headers[0].ClassList.Contains("bit-dtg-hcell-wrap"), "headers wrap along with their cells");
        Assert.IsFalse(headers[1].ClassList.Contains("bit-dtg-hcell-wrap"));
    }

    [TestMethod]
    public void WrappingIsSuppressedWhileRowsAreVirtualized()
    {
        // Virtualization needs every row to be exactly RowHeight tall, which a wrapped row would break.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.WrapCellText, true);
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.Height, "300px");
        });

        Assert.AreEqual(0, component.FindAll(".bit-dtg-cell-wrap").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-hcell-wrap").Count);
    }

    [TestMethod]
    public void VirtualizedRowsAreExactlyRowHeightTall()
    {
        // Virtualize, the grid's spacers and revealRow place every row RowHeight down from the last, so a row
        // whose content made it taller would put the rows after it out of place: the height is pinned, not a minimum.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.Height, "300px");
            parameters.Add(p => p.RowHeight, 40f);
        });

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        Assert.IsTrue(rows.Count > 0);
        foreach (var row in rows)
        {
            var style = row.GetAttribute("style") ?? "";
            StringAssert.Contains(style, ";height:40px;");
            Assert.IsFalse(style.Contains("min-height"), style);
        }
    }

    // ------------------------------------------------- Virtualized grouped views

    // The window a virtualized grid renders ahead of Virtualize, at the default 36px RowHeight (see
    // BitDataGridPrerenderTests). bUnit's Virtualize renders every item it is given after it, so a test sees every row
    // and checks the list the grid hands it; that the browser keeps only a window of it is the E2E tests' to check.
    private const int EstimatedWindow = 24;

    // 200 rows in four groups of 50, "Group 0" to "Group 3"; a group holds every fourth row, in order.
    private static List<TestRow> CreateGroupedRows()
        => Enumerable.Range(0, 200).Select(i => new TestRow { Id = i, Name = $"Group {i % 4}", Price = i }).ToList();

    private async Task<IRenderedComponent<BitDataGrid<TestRow>>> RenderGroupedGridAsync(List<TestRow> items, bool virtualize = true,
        Action<ComponentParameterCollectionBuilder<BitDataGrid<TestRow>>>? configure = null)
    {
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.Virtualize, virtualize);
            parameters.Add(p => p.Height, "300px");
            configure?.Invoke(parameters);
        });
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));
        return component;
    }

    [TestMethod]
    public async Task AGroupedViewIsVirtualizedWhileVirtualizeIsOn()
    {
        // Four group rows and 200 data rows: the body lists 204 rows, the first window of them ahead of Virtualize.
        var component = await RenderGroupedGridAsync(CreateGroupedRows());

        // The rows in the grouped view's order and numbering, on across the seam between the window and Virtualize's
        // rows: each group's row (after the header row, aria-rowindex 1), then its 50 rows.
        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        Assert.IsTrue(rows.Count > EstimatedWindow + 51, $"{rows.Count} rows: Virtualize's rows, the second group's among them, follow the window");
        for (var i = 0; i < rows.Count; i++)
        {
            Assert.AreEqual((i + 2).ToString(CultureInfo.InvariantCulture), rows[i].GetAttribute("aria-rowindex"), $"row {i}");
            Assert.AreEqual(i % 51 == 0, rows[i].ClassList.Contains("bit-dtg-group-row"), $"row {i}");
            if (i % 51 != 0) Assert.AreEqual($"Group {i / 51}", rows[i].QuerySelector(".bit-dtg-cell")!.TextContent.Trim(), $"row {i}");
        }

        // The rows past the window are reserved until Virtualize has measured, group rows and data rows alike, each
        // RowHeight tall.
        var spacer = component.Find(".bit-dtg-body > .bit-dtg-vsp");
        StringAssert.Contains(spacer.GetAttribute("style"), $"height: {(204 - EstimatedWindow) * 36}px;");

        // Virtualize's spacers sit among the rows, so the body drops the rowgroup role, as a flat virtualized body does.
        Assert.IsNull(component.Find(".bit-dtg-body").GetAttribute("role"));
    }

    [TestMethod]
    public async Task AGroupedViewIsRenderedWholeWithoutVirtualize()
    {
        var component = await RenderGroupedGridAsync(CreateGroupedRows(), virtualize: false);

        Assert.AreEqual(4, component.FindAll(".bit-dtg-body > .bit-dtg-group-row").Count);
        Assert.AreEqual(200, component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-group-row)").Count);
        Assert.AreEqual("rowgroup", component.Find(".bit-dtg-body").GetAttribute("role"));
        Assert.AreEqual(0, component.FindAll(".bit-dtg-vsp").Count);

        // Its group rows grow with their content as they always have.
        var groupRow = component.Find(".bit-dtg-body > .bit-dtg-group-row");
        Assert.IsFalse(groupRow.ClassList.Contains("bit-dtg-group-row-fix"));
        Assert.IsFalse((groupRow.GetAttribute("style") ?? "").Contains("height"), groupRow.GetAttribute("style"));
    }

    [TestMethod]
    public async Task TheGroupRowsOfAVirtualizedGridAreExactlyRowHeightTall()
    {
        // Virtualize and the grid's spacers place every row RowHeight down from the last, a group row too, so its
        // height is pinned and its content kept to one line (the bit-dtg-group-row-fix rules).
        var component = await RenderGroupedGridAsync(CreateGroupedRows(), configure: parameters =>
        {
            parameters.Add(p => p.RowHeight, 40f);
            parameters.Add(p => p.GroupsInitiallyCollapsed, true);
        });

        var groupRows = component.FindAll(".bit-dtg-body > .bit-dtg-group-row");
        Assert.AreEqual(4, groupRows.Count);
        foreach (var row in groupRows)
        {
            Assert.IsTrue(row.ClassList.Contains("bit-dtg-group-row-fix"), row.ClassName);
            var style = row.GetAttribute("style") ?? "";
            StringAssert.Contains(style, ";height:40px;");
            Assert.IsFalse(style.Contains("min-height"), style);
        }
    }

    [TestMethod]
    public async Task OpeningAGroupOfAVirtualizedGridAddsItsRowsToTheList()
    {
        // Four closed groups fit the window, and nothing is left to reserve.
        var component = await RenderGroupedGridAsync(CreateGroupedRows(), configure: parameters => parameters.Add(p => p.GroupsInitiallyCollapsed, true));
        Assert.AreEqual(4, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-vsp").Count);

        // Opening the second group puts its 50 rows right after its group row; the list is now 54 rows long.
        component.FindAll(".bit-dtg-body > .bit-dtg-group-row")[1].QuerySelector("button")!.Click();

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        Assert.AreEqual(54, rows.Count);
        Assert.IsTrue(rows[0].ClassList.Contains("bit-dtg-group-row"));
        Assert.IsTrue(rows[1].ClassList.Contains("bit-dtg-group-row"));
        Assert.IsTrue(rows.Skip(2).Take(50).All(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim() == "Group 1"));
        Assert.IsTrue(rows[52].ClassList.Contains("bit-dtg-group-row"));
        Assert.IsTrue(rows[53].ClassList.Contains("bit-dtg-group-row"));
        StringAssert.Contains(component.Find(".bit-dtg-body > .bit-dtg-vsp").GetAttribute("style"), $"height: {(54 - EstimatedWindow) * 36}px;");
    }

    [TestMethod]
    public async Task RevealItemAsyncPassesTheRowsPlaceInAVirtualizedGroupedBody()
    {
        var items = CreateGroupedRows();
        var component = await RenderGroupedGridAsync(items);

        // The first row of "Group 1" (Id 1) comes after the first group's row, its 50 rows and its own group row.
        await component.InvokeAsync(() => component.Instance.RevealItemAsync(items[1]));

        var args = Context.JSInterop.Invocations["BitBlazorUI.DataGrid.revealRow"].Single().Arguments;
        Assert.AreEqual(1 + 1 + 50 + 1 + 1, args[1], "its aria-rowindex: the header row, then the rows above it, then itself");
        Assert.AreEqual(52, args[2], "its place in the body, group rows included");
        Assert.AreEqual(36f, args[3]);
    }

    // -------------------------------------------------------------- Row events

    [TestMethod]
    public void RowDoubleClickReportsTheRow()
    {
        TestRow? doubleClicked = null;
        var component = RenderGrid(configure: parameters =>
            parameters.Add(p => p.OnRowDoubleClick, (TestRow row) => doubleClicked = row));

        component.FindAll(".bit-dtg-body > .bit-dtg-row")[2].DoubleClick();

        Assert.IsNotNull(doubleClicked);
        Assert.AreEqual("Cherry", doubleClicked!.Name);
    }

    // A click on a control in a cell - a template's Edit or Delete button - reaches the row on its way out too; the
    // script tells the grid which clicks those are (BitDataGrid.ts, reportCellControlClick), and the row leaves them to
    // the control: it is not selected, and neither of its click events is raised.
    [TestMethod]
    public async Task RowLeavesTheClicksOfAControlInACellAlone()
    {
        var clicked = new List<TestRow>();
        var doubleClicked = new List<TestRow>();
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Single);
            parameters.Add(p => p.OnRowClick, (TestRow row) => clicked.Add(row));
            parameters.Add(p => p.OnRowDoubleClick, (TestRow row) => doubleClicked.Add(row));
        });

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(true));
        component.FindAll(".bit-dtg-body > .bit-dtg-row")[1].Click();
        component.FindAll(".bit-dtg-body > .bit-dtg-row")[1].DoubleClick();

        Assert.AreEqual(0, clicked.Count);
        Assert.AreEqual(0, doubleClicked.Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-body > .bit-dtg-row.bit-dtg-selected").Count);

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(false));
        component.FindAll(".bit-dtg-body > .bit-dtg-row")[1].Click();
        component.FindAll(".bit-dtg-body > .bit-dtg-row")[1].DoubleClick();

        Assert.AreEqual("Apple", clicked.Single().Name, "a click on the row itself is the row's again");
        Assert.AreEqual("Apple", doubleClicked.Single().Name);
        Assert.AreEqual(1, component.FindAll(".bit-dtg-body > .bit-dtg-row.bit-dtg-selected").Count);
    }

    [TestMethod]
    public async Task CellLeavesTheClicksOfAControlInItAlone()
    {
        var cellEvents = 0;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.EditMode, BitDataGridEditMode.Cell);
            parameters.Add(p => p.OnCellClick, (BitDataGridCellEventArgs<TestRow> _) => cellEvents++);
            parameters.Add(p => p.OnCellDoubleClick, (BitDataGridCellEventArgs<TestRow> _) => cellEvents++);
        });

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(true));
        DataCell(component, 0, 0).Click();
        DataCell(component, 0, 0).DoubleClick();

        Assert.AreEqual(0, cellEvents);
        Assert.IsNull(component.Instance.EditingItem, "a double-click on a control opens no editor");

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(false));
        DataCell(component, 0, 0).DoubleClick();

        Assert.AreEqual(1, cellEvents);
        Assert.IsNotNull(component.Instance.EditingItem);
    }

    // Only the pointer is gated: what the last click landed on says nothing about a key pressed on the row since.
    [TestMethod]
    public async Task RowKeyboardToggleIsNotGatedByTheLastClick()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.ShowDetailToggle, false);
            parameters.Add(p => p.ExpandDetailOnRowClick, true);
        });

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(true));
        component.Find(".bit-dtg-body > .bit-dtg-row").KeyDown("Enter");

        Assert.AreEqual("DETAIL-1", component.Find(".bit-dtg-detail-content").TextContent.Trim());
    }

    // The grid's own control cells stop no double-click, so a handler of the page around the grid hears one on their
    // controls - it reaches the row here, which nothing on the way stops; the script tells the row it is not its own
    // (BitDataGrid.ts, reportCellControlClick), and the row leaves it alone.
    [TestMethod]
    [DataRow(".bit-dtg-cell-command button")]
    [DataRow(".bit-dtg-cell-select input")]
    [DataRow(".bit-dtg-cell-detail button")]
    [DataRow(".bit-dtg-cell-reorder button")]
    [DataRow(".bit-dtg-tree-toggle")]
    public async Task BuiltInCellControlsLetTheirDoubleClickThroughToThePage(string selector)
    {
        var doubleClicked = 0;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.DetailTemplate, (RenderFragment<TestRow>)(r => b => b.AddContent(0, $"DETAIL-{r.Id}")));
            parameters.Add(p => p.OnRowDoubleClick, (TestRow _) => doubleClicked++);
            // A tree turns row reordering off, so the two are rendered apart.
            if (selector == ".bit-dtg-tree-toggle")
                parameters.Add(p => p.ChildrenSelector, (Func<TestRow, IEnumerable<TestRow>?>)(r => r.Id == 1 ? [new TestRow { Id = 10, Name = "Child" }] : null));
            else
                parameters.Add(p => p.RowReorderable, true);
        });

        component.Find($".bit-dtg-body > .bit-dtg-row {selector}").DoubleClick();

        Assert.AreEqual(1, doubleClicked, "the double-click was stopped on its way out of the grid's own cell");

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(true));
        component.Find($".bit-dtg-body > .bit-dtg-row {selector}").DoubleClick();

        Assert.AreEqual(1, doubleClicked);
    }

    // A right-click on a control in a cell is the control's as well: the cell raises nothing, and the browser's menu is
    // the script's to suppress (data-bit-dtg-contextmenu), on the cell itself only - never through a preventDefault of
    // the cell's markup, which would take a link's or a field's own menu away from it.
    [TestMethod]
    public async Task CellLeavesTheRightClickOfAControlInItAlone()
    {
        var contextMenus = 0;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.OnCellContextMenu, (BitDataGridCellEventArgs<TestRow> _) => contextMenus++);
        });

        Assert.AreEqual("true", DataCell(component, 0, 0).GetAttribute("data-bit-dtg-contextmenu"));
        Assert.IsFalse(DataCell(component, 0, 0).HasAttribute("blazor:oncontextmenu:preventDefault"));

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(true));
        DataCell(component, 0, 0).ContextMenu();

        Assert.AreEqual(0, contextMenus);

        await component.InvokeAsync(() => component.Instance.OnCellControlClick(false));
        DataCell(component, 0, 0).ContextMenu();

        Assert.AreEqual(1, contextMenus);
    }

    // A cell and a row bind each handler only where it has something to do: five per cell and two per row otherwise,
    // each one an event the browser sends to .NET for nothing.
    [TestMethod]
    public void CellsAndRowsBindNoHandlerTheyHaveNothingToDoWith()
    {
        var component = RenderGrid();

        var cell = DataCell(component, 0, 0);
        foreach (var name in new[] { "onclick", "ondblclick", "oncontextmenu", "onfocusin", "onkeydown" })
        {
            Assert.IsFalse(cell.HasAttribute($"blazor:{name}"), name);
        }

        var row = component.Find(".bit-dtg-body > .bit-dtg-row");
        Assert.IsFalse(row.HasAttribute("blazor:onkeydown"));
        Assert.IsFalse(row.HasAttribute("blazor:ondrop"));
    }

    [TestMethod,
        DataRow("OnCellClick", "onclick"),
        DataRow("OnCellDoubleClick", "ondblclick"),
        DataRow("OnCellContextMenu", "oncontextmenu"),
        DataRow("CellNavigation", "onfocusin onkeydown"),
        DataRow("CellEditMode", "ondblclick onfocusin onkeydown")
    ]
    public void ACellBindsTheHandlersOfWhatUsesThem(string setting, string bound)
    {
        var events = 0;
        var component = RenderGrid(configure: parameters =>
        {
            switch (setting)
            {
                case "OnCellClick": parameters.Add(p => p.OnCellClick, (BitDataGridCellEventArgs<TestRow> _) => events++); break;
                case "OnCellDoubleClick": parameters.Add(p => p.OnCellDoubleClick, (BitDataGridCellEventArgs<TestRow> _) => events++); break;
                case "OnCellContextMenu": parameters.Add(p => p.OnCellContextMenu, (BitDataGridCellEventArgs<TestRow> _) => events++); break;
                case "CellNavigation": parameters.Add(p => p.CellNavigation, true); break;
                case "CellEditMode":
                    parameters.Add(p => p.Editable, true);
                    parameters.Add(p => p.EditMode, BitDataGridEditMode.Cell);
                    break;
            }
        });

        var cell = DataCell(component, 0, 0);
        var expected = bound.Split(' ');
        foreach (var name in new[] { "onclick", "ondblclick", "oncontextmenu", "onfocusin", "onkeydown" })
        {
            Assert.AreEqual(expected.Contains(name), cell.HasAttribute($"blazor:{name}"), name);
        }

        // What is bound still reaches the app.
        switch (setting)
        {
            case "OnCellClick": cell.Click(); Assert.AreEqual(1, events); break;
            case "OnCellDoubleClick": cell.DoubleClick(); Assert.AreEqual(1, events); break;
            case "OnCellContextMenu": cell.ContextMenu(); Assert.AreEqual(1, events); break;
            case "CellEditMode": cell.DoubleClick(); Assert.IsNotNull(component.Instance.EditingItem); break;
        }
    }

    [TestMethod]
    public void TheCellsOfTheRowBeingEditedBindTheEscapeThatCancelsIt()
    {
        var rows = CreateRows();
        var component = RenderGrid(rows, parameters => parameters.Add(p => p.Editable, true));

        Assert.IsFalse(DataCell(component, 0, 0).HasAttribute("blazor:onkeydown"));

        component.InvokeAsync(() => component.Instance.BeginEdit(rows[0])).Wait();

        // Only the row being edited cancels on Escape, so only its cells listen to the keys.
        Assert.IsTrue(DataCell(component, 0, 0).HasAttribute("blazor:onkeydown"));
        Assert.IsFalse(DataCell(component, 1, 0).HasAttribute("blazor:onkeydown"));

        DataCell(component, 0, 0).KeyDown(Key.Escape);

        Assert.IsNull(component.Instance.EditingItem);
        Assert.IsFalse(DataCell(component, 0, 0).HasAttribute("blazor:onkeydown"));
    }

    [TestMethod]
    public void ARowBindsTheDropOnlyWhileTheRowsCanBeReordered()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.RowReorderable, true));

        Assert.IsTrue(component.Find(".bit-dtg-body > .bit-dtg-row").HasAttribute("blazor:ondrop"));
    }

    // Without a handler of its own the grid leaves the browser's context menu alone everywhere.
    [TestMethod]
    public void CellsLeaveTheBrowsersContextMenuAloneWithoutOnCellContextMenu()
    {
        var component = RenderGrid();

        Assert.IsFalse(DataCell(component, 0, 0).HasAttribute("data-bit-dtg-contextmenu"));
    }

    [TestMethod]
    public void BeginEditIsCallableFromCodeAndCommitWritesTheRow()
    {
        var rows = CreateRows();
        var component = RenderGrid(rows, parameters => parameters.Add(p => p.Editable, true));

        // The editing lifecycle is public API, so a row double-click (or any chrome of your own) can
        // drive it without going through the command column's buttons.
        component.InvokeAsync(() => component.Instance.BeginEdit(rows[0])).Wait();
        Assert.AreSame(rows[0], component.Instance.EditingItem);

        component.Find(".bit-dtg-row.bit-dtg-editing input.bit-dtg-editor[type=text]").Input("Blueberry");
        component.InvokeAsync(() => component.Instance.CommitEditAsync()).Wait();

        Assert.IsNull(component.Instance.EditingItem);
        Assert.AreEqual("Blueberry", rows[0].Name);
    }

    // --------------------------------------------------------- Column spanning

    [TestMethod]
    public void SpannedCellsReportTheirSpanThroughAriaColspan()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "ColSpan", (Func<TestRow, int?>)(r => r.Id == 1 ? 2 : null));
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
            builder.AddComponentParameter(4, "Field", "Price");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        var rows = component.FindAll(".bit-dtg-body > .bit-dtg-row");
        // Banana (Id 1) spans both columns; the visual grid-column span alone tells assistive tech
        // nothing, so the cell must also declare aria-colspan.
        Assert.AreEqual("2", rows[0].QuerySelectorAll(".bit-dtg-cell")[0].GetAttribute("aria-colspan"));
        Assert.IsNull(rows[1].QuerySelectorAll(".bit-dtg-cell")[0].GetAttribute("aria-colspan"),
            "an unspanned cell must not declare a span");
    }

    // -------------------------------------------------------- Row reordering

    [TestMethod]
    public async Task RowReorderingIsSuspendedWhileAQuickSearchIsActive()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.RowReorderable, true);
            parameters.Add(p => p.ShowToolbar, true);
            parameters.Add(p => p.ShowSearchBox, true);
        });
        Assert.AreEqual(5, component.FindAll(".bit-dtg-drag-handle").Count);

        // A search hides rows exactly like a filter does, so the rendered order no longer maps onto the
        // bound list and a drop would move the row past everything the search removed.
        await component.InvokeAsync(() => component.Instance.SearchAsync("berry"));
        Assert.AreEqual(0, component.FindAll(".bit-dtg-drag-handle").Count);

        await component.InvokeAsync(() => component.Instance.SearchAsync(null));
        Assert.AreEqual(5, component.FindAll(".bit-dtg-drag-handle").Count);
    }

    // ------------------------------------------------- Keyboard cell navigation

    [TestMethod]
    public void HidingTheFocusedColumnKeepsAGridCellInTheTabOrder()
    {
        var priceVisible = true;
        RenderFragment Columns() => builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "Visible", priceVisible);
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, Columns());
            parameters.Add(p => p.CellNavigation, true);
        });

        // Focus the second column's cell in the first row.
        component.FindAll(".bit-dtg-body > .bit-dtg-row")[0].QuerySelectorAll(".bit-dtg-cell")[1].FocusIn();
        Assert.AreEqual(1, component.FindAll(".bit-dtg-cell[tabindex='0']").Count);

        // Hiding that column leaves the focused cell with nothing to render; without a fallback the
        // grid would carry no tabindex 0 at all and drop out of the tab order entirely.
        priceVisible = false;
        component.Render(parameters => parameters.Add(p => p.ChildContent, Columns()));

        Assert.AreEqual(1, component.FindAll(".bit-dtg-cell[tabindex='0']").Count,
            "the roving tab stop must fall back to the first cell");
    }

    // ------------------------------------------------------- Range filtering

    [TestMethod]
    public async Task RangeFiltersAreAnnouncedLikeEveryOtherFilter()
    {
        var component = RenderGrid();

        await component.InvokeAsync(() => component.Instance.ApplyRangeFilterAsync("Price", 1.0, 8.0));
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Filter applied on Price");

        await component.InvokeAsync(() => component.Instance.ApplyRangeFilterAsync("Price", null, null));
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Filter on Price cleared");
    }

    // -------------------------------------------------- Selected-rows export

    [TestMethod]
    public async Task ExportsCanCoverTheSelectedRowsOnly()
    {
        using var invariant = UseInvariantCulture();

        var rows = CreateRows();
        var component = RenderGrid(rows, parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.KeyField, (Func<TestRow, object>)(r => r.Id));
        });

        // Pick Cherry first, then Banana, so the export order can be checked against the view.
        component.FindAll(".bit-dtg-cell-select input")[2].Change(true);
        component.FindAll(".bit-dtg-cell-select input")[0].Change(true);

        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync(selectedOnly: true));

        // The selection is written in view order, not in the order it was picked.
        StringAssert.StartsWith(csv, "Name,Price\r\nBanana,2.5\r\nCherry,10\r\n");
        Assert.IsFalse(csv.Contains("Apple"), "unselected rows must stay out of a selected-rows export");

        // The full export is unaffected.
        string all = null!;
        await component.InvokeAsync(async () => all = await component.Instance.ToCsvAsync());
        StringAssert.Contains(all, "Apple");

        // Nothing selected: only the header line survives.
        await component.InvokeAsync(() => component.Instance.ClearSelectionAsync());
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync(selectedOnly: true));
        Assert.AreEqual("Name,Price\r\n", csv);
    }

    // ------------------------------------------------------- Excel specifics

    [TestMethod]
    public async Task ExcelExportWritesDatesAsNativeDateCellsAndAddsAnAutoFilter()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Released");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
        });

        var sheet = await ExportSheetXmlAsync(component);

        // 2024-01-01 is serial 45292; a midnight value takes the date-only format (style 3), and a
        // value carrying a time takes the date+time format (style 5).
        StringAssert.Contains(sheet, "<c s=\"3\"><v>45292</v></c>", "dates must be native date cells, not text");
        StringAssert.Contains(sheet, "<c s=\"5\"><v>45293.5</v></c>", "a time of day must survive as the serial's fraction");
        StringAssert.Contains(sheet, "<autoFilter ref=\"A1:B6\"/>",
            "the header row must carry Excel's own filter affordances");
    }

    [TestMethod]
    public async Task ExcelExportKeepsUnrepresentableDatesAsText()
    {
        // Excel's serial calendar contains the 1900 leap-year bug, which OADate does not reproduce, so
        // anything before 1900-03-01 would land a day off; those fall back to the display text.
        using var invariant = UseInvariantCulture();
        var rows = new List<TestRow> { new() { Id = 1, Name = "Ancient", Released = new DateTime(1899, 5, 4) } };
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Released");
            builder.AddComponentParameter(2, "Format", "yyyy-MM-dd");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, rows);
            parameters.Add(p => p.ChildContent, columns);
        });

        var sheet = await ExportSheetXmlAsync(component);
        StringAssert.Contains(sheet, "<t xml:space=\"preserve\">1899-05-04</t>");
    }

    [TestMethod]
    public async Task ExportWritesADateItsCultureCannotRepresentInTheGregorianCalendarOfThatCulture()
    {
        // Um Al Qura covers 1900 to 2077 only, and formatting a date outside it throws: such a date is written in the
        // Gregorian calendar of the same culture instead of failing the cell and the whole export.
        using var umAlQura = new CultureScope(TestCultures.ArSaUmAlQura);
        var rows = new List<TestRow> { new() { Id = 1, Name = "Ancient", Released = new DateTime(1899, 5, 4) } };
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Released");
            builder.AddComponentParameter(2, "Format", "yyyy-MM-dd");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, rows);
            parameters.Add(p => p.ChildContent, columns);
        });

        var sheet = await ExportSheetXmlAsync(component);
        StringAssert.Contains(sheet, "<t xml:space=\"preserve\">1899-05-04</t>");
    }

    // --------------------------------------------------------- Search debounce

    [TestMethod]
    public async Task SearchBoxDebouncesBurstsOfTypingIntoASingleSearch()
    {
        var searches = 0;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 60);
            parameters.Add(p => p.SearchTextChanged, (string? _) => searches++);
        });

        // The burst is typed, and checked, in one turn of the renderer's dispatcher, which is where each keystroke's
        // debounce resumes: none of them can run out before the next keystroke supersedes it, or before the check,
        // however slow the machine. Typed one after the other from the test, the 60 ms could pass in between.
        var keystrokes = new List<Task>();
        await component.InvokeAsync(() =>
        {
            foreach (var text in new[] { "c", "ch", "che" })
            {
                keystrokes.Add(component.Find(".bit-dtg-search-input").InputAsync(new ChangeEventArgs { Value = text }));
            }

            // Nothing has been applied yet: the term only lands once the typing goes quiet.
            Assert.AreEqual(0, searches);
            Assert.IsNull(component.Instance.ActiveSearch);
        });

        // Each keystroke's handler returns once its debounce has run out or been superseded, the last one's after its
        // search is applied and rendered - awaited, rather than a sleep or a wait past the debounce.
        await Task.WhenAll(keystrokes);
        Assert.AreEqual("che", component.Instance.ActiveSearch);
        Assert.AreEqual(1, searches, "a burst of keystrokes must issue exactly one search");
        CollectionAssert.AreEqual(new[] { "Cherry" }, FirstCellTexts(component).ToArray());
    }

    // ------------------------------------------------------- Tree search/filter

    private static List<TreeNode> CreateTree() =>
    [
        new()
        {
            Id = 1,
            Name = "Fruit",
            IsFolder = true,
            Children =
            [
                new() { Id = 2, Name = "Banana" },
                new() { Id = 3, Name = "Cherry" },
            ]
        },
        new()
        {
            Id = 4,
            Name = "Vegetables",
            IsFolder = true,
            Children = [new() { Id = 5, Name = "Carrot" }]
        },
    ];

    private IRenderedComponent<BitDataGrid<TreeNode>> RenderTree(
        Action<ComponentParameterCollectionBuilder<BitDataGrid<TreeNode>>>? configure = null)
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        return RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateTree());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.ChildrenSelector, (Func<TreeNode, IEnumerable<TreeNode>?>)(n => n.Children));
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            configure?.Invoke(parameters);
        });
    }

    private static IReadOnlyList<string> TreeRowTexts(IRenderedComponent<BitDataGrid<TreeNode>> component)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row)")
            .Select(r => r.QuerySelector(".bit-dtg-cell-text")!.TextContent.Trim())
            .ToList();

    [TestMethod]
    public async Task TreeSearchKeepsTheBranchesThatContainAMatchAndOpensThem()
    {
        var component = RenderTree(parameters => parameters.Add(p => p.ShowSearchBox, true));

        // Collapsed to the two roots to begin with.
        CollectionAssert.AreEqual(new[] { "Fruit", "Vegetables" }, TreeRowTexts(component).ToArray());

        await component.InvokeAsync(() => component.Instance.SearchAsync("cherry"));

        // The matching leaf's ancestor is kept so the match stays reachable, and the branch renders
        // expanded even though the user never expanded it; the non-matching branch is pruned.
        CollectionAssert.AreEqual(new[] { "Fruit", "Cherry" }, TreeRowTexts(component).ToArray());

        // A term matching an ancestor keeps its whole subtree.
        await component.InvokeAsync(() => component.Instance.SearchAsync("veget"));
        CollectionAssert.AreEqual(new[] { "Vegetables", "Carrot" }, TreeRowTexts(component).ToArray());

        // Clearing restores the untouched expand state rather than leaving the branches open.
        await component.InvokeAsync(() => component.Instance.SearchAsync(null));
        CollectionAssert.AreEqual(new[] { "Fruit", "Vegetables" }, TreeRowTexts(component).ToArray());
    }

    [TestMethod]
    public async Task AForceOpenedBranchReportsAndHonoursTheStateItRenders()
    {
        var component = RenderTree(parameters => parameters.Add(p => p.ShowSearchBox, true));
        await component.InvokeAsync(() => component.Instance.SearchAsync("cherry"));

        var branch = () => component.FindAll(".bit-dtg-body > .bit-dtg-row")[0];
        Assert.AreEqual("true", branch().GetAttribute("aria-expanded"),
            "a branch the search opened must not report itself collapsed");
        Assert.AreEqual("▾", branch().QuerySelector(".bit-dtg-tree-toggle")!.TextContent.Trim());

        // The toggle collapses it for real instead of only flipping the chevron.
        branch().QuerySelector(".bit-dtg-tree-toggle")!.Click();
        CollectionAssert.AreEqual(new[] { "Fruit" }, TreeRowTexts(component).ToArray());
        Assert.AreEqual("false", branch().GetAttribute("aria-expanded"));

        branch().QuerySelector(".bit-dtg-tree-toggle")!.Click();
        CollectionAssert.AreEqual(new[] { "Fruit", "Cherry" }, TreeRowTexts(component).ToArray());

        // A collapse made against one term is not carried into the next, which may keep the branch for
        // a different match entirely.
        branch().QuerySelector(".bit-dtg-tree-toggle")!.Click();
        await component.InvokeAsync(() => component.Instance.SearchAsync("banana"));
        CollectionAssert.AreEqual(new[] { "Fruit", "Banana" }, TreeRowTexts(component).ToArray());

        // And it never reaches the real expand state: clearing the search comes back to the roots.
        await component.InvokeAsync(() => component.Instance.SearchAsync(null));
        CollectionAssert.AreEqual(new[] { "Fruit", "Vegetables" }, TreeRowTexts(component).ToArray());
    }

    [TestMethod]
    public async Task TreeFilterRowIsAvailableAndExportsFollowTheSameCriteria()
    {
        var component = RenderTree(parameters => parameters.Add(p => p.Filterable, true));
        Assert.IsNotNull(component.Find(".bit-dtg-filter-row"), "a tree grid can filter its rows");

        await component.InvokeAsync(() =>
            component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "arr"));
        CollectionAssert.AreEqual(new[] { "Vegetables", "Carrot" }, TreeRowTexts(component).ToArray());

        // The export includes collapsed branches but still honours the active criteria.
        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync());
        Assert.AreEqual("Name\r\nVegetables\r\nCarrot\r\n", csv);
    }

    [TestMethod]
    public void LazyTreesKeepTheFilterRowAndSearchBoxSuppressed()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TreeNode>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TreeNode>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateTree());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.ChildrenProvider,
                (Func<TreeNode, Task<IEnumerable<TreeNode>?>>)(n => Task.FromResult<IEnumerable<TreeNode>?>(n.Children)));
            parameters.Add(p => p.HasChildrenSelector, (Func<TreeNode, bool>)(n => n.Children is { Count: > 0 }));
            parameters.Add(p => p.KeyField, (Func<TreeNode, object>)(n => n.Id));
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.ShowToolbar, true);
        });

        // Unloaded children can't be examined, so pruning would silently search only part of the tree.
        Assert.AreEqual(0, component.FindAll(".bit-dtg-filter-row").Count);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-search-input").Count);
    }

    // ------------------------------------------------------------ Edit guards

    [TestMethod]
    public void ReopeningTheRowAlreadyBeingEditedKeepsTheTypedValue()
    {
        var rows = CreateRows();
        var component = RenderGrid(rows, parameters => parameters.Add(p => p.Editable, true));

        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        component.Find("input.bit-dtg-editor[type=text]").Input("Blueberry");

        // A second Edit click (or a double-click on the open row) must not reset the edit buffer.
        component.InvokeAsync(() => component.Instance.BeginEdit(rows[0])).Wait();
        // The editor never writes the buffer back into the input it is typed into (a render landing
        // mid-typing would put the input back a keystroke), so its starting value stays as rendered.
        Assert.AreEqual("Banana", component.Find("input.bit-dtg-editor[type=text]").GetAttribute("value"));

        component.InvokeAsync(() => component.Instance.CommitEditAsync()).Wait();
        Assert.AreEqual("Blueberry", rows[0].Name);
    }

    // ------------------------------------------------------ Live-region details

    [TestMethod]
    public async Task RepeatingTheSameActionIsAnnouncedAgain()
    {
        var component = RenderGrid();
        var live = component.Find("[aria-live]");

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "a"));
        var first = live.TextContent;

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "e"));
        var second = component.Find("[aria-live]").TextContent;

        // Both announce the same sentence, but a live region whose text does not actually change is
        // not re-read, so the two updates must differ (by an unspoken zero-width space).
        StringAssert.Contains(first, "Filter applied on Name");
        StringAssert.Contains(second, "Filter applied on Name");
        Assert.AreNotEqual(first, second, "a repeated announcement must still be a text change");
    }

    [TestMethod]
    public async Task BulkClearsAndSelectionsAreAnnounced()
    {
        var component = RenderGrid(configure: parameters =>
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple));

        await component.InvokeAsync(() => component.Instance.SelectAllAsync());
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "5 rows selected");

        await component.InvokeAsync(() => component.Instance.ClearSelectionAsync());
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Selection cleared");

        await component.InvokeAsync(() => component.Instance.SortByAsync("Name", BitDataGridSortDirection.Ascending));
        await component.InvokeAsync(() => component.Instance.ClearSortsAsync());
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Sorting cleared");

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "a"));
        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "All filters cleared");
    }

    [TestMethod]
    public async Task TypingKeepsItsCharactersWhileTheSearchIsStillDebouncing()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 5000);
        });

        var box = component.Find(".bit-dtg-search-input");
        box.Input("che");
        // A re-render landing mid-burst must not reset the box to the (still unapplied) search term.
        component.Render(parameters => parameters.Add(p => p.Striped, false));

        Assert.AreEqual("che", component.Find(".bit-dtg-search-input").GetAttribute("value"));
        Assert.IsNull(component.Instance.ActiveSearch, "the term is not applied until the debounce elapses");

        // A programmatic search supersedes what was typed and the box follows it.
        await component.InvokeAsync(() => component.Instance.SearchAsync("Date"));
        Assert.AreEqual("Date", component.Find(".bit-dtg-search-input").GetAttribute("value"));
    }

    [TestMethod]
    public async Task ClearingTheSearchCancelsTheKeystrokeStillWaitingOutItsDebounce()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 30);
        });

        // The keystroke and the clear land in one turn of the renderer's dispatcher, where the keystroke's debounce
        // resumes, so the clear always finds it still waiting: from the test one after the other, the 30 ms could run
        // out in between and the term would be applied, then cleared, without the debounce ever being superseded.
        Task typing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            typing = component.Find(".bit-dtg-search-input").InputAsync(new ChangeEventArgs { Value = "che" });
            return component.Instance.SearchAsync(null);
        });

        // The keystroke's handler returns once its debounce does - awaited, rather than a sleep past the debounce: the
        // term the user half-typed must not re-apply itself after they cleared the box.
        await typing;
        Assert.IsNull(component.Instance.ActiveSearch);
        Assert.IsTrue(string.IsNullOrEmpty(component.Find(".bit-dtg-search-input").GetAttribute("value")));
    }

    // ---------------------------------------------------------- Sort cycling

    [TestMethod]
    public void AllowUnsortedFalseCyclesBetweenAscendingAndDescendingOnly()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.AllowUnsorted, false));
        var header = () => component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0];

        header().Click();
        Assert.AreEqual(BitDataGridSortDirection.Ascending, component.Instance.ActiveSorts[0].Direction);

        header().Click();
        Assert.AreEqual(BitDataGridSortDirection.Descending, component.Instance.ActiveSorts[0].Direction);

        // The third click would normally drop the sort; here it restarts the cycle instead.
        header().Click();
        Assert.AreEqual(1, component.Instance.ActiveSorts.Count, "the column must stay sorted");
        Assert.AreEqual(BitDataGridSortDirection.Ascending, component.Instance.ActiveSorts[0].Direction);
    }

    [TestMethod]
    public void AColumnCanKeepTheUnsortedStepTheGridDropped()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "AllowUnsorted", (bool?)true);
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.AllowUnsorted, false);
        });

        var header = () => component.FindAll(".bit-dtg-header-row .bit-dtg-htext")[0];
        header().Click();
        header().Click();
        header().Click();
        Assert.AreEqual(0, component.Instance.ActiveSorts.Count, "the column override wins over the grid");
    }

    // -------------------------------------------------- Group state snapshots

    [TestMethod]
    public async Task StateSnapshotCarriesWhichGroupsWereOpen()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Groupable, true));
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Name"));

        // Collapse every group, then re-open one of them.
        await component.InvokeAsync(() => component.Instance.CollapseAllGroupsAsync());
        var collapsedRows = component.FindAll(".bit-dtg-body > .bit-dtg-row").Count;
        component.FindAll(".bit-dtg-group-row button")[0].Click();
        var withOneOpen = component.FindAll(".bit-dtg-body > .bit-dtg-row").Count;
        Assert.AreEqual(collapsedRows + 1, withOneOpen);

        var state = component.Instance.GetState();
        Assert.IsTrue(state.GroupsCollapsed);
        Assert.AreEqual(1, state.GroupExpansionOverrides.Count);

        // Expand everything, then restore: the snapshot must bring back the one open group.
        await component.InvokeAsync(() => component.Instance.ExpandAllGroupsAsync());
        Assert.IsTrue(component.FindAll(".bit-dtg-body > .bit-dtg-row").Count > withOneOpen);

        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(state));
        Assert.AreEqual(withOneOpen, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count);

        // A later parameter set must not undo the restore: GroupsInitiallyCollapsed is still false, and
        // re-establishing that default would collapse everything the snapshot just re-opened.
        component.Render(parameters => parameters.Add(p => p.Striped, false));
        Assert.AreEqual(withOneOpen, component.FindAll(".bit-dtg-body > .bit-dtg-row").Count,
            "a re-render must not discard the restored group expansion");
    }

    // ------------------------------------------------------- Row numbers

    [TestMethod]
    public async Task RowNumbersCountAcrossPagesAndShiftTheColumnIndices()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowRowNumbers, true);
            parameters.Add(p => p.Pageable, true);
            parameters.Add(p => p.PageSize, 2);
        });

        CollectionAssert.AreEqual(new[] { "1", "2" },
            component.FindAll(".bit-dtg-cell-rownumber").Select(c => c.TextContent.Trim()).ToArray());

        // The numbering is the row's position in the dataset, so page 2 continues rather than restarting.
        await component.InvokeAsync(() => component.Instance.GoToPageAsync(2));
        CollectionAssert.AreEqual(new[] { "3", "4" },
            component.FindAll(".bit-dtg-cell-rownumber").Select(c => c.TextContent.Trim()).ToArray());

        // The gutter is a real grid column, so it takes colindex 1 and pushes the data columns along.
        var firstRow = component.FindAll(".bit-dtg-body > .bit-dtg-row")[0];
        var cells = firstRow.QuerySelectorAll(".bit-dtg-cell");
        Assert.AreEqual("1", cells[0].GetAttribute("aria-colindex"));
        Assert.AreEqual("2", cells[1].GetAttribute("aria-colindex"));
        Assert.AreEqual("3", component.Find(".bit-dtg-table").GetAttribute("aria-colcount"));
    }

    [TestMethod]
    public async Task RowNumbersStayOutOfExportsAndTheClipboard()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.ShowRowNumbers, true));

        string csv = null!;
        await component.InvokeAsync(async () => csv = await component.Instance.ToCsvAsync());
        StringAssert.StartsWith(csv, "Name,Price\r\n", "the gutter is chrome, not data");
    }

    [TestMethod]
    public async Task SetOperatorsMatchAnyOrNoneOfTheMembers()
    {
        var component = RenderGrid();

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.In, new[] { "apple", "Cherry" }));
        CollectionAssert.AreEquivalent(new[] { "Apple", "Cherry" }, FirstCellTexts(component).ToArray());

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.NotIn, new[] { "apple", "Cherry" }));
        CollectionAssert.AreEquivalent(new[] { "Banana", "Date", "Elderberry" }, FirstCellTexts(component).ToArray());

        // Members are coerced to the column's type like a single value is.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.In, new object[] { "10", 7 }));
        // Name still excludes Cherry, so only Date (7) is left.
        CollectionAssert.AreEqual(new[] { "Date" }, FirstCellTexts(component).ToArray());

        // An empty set carries no criterion, so it clears the column's filter instead of emptying the grid.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.In, Array.Empty<double>()));
        Assert.IsFalse(component.Instance.ActiveFilters.Any(f => f.ColumnId == "Price"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task RangeOperatorsIncludeBothBoundsAndWholeDays(bool queryable)
    {
        var rows = CreateRows();
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, queryable ? rows.AsQueryable() : rows);
            parameters.Add(p => p.ChildContent, ReleasedColumns());
        });

        // Both bounds are included, and each is coerced to the column's type like a single value.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.Between, new object?[] { 1, "7" }));
        CollectionAssert.AreEquivalent(new[] { "Banana", "Date", "Elderberry" }, FirstCellTexts(component).ToArray());

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.NotBetween, new object?[] { 1, 7 }));
        CollectionAssert.AreEquivalent(new[] { "Apple", "Cherry" }, FirstCellTexts(component).ToArray());

        // An open bound leaves its side open.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.Between, new object?[] { null, 2.5 }));
        CollectionAssert.AreEquivalent(new[] { "Apple", "Banana", "Elderberry" }, FirstCellTexts(component).ToArray());

        // A midnight upper bound takes in its whole day: Apple was released at noon on 2 January.
        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Released", BitDataGridFilterOperator.Between, new object?[] { new DateTime(2024, 1, 1), new DateTime(2024, 1, 2) }));
        CollectionAssert.AreEquivalent(new[] { "Apple", "Banana" }, FirstCellTexts(component).ToArray());
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ARangeWithABoundThatIsNoValueOfTheColumnIsLeftOutWhateverTheSource(bool queryable)
    {
        var rows = CreateRows();
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, queryable ? rows.AsQueryable() : rows);
            parameters.Add(p => p.ChildContent, ReleasedColumns());
        });

        foreach (var op in new[] { BitDataGridFilterOperator.Between, BitDataGridFilterOperator.NotBetween })
        {
            // One bad bound leaves out the whole range, the good one included.
            foreach (var bounds in new[] { new object?[] { "abc", 5 }, [5, "abc"], [null, "abc"] })
            {
                await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", op, bounds));
                Assert.AreEqual(5, FirstCellTexts(component).Count(), $"{op} [{bounds[0]}, {bounds[1]}]");
            }
        }
    }

    [TestMethod]
    public void ATreeRowIsMatchedPastARangeThatIsLeftOut()
    {
        BitDataGridColumn<TestRow>? price = null;
        RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, builder =>
            {
                builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
                builder.AddComponentParameter(1, "Field", "Price");
                builder.AddComponentReferenceCapture(2, c => price = (BitDataGridColumn<TestRow>)c);
                builder.CloseComponent();
            });
        });
        var columns = new Dictionary<string, BitDataGridColumn<TestRow>> { ["Price"] = price! };

        bool Matches(params object?[] bounds) => BitDataGridDataProcessor.MatchesFilters(new TestRow { Price = 7 },
            BitDataGridFilterOperand.From([new() { ColumnId = "Price", Operator = BitDataGridFilterOperator.Between, Value = bounds }]), columns);

        Assert.IsTrue(Matches("abc", 5));
        Assert.IsTrue(Matches(5, 8));
        Assert.IsFalse(Matches(1, 5));
    }

    private static RenderFragment ReleasedColumns() => builder =>
    {
        builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
        builder.AddComponentParameter(1, "Field", "Name");
        builder.CloseComponent();
        builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
        builder.AddComponentParameter(3, "Field", "Price");
        builder.CloseComponent();
        builder.OpenComponent<BitDataGridColumn<TestRow>>(4);
        builder.AddComponentParameter(5, "Field", "Released");
        builder.CloseComponent();
    };

    [TestMethod]
    public async Task QueryableSetOperatorsTranslateToContains()
    {
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows().AsQueryable());
            parameters.Add(p => p.ChildContent, DefaultColumns());
        });

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.In, new object[] { 2.5, "10", "not a number" }));
        Assert.AreEqual(2, component.Instance.TotalCount);

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.NotIn, new[] { 2.5, 10 }));
        Assert.AreEqual(3, component.Instance.TotalCount);

        // String members match case-insensitively, the way the in-memory pipeline compares them.
        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.In, new[] { "apple", "CHERRY" }));
        Assert.AreEqual(2, component.Instance.TotalCount);

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.NotIn, new[] { "apple", "CHERRY" }));
        Assert.AreEqual(3, component.Instance.TotalCount);

        // The OR-of-days path a DateTime member takes keeps whole-day semantics for a midnight member.
        RenderFragment releasedColumn = b =>
        {
            b.OpenComponent<BitDataGridColumn<TestRow>>(0);
            b.AddComponentParameter(1, "Field", "Released");
            b.CloseComponent();
        };
        var dated = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows().AsQueryable());
            parameters.Add(p => p.ChildContent, releasedColumn);
        });
        await dated.InvokeAsync(() => dated.Instance.ApplyFilterAsync("Released", BitDataGridFilterOperator.In, new[] { new DateTime(2024, 1, 2), new DateTime(2024, 3, 1) }));
        Assert.AreEqual(2, dated.Instance.TotalCount, "the 2024-01-02 12:00 row falls on the listed day");
    }

    [TestMethod]
    public void AnyOfOperatorTakesACommaSeparatedList()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterOperators, true);
        });

        var textOps = component.FindAll(".bit-dtg-filter-op")[0].QuerySelectorAll("option").Select(o => o.GetAttribute("value")).ToList();
        CollectionAssert.Contains(textOps, "In");
        CollectionAssert.Contains(textOps, "NotIn");

        component.FindAll(".bit-dtg-filter-op")[0].Change("In");
        var nameInput = component.FindAll(".bit-dtg-filter-row .bit-dtg-hcell")[0].QuerySelector(".bit-dtg-filter-input")!;
        Assert.AreEqual("a, b, c…", nameInput.GetAttribute("placeholder"));
        nameInput.Change("banana,  date ,");
        CollectionAssert.AreEquivalent(new[] { "Banana", "Date" }, FirstCellTexts(component).ToArray());

        // A number list is typed as text (a number input cannot hold commas); an entry that does not parse is dropped.
        component.FindAll(".bit-dtg-filter-op")[1].Change("NotIn");
        var priceInput = component.FindAll(".bit-dtg-filter-row .bit-dtg-hcell")[1].QuerySelector(".bit-dtg-filter-input")!;
        Assert.AreNotEqual("number", priceInput.GetAttribute("type"));
        Assert.AreEqual("decimal", priceInput.GetAttribute("inputmode"));
        priceInput.Change("7, x");
        CollectionAssert.AreEquivalent(new[] { "Banana" }, FirstCellTexts(component).ToArray());
        Assert.AreEqual("7, x", component.FindAll(".bit-dtg-filter-row .bit-dtg-hcell")[1].QuerySelector(".bit-dtg-filter-input")!.GetAttribute("value"),
            "the box keeps what was typed; the entry that does not parse is simply not applied");
    }

    [TestMethod]
    public async Task FilterTemplateReplacesTheEditorAndAppliesThroughTheGrid()
    {
        BitDataGridFilterContext? captured = null;
        RenderFragment<BitDataGridFilterContext> template = ctx => b =>
        {
            captured = ctx;
            b.OpenElement(0, "span");
            b.AddAttribute(1, "class", "custom-filter");
            b.AddAttribute(2, "aria-label", ctx.Label);
            b.AddContent(3, ctx.IsActive ? $"{ctx.Operator}:{string.Join("|", (IEnumerable<string>)ctx.Value!)}" : "none");
            b.CloseElement();
        };
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "FilterTemplate", template);
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
            builder.AddComponentParameter(4, "Field", "Price");
            builder.CloseComponent();
        };

        var filterChanges = 0;
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.OnFilterChange, (IReadOnlyList<BitDataGridFilterDescriptor> _) => filterChanges++);
        });

        var nameCell = component.FindAll(".bit-dtg-filter-row .bit-dtg-hcell")[0];
        Assert.AreEqual(0, nameCell.QuerySelectorAll(".bit-dtg-filter-input").Length, "the template replaces the built-in editor");
        Assert.AreEqual("Filter by Name", nameCell.QuerySelector(".custom-filter")!.GetAttribute("aria-label"));
        Assert.AreEqual(typeof(string), captured!.ValueType);
        Assert.IsFalse(captured.Disabled);

        await component.InvokeAsync(() => captured!.ApplyAsync(BitDataGridFilterOperator.In, new List<string> { "Apple", "Date" }));
        Assert.AreEqual(2, FirstCellTexts(component).Count);
        Assert.AreEqual(1, filterChanges);
        Assert.AreEqual("In:Apple|Date", component.Find(".custom-filter").TextContent);
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Name");

        await component.InvokeAsync(() => captured!.ClearAsync());
        Assert.AreEqual(5, FirstCellTexts(component).Count);
        Assert.AreEqual("none", component.Find(".custom-filter").TextContent);
        Assert.AreEqual(2, filterChanges);
    }

    [TestMethod]
    public async Task SetFiltersSurviveAJsonStateRoundTrip()
    {
        var component = RenderGrid();
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.In, new[] { 2.5, 10 }));

        var json = System.Text.Json.JsonSerializer.Serialize(component.Instance.GetState());
        var restored = System.Text.Json.JsonSerializer.Deserialize<BitDataGridState>(json)!;

        var other = RenderGrid();
        await other.InvokeAsync(() => other.Instance.ApplyStateAsync(restored));
        CollectionAssert.AreEquivalent(new[] { "Banana", "Cherry" }, FirstCellTexts(other).ToArray());
    }

    [TestMethod]
    public async Task NullEntriesOfItemsAreNoRows()
    {
        // A null entry of Items has nothing to show, sort, filter, search or export: it is no row, so it renders none and
        // is counted by nothing - TotalCount, aria-rowcount and SelectAll all agree with the rows on the screen.
        using var culture = UseInvariantCulture();
        var withNulls = CreateRows();
        withNulls.Insert(1, null!);
        withNulls.Add(null!);
        var component = RenderGrid(withNulls);
        var plain = RenderGrid();

        Assert.AreEqual(5, FirstCellTexts(component).Count);
        Assert.AreEqual(5, component.Instance.TotalCount);
        Assert.AreEqual(plain.Find(".bit-dtg-table").GetAttribute("aria-rowcount"), component.Find(".bit-dtg-table").GetAttribute("aria-rowcount"));

        IReadOnlyList<TestRow> selected = [];
        var selectable = RenderGrid(withNulls, parameters =>
        {
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> items) => selected = items);
        });
        await selectable.InvokeAsync(() => selectable.Instance.SelectAllAsync());
        Assert.HasCount(5, selected);
        Assert.IsFalse(selected.Any(item => item is null));

        await component.InvokeAsync(() => component.Instance.SortByAsync("Name", BitDataGridSortDirection.Descending));
        CollectionAssert.AreEqual(new[] { "Elderberry", "Date", "Cherry", "Banana", "Apple" }, FirstCellTexts(component).ToArray());

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "an"));
        CollectionAssert.AreEqual(new[] { "Banana" }, FirstCellTexts(component).ToArray());
        await component.InvokeAsync(() => component.Instance.ClearFilterAsync("Name"));

        await component.InvokeAsync(() => component.Instance.SearchAsync("rr"));
        CollectionAssert.AreEqual(new[] { "Elderberry", "Cherry" }, FirstCellTexts(component).ToArray());
        await component.InvokeAsync(() => component.Instance.SearchAsync(null));

        var csv = await component.InvokeAsync(() => component.Instance.ToCsvAsync());
        Assert.HasCount(6, csv.Split('\n', StringSplitOptions.RemoveEmptyEntries), "a header line and one per row");
    }

    [TestMethod]
    public async Task NullEntriesAreNeverHandedToTheKeyFieldOrTheAggregates()
    {
        // A KeyField such as r => r.Id throws on a null, and so does a property read for an aggregate: a null entry is no
        // row, so neither is ever asked about one - not by the prune of the selection when Items is replaced, nor by the
        // footer of a page an OnRead returned.
        using var culture = UseInvariantCulture();
        Func<TestRow, object> keyOf = row => row.Id;
        var withNull = CreateRows();
        withNull.Insert(1, null!);

        var client = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.KeyField, keyOf);
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
        });
        await client.InvokeAsync(() => client.Instance.SelectAllAsync());

        client.Render(parameters => parameters.Add(p => p.Items, withNull));

        Assert.AreEqual(5, FirstCellTexts(client).Count);

        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "Aggregate", BitDataGridAggregateType.Count);
            builder.CloseComponent();
        };
        var server = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.KeyField, keyOf);
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(_ =>
                Task.FromResult(new BitDataGridReadResult<TestRow>(withNull, withNull.Count))));
        });

        server.WaitForAssertion(() => Assert.AreEqual(5, FirstCellTexts(server).Count));
        Assert.IsTrue(server.Instance.FooterAggregates.Any(a => a.ColumnId == "Price" && Equals(a.Value, 5)), "the null entry is not counted");
    }

    [TestMethod]
    public async Task ANullEntryOfAServerPageIsNoRowToSelect()
    {
        // A page an OnRead returned may hold a null: it draws no row, so the header checkbox, select-all and the app's
        // IsRowSelectionDisabled never count or ask about it - the predicate below would throw on it.
        var withNull = CreateRows();
        withNull.Insert(1, null!);
        IReadOnlyList<TestRow> selected = [];

        var server = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.ChildContent, DefaultColumns());
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
            parameters.Add(p => p.IsRowSelectionDisabled, (Func<TestRow, bool>)(row => row.Name.Length == 0));
            parameters.Add(p => p.SelectedItemsChanged, (IReadOnlyList<TestRow> items) => selected = items);
            parameters.Add(p => p.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<TestRow>>>)(_ =>
                Task.FromResult(new BitDataGridReadResult<TestRow>(withNull, withNull.Count))));
        });

        server.WaitForAssertion(() => Assert.AreEqual(5, FirstCellTexts(server).Count));

        await server.InvokeAsync(() => server.Instance.SelectAllAsync());

        Assert.HasCount(5, selected);
        Assert.IsFalse(selected.Any(item => item is null));
        Assert.AreEqual((true, false), server.Instance.PageSelectionState);
    }

    [TestMethod]
    public async Task ColumnMethodsIgnoreANullColumnId()
    {
        // A null column id names no column: every method taking one is a no-op on it, checked before it touches
        // anything - ClearFilterAsync(null) leaves the keystroke still waiting out its debounce to apply.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.FilterDebounce, 60);
        });
        await component.InvokeAsync(() => component.Instance.SortByAsync("Name", BitDataGridSortDirection.Descending));
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Price"));

        Task typing = Task.CompletedTask;
        await component.InvokeAsync(async () =>
        {
            typing = component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").InputAsync(new ChangeEventArgs { Value = "err" });
            await component.Instance.ClearFilterAsync(null!);
        });
        await typing;
        Assert.AreEqual("Name", component.Instance.ActiveFilters.Single().ColumnId, "the pending keystroke still applies");

        await component.InvokeAsync(async () =>
        {
            await component.Instance.SortByAsync(null!, BitDataGridSortDirection.Ascending);
            await component.Instance.ApplyFilterAsync(null!, BitDataGridFilterOperator.Equals, "x");
            await component.Instance.ApplyRangeFilterAsync(null!, 1, 2);
            await component.Instance.GroupByAsync(null!);
            await component.Instance.UngroupAsync(null!);
            await component.Instance.MoveColumnAsync(null!, 0);
            await component.Instance.AutoFitColumnAsync(null!);
            await component.Instance.BeginEditAsync(CreateRows()[0], null!);
            await component.Instance.OnPointerColumnDropAsync(null!, "Name");
        });

        Assert.AreEqual("Name", component.Instance.ActiveSorts.Single().ColumnId);
        Assert.AreEqual("Name", component.Instance.ActiveFilters.Single().ColumnId);
        Assert.AreEqual("Price", component.Instance.ActiveGroups.Single().ColumnId);
    }

    [TestMethod]
    public async Task ApplyStateSkipsTheNullsOfADeserializedState()
    {
        // A snapshot read back from JSON can carry a null list or a null entry: a null list restores nothing and a null
        // entry is skipped, while the rest of the snapshot still applies.
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.Groupable, true));
        var state = new BitDataGridState
        {
            Sorts = [null!, new BitDataGridSortDescriptor { ColumnId = "Name", Direction = BitDataGridSortDirection.Descending, Priority = 1 }],
            Filters = [null!, new BitDataGridFilterDescriptor { ColumnId = "Name", Operator = BitDataGridFilterOperator.Contains, Value = "e" }],
            Groups = [null!],
            Columns = [null!, new BitDataGridColumnState { ColumnId = "Price", Order = 0 }, new BitDataGridColumnState { ColumnId = "Name", Order = 1 }],
            GroupExpansionOverrides = [null!],
        };

        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(state));

        Assert.AreEqual("Name", component.Instance.ActiveSorts.Single().ColumnId);
        CollectionAssert.AreEqual(new[] { "1", "7", "10", "-5" }, FirstCellTexts(component).ToArray(), "Price first, filtered and sorted");

        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(new BitDataGridState
        {
            Sorts = null!, Filters = null!, Groups = null!, Columns = null!, GroupExpansionOverrides = null!,
        }));

        Assert.IsEmpty(component.Instance.ActiveSorts);
        Assert.IsEmpty(component.Instance.ActiveFilters);
        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public async Task FilterBoxesApplyWhileTypingAfterTheDebounce()
    {
        var changes = 0;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterDebounce, 30);
            parameters.Add(p => p.OnFilterChange, (IReadOnlyList<BitDataGridFilterDescriptor> _) => changes++);
        });

        // Typed and checked in one turn of the renderer's dispatcher, where the keystroke's debounce resumes, so the
        // 30 ms cannot run out before the check however slow the machine.
        Task typing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            typing = component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").InputAsync(new ChangeEventArgs { Value = "err" });
            Assert.AreEqual(5, FirstCellTexts(component).Count, "nothing applies before the debounce elapses");
        });

        // The keystroke's handler returns once its debounce has run out and the filter is applied and rendered.
        await typing;
        Assert.AreEqual(2, FirstCellTexts(component).Count);
        Assert.AreEqual(1, changes);

        // The blur that follows (a change event with the text already applied) does not apply it again.
        await component.InvokeAsync(() => component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").Change("err"));
        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public async Task EnterAppliesAPendingFilterAtOnceAndOnlyOnce()
    {
        var changes = 0;
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterDebounce, 60);
            parameters.Add(p => p.OnFilterChange, (IReadOnlyList<BitDataGridFilterDescriptor> _) => changes++);
        });

        // The keystroke and the Enter land in one turn of the renderer's dispatcher, where the keystroke's debounce
        // resumes, so the Enter always finds it still pending: from the test one after the other, the 60 ms could run
        // out in between, and the Enter would find the filter already applied and have nothing to flush.
        Task typing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            typing = component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").InputAsync(new ChangeEventArgs { Value = "err" });
            return component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").ChangeAsync(new ChangeEventArgs { Value = "err" });
        });
        Assert.AreEqual(2, FirstCellTexts(component).Count);
        Assert.AreEqual(1, changes);

        // The keystroke's handler returns once its superseded debounce does - awaited, rather than a sleep past it.
        await typing;
        Assert.AreEqual(1, changes, "the flushed keystroke must not apply a second time when its debounce would have elapsed");
    }

    [TestMethod]
    public void NegativeFilterDebounceAppliesOnlyOnCommit()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterDebounce, -1);
        });

        component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").Input("err");
        Assert.AreEqual(5, FirstCellTexts(component).Count);

        // A keystroke renders nothing: the browser's box shows what was typed. A render that comes along keeps it.
        component.Render();
        Assert.AreEqual("err", component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").GetAttribute("value"), "the box keeps what was typed");

        component.Find(".bit-dtg-filter-input:not([inputmode=decimal])").Change("err");
        Assert.AreEqual(2, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public async Task AFilterBoxKeepsTheTextTypedIntoIt()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterDebounce, 0);
        });

        // Applied at once, but the box is not rewritten to the parsed value's own formatting ("2.5").
        component.Find("input.bit-dtg-filter-input[inputmode=decimal]").Input("2.50");
        Assert.AreEqual(1, FirstCellTexts(component).Count);
        Assert.AreEqual("2.50", component.Find("input.bit-dtg-filter-input[inputmode=decimal]").GetAttribute("value"));

        // A programmatic filter replaces what was typed, and the box follows it.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Price", BitDataGridFilterOperator.Equals, 10.0));
        Assert.AreEqual("10", component.Find("input.bit-dtg-filter-input[inputmode=decimal]").GetAttribute("value"));
    }

    [TestMethod]
    public void CellSelectorsStyleOnlyTheirOwnColumnsCellsFromTheRowsData()
    {
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(2);
            builder.AddComponentParameter(3, "Field", "Price");
            builder.AddComponentParameter(4, "CellClass", "price");
            builder.AddComponentParameter(5, "CellClassSelector", (Func<TestRow, string?>)(r => r.Price < 0 ? "negative" : null));
            builder.AddComponentParameter(6, "CellStyleSelector", (Func<TestRow, string?>)(r => r.Price < 0 ? "color:red" : null));
            builder.CloseComponent();
        };

        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateRows());
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.Styles, new BitDataGridClassStyles { Cell = "padding:1px" });
        });

        var negative = component.FindAll(".negative");
        Assert.AreEqual(1, negative.Count, "only Apple's price is negative");
        StringAssert.Contains(negative[0].ClassName, "price");
        StringAssert.EndsWith(negative[0].GetAttribute("style"), "padding:1px;color:red;", "the selector's style comes last");
        Assert.AreEqual(0, component.FindAll(".bit-dtg-cell[style*='color:red']").Count(c => !c.ClassList.Contains("negative")));
    }

    [TestMethod]
    public async Task FilteringEverythingOutSaysSoAndAnnouncesTheRowCount()
    {
        var component = RenderGrid(configure: parameters => parameters.Add(p => p.ShowSearchBox, true));

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "err"));
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Filter applied on Name. Rows: 2");

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Contains, "zzz"));
        Assert.AreEqual("No results found", component.Find(".bit-dtg-empty").TextContent.Trim());
        StringAssert.Contains(component.Find("[aria-live]").TextContent, "Rows: 0");

        await component.InvokeAsync(() => component.Instance.ClearFiltersAsync());
        await component.InvokeAsync(() => component.Instance.SearchAsync("zzz"));
        Assert.AreEqual("No results found", component.Find(".bit-dtg-empty").TextContent.Trim(), "the search counts too");

        // With no criteria at all, an empty grid is simply empty.
        component.Render(parameters => parameters.Add(p => p.Items, new List<TestRow>()));
        await component.InvokeAsync(() => component.Instance.SearchAsync(null));
        Assert.AreEqual("No items found", component.Find(".bit-dtg-empty").TextContent.Trim());
    }

    private IRenderedComponent<BitDataGrid<TestRow>> RenderCellEditGrid(List<TestRow> items, Action<TestRow>? onSave = null)
        => RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.EditMode, BitDataGridEditMode.Cell);
            if (onSave is not null) parameters.Add(p => p.OnRowSave, onSave);
        });

    private static IElement DataCell(IRenderedComponent<BitDataGrid<TestRow>> component, int rowIndex, int colIndex)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row")[rowIndex].QuerySelectorAll("[role=gridcell][aria-colindex], [role=cell][aria-colindex]")
            .Where(c => !c.ClassList.Contains("bit-dtg-cell-command")).ElementAt(colIndex);

    [TestMethod]
    public void CellModeOpensOneCellAndCommitsItOnEnter()
    {
        var items = CreateRows();
        var saved = new List<TestRow>();
        var component = RenderCellEditGrid(items, saved.Add);

        // Cell mode makes the cells navigable without CellNavigation, and leaves the row only its Delete button.
        Assert.AreEqual("0", DataCell(component, 0, 0).GetAttribute("tabindex"));
        CollectionAssert.AreEqual(new[] { "Delete" },
            component.FindAll(".bit-dtg-body > .bit-dtg-row")[0].QuerySelectorAll(".bit-dtg-cell-command button").Select(b => b.TextContent.Trim()).ToArray());

        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "F2" });
        Assert.AreEqual(1, component.FindAll(".bit-dtg-editor").Count, "only the Price cell opens");
        Assert.AreEqual("Price", component.Instance.EditingColumnId);
        Assert.AreEqual(0, component.FindAll(".bit-dtg-row.bit-dtg-editing").Count, "only the open cell is marked, not its row");
        Assert.IsTrue(DataCell(component, 0, 1).ClassList.Contains("bit-dtg-cell-editing"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.focusEditor"),
            "the focus moves into the editor that opened");

        component.Find("input.bit-dtg-editor").Input("4.5");
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual(4.5, items[0].Price);
        CollectionAssert.AreEqual(new[] { items[0] }, saved);
        Assert.IsNull(component.Instance.EditingItem);
    }

    [TestMethod]
    public async Task CellModeCommitsWhenTheFocusLeavesAndIgnoresAStaleReport()
    {
        var items = CreateRows();
        var saved = 0;
        var component = RenderCellEditGrid(items, _ => saved++);

        DataCell(component, 0, 0).DoubleClick();
        var version = int.Parse(component.Find("[data-bit-dtg-edit-version]").GetAttribute("data-bit-dtg-edit-version")!);
        component.Find("input.bit-dtg-editor").Input("Blueberry");

        // Double-clicking another cell commits the open one first.
        DataCell(component, 1, 0).DoubleClick();
        Assert.AreEqual("Blueberry", items[0].Name);
        Assert.AreEqual(1, saved);
        Assert.AreSame(items[1], component.Instance.EditingItem);

        // The focus-out JS reports for the first edit arrives late: it must not commit the second one.
        await component.InvokeAsync(() => component.Instance.OnCellEditBlurAsync(version));
        Assert.AreSame(items[1], component.Instance.EditingItem);

        var current = int.Parse(component.Find("[data-bit-dtg-edit-version]").GetAttribute("data-bit-dtg-edit-version")!);
        component.Find("input.bit-dtg-editor").Input("Apricot");
        await component.InvokeAsync(() => component.Instance.OnCellEditBlurAsync(current));
        Assert.AreEqual("Apricot", items[1].Name);
        Assert.AreEqual(2, saved);
        Assert.IsNull(component.Instance.EditingItem);
    }

    [TestMethod]
    public void CellModeEscapeCancelsAndAnInvalidCellStaysOpen()
    {
        var items = CreateRows();
        var component = RenderCellEditGrid(items);

        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        component.Find("input.bit-dtg-editor").Input("99");
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.AreEqual(2.5, items[0].Price);
        Assert.IsNull(component.Instance.EditingItem);

        // A value that does not convert blocks the commit, so the cell stays open with its message.
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        component.Find("input.bit-dtg-editor").Input("abc");
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.IsNotNull(component.Instance.EditingItem);
        Assert.AreEqual(1, component.FindAll(".bit-dtg-editor-error").Count);
    }

    // A dialog, a panel or a modal of a cell's template stops no key, so the cell hears the keys pressed in it on their
    // way out too; the script tells the grid which those are (BitDataGrid.ts, reportNestedSurfaceKey), and the cell
    // leaves them to the surface: its Escape cancels no edit, its Delete deletes no row.
    [TestMethod]
    public async Task CellLeavesTheKeysOfASurfaceInItsContentAlone()
    {
        var items = CreateRows();
        var component = RenderCellEditGrid(items);

        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.IsNotNull(component.Instance.EditingItem);

        await component.InvokeAsync(() => component.Instance.OnNestedSurfaceKey(true));
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsNotNull(component.Instance.EditingItem, "the surface's Escape is not the cell's");

        await component.InvokeAsync(() => component.Instance.OnNestedSurfaceKey(false));
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsNull(component.Instance.EditingItem, "a key pressed in the grid again is the cell's");
    }

    [TestMethod]
    public async Task DeleteKeyOfASurfaceInACellDeletesNoRow()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.OnRowDelete, (TestRow r) => { items.Remove(r); });
        });

        await component.InvokeAsync(() => component.Instance.OnNestedSurfaceKey(true));
        component.Find(".bit-dtg-body > .bit-dtg-row .bit-dtg-cell")
            .KeyDown(new KeyboardEventArgs { Key = "Delete" });

        Assert.AreEqual(5, FirstCellTexts(component).Count);
    }

    [TestMethod]
    public void CellModeClaimsEscapeOnlyWhileACellIsOpen()
    {
        var component = RenderCellEditGrid(CreateRows());

        Assert.IsNull(DataCell(component, 0, 1).GetAttribute("data-bit-esc"),
            "with nothing open the press cancels nothing, so it is left to a surface around the grid");

        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        Assert.AreEqual("claim", DataCell(component, 0, 1).GetAttribute("data-bit-esc"), "the open cell cancels its edit");

        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsNull(component.Instance.EditingItem);
        Assert.IsNull(DataCell(component, 0, 1).GetAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void AModifiedEscapeCancelsNothingAndClosesNoChooser()
    {
        // Only the plain key is claimed, so only the plain key acts: one with a modifier is the surrounding surface's.
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.EditMode, BitDataGridEditMode.Cell);
            parameters.Add(p => p.ShowToolbar, true);
            parameters.Add(p => p.ShowColumnChooser, true);
        });

        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Enter" });
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Escape", ShiftKey = true });
        Assert.IsNotNull(component.Instance.EditingItem, "the open cell stays open");
        DataCell(component, 1, 0).KeyDown(new KeyboardEventArgs { Key = "Escape", CtrlKey = true });
        Assert.IsNotNull(component.Instance.EditingItem, "nor does another cell cancel it");

        component.Find(".bit-dtg-toolbar-end .bit-dtg-btn").Click();
        component.Find(".bit-dtg-column-chooser").KeyDown(new KeyboardEventArgs { Key = "Escape", AltKey = true });
        Assert.AreEqual(1, component.FindAll(".bit-dtg-column-chooser").Count, "the chooser stays open");
    }

    [TestMethod]
    public void RowModeCellsClaimEscapeWhileTheRowIsEdited()
    {
        var navigable = RenderGrid(CreateRows(), parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.CellNavigation, true);
        });

        Assert.IsNull(DataCell(navigable, 0, 0).GetAttribute("data-bit-esc"));

        navigable.FindAll(".bit-dtg-cell-command button")[0].Click(); // Edit
        Assert.AreEqual("claim", DataCell(navigable, 0, 0).GetAttribute("data-bit-esc"), "a cell of the edited row cancels the edit");
        Assert.AreEqual("claim", DataCell(navigable, 1, 0).GetAttribute("data-bit-esc"), "a cell of another row cancels it as well");

        DataCell(navigable, 1, 0).KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsNull(navigable.Instance.EditingItem);
        Assert.IsNull(DataCell(navigable, 1, 0).GetAttribute("data-bit-esc"));

        // Without cell navigation Escape is still the way out of the row's editors: the cells of the edited row claim
        // it and cancel the edit, handing the focus to the row's Edit button as Cancel does, while the other rows' cells
        // take no keys at all and claim nothing.
        var plain = RenderGrid(CreateRows(), parameters => parameters.Add(p => p.Editable, true));
        plain.FindAll(".bit-dtg-cell-command button")[0].Click(); // Edit
        Assert.IsNotNull(plain.Instance.EditingItem);
        Assert.AreEqual("claim", DataCell(plain, 0, 0).GetAttribute("data-bit-esc"), "a cell of the edited row cancels the edit");
        Assert.IsNull(DataCell(plain, 1, 0).GetAttribute("data-bit-esc"), "a cell of another row takes no keys");

        DataCell(plain, 0, 0).KeyDown(new KeyboardEventArgs { Key = "Escape", ShiftKey = true });
        Assert.IsNotNull(plain.Instance.EditingItem, "an Escape with a modifier is the surrounding surface's");

        DataCell(plain, 0, 0).KeyDown(new KeyboardEventArgs { Key = "Escape" });
        Assert.IsNull(plain.Instance.EditingItem);
        Assert.IsNull(DataCell(plain, 0, 0).GetAttribute("data-bit-esc"));
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.focusRowCommand"));
    }

    [TestMethod]
    public void RowModeEditButtonsHandTheFocusOnInsteadOfDroppingIt()
    {
        var items = CreateRows();
        var component = RenderGrid(items, parameters => parameters.Add(p => p.Editable, true));

        component.FindAll(".bit-dtg-cell-command button")[0].Click(); // Edit
        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.DataGrid.focusEditor"));
        Assert.IsNull(component.Instance.EditingColumnId, "Row mode opens the whole row");
        Assert.AreEqual(2, component.FindAll(".bit-dtg-editor").Count);

        component.FindAll(".bit-dtg-cell-command button")[0].Click(); // Save
        var focusCommand = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.DataGrid.focusRowCommand");
        Assert.AreEqual(int.Parse(component.FindAll(".bit-dtg-body > .bit-dtg-row")[0].GetAttribute("aria-rowindex")!), focusCommand.Arguments[1]);
    }

    [TestMethod]
    public void TriStateBooleanEditorUsesTheLocalizedTexts()
    {
        var rows = new List<NullableFlagRow> { new() { Flag = true } };
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<NullableFlagRow>>(0);
            builder.AddComponentParameter(1, "Field", "Flag");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<NullableFlagRow>>(parameters =>
        {
            parameters.Add(p => p.Items, rows);
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.Strings, new BitDataGridStrings { BooleanTrueText = "Yes", BooleanFalseText = "No" });
        });

        component.FindAll(".bit-dtg-cell-command button")[0].Click();
        CollectionAssert.AreEqual(new[] { "", "Yes", "No" },
            component.FindAll("select.bit-dtg-editor-tristate option").Select(o => o.TextContent).ToArray());
    }

    public class NullableFlagRow
    {
        public bool? Flag { get; set; }
    }

    [TestMethod]
    public void CellModeTabCommitsAndOpensTheNextEditableCell()
    {
        var items = CreateRows();
        var saved = 0;
        var component = RenderCellEditGrid(items, _ => saved++);

        DataCell(component, 0, 0).KeyDown(new KeyboardEventArgs { Key = "F2" });
        component.Find("input.bit-dtg-editor").Input("Blueberry");
        DataCell(component, 0, 0).KeyDown(new KeyboardEventArgs { Key = "Tab" });

        Assert.AreEqual("Blueberry", items[0].Name);
        Assert.AreEqual(1, saved);
        Assert.AreSame(items[0], component.Instance.EditingItem);
        Assert.AreEqual("Price", component.Instance.EditingColumnId);

        // Past the row's last editable cell the edit runs on to the next row...
        DataCell(component, 0, 1).KeyDown(new KeyboardEventArgs { Key = "Tab" });
        Assert.AreSame(items[1], component.Instance.EditingItem);
        Assert.AreEqual("Name", component.Instance.EditingColumnId);

        // ...and Shift+Tab walks back.
        DataCell(component, 1, 0).KeyDown(new KeyboardEventArgs { Key = "Tab", ShiftKey = true });
        Assert.AreSame(items[0], component.Instance.EditingItem);
        Assert.AreEqual("Price", component.Instance.EditingColumnId);
    }

    [TestMethod]
    public void ANumberFilterBoxKeepsANumberStillBeingTypedAndReadsADecimalComma()
    {
        var component = RenderGrid(configure: parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.FilterDebounce, 0);
        });
        IElement Box() => component.Find("input.bit-dtg-filter-input[inputmode=decimal]");

        // A number input would report "-" as an empty value, and the render after it would wipe the box.
        Assert.AreEqual("text", Box().GetAttribute("type"));
        Box().Input("-");
        Assert.AreEqual("-", Box().GetAttribute("value"), "a number not finished yet stays in the box");
        Assert.AreEqual(5, FirstCellTexts(component).Count, "and filters nothing");

        Box().Input("2,5");
        CollectionAssert.AreEqual(new[] { "Banana" }, FirstCellTexts(component).ToArray());
        Assert.AreEqual("2,5", Box().GetAttribute("value"));
    }

    [TestMethod]
    public async Task TypingIntoAnotherRowCommitsTheRowBeingEdited()
    {
        var items = CreateRows();
        var saved = new List<TestRow>();
        var component = RenderGrid(items, parameters =>
        {
            parameters.Add(p => p.Editable, true);
            parameters.Add(p => p.CellNavigation, true);
            parameters.Add(p => p.OnRowSave, (TestRow r) => saved.Add(r));
        });

        await component.InvokeAsync(() => component.Instance.BeginEditAsync(items[0], "Name"));
        component.Find("input.bit-dtg-editor").Input("Blueberry");

        // Row mode: a key typed on another row opens that row, but never by throwing away the open one's edits.
        DataCell(component, 1, 0).KeyDown(new KeyboardEventArgs { Key = "x" });
        Assert.AreEqual("Blueberry", items[0].Name);
        CollectionAssert.AreEqual(new[] { items[0] }, saved);
        Assert.AreSame(items[1], component.Instance.EditingItem);
    }

    [TestMethod]
    public async Task ABuiltInEditorShowsAValueChangedUnderIt()
    {
        var items = CreateRows();
        RenderFragment columns = builder =>
        {
            // A custom editor that sets another field as well, the way a dependent field does.
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "EditTemplate", (RenderFragment<TestRow>)(row => b =>
            {
                b.OpenElement(0, "button");
                b.AddAttribute(1, "class", "set-price");
                b.AddAttribute(2, "onclick", EventCallback.Factory.Create(this, () => row.Price = 42));
                b.CloseElement();
            }));
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
            builder.AddComponentParameter(4, "Field", "Price");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ChildContent, columns);
            parameters.Add(p => p.Editable, true);
        });

        await component.InvokeAsync(() => component.Instance.BeginEditAsync(items[0], "Price"));
        Assert.AreEqual("2.5", component.Find("input.bit-dtg-editor").GetAttribute("value"));

        component.Find(".set-price").Click();
        component.Render();
        Assert.AreEqual("42", component.Find("input.bit-dtg-editor").GetAttribute("value"));

        // What the user types into it is still theirs: their own keystrokes never rewrite the box.
        component.Find("input.bit-dtg-editor").Input("43");
        Assert.AreEqual("42", component.Find("input.bit-dtg-editor").GetAttribute("value"));
        Assert.AreEqual(42, items[0].Price, "buffered until the row is saved");
    }

    [TestMethod]
    public async Task AnEditorHandedAnotherColumnShowsThatColumnsValue()
    {
        var items = CreateRows();
        var nameVisible = true;
        RenderFragment Columns() => builder =>
        {
            builder.OpenComponent<BitDataGridColumn<TestRow>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "Visible", nameVisible);
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<TestRow>>(3);
            builder.AddComponentParameter(4, "Field", "Price");
            builder.CloseComponent();
        };
        var component = RenderComponent<BitDataGrid<TestRow>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ChildContent, Columns());
            parameters.Add(p => p.Editable, true);
        });

        await component.InvokeAsync(() => component.Instance.BeginEditAsync(items[0], "Name"));
        Assert.AreEqual("Banana", component.FindAll("input.bit-dtg-editor")[0].GetAttribute("value"));

        // Hiding Name moves Price into the first cell, and with it the editor that cell already held.
        nameVisible = false;
        component.Render(parameters => parameters.Add(p => p.ChildContent, Columns()));
        var editor = component.Find("input.bit-dtg-editor");
        Assert.AreEqual("Price", editor.GetAttribute("aria-label"));
        Assert.AreEqual("2.5", editor.GetAttribute("value"));
    }

    [TestMethod]
    public async Task ServerGridShouldNotReadAgainWhileItIsDisposedTogetherWithItsSortedColumn()
    {
        var component = RenderComponent<BitDataGridTeardownTest>();

        await component.InvokeAsync(() => component.Instance.Grid!.SortByAsync("Name", BitDataGridSortDirection.Ascending));

        var reads = component.Instance.Reads;

        component.Render(parameters => parameters.Add(p => p.Show, false));

        Assert.AreEqual(reads, component.Instance.Reads);
    }

    [TestMethod]
    public async Task ServerGridShouldStillReadAgainWhenTheSortedColumnIsRemovedFromAGridThatStays()
    {
        var component = RenderComponent<BitDataGridTeardownTest>();

        await component.InvokeAsync(() => component.Instance.Grid!.SortByAsync("Name", BitDataGridSortDirection.Ascending));

        var reads = component.Instance.Reads;

        component.Render(parameters => parameters.Add(p => p.ShowName, false));

        component.WaitForAssertion(() => Assert.AreEqual(reads + 1, component.Instance.Reads));
        Assert.AreEqual(0, component.Instance.Grid!.ActiveSorts.Count);
    }


    // ------------------------------------------------------------ Enum text

    public enum Fruit
    {
        [Display(Name = "Green apple")] Apple,
        Banana,
        [Display(Name = nameof(FruitTexts.Cherry), ResourceType = typeof(FruitTexts))] Cherry,
    }

    // Stands in for a strongly typed resource class: what a [Display] with a ResourceType reads its name from.
    public static class FruitTexts
    {
        public static string Cherry => "Cherry";
    }

    public enum Tide
    {
        [Display(Name = nameof(TideTexts.High), ResourceType = typeof(TideTexts))] High,
        Low,
    }

    // A resource whose text the one test reading a name off it in another "culture" changes, so no other test reads it.
    public static class TideTexts
    {
        public static string High { get; set; } = "High";
    }

    public enum Broken
    {
        // A resource class whose property is not public, which a [Display] cannot read a name off.
        [Display(Name = "Hidden", ResourceType = typeof(HiddenTexts))] Hidden,
        // A resource class without the property named.
        [Display(Name = "Missing", ResourceType = typeof(FruitTexts))] Missing,
        [Display(Name = "")] Blank,
    }

    public static class HiddenTexts
    {
        private static string Hidden => "Hidden text";
    }

    [Flags]
    public enum Access
    {
        None = 0,
        [Display(Name = "Read access")] Read = 1,
        [Display(Name = "Write access")] Write = 2,
        Delete = 4,
    }

    public enum Switch
    {
        Off = 0,
        [Display(Name = "Active")] Active = 1,
        Enabled = 1,
    }

    public class EnumRow<TValue>
    {
        public int Id { get; set; }
        public TValue Kind { get; set; } = default!;
        public string Code { get; set; } = string.Empty;
    }

    private IRenderedComponent<BitDataGrid<EnumRow<TValue>>> RenderEnumGrid<TValue>(
        IEnumerable<TValue> values,
        Action<ComponentParameterCollectionBuilder<BitDataGrid<EnumRow<TValue>>>>? configure = null,
        IReadOnlyDictionary<string, object?>? column = null,
        bool queryable = false)
    {
        var rows = values.Select((v, i) => new EnumRow<TValue> { Id = i + 1, Kind = v, Code = $"C{i + 1}" }).ToList();

        return RenderComponent<BitDataGrid<EnumRow<TValue>>>(parameters =>
        {
            parameters.Add(p => p.Items, queryable ? rows.AsQueryable() : rows);
            parameters.Add(p => p.ChildContent, KindColumn<TValue>(column));
            configure?.Invoke(parameters);
        });
    }

    private static RenderFragment KindColumn<TValue>(IReadOnlyDictionary<string, object?>? parameters) => builder =>
    {
        builder.OpenComponent<BitDataGridColumn<EnumRow<TValue>>>(0);
        builder.AddComponentParameter(1, "Field", "Kind");
        foreach (var (name, value) in parameters ?? new Dictionary<string, object?>())
        {
            builder.AddComponentParameter(2, name, value);
        }
        builder.CloseComponent();
    };

    private IRenderedComponent<BitDataGrid<EnumRow<Fruit>>> RenderFruitGrid(
        Func<object, string?>? valueText = null,
        Action<ComponentParameterCollectionBuilder<BitDataGrid<EnumRow<Fruit>>>>? configure = null)
        => RenderEnumGrid([Fruit.Apple, Fruit.Banana, Fruit.Cherry], configure,
                          valueText is null ? null : new Dictionary<string, object?> { ["ValueText"] = valueText });

    private static string[] CellTexts<TItem>(IRenderedComponent<BitDataGrid<TItem>> component)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row):not(.bit-dtg-placeholder-row):not(.bit-dtg-group-row)")
            .Select(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim())
            .ToArray();

    private static string[] GroupTitles<TItem>(IRenderedComponent<BitDataGrid<TItem>> component)
        => component.FindAll(".bit-dtg-group-title").Select(t => t.TextContent.Trim()).ToArray();

    private static string[] OptionTexts(IElement select)
        => select.QuerySelectorAll("option").Select(o => o.TextContent.Trim()).ToArray();

    private static string[] OptionValues(IElement select)
        => select.QuerySelectorAll("option").Select(o => o.GetAttribute("value") ?? string.Empty).ToArray();

    private static async Task<string> SheetXmlAsync<TItem>(IRenderedComponent<BitDataGrid<TItem>> component)
    {
        byte[] bytes = null!;
        await component.InvokeAsync(async () => bytes = await component.Instance.ToExcelAsync());
        using var stream = new System.IO.MemoryStream(bytes);
        using var zip = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read);
        using var reader = new System.IO.StreamReader(zip.GetEntry("xl/worksheets/sheet1.xml")!.Open());
        return reader.ReadToEnd();
    }

    [TestMethod]
    public void EnumColumnShouldShowItsMembersByTheirDisplayNamesInTheCellsAndTheFilter()
    {
        var component = RenderFruitGrid(configure: parameters => parameters.Add(p => p.Filterable, true));

        CollectionAssert.AreEqual(new[] { "Green apple", "Banana", "Cherry" }, CellTexts(component));

        var filter = component.Find("select.bit-dtg-filter-input");
        CollectionAssert.AreEqual(new[] { "All", "Green apple", "Banana", "Cherry" }, OptionTexts(filter));
        // The values stay the members' names, which is what the filter parses back.
        CollectionAssert.AreEqual(new[] { "", "Apple", "Banana", "Cherry" }, OptionValues(filter));

        filter.Change("Apple");

        CollectionAssert.AreEqual(new[] { "Green apple" }, CellTexts(component));
        Assert.AreEqual(Fruit.Apple, component.Instance.ActiveFilters.Single().Value);
    }

    [TestMethod]
    public void EnumColumnShouldShowItsMembersByTheirDisplayNamesInTheInlineEditor()
    {
        var component = RenderFruitGrid(configure: parameters => parameters.Add(p => p.Editable, true));

        component.FindAll(".bit-dtg-cell-command button")[0].Click();

        var editor = component.Find("select.bit-dtg-editor");
        CollectionAssert.AreEqual(new[] { "Green apple", "Banana", "Cherry" }, OptionTexts(editor));
        CollectionAssert.AreEqual(new[] { "Apple", "Banana", "Cherry" }, OptionValues(editor));
        Assert.AreEqual("Apple", editor.GetAttribute("value"));
    }

    [TestMethod]
    public void EnumColumnShouldShowItsMembersByTheirDisplayNamesInTheTooltipsAndTheRowLabels()
    {
        var component = RenderFruitGrid(configure: parameters =>
        {
            parameters.Add(p => p.ShowCellTooltips, true);
            parameters.Add(p => p.SelectionMode, BitSelectionMode.Multiple);
        });

        var cells = component.FindAll(".bit-dtg-body .bit-dtg-cell[title]");
        CollectionAssert.AreEqual(new[] { "Green apple", "Banana", "Cherry" }, cells.Select(c => c.GetAttribute("title")).ToArray());

        var checkboxes = component.FindAll(".bit-dtg-body input[type=checkbox]");
        Assert.AreEqual("Select row: Green apple", checkboxes[0].GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task EnumColumnShouldShowItsMembersByTheirDisplayNamesInTheGroupHeaders()
    {
        var component = RenderFruitGrid(configure: parameters => parameters.Add(p => p.Groupable, true));

        await component.InvokeAsync(() => component.Instance.GroupByAsync("Kind"));

        CollectionAssert.AreEqual(new[] { "Kind: Green apple", "Kind: Banana", "Kind: Cherry" }, GroupTitles(component));
        StringAssert.Contains(component.Find(".bit-dtg-group-cell button").GetAttribute("aria-label"), "Green apple");
    }

    [TestMethod]
    public void MinAndMaxAggregatesOfAnEnumColumnShouldShowTheMembersTheWayTheCellsDo()
    {
        var min = RenderEnumGrid([Fruit.Banana, Fruit.Apple, Fruit.Cherry], parameters => parameters.Add(p => p.ShowFooter, true),
            column: new Dictionary<string, object?> { ["Aggregate"] = BitDataGridAggregateType.Min });

        Assert.AreEqual("min Green apple", min.Find(".bit-dtg-footer-row").TextContent.Trim());

        var max = RenderEnumGrid([Fruit.Banana, Fruit.Apple], parameters => parameters.Add(p => p.ShowFooter, true),
            column: new Dictionary<string, object?>
            {
                ["Aggregate"] = BitDataGridAggregateType.Max,
                ["ValueText"] = (Func<object, string?>)(v => $"Fruit:{v}"),
            });

        Assert.AreEqual("max Fruit:Banana", max.Find(".bit-dtg-footer-row").TextContent.Trim());
    }

    [TestMethod, DoNotParallelize]
    public async Task EnumDisplayNameReadOffAResourceTypeShouldFollowTheResource()
    {
        var original = TideTexts.High;

        try
        {
            var component = RenderEnumGrid([Tide.High, Tide.Low], parameters =>
            {
                parameters.Add(p => p.Filterable, true);
                parameters.Add(p => p.Groupable, true);
            });
            await component.InvokeAsync(() => component.Instance.GroupByAsync("Kind"));

            Assert.AreEqual("High", CellTexts(component)[0]);
            Assert.AreEqual("Kind: High", GroupTitles(component)[0]);

            // A resource answers in the UI culture of the moment, so the name is read again when the culture changes:
            // the cells (whose rows render again for another culture), the options and the group headers alike.
            TideTexts.High = "Hoch";
            var uiCulture = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("de-DE");
            try
            {
                component.Render();
            }
            finally
            {
                CultureInfo.CurrentUICulture = uiCulture;
            }

            Assert.AreEqual("Hoch", CellTexts(component)[0]);
            Assert.AreEqual("Hoch", OptionTexts(component.Find("select.bit-dtg-filter-input"))[1]);
            Assert.AreEqual("Kind: Hoch", GroupTitles(component)[0]);
        }
        finally
        {
            TideTexts.High = original;
        }
    }

    [TestMethod]
    public void EnumMemberWhoseDisplayNameCannotBeReadShouldKeepItsOwnName()
    {
        var component = RenderEnumGrid([Broken.Hidden, Broken.Missing, Broken.Blank], parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        });

        CollectionAssert.AreEqual(new[] { "Hidden", "Missing", "Blank" }, CellTexts(component));
        CollectionAssert.AreEqual(new[] { "All", "Hidden", "Missing", "Blank" }, OptionTexts(component.Find("select.bit-dtg-filter-input")));
        StringAssert.Contains(component.Instance.ToCsv(), "Hidden");

        component.Find(".bit-dtg-search-input").Input("hid");
        CollectionAssert.AreEqual(new[] { "Hidden" }, CellTexts(component));
    }

    [TestMethod]
    public void FlagsEnumColumnShouldNameEachMemberOfACombination()
    {
        var component = RenderEnumGrid([Access.None, Access.Read, Access.Read | Access.Write, Access.Read | Access.Delete, (Access)8]);

        CollectionAssert.AreEqual(new[] { "None", "Read access", "Read access, Write access", "Read access, Delete", "8" }, CellTexts(component));
    }

    [TestMethod]
    public void AliasedEnumMembersShouldKeepTheirOwnTextsInTheOptions()
    {
        var component = RenderEnumGrid([Switch.Off, Switch.Active], parameters => parameters.Add(p => p.Filterable, true));

        var filter = component.Find("select.bit-dtg-filter-input");
        // Two members of one value: each option shows its own member, or the two could not be told apart.
        CollectionAssert.AreEquivalent(new[] { "All", "Off", "Active", "Enabled" }, OptionTexts(filter));
        CollectionAssert.AreEquivalent(new[] { "", "Off", "Active", "Enabled" }, OptionValues(filter));
    }

    [TestMethod]
    public void FormatShouldWriteAnEnumValueInPlaceOfItsDisplayName()
    {
        var component = RenderEnumGrid([Fruit.Apple, Fruit.Cherry], parameters => parameters.Add(p => p.Filterable, true),
            new Dictionary<string, object?> { ["Format"] = "D" });

        CollectionAssert.AreEqual(new[] { "0", "2" }, CellTexts(component));

        var filter = component.Find("select.bit-dtg-filter-input");
        CollectionAssert.AreEqual(new[] { "All", "0", "1", "2" }, OptionTexts(filter));
        CollectionAssert.AreEqual(new[] { "", "Apple", "Banana", "Cherry" }, OptionValues(filter));
    }

    [TestMethod]
    public async Task EnumColumnShouldExportItsMembersByTheirOwnNames()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.DataGrid.copyToClipboard", _ => true).SetResult(true);

        foreach (var valueText in new Func<object, string?>?[] { null, v => $"Fruit:{v}" })
        {
            var component = RenderFruitGrid(valueText, parameters => parameters.Add(p => p.ClipboardCopy, true));

            // The cells show the members by their text, while a file keeps the values an app reads back.
            Assert.AreEqual(valueText is null ? "Green apple" : "Fruit:Apple", CellTexts(component)[0]);

            Assert.AreEqual("Kind\r\nApple\r\nBanana\r\nCherry\r\n", component.Instance.ToCsv());

            var row = component.Instance.Items!.First();
            await component.InvokeAsync(() => component.Instance.CopyToClipboardAsync(row));
            var payload = (string)Context.JSInterop.Invocations["BitBlazorUI.DataGrid.copyToClipboard"].Last().Arguments[0]!;
            Assert.AreEqual("Kind\r\nApple\r\n", payload);

            var sheet = await SheetXmlAsync(component);
            StringAssert.Contains(sheet, "<t xml:space=\"preserve\">Apple</t>");
            Assert.IsFalse(sheet.Contains("Green apple") || sheet.Contains("Fruit:"), "an export must keep the members' names");
        }
    }

    [TestMethod]
    public async Task ValueTextShouldNotBeHandedTheExportValue()
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.DataGrid.copyToClipboard", _ => true).SetResult(true);

        // A ValueText written for the column's own values: handed anything else, it would throw.
        var component = RenderEnumGrid([Fruit.Apple, Fruit.Banana], parameters =>
        {
            parameters.Add(p => p.ClipboardCopy, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        }, new Dictionary<string, object?>
        {
            ["ValueText"] = (Func<object, string?>)(v => ((Fruit)v).ToString().ToUpperInvariant()),
            ["ExportValue"] = (Func<EnumRow<Fruit>, object?>)(r => r.Code),
        });

        CollectionAssert.AreEqual(new[] { "APPLE", "BANANA" }, CellTexts(component));
        Assert.AreEqual("Kind\r\nC1\r\nC2\r\n", component.Instance.ToCsv());

        await component.InvokeAsync(() => component.Instance.CopyToClipboardAsync(component.Instance.Items!.First()));
        Assert.AreEqual("Kind\r\nC1\r\n", (string)Context.JSInterop.Invocations["BitBlazorUI.DataGrid.copyToClipboard"].Single().Arguments[0]!);
        StringAssert.Contains(await SheetXmlAsync(component), "<t xml:space=\"preserve\">C2</t>");

        // The quick search of a column with an ExportValue matches that value.
        component.Find(".bit-dtg-search-input").Input("c2");
        CollectionAssert.AreEqual(new[] { "BANANA" }, CellTexts(component));
    }

    [TestMethod]
    public void ValueTextShouldWriteTheValueWhereverTheGridShowsIt()
    {
        string? Translate(object value) => value is Fruit.Banana ? null : $"Fruit:{value}";

        var component = RenderFruitGrid(Translate, parameters =>
        {
            parameters.Add(p => p.Filterable, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        });

        // Banana is left to the default text by the null the delegate returns for it.
        CollectionAssert.AreEqual(new[] { "Fruit:Apple", "Banana", "Fruit:Cherry" }, CellTexts(component));
        CollectionAssert.AreEqual(new[] { "All", "Fruit:Apple", "Banana", "Fruit:Cherry" }, OptionTexts(component.Find("select.bit-dtg-filter-input")));

        // The quick search matches the text the cells show, not the members' names.
        component.Find(".bit-dtg-search-input").Input("fruit:ch");
        CollectionAssert.AreEqual(new[] { "Fruit:Cherry" }, CellTexts(component));
    }

    [TestMethod]
    public void ValueTextShouldWriteTheOptionsOfTheEnumEditor()
    {
        var component = RenderFruitGrid(value => $"Fruit:{value}", parameters => parameters.Add(p => p.Editable, true));

        component.FindAll(".bit-dtg-cell-command button")[0].Click();

        CollectionAssert.AreEqual(new[] { "Fruit:Apple", "Fruit:Banana", "Fruit:Cherry" }, OptionTexts(component.Find("select.bit-dtg-editor")));
    }

    [TestMethod]
    public async Task AnotherValueTextShouldReachTheGroupHeadersAndTheQuickSearch()
    {
        var component = RenderFruitGrid(configure: parameters =>
        {
            parameters.Add(p => p.Groupable, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        });
        await component.InvokeAsync(() => component.Instance.GroupByAsync("Kind"));
        Assert.AreEqual("Kind: Green apple", GroupTitles(component)[0]);

        // Nothing shows "fruit:b" yet.
        component.Find(".bit-dtg-search-input").Input("fruit:b");
        Assert.AreEqual(0, GroupTitles(component).Length);

        // The search the view was worked out with is worked out again with the new text, and the header writes it.
        component.Render(parameters => parameters.Add(p => p.ChildContent,
            KindColumn<Fruit>(new Dictionary<string, object?> { ["ValueText"] = (Func<object, string?>)(v => $"Fruit:{v}") })));

        CollectionAssert.AreEqual(new[] { "Kind: Fruit:Banana" }, GroupTitles(component));
    }

    [TestMethod]
    public void QueryableQuickSearchShouldMatchTheMembersOfAnEnumColumnByTheirText()
    {
        var component = RenderEnumGrid([Fruit.Apple, Fruit.Banana, Fruit.Cherry], parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchDebounce, 0);
        }, queryable: true);

        component.Find(".bit-dtg-search-input").Input("green");
        CollectionAssert.AreEqual(new[] { "Green apple" }, CellTexts(component));

        component.Find(".bit-dtg-search-input").Input("an");
        CollectionAssert.AreEqual(new[] { "Banana" }, CellTexts(component));

        // A term no member's text holds matches no row, rather than leaving the search off.
        component.Find(".bit-dtg-search-input").Input("zzz");
        Assert.AreEqual(0, CellTexts(component).Length);
    }

    [TestMethod]
    public void BooleanColumnShouldOfferTheValueTextOfTrueAndFalse()
    {
        var yesNo = new Dictionary<string, object?> { ["ValueText"] = (Func<object, string?>)(v => (bool)v ? "Yes" : "No") };

        var filtered = RenderEnumGrid([true, false], parameters => parameters.Add(p => p.Filterable, true), yesNo);
        CollectionAssert.AreEqual(new[] { "Yes", "No" }, CellTexts(filtered));
        CollectionAssert.AreEqual(new[] { "All", "Yes", "No" }, OptionTexts(filtered.Find("select.bit-dtg-filter-input")));

        var edited = RenderEnumGrid(new bool?[] { true, null }, parameters => parameters.Add(p => p.Editable, true), yesNo);
        edited.FindAll(".bit-dtg-cell-command button")[0].Click();
        CollectionAssert.AreEqual(new[] { "", "Yes", "No" }, OptionTexts(edited.Find("select.bit-dtg-editor-tristate")));
    }

    [TestMethod]
    public async Task TextFilterOfAnInMemorySourceShouldMatchTheValueText()
    {
        var component = RenderEnumGrid(["X1", "Y2"], column: new Dictionary<string, object?>
        {
            ["ValueText"] = (Func<object, string?>)(v => (string)v == "X1" ? "Express" : null),
        });

        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Kind", BitDataGridFilterOperator.Contains, "express"));
        CollectionAssert.AreEqual(new[] { "Express" }, CellTexts(component));

        // A value the delegate leaves to its own text is matched by it.
        await component.InvokeAsync(() => component.Instance.ApplyFilterAsync("Kind", BitDataGridFilterOperator.StartsWith, "y"));
        CollectionAssert.AreEqual(new[] { "Y2" }, CellTexts(component));
    }

    [TestMethod]
    public void EnumDisplayNamesShouldBeReadOnceAndSafely()
    {
        Assert.AreEqual("Green apple", Fruit.Apple.FindDisplayName());
        Assert.IsNull(Fruit.Banana.FindDisplayName());
        Assert.AreEqual("Banana", Fruit.Banana.GetDisplayName());

        Assert.IsNull(Broken.Hidden.FindDisplayName(), "a resource property that is not public gives no name, rather than throwing");
        Assert.IsNull(Broken.Missing.FindDisplayName(), "a resource type without the property gives no name, rather than throwing");
        Assert.IsNull(Broken.Blank.FindDisplayName(), "an empty name is no name");
        Assert.AreEqual("Blank", Broken.Blank.GetDisplayName());

        Assert.AreEqual("Read access, Write access", (Access.Read | Access.Write).FindDisplayName());
        Assert.IsNull((Access.Delete | (Access)8).FindDisplayName(), "a value Enum writes as a number has no member to name");
        Assert.AreSame(EnumExtensions.GetEnumMembers(typeof(Fruit)), EnumExtensions.GetEnumMembers(typeof(Fruit)), "the members of a type are read once");
    }
}
