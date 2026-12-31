using System.Collections.Generic;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.FilterBuilder;

/// <summary>
/// The BitParams cascade of the filter builder: its fields, its presets and its filter stay on each builder, while how it
/// looks and what it offers is shared.
/// </summary>
[TestClass]
public class BitFilterBuilderParamsTests : BitParamsTestsBase<BitFilterBuilder, BitFilterBuilderParams>
{
    public class Row
    {
        public string? Name { get; set; }
        public decimal Price { get; set; }
    }

    private static BitDataGridFilterGroup Filter()
        => new() { Children = [new BitDataGridFilterDescriptor { ColumnId = nameof(Row.Price), Operator = BitDataGridFilterOperator.LessThan, Value = 20m }] };

    protected override string[] NotCascaded =>
    [
        nameof(BitFilterBuilder.DefaultValue),
        nameof(BitFilterBuilder.Fields),
        nameof(BitFilterBuilder.Presets),
        nameof(BitFilterBuilder.Value),
        nameof(BitFilterBuilder.ValueChanged),
    ];

    protected override Dictionary<string, object> Own => new()
    {
        [nameof(BitFilterBuilder.Fields)] = BitDataGridFilterField.From<Row>(),
        [nameof(BitFilterBuilder.DefaultValue)] = Filter(),
    };

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitFilterBuilderParams
        {
            ReadOnly = true,
            ShowSummary = true,
            Classes = new() { Condition = "cascaded" },
        });

        Assert.AreEqual(0, component.FindAll(".bit-flb-adc").Count);
        Assert.IsNotNull(component.Find(".bit-flb-sum"));
        Assert.IsNotNull(component.Find(".bit-flb-cnd.cascaded"));
    }

    [TestMethod]
    public void ACascadedValueEditorShouldTakeThePlaceOfTheBuiltInOneOfItsKey()
    {
        var component = RenderCascaded(new BitFilterBuilderParams
        {
            ValueEditors = new Dictionary<string, Microsoft.AspNetCore.Components.RenderFragment<BitFilterBuilderValueContext>>
            {
                ["number"] = _ => builder => builder.AddMarkupContent(0, "<i class=\"mine\"></i>"),
            },
        });

        Assert.IsNotNull(component.Find(".bit-flb-cnd .mine"));
    }

    [TestMethod]
    public void TheCascadedEmptyTextShouldShowInABuilderWithNoCondition()
    {
        var component = RenderCascaded(new BitFilterBuilderParams { EmptyText = "Everything is shown" },
                                       new() { [nameof(BitFilterBuilder.DefaultValue)] = null });

        Assert.AreEqual("Everything is shown", component.Find(".bit-flb-emp").TextContent.Trim());
    }
}
