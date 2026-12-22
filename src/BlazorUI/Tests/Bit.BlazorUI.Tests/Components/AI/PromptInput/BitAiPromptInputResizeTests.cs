using System.Linq;
using Bunit;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.AI.PromptInput;

/// <summary>
/// The height of the textarea follows its text up to the row cap of the options. What is typed is resized in the browser,
/// by an input listener the composer registers with its cap (AiPromptInput.registerAutoResize) - from .NET it would be a
/// round trip per keystroke under Blazor Server. A text set from code is resized from .NET once it is drawn.
/// </summary>
[TestClass]
public class BitAiPromptInputResizeTests : BitAiTestBase
{
    private const string Register = "BitBlazorUI.AiPromptInput.registerAutoResize";
    private const string Resize = "BitBlazorUI.AiPromptInput.autoResize";

    [TestMethod]
    public void WhatIsTypedIsResizedInTheBrowserWithNoCallFromDotnet()
    {
        var composer = RenderComponent<BitAiPromptInput>();

        var registered = Context.JSInterop.VerifyInvoke(Register);
        Assert.AreEqual(composer.Instance.UniqueId, registered.Arguments[0]);
        Assert.AreEqual(BitAiUiOptions.Default.MaxComposerRows, registered.Arguments[2]);

        composer.Find("textarea").Input("one");
        composer.Find("textarea").Input("one\ntwo");
        composer.Find("textarea").Input("one\ntwo\nthree");

        Context.JSInterop.VerifyNotInvoke(Resize);
        Context.JSInterop.VerifyInvoke(Register, 1);
    }

    [TestMethod]
    public void ATextSetFromCodeIsResizedOnceItIsDrawn()
    {
        var composer = RenderComponent<BitAiPromptInput>(p => p.Add(c => c.Value, "one"));
        Context.JSInterop.VerifyNotInvoke(Resize);

        composer.Render(p => p.Add(c => c.Value, "one\ntwo"));
        Context.JSInterop.VerifyInvoke(Resize, 1);

        // The same text again asks for nothing.
        composer.Render(p => p.Add(c => c.Value, "one\ntwo"));
        Context.JSInterop.VerifyInvoke(Resize, 1);
    }

    // Another row cap registers the listener again with it, which sizes the text anew there and then.
    [TestMethod]
    public void AnotherRowCapRegistersTheListenerAgain()
    {
        var host = RenderComponent<BitAiOptionsProvider>(p => p
            .Add(c => c.UiOptions, BitAiUiOptions.Default with { MaxComposerRows = 3 })
            .AddChildContent<BitAiPromptInput>());

        host.Render(p => p
            .Add(c => c.UiOptions, BitAiUiOptions.Default with { MaxComposerRows = 6 })
            .AddChildContent<BitAiPromptInput>());

        CollectionAssert.AreEqual(new object[] { 3, 6 }, Context.JSInterop.Invocations[Register].Select(i => i.Arguments[2]!).ToArray());
        Context.JSInterop.VerifyNotInvoke(Resize);
    }
}
