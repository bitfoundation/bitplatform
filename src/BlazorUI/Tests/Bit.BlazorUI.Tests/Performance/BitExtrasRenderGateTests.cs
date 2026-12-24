using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// The items, rows and lists of the Extras components are drawn again only when something they show has changed, and
/// the events that change nothing render nothing. What is edited in place still shows with the next render of the page.
/// </summary>
[TestClass]
public class BitExtrasRenderGateTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIServices();
    }

    // What the templates below have drawn since it was last cleared.
    private readonly List<string> _drawn = [];

    private RenderFragment<T> Template<T>(Func<T, string> text) => item => builder =>
    {
        _drawn.Add(text(item));
        builder.AddContent(0, text(item));
    };

    private string[] TakeDrawn()
    {
        string[] drawn = [.. _drawn];
        _drawn.Clear();
        return drawn;
    }

    // ------------------------------------------------------------------ InfiniteScrolling

    // Equal by its number alone, as an item loaded again may be: what it shows is not part of its equality.
    private sealed class Item(int number)
    {
        public int Number { get; } = number;
        public string Text { get; set; } = $"i{number}";
        public override bool Equals(object? obj) => obj is Item other && other.Number == Number;
        public override int GetHashCode() => Number;
    }

    private IRenderedComponent<BitInfiniteScrolling<Item>> ManualList(string mode, Item[] all, RenderFragment<Item> template)
        => RenderComponent<BitInfiniteScrolling<Item>>(p => p
            .Add(c => c.Manual, true)
            .Add(c => c.Preload, true)
            .Add(c => c.Feed, mode == "feed")
            .Add(c => c.ItemKey, mode == "plain" ? null : i => i.Number)
            .Add(c => c.ItemsProvider, r => ValueTask.FromResult<IEnumerable<Item>>(all.Skip(r.Skip).Take(2)))
            .Add(c => c.ItemTemplate, template));

    // Items the template puts a component in are each drawn behind a gate of their own.
    [TestMethod]
    [DataRow("feed")]
    [DataRow("keyed")]
    [DataRow("plain")]
    public async Task ALoadedPageShouldDrawItsOwnItemsAlone(string mode)
    {
        var all = Enumerable.Range(0, 6).Select(i => new Item(i)).ToArray();
        var text = Template<Item>(i => i.Text);
        var list = ManualList(mode, all, item => builder =>
        {
            text(item)(builder);
            builder.OpenComponent<BitIcon>(1);
            builder.CloseComponent();
        });

        // The first item's template is run once more, to find out whether it renders a component.
        list.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "i0", "i0", "i1" }, _drawn));
        _drawn.Clear();

        await list.InvokeAsync(() => list.Instance.LoadMoreAsync());
        CollectionAssert.AreEqual(new[] { "i2", "i3" }, TakeDrawn());

        // The page may have changed what any of them shows.
        all[1].Text = "edited";
        list.Render(p => p.Add(c => c.AriaLabel, "again"));
        CollectionAssert.AreEqual(new[] { "i0", "edited", "i2", "i3" }, TakeDrawn());

        // The items handed over again are drawn again, the same instances edited in place and equal ones alike.
        all[0].Text = "first";
        await list.InvokeAsync(() => list.Instance.SetItemsAsync([all[0], new Item(1)]));
        CollectionAssert.AreEqual(new[] { "first", "i1" }, TakeDrawn());

        all[0].Text = "loaded again";
        await list.InvokeAsync(() => list.Instance.RefreshDataAsync());
        CollectionAssert.AreEqual(new[] { "loaded again", "edited" }, TakeDrawn());
        StringAssert.Contains(list.Markup, "loaded again");
    }

    // A gate is a component per item, which costs more than it saves on an item of elements and text: such an item is drawn
    // with the list, again with each render of it, the new pages and the page's changes included.
    [TestMethod]
    [DataRow("feed")]
    [DataRow("keyed")]
    [DataRow("plain")]
    public async Task ItemsOfElementsAndTextShouldBeDrawnWithoutAComponentEach(string mode)
    {
        var all = Enumerable.Range(0, 6).Select(i => new Item(i)).ToArray();
        var list = ManualList(mode, all, item => builder =>
        {
            builder.OpenElement(0, "b");
            builder.AddContent(1, item.Text);
            builder.CloseElement();
        });
        string[] Shown() => [.. list.FindAll("b").Select(e => e.TextContent)];

        list.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "i0", "i1" }, Shown()));

        await list.InvokeAsync(() => list.Instance.LoadMoreAsync());
        CollectionAssert.AreEqual(new[] { "i0", "i1", "i2", "i3" }, Shown());
        Assert.IsEmpty(list.FindComponents<_BitItemGate<BitItemState<Item>>>());

        all[1].Text = "edited";
        list.Render(p => p.Add(c => c.AriaLabel, "again"));
        CollectionAssert.AreEqual(new[] { "i0", "edited", "i2", "i3" }, Shown());

        await list.InvokeAsync(() => list.Instance.SetItemsAsync([all[4], all[5]]));
        CollectionAssert.AreEqual(new[] { "i4", "i5" }, Shown());
        Assert.IsEmpty(list.FindComponents<_BitItemGate<BitItemState<Item>>>());
    }

    // What the items hold is asked of the first one drawn, so a list that starts empty asks once it has one.
    [TestMethod]
    public async Task AListThatStartsEmptyShouldGateTheItemsThatHoldAComponent()
    {
        var list = ManualList("keyed", [], _ => builder => { builder.OpenComponent<BitIcon>(0); builder.CloseComponent(); });
        Assert.IsEmpty(list.FindComponents<_BitItemGate<BitItemState<Item>>>());

        await list.InvokeAsync(() => list.Instance.SetItemsAsync([new Item(0), new Item(1)]));
        Assert.HasCount(2, list.FindComponents<_BitItemGate<BitItemState<Item>>>());
    }

    [TestMethod]
    [DataRow("onclick")]
    [DataRow("onfocus")]
    [DataRow("onblur")]
    public async Task AnAnswerThatTakesTimeShouldRenderNothingOfAPhoneInputEither(string heard)
    {
        var answer = new TaskCompletionSource();
        var phone = RenderComponent<BitPhoneInput>(p => p
            .Add(c => c.OnClick, () => answer.Task).Add(c => c.OnFocus, () => answer.Task).Add(c => c.OnBlur, () => answer.Task));

        using var log = RenderLog.Start(Renderer, phone);
        var raised = phone.Find(".bit-phi-inp").TriggerEventAsync(heard, heard == "onclick" ? new MouseEventArgs() : new FocusEventArgs());
        answer.SetResult();
        await raised;

        Assert.AreEqual(0, log.Root);
    }

    // ------------------------------------------------------------------ The pickers

    private static readonly BitCountry[] FiveCountries =
    [
        new("Alpha", "1", "AA", "AAA"), new("Beta", "2", "BB", "BBB"), new("Gamma", "3", "CC", "CCC"),
        new("Delta", "4", "DD", "DDD"), new("Epsilon", "5", "EE", "EEE"),
    ];

    [TestMethod]
    public void ACountryPickerShouldDrawOnlyTheRowsAnArrowMovesBetween()
    {
        var picker = RenderComponent<BitCountryPicker>(p => p
            .Add(c => c.Countries, FiveCountries).Add(c => c.NoSearchBox, true).Add(c => c.ItemTemplate, Template<BitCountry>(c => c.Name)));

        picker.Find("button.bit-cnp-fld").Click();
        CollectionAssert.AreEqual(FiveCountries.Select(c => c.Name).ToArray(), TakeDrawn());

        picker.Find("button.bit-cnp-fld").KeyDown("ArrowDown");
        CollectionAssert.AreEqual(new[] { "Alpha", "Beta" }, TakeDrawn());
        Assert.AreEqual("Beta", picker.Find(".bit-cnp-act").TextContent);

        // A render of the field alone - the focus coming back to it - draws none of them.
        picker.Find("button.bit-cnp-fld").Focus();
        Assert.IsEmpty(TakeDrawn());

        // The page's own render draws them all, whatever changed.
        picker.Render(p => p.Add(c => c.Classes, new() { Item = "mine" }));
        Assert.HasCount(5, TakeDrawn());
        Assert.HasCount(5, picker.FindAll("button.bit-cnp-itm.mine"));

        // The country picked is the only row whose selection changed.
        picker.FindAll("button.bit-cnp-itm")[3].Click();
        Assert.AreEqual("Delta", picker.Find("[aria-selected=true]").TextContent);
        Assert.AreEqual("Delta", picker.Instance.Value!.Name);
    }

    [TestMethod]
    public void ASearchShouldLeaveTheCountriesItMatches()
    {
        var picker = RenderComponent<BitCountryPicker>(p => p.Add(c => c.Countries, FiveCountries));

        picker.Find("button.bit-cnp-fld").Click();
        picker.Find(".bit-cnp-srch").Input("eta");
        CollectionAssert.AreEqual(new[] { "Beta" }, picker.FindAll("button.bit-cnp-itm").Select(i => i.TextContent.Trim()).ToArray());

        picker.Find(".bit-cnp-srch").Input("none of them");
        Assert.IsEmpty(picker.FindAll("button.bit-cnp-itm"));
        Assert.HasCount(1, picker.FindAll(".bit-cnp-nor"));

        picker.Find(".bit-cnp-srch").Input("");
        Assert.HasCount(5, picker.FindAll("button.bit-cnp-itm"));
        Assert.IsEmpty(picker.FindAll(".bit-cnp-nor"));
    }

    [TestMethod]
    public void ATimeZonePickerShouldDrawOnlyTheRowsAnArrowMovesBetween()
    {
        BitTimeZone[] zones = [new("Etc/UTC", "Zero"), new("Asia/Tokyo", "Tokyo"), new("Europe/Paris", "Paris")];
        var picker = RenderComponent<BitTimeZonePicker<string>>(p => p
            .Add(c => c.TimeZones, zones).Add(c => c.NoSearchBox, true).Add(c => c.ReferenceDate, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero))
            .Add(c => c.ItemTemplate, Template<BitTimeZone>(z => z.Name)));

        picker.Find("button.bit-tzp-fld").Click();
        CollectionAssert.AreEqual(new[] { "Zero", "Paris", "Tokyo" }, TakeDrawn());

        picker.Find("button.bit-tzp-fld").KeyDown("ArrowDown");
        CollectionAssert.AreEqual(new[] { "Zero", "Paris" }, TakeDrawn());

        picker.FindAll("button.bit-tzp-itm")[2].Click();
        Assert.AreEqual("Tokyo", picker.Find("[aria-selected=true]").TextContent);
        Assert.AreEqual("Asia/Tokyo", picker.Instance.Value);

        // Another moment moves the offsets, and with them the order.
        picker.Render(p => p.Add(c => c.ReferenceDate, new DateTimeOffset(2026, 7, 1, 0, 0, 0, TimeSpan.Zero)));
        CollectionAssert.AreEquivalent(new[] { "Zero", "Paris", "Tokyo" }, TakeDrawn().Distinct().ToArray());
    }

    [TestMethod]
    public void ANumberTypedIntoAPhoneInputShouldDrawNoneOfItsCountries()
    {
        var phone = RenderComponent<BitPhoneInput>(p => p
            .Add(c => c.Countries, FiveCountries).Add(c => c.DefaultCountry, FiveCountries[0]).Add(c => c.ItemTemplate, Template<BitCountry>(c => c.Name)));

        phone.Find("button.bit-phi-drp").Click();
        Assert.HasCount(5, TakeDrawn());

        phone.Find(".bit-phi-srch").KeyDown("ArrowDown");
        CollectionAssert.AreEqual(new[] { "Alpha", "Beta" }, TakeDrawn());

        phone.FindAll("button.bit-phi-itm")[2].Click();
        Assert.AreEqual("Gamma", phone.Find("[aria-selected=true]").TextContent);
        TakeDrawn();

        phone.Find(".bit-phi-inp").Input("55");
        phone.Find(".bit-phi-inp").Change("555");
        Assert.IsEmpty(TakeDrawn());
        Assert.AreEqual("555", phone.Instance.Number);
    }

    [TestMethod]
    [DataRow("none", "")]
    [DataRow("OnClick", "onclick")]
    [DataRow("OnFocus", "onfocus")]
    [DataRow("OnBlur", "onblur")]
    [DataRow("OnKeyDown", "onkeydown")]
    [DataRow("OnEnter", "onkeydown")]
    [DataRow("OnEscape", "onkeydown")]
    public void APhoneInputShouldHearOnlyWhatSomethingAnswers(string setup, string heard)
    {
        var raised = 0;
        var phone = RenderComponent<BitPhoneInput>(p =>
        {
            switch (setup)
            {
                case "OnClick": p.Add(c => c.OnClick, () => raised++); break;
                case "OnFocus": p.Add(c => c.OnFocus, () => raised++); break;
                case "OnBlur": p.Add(c => c.OnBlur, () => raised++); break;
                case "OnKeyDown": p.Add(c => c.OnKeyDown, () => raised++); break;
                case "OnEnter": p.Add(c => c.OnEnter, () => raised++); break;
                case "OnEscape": p.Add(c => c.OnEscape, () => raised++); break;
            }
        });

        var input = phone.Find(".bit-phi-inp");
        var bound = new[] { "onclick", "onfocus", "onblur", "onkeydown" }.Where(e => input.HasAttribute($"blazor:{e}")).ToArray();
        CollectionAssert.AreEqual(heard.Length == 0 ? [] : new[] { heard }, bound);
        if (heard.Length == 0) return;

        // What only passes the event on renders nothing of the field.
        using var log = RenderLog.Start(Renderer, phone);
        input.TriggerEvent(heard, heard switch
        {
            "onclick" => new MouseEventArgs(),
            "onkeydown" => new KeyboardEventArgs { Key = setup == "OnEscape" ? "Escape" : "Enter" },
            _ => new FocusEventArgs(),
        });
        Assert.AreEqual(1, raised);
        Assert.AreEqual(0, log.Root);
    }

    // ------------------------------------------------------------------ CommandPalette

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ACommandPaletteShouldRenderAHoverOnlyWhereItMovesTheActiveRow(bool disabled)
    {
        BitCommandPaletteCommand[] commands = [new() { Id = "a", Title = "One" }, new() { Id = "b", Title = "Two" }];
        var palette = RenderComponent<BitCommandPalette>(p => p.Add(c => c.Commands, commands).Add(c => c.DisablePointerSelection, disabled));
        await palette.InvokeAsync(() => palette.Instance.OpenAsync());

        var rows = palette.FindAll("[data-value]");
        Assert.AreEqual(disabled is false, rows[1].HasAttribute("blazor:onmouseenter"));
        if (disabled) return;

        using var log = RenderLog.Start(Renderer, palette);
        rows[0].TriggerEvent("onmouseenter", new MouseEventArgs());
        Assert.AreEqual(0, log.Root, "the first row is the active one already");

        rows[1].TriggerEvent("onmouseenter", new MouseEventArgs());
        Assert.AreEqual(1, log.Root);
        Assert.AreEqual("true", palette.Find("[data-value=b]").GetAttribute("aria-selected"));
    }

    // ------------------------------------------------------------------ ContextMenu and ImageViewer

    [TestMethod]
    public void TheKeysTypedInsideAContextMenusAreaShouldRenderNothing()
    {
        var menu = RenderComponent<BitContextMenu<BitMenuButtonItem>>(p => p.Add(c => c.Items, [new() { Text = "Cut" }]).AddChildContent("<input id=\"in\" />"));

        using var log = RenderLog.Start(Renderer, menu);
        menu.Find(".bit-ctm").KeyDown("a");
        Assert.AreEqual(0, log.Root);
    }

    [TestMethod]
    public void TheKeysTypedOnAnImageViewerShouldRenderOnlyTheEscapeThatLeavesItsFullScreen()
    {
        var full = true;
        var viewer = RenderComponent<BitImageViewer>(p => p.Add(c => c.Src, "a.png").Bind(c => c.FullScreen, full, v => full = v));

        using var log = RenderLog.Start(Renderer, viewer);
        viewer.Find(".bit-imv").KeyDown("ArrowLeft");
        Assert.AreEqual(0, log.Root);

        viewer.Find(".bit-imv").KeyDown("Escape");
        Assert.AreNotEqual(0, log.Root);
        Assert.IsFalse(viewer.Instance.FullScreen);
    }

    // ------------------------------------------------------------------ CodeEditor

    // Each of the texts beside what the edits make of it one after another.
    [TestMethod]
    [DataRow("abcdef", new[] { 0, 1, 3, 1, 6, 0 }, new[] { "XY", "", "Z" }, DisplayName = "Up the text")]
    [DataRow("abcdef", new[] { 5, 1, 3, 1, 0, 2 }, new[] { "XY", "", "Z" }, DisplayName = "Down the text")]
    [DataRow("abcdef", new[] { 2, 1, 0, 1, 4, 1 }, new[] { "XY", "Q", "Z" }, DisplayName = "In no order")]
    [DataRow("abcdef", new[] { 0, 1, 1, 2, 2, 1 }, new[] { "XY", "Q", "Z" }, DisplayName = "One over another")]
    [DataRow("", new[] { 0, 0, 1, 0, 2, 0 }, new[] { "a", "b", "c" }, DisplayName = "One after another")]
    [DataRow("abc", new[] { 3, 0, 3, 0, 3, 0 }, new[] { "x", "y", "z" }, DisplayName = "At one place")]
    public async Task TheEditsOfManyCaretsShouldMakeTheTextEachOfThemWouldInTurn(string text, int[] ranges, string[] texts)
    {
        var expected = text;
        for (var k = 0; k < texts.Length; k++)
        {
            expected = expected[..ranges[2 * k]] + texts[k] + expected[(ranges[2 * k] + ranges[2 * k + 1])..];
        }

        var value = text;
        var editor = RenderComponent<BitCodeEditor>(p => p.Bind(c => c.Value, value, v => value = v));
        await editor.InvokeAsync(() => editor.Instance._OnEdits(0, 1, JsonSerializer.SerializeToElement(ranges), texts, expected.Length, true, false));

        Assert.AreEqual(expected, value);
    }
}
