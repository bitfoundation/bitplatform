using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Extras.MarkdownEditor;

/// <summary>
/// What BitMarkdownEditor renders for: neither the focus nor the blur of its text area (they only tell the page), nor a
/// key its find or replace box does not act on, while Escape there still closes the panel; and its status bar's counts
/// follow every change of the text, counted once per text.
/// </summary>
[TestClass]
public class BitMarkdownEditorRenderTests : BunitTestContext
{
    [TestMethod]
    public void FocusAndBlurShouldTellThePageAndDrawNothing()
    {
        var focused = 0;
        var blurred = 0;
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.OnFocus, EventCallback.Factory.Create(this, () => focused++));
            parameters.Add(p => p.OnBlur, EventCallback.Factory.Create(this, () => blurred++));
        });
        var renders = component.RenderCount;

        component.Find(".bit-mde-txa").Focus();
        component.Find(".bit-mde-txa").Blur();

        Assert.AreEqual(1, focused);
        Assert.AreEqual(1, blurred);
        Assert.AreEqual(renders, component.RenderCount);
    }

    [TestMethod]
    public async Task AKeyTheFindPanelDoesNotActOnShouldDrawNothing()
    {
        var component = RenderComponent<BitMarkdownEditor>();
        await component.Instance._OnShortcut("find");
        var renders = component.RenderCount;

        await component.FindAll(".bit-mde-fni")[0].KeyDownAsync(Key.Get('a'));
        await component.FindAll(".bit-mde-fni")[1].KeyDownAsync(Key.Get('b'));
        await component.FindAll(".bit-mde-fni")[0].KeyDownAsync(Key.Escape + Key.Shift);

        Assert.AreEqual(renders, component.RenderCount);

        await component.FindAll(".bit-mde-fni")[1].KeyDownAsync(Key.Escape);

        Assert.AreEqual(0, component.FindAll(".bit-mde-fnd").Count, "A plain Escape still closes the panel.");
    }

    [TestMethod]
    public async Task TheCountsShouldFollowEveryChangeOfTheText()
    {
        var component = RenderComponent<BitMarkdownEditor>(parameters =>
        {
            parameters.Add(p => p.DebounceTime, 0);
            parameters.Add(p => p.ShowReadingTime, true);
            parameters.Add(p => p.WordsPerMinute, 2);
        });

        await component.Instance._OnChange("one two");
        var status = component.Find(".bit-mde-sbr").TextContent;
        StringAssert.Contains(status, "2 words");
        StringAssert.Contains(status, "7 chars");
        StringAssert.Contains(status, "1 min");

        await component.Instance._OnChange("one two three four five");
        status = component.Find(".bit-mde-sbr").TextContent;
        StringAssert.Contains(status, "5 words");
        StringAssert.Contains(status, "23 chars");
        StringAssert.Contains(status, "3 min");
    }
}
