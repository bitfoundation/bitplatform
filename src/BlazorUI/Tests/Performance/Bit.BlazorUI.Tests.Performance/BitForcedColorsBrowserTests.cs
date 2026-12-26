using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

namespace Bit.BlazorUI.Tests.Performance;

/// <summary>
/// Browser regression tests for the labels of filled and selected parts under forced colors (Windows contrast themes).
/// The forced palette fills the primary role with LinkText under a Canvas label, two system colors the mode keeps, and
/// Chromium draws a Canvas backplate behind every line of text whose element does not opt out of the mode - so a label
/// left on the role's on-color is Canvas on Canvas there, while Firefox, which draws no backplate, reads it against the
/// fill. Every line of text on the page is therefore read against both: the Canvas behind it unless it opts out, and
/// the nearest opaque background that is actually painted. Each component is a ?part= of its own, read at rest and with
/// every control of it hovered and pressed in turn.
///
/// Run them with BROWSER=firefox and BROWSER=webkit as well. WebKit implements no forced-colors mode - Safari never matches
/// the query, and the emulation only flips the media query there, without the palette or the backplate - so there it checks
/// that the pairs the forced-colors blocks paint are legible on their own.
/// </summary>
[TestClass]
[TestCategory("Browser")]
[RequiresBrowser] // opt-in: RUN_BROWSER_TESTS=1 dotnet test --filter FullyQualifiedName~BitForcedColorsBrowserTests
public class BitForcedColorsBrowserTests : PerformanceTestBase
{
    private const string PageUrl = "/regression/forced-colors";

    // Under WCAG's 3:1 for large text and UI components: a pair below it is one the backplate or the fill hides.
    private const double MinimumContrast = 3;

    // Every control a pointer can be on, of the part and of its popups. The cap keeps a grid of days or a toolbar from
    // turning one part into hundreds of reads. It is counted for each component of the part (and each of its popups) on
    // its own, so a long one leaves none of the others out, and it is past the last button of a calendar.
    private const string PointerTargets = "button, a[href], label, [role=button], [role=tab], [role=option], [role=menuitem], [role=radio], [role=checkbox], [role=switch], .bit-ico-int, .bit-bdg-clk, .bit-tgi-tag, .bit-spl-cbt";
    private const int MaxPointerTargets = 60;

    private static readonly string[] Parts =
    [
        "button", "actionbutton", "menubutton", "menubutton-open", "buttongroup", "togglebutton",
        "calendar", "checkbox", "choicegroup", "circulartimepicker", "circulartimepicker-minutes", "datepicker", "daterangepicker", "dropdown", "dropdown-open",
        "fileinput", "fileupload", "listbox", "numberfield", "rating", "searchbox", "slider", "tagsinput", "textfield", "timepicker", "toggle",
        "header", "footer",
        "carousel", "swiper", "timeline",
        "breadcrumb", "breadcrumb-open", "dropmenu", "dropmenu-open", "nav", "navbar", "pagination", "pivot", "pivot-outline",
        "badge", "message", "persona", "persona-presence", "snackbar", "tag",
        "progress",
        "card", "dialog", "dialog-background", "dialog-ok-off", "dialog-busy", "splitter", "tooltip",
        "icon", "text",
        "datagrid", "themeswitcher", "fullcalendar", "markdowneditor", "richtexteditor", "pdfviewer",
        "aicitationmarker", "aiconversationlist", "aipromptinput", "aitoolapproval",
        "aithinkingindicator", "aicontextmeter", "aiagentstatusbadge", "aicodeblockview",
    ];

    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitComponents_UnderForcedColors_KeepEveryLabelReadableAtRest(string scheme)
    {
        var failures = new List<string>();

        foreach (var part in Parts)
        {
            if (await TryOpen(part, scheme, failures) is false) continue;

            failures.AddRange((await ReadUnreadableText()).Select(f => $"[{part}] {f}"));
        }

        AssertReadable(failures, $"at rest, {scheme} contrast theme");
    }

    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitComponents_UnderForcedColors_KeepEveryLabelReadableUnderThePointer(string scheme)
    {
        var failures = new List<string>();

        foreach (var part in Parts)
        {
            if (await TryOpen(part, scheme, failures) is false) continue;

            await ReadUnderThePointer(part, scheme, failures);
        }

        AssertReadable(failures, $"under the pointer, {scheme} contrast theme");
    }

