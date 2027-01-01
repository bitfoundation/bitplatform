using System.Text.RegularExpressions;
using Bit.BlazorUI.Tests.Trimming.Infrastructure;
using Microsoft.Playwright;

namespace Bit.BlazorUI.Tests.Trimming;

/// <summary>
/// The trimming a Blazor WebAssembly app gets by default: Bit.BlazorUI.Tests.Consumer, published trimmed, its bundles put
/// back together off what ILLink left in the trimmed library assemblies - and, run in every engine, working.
/// </summary>
[TestClass]
public sealed class WebAssemblyTrimmingTests
{
    private const string Core = "Bit.BlazorUI";
    private const string Extras = "Bit.BlazorUI.Extras";
    private const string Chart = "Bit.BlazorUI.Extras.Chart";
    private const string DataGrid = "Bit.BlazorUI.Extras.DataGrid";
    private const string Editors = "Bit.BlazorUI.Extras.Editors";
    private const string FileManager = "Bit.BlazorUI.Extras.FileManager";
    private const string Pdf = "Bit.BlazorUI.Extras.Pdf";
    private const string Scheduling = "Bit.BlazorUI.Extras.Scheduling";
    private const string AI = "Bit.BlazorUI.AI";

    private static PublishResult Published => Publisher.Publish(Publisher.Consumer);

    [TestMethod]
    public void AWebAssemblyAppShouldBeTrimmedByDefault()
    {
        Published.AssertSucceeded();

        // The app renders some two dozen components; the full bundles hold every one of them. (Its AI chat draws a source
        // of a citation with a BitCard, so the card is kept with it.)
        var styles = Published.KeptStyles(Core);
        Assert.IsTrue(styles.Count is > 10 and < 60, $"The trimmed core stylesheet keeps {styles.Count} components: {string.Join(", ", styles)}");
        foreach (var expected in new[] { "BitButton", "BitTextField", "BitDropdown", "BitDatePicker", "BitNav", "BitModal" }) CollectionAssert.Contains(styles, expected);
        foreach (var unexpected in new[] { "BitCarousel", "BitSplitter", "BitScrollablePane", "BitSwiper" }) CollectionAssert.DoesNotContain(styles, unexpected);

        var scripts = Published.KeptScripts(Core);
        foreach (var expected in new[] { "general", "Utils.Keys", "Callouts", "BitTextField", "BitNav" }) CollectionAssert.Contains(scripts, expected);
        foreach (var unexpected in new[] { "BitScrollablePane", "BitSplitter", "BitPullToRefresh" }) CollectionAssert.DoesNotContain(scripts, unexpected);

        CollectionAssert.Contains(Published.KeptStyles(DataGrid), "BitDataGrid");

        // The rich text editor and the Markdown viewer, of the Editors package, and nothing of the Pdf one: the app only
        // cascades the viewer's params (AParamsObjectShouldNotKeepAComponentTheAppNeverRenders).
        CollectionAssert.AreEquivalent(new[] { "BitMarkdownViewer", "BitRichTextEditor" }, Published.KeptStyles(Editors), string.Join(", ", Published.KeptStyles(Editors)));
        CollectionAssert.Contains(Published.KeptScripts(Editors), "BitRichTextEditor");
        CollectionAssert.DoesNotContain(Published.KeptScripts(Editors), "BitBlockEditor");
        CollectionAssert.DoesNotContain(Published.KeptStyles(Pdf), "BitPdfViewer");
        CollectionAssert.DoesNotContain(Published.KeptScripts(Pdf), "BitPdfViewer");

        // The resource timeline, of the Scheduling package, which the app references beside Extras: its stylesheet and
        // scripts are kept of that package's bundles, the calendar it does not render left out.
        CollectionAssert.AreEqual(new[] { "BitResourceTimeline" }, Published.KeptStyles(Scheduling), string.Join(", ", Published.KeptStyles(Scheduling)));
        CollectionAssert.Contains(Published.KeptScripts(Scheduling), "BitResourceTimeline");
        CollectionAssert.DoesNotContain(Published.KeptScripts(Scheduling), "BitFullCalendar");

        // The AI chat, with the transcript, the composer and the messages it draws, and their scripts.
        foreach (var expected in new[] { "BitAiChat", "BitAiMessageList", "BitAiChatMessage", "BitAiPromptInput" }) CollectionAssert.Contains(Published.KeptStyles(AI), expected);
        foreach (var expected in new[] { "BitAiPromptInput", "BitAiMessageList" }) CollectionAssert.Contains(Published.KeptScripts(AI), expected);

        foreach (var package in new[] { Core, Extras, Chart, DataGrid, Editors, FileManager, Pdf, Scheduling, AI })
        {
            Published.AssertScriptsAreThePiecesInOrder(package);
            Published.AssertStylesAreThePiecesInOrder(package);
        }

        // The app references Bit.BlazorUI.Icons for BitIconName and links none of its stylesheets: none of the six, nor the
        // font any of them loads, is published, the compressed copies included.
        var icons = Published.GetAssetPath("Bit.BlazorUI.Icons", "");
        var iconFiles = Directory.Exists(icons) ? Directory.EnumerateFiles(icons, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(icons, f)).ToList() : [];
        Assert.AreEqual(0, iconFiles.Count, $"The app links no icon stylesheet, and the publish serves {string.Join(", ", iconFiles)}");
        Assert.AreEqual(6, Regex.Count(Published.Output, @"Bit\.BlazorUI: Bit\.BlazorUI\.Icons/styles/bit\.blazorui\.icons(\.\w+)?\.css -> left out with fonts/"),
                        "The publish does not say it left out each of the six icon stylesheets with its font.");
    }

