using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.Dropdown;

/// <summary>
/// Covers the BitDropdownParams without type arguments: that it reaches every dropdown whatever its own, and how what it
/// sets is merged with the BitDropdownParams of a dropdown's type arguments, on one BitParams and across nested ones.
/// </summary>
[TestClass]
public class BitDropdownGeneralParamsTests : BunitTestContext
{
    private enum Province { Fars, Gilan }

    private sealed class AppDropdownParams : BitDropdownParams { }

    private sealed class AppStringDropdownParams : BitDropdownParams<BitDropdownItem<string>, string> { }

    // Without a public parameterless constructor, so a BitParams cannot copy it and uses it as is.
    private sealed class BrandDropdownParams(string brand) : BitDropdownParams
    {
        public string Brand { get; } = brand;
    }

    // What reads an item or a value, and so needs the type arguments.
    private static readonly string[] _typedOnly =
    [
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.DynamicValueGenerator),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.ExistsSelectedItemFunction),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.FindItemFunction),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.Items),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.ItemsProvider),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.NameSelectors),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.SearchFunction),
        nameof(BitDropdownParams<BitDropdownItem<string>, string>.ValueComparer),
    ];

    [TestInitialize]
    public void UseLooseInterop() => Context.JSInterop.Mode = JSRuntimeMode.Loose;



    [TestMethod]
    public void GeneralParamsShouldReachDropdownsOfEveryTypeArgument()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitDropdownParams { Classes = new() { Callout = "my-menu" }, Size = BitSize.Large }]);
            parameters.AddChildContent(builder =>
            {
                AddDropdown<string>(builder);
                AddDropdown<Province>(builder);
                AddDropdown<int?>(builder);
            });
        });

        Assert.AreEqual(3, component.FindAll(".bit-drp.bit-drp-lg").Count);
        Assert.AreEqual(3, component.FindAll(".my-menu").Count);
    }

    [TestMethod]
    public void GeneralParamsThatCannotBeCopiedShouldReachTheDropdownsWhenChangedInPlace()
    {
        var brand = new BrandDropdownParams("app") { Placeholder = "first" };
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [brand]);
            parameters.Add(p => p.ChildContent, AddDropdownWithItems);
        });

        Assert.AreEqual("first", Dropdown<string>(component).Placeholder);

        brand.Placeholder = "second";

        SetParameters(component, brand);

        Assert.AreEqual("second", Dropdown<string>(component).Placeholder);
    }

    [TestMethod]
    public void GeneralParamsShouldCarryEveryParameterThatDoesNotDependOnTheTypeArguments()
    {
        var typed = Writable(typeof(BitDropdownParams<BitDropdownItem<string>, string>)).Where(p => _typedOnly.Contains(p.Key) is false).Select(p => $"{p.Value} {p.Key}");
        var general = Writable(typeof(BitDropdownParams)).Select(p => $"{p.Value} {p.Key}");

        CollectionAssert.AreEquivalent(typed.ToArray(), general.ToArray());
        Assert.AreEqual(BitDropdownParams<BitDropdownItem<string>, string>.ParamName, BitDropdownParams.ParamName);

        static Dictionary<string, Type> Writable(Type type) => type.GetProperties().Where(p => p.CanWrite).ToDictionary(p => p.Name, p => p.PropertyType);
    }

    [TestMethod]
    public void EveryValueOfTheGeneralParamsShouldReachTheDropdown()
    {
        foreach (var property in typeof(BitDropdownParams).GetProperties().Where(p => p.CanWrite))
        {
            var general = new BitDropdownParams();
            var value = Sample(property.PropertyType);

            property.SetValue(general, value);

            var cascaded = Dropdown<string>(RenderNested([general])).CascadingParameters!;
            var taken = cascaded.GetType().GetProperty(property.Name)!.GetValue(cascaded);

            if (value is Dictionary<string, object> attributes)
            {
                CollectionAssert.AreEquivalent(attributes, (Dictionary<string, object>?)taken, property.Name);
            }
            else
            {
                Assert.AreEqual(value, taken, property.Name);
            }
        }

        static object Sample(Type type)
        {
            type = Nullable.GetUnderlyingType(type) ?? type;

            if (type == typeof(string)) return "sample";
            if (type == typeof(bool)) return true;
            if (type == typeof(int)) return 7;
            if (type.IsEnum) return Enum.GetValues(type).GetValue(1)!;
            if (type == typeof(Dictionary<string, object>)) return new Dictionary<string, object> { ["data-sample"] = "yes" };
            if (type.IsArray) return Array.CreateInstance(type.GetElementType()!, 1);

            return Activator.CreateInstance(type)!;
        }
    }

    [TestMethod,
     DataRow(true),
     DataRow(false)
    ]
    public void TypedParamsOfTheSameBitParamsShouldWinWhereverEachIsListed(bool generalFirst)
    {
        var general = new BitDropdownParams { Color = BitColor.Error, Size = BitSize.Large };
        var typed = new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success };

        var component = RenderNested(generalFirst ? [general, typed] : [typed, general]);

        var strings = Dropdown<string>(component);
        Assert.AreEqual(BitColor.Success, strings.Color);
        Assert.AreEqual(BitSize.Large, strings.Size);
        Assert.AreEqual(BitColor.Error, Dropdown<Province>(component).Color);
    }

    [TestMethod]
    public void NestedGeneralParamsShouldWinOverTheTypedOnesAround()
    {
        var component = RenderNested(
            [new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success, Placeholder = "outer" }],
            [new BitDropdownParams { Color = BitColor.Error }]);

        var strings = Dropdown<string>(component);
        Assert.AreEqual(BitColor.Error, strings.Color);
        Assert.AreEqual("outer", strings.Placeholder);
    }

    [TestMethod]
    public void NestedTypedParamsShouldRefineTheGeneralOnesAround()
    {
        var component = RenderNested(
            [new BitDropdownParams { Color = BitColor.Error, Placeholder = "outer" }],
            [new BitButtonParams()],
            [new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success }]);

        var strings = Dropdown<string>(component);
        Assert.AreEqual(BitColor.Success, strings.Color);
        Assert.AreEqual("outer", strings.Placeholder);

        var provinces = Dropdown<Province>(component);
        Assert.AreEqual(BitColor.Error, provinces.Color);
        Assert.AreEqual("outer", provinces.Placeholder);
    }

    [TestMethod]
    public void AnIsolatedBitParamsShouldHideTheGeneralParamsAround()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitDropdownParams { Placeholder = "outer", Color = BitColor.Error }]);
            parameters.AddChildContent<BitParams>(inner =>
            {
                inner.Add(p => p.Isolated, true);
                inner.Add(p => p.Parameters, [new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success }]);
                inner.AddChildContent(AddBoth);
            });
        });

        Assert.AreEqual(BitColor.Success, Dropdown<string>(component).Color);
        Assert.IsNull(Dropdown<string>(component).Placeholder);
        Assert.IsNull(Dropdown<Province>(component).CascadingParameters);
    }

    [TestMethod]
    public void TheDropdownsOwnParametersShouldWinAndItsClassesShouldMerge()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, [new BitDropdownParams { Classes = new() { Callout = "general" }, Placeholder = "general" }]);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<Province>, Province>>(0);
                builder.AddAttribute(1, "Classes", new BitDropdownClassStyles { Callout = "own" });
                builder.AddAttribute(2, "Placeholder", "own");
                builder.CloseComponent();
            });
        });

        Assert.AreEqual("own", Dropdown<Province>(component).Placeholder);
        Assert.AreEqual("general own", Dropdown<Province>(component).Classes!.Callout);
    }

    [TestMethod]
    public void ChangingTheListShouldReachTheDropdownsAndLetGoOfWhatItDrops()
    {
        var typed = new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success };
        var component = RenderNested([typed]);

        SetParameters(component, typed, new BitDropdownParams { Placeholder = "added" });

        Assert.AreEqual("added", Dropdown<string>(component).Placeholder);
        Assert.AreEqual("added", Dropdown<Province>(component).Placeholder);

        SetParameters(component, typed, new BitDropdownParams { Placeholder = "changed" });

        Assert.AreEqual("changed", Dropdown<string>(component).Placeholder);
        Assert.AreEqual("changed", Dropdown<Province>(component).Placeholder);

        SetParameters(component, typed);

        Assert.AreEqual(BitColor.Success, Dropdown<string>(component).Color);
        Assert.IsNull(Dropdown<string>(component).Placeholder);
        Assert.IsNull(Dropdown<Province>(component).Placeholder);
    }

    [TestMethod]
    public void AChangeElsewhereShouldHandTheDropdownsTheVerySameObject()
    {
        var general = new BitDropdownParams { Placeholder = "general" };
        var strings = new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success };

        var component = RenderNested([general, strings, new BitButtonParams()]);

        var before = Dropdown<string>(component).CascadingParameters;
        Assert.IsNotNull(before);

        SetParameters(component, general, strings, new BitButtonParams { Color = BitColor.Error });
        Assert.AreSame(before, Dropdown<string>(component).CascadingParameters);

        SetParameters(component, general, strings, new BitDropdownParams<BitDropdownItem<Province>, Province> { Color = BitColor.Error });
        Assert.AreSame(before, Dropdown<string>(component).CascadingParameters);
        Assert.AreEqual(BitColor.Error, Dropdown<Province>(component).Color);
        Assert.AreEqual("general", Dropdown<Province>(component).Placeholder);

        // A nested object changed in place is a change all the same.
        general.Classes = new() { Callout = "first" };
        SetParameters(component, general, strings);
        general.Classes.Callout = "second";
        SetParameters(component, general, strings);

        Assert.AreNotSame(before, Dropdown<string>(component).CascadingParameters);
        Assert.AreEqual(2, component.FindAll(".second").Count);
    }

    [TestMethod]
    public void DeferredGeneralParamsShouldReachTheDropdowns()
    {
        var component = RenderNested(
            [new BitDeferredParams<BitDropdownParams>(() => new() { Placeholder = "deferred" })],
            [new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success }]);

        Assert.AreEqual("deferred", Dropdown<string>(component).Placeholder);
        Assert.AreEqual(BitColor.Success, Dropdown<string>(component).Color);
        Assert.AreEqual("deferred", Dropdown<Province>(component).Placeholder);
    }

    [TestMethod]
    public void GeneralParamsOfACascadingValueShouldReachTheDropdowns()
    {
        var component = RenderComponent<CascadingValue<BitDropdownParams>>(parameters =>
        {
            parameters.Add(p => p.Name, BitDropdownParams.ParamName);
            parameters.Add(p => p.Value, new BitDropdownParams { Placeholder = "cascaded" });
            parameters.Add(p => p.ChildContent, (RenderFragment)AddBoth);
        });

        Assert.AreEqual("cascaded", Dropdown<string>(component).Placeholder);
        Assert.AreEqual("cascaded", Dropdown<Province>(component).Placeholder);
    }

    [TestMethod]
    public void GeneralParamsOfACascadingValueShouldReachPastNearerOnesTheDropdownCannotRead()
    {
        RenderFragment nearerBitParams = builder =>
        {
            builder.OpenComponent<BitParams>(0);
            builder.AddAttribute(1, nameof(BitParams.Parameters), new IBitComponentParams[] { new BitDropdownParams<BitDropdownItem<int?>, int?>() });
            builder.AddAttribute(2, nameof(BitParams.ChildContent), (RenderFragment)AddBoth);
            builder.CloseComponent();
        };

        RenderFragment nearerCascadingValue = builder =>
        {
            builder.OpenComponent<CascadingValue<BitDropdownParams<BitDropdownItem<int?>, int?>>>(0);
            builder.AddAttribute(1, "Name", BitDropdownParams.ParamName);
            builder.AddAttribute(2, "Value", new BitDropdownParams<BitDropdownItem<int?>, int?>());
            builder.AddAttribute(3, "ChildContent", (RenderFragment)AddBoth);
            builder.CloseComponent();
        };

        foreach (var content in new[] { nearerBitParams, nearerCascadingValue })
        {
            var component = RenderCascaded(new BitDropdownParams { Placeholder = "app" }, content);

            Assert.AreEqual("app", Dropdown<string>(component).Placeholder);
            Assert.AreEqual("app", Dropdown<Province>(component).Placeholder);
        }
    }

    [TestMethod]
    public void GeneralParamsOfACascadingValueShouldComeBackOnceANearerBitParamsListsNone()
    {
        var component = RenderCascaded(new BitDropdownParams { Placeholder = "app" }, builder =>
        {
            builder.OpenComponent<BitParams>(0);
            builder.AddAttribute(1, nameof(BitParams.Parameters), new IBitComponentParams[] { new BitDropdownParams { Placeholder = "nearer" } });
            builder.AddAttribute(2, nameof(BitParams.ChildContent), (RenderFragment)AddBoth);
            builder.CloseComponent();
        });

        Assert.AreEqual("nearer", Dropdown<string>(component).Placeholder);

        SetParameters(component.FindComponent<BitParams>());

        Assert.AreEqual("app", Dropdown<string>(component).Placeholder);
    }

    [TestMethod]
    public void GeneralParamsOfACascadingValueShouldBeTheVerySameObjectUntilTheyChange()
    {
        var general = new BitDropdownParams { Classes = new() { Callout = "first" } };
        var component = RenderCascaded(general, AddDropdownWithItems);

        var before = Dropdown<string>(component).CascadingParameters;
        Assert.IsNotNull(before);

        Cascade(component, general);
        Assert.AreSame(before, Dropdown<string>(component).CascadingParameters);

        general.Classes.Callout = "second";
        Cascade(component, general);

        Assert.AreNotSame(before, Dropdown<string>(component).CascadingParameters);
        Assert.AreEqual(1, component.FindAll(".second").Count);

        var brand = new BrandDropdownParams("app") { Placeholder = "first" };
        component = RenderCascaded(brand, AddDropdownWithItems);
        brand.Placeholder = "second";
        Cascade(component, brand);

        Assert.AreEqual("second", Dropdown<string>(component).Placeholder);

        static void Cascade(IRenderedComponent<CascadingValue<BitDropdownParams>> component, BitDropdownParams value) => component.Render(parameters =>
        {
            parameters.Add(p => p.Name, BitDropdownParams.ParamName);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ChildContent, AddDropdownWithItems);
        });
    }

    [TestMethod]
    public void EveryParamsObjectADropdownCanReadShouldBeMergedOnceAGeneralOneIsListed()
    {
        var typed = RenderNested(
            [new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Error }, new AppStringDropdownParams { Size = BitSize.Small }, new BitDropdownParams()],
            [new BitDropdownParams<BitDropdownItem<string>, string> { Placeholder = "nested" }]);

        Assert.AreEqual(BitColor.Error, Dropdown<string>(typed).Color);
        Assert.AreEqual(BitSize.Small, Dropdown<string>(typed).Size);
        Assert.AreEqual("nested", Dropdown<string>(typed).Placeholder);

        var general = RenderNested(
            [new BitDropdownParams { Color = BitColor.Error, Label = "first" }, new AppDropdownParams { Size = BitSize.Small, Label = "last" }],
            [new BitDropdownParams { Placeholder = "nested" }]);

        Assert.AreEqual(BitColor.Error, Dropdown<Province>(general).Color);
        Assert.AreEqual(BitSize.Small, Dropdown<Province>(general).Size);
        Assert.AreEqual("last", Dropdown<Province>(general).Label);
        Assert.AreEqual("nested", Dropdown<Province>(general).Placeholder);
    }

    [TestMethod]
    public void AnIconNameShouldNotBeJoinedByTheIconOfTheGeneralParams()
    {
        var component = RenderNested(
            [new BitDropdownParams { CaretDownIcon = BitIconInfo.Css("general-icon") }, new BitDropdownParams<BitDropdownItem<string>, string> { CaretDownIconName = "TypedIcon" }]);

        Assert.IsNull(Dropdown<string>(component).CaretDownIcon);
        Assert.AreEqual("TypedIcon", Dropdown<string>(component).CaretDownIconName);
        Assert.IsNotNull(Dropdown<Province>(component).CaretDownIcon);
    }

    [TestMethod]
    public void MultiSelectTurnedOnByTheParamsShouldShowTheSelectedValues()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, []);
            parameters.Add(p => p.ChildContent, static builder =>
            {
                builder.OpenComponent<ValuesHost>(0);
                builder.CloseComponent();
            });
        });

        SetParameters(component, new BitDropdownParams { MultiSelect = true });

        CollectionAssert.AreEqual(new[] { "Item 1", "Item 3" }, Dropdown<string>(component).SelectedItems.Select(i => i.Text).ToArray());
        StringAssert.Contains(component.Markup, "Item 1, Item 3");
    }

    [TestMethod]
    public void ParamsNoLongerListedShouldNotBeKept()
    {
        var component = RenderNested([new BitDropdownParams { Placeholder = "general" }]);
        var general = new BitDropdownParams { Placeholder = "general" };

        var unlisted = ListAndUnlist(component, general);

        for (var i = 0; i < 3; i++)
        {
            SetParameters(component, general, new BitButtonParams { Title = $"{i}" });
        }

        for (var i = 0; i < 5 && unlisted.IsAlive; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }

        Assert.IsFalse(unlisted.IsAlive);

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        static WeakReference ListAndUnlist(IRenderedComponent<BitParams> component, BitDropdownParams general)
        {
            var page = new object();

            SetParameters(component, general, new BitDropdownParams<BitDropdownItem<string>, string> { FindItemFunction = CapturedBy(page) });
            Assert.IsNotNull(Dropdown<string>(component).FindItemFunction);

            // The dropdown goes away first, so none asks again for what was merged from the object.
            component.Render(parameters => parameters.Add(p => p.ChildContent, static builder => builder.AddContent(0, "empty")));
            SetParameters(component, general);

            return new(page);
        }

        static Func<ICollection<BitDropdownItem<string>>, string, BitDropdownItem<string>?> CapturedBy(object page) => (_, _) => page is null ? null : new();
    }

    [TestMethod]
    public void ParamsOfTypesDerivedByAnAppShouldMergeLikeTheOnesTheyDeriveFrom()
    {
        var component = RenderNested(
            [new AppStringDropdownParams { Color = BitColor.Success, Label = "typed" }, new AppDropdownParams { Color = BitColor.Error, Placeholder = "general" }],
            [new BitDropdownParams { Label = "nested" }]);

        var strings = Dropdown<string>(component);
        Assert.AreEqual(BitColor.Success, strings.Color);
        Assert.AreEqual("general", strings.Placeholder);
        Assert.AreEqual("nested", strings.Label);
        Assert.AreEqual(BitColor.Error, Dropdown<Province>(component).Color);
    }



    private static void AddDropdown<TValue>(RenderTreeBuilder builder)
    {
        builder.OpenComponent<BitDropdown<BitDropdownItem<TValue>, TValue>>(0);
        builder.CloseComponent();
    }

    // Items, being of a mutable type, have the dropdown take its parameters again on every render of the content.
    private static void AddDropdownWithItems(RenderTreeBuilder builder)
    {
        builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
        builder.AddAttribute(1, nameof(BitDropdown<BitDropdownItem<string>, string>.Items), new List<BitDropdownItem<string>>());
        builder.CloseComponent();
    }

    private IRenderedComponent<CascadingValue<BitDropdownParams>> RenderCascaded(BitDropdownParams general, RenderFragment content)
        => RenderComponent<CascadingValue<BitDropdownParams>>(parameters =>
        {
            parameters.Add(p => p.Name, BitDropdownParams.ParamName);
            parameters.Add(p => p.Value, general);
            parameters.Add(p => p.ChildContent, content);
        });

    private static void AddBoth(RenderTreeBuilder builder)
    {
        AddDropdown<string>(builder);
        AddDropdown<Province>(builder);
    }

    private static BitDropdown<BitDropdownItem<TValue>, TValue> Dropdown<TValue>(IRenderedComponent<IComponent> component)
        => component.FindComponent<BitDropdown<BitDropdownItem<TValue>, TValue>>().Instance;

    private static void SetParameters(IRenderedComponent<BitParams> component, params IBitComponentParams[] list)
        => component.Render(parameters => parameters.Add(p => p.Parameters, list));

    // A BitParams per list, the first the outermost, around a dropdown of strings and one of provinces.
    private IRenderedComponent<BitParams> RenderNested(params IBitComponentParams[][] levels)
    {
        RenderFragment content = AddBoth;

        foreach (var level in levels.Skip(1).Reverse())
        {
            var inner = content;

            content = builder =>
            {
                builder.OpenComponent<BitParams>(0);
                builder.AddAttribute(1, nameof(BitParams.Parameters), level);
                builder.AddAttribute(2, nameof(BitParams.ChildContent), inner);
                builder.CloseComponent();
            };
        }

        return RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, levels[0]);
            parameters.Add(p => p.ChildContent, content);
        });
    }

    // Never rendered again by the BitParams around it, so only what that one tells the dropdown reaches it.
    private sealed class ValuesHost : ComponentBase
    {
        private readonly List<BitDropdownItem<string>> _items = [.. Enumerable.Range(1, 3).Select(i => new BitDropdownItem<string> { Text = $"Item {i}", Value = $"v{i}" })];

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
            builder.AddAttribute(1, "Items", _items);
            builder.AddAttribute(2, "Values", (IEnumerable<string>)["v1", "v3"]);
            builder.CloseComponent();
        }
    }
}