    // A Transparent Fill header gets its solid fill back when transparency is reduced, in a rule that follows the
    // forced-colors one; only Chromium can emulate the preference.
    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitHeader_UnderForcedColorsAndReducedTransparency_KeepsItsLabelReadable(string scheme)
    {
        if (Page.Context.Browser?.BrowserType.Name != "chromium") Assert.Inconclusive("Only Chromium emulates prefers-reduced-transparency.");

        var session = await Page.Context.NewCDPSessionAsync(Page);
        await session.SendAsync("Emulation.setEmulatedMedia", new Dictionary<string, object>
        {
            ["features"] = new object[]
            {
                new Dictionary<string, string> { ["name"] = "forced-colors", ["value"] = "active" },
                new Dictionary<string, string> { ["name"] = "prefers-color-scheme", ["value"] = scheme },
                new Dictionary<string, string> { ["name"] = "prefers-reduced-transparency", ["value"] = "reduce" },
            }
        });

        await Page.GotoAsync($"{BaseUrl}{PageUrl}?part=header");
        await WaitForStatus("Ready");
        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => matchMedia('(prefers-reduced-transparency: reduce)').matches"), "The browser does not emulate reduced transparency.");

        AssertReadable([.. await ReadUnreadableText()], $"with reduced transparency, {scheme} contrast theme");
    }

    // A focus ring drawn by the keyboard is a state of its own (:focus-visible), which neither the pointer nor a scripted
    // focus brings up, so the first button is reached with Tab.
    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitButton_UnderForcedColors_KeepsItsLabelReadableUnderKeyboardFocus(string scheme)
    {
        await Open("button", scheme);

        var button = Page.Locator("#case .bit-btn").First;
        await Page.Keyboard.PressAsync("Tab");

        Assert.IsTrue(await button.EvaluateAsync<bool>("e => e === document.activeElement"), "Tab did not reach the first button.");
        Assert.IsTrue(await button.EvaluateAsync<bool>("e => e.matches(':focus-visible')"), "The first button is focused but not :focus-visible.");

        AssertReadable([.. await ReadUnreadableText()], $"under keyboard focus, {scheme} contrast theme");
    }

    // Every item reserves the bar of the selection with a transparent border, which the mode forces to a system color on
    // every row; only the selected item and a collapsed branch holding it may show it, and the bar keeps one width on
    // every item, never under the thick stroke - it is the one mark of the selection left - whatever the public width says.
    [TestMethod]
    [DataRow("dark", null)]
    [DataRow("light", null)]
    [DataRow("dark", "0")]
    [DataRow("dark", "0px")]
    [DataRow("dark", "6px")]
    public async Task BitNav_UnderForcedColors_DrawsTheBarOfTheSelectedItemAlone(string scheme, string? indicatorWidth)
    {
        await Open("nav", scheme);

        if (indicatorWidth is not null)
        {
            await Page.EvaluateAsync("w => document.documentElement.style.setProperty('--bit-Nav-indicator-width', w)", indicatorWidth);
        }

        var palette = await ReadPalette();
        var items = await ReadEdges("#case .bit-nav-ict", ".bit-nav-sel, .bit-nav-sca");
        var thick = await Page.EvaluateAsync<double>("""
            () => {
                const probe = document.createElement('div');
                probe.style.cssText = 'border-left: var(--bit-shp-brd-width-thick) solid;';
                document.body.append(probe);
                const width = parseFloat(getComputedStyle(probe).borderLeftWidth);
                probe.remove();
                return width;
            }
            """);

        Assert.IsTrue(items.Count(i => i.Selected) >= 4, "The page holds no selected item or collapsed branch holding one.");
        Assert.IsTrue(items.Any(i => i.Selected is false), "The page holds no item that is not selected.");

        var failures = new List<string>();
        var widths = items.Select(i => i.InlineStart.Width).Distinct().ToArray();
        if (widths.Length != 1) failures.Add($"The bars differ in width, so the content moves with the selection: {string.Join(", ", widths)}.");
        if (widths.Min() < Math.Max(thick, indicatorWidth == "6px" ? 6 : 0)) failures.Add($"The bar is {widths.Min()}px wide, under the {thick}px of the thick stroke or the width asked for.");

        foreach (var item in items)
        {
            if (item.Selected)
            {
                if (item.InlineStart.Color != palette.Highlight || item.InlineStart.Color == item.Behind) failures.Add($"The bar of the selected {item.Name} is {item.InlineStart.Color} on {item.Behind}, not the system Highlight.");
            }
            else if (item.InlineStart.Color != (palette.Forcing ? item.Behind : palette.Canvas))
            {
                failures.Add($"The {item.Name} that is not selected draws its bar, {item.InlineStart.Color} on {item.Behind}.");
            }
        }

        Assert.AreEqual(0, failures.Count, string.Join("\n", failures));
    }

