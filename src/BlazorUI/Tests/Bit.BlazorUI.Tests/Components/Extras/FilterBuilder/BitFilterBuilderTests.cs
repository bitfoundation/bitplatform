using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using AngleSharp.Dom;
using Bit.BlazorUI.Tests.Performance;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FilterBuilder;

/// <summary>
/// BitFilterBuilder (BL-57 §7, stage 2): groups and conditions added, changed and removed, each change a new filter that
/// shares nothing with the one given; the field and operator pickers, what a value keeps as they change; the editor of
/// every type of value and the app's own; binding, one-way and in the middle of a slow callback; the problems shown once a
/// condition is left or asked for; the empty state, the limits, Disabled, the words, the names screen readers hear, and
/// what is drawn again. And its stage 3: the presets, a read-only builder, the sentence under it, groups that can be
/// negated, and the ends of MaxDepth.
/// </summary>
[TestClass]
public class BitFilterBuilderTests : BunitTestContext
{
    public enum Level { Low, [Display(Name = "Middle")] Mid, High }

    public class Row
    {
        public string? Name { get; set; }
        public decimal Price { get; set; }
        public int? Stock { get; set; }
        public byte Rank { get; set; }
        public double Rate { get; set; }
        public DateTime Created { get; set; }
        public DateOnly Day { get; set; }
        public DateTimeOffset Sent { get; set; }
        public TimeOnly Opens { get; set; }
        public Level Level { get; set; }
        public bool Active { get; set; }
        public Guid Key { get; set; }
    }

    private static readonly List<BitDataGridFilterField> Fields = BitDataGridFilterField.From<Row>();

    private readonly List<BitDataGridFilterGroup?> _raised = [];

    private IRenderedComponent<BitFilterBuilder> RenderBuilder(BitDataGridFilterGroup? value = null, Action<ComponentParameterCollectionBuilder<BitFilterBuilder>>? extra = null, IEnumerable<BitDataGridFilterField>? fields = null)
        => RenderComponent<BitFilterBuilder>(p =>
        {
            p.Add(c => c.Fields, fields ?? Fields);
            p.Add(c => c.DefaultValue, value);
            p.Add(c => c.ValueChanged, v => _raised.Add(v));
            extra?.Invoke(p);
        });

    private static BitDataGridFilterDescriptor Where(string field, BitDataGridFilterOperator op, object? value = null)
        => new() { ColumnId = field, Operator = op, Value = value };

    private static BitDataGridFilterGroup All(params BitDataGridFilterNode[] children) => new() { Children = [.. children] };

    private static BitDataGridFilterGroup Any(params BitDataGridFilterNode[] children) => new() { Logic = BitDataGridFilterLogic.Or, Children = [.. children] };

    private BitDataGridFilterGroup Last => _raised[^1]!;

    private static BitDataGridFilterDescriptor Leaf(BitDataGridFilterGroup group, int index = 0) => (BitDataGridFilterDescriptor)group.Children[index];

    private static IElement Condition(IRenderedComponent<BitFilterBuilder> builder, int index = 0) => builder.FindAll(".bit-flb-cnd")[index];

    private static IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> Picker(IRenderedComponent<BitFilterBuilder> builder, string label, int index = 0)
        => builder.FindComponents<BitDropdown<BitDropdownItem<string>, string>>().Where(d => d.Instance.AriaLabel == label).ElementAt(index);

    private static Task PickAsync(IRenderedComponent<BitFilterBuilder> builder, string label, string value, int index = 0)
    {
        var picker = Picker(builder, label, index);
        return builder.InvokeAsync(() => picker.Instance.ValueChanged.InvokeAsync(value));
    }

    private static List<string?> Texts(IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> picker)
        => [.. picker.Instance.Items!.Select(i => i.Text)];

    private static async Task ClickAsync(IElement element) => await element.ClickAsync(new());

    // ------------------------------------------------------------------------------------------------ Adding, removing

