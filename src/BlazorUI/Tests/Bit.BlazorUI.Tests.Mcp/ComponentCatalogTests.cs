using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bit.BlazorUI.Tests.Mcp.Infrastructure;

namespace Bit.BlazorUI.Tests.Mcp;

/// <summary>
/// The catalog and the per-component answers behind it, checked against each other.
/// <para>
/// Everything here is derived - the nav decides which components exist, the assemblies decide what
/// they are, the demo pages carry the tables - so the failure worth catching is a link in that
/// chain that quietly broke: a component the nav lists whose demo page was renamed, a parameter
/// table that stopped being reachable, an answer that names a follow-up call nothing answers.
/// One walk of the whole catalog catches all three.
/// </para>
/// </summary>
[TestClass]
public class ComponentCatalogTests : McpTestBase
{
    private async Task<string> CatalogAsync() => await OncePerFixtureAsync(() => CallAsync("GetBitBlazorUIComponent"));

    /// <summary>Every component named in the catalog table, in nav order.</summary>
    private async Task<string[]> NamesAsync()
    {
        var catalog = await CatalogAsync();

        return [.. catalog.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Where(line => line.StartsWith("| `Bit", StringComparison.Ordinal))
            .Select(line => line.Split('|')[1].Trim().Trim('`'))
            // The catalog prints a generic component with its type parameters; the tools resolve it
            // by name.
            .Select(name => name.Contains('<', StringComparison.Ordinal) ? name[..name.IndexOf('<', StringComparison.Ordinal)] : name)];
    }