    // The context meter paints its track in the secondary border color, which the forced palette maps to CanvasText, a
    // system color the mode keeps: the whole of its thin track was the color of text beside the Highlight fill, under
    // 1.5:1 in either theme. A meter's fill is what it is read by, so it has to stand off the track by the 3:1 of
    // WCAG 1.4.11 for the parts of a graphic.
    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitAiContextMeter_UnderForcedColors_KeepsItsFillApartFromItsTrack(string scheme)
    {
        await Open("aicontextmeter", scheme);

        var palette = await ReadPalette();
        var pairs = await Page.EvaluateAsync<string[]>("""
            () => {
                const luminance = color => {
                    const [r, g, b] = color.match(/[\d.]+/g).slice(0, 3).map(Number)
                        .map(c => (c /= 255) <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
                    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
                };
                const contrast = (a, b) => {
                    const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
                    return (hi + 0.05) / (lo + 0.05);
                };
                return [...document.querySelectorAll('#case .bit-aictm-mtr')].map(meter => {
                    const track = getComputedStyle(meter.querySelector('.bit-prb-trc')).backgroundColor;
                    const fill = getComputedStyle(meter.querySelector('.bit-prb-bar')).backgroundColor;
                    return `${contrast(track, fill).toFixed(2)}|${fill} on ${track}`;
                });
            }
            """);

        Assert.AreEqual(5, pairs.Length, "The page holds the five meters of the part.");

        // Highlight on Canvas is the pair the contrast theme promises for a selected glyph, whatever the engine's emulated
        // palette makes of it (Firefox's is 2.94:1).
        var failures = pairs.Select(p => p.Split('|'))
                            .Where(p => palette.Forcing is false || p[1] != $"{palette.Highlight} on {palette.Canvas}")
                            .Where(p => double.Parse(p[0], System.Globalization.CultureInfo.InvariantCulture) < MinimumContrast)
                            .Select(p => $"A meter's fill is {p[1]}, {p[0]}:1.")
                            .ToArray();

        Assert.AreEqual(0, failures.Length, string.Join("\n", failures));
    }

    // A disabled mark keeps no Highlight: the color of a live selection would leave it looking live, and a disabled box
    // without a label would have nothing else to say it is not.
    [TestMethod]
    [DataRow("checkbox", "#case .bit-chb.bit-dis", 3, "dark")]
    [DataRow("checkbox", "#case .bit-chb.bit-dis", 3, "light")]
    [DataRow("dropdown-open", ".bit-drp-iwr.bit-drp-chd.bit-drp-ids", 1, "dark")]
    [DataRow("dropdown-open", ".bit-drp-iwr.bit-drp-chd.bit-drp-ids", 1, "light")]
    [DataRow("listbox", "#case .bit-lbx-sel.bit-lbx-ids", 5, "dark")]
    [DataRow("listbox", "#case .bit-lbx-sel.bit-lbx-ids", 5, "light")]
    public async Task BitInputs_UnderForcedColors_LeaveNoHighlightInADisabledSelection(string part, string selector, int count, string scheme)
    {
        await Open(part, scheme);

        var palette = await ReadPalette();
        Assert.AreEqual(count, await Page.Locator(selector).CountAsync(), "The part does not hold the disabled selections it is read for.");

        var highlighted = await Page.EvaluateAsync<string[]>("""
            ([selector, highlight]) => [...document.querySelectorAll(selector)].flatMap(root => [root, ...root.querySelectorAll('*')]).flatMap(e =>
                [null, '::before', '::after'].flatMap(pseudo => {
                    const style = getComputedStyle(e, pseudo);
                    if (pseudo && (style.content === 'none' || style.content === 'normal')) return [];
                    return ['color', 'backgroundColor', 'borderTopColor'].filter(p => style[p] === highlight).map(p => `${e.tagName.toLowerCase()}.${[...e.classList].join('.')}${pseudo ?? ''}: ${p}`);
                }))
            """, new[] { selector, palette.Highlight });

        Assert.AreEqual(0, highlighted.Length, $"Highlight in a disabled selection:\n{string.Join("\n", highlighted)}");
    }

