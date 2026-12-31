using System.Collections.Generic;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// The words the components fall back on (BitStrings): one translated object reaches every component, a parameter
/// still wins over it, and AddBitBlazorUIServices sets it. Current is process-wide, so every test puts it back.
/// </summary>
[TestClass, DoNotParallelize]
public sealed class BitStringsTests : BunitTestContext
{
    private sealed class GermanStrings : BitStrings
    {
        public override string IncreaseValue => "Erhöhen";
        public override string DecreaseValue => "Verringern";
        public override string ClearValue => "Wert löschen";
        public override string Loading => "Wird geladen";
        public override string InvalidInput => "Ungültige Eingabe";
        public override string ClearText => "Text löschen";
        public override string Breadcrumb => "Brotkrümelpfad";
        public override string Pagination => "Seitennavigation";
        public override string PageFormat => "Seite {0}";
        public override string NoItemsFound => "Keine Einträge";
        public override string NoResultsFound => "Keine Treffer";
        public override string RemoveFormat => "{0} entfernen";
        public override string AddItemFormat => "„{0}“ hinzufügen";
        public override string OneSearchResult => "1 Treffer";
        public override string SearchResultsFormat => "{0} Treffer gefunden";
        public override string OneMoreCharacterToSearch => "Noch 1 Zeichen";
        public override string MinSearchLengthFormat => "Noch {0} Zeichen eingeben";
        public override string MaxSelectedItemsFormat => "Höchstens {0} Einträge";
        public override string SelectedItemsFormat => "{0} Einträge ausgewählt";
        public override string Ok => "In Ordnung";
        public override string Cancel => "Abbrechen";
    }

    [TestCleanup]
    public void ResetStrings() => BitStrings.Current = null;

    [TestMethod]
    public void CurrentShouldDefaultToTheEnglishStringsAndGoBackToThemOnNull()
    {
        Assert.AreSame(BitStrings.Default, BitStrings.Current);
        Assert.AreEqual("Increase value", BitStrings.Current.IncreaseValue);

        BitStrings.Current = new GermanStrings();
        Assert.AreEqual("Erhöhen", BitStrings.Current.IncreaseValue);
        // A member the subclass leaves alone keeps its English.
        Assert.AreEqual("Clear selection", BitStrings.Current.ClearSelection);

        BitStrings.Current = null;
        Assert.AreSame(BitStrings.Default, BitStrings.Current);
    }

    [TestMethod]
    public void AddBitBlazorUIServicesShouldSetTheStringsAndKeepThemWhenLeftUnset()
    {
        var german = new GermanStrings();

        new ServiceCollection().AddBitBlazorUIServices(o => o.Strings = german);
        Assert.AreSame(german, BitStrings.Current);

        new ServiceCollection().AddBitBlazorUIServices(o => o.TrySingleton = false);
        Assert.AreSame(german, BitStrings.Current);
    }

