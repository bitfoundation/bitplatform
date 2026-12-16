using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CommandPalette;

/// <summary>
/// A <see cref="BitCommandPaletteGroup"/> declared in a palette's markup: the heading, the priority and the tags it hands
/// the <see cref="BitCommandPaletteOption"/>s inside it, and the markup it renders of its own, which is none.
/// </summary>
[TestClass]
public class BitCommandPaletteGroupTests : BunitTestContext
{
    private IBitCommandPaletteService _service = default!;

    [TestInitialize]
    public void Initialize()
    {
        Services.AddBitBlazorUIExtrasServices();
        Services.AddBitCommandPaletteInMemoryHistoryStore();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var handle = Context.JSInterop.SetupModule(BitCommandPaletteTestJs.Setup, _ => true);
        handle.Setup<bool>("isMac").SetResult(false);
        _service = Services.GetRequiredService<IBitCommandPaletteService>();
    }

    [TestMethod]
    public void A_group_lists_its_options_under_its_heading()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Navigation")
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Home"))
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Settings")))
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Theme")
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Dark"))));

        cut.WaitForAssertion(() =>
        {
            var groups = cut.FindAll("[data-bit-cpl=group]");
            Assert.HasCount(2, groups);

            Assert.AreEqual("Navigation", Heading(groups[0]));
            AssertSequence.AreEqual(["Home", "Settings"], Titles(groups[0]));

            Assert.AreEqual("Theme", Heading(groups[1]));
            AssertSequence.AreEqual(["Dark"], Titles(groups[1]));
        });
    }

    [TestMethod]
    public void A_group_prefixes_the_ids_its_options_derive_with_its_heading()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Open Files")
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Read me"))
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "License").Add(x => x.Id, "license"))));

        cut.WaitForAssertion(() =>
            AssertSequence.AreEqual(["open-files.read-me", "license"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public void Two_groups_keep_apart_the_options_of_the_same_title()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Recent")
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Report")))
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Shared")
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Report"))));

        cut.WaitForAssertion(() =>
            AssertSequence.AreEqual(["recent.report", "shared.report"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public void A_group_hands_its_priority_to_the_options_that_set_none_of_their_own()
    {
        // The group's Low ranks the first option below the second, whose own Normal is kept: had the group's priority
        // reached neither or both, the two would keep the order they are declared in.
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Tools")
                .Add(x => x.Priority, BitCommandPaletteCommandPriority.Low)
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Inherits"))
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Own").Add(x => x.Priority, BitCommandPaletteCommandPriority.Normal))));

        cut.WaitForAssertion(() =>
            AssertSequence.AreEqual(["tools.own", "tools.inherits"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public void A_group_without_a_priority_leaves_its_options_in_the_order_they_are_declared()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Tools")
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "First"))
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Second"))));

        cut.WaitForAssertion(() =>
            AssertSequence.AreEqual(["tools.first", "tools.second"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public async Task A_group_adds_its_tags_to_the_tags_of_its_options()
    {
        _service.RegisterMode(new BitCommandPaletteCommandMode { Prefix = ">", Name = "Commands", Tags = ["command"] });
        _service.RegisterMode(new BitCommandPaletteCommandMode { Prefix = "#", Name = "Admin", Tags = ["admin"] });

        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g
                .Add(x => x.Heading, "Build")
                .Add(x => x.Tags, ["command"])
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Run"))
                .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Deploy").Add(x => x.Tags, ["admin"])))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Readme")));

        await cut.InvokeAsync(() => cut.Instance.SetQueryAsync(">"));
        cut.WaitForAssertion(() =>
            AssertSequence.AreEqual(["build.run", "build.deploy"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));

        await cut.InvokeAsync(() => cut.Instance.SetQueryAsync("#"));
        cut.WaitForAssertion(() =>
            AssertSequence.AreEqual(["build.deploy"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public void A_group_renders_no_markup_of_its_own()
    {
        var cut = RenderInline(p => p.AddChildContent<BitCommandPaletteGroup>(g => g
            .Add(x => x.Heading, "Empty")
            .AddChildContent("<span class=\"inside\">content</span>")));

        var group = cut.FindComponent<BitCommandPaletteGroup>();
        Assert.AreEqual("<span class=\"inside\">content</span>", group.Markup.Trim());
    }

    [TestMethod]
    public void A_group_with_no_options_adds_no_heading()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteGroup>(g => g.Add(x => x.Heading, "Nothing here"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Alone")));

        cut.WaitForAssertion(() =>
        {
            Assert.HasCount(1, cut.FindAll("[data-bit-cpl=item]"));
            Assert.IsFalse(cut.FindAll("[data-bit-cpl=group-heading]").Any(h => h.TextContent.Contains("Nothing here")));
        });
    }

    [TestMethod]
    public void The_options_of_a_group_unregister_with_it()
    {
        var showGroup = true;
        RenderFragment content = b =>
        {
            b.OpenComponent<BitCommandPaletteOption>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), "Outside");
            b.CloseComponent();

            if (showGroup)
            {
                b.OpenComponent<BitCommandPaletteGroup>(2);
                b.AddComponentParameter(3, nameof(BitCommandPaletteGroup.Heading), "Grouped");
                b.AddComponentParameter(4, nameof(BitCommandPaletteGroup.ChildContent), (RenderFragment)(c =>
                {
                    c.OpenComponent<BitCommandPaletteOption>(0);
                    c.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), "Inside");
                    c.CloseComponent();
                }));
                b.CloseComponent();
            }
        };

        var cut = RenderInline(p => p.Add(x => x.ChildContent, content));
        cut.WaitForAssertion(() => Assert.HasCount(2, cut.FindAll("[data-bit-cpl=item]")));

        showGroup = false;
        cut.Render(p => p.Add(x => x.ChildContent, content));

        cut.WaitForAssertion(() =>
        {
            AssertSequence.AreEqual(["outside"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value")));
            Assert.IsFalse(cut.FindAll("[data-bit-cpl=group-heading]").Any(h => h.TextContent.Contains("Grouped")));
        });
    }

    [TestMethod]
    public void The_options_of_a_group_follow_a_change_of_its_heading()
    {
        var heading = "Before";
        var cut = RenderInline(p => p.Add(x => x.ChildContent, GroupOf(() => heading, () => null, () => null, "Inside")));
        cut.WaitForAssertion(() => AssertSequence.AreEqual(["before.inside"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));

        // The option's own parameters do not change, so only the group can tell it its heading did.
        heading = "After";
        cut.Render(p => p.Add(x => x.ChildContent, GroupOf(() => heading, () => null, () => null, "Inside")));

        cut.WaitForAssertion(() =>
        {
            AssertSequence.AreEqual(["after.inside"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value")));
            Assert.AreEqual("After", Heading(cut.Find("[data-bit-cpl=group]")));
        });
    }

    [TestMethod]
    public void The_options_of_a_group_follow_a_change_of_its_priority()
    {
        // The group's Low ranks the option that inherits it below the one keeping its own Normal.
        int? priority = null;
        RenderFragment content = b =>
        {
            b.OpenComponent<BitCommandPaletteGroup>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteGroup.Heading), "Tools");
            b.AddComponentParameter(2, nameof(BitCommandPaletteGroup.Priority), priority);
            b.AddComponentParameter(3, nameof(BitCommandPaletteGroup.ChildContent), (RenderFragment)(c =>
            {
                c.OpenComponent<BitCommandPaletteOption>(0);
                c.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), "Inherits");
                c.CloseComponent();
                c.OpenComponent<BitCommandPaletteOption>(2);
                c.AddComponentParameter(3, nameof(BitCommandPaletteOption.Title), "Own");
                c.AddComponentParameter(4, nameof(BitCommandPaletteOption.Priority), BitCommandPaletteCommandPriority.Normal);
                c.CloseComponent();
            }));
            b.CloseComponent();
        };

        var cut = RenderInline(p => p.Add(x => x.ChildContent, content));
        cut.WaitForAssertion(() => AssertSequence.AreEqual(["tools.inherits", "tools.own"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));

        priority = BitCommandPaletteCommandPriority.Low;
        cut.Render(p => p.Add(x => x.ChildContent, content));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["tools.own", "tools.inherits"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public async Task The_options_of_a_group_follow_a_change_of_its_tags()
    {
        _service.RegisterMode(new BitCommandPaletteCommandMode { Prefix = ">", Name = "Commands", Tags = ["command"] });

        string[]? tags = null;
        var cut = RenderInline(p => p.Add(x => x.ChildContent, GroupOf(() => "Build", () => null, () => tags, "Run")));

        await cut.InvokeAsync(() => cut.Instance.SetQueryAsync(">"));
        cut.WaitForAssertion(() => Assert.IsEmpty(cut.FindAll("[data-bit-cpl=item]")));

        tags = ["command"];
        cut.Render(p => p.Add(x => x.ChildContent, GroupOf(() => "Build", () => null, () => tags, "Run")));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["build.run"], cut.FindAll("[data-bit-cpl=item]").Select(r => r.GetAttribute("data-value"))));
    }

    // A group whose own parameters are read when it renders, around one option whose parameters never change.
    private static RenderFragment GroupOf(Func<string> heading, Func<int?> priority, Func<string[]?> tags, string title) => b =>
    {
        b.OpenComponent<BitCommandPaletteGroup>(0);
        b.AddComponentParameter(1, nameof(BitCommandPaletteGroup.Heading), heading());
        b.AddComponentParameter(2, nameof(BitCommandPaletteGroup.Priority), priority());
        b.AddComponentParameter(3, nameof(BitCommandPaletteGroup.Tags), tags());
        b.AddComponentParameter(4, nameof(BitCommandPaletteGroup.ChildContent), (RenderFragment)(c =>
        {
            c.OpenComponent<BitCommandPaletteOption>(0);
            c.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), title);
            c.CloseComponent();
        }));
        b.CloseComponent();
    };

    private IRenderedComponent<BitCommandPalette> RenderInline(Action<ComponentParameterCollectionBuilder<BitCommandPalette>> parameters)
        => Context.Render<BitCommandPalette>(p =>
        {
            p.Add(x => x.Inline, true);
            parameters(p);
        });

    private static string Heading(IElement group) => group.QuerySelector("[data-bit-cpl=group-heading]")!.TextContent.Trim();

    private static IEnumerable<string> Titles(IElement group)
        => group.QuerySelectorAll("[data-bit-cpl=item] .bit-cpl-item-label").Select(t => t.TextContent.Trim());
}
