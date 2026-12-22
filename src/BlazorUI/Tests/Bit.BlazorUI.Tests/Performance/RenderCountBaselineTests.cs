using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// The render counts of the scenarios <c>docs/plans/Performance</c> sets out to lower, measured on the code as it is.
/// Each test asserts that a scenario costs exactly its baseline constant: a render that comes back fails it, and so
/// does a fix that lowers it - which then lowers the constant to the new number and records it in
/// <c>docs/plans/Performance/PROGRESS.md</c>. The numbers are also written to the test output.
/// </summary>
/// <remarks>
/// The counts are own renders (<see cref="RenderLog"/>), not bUnit's <c>RenderCount</c>, which also counts the renders
/// of the components under a component. An event goes through <see cref="RenderCounts.Raise"/>, which treats an element
/// with no handler bound for it the way a browser does - nothing reaches .NET - so a fix that stops binding a handler
/// shows up as a lower count here rather than as an exception.
/// </remarks>
[TestClass]
public class RenderCountBaselineTests : BunitTestContext
{
    private const string Lower = "A fix that lowered it lowers the constant to the new number and records it in docs/plans/Performance/PROGRESS.md; a higher number is a render that came back.";

    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    private void Report(string scenario, string measure, int value)
        => TestContext.WriteLine($"[RenderCount] {scenario}: {measure} = {value}");

    // ------------------------------------------------------------------ R1.8 TextField

    // Focus (focus + focusin), 10 characters typed (keydown, input, keyup each), the change the browser raises before the
    // blur, then the blur (blur + focusout): 34 events, on a BitTextField bound with @bind-Value (not Immediate) on a page.
    // Was one field render per event, plus the parameter pass the page hands it back with the committed value (35 at the
    // phase 0 baseline).
    private const int TextFieldBaseline = 13;
    private const int TextFieldPageBaseline = 1;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void TextField_FocusTypeTenCharactersAndBlur()
    {
        var page = RenderComponent<RenderCountTextFieldHost>();
        using var log = RenderLog.Start(Renderer, page);

        RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onfocus", new FocusEventArgs { Type = "focus" });
        RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onfocusin", new FocusEventArgs { Type = "focusin" });

        var text = "";
        foreach (var c in "abcdefghij")
        {
            text += c;
            RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onkeydown", (KeyboardEventArgs)Key.Get(c));
            RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "oninput", new ChangeEventArgs { Value = text });
            RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onkeyup", (KeyboardEventArgs)Key.Get(c));
        }

        RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onchange", new ChangeEventArgs { Value = text });
        RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onblur", new FocusEventArgs { Type = "blur" });
        RenderCounts.Raise(page.Find("input.bit-tfl-inp"), "onfocusout", new FocusEventArgs { Type = "focusout" });

        Assert.AreEqual("abcdefghij", page.Instance.Text);

        var fieldRenders = log.Of<BitTextField>();
        Report("R1.8 TextField focus + 10 chars + blur (34 events)", "BitTextField renders", fieldRenders);
        Report("R1.8 TextField focus + 10 chars + blur (34 events)", "page renders", log.Root);

