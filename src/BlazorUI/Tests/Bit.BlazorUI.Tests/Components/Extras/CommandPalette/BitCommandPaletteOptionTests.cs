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
/// A <see cref="BitCommandPaletteOption"/> declared in a palette's markup: the command its parameters build, the id it
/// derives, the row it is listed as, what selecting it does, and its registration with the palette as it is added,
/// changed and removed.
/// </summary>
[TestClass]
public class BitCommandPaletteOptionTests : BunitTestContext
{
    private IBitCommandPaletteService _service = default!;
    private BunitJSModuleInterop _jsHandle = default!;
    private TestMisuseLog _log = default!;

    [TestInitialize]
    public void Initialize()
    {
        _log = TestMisuseLog.AddTo(Services);
        Services.AddBitBlazorUIExtrasServices();
        Services.AddBitCommandPaletteInMemoryHistoryStore();
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        _jsHandle = Context.JSInterop.SetupModule(BitCommandPaletteTestJs.Setup, _ => true);
        _jsHandle.Setup<bool>("isMac").SetResult(false);
        _service = Services.GetRequiredService<IBitCommandPaletteService>();
    }

    [TestMethod]
    public async Task An_option_outside_of_a_palette_renders_nothing()
    {
        // There is no palette to list it in: the option, and the options nested in it, render nothing rather than throw,
        // and the option says where it belongs - once, however often it renders.
        var cut = Context.Render<BitCommandPaletteOption>(p => p
            .Add(x => x.Title, "Lonely")
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Nested")));

        Assert.AreEqual(string.Empty, cut.Markup.Trim());
        Assert.IsEmpty(cut.FindComponents<BitCommandPaletteOption>());

        cut.Render(p => p.Add(x => x.Title, "Still lonely"));

        var warning = _log.Warnings.Single(w => w.Contains(nameof(BitCommandPaletteOption), StringComparison.Ordinal));
        StringAssert.Contains(warning, nameof(BitCommandPalette));

        await Context.DisposeComponentsAsync();
    }

    [TestMethod]
    public void An_option_without_a_title_is_not_listed()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Id, "untitled"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Open")));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["open"], Rows(cut).Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public void An_option_is_listed_under_an_id_derived_from_its_title()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "New file…"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Open").Add(x => x.Id, "my-open")));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            Assert.HasCount(2, rows);
            AssertSequence.AreEqual(["new-file", "my-open"], rows.Select(r => r.GetAttribute("data-value")));
            AssertSequence.AreEqual(["New file…", "Open"], rows.Select(r => r.QuerySelector(".bit-cpl-item-label")!.TextContent.Trim()));
        });

        var options = cut.FindComponents<BitCommandPaletteOption>();
        Assert.AreEqual("new-file", options[0].Instance.CommandId);
        Assert.AreEqual("my-open", options[1].Instance.CommandId);
        // Declared in markup, the command belongs to the palette rather than to the service's registry.
        Assert.IsNull(_service.Find("new-file"));
    }

    [TestMethod]
    public void An_option_renders_no_markup_of_its_own()
    {
        var cut = Context.Render<BitCommandPalette>(p => p
            .Add(x => x.Inline, true)
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Alpha")));

        var option = cut.FindComponent<BitCommandPaletteOption>();
        Assert.AreEqual(string.Empty, option.Markup.Trim());
    }

    [TestMethod]
    public void The_row_of_an_option_shows_its_subtitle_badge_and_value()
    {
        var cut = RenderInline(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Theme")
            .Add(x => x.Subtitle, "Appearance")
            .Add(x => x.Badge, "New")
            .Add(x => x.Value, "Dark")));

        cut.WaitForAssertion(() =>
        {
            var row = Rows(cut).Single();
            Assert.AreEqual("Appearance", row.QuerySelector(".bit-cpl-item-subtitle")!.TextContent.Trim());
            Assert.AreEqual("New", row.QuerySelector("[data-bit-cpl=badge]")!.TextContent.Trim());
            Assert.AreEqual("Dark", row.QuerySelector(".bit-cpl-value")!.TextContent.Trim());
        });
    }

    [TestMethod]
    public void A_checked_option_renders_a_switch_instead_of_its_value()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Word wrap").Add(x => x.Checked, true).Add(x => x.Value, "ignored"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Minimap").Add(x => x.Checked, false))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Plain")));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            Assert.AreEqual("true", rows[0].QuerySelector(".bit-cpl-toggle")!.GetAttribute("data-on"));
            Assert.IsNull(rows[0].QuerySelector(".bit-cpl-value"));
            Assert.AreEqual("false", rows[1].QuerySelector(".bit-cpl-toggle")!.GetAttribute("data-on"));
            Assert.IsNull(rows[2].QuerySelector(".bit-cpl-toggle"));
        });
    }

    [TestMethod]
    public void An_option_draws_its_own_icon()
    {
        RenderFragment icon = b =>
        {
            b.OpenElement(0, "svg");
            b.AddAttribute(1, "class", "own-icon");
            b.CloseElement();
        };

        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Home").Add(x => x.IconCss, "bi bi-house"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Drawn").Add(x => x.Icon, icon)));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            var css = rows[0].QuerySelector(".bit-cpl-item-icon i")!;
            Assert.IsTrue(css.ClassList.Contains("bi-house"));
            Assert.IsNotNull(rows[1].QuerySelector(".bit-cpl-item-icon .own-icon"));
        });
    }

    [TestMethod]
    public void The_kind_of_an_option_is_its_own_or_a_page_when_it_holds_options()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Docs").Add(x => x.Kind, BitCommandPaletteCommandKind.Help))
            .AddChildContent<BitCommandPaletteOption>(o => o
                .Add(x => x.Title, "Theme")
                .AddChildContent<BitCommandPaletteOption>(c => c.Add(x => x.Title, "Dark"))));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            Assert.HasCount(2, rows);
            Assert.AreEqual("help", rows[0].GetAttribute("data-kind"));
            Assert.AreEqual("page", rows[1].GetAttribute("data-kind"));
            Assert.IsNotNull(rows[1].QuerySelector(".bit-cpl-chevron"));
            Assert.IsNull(rows[0].QuerySelector(".bit-cpl-chevron"));
        });
    }

    [TestMethod]
    public void A_nested_option_derives_its_id_from_its_parent()
    {
        var cut = RenderInline(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Theme")
            .AddChildContent<BitCommandPaletteOption>(c => c.Add(x => x.Title, "Solarized Dark"))));

        var options = cut.FindComponents<BitCommandPaletteOption>();
        Assert.AreEqual("theme", options[0].Instance.CommandId);
        Assert.AreEqual("theme.solarized-dark", options[1].Instance.CommandId);
    }

    [TestMethod]
    public void A_nested_option_follows_a_change_of_its_parent_id()
    {
        var id = "old";
        RenderFragment options = b =>
        {
            b.OpenComponent<BitCommandPaletteOption>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteOption.Id), id);
            b.AddComponentParameter(2, nameof(BitCommandPaletteOption.Title), "Parent");
            b.AddComponentParameter(3, nameof(BitCommandPaletteOption.ChildContent), (RenderFragment)(c =>
            {
                c.OpenComponent<BitCommandPaletteOption>(0);
                c.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), "Child");
                c.CloseComponent();
            }));
            b.CloseComponent();
        };

        var cut = RenderInline(p => p.Add(x => x.ChildContent, options));
        Assert.AreEqual("old.child", cut.FindComponents<BitCommandPaletteOption>()[1].Instance.CommandId);

        // The child's own parameters do not change, so only its parent can tell it its id did.
        id = "new";
        cut.Render(p => p.Add(x => x.ChildContent, options));

        cut.WaitForAssertion(() =>
        {
            var all = cut.FindComponents<BitCommandPaletteOption>();
            Assert.AreEqual("new", all[0].Instance.CommandId);
            Assert.AreEqual("new.child", all[1].Instance.CommandId);
        });
    }

    [TestMethod]
    public async Task A_nested_page_takes_the_placeholder_and_the_multi_selection_of_its_option()
    {
        IReadOnlyList<BitCommandPaletteCommand>? applied = null;
        var cut = Context.Render<BitCommandPalette>(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Labels")
            .Add(x => x.ChildrenPlaceholder, "Pick labels…")
            .Add(x => x.MultiSelect, true)
            .Add(x => x.OnExecute, (BitCommandPaletteCommandContext ctx) => applied = ctx.SelectedCommands)
            .AddChildContent<BitCommandPaletteOption>(c => c.Add(x => x.Title, "Bug"))));

        await cut.InvokeAsync(() => _service.OpenAsync());
        cut.WaitForAssertion(() => Assert.HasCount(1, Rows(cut)));
        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));

        cut.WaitForAssertion(() =>
        {
            Assert.AreEqual("Pick labels…", cut.Find("[data-bit-cpl=input]").GetAttribute("placeholder"));
            Assert.AreEqual("true", cut.Find("dialog").GetAttribute("data-multiselect"));
        });

        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));
        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", true, false, false, false));

        Assert.IsNotNull(applied);
        AssertSequence.AreEqual(["Bug"], applied!.Select(c => c.Title));
    }

    [TestMethod]
    public void A_disabled_option_is_listed_with_why_it_is_disabled_in_place_of_its_subtitle()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o
                .Add(x => x.Title, "Publish")
                .Add(x => x.Subtitle, "Ship it")
                .Add(x => x.Disabled, true)
                .Add(x => x.DisabledReason, "Nothing to publish"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Delete").Add(x => x.Destructive, true)));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            Assert.AreEqual("true", rows[0].GetAttribute("data-disabled"));
            Assert.AreEqual("true", rows[0].GetAttribute("aria-disabled"));
            Assert.AreEqual("Nothing to publish", rows[0].QuerySelector(".bit-cpl-item-subtitle")!.TextContent.Trim());
            Assert.IsNull(rows[0].GetAttribute("data-destructive"));

            Assert.AreEqual("true", rows[1].GetAttribute("data-destructive"));
            Assert.IsNull(rows[1].GetAttribute("data-disabled"));
        });
    }

    [TestMethod]
    public async Task A_disabled_option_does_not_run()
    {
        var ran = false;
        var cut = RenderInline(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Publish")
            .Add(x => x.Disabled, true)
            .Add(x => x.OnExecute, (BitCommandPaletteCommandContext _) => ran = true)));

        var row = cut.WaitForElement("[data-bit-cpl=item]");
        await cut.InvokeAsync(() => row.Click());

        Assert.IsFalse(ran);
    }

    [TestMethod]
    public void The_shortcut_of_an_option_is_shown_on_its_row()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Save").Add(x => x.Shortcut, "Ctrl+S"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Plain")));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            AssertSequence.AreEqual(["Ctrl", "S"], rows[0].QuerySelectorAll(".bit-cpl-kbd").Select(k => k.TextContent));
            Assert.IsNull(rows[1].QuerySelector("[data-bit-cpl=shortcut]"));
        });
    }

    [TestMethod]
    public void An_option_whose_shortcut_does_not_parse_is_listed_without_one()
    {
        // "Ctrl+A+B" names two keys in one chord: the option is listed as it is, with no shortcut, rather than throw.
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Save").Add(x => x.Shortcut, "Ctrl+A+B"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Plain")));

        cut.WaitForAssertion(() =>
        {
            var rows = Rows(cut);
            Assert.HasCount(2, rows);
            Assert.IsNull(rows[0].QuerySelector("[data-bit-cpl=shortcut]"));
        });
    }

    [TestMethod]
    public async Task An_option_is_found_by_its_keywords()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Preferences").Add(x => x.Keywords, "settings, options config"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Profile")));

        foreach (var keyword in new[] { "settings", "options", "config" })
        {
            await cut.InvokeAsync(() => cut.Instance.SetQueryAsync(keyword));

            cut.WaitForAssertion(() =>
            {
                var rows = Rows(cut);
                Assert.HasCount(1, rows, keyword);
                Assert.AreEqual("preferences", rows[0].GetAttribute("data-value"));
                Assert.AreEqual(keyword, rows[0].QuerySelector(".bit-cpl-keyword-hit")!.TextContent.Trim());
            });
        }
    }

    [TestMethod]
    public async Task An_option_that_always_shows_is_listed_whatever_the_query()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Alpha"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Ask for help").Add(x => x.Id, "help").Add(x => x.AlwaysShow, true)));

        await cut.InvokeAsync(() => cut.Instance.SetQueryAsync("zzzz"));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["help"], Rows(cut).Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public void An_option_of_a_higher_priority_is_listed_first()
    {
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Ordinary"))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Important").Add(x => x.Priority, BitCommandPaletteCommandPriority.High)));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["important", "ordinary"], Rows(cut).Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public async Task The_tags_of_an_option_scope_it_to_a_mode()
    {
        _service.RegisterMode(new BitCommandPaletteCommandMode { Prefix = ">", Name = "Commands", Tags = ["command"] });
        var cut = RenderInline(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Run build").Add(x => x.Tags, ["command"]))
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Readme")));

        await cut.InvokeAsync(() => cut.Instance.SetQueryAsync(">"));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["run-build"], Rows(cut).Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public async Task Selecting_an_option_runs_its_handler_with_its_command_and_closes_the_palette()
    {
        BitCommandPaletteCommandContext? context = null;
        var cut = Context.Render<BitCommandPalette>(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Ping")
            .Add(x => x.Id, "ping")
            .Add(x => x.OnExecute, (BitCommandPaletteCommandContext ctx) => context = ctx)));

        await cut.InvokeAsync(() => _service.OpenAsync());
        cut.WaitForAssertion(() => Assert.HasCount(1, Rows(cut)));
        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));

        Assert.IsNotNull(context);
        Assert.AreEqual("ping", context!.Command.Id);
        Assert.AreEqual("Ping", context.Command.Title);
        Assert.IsFalse(cut.Instance.IsOpen);
    }

    [TestMethod]
    public async Task An_option_that_keeps_the_palette_open_leaves_it_open_after_it_ran()
    {
        var runs = 0;
        var cut = Context.Render<BitCommandPalette>(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Increment")
            .Add(x => x.KeepOpen, true)
            .Add(x => x.OnExecute, (BitCommandPaletteCommandContext _) => runs++)));

        await cut.InvokeAsync(() => _service.OpenAsync());
        cut.WaitForAssertion(() => Assert.HasCount(1, Rows(cut)));
        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));

        Assert.AreEqual(1, runs);
        Assert.IsTrue(cut.Instance.IsOpen);
    }

    [TestMethod]
    public async Task An_option_with_an_href_navigates_to_it()
    {
        var cut = Context.Render<BitCommandPalette>(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Docs")
            .Add(x => x.Href, "/docs/getting-started")));

        await cut.InvokeAsync(() => _service.OpenAsync());
        cut.WaitForAssertion(() => Assert.HasCount(1, Rows(cut)));
        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));

        var navigation = Services.GetRequiredService<NavigationManager>();
        cut.WaitForAssertion(() => StringAssert.EndsWith(navigation.Uri, "/docs/getting-started"));
    }

    [TestMethod]
    public async Task An_option_runs_its_handler_rather_than_navigating_when_it_has_both()
    {
        var ran = false;
        var navigation = Services.GetRequiredService<NavigationManager>();
        var before = navigation.Uri;
        var cut = Context.Render<BitCommandPalette>(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Docs")
            .Add(x => x.Href, "/docs")
            .Add(x => x.OnExecute, (BitCommandPaletteCommandContext _) => ran = true)));

        await cut.InvokeAsync(() => _service.OpenAsync());
        cut.WaitForAssertion(() => Assert.HasCount(1, Rows(cut)));
        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));

        Assert.IsTrue(ran);
        Assert.AreEqual(before, navigation.Uri);
    }

    [TestMethod]
    public async Task An_option_that_asks_for_a_confirmation_runs_on_the_second_enter_only()
    {
        var runs = 0;
        var cut = Context.Render<BitCommandPalette>(p => p.AddChildContent<BitCommandPaletteOption>(o => o
            .Add(x => x.Title, "Reset settings")
            .Add(x => x.ConfirmMessage, "Reset everything?")
            .Add(x => x.OnExecute, (BitCommandPaletteCommandContext _) => runs++)));

        await cut.InvokeAsync(() => _service.OpenAsync());
        cut.WaitForAssertion(() => Assert.HasCount(1, Rows(cut)));

        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));
        Assert.AreEqual(0, runs);
        cut.WaitForAssertion(() =>
        {
            Assert.AreEqual("true", Rows(cut).Single().GetAttribute("data-confirming"));
            // Asking for a confirmation alone does not make the option dangerous.
            Assert.IsNull(Rows(cut).Single().GetAttribute("data-destructive"));
        });

        await cut.InvokeAsync(() => cut.Instance._OnKeyDown("Enter", false, false, false, false));
        Assert.AreEqual(1, runs);
    }

    [TestMethod]
    public async Task The_shortcut_of_an_option_runs_it_while_the_palette_is_closed_unless_it_is_not_global()
    {
        var runs = new List<string>();
        var cut = Context.Render<BitCommandPalette>(p => p
            .AddChildContent<BitCommandPaletteOption>(o => o
                .Add(x => x.Title, "Save")
                .Add(x => x.Shortcut, "Ctrl+Shift+S")
                .Add(x => x.OnExecute, (BitCommandPaletteCommandContext _) => runs.Add("save")))
            .AddChildContent<BitCommandPaletteOption>(o => o
                .Add(x => x.Title, "Print")
                .Add(x => x.Shortcut, "Ctrl+Shift+P")
                .Add(x => x.GlobalShortcut, false)
                .Add(x => x.OnExecute, (BitCommandPaletteCommandContext _) => runs.Add("print"))));

        await cut.InvokeAsync(() => cut.Instance._OnGlobalShortcut(BitCommandPaletteKeyboardShortcut.Parse("Ctrl+Shift+S").Normalized));
        await cut.InvokeAsync(() => cut.Instance._OnGlobalShortcut(BitCommandPaletteKeyboardShortcut.Parse("Ctrl+Shift+P").Normalized));

        AssertSequence.AreEqual(["save"], runs);
        Assert.IsFalse(cut.Instance.IsOpen);
    }

    [TestMethod]
    public async Task The_options_nested_in_an_option_without_a_title_go_with_it_and_come_back_with_its_title()
    {
        var runs = new List<string>();
        var title = "";
        RenderFragment options = b =>
        {
            b.OpenComponent<BitCommandPaletteOption>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteOption.Id), "theme");
            b.AddComponentParameter(2, nameof(BitCommandPaletteOption.Title), title);
            b.AddComponentParameter(3, nameof(BitCommandPaletteOption.ChildContent), (RenderFragment)(c =>
            {
                c.OpenComponent<BitCommandPaletteOption>(0);
                c.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), "Dark");
                c.AddComponentParameter(2, nameof(BitCommandPaletteOption.Shortcut), "Ctrl+Shift+D");
                c.AddComponentParameter(3, nameof(BitCommandPaletteOption.OnExecute), EventCallback.Factory.Create<BitCommandPaletteCommandContext>(this, _ => runs.Add("dark")));
                c.CloseComponent();
            }));
            b.CloseComponent();
        };

        var cut = Context.Render<BitCommandPalette>(p => p.Add(x => x.ChildContent, options));
        var shortcut = BitCommandPaletteKeyboardShortcut.Parse("Ctrl+Shift+D").Normalized;

        // The parent lists nothing, so neither does the option nested in it, and its shortcut runs nothing.
        Assert.HasCount(1, cut.FindComponents<BitCommandPaletteOption>());
        await cut.InvokeAsync(() => cut.Instance._OnGlobalShortcut(shortcut));
        Assert.IsEmpty(runs);

        title = "Theme";
        cut.Render(p => p.Add(x => x.ChildContent, options));

        Assert.HasCount(2, cut.FindComponents<BitCommandPaletteOption>());
        Assert.AreEqual("theme.dark", cut.FindComponents<BitCommandPaletteOption>()[1].Instance.CommandId);
        await cut.InvokeAsync(() => cut.Instance._OnGlobalShortcut(shortcut));
        AssertSequence.AreEqual(["dark"], runs);

        // Taking the title off again takes the nested option, and its shortcut, away with it.
        title = "";
        cut.Render(p => p.Add(x => x.ChildContent, options));

        Assert.HasCount(1, cut.FindComponents<BitCommandPaletteOption>());
        await cut.InvokeAsync(() => cut.Instance._OnGlobalShortcut(shortcut));
        AssertSequence.AreEqual(["dark"], runs);
    }

    [TestMethod]
    public void An_option_whose_parameters_change_is_listed_as_it_now_is()
    {
        var title = "Draft";
        var badge = (string?)null;
        RenderFragment options = b =>
        {
            b.OpenComponent<BitCommandPaletteOption>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteOption.Id), "doc");
            b.AddComponentParameter(2, nameof(BitCommandPaletteOption.Title), title);
            b.AddComponentParameter(3, nameof(BitCommandPaletteOption.Badge), badge);
            b.CloseComponent();
        };

        var cut = RenderInline(p => p.Add(x => x.ChildContent, options));
        cut.WaitForAssertion(() => Assert.AreEqual("Draft", Rows(cut).Single().QuerySelector(".bit-cpl-item-label")!.TextContent.Trim()));

        title = "Published";
        badge = "Live";
        cut.Render(p => p.Add(x => x.ChildContent, options));

        cut.WaitForAssertion(() =>
        {
            var row = Rows(cut).Single();
            Assert.AreEqual("doc", row.GetAttribute("data-value"));
            Assert.AreEqual("Published", row.QuerySelector(".bit-cpl-item-label")!.TextContent.Trim());
            Assert.AreEqual("Live", row.QuerySelector("[data-bit-cpl=badge]")!.TextContent.Trim());
        });
    }

    [TestMethod]
    public void An_option_whose_id_changes_is_listed_under_the_new_id_alone()
    {
        var id = "first";
        RenderFragment options = b =>
        {
            b.OpenComponent<BitCommandPaletteOption>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteOption.Id), id);
            b.AddComponentParameter(2, nameof(BitCommandPaletteOption.Title), "Item");
            b.CloseComponent();
        };

        var cut = RenderInline(p => p.Add(x => x.ChildContent, options));
        cut.WaitForAssertion(() => AssertSequence.AreEqual(["first"], Rows(cut).Select(r => r.GetAttribute("data-value"))));

        id = "second";
        cut.Render(p => p.Add(x => x.ChildContent, options));

        cut.WaitForAssertion(() => AssertSequence.AreEqual(["second"], Rows(cut).Select(r => r.GetAttribute("data-value"))));
        Assert.AreEqual("second", cut.FindComponent<BitCommandPaletteOption>().Instance.CommandId);
    }

    [TestMethod]
    public void An_option_registers_when_it_is_added_and_unregisters_when_it_is_removed()
    {
        var showSecond = false;
        RenderFragment options = b =>
        {
            b.OpenComponent<BitCommandPaletteOption>(0);
            b.AddComponentParameter(1, nameof(BitCommandPaletteOption.Title), "Alpha");
            b.CloseComponent();

            if (showSecond)
            {
                b.OpenComponent<BitCommandPaletteOption>(2);
                b.AddComponentParameter(3, nameof(BitCommandPaletteOption.Title), "Beta");
                b.CloseComponent();
            }
        };

        var cut = RenderInline(p => p.Add(x => x.ChildContent, options));
        cut.WaitForAssertion(() => AssertSequence.AreEqual(["alpha"], Rows(cut).Select(r => r.GetAttribute("data-value"))));

        showSecond = true;
        cut.Render(p => p.Add(x => x.ChildContent, options));
        cut.WaitForAssertion(() => AssertSequence.AreEqual(["alpha", "beta"], Rows(cut).Select(r => r.GetAttribute("data-value"))));

        showSecond = false;
        cut.Render(p => p.Add(x => x.ChildContent, options));
        cut.WaitForAssertion(() => AssertSequence.AreEqual(["alpha"], Rows(cut).Select(r => r.GetAttribute("data-value"))));
    }

    [TestMethod]
    public async Task An_option_belongs_to_its_own_palette_alone()
    {
        var withOption = Context.Render<BitCommandPalette>(p => p
            .Add(x => x.Inline, true)
            .AddChildContent<BitCommandPaletteOption>(o => o.Add(x => x.Title, "Mine")));
        var other = Context.Render<BitCommandPalette>(p => p.Add(x => x.Inline, true));

        await other.InvokeAsync(() => other.Instance.SetQueryAsync(""));

        withOption.WaitForAssertion(() => Assert.HasCount(1, Rows(withOption)));
        Assert.IsEmpty(Rows(other));
    }

    private IRenderedComponent<BitCommandPalette> RenderInline(Action<ComponentParameterCollectionBuilder<BitCommandPalette>> parameters)
        => Context.Render<BitCommandPalette>(p =>
        {
            p.Add(x => x.Inline, true);
            parameters(p);
        });

    private static IReadOnlyList<IElement> Rows(IRenderedComponent<BitCommandPalette> cut) => cut.FindAll("[data-bit-cpl=item]");
}
