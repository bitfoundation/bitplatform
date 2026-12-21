using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.DataGrid;

/// <summary>
/// The declarative <see cref="BitDataGridColumn{TItem}"/>: where it may be placed, the title its header shows, the value
/// its cells show, the class, alignment and width hooks of its header and cells, the per-column switches it overrides the
/// grid's with, and its registration as it is added to, changed in and removed from a grid that is already there.
/// </summary>
[TestClass]
public class BitDataGridColumnTests : BunitTestContext
{
    public class Supplier
    {
        public string ContactName { get; set; } = string.Empty;
    }

    public class Product
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int UnitsInStock { get; set; }
        public string SKUCode { get; set; } = string.Empty;
        public Supplier Supplier { get; set; } = new();
    }

    private static List<Product> CreateProducts() =>
    [
        new() { Id = 1, Name = "Chai", UnitsInStock = 39, SKUCode = "CH-1", Supplier = new() { ContactName = "Charlotte" } },
        new() { Id = 2, Name = "Aniseed", UnitsInStock = 13, SKUCode = "AN-2", Supplier = new() { ContactName = "Yoshi" } },
        new() { Id = 3, Name = "Boysenberry", UnitsInStock = 120, SKUCode = "BO-3", Supplier = new() { ContactName = "Regina" } },
    ];

    [TestMethod]
    public async Task BitDataGridColumnShouldRenderNothingOutsideOfAGrid()
    {
        // A column has no grid to declare itself to: it does nothing, and never takes the page down.
        var component = RenderComponent<BitDataGridColumn<Product>>(parameters => parameters.Add(p => p.Field, "Name"));

        Assert.AreEqual(string.Empty, component.Markup.Trim());

        component.Render(parameters => parameters.Add(p => p.Field, "UnitsInStock"));
        await Context.DisposeComponentsAsync();
    }

    [TestMethod]
    public void BitDataGridColumnShouldRenderEmptyCellsForAFieldTheItemDoesNotHave()
    {
        // A path that names no property is the app's typo: the column stays, its cells are empty and the other
        // columns go on showing their values.
        var component = RenderGrid(Columns(new Col { ["Field"] = "Nope" }, new Col { ["Field"] = "Name" }));

        Assert.AreEqual(2, HeaderCells(component).Count);
        CollectionAssert.AreEqual(new[] { "", "", "" }, ColumnTexts(component, 0));
        CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 1));
    }

    [TestMethod]
    public void BitDataGridColumnShouldIgnoreAPropertySelectorThatIsNotAPropertyChain()
    {
        Expression<Func<Product, object?>> property = p => p.Name.ToUpperInvariant();

        var component = RenderGrid(Columns(new Col { ["Property"] = property, ["Title"] = "Upper" }, new Col { ["Field"] = "Name" }));

        Assert.AreEqual(2, HeaderCells(component).Count);
        CollectionAssert.AreEqual(new[] { "", "", "" }, ColumnTexts(component, 0));
        CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 1));
    }

    [TestMethod]
    public void BitDataGridColumnShouldLeaveTheGridWhenItsIdChangesToOneAnotherColumnHas()
    {
        // Renaming a column onto another's id would shadow that column: it leaves the grid instead of throwing, and
        // joins it again once its id is its own.
        var secondId = "sku";
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<Product>>(2);
            builder.AddComponentParameter(3, "Field", "SKUCode");
            builder.AddComponentParameter(4, "ColumnId", secondId);
            builder.AddComponentParameter(5, "Title", "SKU");
            builder.CloseComponent();
        };

        var component = RenderGrid(columns);
        CollectionAssert.AreEqual(new[] { "Name", "SKU" }, HeaderTitles(component));

        secondId = "Name";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new[] { "Name" }, HeaderTitles(component));
            CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 0));
        });

        secondId = "sku-again";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new[] { "Name", "SKU" }, HeaderTitles(component));
            CollectionAssert.AreEqual(new[] { "CH-1", "AN-2", "BO-3" }, ColumnTexts(component, 1));
        });
    }

    [TestMethod]
    public void BitDataGridColumnShouldShowItsTitleInItsHeader()
    {
        var component = RenderGrid(Columns(new Col { ["Field"] = "Name", ["Title"] = "Product name" }));

        var header = HeaderCells(component).Single();
        Assert.AreEqual("Product name", header.QuerySelector(".bit-dtg-htitle")!.TextContent.Trim());
        // The label ellipsises in a narrow column, so its full text is its tooltip too.
        Assert.AreEqual("Product name", header.QuerySelector(".bit-dtg-htext")!.GetAttribute("title"));
    }

    [TestMethod]
    [DataRow("Name", "Name")]
    [DataRow("UnitsInStock", "Units In Stock")]
    [DataRow("SKUCode", "SKU Code")]
    [DataRow("Supplier.ContactName", "Contact Name")]
    public void BitDataGridColumnWithoutATitleShouldShowItsFieldInWords(string field, string expected)
    {
        var component = RenderGrid(Columns(new Col { ["Field"] = field }));

        Assert.AreEqual(expected, HeaderTitles(component).Single());
    }

    [TestMethod]
    public void BitDataGridColumnShouldBindAndNameItselfThroughAPropertyExpression()
    {
        Expression<Func<Product, object?>> property = p => p.Supplier.ContactName;

        var component = RenderGrid(Columns(new Col { ["Property"] = property }));

        Assert.AreEqual("Contact Name", HeaderTitles(component).Single());
        CollectionAssert.AreEqual(new[] { "Charlotte", "Yoshi", "Regina" }, ColumnTexts(component, 0));
    }

    [TestMethod]
    public void BitDataGridColumnWithNeitherATitleNorAFieldShouldShowItsColumnId()
    {
        RenderFragment<Product> template = product => builder => builder.AddContent(0, $"#{product.Id}");

        var component = RenderGrid(Columns(new Col { ["ColumnId"] = "actions", ["Template"] = template }));

        Assert.AreEqual("actions", HeaderTitles(component).Single());
    }

    [TestMethod]
    public void BitDataGridColumnShouldReplaceItsTitleWithItsHeaderTemplate()
    {
        RenderFragment headerTemplate = builder =>
        {
            builder.OpenElement(0, "em");
            builder.AddContent(1, "Custom header");
            builder.CloseElement();
        };

        var component = RenderGrid(Columns(new Col { ["Field"] = "Name", ["Title"] = "Ignored", ["HeaderTemplate"] = headerTemplate }));

        var header = HeaderCells(component).Single();
        Assert.AreEqual("Custom header", header.QuerySelector("em")!.TextContent);
        Assert.IsNull(header.QuerySelector(".bit-dtg-htitle"));
        // A template owns its markup and any tooltip it wants.
        Assert.IsNull(header.QuerySelector(".bit-dtg-htext")!.GetAttribute("title"));
    }

    [TestMethod]
    public void BitDataGridColumnShouldShowTheFormattedValueOfItsFieldInItsCells()
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "Name" },
            new Col { ["Field"] = "Id", ["Format"] = "000" }));

        CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 0));
        CollectionAssert.AreEqual(new[] { "001", "002", "003" }, ColumnTexts(component, 1));
        Assert.AreEqual(6, component.FindAll(".bit-dtg-body .bit-dtg-cell .bit-dtg-cell-text").Count);
    }

    [TestMethod]
    public void BitDataGridColumnShouldRenderItsTemplateForEveryRow()
    {
        RenderFragment<Product> template = product => builder =>
        {
            builder.OpenElement(0, "a");
            builder.AddAttribute(1, "href", $"/products/{product.Id}");
            builder.AddContent(2, product.Name);
            builder.CloseElement();
        };

        var component = RenderGrid(Columns(new Col { ["Field"] = "Name", ["Template"] = template, ["ShowTooltip"] = true }));

        var cells = BodyCells(component, 0);
        Assert.AreEqual(3, cells.Count);
        CollectionAssert.AreEqual(new[] { "/products/1", "/products/2", "/products/3" }, cells.Select(c => c.QuerySelector("a")!.GetAttribute("href")).ToArray());
        Assert.IsTrue(cells.All(c => c.QuerySelector(".bit-dtg-cell-text") is null));
        // A template owns its markup, so the cell adds no tooltip of the field's value over it.
        Assert.IsTrue(cells.All(c => c.HasAttribute("title") is false));
    }

    [TestMethod]
    [DataRow(BitTextAlign.Center, "bit-dtg-center")]
    [DataRow(BitTextAlign.End, "bit-dtg-end")]
    [DataRow(BitTextAlign.Left, "bit-dtg-left")]
    [DataRow(BitTextAlign.Right, "bit-dtg-right")]
    public void BitDataGridColumnShouldAlignItsHeaderAndItsCells(BitTextAlign align, string expectedClass)
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "Name" },
            new Col { ["Field"] = "UnitsInStock", ["Align"] = align }));

        var headers = HeaderCells(component);
        Assert.IsTrue(headers[1].ClassList.Contains(expectedClass));
        Assert.IsFalse(headers[0].ClassList.Contains(expectedClass));
        Assert.IsTrue(BodyCells(component, 1).All(c => c.ClassList.Contains(expectedClass)));
        Assert.IsTrue(BodyCells(component, 0).All(c => c.ClassList.Contains(expectedClass) is false));
    }

    [TestMethod]
    public void BitDataGridColumnShouldPutItsHeaderClassOnItsHeaderAndItsCellClassOnItsCells()
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "Name", ["HeaderClass"] = "name-header", ["CellClass"] = "name-cell" },
            new Col { ["Field"] = "UnitsInStock" }));

        var headers = HeaderCells(component);
        Assert.IsTrue(headers[0].ClassList.Contains("name-header"));
        Assert.IsFalse(headers[0].ClassList.Contains("name-cell"));
        Assert.IsFalse(headers[1].ClassList.Contains("name-header"));

        Assert.IsTrue(BodyCells(component, 0).All(c => c.ClassList.Contains("name-cell") && c.ClassList.Contains("name-header") is false));
        Assert.IsTrue(BodyCells(component, 1).All(c => c.ClassList.Contains("name-cell") is false));
    }

    [TestMethod]
    public void BitDataGridColumnShouldSizeItsTrackFromItsWidthAndItsBounds()
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "Name", ["Width"] = "12rem" },
            new Col { ["Field"] = "UnitsInStock" },
            new Col { ["Field"] = "SKUCode", ["MinWidth"] = 150 },
            new Col { ["Field"] = "Id", ["Width"] = "2fr", ["MaxWidth"] = 400 }));

        var style = component.Find(".bit-dtg-table").GetAttribute("style")!;

        // A declared width is the track, an undeclared one shares the free space from at least 120px (or its own
        // MinWidth), and a flexible width with a bound keeps a minmax, since fr cannot sit inside a math function.
        StringAssert.Contains(style, "--bit-dtg-template:12rem minmax(120px, 1fr) minmax(150px, 1fr) minmax(60px, 400px);");
    }

    [TestMethod]
    public void BitDataGridColumnShouldBoundItsResizeHandleByItsWidths()
    {
        var component = RenderGrid(
            Columns(
                new Col { ["Field"] = "Name", ["MinWidth"] = 80, ["MaxWidth"] = 320 },
                new Col { ["Field"] = "UnitsInStock", ["Resizable"] = false }),
            parameters => parameters.Add(p => p.Resizable, true));

        var headers = HeaderCells(component);
        var resizer = headers[0].QuerySelector(".bit-dtg-resizer")!;
        Assert.AreEqual("80", resizer.GetAttribute("aria-valuemin"));
        Assert.AreEqual("320", resizer.GetAttribute("aria-valuemax"));
        // The column's own Resizable wins over the grid's.
        Assert.IsNull(headers[1].QuerySelector(".bit-dtg-resizer"));
    }

    [TestMethod]
    public void BitDataGridColumnShouldDecideWhetherItsHeaderSortsOverTheGrid()
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "Name", ["Sortable"] = false },
            new Col { ["Field"] = "UnitsInStock" }));

        var headers = HeaderCells(component);
        Assert.IsNull(headers[0].QuerySelector("button.bit-dtg-htext"));
        Assert.IsNotNull(headers[0].QuerySelector("span.bit-dtg-htext"));
        Assert.IsFalse(headers[0].ClassList.Contains("bit-dtg-sortable"));
        Assert.IsNotNull(headers[1].QuerySelector("button.bit-dtg-htext"));

        var optIn = RenderGrid(
            Columns(new Col { ["Field"] = "Name", ["Sortable"] = true }, new Col { ["Field"] = "UnitsInStock" }),
            parameters => parameters.Add(p => p.Sortable, false));

        var optInHeaders = HeaderCells(optIn);
        Assert.IsNotNull(optInHeaders[0].QuerySelector("button.bit-dtg-htext"));
        Assert.IsNull(optInHeaders[1].QuerySelector("button.bit-dtg-htext"));
    }

    [TestMethod]
    public void BitDataGridColumnShouldSortDescendingFirstWhenItAsksTo()
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "UnitsInStock", ["SortDescendingFirst"] = true },
            new Col { ["Field"] = "Name" }));

        Assert.IsTrue(HeaderCells(component)[0].ClassList.Contains("bit-dtg-sort-desc-first"));
        Assert.IsFalse(HeaderCells(component)[1].ClassList.Contains("bit-dtg-sort-desc-first"));

        HeaderCells(component)[0].QuerySelector("button.bit-dtg-htext")!.Click();

        Assert.AreEqual("descending", HeaderCells(component)[0].GetAttribute("aria-sort"));
        CollectionAssert.AreEqual(new[] { "120", "39", "13" }, ColumnTexts(component, 0));

        HeaderCells(component)[1].QuerySelector("button.bit-dtg-htext")!.Click();

        Assert.AreEqual("ascending", HeaderCells(component)[1].GetAttribute("aria-sort"));
    }

    [TestMethod]
    public void BitDataGridColumnShouldDecideWhetherItCanBeGroupedOverTheGrid()
    {
        var component = RenderGrid(
            Columns(
                new Col { ["Field"] = "Name", ["Groupable"] = false },
                new Col { ["Field"] = "UnitsInStock" }),
            parameters => parameters.Add(p => p.Groupable, true));

        var headers = HeaderCells(component);
        Assert.IsNull(headers[0].QuerySelector(".bit-dtg-group-btn"));
        Assert.IsNotNull(headers[1].QuerySelector(".bit-dtg-group-btn"));
    }

    [TestMethod]
    public void BitDataGridColumnFrozenAtTheStartShouldStickToTheStartEdge()
    {
        var component = RenderGrid(Columns(
            new Col { ["Field"] = "Name", ["Frozen"] = true },
            new Col { ["Field"] = "UnitsInStock" }));

        var header = HeaderCells(component)[0];
        Assert.IsTrue(header.ClassList.Contains("bit-dtg-sticky"));
        Assert.IsFalse(header.ClassList.Contains("bit-dtg-frozen-end"));
        StringAssert.Contains(header.GetAttribute("style"), "inset-inline-start:0px;");
        Assert.IsTrue(BodyCells(component, 0).All(c => c.ClassList.Contains("bit-dtg-sticky")));
        Assert.IsFalse(HeaderCells(component)[1].ClassList.Contains("bit-dtg-sticky"));
    }

    [TestMethod]
    public void BitDataGridColumnShouldWriteItsAggregateWithItsAggregateFormat()
    {
        var component = RenderGrid(
            Columns(
                new Col { ["Field"] = "Name", ["Aggregate"] = BitDataGridAggregateType.Count },
                new Col { ["Field"] = "Id", ["Aggregate"] = BitDataGridAggregateType.Sum, ["Format"] = "0", ["AggregateFormat"] = "000" }),
            parameters => parameters.Add(p => p.ShowFooter, true));

        var footer = component.FindAll(".bit-dtg-footer-row .bit-dtg-cell");
        Assert.AreEqual("Σ 006", footer[1].TextContent.Trim());
        StringAssert.Contains(footer[0].TextContent, "3");
    }

    [TestMethod]
    public void BitDataGridColumnShouldShowANewTitleAsSoonAsItIsHandedOne()
    {
        var title = "Before";
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.AddComponentParameter(2, "Title", title);
            builder.CloseComponent();
        };

        var component = RenderGrid(columns);
        Assert.AreEqual("Before", HeaderTitles(component).Single());

        title = "After";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        Assert.AreEqual("After", HeaderTitles(component).Single());
    }

    [TestMethod]
    public void BitDataGridColumnShouldShowANewFieldUnderTheSameColumnId()
    {
        var field = "Name";
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddComponentParameter(1, "ColumnId", "main");
            builder.AddComponentParameter(2, "Field", field);
            builder.AddComponentParameter(3, "Title", "Main");
            builder.CloseComponent();
        };

        var component = RenderGrid(columns);
        CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 0));

        field = "SKUCode";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        CollectionAssert.AreEqual(new[] { "CH-1", "AN-2", "BO-3" }, ColumnTexts(component, 0));
    }

    [TestMethod]
    public void BitDataGridColumnShouldKeepItsSortWhenItsColumnIdChanges()
    {
        var columnId = "stock";
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<Product>>(2);
            builder.AddComponentParameter(3, "ColumnId", columnId);
            builder.AddComponentParameter(4, "Field", "UnitsInStock");
            builder.CloseComponent();
        };

        var component = RenderGrid(columns);
        HeaderCells(component)[1].QuerySelector("button.bit-dtg-htext")!.Click();
        Assert.AreEqual("ascending", HeaderCells(component)[1].GetAttribute("aria-sort"));

        columnId = "inventory";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        // Re-registered under its new id, the column takes the sort it carried along.
        Assert.AreEqual("ascending", HeaderCells(component)[1].GetAttribute("aria-sort"));
        CollectionAssert.AreEqual(new[] { "13", "39", "120" }, ColumnTexts(component, 1));
    }

    [TestMethod]
    public void BitDataGridColumnShouldRegisterWhenItIsAddedAndUnregisterWhenItIsRemoved()
    {
        var showStock = false;
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();

            if (showStock)
            {
                builder.OpenComponent<BitDataGridColumn<Product>>(2);
                builder.AddComponentParameter(3, "Field", "UnitsInStock");
                builder.AddComponentParameter(4, "Title", "Stock");
                builder.CloseComponent();
            }
        };

        var component = RenderGrid(columns);
        CollectionAssert.AreEqual(new[] { "Name" }, HeaderTitles(component));

        showStock = true;
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new[] { "Name", "Stock" }, HeaderTitles(component));
            CollectionAssert.AreEqual(new[] { "39", "13", "120" }, ColumnTexts(component, 1));
        });

        showStock = false;
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new[] { "Name" }, HeaderTitles(component));
            Assert.IsTrue(component.FindAll(".bit-dtg-body > .bit-dtg-row").All(r => r.QuerySelectorAll(".bit-dtg-cell").Length == 1));
        });
    }

    [TestMethod]
    public void BitDataGridColumnWhoseIdIsTakenShouldJoinOnceItsIdIsItsOwn()
    {
        var secondId = (string?)null;
        RenderFragment columns = builder =>
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddComponentParameter(1, "Field", "Name");
            builder.CloseComponent();
            builder.OpenComponent<BitDataGridColumn<Product>>(2);
            builder.AddComponentParameter(3, "Field", "Name");
            builder.AddComponentParameter(4, "ColumnId", secondId);
            builder.AddComponentParameter(5, "Title", "Copy");
            builder.CloseComponent();
        };

        // Both columns resolve to the id "Name": the second is left out rather than replacing the first.
        var component = RenderGrid(columns);
        CollectionAssert.AreEqual(new[] { "Name" }, HeaderTitles(component));

        secondId = "name-copy";
        component.Render(parameters => parameters.Add(p => p.ChildContent, columns));

        component.WaitForAssertion(() =>
        {
            CollectionAssert.AreEqual(new[] { "Name", "Copy" }, HeaderTitles(component));
            CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 1));
        });
    }

    [TestMethod]
    public void BitDataGridInternalPartsShouldRenderNothingWithoutTheGridThatRendersThem()
    {
        // The row, the cell and the cell editor are the grid's own; rendered on their own they render nothing rather
        // than throw.
        Assert.AreEqual(string.Empty, RenderComponent<_BitDataGridRow<Product>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitDataGridCell<Product>>().Markup.Trim());
        Assert.AreEqual(string.Empty, RenderComponent<_BitDataGridCellEditor<Product>>().Markup.Trim());
    }

    [TestMethod]
    public async Task BitDataGridShouldIgnoreANullStateToApply()
    {
        var component = RenderGrid(Columns(new Col { ["Field"] = "Name" }));

        await component.InvokeAsync(() => component.Instance.ApplyStateAsync(null!));

        CollectionAssert.AreEqual(new[] { "Chai", "Aniseed", "Boysenberry" }, ColumnTexts(component, 0));
    }

    [TestMethod]
    public void BitDataGridColumnShouldRenderNoMarkupOfItsOwn()
    {
        var component = RenderGrid(Columns(new Col { ["Field"] = "Name" }));

        var column = component.FindComponent<BitDataGridColumn<Product>>();
        Assert.AreEqual(string.Empty, column.Markup.Trim());
    }

    private IRenderedComponent<BitDataGrid<Product>> RenderGrid(RenderFragment columns,
        Action<ComponentParameterCollectionBuilder<BitDataGrid<Product>>>? configure = null)
    {
        return RenderComponent<BitDataGrid<Product>>(parameters =>
        {
            parameters.Add(p => p.Items, CreateProducts());
            parameters.Add(p => p.ChildContent, columns);
            configure?.Invoke(parameters);
        });
    }

    private static RenderFragment Columns(params Col[] columns) => builder =>
    {
        foreach (var column in columns)
        {
            builder.OpenComponent<BitDataGridColumn<Product>>(0);
            builder.AddMultipleAttributes(1, column!);
            builder.CloseComponent();
        }
    };

    private static IReadOnlyList<IElement> HeaderCells(IRenderedComponent<BitDataGrid<Product>> component)
        => component.FindAll(".bit-dtg-header-row .bit-dtg-hcell[role=columnheader]");

    private static string[] HeaderTitles(IRenderedComponent<BitDataGrid<Product>> component)
        => HeaderCells(component).Select(h => h.QuerySelector(".bit-dtg-htitle")!.TextContent.Trim()).ToArray();

    private static IReadOnlyList<IElement> BodyCells(IRenderedComponent<BitDataGrid<Product>> component, int columnIndex)
        => component.FindAll(".bit-dtg-body > .bit-dtg-row")
                    .Select(r => r.QuerySelectorAll(".bit-dtg-cell")[columnIndex])
                    .ToList();

    private static string[] ColumnTexts(IRenderedComponent<BitDataGrid<Product>> component, int columnIndex)
        => BodyCells(component, columnIndex).Select(c => c.TextContent.Trim()).ToArray();

    private sealed class Col : Dictionary<string, object?>;
}