    [TestMethod]
    public void AParamsTypeShouldBeKeptOnlyWhereTheAppCreatesOne()
    {
        Published.AssertSucceeded();

        // The app cascades a BitButtonParams to its buttons: everything BitParams reads of it by reflection is kept.
        var created = Published.ReadTrimmedAssembly(Core).FindType("Bit.BlazorUI.BitButtonParams");
        Assert.IsNotNull(created, "BitButtonParams, which the app creates, was trimmed away.");
        CollectionAssert.AreEquivalent(PublishResult.ReadUntrimmedAssembly(Core).FindType("Bit.BlazorUI.BitButtonParams")!.Properties, created.Properties,
                                       "BitButtonParams, which the app creates, lost properties BitParams reads by reflection.");

        // It renders a text field and a data grid but creates neither's params: nothing of those is left but the
        // UpdateParameters their components call, emptied - no property, no field, no closure of the lambdas it held.
        foreach (var (package, type) in new[] { (Core, "Bit.BlazorUI.BitTextFieldParams"), (Core, "Bit.BlazorUI.BitDropdownParams"), (DataGrid, "Bit.BlazorUI.BitDataGridParams") })
        {
            var members = Published.ReadTrimmedAssembly(package).FindType(type);
            Assert.IsNotNull(members, $"{type} is gone altogether: does the app still render its component?");

            var kept = members.Properties.Concat(members.Fields).Concat(members.NestedTypes).ToList();
            Assert.AreEqual(0, kept.Count, $"{type}, which the app never creates, keeps {string.Join(", ", kept)}.");
        }

        // A dropdown calls the BitDropdownParams of every type argument to make the one of its own, which must not keep
        // the latter's constructor, and the parameters that one keeps, in an app that creates neither.
        CollectionAssert.DoesNotContain(Published.ReadTrimmedAssembly(Core).FindType("Bit.BlazorUI.BitDropdownParams`2")!.Methods, ".ctor",
                                        "BitDropdownParams<TItem, TValue>, which the app never creates, keeps its constructor.");
    }