    // The dot of a presence is told apart by the mark in it, its glyph or the bar of Dnd, which is a pseudo-element with no
    // text to read: it is painted in the color of the dot.
    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitPersona_UnderForcedColors_KeepsTheMarkOfAPresenceApartFromItsDot(string scheme)
    {
        await Open("persona-presence", scheme);

        var dots = await Page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('#case .bit-prs-pre')].map(dot => {
                const luminance = color => {
                    const [r, g, b] = color.match(/[\d.]+/g).slice(0, 3).map(Number).map(c => color.startsWith('color(') ? c * 255 : c)
                        .map(c => (c /= 255) <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4);
                    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
                };
                const style = getComputedStyle(dot);
                const [hi, lo] = [luminance(style.color), luminance(style.backgroundColor)].sort((x, y) => y - x);
                return `${((hi + 0.05) / (lo + 0.05)).toFixed(2)}|${[...dot.classList].join('.')}: ${style.color} on ${style.backgroundColor}`;
            })
            """);

        Assert.AreEqual(9, dots.Length, "The page does not hold a dot for every presence and one for the bar of Dnd.");

        var failures = dots.Select(d => d.Split('|'))
                           .Where(d => double.Parse(d[0], System.Globalization.CultureInfo.InvariantCulture) < MinimumContrast)
                           .Select(d => $"{d[1]}, {d[0]}:1.")
                           .ToArray();

        Assert.AreEqual(0, failures.Length, string.Join("\n", failures));
    }

    // The rows of the overflow menu reserve a border's room, which the mode would draw around each of them.
    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitBreadcrumb_UnderForcedColors_DrawsNoFrameAroundTheOverflowRows(string scheme)
    {
        await Open("breadcrumb-open", scheme);

        var palette = await ReadPalette();
        var rows = await ReadEdges(".bit-brc-ofi, .bit-brc-ofn", null);

        Assert.IsTrue(rows.Length >= 2, "The overflow menu holds no rows.");

        var failures = rows.SelectMany(row => row.Sides)
                           .Where(side => side.Edge.Color != (palette.Forcing ? side.Row.Behind : palette.Canvas))
                           .Select(side => $"The {side.Name} edge of {side.Row.Name} is drawn, {side.Edge.Color} on {side.Row.Behind}.")
                           .ToArray();

        Assert.AreEqual(0, failures.Length, string.Join("\n", failures));
    }

    // Every Outline tab reserves the frame of the selection; the mode would box every tab alike and close the selected one
    // off from the panel. The tabs that are not selected hide every edge, the selected one is framed in CanvasText, open on
    // the panel's side and accented in Highlight (GrayText disabled), and the rule is laid over the tabs, the selected one
    // over the rule, so it runs on under every tab.
    [TestMethod]
    [DataRow("dark")]
    [DataRow("light")]
    public async Task BitPivot_UnderForcedColors_FramesTheSelectedOutlineTabAlone(string scheme)
    {
        await Open("pivot-outline", scheme);

        var palette = await ReadPalette();
        var tabs = await ReadEdges("#case .bit-pvt-oln > .bit-pvt-hwr > .bit-pvt-hct > .bit-pvti", ".bit-pvti-sel");
        var layers = await Page.EvaluateAsync<string[]>("""
            () => [...document.querySelectorAll('#case .bit-pvt-oln')].map(p =>
                getComputedStyle(p.querySelector(':scope > .bit-pvt-hwr'), '::before').zIndex + '/' + getComputedStyle(p.querySelector('.bit-pvti-sel')).zIndex)
            """);

        Assert.AreEqual(5, layers.Length, "The page holds no Outline pivot for every placement and a disabled one.");
        Assert.AreEqual(5, tabs.Count(t => t.Selected), "Not every Outline pivot holds a selected tab.");

        var failures = layers.Where(l => l != "1/2").Select(l => $"The rule and the selected tab are not stacked rule over tabs, selected tab over rule: {l}.").ToList();

        foreach (var tab in tabs)
        {
            var (far, near) = tab.Placement switch
            {
                "bit-pvt-btm" => ("bottom", "top"),
                "bit-pvt-sta" => ("left", "right"),
                "bit-pvt-end" => ("right", "left"),
                _ => ("top", "bottom"),
            };

            foreach (var side in tab.Sides)
            {
                var expected = tab.Selected is false ? (palette.Forcing ? tab.Behind : palette.Canvas)
                             : side.Name == near ? (palette.Forcing ? tab.Own : palette.Canvas)
                             : side.Name == far ? (tab.Disabled ? palette.GrayText : palette.Highlight)
                             : palette.CanvasText;

                if (side.Edge.Color != expected) failures.Add($"[{tab.Placement}] The {side.Name} edge of {tab.Name} is {side.Edge.Color} on {tab.Behind}, not {expected}.");
            }
        }

        Assert.AreEqual(0, failures.Count, string.Join("\n", failures));
    }

    private sealed record Edge(string Color, double Width);

    private sealed record EdgedPart(string Name, bool Selected, bool Disabled, string Placement, string Own, string Behind, Edge Top, Edge Right, Edge Bottom, Edge Left, Edge InlineStart)
    {
        public IEnumerable<(string Name, Edge Edge, EdgedPart Row)> Sides => [("top", Top, this), ("right", Right, this), ("bottom", Bottom, this), ("left", Left, this)];
    }

    private sealed record Palette(bool Forcing, string Canvas, string CanvasText, string Highlight, string GrayText);

    // Playwright builds a returned object through a parameterless constructor, which a positional record has none of.
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    // The system colors as this engine computes them, and whether it repaints the page from them at all: WebKit only
    // matches the query, so there the forced-colors blocks are checked for the colors they declare rather than against
    // backgrounds the engine never forces to Canvas.
    private async Task<Palette> ReadPalette()
    {
        return JsonSerializer.Deserialize<Palette>(await Page.EvaluateAsync<string>("""
            () => {
                const resolve = color => {
                    const probe = document.createElement('div');
                    probe.style.cssText = `color: ${color}; forced-color-adjust: none;`;
                    document.body.append(probe);
                    const value = getComputedStyle(probe).color;
                    probe.remove();
                    return value;
                };
                return JSON.stringify({
                    forcing: CSS.supports('forced-color-adjust', 'none'),
                    canvas: resolve('Canvas'),
                    canvasText: resolve('CanvasText'),
                    highlight: resolve('Highlight'),
                    grayText: resolve('GrayText'),
                });
            }
            """), Json)!;
    }

    // The border edges of every element the selector finds, with the background it paints and the nearest opaque one
    // behind its border - its own, or an ancestor's - which an edge meant to vanish has to match.
    private async Task<EdgedPart[]> ReadEdges(string selector, string? selected)
    {
        return JsonSerializer.Deserialize<EdgedPart[]>(await Page.EvaluateAsync<string>("""
            ([selector, selected]) => {
                const channels = value => (value.match(/[\d.]+/g) || []).map(Number);
                const opaque = color => { const alpha = channels(color)[3]; return alpha === undefined || alpha > 0.5; };
                const behind = element => {
                    for (let e = element; e; e = e.parentElement) {
                        const color = getComputedStyle(e).backgroundColor;
                        if (opaque(color)) return color;
                    }
                    // Nothing paints one: what shows is the canvas itself.
                    const probe = document.createElement('div');
                    probe.style.cssText = 'color: Canvas; forced-color-adjust: none;';
                    document.body.append(probe);
                    const canvas = getComputedStyle(probe).color;
                    probe.remove();
                    return canvas;
                };
                const edge = (style, side) => ({ color: style[`border${side}Color`], width: parseFloat(style[`border${side}Width`]) });
                return JSON.stringify([...document.querySelectorAll(selector)].map(e => {
                    const style = getComputedStyle(e);
                    const root = e.closest('.bit-pvt, .bit-nav, .bit-brc, .bit-brc-cal');
                    return {
                        name: `${e.tagName.toLowerCase()}.${[...e.classList].join('.')} "${e.textContent.trim().slice(0, 12)}"`,
                        selected: !!selected && e.matches(selected),
                        disabled: !!e.closest('.bit-dis'),
                        placement: [...(root?.classList ?? [])].find(c => /^bit-pvt-(top|btm|sta|end)$/.test(c)) ?? '',
                        own: style.backgroundColor,
                        behind: behind(e),
                        top: edge(style, 'Top'),
                        right: edge(style, 'Right'),
                        bottom: edge(style, 'Bottom'),
                        left: edge(style, 'Left'),
                        inlineStart: edge(style, 'InlineStart'),
                    };
                }));
            }
            """, new[] { selector, selected }), Json)!;
    }

    private static readonly string PointerTargetsSelector = $"body :is({PointerTargets}):not(#test-controls *)";

    // Hovers and presses every target of the open part in turn. A press can change the part even though it never becomes a
    // click - a dial takes the number on the pointer down and turns to its minutes, a popup closes for a press outside of
    // it - and the targets are found by their place in it, so the part is opened again before the next one.
    private async Task ReadUnderThePointer(string part, string scheme, List<string> failures)
    {
        var targets = Page.Locator(PointerTargetsSelector);
        var opened = await ReadPointerTargets();

        foreach (var i in opened.Indexes)
        {
            string? name = null;
            string[] unreadable = [];

            for (var attempt = 0; attempt < 2; attempt++)
            {
                if ((await ReadPointerTargets()).Shown != opened.Shown && await TryOpen(part, scheme, failures) is false) return;

                name = await Hover(targets.Nth(i));
                unreadable = name is null ? [] : await ReadUnreadableText();

                // What the last press changed can arrive from the server as late as this, under the pointer: it is read
                // once more, on the part opened again. A hover that changes the part itself (a card it opens) does so
                // both times, and the second reading stands.
                if ((await ReadPointerTargets()).Shown == opened.Shown) break;
            }

            if (name is null) continue;

            failures.AddRange(unreadable.Select(f => $"[{part}] hovering #{i} ({name}): {f}"));

            // The press is released away from the control, so it never becomes a click: a click would toggle a
            // button, move a pagination or open a file chooser, and leave the rest of the part in another state.
            await Page.Mouse.DownAsync();
            failures.AddRange((await ReadUnreadableText()).Select(f => $"[{part}] pressing #{i} ({name}): {f}"));
            await Page.Mouse.MoveAsync(1, 1);
            await Page.Mouse.UpAsync();
        }
    }

    // The name of the target once the pointer is on it. A part that lets the pointer through to its container
    // (pointer-events: none) is never in the state, and one a moving part (a dial's numbers) hides again before the pointer
    // gets there is not either.
    private static async Task<string?> Hover(ILocator target)
    {
        try
        {
            if (await target.IsVisibleAsync() is false) return null;

            await target.HoverAsync(new() { Force = true, Timeout = 2000 });
            return await target.EvaluateAsync<string?>("e => e.matches(':hover') ? e.tagName.toLowerCase() + '.' + [...e.classList].join('.') : null", null, new() { Timeout = 2000 });
        }
        catch (Exception exception) when (exception is TimeoutException or PlaywrightException)
        {
            return null;
        }
    }

    private sealed record Targets(int Shown, int[] Indexes);

    // How many of the targets are shown, and which of them the pointer visits: the first ones of every component, which is
    // a child of the part or a popup of its own in the body.
    private async Task<Targets> ReadPointerTargets()
    {
        return JsonSerializer.Deserialize<Targets>(await Page.EvaluateAsync<string>("""
            ([selector, max]) => {
                const taken = new Map();
                const shown = [...document.querySelectorAll(selector)].map((element, index) => ({ element, index })).filter(t => t.element.checkVisibility());
                const indexes = shown.filter(({ element }) => {
                    const component = element.closest('#case > *') ?? element.closest('body > *');
                    taken.set(component, (taken.get(component) ?? 0) + 1);
                    return taken.get(component) <= max;
                }).map(t => t.index);
                return JSON.stringify({ shown: shown.length, indexes });
            }
            """, new object[] { PointerTargetsSelector, MaxPointerTargets }), Json)!;
    }

    // A part that cannot be brought up is a failure of its own, reported with the others rather than ending the run.
    private async Task<bool> TryOpen(string part, string scheme, List<string> failures)
    {
        try
        {
            await Open(part, scheme);
            return true;
        }
        catch (Exception exception) when (exception is TimeoutException or PlaywrightException)
        {
            failures.Add($"[{part}] could not be opened: {exception.Message.Split('\n')[0]}");
            return false;
        }
    }

    private async Task Open(string part, string scheme)
    {
        await Page.EmulateMediaAsync(new() { ForcedColors = ForcedColors.Active, ColorScheme = scheme == "dark" ? ColorScheme.Dark : ColorScheme.Light });
        await Page.GotoAsync($"{BaseUrl}{PageUrl}?part={part}");
        await WaitForStatus("Ready");

        Assert.IsTrue(await Page.EvaluateAsync<bool>("() => matchMedia('(forced-colors: active)').matches"), "The browser does not emulate forced colors.");

        // A state's colors arrive through a short transition, and until it ends a part still reports the colors it left.
        await Page.AddStyleTagAsync(new() { Content = "*, *::before, *::after { transition: none !important; animation-duration: 0s !important; }" });

        switch (part)
        {
            case "dialog-busy":
                // Pressed, the Ok button waits on a callback that never ends, held shut through aria-disabled alone.
                await Page.Locator(".bit-dlg-okb").ClickAsync();
                await Page.WaitForSelectorAsync(".bit-dlg-okb[aria-busy='true']");
                break;

            // A popup that never opened would leave nothing of it to read.
            case "menubutton-open":
                await Page.WaitForSelectorAsync(".bit-mnb-cal [role='menuitem']");
                break;

            case "dropdown-open":
                await Page.WaitForSelectorAsync(".bit-drp-cal .bit-drp-iwr");
                break;

            case "dropmenu-open":
                await Page.WaitForSelectorAsync(".bit-drm-cal");
                break;

            case "circulartimepicker-minutes":
                var minutes = Page.Locator("#case .bit-ctp-hmc button:nth-of-type(2)");
                Assert.AreEqual(2, await minutes.CountAsync(), "The part holds no two pickers to turn to their minutes.");
                for (var i = 0; i < 2; i++) await minutes.Nth(i).ClickAsync();
                await Page.WaitForFunctionAsync("() => !document.querySelector('#case .bit-ctp-inn')");
                break;

            case "nav":
                // The third nav holds its selection in the group, which collapses into a branch drawn as the selected item.
                await Page.Locator("#case .bit-nav").Nth(2).Locator("button.bit-nav-ict").ClickAsync();
                await Page.WaitForSelectorAsync("#case .bit-nav-sca");
                break;

            case "aipromptinput":
                await Page.Locator("#case textarea").FillAsync("/");
                await Page.WaitForSelectorAsync("#case .bit-aipri-mit");
                break;

            case "breadcrumb-open":
                await Page.Locator(".bit-brc-obt").ClickAsync();
                await Page.WaitForSelectorAsync(".bit-brc-ofi");
                break;

            case "header":
                // The skip link is only drawn while it has the focus.
                await Page.Locator(".bit-hdr-skp").First.FocusAsync();
                break;
        }

        // A click above leaves the pointer where the next part may render a control, which would then be read hovered.
        await Page.Mouse.MoveAsync(1, 1);

        // The parts open in a popup, and the snack bar's items, settle a frame after the render that shows them.
        await Page.WaitForTimeoutAsync(150);
    }

    private static void AssertReadable(List<string> unreadable, string when)
    {
        Assert.AreEqual(0, unreadable.Count, $"Unreadable text {when}:\n{string.Join("\n", unreadable)}");
    }

    /// <summary>
    /// Every visible line of text on the page outside the test's own controls - a text node, the value or the placeholder of
    /// a field, or the glyph of a pseudo-element - whose color, as dimmed as it is drawn, does not contrast with what is
    /// behind it: the Canvas backplate unless it opts out of forced colors, and the backgrounds it sits on. A page with no
    /// line to read is reported too, since it would otherwise pass for one that reads well.
    /// </summary>
    private async Task<string[]> ReadUnreadableText()
    {
        return await Page.EvaluateAsync<string[]>($$"""
            () => {
                const minimum = {{MinimumContrast}};
                const resolve = color => {
                    const probe = document.createElement('div');
                    probe.style.cssText = `color: ${color}; forced-color-adjust: none;`;
                    document.body.append(probe);
                    const value = getComputedStyle(probe).color;
                    probe.remove();
                    return value;
                };
                // rgb()/rgba() report 0-255 channels; WebKit reports some system colors as color(srgb r g b) in 0-1.
                const channels = value => {
                    const numbers = (value.match(/[\d.]+/g) || []).map(Number);
                    return value.startsWith('color(') ? numbers.map((n, i) => i < 3 ? n * 255 : n) : numbers;
                };
                const luminance = value => {
                    const [r, g, b] = channels(value).map(c => { c /= 255; return c <= 0.03928 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4; });
                    return 0.2126 * r + 0.7152 * g + 0.0722 * b;
                };
                const contrast = (a, b) => {
                    const [x, y] = [luminance(a), luminance(b)].sort((m, n) => n - m);
                    return (x + 0.05) / (y + 0.05);
                };
                const rgba = value => { const [r, g, b, a = 1] = channels(value); return [r, g, b, a]; };
                const text = ([r, g, b]) => `rgb(${Math.round(r)}, ${Math.round(g)}, ${Math.round(b)})`;
                const over = (top, bottom) => {
                    const alpha = top[3] + bottom[3] * (1 - top[3]);
                    if (alpha === 0) return [0, 0, 0, 0];
                    return [0, 1, 2].map(i => (top[i] * top[3] + bottom[i] * bottom[3] * (1 - top[3])) / alpha).concat(alpha);
                };
                const canvas = rgba(resolve('Canvas'));
                // An engine that implements forced colors (Chromium, Firefox) repaints the page from the system palette;
                // WebKit only matches the media query, so the page keeps the theme's own colors there and no backplate
                // is drawn - the blocks are checked for the pairs they paint, and a disabled part keeps the theme's own
                // dimmed colors, which WCAG 1.4.3 exempts.
                const forcing = CSS.supports('forced-color-adjust', 'none');
                // The selection pairs are the contrast theme's own: the user picks them together, so whatever the
                // engine's built-in palette makes of them (Firefox's emulation pairs white, and its white Canvas, with
                // a mid blue), they are the pairs that theme promises for selected text and for a selected glyph. A pair
                // that is dimmed is no longer one of them.
                const promised = [
                    [text(rgba(resolve('HighlightText'))), text(rgba(resolve('Highlight')))],
                    [text(rgba(resolve('Highlight'))), text(canvas)],
                ];
                // The color of a line and the one behind it as they reach the screen: each of the elements it sits in lays
                // its background under both and then dims both by its opacity.
                const paint = (color, styles, backplate) => {
                    let behind = backplate ? canvas : [0, 0, 0, 0];
                    let line = over(rgba(color), behind);
                    for (const style of styles) {
                        const background = rgba(style.backgroundColor);
                        [line, behind] = [line, behind].map(c => over(c, background)).map(([r, g, b, a]) => [r, g, b, a * +style.opacity]);
                    }
                    return [over(line, canvas), over(behind, canvas)];
                };
                // A zero-width space draws nothing: it is the empty line of text that gives a part a baseline (a checkbox's
                // box), and \s does not cover it.
                const drawn = value => /[^\s\u200b]/.test(value);
                // The alternative text of a content ("*" / "required") is announced, never drawn.
                const glyph = style => {
                    if (style.content === 'none' || style.content === 'normal' || style.display === 'none') return false;
                    if (style.visibility !== 'visible' || +style.opacity === 0) return false;
                    const [content] = style.content.match(/^(?:"(?:\\.|[^"\\])*"|[^"\/])*/);
                    return drawn(content.replaceAll('"', ''));
                };
                const ancestors = element => { const chain = []; for (let e = element; e; e = e.parentElement) chain.push(e); return chain; };
                const visible = (element, style) => {
                    // An element that generates no box of its own (display: contents) draws its text in its ancestor's.
                    const box = ancestors(element).find(e => getComputedStyle(e).display !== 'contents');
                    const rect = box.getBoundingClientRect();
                    return rect.width > 1 && rect.height > 1 && style.visibility === 'visible' && box.checkVisibility({ checkOpacity: true });
                };
                const fields = 'input:not([type=hidden], [type=checkbox], [type=radio], [type=range], [type=color], [type=file], [type=image]), textarea, select';
                // What an element draws itself, each with the style that colors it: the text in it, or the value or the
                // placeholder of a field, which are no text nodes, and the glyphs of its pseudo-elements.
                const linesOf = (element, style) => {
                    const lines = [];
                    if (element.matches(fields)) {
                        const value = element.matches('select') ? element.selectedOptions[0]?.text : element.value;
                        if (drawn(value ?? '')) lines.push(['', value, style]);
                        else if (drawn(element.placeholder ?? '')) lines.push(['::placeholder', element.placeholder, getComputedStyle(element, '::placeholder')]);
                    } else if ([...element.childNodes].some(n => n.nodeType === Node.TEXT_NODE && drawn(n.textContent))) {
                        lines.push(['', element.textContent, style]);
                    }
                    for (const pseudo of ['::before', '::after']) {
                        const pseudoStyle = getComputedStyle(element, pseudo);
                        if (glyph(pseudoStyle)) lines.push([pseudo, element.textContent, pseudoStyle]);
                    }
                    return lines;
                };
                const controls = document.getElementById('test-controls');

                let read = 0;
                const found = [];
                for (const element of document.body.querySelectorAll('*')) {
                    if (controls?.contains(element)) continue;
                    if (element.closest('script, style, noscript, template')) continue;

                    const style = getComputedStyle(element);
                    const lines = linesOf(element, style);
                    if (lines.length === 0 || !visible(element, style)) continue;

                    read += lines.length;
                    if (!forcing && element.closest('.bit-dis, :disabled, [aria-disabled="true"]')) continue;

                    const styles = ancestors(element).map(e => getComputedStyle(e));
                    for (const [pseudo, content, own] of lines) {
                        const adjust = own.forcedColorAdjust;
                        for (const backplate of !forcing || adjust === 'none' ? [false] : [true, false]) {
                            const [line, behind] = paint(own.color, pseudo ? [own, ...styles] : styles, backplate);
                            if (promised.some(([a, b]) => text(line) === a && text(behind) === b)) continue;

                            const ratio = contrast(text(line), text(behind));
                            if (ratio < minimum) {
                                found.push(`${element.tagName.toLowerCase()}.${[...element.classList].join('.')}${pseudo} "${content.trim().slice(0, 20)}": ${text(line)} on ${text(behind)} (${ratio.toFixed(2)}:1, forced-color-adjust: ${adjust})`);
                                break;
                            }
                        }
                    }
                }
                if (read === 0) found.push('no line of text is on the page, so nothing was read');
                return found;
            }
            """);
    }
}