    [TestMethod]
    public async Task AConditionIsAdded_ItsFieldPicked_ItsOperatorAndItsValue()
    {
        var builder = RenderBuilder();
        Assert.AreEqual(0, builder.FindAll(".bit-flb-cnd").Count);

        await ClickAsync(builder.Find(".bit-flb-adc"));
        Assert.AreEqual(1, builder.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual("", Leaf(Last).ColumnId);
        Assert.AreEqual(BitDataGridFilterOperator.Unspecified, Leaf(Last).Operator);
        // With no field there is no operator to pick, and no value to give.
        Assert.AreEqual(0, builder.FindAll(".bit-flb-opr").Count);
        Assert.AreEqual(0, builder.FindAll(".bit-flb-val").Count);

        await PickAsync(builder, "Field", "Name");
        Assert.AreEqual("Name", Leaf(Last).ColumnId);
        Assert.AreEqual(BitDataGridFilterOperator.Contains, Leaf(Last).Operator);

        await PickAsync(builder, "Operator", "StartsWith");
        var text = builder.FindComponent<BitTextField>();
        Assert.AreEqual(300, text.Instance.DebounceTime);
        Assert.IsTrue(text.Instance.Immediate);
        await builder.InvokeAsync(() => text.Instance.ValueChanged.InvokeAsync("ab"));

        Assert.AreEqual(4, _raised.Count);
        Assert.AreEqual(BitDataGridFilterOperator.StartsWith, Leaf(Last).Operator);
        Assert.AreEqual("ab", Leaf(Last).Value);
        // Each change is a filter of its own: the ones before it stay as they were raised.
        Assert.IsNull(Leaf(_raised[2]!).Value);
        Assert.AreEqual(4, _raised.Distinct().Count());
    }

    [TestMethod]
    public async Task AGroupIsAddedWithACondition_MatchingAnyWhereTheGroupAroundItMatchesAll_AndRemovedWhole()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.IsEmpty)));

        await ClickAsync(builder.Find(".bit-flb-adg"));
        var group = (BitDataGridFilterGroup)Last.Children[1];
        Assert.AreEqual(BitDataGridFilterLogic.Or, group.Logic);
        Assert.AreEqual(1, group.Children.Count);
        Assert.AreEqual("Group added", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));

        await ClickAsync(builder.Find(".bit-flb-nst > .bit-flb-ghd .bit-flb-rem"));
        Assert.AreEqual(1, Last.Children.Count);
        Assert.AreEqual(0, builder.FindAll(".bit-flb-nst").Count);
        Assert.AreEqual("Group removed", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
    }

    [TestMethod]
    public async Task RemovingACondition_LeavesTheControlsOfTheOthersInPlace()
    {
        var builder = RenderBuilder(All(
            Where("Name", BitDataGridFilterOperator.Contains, "a"),
            Where("Name", BitDataGridFilterOperator.Contains, "b"),
            Where("Name", BitDataGridFilterOperator.Contains, "c")));
        var last = builder.FindComponents<BitTextField>()[2].Instance;

        await ClickAsync(Condition(builder, 0).QuerySelector(".bit-flb-rem")!);

        CollectionAssert.AreEqual(new[] { "b", "c" }, Last.Children.Select(c => ((BitDataGridFilterDescriptor)c).Value).ToArray());
        Assert.AreSame(last, builder.FindComponents<BitTextField>()[1].Instance);
        Assert.AreEqual("Condition 2 of 2", Condition(builder, 1).GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task TheFocusFollowsTheEdit()
    {
        var builder = RenderBuilder();

        await ClickAsync(builder.Find(".bit-flb-adc"));
        Context.JSInterop.VerifyFocusAsyncInvoke(1);
        Assert.AreEqual(Picker(builder, "Field").Instance.InputElement.Id, FocusedId(0));

        await ClickAsync(builder.Find(".bit-flb-adc"));
        Assert.AreEqual(Picker(builder, "Field", 1).Instance.InputElement.Id, FocusedId(1));

        // Removing the last condition goes back to the one before it, and removing that one to the button that adds one.
        await ClickAsync(Condition(builder, 1).QuerySelector(".bit-flb-rem")!);
        Assert.AreEqual(Picker(builder, "Field").Instance.InputElement.Id, FocusedId(2));
        await ClickAsync(Condition(builder).QuerySelector(".bit-flb-rem")!);
        Assert.AreEqual(builder.FindComponents<BitButton>().First(b => b.Instance.Class!.Contains("bit-flb-adc")).Instance.RootElement.Id, FocusedId(3));

        // A group removed hands it to the logic picker of the group that held it.
        await ClickAsync(builder.Find(".bit-flb-adg"));
        await ClickAsync(builder.Find(".bit-flb-nst > .bit-flb-ghd .bit-flb-rem"));
        Assert.AreEqual(Picker(builder, "Match").Instance.InputElement.Id, FocusedId(5));

        string FocusedId(int call) => ((ElementReference)Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"][call].Arguments[0]!).Id;
    }

    // ------------------------------------------------------------------------------------------------ The pickers

    [TestMethod]
    public async Task TheLogicPicker_OffersAllAndAny_AndTheNegatedOnesOnlyToANegatedGroup()
    {
        var negated = Any(Where("Name", BitDataGridFilterOperator.IsEmpty));
        negated.Negated = true;
        var builder = RenderBuilder(All(negated));

        CollectionAssert.AreEqual(new[] { "All", "Any" }, Texts(Picker(builder, "Match")));
        Assert.AreEqual("all", Picker(builder, "Match").Instance.Value);
        CollectionAssert.AreEqual(new[] { "All", "Any", "None", "Not all" }, Texts(Picker(builder, "Match", 1)));
        Assert.AreEqual("none", Picker(builder, "Match", 1).Instance.Value);

        await PickAsync(builder, "Match", "any");
        Assert.AreEqual(BitDataGridFilterLogic.Or, Last.Logic);
        await PickAsync(builder, "Match", "notall", 1);
        var inner = (BitDataGridFilterGroup)Last.Children[0];
        Assert.IsTrue(inner.Negated);
        Assert.AreEqual(BitDataGridFilterLogic.And, inner.Logic);
    }

    [TestMethod]
    public void TheFieldPicker_ListsTheFieldsUnderTheirGroups_AndSearchesOnceTheyAreMany()
    {
        BitDataGridFilterField[] few =
        [
            new() { Id = "a", Title = "First", Group = "One" }, new() { Id = "b" }, new() { Id = "c", Group = "Two" }, new() { Id = "d", Group = "One" }, new() { Id = "b", Title = "Twice" },
        ];
        var builder = RenderBuilder(All(Where("", BitDataGridFilterOperator.Unspecified)), fields: few);

        var picker = Picker(builder, "Field");
        CollectionAssert.AreEqual(new[] { "b", "One", "First", "d", "Two", "c" }, Texts(picker));
        Assert.AreEqual(2, picker.Instance.Items!.Count(i => i.ItemType is BitDropdownItemType.Header));
        Assert.IsFalse(picker.Instance.ShowSearchBox);

        builder.Render(p => p.Add(c => c.Fields, Fields));
        Assert.IsTrue(Picker(builder, "Field").Instance.ShowSearchBox);
    }

    [TestMethod]
    public void TheOperatorPicker_OffersTheOperatorsOfTheField_InWords_ADatesInItsOwn()
    {
        var builder = RenderBuilder(All(
            Where("Price", BitDataGridFilterOperator.Equals), Where("Created", BitDataGridFilterOperator.Equals), Where("Active", BitDataGridFilterOperator.Equals), Where("Level", BitDataGridFilterOperator.Equals)));

        CollectionAssert.AreEqual(
            new[] { "is", "is not", "is greater than", "is at least", "is less than", "is at most", "is between", "is not between", "is any of", "is none of", "is blank", "is not blank" },
            Texts(Picker(builder, "Operator")));
        CollectionAssert.AreEqual(
            new[] { "is", "is not", "is after", "is on or after", "is before", "is on or before", "is between", "is not between", "is blank", "is not blank" },
            Texts(Picker(builder, "Operator", 1)));
        CollectionAssert.AreEqual(new[] { "is", "is not", "is blank", "is not blank" }, Texts(Picker(builder, "Operator", 2)));
        CollectionAssert.AreEqual(new[] { "is", "is not", "is any of", "is none of", "is blank", "is not blank" }, Texts(Picker(builder, "Operator", 3)));
    }

    [TestMethod]
    public async Task AFieldChanged_KeepsTheOperatorItHasToo_AndAValueItCanHold()
    {
        var builder = RenderBuilder(All(Where("Price", BitDataGridFilterOperator.GreaterThan, 12m)));

        await PickAsync(builder, "Field", "Stock");
        Assert.AreEqual(BitDataGridFilterOperator.GreaterThan, Leaf(Last).Operator);
        Assert.AreEqual(12, Leaf(Last).Value);

        // A number is no date, and a date has the operator.
        await PickAsync(builder, "Field", "Created");
        Assert.AreEqual(BitDataGridFilterOperator.GreaterThan, Leaf(Last).Operator);
        Assert.IsNull(Leaf(Last).Value);

        // Text has no such operator: it starts with its first.
        await PickAsync(builder, "Field", "Name");
        Assert.AreEqual(BitDataGridFilterOperator.Contains, Leaf(Last).Operator);
    }

    [TestMethod]
    [DataRow("Between", new[] { "5", null })]
    [DataRow("In", new[] { "5" })]
    [DataRow("LessThan", "5")]
    [DataRow("IsEmpty", null)]
    public async Task AnOperatorChanged_KeepsWhatItCanOfTheValue(string op, object? expected)
    {
        var builder = RenderBuilder(All(Where("Stock", BitDataGridFilterOperator.Equals, 5)));

        await PickAsync(builder, "Operator", op);

        var value = Leaf(Last).Value;
        if (expected is string?[] items) CollectionAssert.AreEqual(items, ((List<object?>)value!).ConvertAll(v => v is null ? null : Convert.ToString(v, CultureInfo.InvariantCulture)));
        else Assert.AreEqual(expected, value is null ? null : Convert.ToString(value, CultureInfo.InvariantCulture));

        await PickAsync(builder, "Operator", "Equals");
        Assert.AreEqual(expected is null ? null : 5, Leaf(Last).Value);
    }

    [TestMethod]
    public void AFieldAndAnOperatorTheBuilderDoesNotHave_AreShown()
    {
        BitDataGridFilterField[] fields = [new() { Id = "Price", ValueType = typeof(decimal), Operators = [BitDataGridFilterOperator.Equals] }];
        var builder = RenderBuilder(All(Where("Gone", BitDataGridFilterOperator.Contains, "a"), Where("Price", BitDataGridFilterOperator.LessThan, 3m)), fields: fields);

        StringAssert.Contains(Condition(builder).TextContent, "Gone");
        StringAssert.Contains(Condition(builder).TextContent, "contains");
        Assert.IsNull(Condition(builder).QuerySelector(".bit-flb-val"));
        CollectionAssert.AreEqual(new[] { "is less than", "is" }, Texts(Picker(builder, "Operator", 1)));
    }

    // ------------------------------------------------------------------------------------------------ The editors

    [TestMethod]
    public async Task Numbers_AreEditedAsTheTypeOfTheField()
    {
        var builder = RenderBuilder(All(
            Where("Price", BitDataGridFilterOperator.Equals), Where("Rank", BitDataGridFilterOperator.Equals), Where("Rate", BitDataGridFilterOperator.Equals)));

        await builder.InvokeAsync(() => builder.FindComponent<BitNumberField<decimal?>>().Instance.ValueChanged.InvokeAsync(1.5m));
        Assert.AreEqual(1.5m, Leaf(Last).Value);

        var rank = builder.FindComponent<BitNumberField<long?>>().Instance;
        Assert.AreEqual("0", rank.Min);
        Assert.AreEqual("255", rank.Max);
        await builder.InvokeAsync(() => rank.ValueChanged.InvokeAsync(7));
        Assert.AreEqual((byte)7, Leaf(Last, 1).Value);

        await builder.InvokeAsync(() => builder.FindComponent<BitNumberField<double?>>().Instance.ValueChanged.InvokeAsync(0.25));
        Assert.AreEqual(0.25, Leaf(Last, 2).Value);

        await builder.InvokeAsync(() => builder.FindComponent<BitNumberField<double?>>().Instance.ValueChanged.InvokeAsync(null));
        Assert.IsNull(Leaf(Last, 2).Value);
    }

    [TestMethod]
    public async Task ARange_HasAnEditorForEachBound_AndAnOpenOneIsNull()
    {
        var builder = RenderBuilder(All(Where("Price", BitDataGridFilterOperator.Between)));
        var bounds = builder.FindComponents<BitNumberField<decimal?>>();
        CollectionAssert.AreEqual(new[] { "From", "To" }, bounds.Select(b => b.Instance.AriaLabel).ToArray());

        await builder.InvokeAsync(() => bounds[1].Instance.ValueChanged.InvokeAsync(9m));
        CollectionAssert.AreEqual(new object?[] { null, 9m }, (List<object?>)Leaf(Last).Value!);
        await builder.InvokeAsync(() => bounds[0].Instance.ValueChanged.InvokeAsync(2m));
        CollectionAssert.AreEqual(new object?[] { 2m, 9m }, (List<object?>)Leaf(Last).Value!);

        await builder.InvokeAsync(() => bounds[0].Instance.ValueChanged.InvokeAsync(null));
        await builder.InvokeAsync(() => bounds[1].Instance.ValueChanged.InvokeAsync(null));
        Assert.IsNull(Leaf(Last).Value);
    }

    [TestMethod]
    public async Task Dates_AreADay_WithATimeWhereTheyHaveOne_AndKeepTheirOffset()
    {
        var sent = new DateTimeOffset(2026, 3, 4, 10, 30, 0, TimeSpan.FromHours(5));
        var builder = RenderBuilder(All(
            Where("Day", BitDataGridFilterOperator.Equals), Where("Created", BitDataGridFilterOperator.Equals), Where("Sent", BitDataGridFilterOperator.Equals, sent)));
        Assert.AreEqual(3, builder.FindComponents<BitDatePicker>().Count);
        Assert.AreEqual(2, builder.FindComponents<BitTimePicker>().Count);
        // The time waits for a day.
        Assert.IsTrue(builder.FindComponents<BitTimePicker>()[0].Instance.Disabled);

        var picked = new DateTimeOffset(new DateTime(2026, 5, 6, 13, 0, 0));
        await PickDateAsync(0, picked);
        Assert.AreEqual(new DateOnly(2026, 5, 6), Leaf(Last).Value);

        await PickDateAsync(1, picked);
        Assert.AreEqual(new DateTime(2026, 5, 6), Leaf(Last, 1).Value);
        Assert.IsNull(builder.FindComponents<BitTimePicker>()[0].Instance.Value);
        await PickTimeAsync(0, new TimeSpan(8, 15, 0));
        Assert.AreEqual(new DateTime(2026, 5, 6, 8, 15, 0), Leaf(Last, 1).Value);
        await PickTimeAsync(0, null);
        Assert.AreEqual(new DateTime(2026, 5, 6), Leaf(Last, 1).Value);

        Assert.AreEqual(new TimeSpan(10, 30, 0), builder.FindComponents<BitTimePicker>()[1].Instance.Value);
        Assert.AreEqual(new DateTime(2026, 3, 4), builder.FindComponents<BitDatePicker>()[2].Instance.Value!.Value.DateTime);
        await PickDateAsync(2, picked);
        var moved = (DateTimeOffset)Leaf(Last, 2).Value!;
        Assert.AreEqual(new DateTimeOffset(2026, 5, 6, 10, 30, 0, TimeSpan.FromHours(5)), moved);
        Assert.AreEqual(TimeSpan.FromHours(5), moved.Offset);

        Task PickDateAsync(int index, DateTimeOffset? date) => builder.InvokeAsync(() => builder.FindComponents<BitDatePicker>()[index].Instance.ValueChanged.InvokeAsync(date));
        Task PickTimeAsync(int index, TimeSpan? time) => builder.InvokeAsync(() => builder.FindComponents<BitTimePicker>()[index].Instance.ValueChanged.InvokeAsync(time));
    }

    [TestMethod]
    public async Task TheFirstAndTheLastDay_AreDrawn()
    {
        var builder = RenderBuilder(All(Where("Created", BitDataGridFilterOperator.Between, new[] { DateTime.MinValue, DateTime.MaxValue })));

        Assert.AreEqual(DateTime.MinValue, builder.FindComponents<BitDatePicker>()[0].Instance.Value!.Value.DateTime);
        Assert.AreEqual(DateTime.MaxValue.Date, builder.FindComponents<BitDatePicker>()[1].Instance.Value!.Value.DateTime);
        await PickAsync(builder, "Operator", "Equals");
        Assert.AreEqual(DateTime.MinValue, Leaf(Last).Value);
    }

    [TestMethod]
    public async Task ATimeABooleanAndAGuid_HaveTheirEditors()
    {
        var builder = RenderBuilder(All(
            Where("Opens", BitDataGridFilterOperator.GreaterThan), Where("Active", BitDataGridFilterOperator.Equals), Where("Key", BitDataGridFilterOperator.Equals)));

        await builder.InvokeAsync(() => builder.FindComponent<BitTimePicker>().Instance.ValueChanged.InvokeAsync(new TimeSpan(9, 0, 0)));
        Assert.AreEqual(new TimeOnly(9, 0), Leaf(Last).Value);

        CollectionAssert.AreEqual(new[] { "Yes", "No" }, Texts(Picker(builder, "Value")));
        await PickAsync(builder, "Value", "false");
        Assert.AreEqual(false, Leaf(Last, 1).Value);

        // Half a Guid is none, so its text is taken once it is all there, and one that is none stays as it was typed.
        var key = Guid.NewGuid();
        var text = builder.FindComponent<BitTextField>().Instance;
        Assert.IsFalse(text.Immediate);
        await builder.InvokeAsync(() => text.ValueChanged.InvokeAsync(key.ToString()));
        Assert.AreEqual(key, Leaf(Last, 2).Value);
        await builder.InvokeAsync(() => text.ValueChanged.InvokeAsync("nope"));
        Assert.AreEqual("nope", Leaf(Last, 2).Value);
        Assert.AreEqual("nope", builder.FindComponent<BitTextField>().Instance.Value);
    }

    [TestMethod]
    public async Task Options_AreListed_WithAValueThatIsNoneOfThemAfterThem()
    {
        BitDataGridFilterField[] fields =
        [
            new() { Id = "Level", ValueType = typeof(Level) },
            new() { Id = "City", ValueType = typeof(int), Options = [new() { Text = "Rome", Value = 1 }, new() { Text = "Oslo", Value = 2 }] },
        ];
        var builder = RenderBuilder(
            All(Where("Level", BitDataGridFilterOperator.Equals, "Mid"), Where("City", BitDataGridFilterOperator.In, new List<object?> { 2, 9 })), fields: fields);

        CollectionAssert.AreEqual(new[] { "Low", "Middle", "High" }, Texts(Picker(builder, "Value")));
        Assert.AreEqual("1", Picker(builder, "Value").Instance.Value);
        CollectionAssert.AreEqual(new[] { "Rome", "Oslo", "9" }, Texts(Picker(builder, "Value", 1)));

        await PickAsync(builder, "Value", "2");
        Assert.AreEqual(Level.High, Leaf(Last).Value);

        var cities = Picker(builder, "Value", 1);
        await builder.InvokeAsync(() => cities.Instance.ValuesChanged.InvokeAsync(["1", "0"]));
        CollectionAssert.AreEqual(new object?[] { 2, 1 }, (List<object?>)Leaf(Last, 1).Value!);
    }

    [TestMethod]
    public async Task ASetOfNumbers_IsTypedAsTags_ReadInTheCulture()
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
            var builder = RenderBuilder(All(Where("Price", BitDataGridFilterOperator.In, new List<object?> { 1.5m })));
            var tags = builder.FindComponent<BitTagsInput>().Instance;
            CollectionAssert.AreEqual(new[] { "1,5" }, tags.Value!.ToArray());
            Assert.IsTrue(tags.Validator!("2,25"));
            Assert.IsFalse(tags.Validator!("x"));

            await builder.InvokeAsync(() => tags.ValueChanged.InvokeAsync(["1,5", "2,25"]));
            CollectionAssert.AreEqual(new object?[] { 1.5m, 2.25m }, (List<object?>)Leaf(Last).Value!);
            await builder.InvokeAsync(() => tags.ValueChanged.InvokeAsync([]));
            Assert.IsNull(Leaf(Last).Value);
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public async Task ASetEditedAsTags_KeepsTheTimeTheKindAndTheOffsetOfItsDates()
    {
        BitDataGridFilterField[] fields =
        [
            new() { Id = "Created", ValueType = typeof(DateTime), Operators = [BitDataGridFilterOperator.In] },
            new() { Id = "Sent", ValueType = typeof(DateTimeOffset), Operators = [BitDataGridFilterOperator.In] },
            new() { Id = "Day", ValueType = typeof(DateOnly), Operators = [BitDataGridFilterOperator.In] },
        ];
        var created = new DateTime(2026, 3, 4, 10, 30, 15, 123, DateTimeKind.Utc);
        var sent = new DateTimeOffset(2026, 3, 4, 10, 30, 0, TimeSpan.FromHours(5));
        var builder = RenderBuilder(All(
            Where("Created", BitDataGridFilterOperator.In, new List<object?> { created, new DateTime(2026, 3, 4), new DateTime(2026, 3, 4, 8, 15, 0) }),
            Where("Sent", BitDataGridFilterOperator.In, new List<object?> { sent, sent.AddHours(1) }),
            Where("Day", BitDataGridFilterOperator.In, new List<object?> { new DateOnly(2026, 3, 4) })), fields: fields);

        // Each tag says all of its value: two times of one day are two tags, and what a tag says is read back as that value.
        var texts = Tags(0).Value!.ToArray();
        Assert.AreEqual(3, texts.Distinct().Count());
        Assert.AreEqual(new DateTime(2026, 3, 4).ToString("d", CultureInfo.CurrentCulture), texts[1]);
        Assert.AreEqual(new DateTime(2026, 3, 4, 8, 15, 0).ToString("g", CultureInfo.CurrentCulture), texts[2]);
        Assert.AreEqual(new DateOnly(2026, 3, 4).ToString("d", CultureInfo.CurrentCulture), Tags(2).Value!.Single());

        await AddAsync(0, new DateTime(2026, 5, 6, 7, 45, 0).ToString("g", CultureInfo.CurrentCulture));
        var dates = (List<object?>)Leaf(Last).Value!;
        CollectionAssert.AreEqual(new object?[] { created, new DateTime(2026, 3, 4), new DateTime(2026, 3, 4, 8, 15, 0), new DateTime(2026, 5, 6, 7, 45, 0) }, dates);
        Assert.AreEqual(DateTimeKind.Utc, ((DateTime)dates[0]!).Kind);

        // What the tags of the offsets say, given to a set that has none of them, makes the same values.
        var offsets = Tags(1).Value!.ToArray();
        await AddAsync(1, "2026-05-06 07:45 +02:00");
        var instants = ((List<object?>)Leaf(Last, 1).Value!).Cast<DateTimeOffset>().ToArray();
        Assert.IsTrue(instants[0].EqualsExact(sent) && instants[1].EqualsExact(sent.AddHours(1)));
        Assert.IsTrue(instants[2].EqualsExact(new DateTimeOffset(2026, 5, 6, 7, 45, 0, TimeSpan.FromHours(2))));
        await builder.InvokeAsync(() => Tags(1).ValueChanged.InvokeAsync([]));
        await builder.InvokeAsync(() => Tags(1).ValueChanged.InvokeAsync(offsets));
        instants = [.. ((List<object?>)Leaf(Last, 1).Value!).Cast<DateTimeOffset>()];
        Assert.IsTrue(instants[0].EqualsExact(sent) && instants[1].EqualsExact(sent.AddHours(1)));

        BitTagsInput Tags(int index) => builder.FindComponents<BitTagsInput>()[index].Instance;
        Task AddAsync(int index, string text) => builder.InvokeAsync(() => Tags(index).ValueChanged.InvokeAsync([.. Tags(index).Value!, text]));
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("de-DE")]
    [DataRow("fa-IR")]
    [DataRow("ar-SA")]
    public async Task TheTagOfADate_IsReadBackAsIt_InEveryCulture(string name)
    {
        var culture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(name);
            BitDataGridFilterField[] fields =
            [
                new() { Id = "Created", ValueType = typeof(DateTime), Operators = [BitDataGridFilterOperator.In] },
                new() { Id = "Sent", ValueType = typeof(DateTimeOffset), Operators = [BitDataGridFilterOperator.In] },
            ];
            var dates = new List<object?> { new DateTime(2026, 3, 4), new DateTime(2026, 3, 4, 10, 30, 0), new DateTime(2026, 3, 4, 10, 30, 15), new DateTime(2026, 3, 4, 10, 30, 15, 7) };
            var instants = dates.ConvertAll(d => (object?)new DateTimeOffset((DateTime)d!, TimeSpan.FromHours(-3)));
            var builder = RenderBuilder(All(Where("Created", BitDataGridFilterOperator.In, dates), Where("Sent", BitDataGridFilterOperator.In, instants)), fields: fields);

            for (var i = 0; i < 2; i++)
            {
                var tags = builder.FindComponents<BitTagsInput>()[i].Instance;
                var texts = tags.Value!.ToArray();
                Assert.IsTrue(texts.All(tags.Validator!), string.Join(" | ", texts));
                await builder.InvokeAsync(() => tags.ValueChanged.InvokeAsync([]));
                await builder.InvokeAsync(() => tags.ValueChanged.InvokeAsync(texts));
                CollectionAssert.AreEqual(i == 0 ? dates : instants, (List<object?>)Leaf(Last, i).Value!);
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public async Task ANullInASet_IsATagOfItsOwn_KeptUntilItIsRemoved()
    {
        var builder = RenderBuilder(All(
            Where("Stock", BitDataGridFilterOperator.In, new List<object?> { null, 1 }), Where("Name", BitDataGridFilterOperator.In, new List<object?> { null, "blank" }),
            Where("Rank", BitDataGridFilterOperator.In, new List<object?> { null, (byte)1 })));

        var stock = Tags(0).Value!.ToArray();
        Assert.AreEqual(2, stock.Length);
        StringAssert.Contains(stock[0], "blank");
        await SetAsync(0, [.. stock, "2"]);
        CollectionAssert.AreEqual(new object?[] { null, 1, 2 }, (List<object?>)Leaf(Last).Value!);
        await SetAsync(0, ["1", "2"]);
        CollectionAssert.AreEqual(new object?[] { 1, 2 }, (List<object?>)Leaf(Last).Value!);

        // The word typed as text is that text, not the null.
        var names = Tags(1).Value!.ToArray();
        Assert.AreNotEqual(names[0], names[1]);
        await SetAsync(1, [names[1]]);
        CollectionAssert.AreEqual(new object?[] { "blank" }, (List<object?>)Leaf(Last, 1).Value!);

        // Where a row always has a value a null matches nothing, and is not shown as if it did.
        CollectionAssert.AreEqual(new[] { "1" }, Tags(2).Value!.ToArray());

        BitTagsInput Tags(int index) => builder.FindComponents<BitTagsInput>()[index].Instance;
        Task SetAsync(int index, List<string> tags) => builder.InvokeAsync(() => Tags(index).ValueChanged.InvokeAsync(tags));
    }

    [TestMethod]
    public async Task AnEditorOfTheApp_IsUsedByTheFieldsNamingItsKey_AndOnceForEachBound()
    {
        BitDataGridFilterField[] fields = [new() { Id = "Stars", ValueType = typeof(int), Editor = "stars" }];
        var contexts = new List<BitFilterBuilderValueContext>();
        var editors = new Dictionary<string, RenderFragment<BitFilterBuilderValueContext>>
        {
            ["stars"] = context => b =>
            {
                contexts.Add(context);
                b.OpenElement(0, "input");
                b.AddAttribute(1, "class", "stars");
                b.AddAttribute(2, "aria-label", context.AriaLabel);
                b.CloseElement();
            },
        };
        var builder = RenderBuilder(All(Where("Stars", BitDataGridFilterOperator.Equals, 3)), p => p.Add(c => c.ValueEditors, editors), fields);

        Assert.AreEqual("Value", builder.Find(".stars").GetAttribute("aria-label"));
        Assert.AreEqual(3, contexts[^1].Value);
        Assert.AreEqual("Stars", contexts[^1].Field.Id);
        await builder.InvokeAsync(() => contexts[^1].SetValueAsync("5"));
        Assert.AreEqual(5, Leaf(Last).Value);

        await PickAsync(builder, "Operator", "Between");
        CollectionAssert.AreEqual(new[] { "From", "To" }, builder.FindAll(".stars").Select(s => s.GetAttribute("aria-label")).ToArray());
        await builder.InvokeAsync(() => contexts[^1].SetValueAsync(8));
        CollectionAssert.AreEqual(new object?[] { 5, 8 }, (List<object?>)Leaf(Last).Value!);
    }

    [TestMethod]
    public async Task AnEditorOfTheApp_IsGivenValuesOfTheFieldsType_AndTheOnesThatCannotBeAsTheyAre()
    {
        BitDataGridFilterField[] fields =
        [
            new() { Id = "Stars", ValueType = typeof(int), Editor = "stars" }, new() { Id = "Day", ValueType = typeof(DateOnly?), Editor = "stars" },
            new() { Id = "Opens", ValueType = typeof(TimeOnly) },
        ];
        var values = new List<object?>();
        var editors = new Dictionary<string, RenderFragment<BitFilterBuilderValueContext>> { ["stars"] = context => _ => values.Add(context.Value) };
        var json = BitDataGridFilter.ToJson(All(
            Where("Stars", BitDataGridFilterOperator.Equals, 3), Where("Stars", BitDataGridFilterOperator.Between, new List<object?> { 1, null }),
            Where("Stars", BitDataGridFilterOperator.In, new List<object?> { 1, "x" }), Where("Day", BitDataGridFilterOperator.Equals, new DateOnly(2026, 1, 2)),
            Where("Day", BitDataGridFilterOperator.Equals, "someday"), Where("Opens", BitDataGridFilterOperator.Equals, new TimeOnly(9, 30))));

        var builder = RenderBuilder(BitDataGridFilter.FromJson(json), p => p.Add(c => c.ValueEditors, editors), fields);
        AssertValues();
        Assert.AreEqual(new TimeSpan(9, 30, 0), builder.FindComponent<BitTimePicker>().Instance.Value);

        // Fields that come after the filter type its values too.
        builder = RenderBuilder(BitDataGridFilter.FromJson(json), p => p.Add(c => c.ValueEditors, editors), []);
        values.Clear();
        builder.Render(p => p.Add(c => c.Fields, fields));
        AssertValues();

        // And so does another filter set by the page.
        builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, fields).Add(c => c.ValueEditors, editors).Add(c => c.Value, null));
        values.Clear();
        builder.Render(p => p.Add(c => c.Value, BitDataGridFilter.FromJson(json)));
        AssertValues();

        void AssertValues()
        {
            Assert.AreEqual(3, values[0]);
            Assert.AreEqual(1, values[1]);
            Assert.IsNull(values[2]);
            CollectionAssert.AreEqual(new object?[] { 1, "x" }, (List<object?>)values[3]!);
            Assert.AreEqual(new DateOnly(2026, 1, 2), values[4]);
            Assert.AreEqual("someday", values[5]);
        }
    }

    [TestMethod]
    public async Task AnEditorOfTheApp_ThatAnswersLate_ChangesNothingOnceItsConditionIsAboutSomethingElseOrGone()
    {
        BitDataGridFilterField[] fields = [new() { Id = "Stars", ValueType = typeof(int), Editor = "stars" }, new() { Id = "Hearts", ValueType = typeof(int), Editor = "stars" }];
        BitFilterBuilderValueContext context = null!;
        var editors = new Dictionary<string, RenderFragment<BitFilterBuilderValueContext>> { ["stars"] = c => _ => context = c };
        var builder = RenderBuilder(All(Any(Where("Stars", BitDataGridFilterOperator.Equals, 3))), p => p.Add(c => c.ValueEditors, editors), fields);

        // The one drawn before another change of the same value is still that value's editor.
        var early = context;
        await SetAsync(early, 4);
        await SetAsync(early, 5);
        Assert.AreEqual(5, Leaf(Group()).Value);

        await RefusedAfterAsync(() => PickAsync(builder, "Operator", "LessThan"));
        await RefusedAfterAsync(() => PickAsync(builder, "Field", "Hearts"));
        await RefusedAfterAsync(() => PickAsync(builder, "Operator", "Between"));
        await RefusedAfterAsync(() => PickAsync(builder, "Operator", "NotBetween"));
        await SetAsync(context, 8);
        CollectionAssert.AreEqual(new object?[] { 5, 8 }, (List<object?>)Leaf(Group()).Value!);

        await RefusedAfterAsync(() => ClickAsync(builder.Find(".bit-flb-nst > .bit-flb-ghd .bit-flb-rem")));
        await AddAsync();
        await RefusedAfterAsync(() => ClickAsync(Condition(builder).QuerySelector(".bit-flb-rem")!));
        await AddAsync();
        await RefusedAfterAsync(() => builder.InvokeAsync(() => builder.Instance.ClearAsync()));
        await AddAsync();
        await RefusedAfterAsync(() =>
        {
            builder.Render(p => p.Add(c => c.Value, All(Where("Stars", BitDataGridFilterOperator.Equals, 1))));
            return Task.CompletedTask;
        });

        BitDataGridFilterGroup Group() => (BitDataGridFilterGroup)Last.Children[0];
        Task SetAsync(BitFilterBuilderValueContext c, object? value) => builder.InvokeAsync(() => c.SetValueAsync(value));

        async Task AddAsync()
        {
            await ClickAsync(builder.Find(".bit-flb-adc"));
            await PickAsync(builder, "Field", "Stars");
        }

        async Task RefusedAfterAsync(Func<Task> change)
        {
            var late = context;
            await change();
            var raised = _raised.Count;
            await SetAsync(late, 9);
            Assert.AreEqual(raised, _raised.Count);
        }
    }

    [TestMethod]
    public void AnUnknownEditor_FallsBackToTheOneOfTheType_AndIsReportedOnce()
    {
        var log = TestMisuseLog.AddTo(Services);
        BitDataGridFilterField[] fields = [new() { Id = "Price", ValueType = typeof(decimal), Editor = "none such" }];

        var builder = RenderBuilder(All(Where("Price", BitDataGridFilterOperator.Equals, 1m), Where("Price", BitDataGridFilterOperator.Equals, 2m)), fields: fields);

        Assert.AreEqual(2, builder.FindComponents<BitNumberField<decimal?>>().Count);
        Assert.AreEqual(1, log.Warnings.Count(l => l.Contains("none such")));
    }

    // ------------------------------------------------------------------------------------------------ Binding

    [TestMethod]
    public async Task TheFilterGiven_IsNeverChanged_AndTheOneRaisedIsNotReadAgain()
    {
        var given = All(Where("Name", BitDataGridFilterOperator.Contains, "a"), Any(Where("Stock", BitDataGridFilterOperator.In, new List<object?> { 1, 2 })));
        var before = BitDataGridFilter.ToJson(given);
        BitDataGridFilterGroup? value = given;
        IRenderedComponent<BitFilterBuilder> builder = null!;
        builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Bind(c => c.Value, value, v => value = v));
        var text = builder.FindComponent<BitTextField>().Instance;

        await builder.InvokeAsync(() => text.ValueChanged.InvokeAsync("ab"));
        Assert.AreNotSame(given, value);
        Assert.AreEqual(before, BitDataGridFilter.ToJson(given));
        builder.Render(p => p.Add(c => c.Value, value));
        Assert.AreSame(text, builder.FindComponent<BitTextField>().Instance);

        // Another instance is another filter, and none is an empty one.
        builder.Render(p => p.Add(c => c.Value, given));
        Assert.AreEqual("a", builder.FindComponent<BitTextField>().Instance.Value);
        builder.Render(p => p.Add(c => c.Value, null));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-cnd").Count);
    }

    [TestMethod]
    public async Task AValueWithNoWayToHearOfItsChanges_StaysAsItIs()
    {
        var builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Value, All(Where("Name", BitDataGridFilterOperator.Contains, "a"))));

        await ClickAsync(builder.Find(".bit-flb-adc"));
        await PickAsync(builder, "Field", "Price");

        Assert.AreEqual(1, builder.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual("Name", Picker(builder, "Field").Instance.Value);
    }

    [TestMethod]
    public async Task APageRenderedWhileItsCallbackRuns_DoesNotTakeTheChangeBack_ButItsLastWordCounts()
    {
        var given = All(Where("Name", BitDataGridFilterOperator.Contains, "a"));
        var saving = new TaskCompletionSource();
        var builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Value, given).Add(c => c.ValueChanged, _ => saving.Task));

        var change = ClickAsync(builder.Find(".bit-flb-adc"));
        Assert.AreEqual(2, builder.FindAll(".bit-flb-cnd").Count);
        builder.Render(p => p.Add(c => c.Value, given));
        Assert.AreEqual(2, builder.FindAll(".bit-flb-cnd").Count);

        // The page kept the filter it had.
        saving.SetResult();
        await change;
        Assert.AreEqual(1, builder.FindAll(".bit-flb-cnd").Count);
    }

    [TestMethod]
    public async Task AFilterReadFromJson_IsShown_AndRaisedWithTypedValues()
    {
        var json = BitDataGridFilter.ToJson(All(Where("Stock", BitDataGridFilterOperator.Equals, 5), Where("Day", BitDataGridFilterOperator.Equals, new DateOnly(2026, 1, 2))));
        var read = BitDataGridFilter.FromJson(json);
        Assert.IsInstanceOfType<JsonElement>(Leaf(read).Value);

        var builder = RenderBuilder(read);
        Assert.AreEqual(5L, builder.FindComponent<BitNumberField<long?>>().Instance.Value);
        Assert.AreEqual(new DateTime(2026, 1, 2), builder.FindComponent<BitDatePicker>().Instance.Value!.Value.DateTime);

        await PickAsync(builder, "Match", "any");
        Assert.AreEqual(5, Leaf(Last).Value);
        Assert.AreEqual(new DateOnly(2026, 1, 2), Leaf(Last, 1).Value);
    }

    // ------------------------------------------------------------------------------------------------ Problems

    [TestMethod]
    public async Task AProblemIsShown_OnceTheConditionIsLeft_AndGoneOnceItIsFixed()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains)));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-iss").Count);

        // From one control to the next is not leaving it.
        await Condition(builder).FocusOutAsync(new());
        await Condition(builder).FocusInAsync(new());
        await Task.Delay(300);
        Assert.AreEqual(0, builder.FindAll(".bit-flb-iss").Count);

        // Nor is the list one of them opened, which is elsewhere in the page.
        await builder.InvokeAsync(() => Picker(builder, "Operator").Instance.OnOpen.InvokeAsync());
        await Condition(builder).FocusOutAsync(new());
        await Task.Delay(300);
        Assert.AreEqual(0, builder.FindAll(".bit-flb-iss").Count);

        await builder.InvokeAsync(() => Picker(builder, "Operator").Instance.OnClose.InvokeAsync());
        builder.WaitForAssertion(() => Assert.AreEqual("Enter a value.", builder.Find(".bit-flb-iss").TextContent));
        Assert.AreEqual("true", Condition(builder).QuerySelector(".bit-flb-val input")!.GetAttribute("aria-invalid"));

        await builder.InvokeAsync(() => builder.FindComponent<BitTextField>().Instance.ValueChanged.InvokeAsync("a"));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-iss").Count);
    }

    [TestMethod]
    public async Task ValidateAsync_ShowsEveryProblem_AndFocusesTheFirst()
    {
        var builder = RenderBuilder(All(
            Where("Name", BitDataGridFilterOperator.IsEmpty), Where("", BitDataGridFilterOperator.Unspecified), Where("Gone", BitDataGridFilterOperator.Equals, 1),
            Where("Price", BitDataGridFilterOperator.Unspecified), Where("Key", BitDataGridFilterOperator.Equals, "x"), Where("Stock", BitDataGridFilterOperator.In, new List<object?>()), Any()));

        Assert.IsFalse(await builder.Instance.ValidateAsync());

        CollectionAssert.AreEqual(
            new[] { "Choose a field.", "This field is no longer available.", "Choose an operator.", "This value can't be used with the field.", "Add at least one value.", "Add a condition to this group, or remove it." },
            builder.FindAll(".bit-flb-iss").Select(i => i.TextContent).ToArray());
        Assert.AreEqual("6 problems", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
        Context.JSInterop.VerifyFocusAsyncInvoke(1);
        Assert.AreEqual(0, _raised.Count);
        // The tags input is described by the message under the condition.
        var tags = Condition(builder, 5).QuerySelector(".bit-flb-val input")!;
        Assert.AreEqual("true", tags.GetAttribute("aria-invalid"));
        StringAssert.Contains(tags.GetAttribute("aria-describedby"), Condition(builder, 5).QuerySelector(".bit-flb-iss")!.Id);

        await builder.InvokeAsync(() => builder.Instance.ClearAsync());
        Assert.IsTrue(await builder.Instance.ValidateAsync());
        Assert.AreEqual("No problems", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
    }

    // ------------------------------------------------------------------------------------------------ The rest

    [TestMethod]
    public async Task AnEmptyBuilder_SaysSo_ByItsTemplateItsTextItsWordsOrTheLibrarys()
    {
        var builder = RenderBuilder();
        Assert.AreEqual(BitStrings.Current.NoItemsFound, builder.Find(".bit-flb-emp").TextContent.Trim());

        builder.Render(p => p.Add(c => c.Strings, new BitFilterBuilderStrings { EmptyText = "Nothing yet" }));
        Assert.AreEqual("Nothing yet", builder.Find(".bit-flb-emp").TextContent.Trim());
        builder.Render(p => p.Add(c => c.EmptyText, "No conditions").Add(c => c.Classes, new BitFilterBuilderClassStyles { Empty = "mine" }));
        Assert.AreEqual("No conditions", builder.Find(".bit-flb-emp.mine").TextContent.Trim());
        builder.Render(p => p.Add(c => c.EmptyTemplate, "<b>none</b>"));
        Assert.IsNotNull(builder.Find(".bit-flb-emp b"));

        await builder.Instance.AddConditionAsync();
        Assert.AreEqual(0, builder.FindAll(".bit-flb-emp").Count);
    }

    [TestMethod]
    public void MaxDepth_IsWhereAddingGroupsStops_NotWhereAFilterIsCut()
    {
        var builder = RenderBuilder(All(Any(All(Where("Name", BitDataGridFilterOperator.IsEmpty)))), p => p.Add(c => c.MaxDepth, 2));

        Assert.AreEqual(3, builder.FindAll(".bit-flb-grp").Count);
        Assert.AreEqual(1, builder.FindAll(".bit-flb-adg").Count);
        builder.Render(p => p.Add(c => c.MaxDepth, 0));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-adg").Count);
    }

    [TestMethod]
    [DataRow(1, 0)]
    [DataRow(-5, 0)]
    [DataRow(BitDataGridFilter.MaxDepth, BitDataGridFilter.MaxDepth - 1)]
    [DataRow(int.MaxValue, BitDataGridFilter.MaxDepth - 1)]
    public void MaxDepth_StaysWithinWhatAFilterMayHave(int maxDepth, int groupsTakingAGroup)
    {
        var deepest = All(Where("Name", BitDataGridFilterOperator.IsEmpty));
        for (var depth = 1; depth < BitDataGridFilter.MaxDepth; depth++) deepest = All(deepest);

        var builder = RenderBuilder(deepest, p => p.Add(c => c.MaxDepth, maxDepth));

        Assert.AreEqual(BitDataGridFilter.MaxDepth, builder.FindAll(".bit-flb-grp").Count);
        Assert.AreEqual(groupsTakingAGroup, builder.FindAll(".bit-flb-adg").Count);
        // A condition can be added to every group there is, however deep.
        Assert.AreEqual(BitDataGridFilter.MaxDepth, builder.FindAll(".bit-flb-adc").Count);
    }

    [TestMethod]
    public async Task MaxDepthRaised_LetsGroupsNestDeeper()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.IsEmpty)), p => p.Add(c => c.MaxDepth, 1));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-adg").Count);

        builder.Render(p => p.Add(c => c.MaxDepth, 2));
        await ClickAsync(builder.Find(".bit-flb-adg"));

        Assert.AreEqual(1, builder.FindAll(".bit-flb-nst").Count);
        // The group just added is as deep as one may be.
        Assert.AreEqual(1, builder.FindAll(".bit-flb-adg").Count);
    }

    // ------------------------------------------------------------------------------------------------ Negation

    [TestMethod]
    public async Task ShowNegate_OffersNoneAndNotAllToEveryGroup()
    {
        var builder = RenderBuilder(All(Any(Where("Name", BitDataGridFilterOperator.IsEmpty))), p => p.Add(c => c.ShowNegate, true));

        CollectionAssert.AreEqual(new[] { "All", "Any", "None", "Not all" }, Texts(Picker(builder, "Match")));
        CollectionAssert.AreEqual(new[] { "All", "Any", "None", "Not all" }, Texts(Picker(builder, "Match", 1)));

        await PickAsync(builder, "Match", "none");
        Assert.IsTrue(Last.Negated);
        Assert.AreEqual(BitDataGridFilterLogic.Or, Last.Logic);
        Assert.AreEqual("None of the following conditions", builder.Find(".bit-flb-otm").GetAttribute("aria-label"));
        await PickAsync(builder, "Match", "all");
        Assert.IsFalse(Last.Negated);

        // Turned off, only a group that is negated still offers them.
        await PickAsync(builder, "Match", "notall", 1);
        builder.Render(p => p.Add(c => c.ShowNegate, false));
        CollectionAssert.AreEqual(new[] { "All", "Any" }, Texts(Picker(builder, "Match")));
        CollectionAssert.AreEqual(new[] { "All", "Any", "None", "Not all" }, Texts(Picker(builder, "Match", 1)));
    }

    // ------------------------------------------------------------------------------------------------ Presets

    private static Task PickPresetAsync(IRenderedComponent<BitFilterBuilder> builder, int index)
    {
        var menu = builder.FindComponent<BitMenuButton<BitMenuButtonItem>>().Instance;
        return builder.InvokeAsync(() => menu.OnClick.InvokeAsync(menu.Items.ElementAt(index)));
    }

    [TestMethod]
    public async Task APresetPicked_ReplacesTheWholeFilterWithACopyOfIt()
    {
        var cheap = Any(Where("Price", BitDataGridFilterOperator.LessThan, 100m), All(Where("Name", BitDataGridFilterOperator.Contains, "a")));
        cheap.Negated = true;
        BitFilterBuilderPreset[] presets = [new() { Name = "Cheap", Filter = cheap }, null!, new() { Filter = cheap }, new() { Name = "Everything" }];
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.IsEmpty)), p => p.Add(c => c.Presets, presets));

        var menu = builder.FindComponent<BitMenuButton<BitMenuButtonItem>>();
        // One that is not there and one without a name are not listed.
        CollectionAssert.AreEqual(new[] { "Cheap", "Everything" }, menu.Instance.Items.Select(i => i.Text).ToArray());

        await PickPresetAsync(builder, 0);
        Assert.AreEqual(1, _raised.Count);
        Assert.AreNotSame(cheap, Last);
        Assert.AreEqual(BitDataGridFilter.ToJson(cheap), BitDataGridFilter.ToJson(Last));
        Assert.AreEqual(2, builder.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual("Cheap applied", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
        // The menu is the one it was, which the focus goes back to.
        Assert.AreSame(menu.Instance, builder.FindComponent<BitMenuButton<BitMenuButtonItem>>().Instance);

        // What is changed from there on is the filter, never the preset.
        await PickAsync(builder, "Operator", "Equals");
        Assert.AreEqual(BitDataGridFilterOperator.LessThan, Leaf(cheap).Operator);
        Assert.AreEqual(BitDataGridFilterOperator.Equals, Leaf(Last).Operator);

        await PickPresetAsync(builder, 1);
        Assert.AreEqual(0, Last.Children.Count);
        Assert.IsFalse(Last.Negated);
        Assert.AreEqual(BitDataGridFilterLogic.And, Last.Logic);
        Assert.AreEqual(1, builder.FindAll(".bit-flb-emp").Count);
    }

    [TestMethod]
    public async Task ThePresets_AreReadAsTheyArePicked_AndDrawnAgainOnlyWhenTheirNamesChange()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains, "a")), p => p.Add(c => c.Presets, Of("One", 1m)));
        var text = builder.FindComponent<BitTextField>();
        var drawn = text.RenderCount;

        // A list written inline is a new one each time the page renders.
        builder.Render(p => p.Add(c => c.Presets, Of("One", 2m)));
        Assert.AreEqual(drawn, text.RenderCount);
        await PickPresetAsync(builder, 0);
        Assert.AreEqual(2m, Leaf(Last).Value);

        builder.Render(p => p.Add(c => c.Presets, Of("Two", 2m)));
        Assert.AreEqual("Two", builder.FindComponent<BitMenuButton<BitMenuButtonItem>>().Instance.Items.Single().Text);
        builder.Render(p => p.Add(c => c.Presets, []));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-prs").Count);

        static BitFilterBuilderPreset[] Of(string name, decimal price) => [new() { Name = name, Filter = All(Where("Price", BitDataGridFilterOperator.Equals, price)) }];
    }

    [TestMethod]
    public async Task APresetPicked_IsTakenBackWhereThePageKeepsItsValue_AndTheRoomLeftFollowsIt()
    {
        var full = All([.. Enumerable.Range(0, BitDataGridFilter.MaxNodes - 1).Select(_ => Where("Name", BitDataGridFilterOperator.IsEmpty))]);
        BitFilterBuilderPreset[] presets = [new() { Name = "None" }, new() { Name = "Full", Filter = full }];

        var kept = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Presets, presets).Add(c => c.Value, All(Where("Name", BitDataGridFilterOperator.IsEmpty))));
        await PickPresetAsync(kept, 0);
        Assert.AreEqual(1, kept.FindAll(".bit-flb-cnd").Count);

        var builder = RenderBuilder(null, p => p.Add(c => c.Presets, presets));
        await PickPresetAsync(builder, 1);
        Assert.AreEqual("true", builder.Find(".bit-flb-adc").GetAttribute("aria-disabled"));
        await PickPresetAsync(builder, 0);
        Assert.IsNull(builder.Find(".bit-flb-adc").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public async Task APresetPicked_IsTheOneClicked_WhereThePageListsOthersMeanwhile()
    {
        var builder = RenderBuilder(null, p => p.Add(c => c.Presets, [Of("One", 1m), Of("Two", 2m)]));
        var menu = builder.FindComponent<BitMenuButton<BitMenuButtonItem>>().Instance;
        var one = menu.Items.First();

        // Listed in another place, it is still the one that was clicked.
        builder.Render(p => p.Add(c => c.Presets, [Of("Two", 2m), Of("One", 1m)]));
        await builder.InvokeAsync(() => menu.OnClick.InvokeAsync(one));
        Assert.AreEqual(1m, Leaf(Last).Value);

        // Gone, or no longer the only one of its name, nothing is picked in its place.
        builder.Render(p => p.Add(c => c.Presets, [Of("Two", 2m)]));
        await builder.InvokeAsync(() => menu.OnClick.InvokeAsync(one));
        builder.Render(p => p.Add(c => c.Presets, [Of("One", 3m), Of("One", 4m)]));
        await builder.InvokeAsync(() => menu.OnClick.InvokeAsync(one));
        Assert.AreEqual(1, _raised.Count);

        // Two of one name are told apart by the item clicked.
        await PickPresetAsync(builder, 1);
        Assert.AreEqual(4m, Leaf(Last).Value);

        static BitFilterBuilderPreset Of(string name, decimal price) => new() { Name = name, Filter = All(Where("Price", BitDataGridFilterOperator.Equals, price)) };
    }

    [TestMethod]
    public async Task APresetPicked_IsSaidToBeApplied_OnlyOnceThePageHasTakenIt()
    {
        var given = All(Where("Name", BitDataGridFilterOperator.IsEmpty));
        BitFilterBuilderPreset[] presets = [new() { Name = "Everything" }];

        // A Value with no way to hear of its changes.
        var kept = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Presets, presets).Add(c => c.Value, given));
        await PickPresetAsync(kept, 0);
        Assert.AreEqual("", Said(kept));

        // A page that takes its time, and then keeps the filter it had, puts a copy in its place, or takes it.
        Assert.AreEqual("", await PickAsync(_ => given));
        Assert.AreEqual("Everything applied", await PickAsync(BitDataGridFilter.Clone));
        Assert.AreEqual("Everything applied", await PickAsync(f => f));

        static string Said(IRenderedComponent<BitFilterBuilder> builder) => builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0');

        async Task<string> PickAsync(Func<BitDataGridFilterGroup, BitDataGridFilterGroup?> answer)
        {
            var saving = new TaskCompletionSource();
            BitDataGridFilterGroup? raised = null;
            var builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Presets, presets).Add(c => c.Value, given)
                .Add(c => c.ValueChanged, f => { raised = f; return saving.Task; }));

            var pick = PickPresetAsync(builder, 0);
            Assert.AreEqual(0, builder.FindAll(".bit-flb-cnd").Count);
            Assert.AreEqual("", Said(builder));

            builder.Render(p => p.Add(c => c.Value, answer(raised!)));
            saving.SetResult();
            await pick;
            return Said(builder);
        }
    }

    [TestMethod]
    [DataRow(".bit-flb-adc", "Condition added")]
    [DataRow(".bit-flb-adg", "Group added")]
    [DataRow(".bit-flb-cnd .bit-flb-rem", "Condition removed")]
    [DataRow(".bit-flb-nst > .bit-flb-ghd .bit-flb-rem", "Group removed")]
    [DataRow(null, "All conditions removed")]
    public async Task AChange_IsSaid_OnlyOnceThePageHasTakenIt(string? button, string words)
    {
        var given = All(Where("Name", BitDataGridFilterOperator.IsEmpty), Any(Where("Name", BitDataGridFilterOperator.IsEmpty)));

        // A Value with no way to hear of its changes.
        var kept = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Value, given));
        await ChangeAsync(kept);
        Assert.AreEqual("", Said(kept));

        // A page that takes its time, and then keeps the filter it had, or takes the new one.
        Assert.AreEqual("", await AnswerAsync(_ => given));
        Assert.AreEqual(words, await AnswerAsync(f => f));

        static string Said(IRenderedComponent<BitFilterBuilder> builder) => builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0');

        Task ChangeAsync(IRenderedComponent<BitFilterBuilder> builder) => button is null ? builder.Instance.ClearAsync() : ClickAsync(builder.Find(button));

        async Task<string> AnswerAsync(Func<BitDataGridFilterGroup, BitDataGridFilterGroup> answer)
        {
            var saving = new TaskCompletionSource();
            BitDataGridFilterGroup? raised = null;
            var builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.Fields, Fields).Add(c => c.Value, given)
                .Add(c => c.ValueChanged, f => { raised = f; return saving.Task; }));

            var change = ChangeAsync(builder);
            Assert.AreEqual("", Said(builder));

            builder.Render(p => p.Add(c => c.Value, answer(raised!)));
            saving.SetResult();
            await change;
            return Said(builder);
        }
    }

    [TestMethod]
    public async Task AChange_IsNotSaid_WhereThePageKeepsItsFilterAtOnce()
    {
        var page = RenderComponent<KeepingPage>();

        await page.Find(".bit-flb-adc").ClickAsync(new());
        Assert.AreEqual(1, page.Instance.Changes);
        Assert.AreEqual(1, page.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual("", page.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));

        page.Instance.Takes = true;
        await page.Find(".bit-flb-adc").ClickAsync(new());
        Assert.AreEqual(2, page.FindAll(".bit-flb-cnd").Count);
        Assert.AreEqual("Condition added", page.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
    }

    // A page that hears of each change and answers it at once, within the event that made it.
    private sealed class KeepingPage : ComponentBase
    {
        private BitDataGridFilterGroup? _filter = All(Where("Name", BitDataGridFilterOperator.IsEmpty));

        public int Changes { get; private set; }
        public bool Takes { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitFilterBuilder>(0);
            builder.AddComponentParameter(1, nameof(BitFilterBuilder.Fields), Fields);
            builder.AddComponentParameter(2, nameof(BitFilterBuilder.Value), _filter);
            builder.AddComponentParameter(3, nameof(BitFilterBuilder.ValueChanged), EventCallback.Factory.Create<BitDataGridFilterGroup?>(this, filter =>
            {
                Changes++;
                if (Takes) _filter = filter;
            }));
            builder.CloseComponent();
        }
    }

    [TestMethod]
    public async Task AFormatThatIsNotOne_GivesWayToTheEnglishWords()
    {
        var strings = new BitFilterBuilderStrings { PresetAppliedFormat = "{0 appliqué", ConditionLabelFormat = "Condition {2}", ProblemsFormat = "{" };
        var builder = RenderBuilder(null, p => p.Add(c => c.Strings, strings).Add(c => c.Presets, [new() { Name = "Two", Filter = All(Where("", default), Where("", default)) }]));

        await PickPresetAsync(builder, 0);
        Assert.AreEqual(1, _raised.Count);
        Assert.AreEqual("Two applied", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
        Assert.AreEqual("Condition 1 of 2", Condition(builder).GetAttribute("aria-label"));

        await builder.Instance.ValidateAsync();
        Assert.AreEqual("2 problems", builder.Find(".bit-flb-liv").TextContent.Trim('\u00A0'));
    }

    [TestMethod]
    public void TheButtonOfThePresets_IsInTheHeaderOfTheOutermostGroupAlone_AndNeutral()
    {
        var builder = RenderBuilder(All(Any(Where("Name", BitDataGridFilterOperator.IsEmpty))), p => p
            .Add(c => c.Presets, [new() { Name = "Everything" }])
            .Add(c => c.Strings, new BitFilterBuilderStrings { Presets = "Filtres" })
            .Add(c => c.Classes, new BitFilterBuilderClassStyles { Presets = "mine" }));

        var button = builder.FindAll(".bit-flb-prs").Single();
        Assert.IsNotNull(builder.Find(".bit-flb-otm > .bit-flb-ghd .bit-flb-prs.mine.bit-mnb-dft-ter"));
        StringAssert.Contains(button.TextContent, "Filtres");
        // Never a Color, which would win over the app's own variables of BitMenuButton.
        Assert.IsNull(builder.FindComponent<BitMenuButton<BitMenuButtonItem>>().Instance.Color);
    }

    // ------------------------------------------------------------------------------------------------ Read-only, the summary

    [TestMethod]
    public async Task AReadOnlyBuilder_ShowsTheFilter_AndChangesNothing()
    {
        BitDataGridFilterGroup filter = All(
            Where("Name", BitDataGridFilterOperator.Contains, "a"), Where("Price", BitDataGridFilterOperator.Equals, 1m), Where("Stock", BitDataGridFilterOperator.Equals, 1), Where("Rate", BitDataGridFilterOperator.Equals, 1d),
            Where("Created", BitDataGridFilterOperator.Between, new DateTime?[] { new(2026, 1, 2), null }), Where("Opens", BitDataGridFilterOperator.Equals, new TimeOnly(8, 0)), Where("Active", BitDataGridFilterOperator.Equals, true),
            Where("Level", BitDataGridFilterOperator.Equals, Level.Low), Where("Level", BitDataGridFilterOperator.In, new[] { Level.Low }), Where("Price", BitDataGridFilterOperator.In, new[] { 1m }), Any(Where("Name", BitDataGridFilterOperator.IsEmpty)));
        var builder = RenderBuilder(filter, p => p.Add(c => c.ReadOnly, true).Add(c => c.Presets, [new() { Name = "Everything" }]));

        Assert.AreEqual(0, builder.FindAll(".bit-flb-adc, .bit-flb-adg, .bit-flb-rem, .bit-flb-prs, .bit-flb-act").Count);
        // Every control of every kind of editor says so, and none of them is disabled.
        Assert.IsTrue(builder.FindComponents<BitDropdown<BitDropdownItem<string>, string>>().All(c => c.Instance is { ReadOnly: true, Disabled: false }));
        Assert.IsTrue(builder.FindComponents<BitTextField>().All(c => c.Instance.ReadOnly));
        Assert.IsTrue(builder.FindComponent<BitNumberField<decimal?>>().Instance.ReadOnly);
        Assert.IsTrue(builder.FindComponent<BitNumberField<long?>>().Instance.ReadOnly);
        Assert.IsTrue(builder.FindComponent<BitNumberField<double?>>().Instance.ReadOnly);
        Assert.IsTrue(builder.FindComponents<BitDatePicker>().All(c => c.Instance is { ReadOnly: true, ShowClearButton: false }));
        Assert.AreEqual(3, builder.FindComponents<BitTimePicker>().Count(c => c.Instance.ReadOnly));
        Assert.IsTrue(builder.FindComponent<BitTagsInput>().Instance.ReadOnly);

        // What a control still sends, one of the app's own or a value typed just before, is not taken.
        await PickAsync(builder, "Field", "Price");
        await PickAsync(builder, "Operator", "IsEmpty");
        await PickAsync(builder, "Match", "any");
        await builder.InvokeAsync(() => builder.FindComponent<BitTextField>().Instance.ValueChanged.InvokeAsync("b"));
        await builder.Instance.AddConditionAsync();
        await builder.Instance.ClearAsync();
        Assert.AreEqual(0, _raised.Count);

        builder.Render(p => p.Add(c => c.ReadOnly, false));
        Assert.AreEqual(1, builder.FindAll(".bit-flb-prs").Count);
        Assert.IsFalse(builder.FindComponent<BitTextField>().Instance.ReadOnly);
    }

    [TestMethod]
    public async Task AReadOnlyBuilder_ShowsWhatIsWrongOnlyWhenAsked_AndFocusesWhatItHas()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains)), p => p.Add(c => c.ReadOnly, true));

        await Condition(builder).FocusOutAsync(new());
        await Task.Delay(400);
        Assert.AreEqual(0, builder.FindAll(".bit-flb-iss").Count);
        Assert.IsFalse(await builder.Instance.ValidateAsync());
        Assert.AreEqual(1, builder.FindAll(".bit-flb-iss").Count);

        // With no condition and no button that adds one, the focus goes to how the group matches.
        var empty = RenderBuilder(null, p => p.Add(c => c.ReadOnly, true));
        await empty.InvokeAsync(async () => await empty.Instance.FocusAsync());
        var focused = (ElementReference)Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"][^1].Arguments[0]!;
        Assert.AreEqual(Picker(empty, "Match").Instance.InputElement.Id, focused.Id);
    }

    [TestMethod]
    public void AnEditorOfTheApp_IsToldTheBuilderIsReadOnly()
    {
        BitFilterBuilderValueContext? given = null;
        var editors = new Dictionary<string, RenderFragment<BitFilterBuilderValueContext>> { ["text"] = context => _ => given = context };

        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains, "a")), p => p.Add(c => c.ValueEditors, editors));
        Assert.IsFalse(given!.ReadOnly);
        builder.Render(p => p.Add(c => c.ReadOnly, true));
        Assert.IsTrue(given.ReadOnly);
    }

    [TestMethod]
    public async Task ShowSummary_WritesTheFilterOutUnderTheBuilder_AndStillDescribesIt()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains, "a")), p => p.Add(c => c.Id, "flb").Add(c => c.Classes, new BitFilterBuilderClassStyles { Summary = "mine" }));
        Assert.AreEqual(0, builder.FindAll(".bit-flb-sum").Count);
        Assert.IsNull(builder.Find(".bit-flb-dsc").ClassList.FirstOrDefault(c => c == "mine"));

        builder.Render(p => p.Add(c => c.ShowSummary, true));
        // One sentence, seen and heard: the same element describes the outermost group.
        Assert.AreEqual(0, builder.FindAll(".bit-flb-dsc").Count);
        var summary = builder.Find(".bit-flb-sum.mine");
        Assert.AreEqual(summary.Id, builder.Find(".bit-flb-otm").GetAttribute("aria-describedby"));
        Assert.AreEqual("Name contains \u201Ca\u201D", summary.TextContent);

        await builder.InvokeAsync(() => builder.FindComponent<BitTextField>().Instance.ValueChanged.InvokeAsync("b"));
        Assert.AreEqual("Name contains \u201Cb\u201D", builder.Find(".bit-flb-sum").TextContent);
        await builder.Instance.ClearAsync();
        Assert.AreEqual(0, builder.FindAll(".bit-flb-sum").Count);
    }

    [TestMethod]
    public async Task AFilterOfAsManyPartsAsItMayHave_TakesNoMore()
    {
        var full = All([.. Enumerable.Range(0, BitDataGridFilter.MaxNodes - 1).Select(_ => Where("Name", BitDataGridFilterOperator.IsEmpty))]);
        var builder = RenderBuilder(full);

        Assert.AreEqual("true", builder.Find(".bit-flb-adc").GetAttribute("aria-disabled"));
        await builder.Instance.AddConditionAsync();
        Assert.AreEqual(0, _raised.Count);
    }

    [TestMethod]
    public async Task TheAddButtonsOfEveryGroup_FollowTheRoomLeft()
    {
        var full = All(Any(Where("Name", BitDataGridFilterOperator.IsEmpty)), Any([.. Enumerable.Range(0, BitDataGridFilter.MaxNodes - 4).Select(_ => Where("Name", BitDataGridFilterOperator.IsEmpty))]));
        var builder = RenderBuilder(full);
        CollectionAssert.AreEqual(new[] { true, true, true }, Disabled(".bit-flb-adc"));

        // Room for a condition, and none yet for a group with one in it.
        await ClickAsync(Condition(builder, 1).QuerySelector(".bit-flb-rem")!);
        CollectionAssert.AreEqual(new[] { false, false, false }, Disabled(".bit-flb-adc"));
        CollectionAssert.AreEqual(new[] { true, true, true }, Disabled(".bit-flb-adg"));
        await ClickAsync(Condition(builder, 1).QuerySelector(".bit-flb-rem")!);
        CollectionAssert.AreEqual(new[] { false, false, false }, Disabled(".bit-flb-adg"));

        await ClickAsync(builder.FindAll(".bit-flb-adg")[1]);
        CollectionAssert.AreEqual(new[] { true, true, true, true }, builder.FindAll(".bit-flb-adc").Select(b => b.GetAttribute("aria-disabled") == "true").ToArray());

        bool[] Disabled(string button) => [.. builder.FindAll(button).Select(b => b.GetAttribute("aria-disabled") == "true")];
    }

    [TestMethod]
    public void AnIdChanged_IsFollowedByWhatPointsAtIt()
    {
        var builder = RenderBuilder(All(Where("Price", BitDataGridFilterOperator.Equals, 3m)));

        builder.Render(p => p.Add(c => c.Id, "products"));

        Assert.AreEqual("products-dsc", builder.Find(".bit-flb-dsc").Id);
        Assert.AreEqual("products-dsc", builder.Find(".bit-flb-otm").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public async Task ADisabledBuilder_DisablesEveryControl_AndItsMethodsDoNothing()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains, "a"), Any(Where("Created", BitDataGridFilterOperator.Equals))), p => p.Add(c => c.Disabled, true).Add(c => c.Presets, [new() { Name = "Everything" }]));

        Assert.IsTrue(builder.FindAll("button").All(b => b.GetAttribute("aria-disabled") == "true"));
        // The search box is in the field picker's closed list, which a disabled picker never opens.
        Assert.IsTrue(builder.FindAll("input:not([type=hidden]):not(.bit-drp-sin)").All(b => b.HasAttribute("disabled")));
        Assert.IsTrue(builder.FindAll("[role=combobox]").All(b => b.GetAttribute("aria-disabled") == "true"));

        await builder.Instance.AddConditionAsync();
        await builder.Instance.ClearAsync();
        await PickPresetAsync(builder, 0);
        Assert.AreEqual(0, _raised.Count);
    }

    [TestMethod]
    public void EachPart_IsNamedForScreenReaders_AndTheWholeIsDescribed()
    {
        var builder = RenderBuilder(All(Where("Price", BitDataGridFilterOperator.GreaterThan, 3m), Any(Where("Created", BitDataGridFilterOperator.GreaterThanOrEqual, new DateTime(2026, 1, 2)), Where("Name", BitDataGridFilterOperator.IsEmpty))));

        CollectionAssert.AreEqual(
            new[] { "All of the following conditions", "Condition 1 of 1", "Group at level 2: Any of the following conditions", "Condition 1 of 2", "Condition 2 of 2" },
            builder.FindAll("[role=group]").Select(g => g.GetAttribute("aria-label")).ToArray());
        var root = builder.Find(".bit-flb-otm");
        var date = new DateTime(2026, 1, 2).ToString("d", CultureInfo.CurrentCulture);
        Assert.AreEqual($"Price is greater than 3 and (Created is on or after {date} or Name is blank)", builder.Find($"#{root.GetAttribute("aria-describedby")}").TextContent);

        builder.Render(p => p.Add(c => c.AriaLabel, "Products"));
        Assert.AreEqual("Products", builder.Find(".bit-flb-otm").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BuilderWithoutFieldsOrWithBrokenOnes_IsDrawn()
    {
        var builder = RenderComponent<BitFilterBuilder>(p => p.Add(c => c.DefaultValue, new BitDataGridFilterGroup { Children = [null!, Where(null!, (BitDataGridFilterOperator)99, new object())] }));
        Assert.AreEqual(1, builder.FindAll(".bit-flb-cnd").Count);

        builder.Render(p => p.Add(c => c.Fields, [null!, new() { Id = "" }, new() { Id = "a", Operators = [] }, new() { Id = "b", Options = [null!, new()] }]));
        Assert.AreEqual(1, builder.FindAll(".bit-flb-cnd").Count);
    }

    [TestMethod]
    public async Task AChange_DrawsAgainItsOwnConditionAlone()
    {
        var builder = RenderBuilder(All(
            Where("Name", BitDataGridFilterOperator.Contains, "a"), Any(Where("Price", BitDataGridFilterOperator.Equals, 1m)), Where("Name", BitDataGridFilterOperator.Contains, "b")));
        var number = builder.FindComponent<BitNumberField<decimal?>>();
        var texts = builder.FindComponents<BitTextField>();
        var (numberDrawn, otherDrawn) = (number.RenderCount, texts[1].RenderCount);

        await builder.InvokeAsync(() => texts[0].Instance.ValueChanged.InvokeAsync("ab"));
        // A page binding the filter hands its parameters again, the fields in a new list.
        builder.Render(p => p.Add(c => c.Fields, [.. Fields]));

        Assert.AreEqual(numberDrawn, number.RenderCount);
        Assert.AreEqual(otherDrawn, texts[1].RenderCount);

        builder.Render(p => p.Add(c => c.Strings, new BitFilterBuilderStrings { ValueLabel = "Valeur" }));
        Assert.AreEqual("Valeur", number.Instance.AriaLabel);
    }

    [TestMethod]
    public async Task InALargeFilter_AChangeDrawsItsConditionAndTheHeadersAroundItAlone()
    {
        // 50 conditions in 10 groups, the outermost one included.
        BitDataGridFilterDescriptor[] Five(int i) => [.. Enumerable.Range(0, 5).Select(k => Where("Price", BitDataGridFilterOperator.LessThan, i * 10m + k))];
        BitDataGridFilterNode[] groups = [.. Enumerable.Range(1, 9).Select(i => Any(Five(i)))];
        var builder = RenderBuilder(All([.. Five(0), .. groups]));
        var numbers = builder.FindComponents<BitNumberField<decimal?>>();
        Assert.AreEqual(50, numbers.Count);

        using var log = RenderLog.Start(Renderer, builder);
        await builder.InvokeAsync(() => numbers[12].Instance.ValueChanged.InvokeAsync(500m));
        // The page that binds the filter renders the builder once more.
        builder.Render(p => p.Add(c => c.Fields, [.. Fields]));

        Assert.AreEqual(500m, Leaf((BitDataGridFilterGroup)Last.Children[6], 2).Value);
        // The condition, its group and the outermost one, of 60 parts.
        Assert.AreEqual(60, log.Instances(typeof(_BitFilterBuilderGate)));
        Assert.AreEqual(3, log.Of<_BitFilterBuilderGate>());
        CollectionAssert.AreEqual(new[] { 12 }, Enumerable.Range(0, 50).Where(i => log.OwnRenders(numbers[i].Instance) > 0).ToArray());
        Assert.AreEqual(1, log.OwnRenders(numbers[12].Instance));
        // How each of the two groups matches, and the condition's field and operator.
        Assert.AreEqual(4, log.Of<BitDropdown<BitDropdownItem<string>, string>>());
    }

    [TestMethod]
    public async Task AGroupWithNothingInIt_IsDescribedByWhatIsWrongWithIt()
    {
        var builder = RenderBuilder(All(Where("Name", BitDataGridFilterOperator.Contains, "a"), Any()));
        Assert.IsNull(builder.Find(".bit-flb-nst").GetAttribute("aria-describedby"));

        Assert.IsFalse(await builder.InvokeAsync(builder.Instance.ValidateAsync));
        var issue = builder.Find(".bit-flb-nst .bit-flb-iss");
        Assert.AreEqual("Add a condition to this group, or remove it.", issue.TextContent);
        Assert.AreEqual(issue.Id, builder.Find(".bit-flb-nst").GetAttribute("aria-describedby"));

        await ClickAsync(builder.Find(".bit-flb-nst .bit-flb-adc"));
        Assert.IsNull(builder.Find(".bit-flb-nst").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void OptionsLoadedIntoAFieldLater_AreListed()
    {
        var field = new BitDataGridFilterField { Id = "City", ValueType = typeof(int) };
        BitDataGridFilterField[] fields = [field];
        var builder = RenderBuilder(All(Where("City", BitDataGridFilterOperator.Equals, 1)), fields: fields);
        Assert.AreEqual(1, builder.FindComponents<BitNumberField<long?>>().Count);

        field.Options = [new() { Text = "Rome", Value = 1 }];
        builder.Render(p => p.Add(c => c.Fields, fields));
        CollectionAssert.AreEqual(new[] { "Rome" }, Texts(Picker(builder, "Value")));
    }
}
