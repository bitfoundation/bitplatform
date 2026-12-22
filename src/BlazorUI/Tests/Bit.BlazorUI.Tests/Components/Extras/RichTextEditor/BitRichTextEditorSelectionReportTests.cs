using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.RichTextEditor;

/// <summary>
/// What the editor renders for what its script reports of the selection, and for the keys typed into its panels (X7.2 of
/// docs/plans/Performance/05-extras.md): the script reports a snapshot only when it changed, and the editor renders and
/// tells the host only for one that says something new; a key a panel does not act on renders nothing.
/// </summary>
[TestClass]
public class BitRichTextEditorSelectionReportTests : BunitTestContext
{
    // Every property of the snapshot is compared, so one that differs in any of them is a change.
    [TestMethod]
    public void TwoSnapshotsAreTheSameOnlyWhenEveryPropertyIs()
    {
        var properties = typeof(BitRichTextEditorSelectionState).GetProperties().Where(p => p.CanWrite).ToList();
        Assert.IsGreaterThan(30, properties.Count);

        Assert.IsTrue(new BitRichTextEditorSelectionState().SameAs(new BitRichTextEditorSelectionState()));
        Assert.IsFalse(new BitRichTextEditorSelectionState().SameAs(null));

        foreach (var property in properties)
        {
            var other = new BitRichTextEditorSelectionState();
            object value = property.PropertyType == typeof(bool) ? true
                         : property.PropertyType == typeof(double) ? 12.5
                         : property.PropertyType == typeof(int?) ? 40
                         : "other";
            property.SetValue(other, value);

            Assert.IsFalse(new BitRichTextEditorSelectionState().SameAs(other), $"{property.Name} is not compared.");
            Assert.IsFalse(other.SameAs(new BitRichTextEditorSelectionState()), $"{property.Name} is not compared.");
        }
    }

    // A snapshot that says what the last one did renders nothing and raises no OnSelectionChange; another one does both.
    [TestMethod]
    public async Task ASnapshotTheSameAsTheLastRendersNothingAndTellsTheHostNothing()
    {
        var reported = new List<BitRichTextEditorSelectionState>();
        var component = RenderComponent<BitRichTextEditor>(p => p.Add(c => c.OnSelectionChange, s => reported.Add(s)));

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState { Bold = true, Block = "p" }));
        Assert.HasCount(1, reported);
        var renders = component.RenderCount;

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState { Bold = true, Block = "p" }));
        Assert.HasCount(1, reported);
        Assert.AreEqual(renders, component.RenderCount);

        await component.InvokeAsync(() => component.Instance._OnSelectionChanged(new BitRichTextEditorSelectionState { Bold = true, Italic = true, Block = "p" }));
        Assert.HasCount(2, reported);
        Assert.IsGreaterThan(renders, component.RenderCount);
    }

    // Every key typed into a field of a panel reached the field's keydown and the panel's, and each rendered the whole
    // editor; a key neither acts on renders nothing, and Enter and Escape still do what they do.
    [TestMethod]
    [DataRow("Insert or edit link", "Link URL")]
    [DataRow("Insert image", "Image URL")]
    [DataRow("Embed media", "Media URL")]
    public async Task AKeyAPanelDoesNotActOnRendersNothing(string toggle, string input)
    {
        var component = RenderComponent<BitRichTextEditor>(p => p.Add(c => c.Toolbar, BitRichTextEditorToolbar.AllExtended));
        await component.Find($"button[aria-label='{toggle}']").ClickAsync(new());

        var renders = component.RenderCount;
        var field = component.Find($".bit-rte-bar input[aria-label='{input}']");
        await field.KeyDownAsync(new KeyboardEventArgs { Key = "a" });
        await field.KeyDownAsync(new KeyboardEventArgs { Key = "ArrowLeft" });
        await field.KeyDownAsync(new KeyboardEventArgs { Key = "Escape", ShiftKey = true });

        Assert.AreEqual(renders, component.RenderCount);
        Assert.HasCount(1, component.FindAll(".bit-rte-bar"));

        await component.Find($".bit-rte-bar input[aria-label='{input}']").KeyDownAsync(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsEmpty(component.FindAll(".bit-rte-bar"));
    }
}