    [TestMethod]
    public void AParamsObjectShouldNotKeepAComponentTheAppNeverRenders()
    {
        Published.AssertSucceeded();

        // The app cascades the params of four components it renders none of, as a design system setting the defaults of
        // many does. Each params object keeps what BitParams reads of it, and neither its component nor its assets.
        foreach (var (package, component) in new[] { (Core, "BitSwiper"), (Core, "BitSplitter"), (Core, "BitImageViewer"), (Pdf, "BitPdfViewer") })
        {
            var trimmed = Published.ReadTrimmedAssembly(package);

            var parameters = trimmed.FindType($"Bit.BlazorUI.{component}Params");
            Assert.IsNotNull(parameters, $"{component}Params, which the app creates, was trimmed away.");
            CollectionAssert.AreEquivalent(PublishResult.ReadUntrimmedAssembly(package).FindType($"Bit.BlazorUI.{component}Params")!.Properties, parameters.Properties,
                                           $"{component}Params, which the app creates, lost properties BitParams reads by reflection.");
            CollectionAssert.DoesNotContain(parameters.Methods, "UpdateParameters", $"{component}Params keeps the UpdateParameters only its component calls.");

            // The type of a template handed the component (BitPdfViewerParams.ToolbarStartTemplate) names it, which leaves
            // a class of that name nothing can create behind; any other component is gone altogether.
            var kept = trimmed.FindType($"Bit.BlazorUI.{component}");
            if (component == "BitPdfViewer") CollectionAssert.DoesNotContain(kept?.Methods ?? [], ".ctor", $"{component}, which the app never renders, can still be created.");
            else Assert.IsNull(kept, $"{component}, which the app never renders, is kept by its params object.");

            CollectionAssert.DoesNotContain(Published.KeptStyles(package), component);
            CollectionAssert.DoesNotContain(Published.KeptScripts(package), component);
        }
    }

    [TestMethod]
    public void ADeferredParamsObjectShouldReadItsNameOffItsTypeInATrimmedApp()
    {
        Published.AssertSucceeded();

        // The app lists its toggle's params in a BitDeferredParams<BitToggleParams>, which reads the name off the type's
        // ParamName rather than make the object as the BitParams renders: the constant is kept for the type argument.
        var toggleParams = Published.ReadTrimmedAssembly(Core).FindType("Bit.BlazorUI.BitToggleParams");
        Assert.IsNotNull(toggleParams, "BitToggleParams, which the app creates in a BitDeferredParams, was trimmed away.");
        CollectionAssert.Contains(toggleParams.Fields, "ParamName",
                                  "BitToggleParams lost the ParamName a BitDeferredParams<BitToggleParams> reads its name off, so it is made as the BitParams renders.");
        CollectionAssert.AreEquivalent(PublishResult.ReadUntrimmedAssembly(Core).FindType("Bit.BlazorUI.BitToggleParams")!.Properties, toggleParams.Properties,
                                       "BitToggleParams, which the app creates in a BitDeferredParams, lost properties BitParams reads by reflection.");
    }

