using Microsoft.AspNetCore.Components;

namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The rest of the core package's components, beside the leaf ones of <see cref="Scenario.All"/> and the item ones of
/// <see cref="ItemScenarios"/>: the inputs and pickers, the surfaces and the layout parts, each with the little it is
/// usually given. A component that opens something is measured closed, the way a page holds it, and again open where
/// what it opens is its cost. They run only when named (<c>core</c>, or one of them), with <see cref="Instances"/>
/// instances unless <c>--instances</c> says otherwise.
/// </summary>
internal static class CoreScenarios
{
    public const int Instances = 200;

    public const string Group = "core";

    private static readonly RenderFragment Text = builder => builder.AddContent(0, "Bench");

    // Five of a component that lives inside another one: the slides of a carousel, the tabs of a pivot.
    private static RenderFragment Five<T>(string? text = null) where T : IComponent => builder =>
    {
        for (var i = 0; i < 5; i++)
        {
            builder.OpenComponent<T>(0);
            if (text is not null) builder.AddComponentParameter(1, text, $"Item {i}");
            builder.AddComponentParameter(2, "ChildContent", Text);
            builder.CloseComponent();
        }
    };

    private static Scenario Of<T>(params (string Name, object? Value)[] parameters) where T : IComponent
        => new(typeof(T), parameters) { Group = Group, Instances = Instances };

    private static Scenario Open<T>(params (string Name, object? Value)[] parameters) where T : IComponent
        => new(typeof(T), [("IsOpen", true), .. parameters]) { Label = $"{typeof(T).Name}[open]", Group = Group, Instances = Instances };

    public static IReadOnlyList<Scenario> All { get; } =
    [
        // inputs
        Of<BitNumberField<int>>(("Label", "Bench")) with { Label = "BitNumberField" },
        Of<BitOtpInput>(("Label", "Bench"), ("Length", 6)),
        Of<BitRating>(),
        Of<BitSlider>(("Label", "Bench")),
        Of<BitTagsInput>(("Label", "Bench")),
        Of<BitFileInput>(("Label", "Bench")),
        Of<BitFileUpload>(("Label", "Bench")),
        Of<BitCalendar>(),
        Of<BitColorPicker>(),
        Of<BitDatePicker>(("Label", "Bench")),
        Open<BitDatePicker>(("Label", "Bench")),
        Of<BitDateRangePicker>(("Label", "Bench")),
        Open<BitDateRangePicker>(("Label", "Bench")),
        Of<BitTimePicker>(("Label", "Bench")),
        Open<BitTimePicker>(("Label", "Bench")),
        Of<BitCircularTimePicker>(("Label", "Bench")),
        Open<BitCircularTimePicker>(("Label", "Bench")),

        // surfaces
        Of<BitAccordion>(("Title", "Bench"), ("ChildContent", Text)),
        Of<BitCallout>(("Anchor", Text), ("Content", Text)),
        Open<BitCallout>(("Anchor", Text), ("Content", Text)),
        Of<BitCollapse>(("ChildContent", Text)),
        Of<BitDialog>(("Title", "Bench"), ("Message", "Bench")),
        Open<BitDialog>(("Title", "Bench"), ("Message", "Bench")),
        Of<BitDropMenu>(("Text", "Bench"), ("Body", Text)),
        Open<BitDropMenu>(("Text", "Bench"), ("Body", Text)),
        Of<BitModal>(("ChildContent", Text)),
        Open<BitModal>(("ChildContent", Text)),
        Of<BitPanel>(("ChildContent", Text)),
        Open<BitPanel>(("ChildContent", Text)),
        Of<BitSplitter>(("FirstPanel", Text), ("SecondPanel", Text)),
        Of<BitTooltip>(("Text", "Bench"), ("Anchor", Text)),

        // lists and navigation holding their items as components
        Of<BitCarousel>(("ChildContent", Five<BitCarouselItem>())) with { Label = "BitCarousel[5]" },
        Of<BitSwiper>(("ChildContent", Five<BitSwiperItem>())) with { Label = "BitSwiper[5]" },
        Of<BitPivot>(("ChildContent", Five<BitPivotItem>("HeaderText"))) with { Label = "BitPivot[5]" },
        Of<BitPagination>(("Count", 20)),

        // notifications and progress
        Of<BitEmptyState>(("Title", "Bench"), ("Description", "Bench")),
        Of<BitMessage>(("ChildContent", Text)),
        Of<BitSnackBar>(),
        Of<BitProgress>(("Label", "Bench"), ("Percent", 42d)),
        Of<BitShimmer>(),
        .. Loadings(),

        // layout and utilities
        Of<BitContainer>(("ChildContent", Text)),
        Of<BitElement>(("ChildContent", Text)),
        Of<BitFooter>(("ChildContent", Text)),
        Of<BitGridItem>(("ChildContent", Text)),
        Of<BitHeader>(("ChildContent", Text)),
        Of<BitLayout>(("Header", Text), ("Main", Text), ("Footer", Text)),
        Of<BitCodeBlock>(("Code", "var bench = 1;"), ("Language", "csharp")),
        Of<BitEmbed>(("Src", "bench.html")),
        Of<BitLazy>(("ChildContent", Text)),
        Of<BitLazyLoad>(("ChildContent", Text)),
        Of<BitLongPress>(("ChildContent", Text)),
        Of<BitMediaQuery>(("ChildContent", Text), ("Query", "(min-width: 600px)")),
        Of<BitOverlay>(("ChildContent", Text)),
        Of<BitPullToRefresh>(("ChildContent", Text)),
        Of<BitScrollToTop>(),
        Of<BitSticky>(("ChildContent", Text)),
        Of<BitSwipeTrap>(("ChildContent", Text)),
    ];

    // Every spinner of the loading family but BitCircleLoading, which is one of the leaf components.
    private static IEnumerable<Scenario> Loadings() => typeof(BitCircleLoading).Assembly.GetExportedTypes()
        .Where(t => t.IsAbstract is false && t.IsSubclassOf(typeof(BitLoadingBase)) && t != typeof(BitCircleLoading))
        .OrderBy(t => t.Name, StringComparer.Ordinal)
        .Select(t => new Scenario(t, []) { Group = Group, Instances = Instances });
}
