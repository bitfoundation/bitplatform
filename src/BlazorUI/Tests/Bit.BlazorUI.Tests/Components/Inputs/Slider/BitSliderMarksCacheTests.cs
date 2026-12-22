using System;
using System.Collections.Generic;
using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs.Slider;

/// <summary>
/// The marks and the width the value labels hold open are built from the scale, its formatting and the marks handed in
/// (C1 of docs/plans/Performance/04-core-components.md): a parent render that changes none of them builds no series and
/// measures no labels again, while a scale changed, or a mark edited in place and handed back in the same list, shows at
/// once. The formatter's calls tell what was built.
/// </summary>
[TestClass]
public class BitSliderMarksCacheTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [TestMethod]
    public void AParentRenderWithTheSameScaleShouldNeitherBuildTheMarksNorMeasureTheLabelsAgain()
    {
        var calls = 0;
        Func<double, string> text = v => { calls++; return $"{v} pts"; };
        var com = RenderComponent<BitSlider>(parameters =>
        {
            parameters.Add(p => p.Max, 10D);
            parameters.Add(p => p.Value, 4D);
            parameters.Add(p => p.ShowMarkLabels, true);
            parameters.Add(p => p.GetValueText, text);
        });
        Assert.AreEqual(11, com.FindAll(".bit-sld-mlb").Count);

        var first = calls;
        com.Render(parameters => parameters.Add(p => p.Max, 10D));
        var perRender = calls - first;
        com.Render(parameters => parameters.Add(p => p.Max, 10D));

        // What a render reads of the value alone; building the marks again was eleven calls more, the measuring eleven.
        Assert.AreEqual(perRender, calls - first - perRender);
        Assert.IsTrue(perRender < 11, $"{perRender} calls per render");
        Assert.AreEqual("10 pts", com.FindAll(".bit-sld-mlb")[^1].TextContent.Trim());
    }

    [TestMethod]
    public void AMarkEditedInPlaceShouldShowOnTheNextParentRender()
    {
        var mark = new BitSliderMark(2, "Two");
        var marks = new List<BitSliderMark> { mark };
        var com = RenderComponent<BitSlider>(parameters =>
        {
            parameters.Add(p => p.Max, 10D);
            parameters.Add(p => p.Marks, marks);
            parameters.Add(p => p.Styles, new BitSliderClassStyles { Mark = "color:red" });
        });
        Assert.AreEqual("inset-inline-start:20%;;color:red", com.Find(".bit-sld-mrk").GetAttribute("style"));

        mark.Value = 8;
        mark.Label = "Eight";
        mark.Style = "opacity:.5";
        com.Render(parameters => parameters.Add(p => p.Marks, marks));

        Assert.AreEqual("inset-inline-start:80%;opacity:.5;color:red", com.Find(".bit-sld-mrk").GetAttribute("style"));
        Assert.AreEqual("Eight", com.Find(".bit-sld-mlb").TextContent.Trim());

        marks.Add(new BitSliderMark(5, "Five"));
        com.Render(parameters => parameters.Add(p => p.Marks, marks));

        Assert.AreEqual(2, com.FindAll(".bit-sld-mrk").Count);
    }

    [TestMethod]
    [DataRow("Max")]
    [DataRow("Min")]
    [DataRow("Step")]
    [DataRow("MarkStep")]
    [DataRow("Vertical")]
    [DataRow("ValueFormat")]
    [DataRow("GetValueText")]
    [DataRow("ShowMarks")]
    public void AScaleChangedShouldBuildTheMarksAgain(string change)
    {
        var com = RenderComponent<BitSlider>(parameters =>
        {
            parameters.Add(p => p.Max, 10D);
            parameters.Add(p => p.Step, 1D);
            parameters.Add(p => p.ShowMarkLabels, true);
        });
        string Marks() => string.Join("|", com.FindAll(".bit-sld-mrk").Select(m => m.GetAttribute("style")))
                          + "/" + string.Join("|", com.FindAll(".bit-sld-mlb").Select(m => m.TextContent.Trim()));
        var before = Marks();

        com.Render(parameters =>
        {
            switch (change)
            {
                case "Max": parameters.Add(p => p.Max, 20D); break;
                case "Min": parameters.Add(p => p.Min, 5D); break;
                case "Step": parameters.Add(p => p.Step, 2D); break;
                case "MarkStep": parameters.Add(p => p.MarkStep, 5D); break;
                case "Vertical": parameters.Add(p => p.Vertical, true); break;
                case "ValueFormat": parameters.Add(p => p.ValueFormat, "0.0"); break;
                case "GetValueText": parameters.Add(p => p.GetValueText, v => $"#{v}"); break;
                case "ShowMarks": parameters.Add(p => p.ShowMarkLabels, false); break;
            }
        });

        Assert.AreNotEqual(before, Marks());
    }
}
