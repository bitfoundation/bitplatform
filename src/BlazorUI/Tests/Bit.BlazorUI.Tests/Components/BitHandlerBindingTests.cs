using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components;

/// <summary>
/// An image, a link, a button and a persona bind an event only where something answers it: a click of a plain link or a
/// button of no handler, or the load of an avatar nothing waits on, is otherwise one dispatch and one render each. What
/// Blazor's preventDefault and stopPropagation need a bound handler for keeps one, and so does a subclass overriding
/// the protected handler.
/// </summary>
[TestClass]
public class BitHandlerBindingTests : BunitTestContext
{
    [TestInitialize]
    public void SetupJsInteropMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
    }

    [TestMethod]
    [DataRow("none", false)]
    [DataRow("OnClick", true)]
    [DataRow("Disabled", false)]
    public void AnImageShouldHearClicksAndKeysOnlyWhenClickable(string setup, bool bound)
    {
        var component = RenderComponent<BitImage>(parameters =>
        {
            parameters.Add(p => p.Src, "a.png");
            if (setup is not "none") parameters.Add(p => p.OnClick, (MouseEventArgs _) => { });
            if (setup is "Disabled") parameters.Add(p => p.Disabled, true);
        });
        var image = component.Find(".bit-img-img");

        Assert.AreEqual(bound, image.HasAttribute("blazor:onclick"));
        Assert.AreEqual(bound, image.HasAttribute("blazor:onkeydown"));
        Assert.AreEqual(bound, image.HasAttribute("blazor:onkeyup"));
        Assert.IsTrue(image.HasAttribute("blazor:onload"), "The load is heard for the fade and the placeholder.");
    }

    [TestMethod]
    [DataRow("https://bitplatform.dev", "none", false)]
    [DataRow(null, "none", false)]
    [DataRow("https://bitplatform.dev", "OnClick", true)]
    [DataRow("#top", "none", true)]
    [DataRow("#", "none", true)]
    [DataRow("https://bitplatform.dev", "PreventDefault", true)]
    [DataRow("https://bitplatform.dev", "StopPropagation", true)]
    [DataRow("https://bitplatform.dev", "Disabled", false)]
    public void ALinkShouldHearClicksOnlyWhereSomethingAnswersThem(string? href, string setup, bool bound)
    {
        var component = RenderComponent<BitLink>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            switch (setup)
            {
                case "OnClick": parameters.Add(p => p.OnClick, (MouseEventArgs _) => { }); break;
                case "PreventDefault": parameters.Add(p => p.PreventDefault, true); break;
                case "StopPropagation": parameters.Add(p => p.StopPropagation, true); break;
                case "Disabled": parameters.Add(p => p.Disabled, true).Add(p => p.OnClick, (MouseEventArgs _) => { }); break;
            }
        });

        Assert.AreEqual(bound, component.Find(".bit-lnk").HasAttribute("blazor:onclick"));
    }

    [TestMethod]
    public void ALinkSubclassOverridingItsHandlerShouldHearEveryClick()
    {
        var component = RenderComponent<CountingLink>(parameters => parameters.Add(p => p.Href, "https://bitplatform.dev"));

        component.Find(".bit-lnk").Click();

        Assert.AreEqual(1, component.Instance.Clicks);
    }

    [TestMethod]
    [DataRow("none", false)]
    [DataRow("OnClick", true)]
    [DataRow("AutoLoading", true)]
    [DataRow("Loading", true)]
    [DataRow("Disabled", true)]
    [DataRow("StopPropagation", true)]
    [DataRow("Href", false)]
    public void AButtonShouldHearClicksOnlyWhereSomethingAnswersThem(string setup, bool bound)
    {
        var component = RenderComponent<BitButton>(parameters =>
        {
            switch (setup)
            {
                case "OnClick": parameters.Add(p => p.OnClick, (bool _) => { }); break;
                case "AutoLoading": parameters.Add(p => p.AutoLoading, true); break;
                // The default of a loading button, or a disabled one kept focusable, is suppressed - which takes a handler.
                case "Loading": parameters.Add(p => p.Loading, true); break;
                case "Disabled": parameters.Add(p => p.Disabled, true).Add(p => p.AllowDisabledFocus, true); break;
                case "StopPropagation": parameters.Add(p => p.StopPropagation, true); break;
                case "Href": parameters.Add(p => p.Href, "https://bitplatform.dev"); break;
            }
        });

        Assert.AreEqual(bound, component.Find(".bit-btn").HasAttribute("blazor:onclick"));
    }

    [TestMethod]
    [DataRow("none", false)]
    [DataRow("OnClick", true)]
    [DataRow("AutoLoading", true)]
    [DataRow("Loading", true)]
    [DataRow("StopPropagation", true)]
    public void AnActionButtonShouldHearClicksOnlyWhereSomethingAnswersThem(string setup, bool bound)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            switch (setup)
            {
                case "OnClick": parameters.Add(p => p.OnClick, (MouseEventArgs _) => { }); break;
                case "AutoLoading": parameters.Add(p => p.AutoLoading, true); break;
                case "Loading": parameters.Add(p => p.Loading, true); break;
                case "StopPropagation": parameters.Add(p => p.StopPropagation, true); break;
            }
        });

        Assert.AreEqual(bound, component.Find(".bit-acb").HasAttribute("blazor:onclick"));
    }

    [TestMethod]
    public void AnActionButtonSubclassOverridingItsHandlerShouldHearEveryClick()
    {
        var component = RenderComponent<CountingActionButton>();

        component.Find(".bit-acb").Click();

        Assert.AreEqual(1, component.Instance.Clicks);
    }

    [TestMethod]
    [DataRow("none", false)]
    [DataRow("ShowInitialsUntilImageLoads", true)]
    [DataRow("OnImageLoad", true)]
    public void APersonaShouldHearItsImageLoadOnlyWhenSomethingWaitsOnIt(string setup, bool bound)
    {
        var component = RenderComponent<BitPersona>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "a.png");
            parameters.Add(p => p.PrimaryText, "Annie Lindqvist");
            if (setup is "ShowInitialsUntilImageLoads") parameters.Add(p => p.ShowInitialsUntilImageLoads, true);
            if (setup is "OnImageLoad") parameters.Add(p => p.OnImageLoad, (ProgressEventArgs _) => { });
        });
        var image = component.Find(".bit-prs-img");

        Assert.AreEqual(bound, image.HasAttribute("blazor:onload"));
        Assert.IsTrue(image.HasAttribute("blazor:onerror"), "A broken picture still gives way to the initials.");
    }

    [TestMethod]
    [DataRow(false, false, false)]
    [DataRow(true, false, false)]
    [DataRow(false, true, false)]
    [DataRow(true, true, true)]
    public void APersonaShouldHearTheEndOfItsFadeOnlyWhenItsInitialsWaitOnIt(bool untilLoads, bool fadeIn, bool bound)
    {
        var component = RenderComponent<BitPersona>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "a.png");
            parameters.Add(p => p.PrimaryText, "Annie Lindqvist");
            parameters.Add(p => p.ShowInitialsUntilImageLoads, untilLoads);
            parameters.Add(p => p.ImageFadeIn, fadeIn);
        });

        Assert.AreEqual(bound, component.Find(".bit-prs-img").HasAttribute("blazor:onanimationend"));
    }

    [TestMethod]
    public void APersonaShowingItsInitialsUntilTheImageLoadsShouldDropThemOnTheLoad()
    {
        var component = RenderComponent<BitPersona>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "a.png");
            parameters.Add(p => p.PrimaryText, "Annie Lindqvist");
            parameters.Add(p => p.ShowInitialsUntilImageLoads, true);
        });
        var initials = component.Markup;

        component.Find(".bit-prs-img").TriggerEvent("onload", new ProgressEventArgs());

        // The event renders the persona, with no render of its own.
        Assert.AreNotEqual(initials, component.Markup);
    }

    public class CountingLink : BitLink
    {
        public int Clicks { get; private set; }

        protected override Task HandleClick(MouseEventArgs e)
        {
            Clicks++;
            return base.HandleClick(e);
        }
    }

    public class CountingActionButton : BitActionButton
    {
        public int Clicks { get; private set; }

        protected override Task HandleOnClick(MouseEventArgs e)
        {
            Clicks++;
            return base.HandleOnClick(e);
        }
    }
}
