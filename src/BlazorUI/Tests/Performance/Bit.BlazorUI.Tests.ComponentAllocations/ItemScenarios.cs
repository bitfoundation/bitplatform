namespace Bit.BlazorUI.Tests.ComponentAllocations;

/// <summary>
/// The item components with a list of <see cref="ItemCount"/> items each (docs/plans/Performance, phase 0): what an
/// instance costs to create with its items, and what re-rendering it costs - the rebuild pass hands every instance the
/// same Items list again, with a new Class and Style, so it is a parent re-render over the same items. They run only
/// when named (<c>items</c>, or one of them), with <see cref="Instances"/> instances unless <c>--instances</c> says
/// otherwise; the figures are per instance, so per <see cref="ItemCount"/> items.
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
    ];
}
