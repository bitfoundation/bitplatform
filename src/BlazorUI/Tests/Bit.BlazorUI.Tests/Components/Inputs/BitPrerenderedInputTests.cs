using System;
using System.Linq;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs;

/// <summary>
/// The .NET side of handing what was typed into a prerendered text input over to the one that replaces it: which
/// element is marked for the script to keep, and when the script is asked. What it does is covered in a real browser
/// (PrerenderedInputsE2ETests).
/// </summary>
[TestClass]
public class BitPrerenderedInputTests : BunitTestContext
{
    private const string TakeOver = "BitBlazorUI.Utils.takeOverPrerendered";

    private static readonly RendererInfo Static = new("Static", isInteractive: false);

    [TestMethod]
    public void APrerenderedTextInputShouldBeMarked()
    {
        Context.AddBunitPersistentComponentState();
        Context.SetRendererInfo(Static);

        AssertMarked<BitTextField>(".bit-tfl-inp");
        AssertMarked<BitSearchBox>(".bit-srb-inp");
        AssertMarked<BitNumberField<int?>>(".bit-nfl-inp");
        AssertMarked<BitPhoneInput>(".bit-phi-inp");
        AssertMarked<BitOtpInput>(".bit-otp-inp");

        void AssertMarked<TInput>(string selector) where TInput : IComponent
        {
            var inputs = RenderComponent<TInput>(p => p.SetAssignedRenderMode(RenderMode.InteractiveServer)).FindAll(selector);

            Assert.IsTrue(inputs.Count > 0 && inputs.All(i => i.HasAttribute("data-bit-prerendered")), typeof(TInput).Name);
        }
    }

    [TestMethod]
    public async Task ATextInputOfAStaticPageShouldNotBeMarked()
    {
        Assert.DoesNotContain("data-bit-prerendered", await Prerenderer.RenderAsync<BitTextField>());
        Assert.DoesNotContain("data-bit-prerendered", await Prerenderer.RenderAsync<BitOtpInput>());
    }

    [TestMethod]
    public void ATextInputReplacingAPrerenderedOneShouldTakeItOverOnce()
    {
        Context.AddBunitPersistentComponentState().Persist("BitPrerendered", true);

        var textField = RenderComponent<BitTextField>();
        textField.Render(p => p.Add(t => t.Label, "Changed"));

        Assert.AreEqual(1, Context.JSInterop.Invocations[TakeOver].Count);
        Assert.IsFalse(textField.Find("input").HasAttribute("data-bit-prerendered"));

        RenderComponent<BitOtpInput>().Render(p => p.Add(o => o.Label, "Changed"));

        Assert.AreEqual(2, Context.JSInterop.Invocations[TakeOver].Count);
    }

    [TestMethod]
    public void ATextInputOfAPageThatWasNotPrerenderedShouldNotAskTheBrowser()
    {
        Context.AddBunitPersistentComponentState();

        RenderComponent<BitTextField>();
        RenderComponent<BitOtpInput>();

        Assert.AreEqual(0, Context.JSInterop.Invocations[TakeOver].Count);
    }

    [TestMethod]
    public void AHandOverThatFailsShouldLeaveTheInputWorking()
    {
        Context.AddBunitPersistentComponentState().Persist("BitPrerendered", true);

        AssertRenders(new TaskCanceledException());
        AssertRenders(new JSException("failed"));
        AssertRenders(new JSDisconnectedException("gone"));

        void AssertRenders(Exception exception)
        {
            Context.JSInterop.Setup<bool>(TakeOver, _ => true).SetException(exception);

            RenderComponent<BitTextField>().Find("input").Change("typed");
            RenderComponent<BitOtpInput>(p => p.Add(o => o.AutoFocus, true)).Find("input").Input("1");
            RenderComponent<BitPhoneInput>().Find("input").Input("1");
        }
    }

    [TestMethod,
     DataRow(true),
     DataRow(false)]
    public void AutoFocusShouldBeLeftOutWhileTheUserIsInAnotherInput(bool isUserElsewhere)
    {
        Context.AddBunitPersistentComponentState().Persist("BitPrerendered", true);
        Context.JSInterop.Setup<bool>(TakeOver, _ => true).SetResult(isUserElsewhere);

        RenderComponent<BitTextField>(p => p.Add(t => t.AutoFocus, true));
        RenderComponent<BitOtpInput>(p => p.Add(o => o.AutoFocus, true));
        RenderComponent<BitPhoneInput>(p => p.Add(i => i.AutoFocus, true));

        var focuses = Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");

        Assert.AreEqual(isUserElsewhere ? 0 : 3, focuses);
    }
}