    [TestMethod]
    public void TranslatedStringsShouldReachTheNumberField()
    {
        BitStrings.Current = new GermanStrings();

        var component = RenderComponent<BitNumberField<int?>>(parameters =>
        {
            parameters.Add(p => p.Mode, BitSpinButtonMode.Compact);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, 7);
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder => builder.AddContent(0, "!")));
        });

        Assert.AreEqual("Erhöhen", component.Find(".bit-nfl-aup").GetAttribute("aria-label"));
        Assert.AreEqual("Verringern", component.Find(".bit-nfl-adn").GetAttribute("aria-label"));
        Assert.AreEqual("Wert löschen", component.Find(".bit-nfl-cbt").GetAttribute("aria-label"));
        Assert.AreEqual("Ungültige Eingabe, Wird geladen", component.Find("span[role=status]").TextContent.Trim());
    }

    [TestMethod]
    public void AParameterShouldStillWinOverTheStrings()
    {
        BitStrings.Current = new GermanStrings();

        var component = RenderComponent<BitNumberField<int>>(parameters =>
        {
            parameters.Add(p => p.Mode, BitSpinButtonMode.Compact);
            parameters.Add(p => p.IncrementAriaLabel, "Plus");
        });

        Assert.AreEqual("Plus", component.Find(".bit-nfl-aup").GetAttribute("aria-label"));
        Assert.AreEqual("Verringern", component.Find(".bit-nfl-adn").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void TranslatedStringsShouldReachOtherComponents()
    {
        BitStrings.Current = new GermanStrings();

        var textField = RenderComponent<BitTextField>(parameters => parameters.Add(p => p.ShowClearButton, true));
        textField.Find(".bit-tfl-inp").Change("hallo");
        Assert.AreEqual("Text löschen", textField.Find(".bit-tfl-cbt").GetAttribute("aria-label"));

        var breadcrumb = RenderComponent<BitBreadcrumb<BitBreadcrumbItem>>(parameters =>
            parameters.Add(p => p.Items, [new BitBreadcrumbItem { Text = "Start" }]));
        Assert.AreEqual("Brotkrümelpfad", breadcrumb.Find("nav").GetAttribute("aria-label"));

        var pagination = RenderComponent<BitPagination>(parameters =>
        {
            parameters.Add(p => p.Count, 5);
            parameters.Add(p => p.DefaultSelectedPage, 3);
        });
        Assert.AreEqual("Seitennavigation", pagination.Find("nav").GetAttribute("aria-label"));
        Assert.AreEqual("Seite 3", pagination.Find(".bit-pgn-sel").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void TranslatedStringsShouldReachTheDropdown()
    {
        BitStrings.Current = new GermanStrings();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        List<BitDropdownItem<string>> items = [new() { Text = "Apfel", Value = "a" }, new() { Text = "Apfelsine", Value = "o" }, new() { Text = "Birne", Value = "b" }];

        var combo = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MinSearchLength, 3);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValues, new[] { "b" });
        });
        Assert.AreEqual("Birne entfernen", combo.Find(".bit-drp-crb").GetAttribute("aria-label"));

        combo.Find(".bit-drp-inp").Input("A");
        Assert.AreEqual("Noch 2 Zeichen eingeben", combo.Find(".bit-drp-shn").TextContent.Trim());
        combo.Find(".bit-drp-inp").Input("Ap");
        Assert.AreEqual("Noch 1 Zeichen", combo.Find(".bit-drp-shn").TextContent.Trim());
        combo.Find(".bit-drp-inp").Input("Apf");
        Assert.AreEqual("2 Treffer gefunden", combo.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual("„Apf“ hinzufügen", combo.Find(".bit-drp-dyn").TextContent.Trim());
        combo.Find(".bit-drp-inp").Input("Apfels");
        Assert.AreEqual("1 Treffer", combo.Find(".bit-drp-lvr").TextContent.Trim());

        var limited = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxDisplayedItems, 1);
            parameters.Add(p => p.MaxSelectedItems, 2);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValues, new[] { "a", "b" });
        });
        Assert.AreEqual("Höchstens 2 Einträge", limited.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual("2 Einträge ausgewählt", limited.Find(".bit-drp-tdp > [aria-hidden=true]").TextContent.Trim());
    }

    [TestMethod]
    public void TranslatedStringsShouldBeWhatEveryEmptyListSays()
    {
        BitStrings.Current = new GermanStrings();

        var basicList = RenderComponent<BitBasicList<int>>(parameters => parameters.Add(p => p.Items, []));
        Assert.AreEqual("Keine Einträge", basicList.Find(".bit-bsl-emp").TextContent.Trim());

        var virtualize = RenderComponent<BitVirtualize<int>>(parameters =>
        {
            parameters.Add(p => p.Items, []);
            parameters.Add(p => p.ItemTemplate, (RenderFragment<int>)(item => builder => builder.AddContent(0, item)));
        });
        Assert.AreEqual("Keine Einträge", virtualize.Find(".bit-vir-emp").TextContent.Trim());

        var accordionList = RenderComponent<BitAccordionList<BitAccordionListItem>>(parameters => parameters.Add(p => p.Items, []));
        Assert.AreEqual("Keine Einträge", accordionList.Find(".bit-acl-emp").TextContent.Trim());

        // The texts object of the grid reads the strings each time it is asked, not once when it is made, so an
        // instance made before the strings were set still says them; a text set on it wins over them.
        var gridStrings = new BitDataGridStrings();
        Assert.AreEqual("Keine Einträge", gridStrings.EmptyText);
        Assert.AreEqual("Keine Treffer", gridStrings.NoMatchesText);
        BitStrings.Current = null;
        Assert.AreEqual("No items found", gridStrings.EmptyText);
        gridStrings.EmptyText = "Leer";
        Assert.AreEqual("Leer", gridStrings.EmptyText);
    }

    [TestMethod]
    public void TranslatedStringsShouldReachThePopConfirm()
    {
        BitStrings.Current = new GermanStrings();

        var popConfirm = RenderComponent<BitPopConfirm>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Message, "Löschen?");
        });
        Assert.AreEqual("Abbrechen", popConfirm.Find(".bit-pcf-cbt").TextContent.Trim());
        Assert.AreEqual("In Ordnung", popConfirm.Find(".bit-pcf-obt").TextContent.Trim());

        popConfirm.Render(parameters =>
        {
            parameters.Add(p => p.CancelText, "Nein");
            parameters.Add(p => p.ConfirmText, "Ja");
        });
        Assert.AreEqual("Nein", popConfirm.Find(".bit-pcf-cbt").TextContent.Trim());
        Assert.AreEqual("Ja", popConfirm.Find(".bit-pcf-obt").TextContent.Trim());
    }
}
