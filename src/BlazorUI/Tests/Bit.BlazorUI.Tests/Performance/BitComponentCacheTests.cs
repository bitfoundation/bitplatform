using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// What the core components and the data grid build once and keep - the patterns of a nav, the initials of a persona, the
/// pieces of a code block, the operands of a filter, the row numbers of an infinite grid - says what building it again
/// would (C2-C4 and X1 of docs/plans/Performance).
/// </summary>
[TestClass]
public class BitComponentCacheTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIServices();
    }

    [TestMethod]
    public void AUrlShouldBeComparedAsAPatternOfItsOwnKindInEveryNav()
    {
        Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/a.b");

        int Selected(string url, BitNavMatch match)
        {
            var items = new List<BitNavItem> { new() { Text = "Item", Url = url } };

            return RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items).Add(c => c.Match, match)).FindAll(".bit-nav-sel").Count;
        }

        // Twice each, the second time out of the ones kept: one text is a pattern of either kind, and a wildcard is the
        // whole url in any case.
        for (var pass = 0; pass < 2; pass++)
        {
            Assert.AreEqual(1, Selected("/a.", BitNavMatch.Regex));
            Assert.AreEqual(0, Selected("/a.", BitNavMatch.Wildcard));
            Assert.AreEqual(1, Selected("/A.*", BitNavMatch.Wildcard));
            Assert.AreEqual(0, Selected("/A.*", BitNavMatch.Regex));
            Assert.AreEqual(0, Selected("([", BitNavMatch.Regex), "a malformed pattern matches nothing, kept or not");
        }

        // More patterns than are kept.
        var many = Enumerable.Range(0, 600).Select(i => new BitNavItem { Text = $"{i}", Url = i == 599 ? "^/a[.]b$" : $"^/x{i}$" }).ToList();
        var nav = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, many).Add(c => c.Match, BitNavMatch.Regex));
        Assert.AreEqual("599", nav.Find(".bit-nav-sel").TextContent.Trim());
        Assert.AreEqual(1, Selected("/a.", BitNavMatch.Regex));
    }

    [TestMethod]
    public void AdditionalUrlsShouldSelectTheirNavItem()
    {
        Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/second");

        var items = new List<BitNavItem> { new() { Text = "None", Url = "/none" }, new() { Text = "Item", Url = "/first", AdditionalUrls = ["/other", "/second"] } };
        var nav = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items));

        Assert.AreEqual("Item", nav.Find(".bit-nav-sel").TextContent.Trim());
    }

    [TestMethod]
    public void TheInitialsOfAPersonaShouldFollowItsNameAndWhatTheyAreMadeFor()
    {
        var persona = RenderComponent<BitPersona>(p => p.Add(c => c.PrimaryText, "Annie Lindqvist"));
        string Initials() => persona.Find(".bit-prs-ini").TextContent.Trim();

        Assert.AreEqual("AL", Initials());

        persona.Render(p => p.Add(c => c.SecondaryText, "Engineer"));
        Assert.AreEqual("AL", Initials());

        persona.Render(p => p.Add(c => c.Dir, BitDir.Rtl));
        Assert.AreEqual("LA", Initials());

        persona.Render(p => p.Add(c => c.Dir, BitDir.Ltr).Add(c => c.PrimaryText, "Bo Larsen"));
        Assert.AreEqual("BL", Initials());

        persona.Render(p => p.Add(c => c.PrimaryText, "+1 (555) 6789"));
        var closed = persona.FindAll(".bit-prs-ini").Select(e => e.TextContent.Trim()).FirstOrDefault();
        persona.Render(p => p.Add(c => c.AllowPhoneInitials, true));
        Assert.AreNotEqual(closed, Initials(), "the phone number has initials once they are allowed");
    }

    [TestMethod]
    public void AnIconShouldFollowItsNameAndItsHandler()
    {
        var clicks = 0;
        var icon = RenderComponent<BitIcon>(p => p.Add(c => c.IconName, "Accept"));
        Assert.Contains("bit-icon--Accept", icon.Markup);
        var plain = icon.Find(".bit-ico").ClassName;

        icon.Render(p => p.Add(c => c.IconName, "Cancel"));
        Assert.Contains("bit-icon--Cancel", icon.Markup);
        Assert.DoesNotContain("bit-icon--Accept", icon.Markup);

        // An icon of another set takes the place of the name, and gives it back.
        icon.Render(p => p.Add(c => c.Icon, BitIconInfo.Css("fa fa-house")));
        Assert.Contains("fa-house", icon.Markup);
        Assert.DoesNotContain("bit-icon--Cancel", icon.Markup);

        icon.Render(p => p.Add(c => c.Icon, (BitIconInfo?)null).Add(c => c.IconName, "Accept"));
        Assert.Contains("bit-icon--Accept", icon.Markup);

        icon.Render(p => p.Add(c => c.OnClick, () => clicks++));
        Assert.AreNotEqual(plain, icon.Find(".bit-ico").ClassName, "an icon with a handler looks like one");
        icon.Find(".bit-ico").Click();
        Assert.AreEqual(1, clicks);

        icon.Render(p => p.Add(c => c.OnClick, default(EventCallback<MouseEventArgs>)));
        Assert.AreEqual(plain, icon.Find(".bit-ico").ClassName);
    }

    [TestMethod]
    public void TheListOfAPageShouldNotGrowWithThePagesLoadedAfterIt()
    {
        var first = new List<int> { 1, 2 };
        var list = RenderComponent<BitBasicList<int>>(p => p.Add(c => c.LoadMore, true).Add(c => c.LoadMoreSize, 2).Add(c => c.ItemsProviderDelay, 0)
            .Add(c => c.RowTemplate, item => $"<i class='row'>{item}</i>")
            .Add(c => c.ItemsProvider, request => ValueTask.FromResult(BitBasicListItemsProviderResult.From(
                request.StartIndex == 0 ? first : Enumerable.Range(request.StartIndex + 1, Math.Min(2, 7 - request.StartIndex)).ToList(), 7))));

        string Rows() => string.Join(",", list.FindAll(".row").Select(r => r.TextContent));

        list.WaitForAssertion(() => Assert.AreEqual("1,2", Rows()));

        foreach (var expected in new[] { "1,2,3,4", "1,2,3,4,5,6", "1,2,3,4,5,6,7" })
        {
            list.Find("button.bit-bsl-lmb").Click();
            list.WaitForAssertion(() => Assert.AreEqual(expected, Rows()));
        }

        Assert.AreSequenceEqual([1, 2], first);
    }

    [TestMethod]
    public void AMoreLoadedOfItemsShouldLeaveThemAlone()
    {
        var items = Enumerable.Range(1, 5).ToList();
        var list = RenderComponent<BitBasicList<int>>(p => p.Add(c => c.LoadMore, true).Add(c => c.LoadMoreSize, 2).Add(c => c.Items, items)
                                                            .Add(c => c.RowTemplate, item => $"<i class='row'>{item}</i>"));

        list.Find("button.bit-bsl-lmb").Click();
        Assert.HasCount(4, list.FindAll(".row"));
        list.Find("button.bit-bsl-lmb").Click();
        Assert.HasCount(5, list.FindAll(".row"));
        Assert.HasCount(5, items);

        // New items start over, from their own first page.
        list.Render(p => p.Add(c => c.Items, new List<int> { 9, 8, 7 }));
        Assert.StartsWith("9,8", string.Join(",", list.FindAll(".row").Select(r => r.TextContent)));
        Assert.HasCount(5, items);
    }

    [TestMethod]
    public void TheCodeOfACodeBlockShouldBeWholeHoweverOftenItIsDrawn()
    {
        const string first = "a = 1;\nb = 2;\n";
        const string second = "return 12;\n\nif (b) { }";

        var block = RenderComponent<BitCodeBlock>(p => p.Add(c => c.Code, first).Add(c => c.Language, "csharp"));
        string Code() => block.Find(".bit-cdb-cod").TextContent;

        Assert.AreEqual(first, Code());

        // A render of the block alone, cut at its lines and whole again, in another language, with other code.
        block.Render(p => p.Add(c => c.Title, "file.cs"));
        Assert.AreEqual(first, Code());

        block.Render(p => p.Add(c => c.Terminal, true));
        Assert.AreEqual(first, Code());
        Assert.HasCount(2, block.FindAll(".bit-cdb-lin"));

        block.Render(p => p.Add(c => c.Terminal, false));
        Assert.AreEqual(first, Code());
        Assert.IsEmpty(block.FindAll(".bit-cdb-lin"));

        block.Render(p => p.Add(c => c.Language, "json"));
        Assert.AreEqual(first, Code());

        block.Render(p => p.Add(c => c.Code, second));
        Assert.AreEqual(second, Code());
    }

    [TestMethod]
    public void TheDialOfACircularTimePickerShouldMarkTheTimeItHolds()
    {
        var picker = RenderComponent<BitCircularTimePicker>(p => p.Add(c => c.Standalone, true).Add(c => c.Value, new TimeSpan(14, 25, 0)));
        string Selected() => string.Join(",", picker.FindAll(".bit-ctp-num.bit-ctp-sel").Select(e => e.TextContent.Trim()));

        Assert.AreEqual("14", Selected());
        Assert.HasCount(1, picker.FindAll(".bit-ctp-num[aria-selected=true]"));

        picker.Render(p => p.Add(c => c.Value, new TimeSpan(3, 25, 0)));
        Assert.AreEqual("03", Selected());
    }

    private class Row
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public object? Any { get; set; }
        public DateTime Day { get; set; }
    }

    private static RenderFragment Columns(params string[] fields) => builder =>
    {
        foreach (var field in fields)
        {
            builder.OpenComponent<BitDataGridColumn<Row>>(0);
            builder.AddComponentParameter(1, "Field", field);
            builder.CloseComponent();
        }
    };

    private static string Ids(IRenderedComponent<BitDataGrid<Row>> grid)
        => string.Join(",", grid.FindAll(".bit-dtg-body > .bit-dtg-row:not(.bit-dtg-message-row):not(.bit-dtg-placeholder-row)")
                                .Select(r => r.QuerySelector(".bit-dtg-cell")!.TextContent.Trim()));

    [TestMethod]
    public async Task AFilterShouldCompareEveryRowWithItsValueAsTheTypeOfTheRowsOwn()
    {
        // A property typed as an object holds values of several types, one after another.
        var rows = new List<Row>
        {
            new() { Id = 1, Any = 5 }, new() { Id = 2, Any = "5" }, new() { Id = 3, Any = 5.0 }, new() { Id = 4, Any = 6 }, new() { Id = 5, Any = null }, new() { Id = 6, Any = 5 }
        };
        var grid = RenderComponent<BitDataGrid<Row>>(p => p.Add(c => c.Items, rows).Add(c => c.ChildContent, Columns("Id", "Any")));

        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Any", BitDataGridFilterOperator.Equals, "5"));
        Assert.AreEqual("1,2,3,6", Ids(grid));

        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Any", BitDataGridFilterOperator.In, new[] { "5", "nothing" }));
        Assert.AreEqual("1,2,3,6", Ids(grid));

        await grid.InvokeAsync(() => grid.Instance.ApplyFilterAsync("Id", BitDataGridFilterOperator.GreaterThan, "4"));
        Assert.AreEqual("6", Ids(grid));
    }

    [TestMethod]
    public void TheRowsOfAnInfiniteGridShouldBeNumberedOnAcrossItsBatches()
    {
        var all = Enumerable.Range(1, 7).Select(i => new Row { Id = i }).ToList();
        var grid = RenderComponent<BitDataGrid<Row>>(p => p.Add(c => c.Height, "300px").Add(c => c.LoadMoreBatchSize, 3)
            .Add(c => c.OnLoadMore, (Func<BitDataGridReadRequest, Task<BitDataGridReadResult<Row>>>)(request =>
                Task.FromResult(new BitDataGridReadResult<Row>(all.Skip(request.Skip).Take(request.Take ?? 100).ToList(), 0))))
            .Add(c => c.ChildContent, Columns("Id")));

        string Numbers() => string.Join(",", grid.FindAll(".bit-dtg-body > .bit-dtg-row[aria-rowindex]").Select(r => r.GetAttribute("aria-rowindex")));

        grid.WaitForAssertion(() => Assert.AreEqual("1,2,3", Ids(grid)));
        Assert.AreEqual("2,3,4", Numbers());
        LoadMore(grid);
        grid.WaitForAssertion(() => Assert.AreEqual("1,2,3,4,5,6", Ids(grid)));
        Assert.AreEqual("2,3,4,5,6,7", Numbers());

        // A refresh starts over with the first batch, numbered from the start, whatever rows it brings.
        all.Reverse();
        grid.InvokeAsync(() => grid.Instance.RefreshAsync()).GetAwaiter().GetResult();
        grid.WaitForAssertion(() => Assert.AreEqual("7,6,5", Ids(grid)));
        Assert.AreEqual("2,3,4", Numbers());
    }

    [TestMethod]
    public void TheColumnsOfAGridShouldBeReadOnlyWithItsParameters()
    {
        int read = 0;
        RenderFragment columns = builder => { read++; Columns("Id", "Name")(builder); };
        var rows = new List<Row> { new() { Id = 1, Name = "b" }, new() { Id = 2, Name = "a" } };
        var grid = RenderComponent<BitDataGrid<Row>>(p => p.Add(c => c.Items, rows).Add(c => c.Sortable, true).Add(c => c.ChildContent, columns));

        var before = read;
        grid.InvokeAsync(() => grid.Instance.SortByAsync("Name", BitDataGridSortDirection.Ascending)).GetAwaiter().GetResult();
        Assert.AreEqual("2,1", Ids(grid));
        Assert.AreEqual(before, read, "a render the grid asks for itself hands its columns nothing new");

        grid.Render(p => p.Add(c => c.ChildContent, columns));
        Assert.AreEqual(before + 1, read);
    }

    [TestMethod]
    public void AWidthHeldAtABoundShouldRenderNothing()
    {
        var rows = new List<Row> { new() { Id = 1, Name = "a" } };
        var grid = RenderComponent<BitDataGrid<Row>>(p => p.Add(c => c.Items, rows).Add(c => c.Resizable, true).Add(c => c.ChildContent, Columns("Id", "Name")));

        grid.Find(".bit-dtg-resizer").PointerDown(new PointerEventArgs { ClientX = 1000 });
        grid.WaitForElement(".bit-dtg-resize-overlay");
        grid.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = 1100 });
        var renders = grid.RenderCount;

        // Up and down.
        grid.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = 1100, ClientY = 40 });
        Assert.AreEqual(renders, grid.RenderCount);

        grid.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = 1120 });
        Assert.IsGreaterThan(renders, grid.RenderCount);

        // Past the least width it can take.
        grid.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = -5000 });
        renders = grid.RenderCount;
        grid.Find(".bit-dtg-resize-overlay").PointerMove(new PointerEventArgs { ClientX = -6000 });
        Assert.AreEqual(renders, grid.RenderCount);
    }

    private static void LoadMore(IRenderedComponent<BitDataGrid<Row>> grid)
        => grid.InvokeAsync(() => grid.Instance.OnInfiniteScrollNearEndAsync(measuredAfterLoad: true)).GetAwaiter().GetResult();
}
