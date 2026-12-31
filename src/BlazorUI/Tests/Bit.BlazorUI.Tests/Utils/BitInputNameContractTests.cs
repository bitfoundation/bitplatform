using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Every input takes a Name (BitInputBase.Name), which is what a plain HTML form posts its value under. So each of them
/// renders a form control carrying it: a native one, or a hidden one where the input is drawn out of something else. Without
/// one, the parameter is taken and the value is left out of the form without a word.
/// </summary>
[TestClass]
public class BitInputNameContractTests : BunitTestContext
{
    // The inputs, with what each needs to have something to post.
    private static readonly Dictionary<Type, Dictionary<string, object?>> Inputs = new()
    {
        [typeof(BitCalendar)] = [],
        [typeof(BitCheckbox)] = [],
        [typeof(BitChoiceGroup<BitChoiceGroupItem<string>, string>)] = new()
        {
            ["Items"] = new List<BitChoiceGroupItem<string>> { new() { Text = "A", Value = "a" } },
        },
        [typeof(BitCircularTimePicker)] = [],
        [typeof(BitColorPicker)] = [],
        [typeof(BitDatePicker)] = [],
        [typeof(BitDateRangePicker)] = [],
        [typeof(BitDropdown<BitDropdownItem<string>, string>)] = [],
        [typeof(BitFileInput)] = [],
        [typeof(BitFileUpload)] = [],
        [typeof(BitListBox<BitListBoxItem<string>, string>)] = new() { ["DefaultValue"] = "a" },
        [typeof(BitNumberField<int>)] = [],
        [typeof(BitOtpInput)] = [],
        [typeof(BitRating)] = [],
        [typeof(BitSearchBox)] = [],
        [typeof(BitSlider)] = [],
        [typeof(BitTagsInput)] = [],
        [typeof(BitTextField)] = [],
        [typeof(BitTimePicker)] = [],
        [typeof(BitToggle)] = [],
        [typeof(BitBlockEditor)] = [],
        [typeof(BitCodeEditor)] = [],
        [typeof(BitCountryPicker)] = [],
        [typeof(BitMarkdownEditor)] = [],
        [typeof(BitPhoneInput)] = [],
        [typeof(BitTimeZonePicker<string>)] = [],
        [typeof(BitTransferList<BitListBoxItem<string>, string>)] = new() { ["DefaultValue"] = new List<string> { "a" } },
    };

    public static IEnumerable<object[]> InputTypes => Inputs.Keys.Select(type => new object[] { type });

    internal static IReadOnlyDictionary<string, object?> ParametersOf(Type type) => Inputs[type];

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void AnInputShouldRenderAFormControlUnderItsName(Type type)
    {
        Context.Services.AddBitBlazorUIExtrasServices();

        var component = Context.Render(builder =>
        {
            builder.OpenComponent(0, type);
            builder.AddComponentParameter(1, "Name", "field");
            foreach (var (name, value) in Inputs[type]) builder.AddComponentParameter(2, name, value);
            builder.CloseComponent();
        });

        Assert.IsNotEmpty(component.FindAll("input[name=field], select[name=field], textarea[name=field]"),
                          $"{type.Name} takes a Name and renders no form control under it.");
    }

    [TestMethod]
    public void EveryInputShouldBeCovered()
    {
        var covered = Inputs.Keys.Select(type => type.IsGenericType ? type.GetGenericTypeDefinition() : type).ToHashSet();

        var missing = new[] { typeof(BitInputBase<>).Assembly, typeof(BitBlockEditor).Assembly, typeof(BitAiChat).Assembly }
            .SelectMany(assembly => assembly.GetExportedTypes())
            .Where(type => type.IsAbstract is false && IsInput(type) && covered.Contains(type) is false)
            .Select(type => type.Name)
            .ToArray();

        Assert.IsEmpty(missing, $"Inputs this contract does not render: {string.Join(", ", missing)}.");
    }

    private static bool IsInput(Type type)
    {
        for (var current = type.BaseType; current is not null; current = current.BaseType)
        {
            if (current.IsGenericType && current.GetGenericTypeDefinition() == typeof(BitInputBase<>)) return true;
        }

        return false;
    }
}