    [TestMethod]
    public async Task Catalog_lists_every_category_with_its_package()
    {
        var catalog = await CatalogAsync();
        var names = await NamesAsync();

        using var scope = Assert.Scope();

        Assert.IsGreaterThan(90, names.Length, "The catalog lost components.");
        Assert.AreEqual(names.Length, names.Distinct(StringComparer.Ordinal).Count(), "The catalog lists a component twice.");

        foreach (var category in new[] { "Buttons", "Inputs", "Layouts", "Lists", "Navs", "Notifications", "Progress", "Surfaces", "Utilities", "Extras", "AI", "Legacy" })
        {
            StringAssert.Contains(catalog, $"## {category}", $"The catalog has no {category} section.");
        }

        // The package is the fact about a component that its own signature does not carry, and the
        // one whose absence produces a build error nobody can explain.
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras.Chart");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras.DataGrid");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras.Editors");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras.FileManager");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras.Pdf");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Extras.Scheduling");
        StringAssert.Contains(catalog, "Bit.BlazorUI.AI");
        StringAssert.Contains(catalog, "Bit.BlazorUI.Legacy");

        // The shared parameters are documented once and pointed at, rather than repeated on each of
        // the hundred-odd rows above.
        StringAssert.Contains(catalog, "BitComponentBase");
    }

    /// <summary>The full answer for every component the catalog names, fetched once for the fixture.</summary>
    private async Task<Dictionary<string, string>> AnswersAsync()
    {
        var names = await NamesAsync();

        return await OncePerFixtureAsync(async () =>
        {
            var results = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var name in names) results[name] = await CallAsync("GetBitBlazorUIComponent", new { name });

            return results;
        });
    }

    [TestMethod]
    public async Task Every_component_in_the_catalog_answers_with_a_table_and_examples()
    {
        var answers = await AnswersAsync();

        using var scope = Assert.Scope();

        foreach (var (name, answer) in answers)
        {
            StringAssert.StartsWith(answer, $"# {name}", $"{name} did not resolve to its own answer.");

            // A component with no table at all means its demo page could not be read AND its type
            // could not be reflected - the two independent sources both failing, which is the
            // regression this walk exists to catch.
            Assert.IsTrue(answer.Contains("## Parameters", StringComparison.Ordinal) || answer.Contains("## Members", StringComparison.Ordinal),
                $"{name} has neither a parameter table nor a member table.");

            Assert.Contains("## Worked examples", answer, $"{name} lists no worked examples.");
        }
    }

    [TestMethod]
    public async Task Every_component_resolves_by_its_route_and_by_its_aliases()
    {
        var catalog = await CatalogAsync();

        var aliases = catalog.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')
            .Where(line => line.StartsWith("| `Bit", StringComparison.Ordinal))
            .Select(line => line.Split('|'))
            .Where(cells => cells.Length > 3 && string.IsNullOrWhiteSpace(cells[3]) is false)
            .SelectMany(cells => cells[3].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        Assert.IsGreaterThan(10, aliases.Length, "The catalog stopped carrying the names other libraries use.");

        using var scope = Assert.Scope();

        // An alias is what someone arriving from another library types. It is worth nothing unless
        // the tools resolve it, and the catalog is the only place that advertises them.
        foreach (var alias in aliases)
        {
            var answer = await CallAsync("GetBitBlazorUIComponent", new { name = alias });

            StringAssert.StartsWith(answer, "# Bit", $"The alias '{alias}' does not resolve to a component.");
        }
    }

    /// <summary>
    /// The names other libraries give to what a component here already does. Resolving to SOME component is not
    /// enough for these: an alias another component claimed first (the index keeps the first claim) would answer
    /// with that one, and an agent told that a drawer is something else goes on to build its own.
    /// </summary>
    [TestMethod]
    [DataRow("SegmentedControl", "BitButtonGroup")]
    [DataRow("ToggleGroup", "BitButtonGroup")]
    [DataRow("LoadingButton", "BitButton")]
    [DataRow("MultiSelect", "BitDropdown")]
    [DataRow("AutoComplete", "BitSearchBox")]
    [DataRow("Typeahead", "BitSearchBox")]
    [DataRow("TextArea", "BitTextField")]
    [DataRow("PasswordField", "BitTextField")]
    [DataRow("MonthPicker", "BitDatePicker")]
    [DataRow("YearPicker", "BitDatePicker")]
    [DataRow("DateTimePicker", "BitDatePicker")]
    [DataRow("DateTimeRangePicker", "BitDateRangePicker")]
    [DataRow("AppBar", "BitHeader")]
    [DataRow("TabBar", "BitNavBar")]
    [DataRow("BottomNavigation", "BitNavBar")]
    [DataRow("HoverCard", "BitCallout")]
    [DataRow("AlertDialog", "BitDialog")]
    [DataRow("Drawer", "BitPanel")]
    [DataRow("BottomSheet", "BitPanel")]
    [DataRow("ScrollArea", "BitScrollablePane")]
    [DataRow("SafeArea", "BitAppShell")]
    [DataRow("TreeGrid", "BitDataGrid")]
    [DataRow("DataTable", "BitDataGrid")]
    [DataRow("Sidebar", "BitNavPanel")]
    [DataRow("NavigationDrawer", "BitNavPanel")]
    public async Task A_name_from_another_library_resolves_to_the_component_that_provides_it(string alias, string expected)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = alias });

        var title = answer.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n')[0];

        // The title carries a generic component's type parameters, which the expected name leaves out.
        Assert.AreEqual($"# {expected}", title.Split('<')[0], $"The alias '{alias}' should resolve to {expected}.");
    }

    [TestMethod]
    public async Task Base_component_documents_the_parameters_every_component_shares()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitComponentBase" });

        var parameters = TableRows(answer, "## Parameters").Select(row => row[0]).ToArray();

        using var scope = Assert.Scope();

        foreach (var expected in new[] { "Class", "Style", "Id", "Disabled", "Dir", "Visibility", "HtmlAttributes", "AriaLabel" })
        {
            CollectionAssert.Contains(parameters, expected, $"BitComponentBase no longer documents {expected}.");
        }

        // It is the one component whose answer must not point at itself.
        Assert.DoesNotContain("## Inherited parameters", answer);
    }

    /// <summary>
    /// The parameters an input takes from <c>BitInputBase</c> are the ones a form is built out of,
    /// and no input's own table names them: without this line an agent has no way to learn that
    /// <c>Value</c>, let alone <c>@bind-Value</c>, exists on the component it is about to write.
    /// </summary>
    [TestMethod]
    [DataRow("BitTextField", "BitInputBase<string>", "BitTextInputBase<string>")]
    [DataRow("BitDropdown", "BitInputBase<TValue>", null)]
    [DataRow("BitCheckbox", "BitInputBase<bool>", null)]
    public async Task An_input_names_the_parameters_it_takes_from_its_base(string component, string inputBase, string? textInputBase)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "## Inherited parameters");
        StringAssert.Contains(answer, inputBase, $"{component} no longer says which BitInputBase it closes.");
        StringAssert.Contains(answer, "`Value`", $"{component} names no Value parameter.");
        StringAssert.Contains(answer, "`@bind-Value`", $"{component} does not say its value is two-way bindable.");
        StringAssert.Contains(answer, "GetBitBlazorUIComponent(name: \"BitInputBase\")");

        if (textInputBase is not null) StringAssert.Contains(answer, textInputBase);
    }

    /// <summary>
    /// Each of the three inherited sets answers on its own, since that is what every component that
    /// has one points at.
    /// </summary>
    [TestMethod]
    [DataRow("BitInputBase", "Value", "ValueChanged", "ValueExpression", "Required", "ReadOnly", "OnChange")]
    [DataRow("BitTextInputBase", "AutoComplete", "AutoFocus", "DebounceTime", "Immediate", "ThrottleTime")]
    public async Task Each_inherited_set_answers_under_its_own_name(string name, params string[] expected)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name });

        var parameters = TableRows(answer, "## Parameters").Select(row => row[0]).ToArray();

        using var scope = Assert.Scope();

        foreach (var parameter in expected)
        {
            CollectionAssert.Contains(parameters, parameter, $"{name} no longer documents {parameter}.");
        }
    }

    /// <summary>
    /// The tables are hand-written on the demo pages and the components go on gaining parameters, so
    /// what is answered is the table plus whatever the compiled type has that the table has not
    /// caught up with. A parameter this server does not name is one no agent will use.
    /// </summary>
    [TestMethod]
    [DataRow("BitText", "Align")]
    [DataRow("BitMarkdownEditor", "SyncScroll")]
    [DataRow("BitCircularTimePicker", "DisablePast")]
    public async Task A_parameter_the_demo_page_never_listed_is_answered_from_the_type(string component, string parameter)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        var parameters = TableRows(answer, "## Parameters").Select(row => row[0]).ToArray();

        CollectionAssert.Contains(parameters, parameter, $"{component}.{parameter} exists on the type but is not answered.");
    }

    /// <summary>
    /// A generic component's constraints decide what its type arguments may be, and nothing else in
    /// an answer says so - a table full of <c>TItem</c> does not tell a caller it has to be a
    /// reference type with a parameterless constructor.
    /// </summary>
    [TestMethod]
    public async Task A_generic_component_states_its_type_constraints()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDropdown" });

        using var scope = Assert.Scope();

        StringAssert.StartsWith(answer, "# BitDropdown<TItem, TValue>");
        StringAssert.Contains(answer, "where TItem : class, new()");
    }

    /// <summary>
    /// A type that goes inside a component's markup is told apart from one it takes an instance of:
    /// a BitDropdownOption that reads as a class is one an agent constructs rather than writes.
    /// </summary>
    [TestMethod]
    [DataRow("BitPivot", "## BitPivotItem (component)")]
    [DataRow("BitDropdown", "## BitDropdownOption<TValue> (component)")]
    [DataRow("BitDropdown", "## BitDropdownItem<TValue> (class)")]
    public async Task A_child_component_is_named_as_a_component_rather_than_a_class(string component, string heading)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        StringAssert.Contains(answer, heading);
    }

    [TestMethod]
    [DataRow("BitMap", "Bit.BlazorUI.Extras", "AddBitBlazorUIExtrasServices()", "bit.blazorui.extras.css", "bit.blazorui.extras.js")]
    [DataRow("BitAiChat", "Bit.BlazorUI.AI", "AddBitBlazorUIAIServices(", "bit.blazorui.ai.css", "bit.blazorui.ai.js")]
    public async Task A_component_from_an_optional_package_says_what_that_package_needs(string component, string package, string registration, string stylesheet, string script)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, package);
        StringAssert.Contains(answer, registration);
        StringAssert.Contains(answer, stylesheet);
        StringAssert.Contains(answer, script);

        // The core package needs no such line: every app that uses the library at all has it.
        var core = await CallAsync("GetBitBlazorUIComponent", new { name = "BitButton" });

        Assert.DoesNotContain("Ships in `Bit.BlazorUI`", core);
    }

    /// <summary>
    /// A component of a package split out of Extras says that package, read off the assembly it is loaded from, and has
    /// no registration to name: the core one is all it needs.
    /// </summary>
    [TestMethod]
    [DataRow("BitFullCalendar", "Scheduling")]
    [DataRow("BitResourceTimeline", "Scheduling")]
    [DataRow("BitPdfViewer", "Pdf")]
    [DataRow("BitChart", "Chart")]
    [DataRow("BitDataGrid", "DataGrid")]
    [DataRow("BitFilterBuilder", "DataGrid")]
    [DataRow("BitFileManager", "FileManager")]
    [DataRow("BitRichTextEditor", "Editors")]
    [DataRow("BitBlockEditor", "Editors")]
    [DataRow("BitMarkdownEditor", "Editors")]
    [DataRow("BitMarkdownViewer", "Editors")]
    public async Task A_component_of_a_split_ships_in_its_own_package_and_registers_nothing(string component, string split)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, $"Ships in `Bit.BlazorUI.Extras.{split}`");
        StringAssert.Contains(answer, $"bit.blazorui.extras.{split.ToLowerInvariant()}.css");
        StringAssert.Contains(answer, $"bit.blazorui.extras.{split.ToLowerInvariant()}.js");
        Assert.DoesNotContain("AddBitBlazorUIExtrasServices", answer, $"The {split} package registers nothing.");
    }

    [TestMethod]
    public async Task BitSortable_ships_in_the_core_package()
    {
        // It moved down from Extras, so the components that stay there and BitBlockEditor all reach it over the core - the
        // one package every app has, of which a component's answer names nothing to add.
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitSortable" });

        Assert.DoesNotContain("Ships in `", answer, "BitSortable is answered as a component of an optional package.");
    }

    [TestMethod]
    public async Task Shared_types_are_named_rather_than_repeated_on_every_component()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitButton" });

        using var scope = Assert.Scope();

        // The component's own type is documented in full, because nothing else documents it.
        StringAssert.Contains(answer, "## BitButtonClassStyles (class)");
        StringAssert.Contains(answer, "## BitButtonType (enum)");

        // The library-wide ones are named with their members and left to GetBitBlazorUIType, because
        // the same handful appears on nearly every component.
        StringAssert.Contains(answer, "## Library types used here");
        StringAssert.Contains(answer, "`BitColor` (enum): Primary, Secondary");

        // Including the shared classes: a class is as much a type a caller has to resolve as an
        // enum is, and BitIconInfo is what BitButton's own Icon parameter takes.
        StringAssert.Contains(answer, "`BitIconInfo` (class)",
            "A shared class the demo page documents was dropped from the answer instead of being named.");

        Assert.DoesNotContain("Primary general color", answer,
            "BitColor's per-value prose is repeated on the component, which is the redundancy the split exists to avoid.");
    }

    [TestMethod]
    public async Task Every_type_a_component_documents_is_either_documented_there_or_named()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitButton" });

        // The Icon parameter's type has to be reachable from the answer that names it: either
        // documented in full above, or named as a library type for GetBitBlazorUIType to resolve.
        var icon = await CallAsync("GetBitBlazorUIType", new { typeName = "BitIconInfo" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "BitIconInfo");
        Assert.DoesNotContain("has no public type called", icon, "BitIconInfo does not resolve by name.");
    }

    /// <summary>
    /// The rule the answer above states for one parameter, held to across the whole table: every
    /// library type a component's signatures name is reachable from the answer that names it.
    /// A type belonging to one component is deliberately left out of the type listing, so a name
    /// this answer does not carry is one an agent would have to guess at.
    /// </summary>
    [TestMethod]
    [DataRow("BitButton", "BitLinkRels", "BitPosition")]
    [DataRow("BitDropdown", "BitDropdownItemsProvider", "BitDropDirection")]
    [DataRow("BitChart", "BitChartOptions", "BitChartType")]
    public async Task A_type_a_signature_names_is_named_back_with_its_members(string component, params string[] expected)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        using var scope = Assert.Scope();

        foreach (var type in expected)
        {
            StringAssert.Contains(answer, $"`{type}`", $"{component} names {type} in a signature but nowhere else in its answer.");

            var reference = await CallAsync("GetBitBlazorUIType", new { typeName = type });

            Assert.DoesNotContain("has no public type called", reference, $"{type} does not resolve by name.");
        }
    }

    /// <summary>
    /// A component that takes a <c>...Params</c> from a <c>BitParams</c> ancestor says so, with the
    /// type to construct and the call that lists its members.
    /// <para>
    /// Nothing else in the answer carries it: the cascade is a <c>[CascadingParameter]</c> rather
    /// than a <c>[Parameter]</c>, so it is in neither table, and the params class is named after
    /// the component, which keeps it out of the type listing. Without this line an agent that has
    /// read the whole answer still has no way to learn that one object can set the defaults of
    /// every instance under it.
    /// </para>
    /// <para>
    /// A generic component's params class is generic too, and the name has to be the one that both
    /// compiles in the snippet and resolves as the <c>typeName</c> the same line says to pass -
    /// <c>BitDropdownParams&lt;TItem, TValue&gt;</c> rather than the <c>BitDropdownParams`2</c>
    /// reflection calls it.
    /// </para>
    /// </summary>
    [TestMethod]
    [DataRow("BitActionButton", "BitActionButtonParams")]
    [DataRow("BitScrollToTop", "BitScrollToTopParams")]
    [DataRow("BitText", "BitTextParams")]
    [DataRow("BitStack", "BitStackParams")]
    [DataRow("BitContainer", "BitContainerParams")]
    [DataRow("BitChoiceGroup", "BitChoiceGroupParams")]
    [DataRow("BitListBox", "BitListBoxParams")]
    [DataRow("BitCircularTimePicker", "BitCircularTimePickerParams")]
    [DataRow("BitCarousel", "BitCarouselParams")]
    [DataRow("BitDropdown", "BitDropdownParams<TItem, TValue>")]
    [DataRow("BitPagination", "BitPaginationParams")]
    [DataRow("BitElement", "BitElementParams")]
    [DataRow("BitCallout", "BitCalloutParams")]
    [DataRow("BitAccordion", "BitAccordionParams")]
    [DataRow("BitBreadcrumb", "BitBreadcrumbParams")]
    [DataRow("BitTag", "BitTagParams")]
    [DataRow("BitBasicList", "BitBasicListParams")]
    [DataRow("BitPersona", "BitPersonaParams")]
    [DataRow("BitMessage", "BitMessageParams")]
    [DataRow("BitBadge", "BitBadgeParams")]
    [DataRow("BitEmptyState", "BitEmptyStateParams")]
    [DataRow("BitEmbed", "BitEmbedParams")]
    [DataRow("BitCard", "BitCardParams")]
    [DataRow("BitIcon", "BitIconParams")]
    [DataRow("BitPivot", "BitPivotParams")]
    [DataRow("BitStepper", "BitStepperParams")]
    [DataRow("BitPanel", "BitPanelParams")]
    [DataRow("BitScrollablePane", "BitScrollablePaneParams")]
    [DataRow("BitModal", "BitModalParams")]
    [DataRow("BitDialog", "BitDialogParams")]
    [DataRow("BitCollapse", "BitCollapseParams")]
    [DataRow("BitMediaQuery", "BitMediaQueryParams")]
    [DataRow("BitLabel", "BitLabelParams")]
    [DataRow("BitPullToRefresh", "BitPullToRefreshParams")]
    [DataRow("BitLink", "BitLinkParams")]
    [DataRow("BitSticky", "BitStickyParams")]
    [DataRow("BitImage", "BitImageParams")]
    [DataRow("BitShimmer", "BitShimmerParams")]
    [DataRow("BitTooltip", "BitTooltipParams")]
    [DataRow("BitProgress", "BitProgressParams")]
    [DataRow("BitSplitter", "BitSplitterParams")]
    [DataRow("BitSeparator", "BitSeparatorParams")]
    [DataRow("BitOverlay", "BitOverlayParams")]
    [DataRow("BitAppShell", "BitAppShellParams")]
    [DataRow("BitFullCalendar", "BitFullCalendarParams")]
    [DataRow("BitInfiniteScrolling", "BitInfiniteScrollingParams")]
    [DataRow("BitMarkdownViewer", "BitMarkdownViewerParams")]
    [DataRow("BitTextShimmer", "BitTextShimmerParams")]
    [DataRow("BitTextRotator", "BitTextRotatorParams")]
    [DataRow("BitTextField", "BitTextFieldParams")]
    [DataRow("BitDropdown", "BitDropdownParams")]
    [DataRow("BitMarkdownEditor", "BitMarkdownEditorParams")]
    [DataRow("BitPdfViewer", "BitPdfViewerParams")]
    [DataRow("BitAccordionList", "BitAccordionListParams")]
    [DataRow("BitNavPanel", "BitNavPanelParams")]
    [DataRow("BitVirtualize", "BitVirtualizeParams")]
    [DataRow("BitPhoneInput", "BitPhoneInputParams")]
    [DataRow("BitCountryPicker", "BitCountryPickerParams")]
    [DataRow("BitTimeZonePicker", "BitTimeZonePickerParams")]
    [DataRow("BitNotificationCenter", "BitNotificationCenterParams")]
    [DataRow("BitContextMenu", "BitContextMenuParams")]
    [DataRow("BitPopConfirm", "BitPopConfirmParams")]
    [DataRow("BitAvatarGroup", "BitAvatarGroupParams")]
    [DataRow("BitImageViewer", "BitImageViewerParams")]
    [DataRow("BitCopyButton", "BitCopyButtonParams")]
    [DataRow("BitSortable", "BitSortableParams")]
    [DataRow("BitVirtualKeyboard", "BitVirtualKeyboardParams")]
    [DataRow("BitResourceTimeline", "BitResourceTimelineParams")]
    [DataRow("BitToggle", "BitToggleParams")]
    [DataRow("BitSwipeTrap", "BitSwipeTrapParams")]
    [DataRow("BitLongPress", "BitLongPressParams")]
    [DataRow("BitLazy", "BitLazyParams")]
    [DataRow("BitCodeBlock", "BitCodeBlockParams")]
    [DataRow("BitFlag", "BitFlagParams")]
    [DataRow("BitMessageBox", "BitMessageBoxParams")]
    [DataRow("BitRichTextEditor", "BitRichTextEditorParams")]
    [DataRow("BitErrorBoundary", "BitErrorBoundaryParams")]
    [DataRow("BitChart", "BitChartParams")]
    [DataRow("BitMap", "BitMapParams")]
    [DataRow("BitBlockEditor", "BitBlockEditorParams")]
    [DataRow("BitCodeEditor", "BitCodeEditorParams")]
    [DataRow("BitDashboard", "BitDashboardParams")]
    [DataRow("BitDiffViewer", "BitDiffViewerParams")]
    [DataRow("BitFileManager", "BitFileManagerParams")]
    [DataRow("BitFilterBuilder", "BitFilterBuilderParams")]
    [DataRow("BitKanban", "BitKanbanParams")]
    [DataRow("BitTileLayout", "BitTileLayoutParams")]
    [DataRow("BitTransferList", "BitTransferListParams")]
    public async Task A_component_that_takes_a_params_object_names_it(string component, string paramsType)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "## Cascading parameters", $"{component} no longer says it takes a params object.");
        StringAssert.Contains(answer, $"`{paramsType}`", $"{component} does not name the type its cascade carries.");
        StringAssert.Contains(answer, "BitParams", $"{component} names no way to provide {paramsType}.");
        StringAssert.Contains(answer, $"GetBitBlazorUIType(typeName: \"{paramsType}\")", $"{component} does not say where {paramsType}'s members are listed.");

        var reference = await CallAsync("GetBitBlazorUIType", new { typeName = paramsType });

        Assert.DoesNotContain("has no public type called", reference, $"{paramsType} does not resolve by name.");

        // The line is only worth its cost where it is true: a component with no params class of its
        // own must not carry it. A legacy component is frozen, so it stays without one.
        var without = await CallAsync("GetBitBlazorUIComponent", new { name = "BitPdfReaderLegacy" });

        Assert.DoesNotContain("## Cascading parameters", without, "A component that takes no params object claims one.");
    }

    /// <summary>
    /// The dropdown reads two params classes of one name: the generic one, for the dropdowns of its type arguments, and one
    /// without any, for every dropdown. Its answer names both, and each name resolves to its own class.
    /// </summary>
    [TestMethod]
    public async Task The_dropdown_names_the_params_object_that_reaches_every_dropdown()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDropdown" });
        var general = await CallAsync("GetBitBlazorUIType", new { typeName = "BitDropdownParams" });
        var typed = await CallAsync("GetBitBlazorUIType", new { typeName = "BitDropdownParams<TItem, TValue>" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "`BitDropdownParams`, without any, reaches every `BitDropdown`", "BitDropdown does not name the params object of every dropdown.");
        StringAssert.Contains(general, "ShowSearchBox", "BitDropdownParams does not list its members.");
        Assert.DoesNotContain("| `NameSelectors` |", general, "BitDropdownParams resolves to the generic class.");
        StringAssert.Contains(typed, "| `NameSelectors` |", "BitDropdownParams<TItem, TValue> resolves to the class without type arguments.");
    }

    /// <summary>
    /// A service named after the component it shows says that component's params object reaches the
    /// modals it shows: the service has no markup of its own and no <c>[CascadingParameter]</c> to read
    /// it off, so without this an agent has no way to learn that one <c>BitParams</c> around the
    /// container sets the defaults of every modal the service opens - or that a showing's own
    /// parameters still win over them.
    /// </summary>
    [TestMethod]
    public async Task A_service_names_the_params_object_of_the_component_it_shows()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitModalService" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "## Cascading parameters", "BitModalService no longer says the modals it shows take a params object.");
        StringAssert.Contains(answer, "`BitModalParams`", "BitModalService does not name the type the cascade carries.");
        StringAssert.Contains(answer, "Every `BitModal` this service shows", "BitModalService does not say which component takes the cascade.");
        StringAssert.Contains(answer, "GetBitBlazorUIType(typeName: \"BitModalParams\")", "BitModalService does not say where BitModalParams's members are listed.");
    }

    /// <summary>
    /// A service has no root of its own, so its demo page lists no CSS variables - but the modals it
    /// shows read BitModal's, and the <c>Style</c> of the parameters is where a service sets them. The
    /// answer points at them rather than leaving an agent to conclude there is nothing to set.
    /// </summary>
    [TestMethod]
    public async Task A_service_points_at_the_css_variables_of_the_component_it_shows()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitModalService" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "## CSS variables", "BitModalService does not say the modals it shows read CSS variables.");
        StringAssert.Contains(answer, "GetBitBlazorUIComponent(name: \"BitModal\")", "BitModalService does not say where the variables are listed.");
        StringAssert.Contains(answer, "`--bit-Modal-", "BitModalService does not name a variable of the modals it shows.");
    }

    /// <summary>
    /// A service's types are named after the component it shows, not after the service, yet the service's
    /// page is the only one documenting them. Treated as shared, they were cut down to a one-line list of
    /// the member names in their table - <c>BitModalParameters: CanClose, CloseOnNavigation</c> - which
    /// reads as if those two were all a modal could be shown with.
    /// </summary>
    [TestMethod]
    public async Task A_service_documents_its_own_types_in_full()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitModalService" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "## BitModalReference (class)", "BitModalService does not document its reference in full.");
        StringAssert.Contains(answer, "## BitModalParameters (class)", "BitModalService does not document its parameters in full.");
        StringAssert.Contains(answer, "Every parameter of BitModal", "BitModalService does not say its parameters carry every parameter of BitModal.");
        StringAssert.Contains(answer, "## BitModalContentParameters<TComponent> (class)", "BitModalService does not document its typed content parameters.");
        Assert.DoesNotContain("- `BitModalParameters` (class)", answer, "BitModalService still lists its parameters as a one-liner.");
        StringAssert.Contains(answer, "Action<BitModalParameters>", "BitModalService does not document the Update that changes some of the parameters.");
        StringAssert.Contains(answer, "## BitModalContainer (component)", "BitModalService does not document its container.");
        StringAssert.Contains(answer, "BitModalService?", "BitModalService does not document the Service a container can be handed.");
        StringAssert.Contains(answer, "## BitModalContainerBase<TReference, TParameters>", "BitModalService does not document the base a container of an app's own derives from.");
        StringAssert.Contains(answer, "RenderModals", "BitModalService does not say how a container of an app's own renders a modal that can play its exit animation.");
        StringAssert.Contains(answer, "BitModalContainerItem<TReference>", "BitModalService does not document what the template of a container of an app's own is rendered with.");
    }

    /// <summary>
    /// The panel service is a service of the same kind, of panels: its answer documents its own reference, parameters
    /// and container, and points at the params object and the CSS variables of the BitPanel it shows.
    /// </summary>
    [TestMethod]
    public async Task The_panel_service_documents_its_types_and_the_panel_it_shows()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitPanelService" });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "## BitPanelReference (class)", "BitPanelService does not document its reference.");
        StringAssert.Contains(answer, "## BitPanelParameters (class)", "BitPanelService does not document its parameters.");
        StringAssert.Contains(answer, "## BitPanelContainer (component)", "BitPanelService does not document its container.");
        StringAssert.Contains(answer, "`BitPanelParams`", "BitPanelService does not name the params object of the panels it shows.");
        StringAssert.Contains(answer, "`--bit-Panel-", "BitPanelService does not name a variable of the panels it shows.");
    }

    /// <summary>
    /// What a params object does NOT carry, which is the half of the cascade a reader cannot infer.
    /// <para>
    /// Every <c>...Params</c> derives from <c>BitComponentBaseParams</c>, so it carries that half of
    /// the inherited parameters and nothing of what a base below it adds: <c>BitCalendar</c> closes
    /// <c>BitInputBase&lt;DateTimeOffset?&gt;</c>, and its <c>Value</c>, its validation and its
    /// callbacks stay on the instance. Nor are the event callbacks of any component on one. An
    /// answer that says only what is there reads as if everything is, which is the assumption that
    /// produces a <c>BitCalendarParams</c> with a <c>Value</c> on it that does not compile.
    /// </para>
    /// </summary>
    [TestMethod]
    [DataRow("BitCalendar", "Value")]
    [DataRow("BitCalendar", "OnSelectDate")]
    [DataRow("BitButton", "OnClick")]
    [DataRow("BitStack", "ChildContent")]
    public async Task A_params_object_names_the_parameters_it_does_not_carry(string component, string parameter)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "Not on it", $"{component}'s answer does not say what its params object leaves out.");
        StringAssert.Contains(answer, $"`{parameter}`", $"{component}'s answer does not name {parameter} at all.");

        var missing = answer[answer.IndexOf("Not on it", StringComparison.Ordinal)..]
                            .Split('\n', 2, StringSplitOptions.None)[0];

        StringAssert.Contains(missing, $"`{parameter}`", $"{component}'s params object is not said to leave {parameter} out.");
    }

    /// <summary>
    /// The members a params object takes from <c>BitComponentBaseParams</c>, which its own answer
    /// would otherwise leave out: the tables are read with <c>DeclaredOnly</c>, so a type whose base
    /// is a real class answers as if <c>Class</c>, <c>Style</c> and <c>Disabled</c> were not on it
    /// - while the component's own answer counts them in the total it quotes.
    /// </summary>
    [TestMethod]
    [DataRow("BitCalendarParams")]
    [DataRow("BitButtonParams")]
    public async Task A_params_type_names_what_it_inherits(string paramsType)
    {
        var answer = await CallAsync("GetBitBlazorUIType", new { typeName = paramsType });

        using var scope = Assert.Scope();

        StringAssert.Contains(answer, "Inherited from `BitComponentBaseParams`", $"{paramsType} does not name the base it takes members from.");
        StringAssert.Contains(answer, "`Disabled`", $"{paramsType} answers without the inherited members.");
        StringAssert.Contains(answer, "GetBitBlazorUIType(typeName: \"BitComponentBaseParams\")", $"{paramsType} does not say where the inherited members are documented.");
    }

    /// <summary>
    /// The public CSS custom properties a component reads off its root are the one part of its API
    /// that has no type behind it: the demo page's own table is the whole source, reached by a field
    /// name. So a page that renames <c>componentCssVariables</c>, or a table that loses its defaults,
    /// drops the theming surface out of the answer without failing anything else.
    /// </summary>
    [TestMethod]
    public async Task A_component_that_documents_css_variables_answers_with_them()
    {
        var answers = await AnswersAsync();

        // A service's section is a pointer at the component it shows rather than a table of its own (see
        // A_service_points_at_the_css_variables_of_the_component_it_shows).
        var documented = answers.Where(a => a.Value.Contains("## CSS variables", StringComparison.Ordinal) &&
                                            a.Value.Contains("| Variable | Default | Description |", StringComparison.Ordinal)).ToArray();

        using var scope = Assert.Scope();

        Assert.IsGreaterThan(0, documented.Length, "No component answers with its CSS variables any more.");

        foreach (var (name, answer) in documented)
        {
            // The first row is the table's own header, which every table here carries.
            var rows = TableRows(answer, "## CSS variables").Skip(1).ToArray();

            Assert.IsGreaterThan(0, rows.Length, $"{name} has a CSS variables heading with no rows under it.");

            foreach (var row in rows)
            {
                StringAssert.StartsWith(row[0], "--bit-", $"{name} lists '{row[0]}' as a CSS variable.");

                // A custom property with no default and no prose is a name an agent cannot use: it
                // says neither what it currently is nor what setting it would change.
                Assert.IsFalse(string.IsNullOrWhiteSpace(row[1]), $"{name}'s {row[0]} has no default.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(row[2]), $"{name}'s {row[0]} has no description.");
            }
        }
    }

    /// <summary>
    /// The variables are only worth answering with if setting one is enough to restyle the component,
    /// so the answer states where they may be set rather than listing the names alone.
    /// </summary>
    [TestMethod]
    public async Task The_css_variables_of_a_component_are_answered_with_how_they_are_set()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitActionButton" });

        var names = TableRows(answer, "## CSS variables").Select(row => row[0]).ToArray();

        using var scope = Assert.Scope();

        CollectionAssert.Contains(names, "--bit-ActionButton-color");
        StringAssert.Contains(answer, ":root", "The answer does not say a variable can be set app-wide.");
        StringAssert.Contains(answer, "`Style`", "The answer does not say a variable can be set on one instance.");
    }

    /// <summary>
    /// The eighteen loaders are documented on one page, Loading, whose name belongs to the shell they all render
    /// through - a plain ComponentBase taking a <c>This</c> nobody writes. The family's API is its abstract base, and
    /// the answer has to say which tags that API is written on.
    /// </summary>
    [TestMethod]
    public async Task A_family_of_components_answers_with_its_shared_base_and_its_tags()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "Loading" });

        var parameters = TableRows(answer, "## Parameters").Skip(1).Select(row => row[0].Trim('`')).ToArray();

        using var scope = Assert.Scope();

        CollectionAssert.Contains(parameters, "Label");
        CollectionAssert.Contains(parameters, "Delay");
        CollectionAssert.DoesNotContain(parameters, "This", "The answer documents the internal shell rather than the family.");
        CollectionAssert.DoesNotContain(parameters, "ChildContent", "The answer documents the internal shell rather than the family.");

        StringAssert.Contains(answer, "`BitComponentBase`", "The family's inherited parameters are not named.");
        StringAssert.Contains(answer, "BitLoadingParams", "The family's BitParams cascade is not named.");
        StringAssert.Contains(answer, "`BitRingLoading`", "The answer does not name the tags the family is written with.");
        StringAssert.Contains(answer, "`BitXboxLoading`", "The answer does not name the tags the family is written with.");
    }

    /// <summary>
    /// A method is answered as the signature it is called with. The demo pages write it as the delegate it
    /// would fit - <c>Func&lt;BitMapLatLng, bool, bool, ValueTask&gt;</c> - which leaves out what the
    /// arguments are called and which of them may be left out, so nothing in the answer said whether
    /// <c>PanTo(center)</c> compiles.
    /// </summary>
    [TestMethod]
    public async Task A_method_is_answered_as_the_signature_it_is_called_with()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitMap" });

        var members = TableRows(answer, "## Public members").GroupBy(row => row[0], StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First()[1], StringComparer.Ordinal);

        using var scope = Assert.Scope();

        Assert.IsTrue(members.TryGetValue("PanTo(BitMapLatLng center, bool animate = true, bool essential = false)", out var type),
            "PanTo is not answered with its parameter names and defaults.");
        Assert.AreEqual("ValueTask", type, "PanTo is not answered with what it returns.");

        CollectionAssert.Contains(members.Keys, "SetZoom(double zoom, bool animate = true, bool essential = false)");
        Assert.DoesNotContain("Func<BitMapLatLng, bool, bool, ValueTask>", answer, "A method is still answered as a delegate type.");

        // A reference type the method declares nullable is written with its ?, and a default the way C# writes it.
        var snackBar = await CallAsync("GetBitBlazorUIComponent", new { name = "BitSnackBar", section = "Info" });

        StringAssert.Contains(snackBar, "Info(string title, string? body = \"\", bool persistent = false, TimeSpan? autoDismissTime = null)");

        // A string default is written as its literal, escapes included: a raw line break is not what the
        // method declares, and it would end the table row the signature is in.
        var pdfViewer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitPdfViewer", section = "ExtractText" });

        StringAssert.Contains(pdfViewer, "| `ExtractText(string pageSeparator = \"\\n\\n\")` |");

        // The types a method takes are named back as well as the one it returns.
        CollectionAssert.Contains(TableRows(answer, "## Public members").Select(row => row[0]).ToArray(), "Locate(BitMapGeolocationOptions? options = null)");
        StringAssert.Contains(answer, "- `BitMapGeolocationOptions` (class)", "A library type only a method's parameter names is not named back.");
    }

    /// <summary>
    /// Each documented overload keeps its own prose: a row is paired with the overload whose parameter types
    /// it writes out, rather than with the first of that name, and an overload no row describes is still
    /// listed, once.
    /// </summary>
    [TestMethod]
    public async Task Each_overload_is_answered_with_its_own_row()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitModalService", section = "Close, Show" });

        var rows = TableRows(answer, "## Members").Skip(1).ToArray();
        var close = rows.Where(row => row[0].StartsWith("Close(", StringComparison.Ordinal)).ToDictionary(row => row[0], row => row[^1], StringComparer.Ordinal);
        var show = rows.Where(row => row[0].StartsWith("Show", StringComparison.Ordinal)).Select(row => row[0]).ToArray();

        using var scope = Assert.Scope();

        Assert.HasCount(2, close, "The two Close overloads are not two rows.");
        StringAssert.Contains(close.GetValueOrDefault("Close(BitModalReference modalRef)") ?? string.Empty, "with a null result");
        StringAssert.Contains(close.GetValueOrDefault("Close(BitModalReference modalRef, object? result)") ?? string.Empty, "with the result its Result task completes with");

        CollectionAssert.AllItemsAreUnique(show, "An overload is answered twice.");
        Assert.DoesNotContain("Show", show, "A row is still answered without a signature.");
        CollectionAssert.Contains(show, "Show(RenderFragment content, BitModalParameters? modalParameters = null, bool persistent = false)");
        CollectionAssert.Contains(show, "Show<T>(bool persistent = false)", "An overload no row describes is left out.");

        var markup = rows.First(row => row[0].StartsWith("Show(RenderFragment content", StringComparison.Ordinal));

        StringAssert.Contains(markup[^1], "the given markup as its content", "An overload is answered with another one's prose.");
    }

    /// <summary>
    /// The largest references run to tens of thousands of characters, which a client that caps a tool's
    /// output saves to a file rather than reads. A <c>section</c> answers with one part of it alone.
    /// </summary>
    [TestMethod]
    public async Task A_section_answers_with_that_part_of_the_reference_alone()
    {
        var whole = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDataGrid" });
        var parameters = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDataGrid", section = "Parameters" });

        using var scope = Assert.Scope();

        StringAssert.StartsWith(parameters, "# BitDataGrid");
        Assert.IsGreaterThan(10, TableRows(parameters, "## Parameters").Length, "The parameters section came back without its table.");
        Assert.DoesNotContain("## Public members", parameters, "The section brought its neighbours with it.");
        Assert.DoesNotContain("## Worked examples", parameters, "The section brought its neighbours with it.");
        Assert.IsLessThan(whole.Length / 2, parameters.Length, "The section is not much smaller than the whole reference.");

        // A heading is matched by part of its name, without case.
        var css = await CallAsync("GetBitBlazorUIComponent", new { name = "BitActionButton", section = "css" });

        StringAssert.Contains(css, "## CSS variables", "A section is not found by part of its heading.");
    }

    [TestMethod]
    public async Task A_member_name_answers_with_its_rows_alone_in_one_table()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitMap", section = "PanTo, SetZoom" });

        var rows = TableRows(answer, "## Public members").Skip(1).Select(row => row[0]).ToArray();

        using var scope = Assert.Scope();

        Assert.AreEqual(2, rows.Length, "Two names did not answer with exactly their two rows.");
        Assert.AreEqual(1, answer.Split("## Public members").Length - 1, "Two rows of one table were answered as two tables.");
        Assert.DoesNotContain("## Parameters", answer);

        // The rows keep the columns of the table they are picked from.
        var whole = await CallAsync("GetBitBlazorUIComponent", new { name = "BitMap", section = "Public members" });

        Assert.AreEqual(TableRows(whole, "## Public members")[0].Length, TableRows(answer, "## Public members")[0].Length, "The picked rows are written with other columns than the whole table.");

        // A signature copied from an answer names one member, its own commas notwithstanding.
        var signature = await CallAsync("GetBitBlazorUIComponent", new { name = "BitMap", section = "PanTo(BitMapLatLng center, bool animate = true, bool essential = false)" });

        Assert.DoesNotContain("has no section", signature, "A signature is split at the commas of its own parameter list.");
        Assert.HasCount(2, TableRows(signature, "## Public members"), "A signature does not answer with its one row.");
    }

    /// <summary>
    /// A part of a name is matched against an own type's heading without the component's name every one of
    /// them opens with, and against the rows at once: <c>marker</c> on BitMap is BitMapMarker and the members
    /// about markers, not the type alone.
    /// </summary>
    [TestMethod]
    public async Task A_part_of_a_name_answers_with_the_types_and_the_rows_it_is_part_of()
    {
        var marker = await CallAsync("GetBitBlazorUIComponent", new { name = "BitMap", section = "marker" });
        var date = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDatePicker", section = "date" });

        using var scope = Assert.Scope();

        StringAssert.Contains(marker, "## BitMapMarker (class)");
        CollectionAssert.Contains(TableRows(marker, "## Public members").Select(row => row[0]).ToArray(), "AddMarker(BitMapMarker marker)", "The rows a part of a name is in are not answered.");
        Assert.DoesNotContain("## BitDatePickerClassStyles", date, "A part of the component's own name matched every one of its types.");
    }

    /// <summary>
    /// A narrowed answer opens with what none of it can be read without - the package and what it needs wired
    /// up - since a search hit names the narrowed call rather than the whole reference.
    /// </summary>
    [TestMethod]
    public async Task A_narrowed_answer_opens_with_where_the_component_ships()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDataGrid", section = "Sortable" });

        StringAssert.Contains(answer, "Ships in `Bit.BlazorUI.Extras.DataGrid`", "A narrowed answer does not say which package the component needs.");
    }

    /// <summary>
    /// A name the component takes from one of its bases is not in its own tables, so the answer says where
    /// it is documented - with the call that returns exactly that row. (BitTextField documents a
    /// FocusAsync of its own, so the inherited one is asked of a component that does not.)
    /// </summary>
    [TestMethod]
    [DataRow("BitTextField", "Value", "BitInputBase")]
    [DataRow("BitTextField", "Class", "BitComponentBase")]
    [DataRow("BitChoiceGroup", "FocusAsync", "BitInputBase")]
    public async Task An_inherited_name_points_at_the_base_that_documents_it(string component, string section, string @base)
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = component, section });

        var call = $"GetBitBlazorUIComponent(name: \"{@base}\", section: \"{section}\")";

        StringAssert.Contains(answer, call, $"{component}'s {section} does not point at {@base}.");

        var documented = await CallAsync("GetBitBlazorUIComponent", new { name = @base, section });

        StringAssert.Contains(documented, $"| `{section}", $"{call} does not answer with the row it points at.");
    }

    [TestMethod]
    public async Task A_section_that_names_nothing_answers_with_the_sections_and_the_nearest_names()
    {
        var result = await CallRawAsync("GetBitBlazorUIComponent", new Dictionary<string, object?> { ["name"] = "BitDataGrid", ["section"] = "Sortabel" });

        var text = Text(result);

        using var scope = Assert.Scope();

        Assert.AreNotEqual(true, result.IsError, "A section that names nothing failed the call instead of answering.");
        StringAssert.Contains(text, "`Sortable`", "The nearest member name is not offered.");
        StringAssert.Contains(text, "`Public members`", "The sections that do exist are not named.");
    }

    /// <summary>
    /// A client that saves a long answer to a file shows the model its first lines only, so a long
    /// reference opens by naming its sections and the argument that returns one of them.
    /// </summary>
    [TestMethod]
    public async Task A_long_reference_opens_by_naming_its_sections()
    {
        var answer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitDataGrid" });

        var opening = answer[..Math.Min(answer.Length, 2_000)];

        using var scope = Assert.Scope();

        StringAssert.Contains(opening, "GetBitBlazorUIComponent(name: \"BitDataGrid\", section: ", "A long reference does not open by naming the section argument.");
        StringAssert.Contains(opening, "`Public members`", "A long reference does not open by naming its sections.");

        // A short one has no need of the line.
        var spacer = await CallAsync("GetBitBlazorUIComponent", new { name = "BitSpacer" });

        Assert.DoesNotContain("section: ", spacer, "A short reference opens with a line about narrowing it.");
    }
}