    [TestMethod]
    [DynamicData(nameof(BrowserSession.Engines), typeof(BrowserSession))]
    public async Task ATrimmedAppShouldRunWithEveryComponentStyledAndNoScriptMissing(string engine)
    {
        await using var session = await BrowserSession.OpenAsync(engine);
        Published.AssertSucceeded();

        await using var server = await AppServer.StartStaticAsync(Published.WebRoot);
        var page = session.Page;

        await page.GotoAsync(server.Url);
        await page.WaitForSelectorAsync(".bit-btn", new() { Timeout = 90_000 });

        // What was trimmed away is gone from the page, and what the app uses is there.
        Assert.IsTrue(await page.EvaluateAsync<bool>("() => typeof BitBlazorUI.Callouts.toggle === 'function' && typeof BitBlazorUI.Utils.claimEscape === 'function'"));
        Assert.IsTrue(await page.EvaluateAsync<bool>("() => typeof BitBlazorUI.ScrollablePane === 'undefined' && typeof BitBlazorUI.Splitter === 'undefined'"));

        // The variant the app cascades to its buttons through BitParams reaches its Open button: the params type it creates
        // kept everything BitParams reads of it by reflection.
        await session.WaitForAsync("() => [...document.querySelectorAll('.bit-btn')].some(b => b.textContent.trim() === 'Open' && b.classList.contains('bit-btn-otl'))",
                                   "The Outline variant the app cascades through BitParams did not reach its Open button");

        // So does the class of the toggle's params object, which a BitDeferredParams<BitToggleParams> makes once it asks.
        await session.WaitForAsync("() => !!document.querySelector('.bit-tgl.deferred-toggle')",
                                   "The class the app's BitDeferredParams makes for its toggle did not reach it");

        await session.AssertEveryComponentIsStyledAsync(Published, Core, Extras, Chart, DataGrid, Editors, FileManager, Pdf, Scheduling, AI);

        // The components whose scripts the trimming had to keep for them, each doing what it relies on its scripts for.
        // A callout - the script with the most moving parts of all - opens and closes on Escape, from each kind of field.
        await session.OpenAndEscapeCalloutAsync(page.Locator(".bit-drp").First, "BitDropdown");
        await session.OpenAndEscapeCalloutAsync(page.Locator(".bit-dtp input").First, "BitDatePicker");
        await session.OpenAndEscapeCalloutAsync(page.Locator(".bit-mnb button").First, "BitMenuButton");

        // A tag typed into the tags input and committed with Enter (BitTagsInput.ts).
        await page.Locator(".bit-tgi input").First.FillAsync("alpha");
        await page.Locator(".bit-tgi input").First.PressAsync("Enter");
        await session.WaitForAsync("() => document.querySelectorAll('.bit-tgi-tag').length === 1", "BitTagsInput did not add the tag typed into it");

        // Text typed into the rich text editor's surface (BitRichTextEditor.ts, of the Editors package).
        await page.Locator(".bit-rte-edt").First.ClickAsync();
        await page.Keyboard.TypeAsync("hello");
        await session.WaitForAsync("() => document.querySelector('.bit-rte-edt').textContent.includes('hello')", "BitRichTextEditor did not take the text typed into it");

        // The theme switcher flips the document's theme (BitTheme.ts) and back. From the keyboard: the app's nav panel,
        // fixed to the side of the page, lies over the controls further down it.
        await PressAsync(page.Locator(".bit-ths-lgt").First);
        await session.WaitForAsync("() => document.documentElement.getAttribute('bit-theme') === 'dark'", "BitThemeSwitcher did not turn the page dark");
        await PressAsync(page.Locator(".bit-ths-drk").First);
        await session.WaitForAsync("() => document.documentElement.getAttribute('bit-theme') === 'light'", "BitThemeSwitcher did not turn the page light again");

        // A modal opened by a button, and closed on Escape by the surfaces' script.
        await PressAsync(page.GetByRole(AriaRole.Button, new() { Name = "Open", Exact = true }).First);
        await session.WaitForAsync("() => !!document.querySelector('.bit-mdl')", "BitModal did not open");
        await page.Keyboard.PressAsync("Escape");
        await session.WaitForAsync("() => !document.querySelector('.bit-mdl')", "Escape did not close the BitModal");

        // The data grid's rows, read through the names of the app's own record.
        await session.WaitForAsync("() => document.querySelector('.bit-dtg')?.textContent.includes('Ada')", "BitDataGrid rendered no rows");

        // The resource timeline (its scripts, of the Scheduling package) selects the app's shift from the keyboard - down to the row
        // of its bar, Enter on it - and hands the selection back as the app's own instances, which it counts. Only once
        // its data has loaded: the rows of its ResourceTemplate are there (the engine reported them with the data) and
        // its root is no longer busy (the component has taken in the bars it resolves the selection to).
        await session.WaitForAsync("() => { const root = document.querySelector('.bit-rtm'); " +
                                   "return !!root && root.getAttribute('aria-busy') !== 'true' && " +
                                   "[...root.querySelectorAll('.bit-rtm-rrw')].some(r => r.textContent.includes('Ada')); }",
                                   "BitResourceTimeline did not load the app's rows and bars");

        var timeline = page.Locator(".bit-rtm-vpt").First;
        await timeline.FocusAsync();
        await timeline.PressAsync("ArrowDown");
        await timeline.PressAsync("ArrowDown");
        await timeline.PressAsync("Enter");
        await session.WaitForAsync("() => document.getElementById('timeline-selection')?.textContent.trim() === '1 selected'",
                                   "BitResourceTimeline did not select the shift, or did not hand the selection back");

        // The AI chat answers a prompt sent from its composer.
        await session.AssertAiChatAnswersAsync();

        session.AssertNoErrors($"The trimmed app in {engine}");
    }

    private static async Task PressAsync(ILocator button)
    {
        await button.FocusAsync();
        await button.PressAsync("Enter");
    }
}
