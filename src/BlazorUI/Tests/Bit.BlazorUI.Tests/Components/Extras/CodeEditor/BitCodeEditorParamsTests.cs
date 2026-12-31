using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.CodeEditor;

/// <summary>
/// The BitParams cascade of the code editor: its text, its language, its label, its diagnostics and its fold ranges stay on
/// each editor, and the script is set up with the options the cascade gives.
/// </summary>
[TestClass]
public class BitCodeEditorParamsTests : BitParamsTestsBase<BitCodeEditor, BitCodeEditorParams>
{
    protected override string[] NotCascaded =>
    [
        nameof(BitCodeEditor.Diagnostics),
        nameof(BitCodeEditor.ErrorMessage),
        nameof(BitCodeEditor.FoldRanges),
        nameof(BitCodeEditor.Invalid),
        nameof(BitCodeEditor.Label),
        nameof(BitCodeEditor.Language),
    ];

    private JsonObject SetupOptions()
        => (JsonObject)Context.JSInterop.Invocations["BitBlazorUI.CodeEditor.setup"].Single().Arguments[2]!;

    [TestMethod]
    public void TheCascadedValuesShouldShow()
    {
        var component = RenderCascaded(new BitCodeEditorParams
        {
            LineNumbers = false,
            Placeholder = "Type code",
            Strings = new() { Editor = "Source" },
            Classes = new() { Body = "cascaded" },
        });

        var input = component.Find("textarea.bit-cde-inp");
        Assert.AreEqual("Type code", input.GetAttribute("placeholder"));
        Assert.AreEqual("Source", input.GetAttribute("aria-label"));
        Assert.AreEqual(0, component.FindAll(".bit-cde-gut").Count);
        Assert.IsNotNull(component.Find(".bit-cde-bdy.cascaded"));
    }

    [TestMethod]
    public void TheScriptShouldBeSetUpWithTheCascadedOptions()
    {
        RenderCascaded(new BitCodeEditorParams
        {
            InsertSpaces = false,
            Languages = [new() { Name = "log", Keywords = ["INFO"] }],
            TabSize = 8,
            WordWrap = true,
        }, new() { [nameof(BitCodeEditor.WordWrap)] = false });

        var options = SetupOptions();
        Assert.AreEqual(8, (int)options["tabSize"]!);
        Assert.IsFalse((bool)options["insertSpaces"]!);
        Assert.AreEqual("log", (string?)options["languages"]![0]!["name"]);
        // The editor's own.
        Assert.IsFalse((bool)options["wordWrap"]!);
    }
}
