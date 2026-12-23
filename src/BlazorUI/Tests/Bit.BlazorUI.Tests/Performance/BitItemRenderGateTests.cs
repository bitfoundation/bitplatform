using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// An item of a component renders only when something it draws has changed: a render of the parent hands it the parent
/// and the item, references Blazor always takes for changed ones. An item edited in place still shows with the parent's
/// next render.
/// </summary>
[TestClass]
public class BitItemRenderGateTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIServices();
    }

    /// <summary>What a page puts in a slide or a template: something whose renders can be counted.</summary>
    public sealed class Probe : ComponentBase
    {
        [Parameter] public object? Value { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, Value);
    }

    private static Task RenderAlone(IRenderedComponent<IComponent> component)
        => component.InvokeAsync(() => typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(component.Instance, null));

    // ------------------------------------------------------------------ Nav

    private static List<BitNavItem> NavItems(bool expanded = true) =>
        [.. Enumerable.Range(0, 4).Select(i => new BitNavItem
        {
            Text = $"Item {i}",
            Key = $"{i}",
            IsExpanded = expanded,
            ChildItems = [.. Enumerable.Range(0, 3).Select(j => new BitNavItem { Text = $"Child {i}-{j}", Key = $"{i}-{j}" })]
        })];

    private int NavItemRenders(RenderLog log) => log.Of(typeof(_BitNavChild<>));

    [TestMethod]
    public void AParentRenderShouldRenderNoNavItem()
    {
        var items = NavItems();
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items));

        using var log = RenderLog.Start(Renderer, component);
        component.Render(p => p.Add(c => c.Items, items));

        Assert.AreEqual(1, log.Root);
        Assert.AreEqual(0, NavItemRenders(log));
    }

    [TestMethod]
    public void AMovedNavSelectionShouldRenderTheTwoItemsItMovedBetween()
    {
        var items = NavItems();
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items).Add(c => c.Mode, BitNavMode.Manual).Add(c => c.DefaultSelectedItem, items[0].ChildItems[0]));

        using var log = RenderLog.Start(Renderer, component);
        component.InvokeAsync(() => component.Instance.SelectItem(items[2].ChildItems[1]));

        Assert.AreEqual(2, NavItemRenders(log));
        Assert.AreEqual("Child 2-1", component.Find(".bit-nav-sel .bit-nav-itx").TextContent);
    }

    [TestMethod]
    public void AToggledNavItemShouldRenderAloneWithTheChildrenItShows()
    {
        var items = NavItems(expanded: false);
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items));

        using var log = RenderLog.Start(Renderer, component);
        component.InvokeAsync(() => component.Instance.ToggleItem(items[1]));

        Assert.AreEqual(1, NavItemRenders(log));
        Assert.HasCount(3, log.Appeared(typeof(_BitNavChild<>)));
        Assert.HasCount(7, component.FindAll("li"));
    }

    [TestMethod]
    public void ACollapsedBranchShouldFollowTheSelectionItHolds()
    {
        var items = NavItems(expanded: false);
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items).Add(c => c.Mode, BitNavMode.Manual));

        component.InvokeAsync(() => component.Instance.SelectItem(items[1].ChildItems[0]));
        component.InvokeAsync(() => component.Instance.CollapseItem(items[1]));
        Assert.Contains("Item 1", component.Find(".bit-nav-sca").TextContent);

        component.InvokeAsync(() => component.Instance.SelectItem(items[3]));
        Assert.IsEmpty(component.FindAll(".bit-nav-sca"));
    }

    [TestMethod]
    public void ANavItemEditedInPlaceShouldShowWithTheNextRenderWhereverItIs()
    {
        var items = NavItems();
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items));

        items[2].ChildItems[1].Text = "Edited";
        items[3].Badge = "7";
        items[1].ChildItems[2].IsDisabled = true;

        using var log = RenderLog.Start(Renderer, component);
        component.Render(p => p.Add(c => c.Items, items));

        Assert.AreEqual(3, NavItemRenders(log));
        Assert.Contains("Edited", component.Markup);
        Assert.AreEqual("7", component.Find(".bit-nav-bdg").TextContent);
        Assert.HasCount(1, component.FindAll(".bit-nav-dis"));
    }

    // An icon is an object the page may hold on to, and change the glyph of: the item is handed the one it was drawn from.
    [TestMethod]
    public void AnIconEditedInPlaceShouldShowInTheNav()
    {
        var items = NavItems();
        var icon = new BitIconInfo("one");
        var chevron = new BitIconInfo("chevron-one");
        items[1].ChildItems[2].Icon = icon;
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items).Add(c => c.ChevronDownIcon, chevron));

        using (var log = RenderLog.Start(Renderer, component))
        {
            icon.Name = "two";
            component.Render(p => p.Add(c => c.Items, items));

            Assert.AreEqual(1, NavItemRenders(log));
            Assert.HasCount(1, component.FindAll(".bit-nav-iic.two"));
            Assert.IsEmpty(component.FindAll(".one"));
        }

        chevron.Name = "chevron-two";
        component.Render(p => p.Add(c => c.Items, items));
        Assert.HasCount(4, component.FindAll(".chevron-two"));
        Assert.IsEmpty(component.FindAll(".chevron-one"));

        items[1].ChildItems[2].Icon = null;
        component.Render(p => p.Add(c => c.Items, items));
        Assert.IsEmpty(component.FindAll(".bit-nav-iic"));
    }

    [TestMethod]
    public void ChangedChildItemsOfANavItemShouldShow()
    {
        var items = NavItems();
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items));
        string[] Texts() => [.. component.FindAll(".bit-nav-itx").Select(e => e.TextContent)];

        // One more, and one in the place of another: the count alone would not tell the second.
        items[0].ChildItems.Add(new() { Text = "Added" });
        items[1].ChildItems[0] = new() { Text = "Replaced" };
        component.Render(p => p.Add(c => c.Items, items));
        Assert.Contains("Added", Texts());
        Assert.Contains("Replaced", Texts());

        items[2].ChildItems.Reverse();
        component.Render(p => p.Add(c => c.Items, items));
        Assert.IsLessThan(Texts().ToList().IndexOf("Child 2-0"), Texts().ToList().IndexOf("Child 2-2"));
    }

    [TestMethod]
    public void WhatNavItemsDrawOfTheNavShouldRenderThemAll()
    {
        var items = NavItems();
        var classes = new BitNavClassStyles { ItemText = "one" };
        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items).Add(c => c.Classes, classes));

        // The same object with another part in it.
        classes.ItemText = "two";
        component.Render(p => p.Add(c => c.Classes, classes));
        Assert.HasCount(16, component.FindAll(".bit-nav-itx.two"));

        component.Render(p => p.Add(c => c.Disabled, true));
        Assert.HasCount(16, component.FindAll(".bit-nav-dis"));

        component.Render(p => p.Add(c => c.IndentPadding, 99));
        Assert.Contains("99px", component.Markup);
    }

    [TestMethod]
    public void ANavTemplateShouldFollowWhatItReadsOfThePage()
    {
        var items = NavItems();
        var text = "one";
        RenderFragment<BitNavItem> template = item => builder => builder.AddContent(0, text);

        var component = RenderComponent<BitNav<BitNavItem>>(p => p.Add(c => c.Items, items).Add(c => c.ItemTemplate, template));
        text = "two";
        component.Render(p => p.Add(c => c.ItemTemplate, template));
        Assert.DoesNotContain("one", component.Markup);

        // The template of one item, below another one that has none.
        items[1].ChildItems[1].Template = template;
        component.Render(p => p.Add(c => c.ItemTemplate, (RenderFragment<BitNavItem>?)null));
        text = "three";
        component.Render(p => p.Add(c => c.Items, items));
        Assert.Contains("three", component.Markup);
    }

    private static RenderFragment NavOptions(int count) => builder =>
    {
        for (var i = 0; i < count; i++)
        {
            builder.OpenComponent<BitNavOption>(0);
            builder.SetKey(i);
            builder.AddComponentParameter(1, nameof(BitNavOption.Text), $"Option {i}");
            builder.AddComponentParameter(2, nameof(BitNavOption.Url), $"/o{i}");
            builder.CloseComponent();
        }
    };

    [TestMethod]
    public void AParentRenderShouldRenderNoNavOption()
    {
        var options = NavOptions(5);
        var component = RenderComponent<BitNav<BitNavOption>>(p => p.Add(c => c.Options, options).Add(c => c.Mode, BitNavMode.Manual));

        using var log = RenderLog.Start(Renderer, component);
        component.Render(p => p.Add(c => c.Options, options));
        Assert.AreEqual(0, log.Of<BitNavOption>());
        Assert.AreEqual(0, NavItemRenders(log));

        component.Render(p => p.Add(c => c.IconOnly, true));
        Assert.AreEqual(5, NavItemRenders(log));
    }

    [TestMethod]
    public void NavOptionsShouldFollowASelectionMovedFromOutside()
    {
        var component = RenderComponent<BitNav<BitNavOption>>(p => p.Add(c => c.Options, NavOptions(3)).Add(c => c.Mode, BitNavMode.Manual));
        var options = component.FindComponents<BitNavOption>().Select(o => o.Instance).ToList();

        component.Render(p => p.Bind(c => c.SelectedItem, options[1], _ => { }));
        Assert.Contains("Option 1", component.Find(".bit-nav-sel").TextContent);

        component.Render(p => p.Bind(c => c.SelectedItem, null, _ => { }));
        Assert.IsEmpty(component.FindAll(".bit-nav-sel"));
    }

    [TestMethod]
    public void TheSelectedNavOptionGoingShouldHandTheSelectionOn()
    {
        Context.Services.GetRequiredService<NavigationManager>().NavigateTo("/o2");

        var selected = new List<string?>();
        var component = RenderComponent<BitNav<BitNavOption>>(p => p.Add(c => c.Options, NavOptions(3)).Add(c => c.OnSelectItem, item => selected.Add(item?.Text)));
        Assert.Contains("Option 2", component.Find(".bit-nav-sel").TextContent);

        component.Render(p => p.Add(c => c.Options, NavOptions(2)));
        Assert.IsEmpty(component.FindAll(".bit-nav-sel"));
        Assert.IsNull(selected[^1]);
    }

    // ------------------------------------------------------------------ NavBar

    [TestMethod]
    public void ANavigationThatKeepsTheNavBarSelectionShouldRenderNothing()
    {
        var navigation = Context.Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/a");
        List<BitNavBarItem> items = [new() { Text = "A", Url = "/a" }, new() { Text = "B", Url = "/b" }];
        var component = RenderComponent<BitNavBar<BitNavBarItem>>(p => p.Add(c => c.Items, items));

        using var log = RenderLog.Start(Renderer, component);
        navigation.NavigateTo("/a?q=1");
        Assert.AreEqual(0, log.Root);

        navigation.NavigateTo("/b");
        Assert.AreEqual(1, log.Root);
        Assert.Contains("B", component.Find(".bit-nbr-sel").TextContent);
    }

    // ------------------------------------------------------------------ ChoiceGroup

    private static List<BitChoiceGroupItem<string>> Choices() => [.. Enumerable.Range(0, 5).Select(i => new BitChoiceGroupItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

    private static int ChoiceRenders(RenderLog log) => log.Of(typeof(_BitChoiceGroupItem<,>));

    [TestMethod]
    public void AChoiceGroupShouldRenderOnlyTheItemsThatChanged()
    {
        var items = Choices();
        var component = RenderComponent<BitChoiceGroup<BitChoiceGroupItem<string>, string>>(p => p.Add(c => c.Items, items).Add(c => c.DefaultValue, "v1"));

        using (var log = RenderLog.Start(Renderer, component))
        {
            component.Render(p => p.Add(c => c.Items, items));
            Assert.AreEqual(1, log.Root);
            Assert.AreEqual(0, ChoiceRenders(log));
        }

        using (var log = RenderLog.Start(Renderer, component))
        {
            component.FindAll("input")[3].Change("v3");
            Assert.AreEqual(2, ChoiceRenders(log));
            CollectionAssert.AreEqual(new[] { false, false, false, true, false }, component.FindAll("input").Select(e => e.HasAttribute("checked")).ToArray());
        }

        items[2].Text = "Edited";
        using (var log = RenderLog.Start(Renderer, component))
        {
            component.Render(p => p.Add(c => c.Items, items));
            Assert.AreEqual(1, ChoiceRenders(log));
            Assert.Contains("Edited", component.Markup);
        }
    }

    [TestMethod]
    public void WhatChoiceGroupItemsDrawOfTheGroupShouldRenderThemAll()
    {
        var items = Choices();
        var styles = new BitChoiceGroupClassStyles { ItemText = "color:red" };
        var attributes = new Dictionary<string, object> { ["data-x"] = "1" };
        var component = RenderComponent<BitChoiceGroup<BitChoiceGroupItem<string>, string>>(p => p.Add(c => c.Items, items).Add(c => c.Styles, styles).Add(c => c.InputHtmlAttributes, attributes));

        styles.ItemText = "color:blue";
        attributes["data-x"] = "2";
        component.Render(p => p.Add(c => c.Items, items));
        Assert.HasCount(5, component.FindAll("[style='color:blue']"));
        Assert.HasCount(5, component.FindAll("[data-x='2']"));

        component.Render(p => p.Add(c => c.Invalid, true));
        Assert.HasCount(5, component.FindAll("input[aria-invalid=true]"));

        component.Render(p => p.Add(c => c.Disabled, true));
        Assert.HasCount(5, component.FindAll("input[disabled]"));

        var text = "one";
        RenderFragment<BitChoiceGroupItem<string>> template = item => builder => builder.AddContent(0, text);
        component.Render(p => p.Add(c => c.ItemLabelTemplate, template));
        text = "two";
        component.Render(p => p.Add(c => c.ItemLabelTemplate, template));
        Assert.DoesNotContain("one", component.Markup);
        Assert.Contains("two", component.Markup);
    }

    [TestMethod]
    public void TheInputOfAChoiceGroupShouldFollowASelectionTakenBack()
    {
        var items = Choices();
        items[0].IsDisabled = true;
        var component = RenderComponent<BitChoiceGroup<BitChoiceGroupItem<string>, string>>(p => p.Add(c => c.Items, items).Bind(c => c.Value, "v3", _ => { }));
        // Read once: bUnit names the reference of an element only in the markup of the render that made it.
        string?[] references = [.. component.FindAll("input").Select(i => i.GetAttribute("blazor:elementReference"))];

        Assert.AreEqual(references[3], component.Instance.InputElement.Id);

        // Nothing is checked, so the input is the first enabled one, whose own look has not changed.
        component.Render(p => p.Bind(c => c.Value, null, _ => { }));
        Assert.AreEqual(references[1], component.Instance.InputElement.Id);
    }

    // Whatever part of an item is edited in place, its row shows it, and no other row is drawn for it. Set and taken away
    // again: the parts few items have are held apart from the others.
    [TestMethod]
    public void AnyPartOfAChoiceEditedInPlaceShouldRenderItsItemAlone()
    {
        var items = Choices();
        var icon = new BitIconInfo("one");
        items[1].Icon = icon;
        items[1].Description = "Description";
        items[1].ImageSrc = "image.png";
        var component = RenderComponent<BitChoiceGroup<BitChoiceGroupItem<string>, string>>(p => p.Add(c => c.Items, items));

        (Action Edit, string Shown)[] edits =
        [
            (() => items[1].Text = "e-text", "e-text"), (() => items[1].Value = "e-value", "e-value"), (() => items[1].Description = "e-description", "e-description"),
            (() => icon.Name = "e-icon", "e-icon"), (() => items[1].Icon = new("e-icon-2"), "e-icon-2"), (() => items[1].Id = "e-id", "e-id"),
            (() => items[1].Title = "e-title", "e-title"), (() => items[1].Prefix = "e-prefix", "e-prefix"), (() => items[1].Suffix = "e-suffix", "e-suffix"),
            (() => items[1].AriaLabel = "e-label", "e-label"), (() => items[1].Class = "e-class", "e-class"), (() => items[1].Style = "--e:1", "--e:1"),
            (() => items[1].ImageSrc = "e-image", "e-image"), (() => items[1].ImageAlt = "e-alt", "e-alt"), (() => items[1].ImageSize = new BitImageSize(77, 78), "77px"),
            (() => items[1].IsDisabled = true, "disabled"),
        ];

        foreach (var (edit, shown) in edits)
        {
            Assert.DoesNotContain(shown, component.Markup);

            using var log = RenderLog.Start(Renderer, component);
            edit();
            component.Render(p => p.Add(c => c.Items, items));

            Assert.AreEqual(1, ChoiceRenders(log), shown);
            Assert.Contains(shown, component.Markup);
        }

        items[1].Title = items[1].Prefix = items[1].Suffix = items[1].AriaLabel = items[1].Class = items[1].Style = items[1].Id = null;
        items[1].ImageSrc = items[1].ImageAlt = null;
        items[1].ImageSize = null;
        using (var log = RenderLog.Start(Renderer, component))
        {
            component.Render(p => p.Add(c => c.Items, items));
            Assert.AreEqual(1, ChoiceRenders(log));
            component.Render(p => p.Add(c => c.Items, items));
            Assert.AreEqual(1, ChoiceRenders(log));
        }

        foreach (var gone in new[] { "e-title", "e-prefix", "e-suffix", "e-label", "e-class", "--e:1", "e-id", "e-image", "e-alt", "77px" }) Assert.DoesNotContain(gone, component.Markup);
    }

    // An app that makes its items anew for every render hands the group others of the same looks. They are drawn already, and
    // what the user does is answered for the ones there are by then.
    [TestMethod]
    public void OtherChoicesOfTheSameLooksShouldRenderNothingAndHearTheClick()
    {
        BitChoiceGroupItem<string>? clicked = null;
        var component = RenderComponent<BitChoiceGroup<BitChoiceGroupItem<string>, string>>(p => p.Add(c => c.Items, Choices()).Add(c => c.OnClick, item => clicked = item));
        var input = component.Instance.InputElement.Id;

        var others = Choices();
        using (var log = RenderLog.Start(Renderer, component))
        {
            component.Render(p => p.Add(c => c.Items, others));
            Assert.AreEqual(0, ChoiceRenders(log));
        }

        component.FindAll("input")[2].Click();
        Assert.AreSame(others[2], clicked);
        Assert.AreEqual(input, component.Instance.InputElement.Id);
    }

    // ------------------------------------------------------------------ Timeline

    [TestMethod]
    public void AnyPartOfATimelineItemEditedInPlaceShouldRenderItAlone()
    {
        List<BitTimelineItem> items = [.. Enumerable.Range(0, 5).Select(i => new BitTimelineItem { PrimaryText = $"Item {i}" })];
        var icon = new BitIconInfo("one");
        items[1].Icon = icon;
        var component = RenderComponent<BitTimeline<BitTimelineItem>>(p => p.Add(c => c.Items, items));

        (Action Edit, string Shown)[] edits =
        [
            (() => items[1].PrimaryText = "e-primary", "e-primary"), (() => items[1].SecondaryText = "e-secondary", "e-secondary"),
            (() => icon.Name = "e-icon", "e-icon"), (() => items[1].Icon = new("e-icon-2"), "e-icon-2"), (() => items[1].AriaLabel = "e-label", "e-label"),
            (() => items[1].Title = "e-title", "e-title"), (() => items[1].Class = "e-class", "e-class"), (() => items[1].Style = "--e:1", "--e:1"),
            (() => items[1].Color = BitColor.Primary, "bit-tln-ipr"), (() => items[1].Color = BitColor.TertiaryBorder, "bit-tln-itbr"),
            (() => items[1].Size = BitSize.Small, "bit-tln-ism"), (() => items[1].Size = BitSize.Large, "bit-tln-ilg"),
            (() => items[1].Variant = BitVariant.Fill, "bit-tln-ivf"), (() => items[1].Variant = BitVariant.Text, "bit-tln-ivt"),
            (() => items[1].LineStyle = BitLineStyle.Solid, "bit-tln-ils"), (() => items[1].LineStyle = BitLineStyle.Dotted, "bit-tln-ilt"),
            (() => items[1].Reversed = true, "bit-tln-irv"), (() => items[1].IsDisabled = true, "bit-tln-ids"), (() => items[1].HideDot = true, "bit-tln-hdd"),
        ];

        foreach (var (edit, shown) in edits)
        {
            Assert.DoesNotContain(shown, component.Markup);

            using var log = RenderLog.Start(Renderer, component);
            edit();
            component.Render(p => p.Add(c => c.Items, items));

            Assert.AreEqual(1, log.Of(typeof(_BitTimelineItem<>)), shown);
            Assert.Contains(shown, component.Markup);
        }

        items[1].AriaLabel = items[1].Title = items[1].Class = items[1].Style = null;
        items[1].Color = null;
        component.Render(p => p.Add(c => c.Items, items));
        foreach (var gone in new[] { "e-label", "e-title", "e-class", "--e:1", "bit-tln-itbr" }) Assert.DoesNotContain(gone, component.Markup);
    }

    [TestMethod]
    public void OtherTimelineItemsOfTheSameLooksShouldRenderNothingAndHearTheClick()
    {
        static List<BitTimelineItem> Items() => [.. Enumerable.Range(0, 5).Select(i => new BitTimelineItem { PrimaryText = $"Item {i}" })];
        BitTimelineItem? clicked = null;
        var component = RenderComponent<BitTimeline<BitTimelineItem>>(p => p.Add(c => c.Items, Items()).Add(c => c.OnItemClick, item => clicked = item));

        var others = Items();
        using (var log = RenderLog.Start(Renderer, component))
        {
            component.Render(p => p.Add(c => c.Items, others));
            Assert.AreEqual(0, log.Of(typeof(_BitTimelineItem<>)));
        }

        component.FindAll(".bit-tln-btn")[2].Click();
        Assert.AreSame(others[2], clicked);
    }

    [TestMethod]
    public void ATimelineShouldRenderOnlyTheItemsThatChanged()
    {
        List<BitTimelineItem> items = [.. Enumerable.Range(0, 5).Select(i => new BitTimelineItem { PrimaryText = $"Item {i}" })];
        var classes = new BitTimelineClassStyles { Dot = "one" };
        var component = RenderComponent<BitTimeline<BitTimelineItem>>(p => p.Add(c => c.Items, items).Add(c => c.Classes, classes));

        using (var log = RenderLog.Start(Renderer, component))
        {
            component.Render(p => p.Add(c => c.Items, items));
            Assert.AreEqual(0, log.Of(typeof(_BitTimelineItem<>)));

            items[3].PrimaryText = "Edited";
            component.Render(p => p.Add(c => c.Items, items));
            Assert.AreEqual(1, log.Of(typeof(_BitTimelineItem<>)));
            Assert.Contains("Edited", component.Markup);
        }

        classes.Dot = "two";
        component.Render(p => p.Add(c => c.Items, items));
        Assert.HasCount(5, component.FindAll(".bit-tln-dot.two"));

        component.Render(p => p.Add(c => c.OnItemClick, _ => { }));
        Assert.HasCount(5, component.FindAll(".bit-tln-btn"));

        component.Render(p => p.Add(c => c.Disabled, true));
        Assert.HasCount(5, component.FindAll(".bit-tln-btn[aria-disabled=true]"));

        var text = "one";
        RenderFragment<BitTimelineItem> template = item => builder => builder.AddContent(0, text);
        items[1].SecondaryContent = template;
        component.Render(p => p.Add(c => c.Items, items));
        text = "three";
        component.Render(p => p.Add(c => c.Items, items));
        Assert.Contains("three", component.Markup);
    }

    // ------------------------------------------------------------------ Slides

    private RenderFragment Slides<TSlide>(object value) where TSlide : IComponent => builder =>
    {
        for (var i = 0; i < 3; i++)
        {
            builder.OpenComponent<TSlide>(0);
            builder.SetKey(i);
            builder.AddComponentParameter(1, "ChildContent", (RenderFragment)(content =>
            {
                content.OpenComponent<Probe>(0);
                content.AddComponentParameter(1, nameof(Probe.Value), new[] { value });
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }
    };

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task ARenderOfACarouselAloneShouldRenderNoSlide(bool swiper)
    {
        var component = swiper
            ? (IRenderedComponent<IComponent>)RenderComponent<BitSwiper>(p => p.Add(c => c.ChildContent, Slides<BitSwiperItem>("one")))
            : RenderComponent<BitCarousel>(p => p.Add(c => c.ChildContent, Slides<BitCarouselItem>("one")));

        using var log = RenderLog.Start(Renderer, component);

        await RenderAlone(component);
        Assert.AreEqual(1, log.Root);
        Assert.AreEqual(0, log.Of<Probe>());

        if (component is IRenderedComponent<BitSwiper> swiperComponent) swiperComponent.Render(p => p.Add(c => c.ChildContent, Slides<BitSwiperItem>("two")));
        if (component is IRenderedComponent<BitCarousel> carouselComponent) carouselComponent.Render(p => p.Add(c => c.ChildContent, Slides<BitCarouselItem>("two")));
        Assert.AreEqual(3, log.Of<Probe>());
    }
}
