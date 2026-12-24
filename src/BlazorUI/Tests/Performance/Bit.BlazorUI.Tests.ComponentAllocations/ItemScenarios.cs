namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The item components with a list of <see cref="ItemCount"/> items each, or of <see cref="Few"/> for the ones a page
/// shows a handful in: what an instance costs to create with its
/// items, and what re-rendering it costs - the rebuild pass hands every instance the same Items list again, with a new
/// Class and Style, so it is a parent re-render over the same items. They run only when named (<c>items</c>, or one of
/// them), with <see cref="Instances"/> instances unless <c>--instances</c> says otherwise; the figures are per
/// instance, so per its whole list.
/// </summary>
internal static class ItemScenarios
{
    public const int ItemCount = 200;

    public const int Instances = 50;

    public const string Group = "items";

    private static readonly List<BitDropdownItem<string>> DropdownItems =
        [.. Enumerable.Range(0, ItemCount).Select(i => new BitDropdownItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

    private static readonly List<BitNavItem> NavItems =
        [.. Enumerable.Range(0, ItemCount).Select(i => new BitNavItem { Text = $"Item {i}", Url = $"/item/{i}" })];

    private static readonly List<BitChoiceGroupItem<string>> ChoiceGroupItems =
        [.. Enumerable.Range(0, ItemCount).Select(i => new BitChoiceGroupItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

    private static readonly List<BitListBoxItem<string>> ListBoxItems =
        [.. Enumerable.Range(0, ItemCount).Select(i => new BitListBoxItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

    private static readonly List<BitTimelineItem> TimelineItems =
        [.. Enumerable.Range(0, ItemCount).Select(i => new BitTimelineItem { PrimaryText = $"Item {i}" })];

    private static readonly List<string> BasicListItems = [.. Enumerable.Range(0, ItemCount).Select(i => $"Item {i}")];

    // The ones a page shows a handful of items in.
    private const int Few = 10;

    private static readonly List<BitButtonGroupItem> ButtonGroupItems =
        [.. Enumerable.Range(0, Few).Select(i => new BitButtonGroupItem { Text = $"Item {i}", Key = $"k{i}" })];

    private static readonly List<BitMenuButtonItem> MenuButtonItems =
        [.. Enumerable.Range(0, Few).Select(i => new BitMenuButtonItem { Text = $"Item {i}", Key = $"k{i}" })];

    private static readonly List<BitBreadcrumbItem> BreadcrumbItems =
        [.. Enumerable.Range(0, Few).Select(i => new BitBreadcrumbItem { Text = $"Item {i}", Key = $"k{i}", Href = $"/item/{i}" })];

    private static readonly List<BitNavBarItem> NavBarItems =
        [.. Enumerable.Range(0, Few).Select(i => new BitNavBarItem { Text = $"Item {i}", Key = $"k{i}", Url = $"/item/{i}" })];

    private static readonly List<BitStepperItem> StepperItems =
        [.. Enumerable.Range(0, Few).Select(i => new BitStepperItem { Text = $"Item {i}", Key = $"k{i}" })];

    private static Scenario FewOf<T>(string name, params (string Name, object? Value)[] parameters)
        => new(typeof(T), parameters) { Label = $"{name}[{Few}]", Group = Group, Instances = Instances };

    public static IReadOnlyList<Scenario> All { get; } =
    [
        // A closed dropdown, one item selected.
        new(typeof(BitDropdown<BitDropdownItem<string>, string>), [("Items", DropdownItems), ("Value", "v5")])
        {
            Label = $"BitDropdown[{ItemCount}]", Group = Group, Instances = Instances,
        },
        new(typeof(BitNav<BitNavItem>), [("Items", NavItems)])
        {
            Label = $"BitNav[{ItemCount}]", Group = Group, Instances = Instances,
        },
        new(typeof(BitChoiceGroup<BitChoiceGroupItem<string>, string>), [("Items", ChoiceGroupItems), ("Value", "v5")])
        {
            Label = $"BitChoiceGroup[{ItemCount}]", Group = Group, Instances = Instances,
        },
        new(typeof(BitListBox<BitListBoxItem<string>, string>), [("Items", ListBoxItems), ("Value", "v5")])
        {
            Label = $"BitListBox[{ItemCount}]", Group = Group, Instances = Instances,
        },
        new(typeof(BitTimeline<BitTimelineItem>), [("Items", TimelineItems)])
        {
            Label = $"BitTimeline[{ItemCount}]", Group = Group, Instances = Instances,
        },
        new(typeof(BitBasicList<string>), [("Items", BasicListItems)])
        {
            Label = $"BitBasicList[{ItemCount}]", Group = Group, Instances = Instances,
        },
        FewOf<BitButtonGroup<BitButtonGroupItem>>("BitButtonGroup", ("Items", ButtonGroupItems)),
        FewOf<BitMenuButton<BitMenuButtonItem>>("BitMenuButton", ("Text", "Bench"), ("Items", MenuButtonItems)),
        FewOf<BitBreadcrumb<BitBreadcrumbItem>>("BitBreadcrumb", ("Items", BreadcrumbItems)),
        FewOf<BitNavBar<BitNavBarItem>>("BitNavBar", ("Items", NavBarItems)),
        FewOf<BitStepper<BitStepperItem>>("BitStepper", ("Items", StepperItems)),
    ];
}
