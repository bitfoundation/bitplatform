using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

/// <summary>
/// The grid's filter tree (BL-57 §9, stage 4): AdvancedFilter in every data mode, together with the search and the column
/// filters; the fields the columns and FilterFields make; binding it one way and both ways; clearing, state, exports and
/// announcements; and the BitDataGridFilterBuilder beside the columns, whose panel applies nothing until it is told to.
/// </summary>
[TestClass]
public class BitDataGridAdvancedFilterTests : BunitTestContext
{
    public enum Level { Low, [Display(Name = "Middle")] Mid, High }

    public class Row
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public decimal? Price { get; set; }
        public Level Level { get; set; }
        public bool Active { get; set; }
        public DateTime Created { get; set; }
        public string Secret { get; set; } = "hidden";
        public List<Row> Children { get; set; } = [];
    }

    private static List<Row> Rows() =>
    [
        new() { Id = 1, Name = "Apple", Price = 10, Level = Level.Low, Active = true, Created = new(2024, 1, 1) },
        new() { Id = 2, Name = "banana", Price = null, Level = Level.Mid, Active = false, Created = new(2024, 1, 2) },
        new() { Id = 3, Name = "Cherry", Price = 25, Level = Level.High, Active = true, Created = new(2024, 2, 1) },
        new() { Id = 4, Name = null, Price = 7, Level = Level.Mid, Active = true, Created = new(2024, 3, 1) },
        new() { Id = 5, Name = "Apricot", Price = 40, Level = Level.High, Active = false, Created = new(2024, 4, 1), Secret = "vip" },
    ];

    private static BitDataGridFilterDescriptor C(string field, BitDataGridFilterOperator op, object? value = null)
        => new() { ColumnId = field, Operator = op, Value = value };

    private static BitDataGridFilterGroup All(params BitDataGridFilterNode[] children) => new() { Children = [.. children] };

    private static BitDataGridFilterGroup Any(params BitDataGridFilterNode[] children) => new() { Logic = BitDataGridFilterLogic.Or, Children = [.. children] };

    // Name starts with "ap", or the price is under 8: rows 1, 4 and 5.
    private static BitDataGridFilterGroup ApOrCheap() => Any(C("Name", BitDataGridFilterOperator.StartsWith, "ap"), C("Price", BitDataGridFilterOperator.LessThan, 8m));

    private static RenderFragment Columns(bool builder = false, Action<Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder>? extra = null, string? unfilterable = null) => b =>
    {
        foreach (var field in new[] { "Id", "Name", "Price", "Level", "Active", "Created" })
        {
            b.OpenComponent<BitDataGridColumn<Row>>(0);
            b.SetKey(field);
            b.AddComponentParameter(1, "Field", field);
            b.AddComponentParameter(2, "Filterable", field == unfilterable ? false : (bool?)null);
            b.CloseComponent();
        }

        if (builder)
        {
            b.OpenComponent<BitDataGridFilterBuilder<Row>>(3);
            b.CloseComponent();
        }

        extra?.Invoke(b);
    };

    private IRenderedComponent<BitDataGrid<Row>> RenderGrid(Action<ComponentParameterCollectionBuilder<BitDataGrid<Row>>>? configure = null, bool builder = false, IEnumerable<Row>? items = null, RenderFragment? columns = null)
        => RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(c => c.Items, items ?? Rows());
            p.Add(c => c.KeyField, (Func<Row, object>)(r => r.Id));
            p.Add(c => c.ChildContent, columns ?? Columns(builder));
            configure?.Invoke(p);
        });

    private static string Ids(IRenderedComponent<BitDataGrid<Row>> grid)
        => string.Join(",", grid.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row):not(.bit-dtg-placeholder-row)")
                                .Select(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim('▾', '▸', ' ', '\n', '\r')).Where(t => int.TryParse(t, out _)));

    private static string Said(IRenderedComponent<BitDataGrid<Row>> grid) => grid.Find(".bit-dtg-visually-hidden[role=status]").TextContent;

    private static IElement? BuilderButton(IRenderedComponent<BitDataGrid<Row>> grid) => grid.FindAll(".bit-dtg-toolbar button[aria-haspopup=dialog]").SingleOrDefault();

    private static async Task OpenBuilderAsync(IRenderedComponent<BitDataGrid<Row>> grid) => await BuilderButton(grid)!.ClickAsync(new());

    private static async Task PressAsync(IRenderedComponent<BitDataGrid<Row>> grid, string text)
        => await grid.FindAll(".bit-dtg-fba button").Single(b => b.TextContent.Trim() == text).ClickAsync(new());

    private static BitFilterBuilder Builder(IRenderedComponent<BitDataGrid<Row>> grid) => grid.FindComponent<BitFilterBuilder>().Instance;

    private static bool PanelOpen(IRenderedComponent<BitDataGrid<Row>> grid) => grid.FindComponent<BitPanel>().Instance.IsOpen;

    // ------------------------------------------------------------------------------------------------ The data modes

    [TestMethod]
    [DataRow(false, DisplayName = "In memory")]
    [DataRow(true, DisplayName = "IQueryable")]
    public async Task AFilterTree_IsAppliedWithTheSearchAndTheColumnFilters(bool queryable)
    {
        var rows = Rows();
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, ApOrCheap()), items: queryable ? rows.AsQueryable() : rows);
        Assert.AreEqual("1,4,5", Ids(grid));
        Assert.AreEqual(3, grid.Instance.TotalCount);

        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Active", BitDataGridFilterOperator.Equals, true));
        Assert.AreEqual("1,4", Ids(grid));

        await grid.InvokeAsync(() => grid.Instance.SearchAsync("appl"));
        Assert.AreEqual("1", Ids(grid));

        IReadOnlyList<Row> view = [];
        await grid.InvokeAsync(async () => view = await grid.Instance.GetViewItemsAsync());
        Assert.AreEqual(1, view.Count);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "In memory")]
    [DataRow(true, DisplayName = "IQueryable")]
    public async Task AnExport_TheFooterAndThePages_AreOfTheRowsTheFilterKeeps(bool queryable)
    {
        var rows = Rows();
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, ApOrCheap());
            p.Add(c => c.Pageable, true);
            p.Add(c => c.PageSize, 2);
            p.Add(c => c.ShowFooter, true);
        }, items: queryable ? rows.AsQueryable() : rows, columns: Columns(extra: b =>
        {
            b.OpenComponent<BitDataGridColumn<Row>>(9);
            b.AddComponentParameter(10, "Field", "Price");
            b.AddComponentParameter(11, "ColumnId", "Sum");
            b.AddComponentParameter(12, "Aggregate", BitDataGridAggregateType.Sum);
            b.CloseComponent();
        }));

        Assert.AreEqual("1,4", Ids(grid));
        Assert.AreEqual(2, grid.Instance.TotalPages);
        StringAssert.Contains(grid.Find(".bit-dtg-footer").TextContent, "57");

        var csv = "";
        await grid.InvokeAsync(async () => csv = await grid.Instance.ToCsvAsync());
        StringAssert.Contains(csv, "Apricot");
        Assert.IsFalse(csv.Contains("Cherry"));
        Assert.IsFalse(csv.Contains("banana"));
    }

    [TestMethod]
    public void ATree_IsPrunedToTheBranchesWithAMatch()
    {
        List<Row> roots =
        [
            new() { Id = 1, Name = "Fruit", Children = [new() { Id = 11, Name = "Apple", Price = 10 }, new() { Id = 12, Name = "Cherry", Price = 25 }] },
            new() { Id = 2, Name = "Drinks", Children = [new() { Id = 21, Name = "Tea", Price = 30 }] },
        ];
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.ChildrenSelector, (Func<Row, IEnumerable<Row>?>)(r => r.Children));
            p.Add(c => c.AdvancedFilter, All(C("Price", BitDataGridFilterOperator.LessThan, 20m)));
        }, items: roots, builder: true);

        Assert.AreEqual("1,11", Ids(grid));
        Assert.AreEqual("1", BuilderButton(grid)!.QuerySelector(".bit-dtg-btn-cnt")!.TextContent);

        grid.Render(p => p.Add(c => c.AdvancedFilter, All(C("Price", BitDataGridFilterOperator.GreaterThan, 28m))));
        Assert.AreEqual("2,21", Ids(grid));
    }

    [TestMethod]
    public void ALazyTree_IsNotFiltered_AndHasNoFilterBuilder()
    {
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.OnLoadChildren, (Func<BitDataGridChildrenRequest<Row>, Task<IEnumerable<Row>?>>)(_ => Task.FromResult<IEnumerable<Row>?>([])));
            p.Add(c => c.AdvancedFilter, All(C("Name", BitDataGridFilterOperator.Equals, "Apple")));
        }, builder: true);

        Assert.AreEqual("1,2,3,4,5", Ids(grid));
        Assert.IsNull(BuilderButton(grid));
    }

    public enum Remote { Paged, Virtualized, Infinite }

    [TestMethod]
    [DataRow(Remote.Paged)]
    [DataRow(Remote.Virtualized)]
    [DataRow(Remote.Infinite)]
    public async Task ARequest_CarriesACopyOfTheFilter_WhichTheHandlerApplies(Remote mode)
    {
        List<BitDataGridReadRequest> requests = [];
        List<BitDataGridFilterField> served = [new() { Id = "Name", ValueType = typeof(string) }, new() { Id = "Price", ValueType = typeof(decimal?) }];
        Task<BitDataGridReadResult<Row>> Read(BitDataGridReadRequest request)
        {
            requests.Add(request);
            var kept = BitDataGridFilter.Apply(Rows(), request.AdvancedFilter, served).ToList();
            // What a handler does to its request is its own affair.
            request.AdvancedFilter?.Children.Clear();
            return Task.FromResult(new BitDataGridReadResult<Row>(kept.Skip(request.Skip).Take(request.Take ?? int.MaxValue).ToList(), kept.Count));
        }

        var filter = ApOrCheap();
        var grid = RenderComponent<BitDataGrid<Row>>(p =>
        {
            if (mode is Remote.Infinite) p.Add(c => c.OnLoadMore, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)Read);
            else p.Add(c => c.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)Read);
            p.Add(c => c.Virtualize, mode is Remote.Virtualized);
            p.Add(c => c.Height, "300px");
            p.Add(c => c.AdvancedFilter, filter);
            p.Add(c => c.ChildContent, Columns(builder: true));
        });

        if (mode is not Remote.Virtualized) grid.WaitForAssertion(() => Assert.AreEqual("1,4,5", Ids(grid)));
        Assert.AreEqual(2, filter.Children.Count);
        // The grid cannot see what the data source applied, so it counts what is complete.
        Assert.AreEqual("2", BuilderButton(grid)!.QuerySelector(".bit-dtg-btn-cnt")!.TextContent);

        IReadOnlyList<Row> all = [];
        await grid.InvokeAsync(async () => all = await grid.Instance.GetViewItemsAsync());
        CollectionAssert.AreEqual(new[] { 1, 4, 5 }, all.Select(r => r.Id).ToArray());

        requests.Clear();
        await grid.InvokeAsync(() => grid.Instance.ClearAdvancedFilterAsync());
        Assert.IsTrue(requests.Count > 0 && requests.All(r => r.AdvancedFilter is null));

        // Nothing to filter by is no filter to the handler.
        requests.Clear();
        grid.Render(p => p.Add(c => c.AdvancedFilter, All(All())));
        await grid.InvokeAsync(() => grid.Instance.RefreshAsync());
        Assert.IsTrue(requests.Count > 0 && requests.All(r => r.AdvancedFilter is null));
    }

    // ---------------------------------------------------------------------------------------------------- The fields

    [TestMethod]
    public void AConditionOnWhatIsNoField_IsLeftOut_UntilFilterFieldsListsIt()
    {
        var filter = All(C("Secret", BitDataGridFilterOperator.Equals, "vip"));
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, filter), builder: true);
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
        Assert.IsNull(BuilderButton(grid)!.QuerySelector(".bit-dtg-btn-cnt"));

        grid.Render(p => p.Add(c => c.FilterFields, [new() { Id = "Secret", ValueType = typeof(string) }]));
        Assert.AreEqual("5", Ids(grid));

        grid.Render(p => p.Add(c => c.FilterFields, null));
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
    }

    [TestMethod]
    public void AFilterField_TakesThePlaceOfTheColumnsOfItsId()
    {
        var filter = All(C("Name", BitDataGridFilterOperator.Contains, "an"));
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, filter));
        Assert.AreEqual("2", Ids(grid));

        grid.Render(p => p.Add(c => c.FilterFields, [new() { Id = "Name", ValueType = typeof(string), Operators = [BitDataGridFilterOperator.Equals] }]));
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
    }

    [TestMethod]
    public async Task TheFieldsAreTheColumnsWithAField_HiddenOnesToo_ButForThoseKeptFromFiltering()
    {
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.FilterFields, [new() { Id = "Secret", Title = "The secret", ValueType = typeof(string) }]);
            p.Add(c => c.AdvancedFilter, All(C("Created", BitDataGridFilterOperator.GreaterThan, new DateTime(2024, 3, 15))));
        }, columns: Columns(builder: true, unfilterable: "Created", extra: b =>
        {
            b.OpenComponent<BitDataGridColumn<Row>>(20);
            b.AddComponentParameter(21, "ColumnId", "Actions");
            b.AddComponentParameter(22, "Template", (RenderFragment<Row>)(_ => _ => { }));
            b.CloseComponent();
            b.OpenComponent<BitDataGridColumn<Row>>(23);
            b.AddComponentParameter(24, "Field", "Secret");
            b.AddComponentParameter(25, "ColumnId", "Hidden");
            b.AddComponentParameter(26, "Visible", false);
            b.CloseComponent();
        }));
        Assert.AreEqual("1,2,3,4,5", Ids(grid));

        await OpenBuilderAsync(grid);

        var fields = Builder(grid).Fields!.ToList();
        CollectionAssert.AreEqual(new[] { "Id", "Name", "Price", "Level", "Active", "Hidden", "Secret" }, fields.Select(f => f.Id).ToArray());
        CollectionAssert.AreEqual(new[] { "Low", "Middle", "High" }, fields[3].Options!.Select(o => o.Text).ToArray());
        Assert.IsNull(fields[4].Options);
    }

    [TestMethod]
    public void TheTextAColumnShows_IsWhatTheTextOperatorsMatchInMemory()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, All(C("Name", BitDataGridFilterOperator.StartsWith, "fresh a"))), columns: b =>
        {
            b.OpenComponent<BitDataGridColumn<Row>>(0);
            b.AddComponentParameter(1, "Field", "Id");
            b.CloseComponent();
            b.OpenComponent<BitDataGridColumn<Row>>(2);
            b.AddComponentParameter(3, "Field", "Name");
            b.AddComponentParameter(4, "ValueText", (Func<object?, string?>)(v => v is string s ? $"Fresh {s}" : null));
            b.CloseComponent();
        });

        Assert.AreEqual("1,5", Ids(grid));
    }

    // --------------------------------------------------------------------------------------------------- The parameter

    [TestMethod]
    public async Task TheSameFilterWrittenInlineAgain_ChangesNothing_AndAnotherOneGoesToTheFirstPage()
    {
        var reads = 0;
        var grid = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(c => c.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)(_ => { reads++; return Task.FromResult(new BitDataGridReadResult<Row>(Rows().Take(2).ToList(), 5)); }));
            p.Add(c => c.Pageable, true);
            p.Add(c => c.PageSize, 2);
            p.Add(c => c.AdvancedFilter, ApOrCheap());
            p.Add(c => c.ChildContent, Columns());
        });
        await grid.InvokeAsync(() => grid.Instance.GoToPageAsync(2));
        Assert.AreEqual(2, reads);

        grid.Render(p => p.Add(c => c.AdvancedFilter, ApOrCheap()));
        Assert.AreEqual(2, reads);
        Assert.AreEqual(2, grid.Instance.CurrentPage);

        grid.Render(p => p.Add(c => c.AdvancedFilter, All(C("Id", BitDataGridFilterOperator.Equals, 1))));
        Assert.AreEqual(3, reads);
        Assert.AreEqual(1, grid.Instance.CurrentPage);
    }

    [TestMethod]
    public async Task AParentThatDoesNotBindIt_NeverTakesBackWhatWasApplied()
    {
        List<BitDataGridFilterGroup?> raised = [];
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, ApOrCheap());
            p.Add(c => c.AdvancedFilterChanged, raised.Add);
        });

        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(All(C("Id", BitDataGridFilterOperator.Equals, 2))));
        Assert.AreEqual("2", Ids(grid));
        Assert.AreEqual(1, raised.Count);

        grid.Render(p => p.Add(c => c.AdvancedFilter, ApOrCheap()));
        Assert.AreEqual("2", Ids(grid));

        // Its own change is taken.
        grid.Render(p => p.Add(c => c.AdvancedFilter, null));
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
        Assert.AreEqual(1, raised.Count);
    }

    [TestMethod]
    public async Task ApplyingAndClearing_RaiseTheCallbackOnce_AndAreAnnouncedWithTheRowsLeft()
    {
        List<BitDataGridFilterGroup?> raised = [];
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilterChanged, raised.Add));

        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(ApOrCheap()));
        StringAssert.Contains(Said(grid), "Filter applied. Rows: 3");
        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(ApOrCheap()));
        Assert.AreEqual(1, raised.Count);

        await grid.InvokeAsync(() => grid.Instance.ClearAdvancedFilterAsync());
        StringAssert.Contains(Said(grid), "Filter cleared. Rows: 5");
        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(All(All())));
        Assert.AreEqual(2, raised.Count);
        Assert.IsNull(raised[1]);
    }

    [TestMethod]
    public async Task ClearFilters_RemovesBothKinds_RaisingOnlyForTheOneThereWas()
    {
        List<BitDataGridFilterGroup?> raised = [];
        var columnFilters = 0;
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.ShowToolbar, true);
            p.Add(c => c.AdvancedFilterChanged, raised.Add);
            p.Add(c => c.OnFilterChange, () => columnFilters++);
        });
        Assert.AreEqual(0, grid.FindAll(".bit-dtg-toolbar .bit-dtg-btn").Count);

        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(ApOrCheap()));
        await grid.Find(".bit-dtg-toolbar .bit-dtg-btn").ClickAsync(new());
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
        Assert.AreEqual(2, raised.Count);
        Assert.AreEqual(0, columnFilters);

        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(ApOrCheap()));
        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Active", BitDataGridFilterOperator.Equals, true));
        await grid.InvokeAsync(() => grid.Instance.ClearFiltersAsync());
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
        Assert.AreEqual(4, raised.Count);
        Assert.AreEqual(2, columnFilters);
    }

    [TestMethod]
    public async Task State_CarriesTheFilterThroughJson_WithItsValuesTyped()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, All(C("Level", BitDataGridFilterOperator.In, new List<object?> { Level.Mid, Level.High }), Any(C("Price", BitDataGridFilterOperator.GreaterThan, 20m), C("Created", BitDataGridFilterOperator.LessThan, new DateTime(2024, 1, 15))))));
        Assert.AreEqual("2,3,5", Ids(grid));

        BitDataGridState state = null!;
        await grid.InvokeAsync(() => state = grid.Instance.GetState());
        // What is done to a snapshot is done to it alone.
        var json = JsonSerializer.Serialize(state);
        state.AdvancedFilter!.Children.Clear();
        Assert.AreEqual(2, grid.Instance.ActiveAdvancedFilter!.Children.Count);

        List<BitDataGridFilterGroup?> raised = [];
        var restored = RenderGrid(p => p.Add(c => c.AdvancedFilterChanged, raised.Add));
        await restored.InvokeAsync(() => restored.Instance.ApplyStateAsync(JsonSerializer.Deserialize<BitDataGridState>(json)!));
        Assert.AreEqual("2,3,5", Ids(restored));
        Assert.AreEqual(0, raised.Count);

        var active = restored.Instance.ActiveAdvancedFilter!;
        CollectionAssert.AreEqual(new object[] { Level.Mid, Level.High }, ((IEnumerable<object?>)((BitDataGridFilterDescriptor)active.Children[0]).Value!).ToArray());
        Assert.AreEqual(20m, ((BitDataGridFilterDescriptor)((BitDataGridFilterGroup)active.Children[1]).Children[0]).Value);

        // A snapshot from before there was a filter tree has none.
        await restored.InvokeAsync(() => restored.Instance.ApplyStateAsync(new BitDataGridState()));
        Assert.AreEqual("1,2,3,4,5", Ids(restored));
    }

    [TestMethod]
    public void RowsAreNotReordered_WhileAFilterTreeHidesSomeOfThem()
    {
        var grid = RenderGrid(p => p.Add(c => c.RowReorderable, true));
        Assert.AreEqual(5, grid.FindAll(".bit-dtg-row[data-ri]").Count);

        grid.Render(p => p.Add(c => c.AdvancedFilter, ApOrCheap()));
        Assert.AreEqual(0, grid.FindAll(".bit-dtg-row[data-ri]").Count);
    }

    [TestMethod]
    public void AFilterThatKeepsNoRow_SaysThereAreNoMatches()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, All(C("Name", BitDataGridFilterOperator.Equals, "nothing"))));

        StringAssert.Contains(grid.Find(".bit-dtg-empty").TextContent, new BitDataGridStrings().NoMatchesText);
    }

    [TestMethod]
    public void NothingAFilterHolds_TakesThePageDown()
    {
        var self = new BitDataGridFilterGroup();
        self.Children.Add(self);
        self.Children.Add(null!);
        self.Children.Add(C("Name", (BitDataGridFilterOperator)999, new object()));
        self.Children.Add(C("Price", BitDataGridFilterOperator.In, default(JsonElement)));
        self.Children.Add(C(null!, BitDataGridFilterOperator.Equals, double.NaN));
        self.Children.Add(C("Id", BitDataGridFilterOperator.Equals, "not a number"));

        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, self), builder: true);
        Assert.AreEqual("1,2,3,4,5", Ids(grid));

        grid.Render(p => p.Add(c => c.AdvancedFilter, new BitDataGridFilterGroup { Children = null! }));
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
    }

    [TestMethod]
    [DataRow(false, DisplayName = "In memory")]
    [DataRow(true, DisplayName = "IQueryable")]
    public async Task AColumnFiltersTextEquality_IgnoresCaseInBothPipelines(bool queryable)
    {
        var rows = Rows();
        var grid = RenderGrid(items: queryable ? rows.AsQueryable() : rows);

        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.Equals, "BANANA"));
        Assert.AreEqual("2", Ids(grid));

        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Name", BitDataGridFilterOperator.NotEquals, "BANANA"));
        Assert.AreEqual("1,3,4,5", Ids(grid));
    }

    // ------------------------------------------------------------------------------------- A filter changed in place

    [TestMethod]
    [DataRow("apply", DisplayName = "ApplyAdvancedFilterAsync")]
    [DataRow("clear", DisplayName = "ClearAdvancedFilterAsync")]
    [DataRow("clear all", DisplayName = "ClearFiltersAsync")]
    public async Task TheAppliedFilterEmptiedInPlace_IsRemovedOnceAppliedOrCleared(string by)
    {
        List<BitDataGridFilterGroup?> raised = [];
        var filter = ApOrCheap();
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, filter);
            p.Add(c => c.AdvancedFilterChanged, raised.Add);
        });

        filter.Children.Clear();
        for (var i = 0; i < 2; i++)
        {
            await grid.InvokeAsync(() => by switch
            {
                "apply" => grid.Instance.ApplyAdvancedFilterAsync(filter),
                "clear" => grid.Instance.ClearAdvancedFilterAsync(),
                _ => grid.Instance.ClearFiltersAsync(),
            });

            // The second time there is nothing left to remove.
            Assert.AreEqual("1,2,3,4,5", Ids(grid));
            Assert.AreEqual(1, raised.Count);
            Assert.IsNull(raised[0]);
        }
    }

    [TestMethod]
    public async Task AFilterChangedInPlace_IsTakenBackByTheParametersFilterAsItWas()
    {
        var filter = ApOrCheap();
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, filter);
            p.Add(c => c.Pageable, true);
            p.Add(c => c.PageSize, 2);
        });

        filter.Children.Clear();
        filter.Children.Add(C("Id", BitDataGridFilterOperator.GreaterThan, 1));
        await grid.InvokeAsync(() => grid.Instance.RefreshAsync());
        await grid.InvokeAsync(() => grid.Instance.GoToPageAsync(2));
        Assert.AreEqual("4,5", Ids(grid));

        grid.Render(p => p.Add(c => c.AdvancedFilter, ApOrCheap()));
        Assert.AreEqual(1, grid.Instance.CurrentPage);
        Assert.AreEqual("1,4", Ids(grid));
    }

    [TestMethod]
    public void AnotherFilterHoldingWhatTheAppliedOneWasChangedTo_IsApplied()
    {
        var filter = ApOrCheap();
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, filter));

        filter.Children.RemoveAt(1);
        grid.Render(p => p.Add(c => c.AdvancedFilter, BitDataGridFilter.Clone(filter)));
        Assert.AreEqual("1,5", Ids(grid));
    }

    // ------------------------------------------------------------------------------------ The rows, the columns, the reads

    [TestMethod]
    public void ARemoteGrid_DoesNotCountAnUnfinishedConditionOnAFieldItDoesNotKnow()
    {
        var grid = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(c => c.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)(_ => Task.FromResult(new BitDataGridReadResult<Row>(Rows(), 5))));
            p.Add(c => c.AdvancedFilter, All(
                C("Elsewhere", BitDataGridFilterOperator.Equals, "x"),
                C("Elsewhere", BitDataGridFilterOperator.IsEmpty),
                C("Elsewhere", BitDataGridFilterOperator.Unspecified, "x"),
                C("Elsewhere", BitDataGridFilterOperator.Equals),
                C("Elsewhere", BitDataGridFilterOperator.In, new List<object?>()),
                C("Elsewhere", BitDataGridFilterOperator.Between, 5)));
            p.Add(c => c.ChildContent, Columns(builder: true));
        });

        Assert.AreEqual("2", BuilderButton(grid)!.QuerySelector(".bit-dtg-btn-cnt")!.TextContent);
    }

    [TestMethod]
    public void AColumnKeptFromFiltering_TakesItsConditionOut_UntilItIsFilterableAgain()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, All(C("Name", BitDataGridFilterOperator.StartsWith, "ap"))));
        Assert.AreEqual("1,5", Ids(grid));

        grid.Render(p => p.Add(c => c.ChildContent, Columns(unfilterable: "Name")));
        grid.WaitForAssertion(() => Assert.AreEqual("1,2,3,4,5", Ids(grid)));

        grid.Render(p => p.Add(c => c.ChildContent, Columns()));
        grid.WaitForAssertion(() => Assert.AreEqual("1,5", Ids(grid)));
    }

    [TestMethod]
    public void ANullChildInATree_IsPassedOver_AndTheMatchAfterItIsFound()
    {
        List<Row> roots = [new() { Id = 1, Name = "Fruit", Children = [null!, new() { Id = 11, Name = "Apple", Price = 10 }] }];
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.ChildrenSelector, (Func<Row, IEnumerable<Row>?>)(r => r.Children));
            p.Add(c => c.AdvancedFilter, All(C("Price", BitDataGridFilterOperator.LessThan, 20m)));
        }, items: roots);

        Assert.AreEqual("1,11", Ids(grid));
    }

    [TestMethod]
    [DataRow(true, DisplayName = "The filter hides the row")]
    [DataRow(false, DisplayName = "The filter keeps the row")]
    public async Task EditingATreeRow_IsGivenUpOnlyWhenTheFilterHidesIt(bool hidden)
    {
        var edited = new Row { Id = 11, Name = "Apple", Price = 10 };
        List<Row> roots = [new() { Id = 1, Name = "Fruit", Children = [edited, new() { Id = 12, Name = "Cherry", Price = 25 }] }];
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.ChildrenSelector, (Func<Row, IEnumerable<Row>?>)(r => r.Children));
            p.Add(c => c.TreeInitiallyExpanded, true);
            p.Add(c => c.Editable, true);
        }, items: roots);

        await grid.InvokeAsync(() => grid.Instance.BeginEdit(edited));
        Assert.AreNotEqual(0, grid.FindAll(".bit-dtg-body input").Count);
        // A template that writes to the row itself, as an EditTemplate may.
        edited.Name = "Half typed";

        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(All(C("Price", hidden ? BitDataGridFilterOperator.GreaterThan : BitDataGridFilterOperator.LessThan, 20m))));
        Assert.AreEqual(hidden ? "Apple" : "Half typed", edited.Name);

        await grid.InvokeAsync(() => grid.Instance.ClearAdvancedFilterAsync());
        Assert.AreEqual(hidden, grid.FindAll(".bit-dtg-body input").Count == 0);
    }

    [TestMethod]
    [DataRow(false, DisplayName = "In a state")]
    [DataRow(true, DisplayName = "On its own")]
    public void AFilterNestedAsDeepAsItMay_GoesThroughTheDefaultJsonOptions(bool alone)
    {
        BitDataGridFilterNode node = C("Id", BitDataGridFilterOperator.In, new List<object?> { 1, 2 });
        for (var i = 0; i < BitDataGridFilter.MaxDepth; i++) node = All(node);
        var filter = (BitDataGridFilterGroup)node;

        var read = alone
            ? JsonSerializer.Deserialize<BitDataGridFilterGroup>(JsonSerializer.Serialize(filter))!
            : JsonSerializer.Deserialize<BitDataGridState>(JsonSerializer.Serialize(new BitDataGridState { AdvancedFilter = filter, Search = "x" }))!.AdvancedFilter!;

        Assert.AreEqual(BitDataGridFilter.ToJson(filter), BitDataGridFilter.ToJson(read));
        // One the options have room for stays an object.
        StringAssert.StartsWith(JsonSerializer.Serialize(ApOrCheap()), "{");
    }

    [TestMethod]
    public async Task AReadThatFails_IsNotAnnouncedAsAFilterApplied()
    {
        var fails = false;
        var grid = RenderComponent<BitDataGrid<Row>>(p =>
        {
            p.Add(c => c.OnRead, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)(_ => fails
                ? Task.FromException<BitDataGridReadResult<Row>>(new InvalidOperationException())
                : Task.FromResult(new BitDataGridReadResult<Row>(Rows(), 5))));
            p.Add(c => c.OnReadError, (Exception _) => { });
            p.Add(c => c.ChildContent, Columns());
        });

        fails = true;
        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(ApOrCheap()));
        StringAssert.Contains(Said(grid), new BitDataGridStrings().ReadErrorText);

        fails = false;
        await grid.InvokeAsync(() => grid.Instance.ApplyAdvancedFilterAsync(All(C("Id", BitDataGridFilterOperator.LessThan, 9))));
        StringAssert.Contains(Said(grid), "Filter applied. Rows: 5");
    }

    // -------------------------------------------------------------------------------------------- The filter builder

    [TestMethod]
    public void TheToolbarHasNoFilterBuilder_UntilOneIsDeclared_AndNoneOnceItGoes()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, ApOrCheap()));
        Assert.AreEqual(0, grid.FindAll(".bit-dtg-toolbar").Count);

        grid.Render(p => p.Add(c => c.ChildContent, Columns(builder: true)));
        grid.WaitForAssertion(() => Assert.IsNotNull(BuilderButton(grid)));
        // Nothing of the panel is drawn before it is asked for.
        Assert.AreEqual(0, grid.FindComponents<BitPanel>().Count);

        grid.Render(p => p.Add(c => c.ChildContent, Columns()));
        grid.WaitForAssertion(() => Assert.AreEqual(0, grid.FindAll(".bit-dtg-toolbar").Count));
    }

    [TestMethod]
    public async Task ABuilderOutsideAGrid_AndASecondOneInside_SaySoAndDoNothing()
    {
        var log = TestMisuseLog.AddTo(Services);
        var alone = RenderComponent<BitDataGridFilterBuilder<Row>>();
        Assert.AreEqual("", alone.Markup.Trim());
        Assert.AreEqual(1, log.Warnings.Count(w => w.Contains("must be used inside a BitDataGrid", StringComparison.Ordinal)));

        var grid = RenderGrid(columns: Columns(builder: true, extra: b =>
        {
            b.OpenComponent<BitDataGridFilterBuilder<Row>>(30);
            b.CloseComponent();
        }));
        Assert.AreEqual(1, log.Warnings.Count(w => w.Contains("more than one BitDataGridFilterBuilder", StringComparison.Ordinal)));

        await OpenBuilderAsync(grid);
        Assert.AreEqual(1, grid.FindComponents<BitPanel>().Count);
    }

    [TestMethod]
    public async Task TheBuilder_WorksOnACopy_AppliedOnApplyAlone()
    {
        List<BitDataGridFilterGroup?> raised = [];
        var filter = ApOrCheap();
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, filter);
            p.Add(c => c.AdvancedFilterChanged, raised.Add);
        }, builder: true);

        Assert.AreEqual("Filter builder: 2 applied", BuilderButton(grid)!.GetAttribute("aria-label"));
        await OpenBuilderAsync(grid);
        Assert.IsTrue(PanelOpen(grid));
        Assert.AreEqual(2, grid.FindAll(".bit-flb-cnd").Count);

        // The first condition goes: the grid is as it was until Apply.
        await grid.FindAll(".bit-flb-cnd .bit-flb-rem")[0].ClickAsync(new());
        Assert.AreEqual(1, grid.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual("1,4,5", Ids(grid));
        Assert.AreEqual(0, raised.Count);

        await PressAsync(grid, "Apply");
        Assert.IsFalse(PanelOpen(grid));
        Assert.AreEqual("4", Ids(grid));
        Assert.AreEqual(1, raised.Count);
        Assert.AreEqual(2, filter.Children.Count);
        StringAssert.Contains(Said(grid), "Filter applied. Rows: 1");
        Assert.AreEqual("Filter builder: 1 applied", BuilderButton(grid)!.GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task TheParamsOfFilterBuilders_StyleTheGridsBuilder_WhichStaysEditable()
    {
        var grid = RenderGrid(p =>
        {
            p.AddCascadingValue(BitFilterBuilderParams.ParamName, new BitFilterBuilderParams
            {
                MaxDepth = 9,
                ReadOnly = true,
                Strings = new() { AddCondition = "Another" },
                Classes = new() { Condition = "cascaded" },
            });
            p.Add(c => c.AdvancedFilter, ApOrCheap());
        }, builder: true);

        await OpenBuilderAsync(grid);

        Assert.AreEqual(2, grid.FindAll(".bit-flb-cnd.cascaded").Count);
        Assert.AreEqual(2, grid.FindAll(".bit-flb-cnd .bit-flb-rem").Count);
        // What the grid hands its builder is the grid's.
        Assert.AreNotEqual(9, Builder(grid).MaxDepth);
        Assert.AreNotEqual("Another", grid.Find(".bit-flb-adc").TextContent.Trim());
    }

    [TestMethod]
    public async Task CancellingDropsTheDraft_AndClearEmptiesItUntilApplied()
    {
        List<BitDataGridFilterGroup?> raised = [];
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, ApOrCheap());
            p.Add(c => c.AdvancedFilterChanged, raised.Add);
        }, builder: true);

        await OpenBuilderAsync(grid);
        await PressAsync(grid, "Clear");
        Assert.IsTrue(PanelOpen(grid));
        Assert.AreEqual(0, grid.FindAll(".bit-flb-cnd").Count);
        await PressAsync(grid, "Cancel");
        Assert.IsFalse(PanelOpen(grid));
        Assert.AreEqual("1,4,5", Ids(grid));

        await OpenBuilderAsync(grid);
        Assert.AreEqual(2, grid.FindAll(".bit-flb-cnd").Count);
        await PressAsync(grid, "Clear");
        await PressAsync(grid, "Apply");
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
        Assert.AreEqual(1, raised.Count);
        Assert.IsNull(raised[0]);
        Assert.IsNull(BuilderButton(grid)!.GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task ApplyingAnUnfinishedCondition_ShowsWhatIsWrong_AndStays()
    {
        var grid = RenderGrid(builder: true);
        await OpenBuilderAsync(grid);
        await grid.Find(".bit-flb-adc").ClickAsync(new());

        await PressAsync(grid, "Apply");
        Assert.IsTrue(PanelOpen(grid));
        Assert.IsTrue(grid.FindAll(".bit-flb-iss").Count > 0);
        Assert.AreEqual("1,2,3,4,5", Ids(grid));
    }

    [TestMethod]
    public async Task BuildingAFilter_RendersNoGrid()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, ApOrCheap()), builder: true);
        await OpenBuilderAsync(grid);

        using var log = Performance.RenderLog.Start(Renderer, grid);
        await grid.Find(".bit-flb-adc").ClickAsync(new());

        Assert.AreEqual(3, grid.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual(0, log.Of<BitDataGrid<Row>>());
    }

    [TestMethod]
    public async Task TheBuildersOwnParameters_AndTheGridsWordsAndClasses_ReachIt()
    {
        var picked = new List<BitFilterBuilderPreset> { new() { Name = "Cheap", Filter = All(C("Price", BitDataGridFilterOperator.LessThan, 8m)) } };
        var editors = new Dictionary<string, RenderFragment<BitFilterBuilderValueContext>>();
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.Dir, BitDir.Rtl);
            p.Add(c => c.Strings, new BitDataGridStrings { FilterBuilderText = "Filter bauen", FilterBuilderApplyText = "Anwenden", FilterBuilderClearText = "Leeren", CancelText = "Abbrechen", FilterBuilder = new() { AddCondition = "Bedingung" } });
            p.Add(c => c.Classes, new BitDataGridClassStyles { FilterBuilder = "my-panel", FilterBuilderActions = "my-actions" });
        }, columns: Columns(extra: b =>
        {
            b.OpenComponent<BitDataGridFilterBuilder<Row>>(40);
            b.AddComponentParameter(41, "MaxDepth", 1);
            b.AddComponentParameter(42, "Presets", picked);
            b.AddComponentParameter(43, "ShowNegate", true);
            b.AddComponentParameter(44, "ShowSummary", true);
            b.AddComponentParameter(45, "ValueEditors", editors);
            b.CloseComponent();
        }));

        Assert.AreEqual("Filter bauen", BuilderButton(grid)!.TextContent.Trim());
        await OpenBuilderAsync(grid);

        var builder = Builder(grid);
        Assert.AreEqual(1, builder.MaxDepth);
        Assert.AreSame(picked, builder.Presets);
        Assert.IsTrue(builder.ShowNegate);
        Assert.IsTrue(builder.ShowSummary);
        Assert.AreSame(editors, builder.ValueEditors);
        Assert.AreEqual("Bedingung", grid.Find(".bit-flb-adc").TextContent.Trim());
        Assert.AreEqual(0, grid.FindAll(".bit-flb-adg").Count);
        CollectionAssert.AreEqual(new[] { "Anwenden", "Leeren", "Abbrechen" }, grid.FindAll(".bit-dtg-fba.my-actions button").Select(b => b.TextContent.Trim()).ToArray());
        Assert.IsTrue(grid.FindAll(".my-panel").Count > 0);
        Assert.AreEqual(BitDir.Rtl, grid.FindComponent<BitPanel>().Instance.Dir);
    }

    [TestMethod]
    public async Task AnOpenBuilder_FollowsTheGridsParameters_AndKeepsItsDraft()
    {
        var grid = RenderGrid(p => p.Add(c => c.AdvancedFilter, ApOrCheap()), builder: true);
        await OpenBuilderAsync(grid);
        await grid.Find(".bit-flb-adc").ClickAsync(new());

        grid.Render(p =>
        {
            p.Add(c => c.FilterFields, [new() { Id = "Secret", ValueType = typeof(string) }]);
            p.Add(c => c.Disabled, true);
        });

        Assert.AreEqual(3, grid.FindAll(".bit-flb-cnd").Count);
        Assert.IsTrue(Builder(grid).Fields!.Any(f => f.Id == "Secret"));
        Assert.IsTrue(Builder(grid).Disabled);
        Assert.IsTrue(BuilderButton(grid)!.HasAttribute("disabled"));
    }

    [TestMethod]
    public void TheIconOnlyButton_IsNamedWithItsCount_AndDrawsABuiltInGlyph()
    {
        var grid = RenderGrid(p =>
        {
            p.Add(c => c.AdvancedFilter, ApOrCheap());
            p.Add(c => c.ToolbarIconOnly, true);
        }, builder: true);

        var button = BuilderButton(grid)!;
        Assert.AreEqual("Filter builder: 2 applied", button.GetAttribute("aria-label"));
        Assert.IsTrue(button.QuerySelector("i")!.ClassList.Contains("bit-icon-ex--Filter"));
        Assert.AreEqual("true", button.QuerySelector(".bit-dtg-btn-cnt")!.GetAttribute("aria-hidden"));
        StringAssert.Contains(button.Closest(".bit-ttp")!.QuerySelector("[role=tooltip]")!.TextContent, ": 2 applied");
    }
}