        Assert.AreEqual(TextFieldBaseline, fieldRenders, $"BitTextField renders over focus, 10 typed characters and blur. {Lower}");
        Assert.AreEqual(TextFieldPageBaseline, log.Root, $"Page renders over focus, 10 typed characters and blur. {Lower}");
    }

    // ------------------------------------------------------------------ R1.2 NumberField

    // 20 plain wheel events (no Shift) over a BitNumberField<int> that does not have the focus - a page scrolled over it.
    // Was one render per tick, though nothing changed (20 at the phase 0 baseline); R1.2 binds the wheel only while the
    // field has the focus, so none reaches .NET.
    private const int NumberFieldWheelBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void NumberField_TwentyWheelTicksWithoutFocus()
    {
        var field = RenderComponent<BitNumberField<int>>(p => p.Add(c => c.Value, 5));
        using var log = RenderLog.Start(Renderer, field);

        for (var i = 0; i < 20; i++)
        {
            RenderCounts.Raise(field.Find("input"), "onwheel", new WheelEventArgs { Type = "wheel", DeltaY = 100 });
        }

        Assert.AreEqual(5, field.Instance.Value);

        Report("R1.2 NumberField 20 wheel ticks, not focused", "BitNumberField renders", log.Root);

        Assert.AreEqual(NumberFieldWheelBaseline, log.Root, $"BitNumberField renders over 20 wheel ticks without focus. {Lower}");
    }

    // ------------------------------------------------------------------ R1.1 Carousel

    // A pointer passing over a 3-slide BitCarousel (default parameters: no AutoPlay) without pressing: mouseenter on the
    // root, 20 pointermoves and a pointerleave on the slides' container, mouseleave on the root (23 events).
    // Was one carousel render per event, each re-rendering the three slides (23 and 69 at the phase 0 baseline); R1.1
    // listens to the hover and the moves only where they can act and skips the render of the release that ends nothing,
    // so none of the 23 renders it.
    private const int CarouselBaseline = 0;
    private const int CarouselSlidesBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Carousel_HoverWithoutDrag()
    {
        Services.AddScoped(_ => new BitPageVisibility(new TestJsRuntime()));
        var carousel = RenderComponent<BitCarousel>(p => p.Add(c => c.ChildContent, b =>
        {
            for (var i = 0; i < 3; i++)
            {
                var slide = i;
                b.OpenComponent<BitCarouselItem>(0);
                b.AddComponentParameter(1, "ChildContent", (RenderFragment)(s => s.AddContent(0, $"Slide {slide}")));
                b.CloseComponent();
            }
        }));
        using var log = RenderLog.Start(Renderer, carousel);
        Assert.AreEqual(3, log.Instances(typeof(BitCarouselItem)));

        RenderCounts.Raise(carousel.Find(".bit-csl"), "onmouseenter", new MouseEventArgs { Type = "mouseenter" });
        for (var i = 0; i < 20; i++)
        {
            RenderCounts.Raise(carousel.Find(".bit-csl-cnt"), "onpointermove", new PointerEventArgs { Type = "pointermove", ClientX = 10 + i, ClientY = 10 });
        }
        RenderCounts.Raise(carousel.Find(".bit-csl-cnt"), "onpointerleave", new PointerEventArgs { Type = "pointerleave" });
        RenderCounts.Raise(carousel.Find(".bit-csl"), "onmouseleave", new MouseEventArgs { Type = "mouseleave" });

        var slideRenders = log.Of<BitCarouselItem>();
        Report("R1.1 Carousel hover (23 events, no drag)", "BitCarousel renders", log.Root);
        Report("R1.1 Carousel hover (23 events, no drag)", "BitCarouselItem renders (3 slides)", slideRenders);

        Assert.AreEqual(CarouselBaseline, log.Root, $"BitCarousel renders over a hover without a drag. {Lower}");
        Assert.AreEqual(CarouselSlidesBaseline, slideRenders, $"BitCarouselItem renders over a hover without a drag. {Lower}");
    }

    // ------------------------------------------------------------------ R4.1-R4.2 a form of 20 inputs

    // An EditForm with a DataAnnotationsValidator over 8 BitTextFields, 6 BitNumberField<int>s and 6 BitCheckboxes, all
    // bound with @bind-Value (RenderCountFormHost); the first text field's value changed (its change event).
    // At the phase 0 baseline every input rendered twice (40): its OnValidationStateChanged render and the parameter pass
    // of the page's render after the bound value changed. R4.1 renders an input on a change of the validation state only
    // when what it draws from it moved, which here is the changed field alone: 21 = the 20 parameter passes (each input
    // is handed a new ValueExpression by @bind-Value, so every one re-renders - F2.5's subject) + the changed field.
    private const int FormInputsBaseline = 21;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Form_OneFieldChangedInAFormOfTwentyInputs()
    {
        var form = RenderComponent<RenderCountFormHost>();
        using var log = RenderLog.Start(Renderer, form);
        Assert.AreEqual(20, log.Instances(typeof(BitInputBase<>)));

        RenderCounts.Raise(form.Find("input.bit-tfl-inp"), "onchange", new ChangeEventArgs { Value = "changed" });

        Assert.AreEqual("changed", form.Instance.Model.Text1);

        var perInput = log.PerInstance(typeof(BitInputBase<>));
        var total = perInput.Sum(i => i.Renders);
        Report("R4.1 form of 20 inputs, one change", "renders of the 20 inputs", total);
        TestContext.WriteLine($"[RenderCount]   per input, in order: {string.Join(", ", perInput.Select(i => $"{i.Instance.GetType().Name.Split('`')[0]}={i.Renders}"))}");

        Assert.AreEqual(FormInputsBaseline, total, $"Renders of the 20 inputs of a form when one field changes. {Lower}");
    }

    // ------------------------------------------------------------------ R2.1, R3.3, C1 Dropdown

    // A closed BitDropdown<BitDropdownItem<string>, string> of 200 items (Items API, single select, Value "v5", a
    // counting ValueComparer) on a page; the page rendered again with the same Items reference.
    // At the phase 0 baseline the dropdown and all 200 items rendered, each item's selected check going through the
    // ValueComparer again (200 calls). C1.1 and R2.1 keep the item caches over a pass that changes none of their inputs
    // and render an item only when what it draws changed (_BitDropdownItem.ShouldRender), and R3.3 leaves the items of a
    // closed one out (BitPopupContent), so the dropdown alone renders.
    private const int DropdownBaseline = 1;
    private const int DropdownItemsBaseline = 0;
    private const int DropdownComparerCallsBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task Dropdown_ParentRerenderOverAClosedDropdownOfTwoHundredItems()
    {
        List<BitDropdownItem<string>> items = [.. Enumerable.Range(0, 200).Select(i => new BitDropdownItem<string> { Text = $"Item {i}", Value = $"v{i}" })];
        var comparer = new CountingComparer();

        var page = RenderComponent<RenderCountHost>(p => p.Add(c => c.ChildContent, b =>
        {
            b.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
            b.AddComponentParameter(1, "Items", items);
            b.AddComponentParameter(2, "Value", "v5");
            b.AddComponentParameter(3, "ValueComparer", comparer);
            b.CloseComponent();
        }));
        using var log = RenderLog.Start(Renderer, page);
        Assert.AreEqual(0, log.Instances(typeof(_BitDropdownItem<,>)), "A closed dropdown leaves its items out (R3.3).");
        comparer.Calls = 0;

        await page.Instance.RerenderAsync();

        var dropdownRenders = log.Of<BitDropdown<BitDropdownItem<string>, string>>();
        var itemRenders = log.Of(typeof(_BitDropdownItem<,>));
        Report("R2.1/R3.3 closed Dropdown of 200, parent re-render", "BitDropdown renders", dropdownRenders);
        Report("R2.1/R3.3 closed Dropdown of 200, parent re-render", "_BitDropdownItem renders", itemRenders);
        Report("C1 Dropdown caches per pass", "ValueComparer calls (Equals + GetHashCode)", comparer.Calls);

        Assert.AreEqual(DropdownBaseline, dropdownRenders, $"BitDropdown renders on a parent re-render. {Lower}");
        Assert.AreEqual(DropdownItemsBaseline, itemRenders, $"_BitDropdownItem renders on a parent re-render of a closed dropdown. {Lower}");
        Assert.AreEqual(DropdownComparerCallsBaseline, comparer.Calls, $"ValueComparer calls on a parent re-render (the values lookup and the selected check rebuilt per pass). {Lower}");
    }

    // ------------------------------------------------------------------ R3.1 DatePicker

    // A closed BitDatePicker (en-US, Value 2024-03-15, a counting DayCellTemplate) on a page; the page rendered again.
    // At the phase 0 baseline the closed picker rendered its 42 day cells and kept 54 grid buttons (42 days and 12
    // months) in the markup. R3.1 leaves the grids out of a closed callout (BitPopupContent), so it renders none.
    private const int DatePickerBaseline = 1;
    private const int DatePickerDayCellsBaseline = 0;
    private const int DatePickerGridButtonsBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public async Task DatePicker_ParentRerenderOverAClosedDatePicker()
    {
        var dayCells = 0;
        RenderFragment<DateTimeOffset> dayCell = date => b => { dayCells++; b.AddContent(0, date.Day); };

        var page = RenderComponent<RenderCountHost>(p => p.Add(c => c.ChildContent, b =>
        {
            b.OpenComponent<BitDatePicker>(0);
            b.AddComponentParameter(1, "Value", (DateTimeOffset?)new DateTimeOffset(2024, 3, 15, 0, 0, 0, TimeSpan.Zero));
            b.AddComponentParameter(2, "Culture", CultureInfo.GetCultureInfo("en-US"));
            b.AddComponentParameter(3, "DayCellTemplate", dayCell);
            b.CloseComponent();
        }));

        Assert.IsFalse(page.FindComponent<BitDatePicker>().Instance.IsOpen);
        var gridButtons = page.FindAll("button[role=gridcell]").Count;
        using var log = RenderLog.Start(Renderer, page);
        dayCells = 0;

        await page.Instance.RerenderAsync();

        var renders = log.Of<BitDatePicker>();
        Report("R3.1 closed DatePicker, parent re-render", "BitDatePicker renders", renders);
        Report("R3.1 closed DatePicker, parent re-render", "DayCellTemplate invocations", dayCells);
        Report("R3.1 closed DatePicker", "grid buttons (button[role=gridcell]: 42 days + 12 months) in the markup while closed", gridButtons);

        Assert.AreEqual(DatePickerBaseline, renders, $"BitDatePicker renders on a parent re-render. {Lower}");
        Assert.AreEqual(DatePickerDayCellsBaseline, dayCells, $"Day cells a closed BitDatePicker renders on a parent re-render. {Lower}");
        Assert.AreEqual(DatePickerGridButtonsBaseline, gridButtons, $"Grid buttons (42 days, 12 months) a closed BitDatePicker keeps in the markup. {Lower}");
    }

    // ------------------------------------------------------------------ R1.15 Callout

    // A closed BitCallout (Anchor and Content, no OpenOnHover): 10 mouseenter/mouseleave pairs over its root.
    // Was one render per event (20 at the phase 0 baseline).
    private const int CalloutBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void Callout_HoverOverAClosedCallout()
    {
        var callout = RenderComponent<BitCallout>(p =>
        {
            p.Add(c => c.Anchor, b => b.AddMarkupContent(0, "<button>anchor</button>"));
            p.Add(c => c.Content, b => b.AddMarkupContent(0, "<p>content</p>"));
        });
        using var log = RenderLog.Start(Renderer, callout);

        for (var i = 0; i < 10; i++)
        {
            RenderCounts.Raise(callout.Find(".bit-clo"), "onmouseenter", new MouseEventArgs { Type = "mouseenter" });
            RenderCounts.Raise(callout.Find(".bit-clo"), "onmouseleave", new MouseEventArgs { Type = "mouseleave" });
        }

        Assert.IsFalse(callout.Instance.IsOpen);

        Report("R1.15 closed Callout, 10 hover in/out pairs", "BitCallout renders", log.Root);

        Assert.AreEqual(CalloutBaseline, log.Root, $"BitCallout renders over 10 hovers of a closed callout. {Lower}");
    }

    // ------------------------------------------------------------------ X1.1/X1.2 DataGrid

    // A BitDataGrid of 1,000 rows x 10 columns (Field columns, KeyField, not virtualized, not paged, so every row is
    // rendered), SelectionMode.Single; a click on the first row selects it.
    // At the phase 0 baseline the grid rendered once, and so did every row and every cell. X1.1 renders a row and a cell
    // only when what it draws changed (_BitDataGridRow.ShouldRender, _BitDataGridCell.ShouldRender): the row selected.
    private const int DataGridBaseline = 1;
    private const int DataGridRowsBaseline = 1;
    private const int DataGridCellsBaseline = 0;

    [TestMethod]
    [TestCategory("RenderCount")]
    public void DataGrid_SelectionClickInAGridOfAThousandRows()
    {
        List<GridRow> rows = [.. Enumerable.Range(0, 1000).Select(GridRow.Of)];
        var grid = RenderComponent<BitDataGrid<GridRow>>(p =>
        {
            p.Add(c => c.Items, rows);
            p.Add(c => c.KeyField, r => r.Id);
            p.Add(c => c.SelectionMode, BitSelectionMode.Single);
            p.Add(c => c.ChildContent, b =>
            {
                foreach (var field in GridRow.Fields)
                {
                    b.OpenComponent<BitDataGridColumn<GridRow>>(0);
                    b.AddComponentParameter(1, "Field", field);
                    b.CloseComponent();
                }
            });
        });
        using var log = RenderLog.Start(Renderer, grid);
        Assert.AreEqual(1000, log.Instances(typeof(_BitDataGridRow<>)));
        Assert.AreEqual(10000, log.Instances(typeof(_BitDataGridCell<>)));

        RenderCounts.Raise(grid.Find(".bit-dtg-body .bit-dtg-row"), "onclick", new MouseEventArgs { Type = "click", Detail = 1 });

        Assert.AreEqual(1, grid.FindAll(".bit-dtg-body .bit-dtg-row[aria-selected=true]").Count);

        var rowRenders = log.Of(typeof(_BitDataGridRow<>));
        var cellRenders = log.Of(typeof(_BitDataGridCell<>));
        Report("X1.1 DataGrid 1,000 x 10, selection click", "BitDataGrid renders", log.Root);
        Report("X1.1 DataGrid 1,000 x 10, selection click", "_BitDataGridRow renders", rowRenders);
        Report("X1.1 DataGrid 1,000 x 10, selection click", "_BitDataGridCell renders", cellRenders);

        Assert.AreEqual(DataGridBaseline, log.Root, $"BitDataGrid renders on a selection click. {Lower}");
        Assert.AreEqual(DataGridRowsBaseline, rowRenders, $"Row renders on a selection click. {Lower}");
        Assert.AreEqual(DataGridCellsBaseline, cellRenders, $"Cell renders on a selection click. {Lower}");
    }

    public sealed class GridRow
    {
        public static readonly string[] Fields = ["Id", "A", "B", "C", "D", "E", "F", "G", "H", "I"];

        public int Id { get; set; }
        public string A { get; set; } = "";
        public string B { get; set; } = "";
        public string C { get; set; } = "";
        public string D { get; set; } = "";
        public string E { get; set; } = "";
        public string F { get; set; } = "";
        public string G { get; set; } = "";
        public string H { get; set; } = "";
        public string I { get; set; } = "";

        public static GridRow Of(int i) => new()
        {
            Id = i,
            A = $"a{i}",
            B = $"b{i}",
            C = $"c{i}",
            D = $"d{i}",
            E = $"e{i}",
            F = $"f{i}",
            G = $"g{i}",
            H = $"h{i}",
            I = $"i{i}",
        };
    }

    private sealed class CountingComparer : IEqualityComparer<string>
    {
        public int Calls;

        public bool Equals(string? x, string? y)
        {
            Interlocked.Increment(ref Calls);
            return string.Equals(x, y, StringComparison.Ordinal);
        }

        public int GetHashCode(string obj)
        {
            Interlocked.Increment(ref Calls);
            return obj.GetHashCode(StringComparison.Ordinal);
        }
    }
}
