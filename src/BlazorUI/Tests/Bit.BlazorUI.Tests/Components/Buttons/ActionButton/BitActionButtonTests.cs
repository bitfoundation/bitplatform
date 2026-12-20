using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Buttons.ActionButton;

[TestClass]
public class BitActionButtonTests : BunitTestContext
{
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonDisabledTest(bool isEnabled)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var button = component.Find(".bit-acb");

        if (isEnabled)
        {
            Assert.IsFalse(button.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(button.ClassList.Contains("bit-dis"));
        }
    }

    [TestMethod,
        DataRow("Icon1"),
        DataRow("Icon2")
    ]
    public void BitActionButtonIconTest(string iconName)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
        });

        var icon = component.Find(".bit-icon");

        Assert.IsTrue(icon.ClassList.Contains($"bit-icon--{iconName}"));
    }

    [TestMethod,
        DataRow("fa-solid fa-house"),
        DataRow("bi bi-heart-fill")
    ]
    public void BitActionButtonIconParameterWithCssClassesTest(string cssClasses)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Icon, (BitIconInfo)cssClasses!);
        });

        var icon = component.Find(".bit-acb-ico");

        var classes = cssClasses.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        foreach (var cls in classes)
        {
            Assert.IsTrue(icon.ClassList.Contains(cls), $"Icon should contain class '{cls}'");
        }
    }

    [TestMethod]
    public void BitActionButtonIconInfoCssHelperTest()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Css("fa-solid fa-heart"));
        });

        var icon = component.Find(".bit-acb-ico");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(icon.ClassList.Contains("fa-heart"));
    }

    [TestMethod]
    public void BitActionButtonIconInfoFaHelperTest()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid rocket"));
        });

        var icon = component.Find(".bit-acb-ico");

        Assert.IsTrue(icon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(icon.ClassList.Contains("fa-rocket"));
    }

    [TestMethod]
    public void BitActionButtonIconInfoBiHelperTest()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Bi("github"));
        });

        var icon = component.Find(".bit-acb-ico");

        Assert.IsTrue(icon.ClassList.Contains("bi"));
        Assert.IsTrue(icon.ClassList.Contains("bi-github"));
    }

    [TestMethod]
    public void BitActionButtonIconTakesPrecedenceOverIconNameTest()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid house"));
            parameters.Add(p => p.IconName, "AddFriend");
        });

        var icon = component.Find(".bit-acb-ico");

        // Icon parameter should take precedence
        Assert.IsTrue(icon.ClassList.Contains("fa-solid"));
        Assert.IsTrue(icon.ClassList.Contains("fa-house"));
        
        // Should not contain IconName classes
        Assert.IsFalse(icon.ClassList.Contains("bit-icon"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--AddFriend"));
    }

    [TestMethod,
        DataRow("title1"),
        DataRow("title2")
    ]
    public void BitActionButtonTitleTest(string title)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Title, title);
        });

        var button = component.Find(".bit-acb");

        var expectedTitle = title;
        var actualTitle = button.GetAttribute("title");

        Assert.AreEqual(expectedTitle, actualTitle);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonOnClickTest(bool isEnabled)
    {
        var clicked = false;

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        var button = component.Find(".bit-acb");

        if (isEnabled)
        {
            Assert.IsFalse(button.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(button.ClassList.Contains("bit-dis"));
        }

        button.Click();

        var expected = isEnabled;
        var actual = clicked;

        Assert.AreEqual(expected, actual);
    }

    [TestMethod,
       DataRow(true, false, false),
       DataRow(true, true, false),
       DataRow(false, false, true),
       DataRow(false, true, false),
   ]
    public void BitActionButtonDisabledFocusTest(bool isEnabled, bool allowDisabledFocus, bool expectedResult)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        var button = component.Find(".bit-acb");

        var hasTabIndexAttr = button.HasAttribute("tabindex");

        Assert.AreEqual(expectedResult, hasTabIndexAttr);

        if (hasTabIndexAttr)
        {
            Assert.IsTrue(button?.GetAttribute("tabindex")?.Equals("-1"));
        }

    }

    [TestMethod,
        DataRow("description1"),
        DataRow("description2")
    ]
    public void BitActionButtonAriaDescriptionTest(string ariaDescription)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AriaDescription, ariaDescription);
        });

        var button = component.Find(".bit-acb");

        // aria-describedby takes an id, never the text itself: the description lives in a visually hidden
        // sibling the attribute points at, so it is read after the name without becoming part of it.
        var describedBy = button.GetAttribute("aria-describedby");
        Assert.AreEqual($"{component.Instance.UniqueId}-dsc", describedBy);

        var description = component.Find($"[id='{describedBy}']");
        Assert.AreEqual(ariaDescription, description.TextContent);
        Assert.IsTrue(description.ClassList.Contains("bit-acb-dsc"));
        Assert.IsFalse(button.Contains(description), "The description must not sit inside the button, or it would leak into its accessible name.");
    }

    [TestMethod]
    public void BitActionButtonWithoutAriaDescriptionShouldRenderNoDescription()
    {
        var component = RenderComponent<BitActionButton>();

        var button = component.Find(".bit-acb");

        Assert.IsFalse(button.HasAttribute("aria-describedby"));
        Assert.AreEqual(0, component.FindAll(".bit-acb-dsc").Count);
    }

    [TestMethod,
        DataRow("label1"),
        DataRow("label2")
    ]
    public void BitActionButtonAriaLabelTest(string ariaLabel)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, ariaLabel);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(ariaLabel, button.GetAttribute("aria-label"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitActionButtonAriaHiddenTest(bool ariaHidden)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AriaHidden, ariaHidden);
        });

        var button = component.Find(".bit-acb");

        // A valueless aria-hidden is not "true" to assistive technologies, so the attribute is either "true" or absent.
        Assert.AreEqual(ariaHidden, button.HasAttribute("aria-hidden"));
        Assert.AreEqual(ariaHidden ? "true" : null, button.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(true, null),
        DataRow(false, null),
        DataRow(true, "https://bitplatform.dev"),
        DataRow(false, "https://bitplatform.dev")
    ]
    public void BitActionButtonAutoFocusTest(bool autoFocus, string? href)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, autoFocus);
            parameters.Add(p => p.Href, href);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(autoFocus, button.HasAttribute("autofocus"));
    }

    // Autofocus pulls the focus on the first render, so it follows the same rule as the tab order: a button hidden
    // from assistive technologies, or a disabled one that is not kept focusable, must not take it.
    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public void BitActionButtonAriaHiddenShouldSuppressAutoFocus(string? href)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.AriaHidden, true);
        });

        var button = component.Find(".bit-acb");

        Assert.IsFalse(button.HasAttribute("autofocus"));
        Assert.AreEqual("-1", button.GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow(null, false, false),
        DataRow(null, true, true),
        DataRow("https://bitplatform.dev", false, false),
        DataRow("https://bitplatform.dev", true, true)
    ]
    public void BitActionButtonDisabledShouldSuppressAutoFocusUnlessDisabledFocusIsAllowed(string? href, bool allowDisabledFocus, bool expectedAutoFocus)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(expectedAutoFocus, button.HasAttribute("autofocus"));
    }

    // A false the component writes over a splatted attribute removes it, so the suppression reaches a hand-written
    // autofocus as well.
    [TestMethod]
    public void BitActionButtonShouldRemoveTheSplattedAutoFocusWhenAriaHidden()
    {
        var button = RenderSplatted(new() { ["autofocus"] = true, ["AriaHidden"] = true }).Find(".bit-acb");

        Assert.IsFalse(button.HasAttribute("autofocus"));
    }

    [TestMethod,
        DataRow(null),
        DataRow("my-form")
    ]
    public void BitActionButtonFormIdTest(string? formId)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.FormId, formId);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(formId, button.GetAttribute("form"));
    }

    // A null or false the component writes over a splatted attribute removes that attribute rather than
    // leaving it alone, so form and autofocus are resolved against what the page wrote by hand.
    [TestMethod]
    public void BitActionButtonShouldKeepTheSplattedFormAndAutoFocus()
    {
        var button = RenderSplatted(new() { ["form"] = "outer-form", ["autofocus"] = true }).Find(".bit-acb");

        Assert.AreEqual("outer-form", button.GetAttribute("form"));
        Assert.IsTrue(button.HasAttribute("autofocus"));
    }

    [TestMethod]
    public void BitActionButtonFormIdShouldWinOverTheSplattedForm()
    {
        var button = RenderSplatted(new() { ["form"] = "outer-form", ["FormId"] = "my-form" }).Find(".bit-acb");

        Assert.AreEqual("my-form", button.GetAttribute("form"));
    }

    // The attributes a page writes by hand reach the component the way @attributes sends them, which is the
    // only path a lowercase name matching a parameter of the component can take.
    private IRenderedComponent<BitActionButton> RenderSplatted(Dictionary<string, object> attributes)
    {
        return Context.Render<BitActionButton>(builder =>
        {
            builder.OpenComponent<BitActionButton>(0);
            builder.AddMultipleAttributes(1, attributes);
            builder.CloseComponent();
        });
    }

    [TestMethod]
    public void BitActionButtonIconUrlShouldRenderImageIcon()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconUrl, "/images/icon.svg");
            parameters.Add(p => p.Classes, new BitActionButtonClassStyles { Icon = "custom-icon" });
            parameters.Add(p => p.Styles, new BitActionButtonClassStyles { Icon = "width: 2rem;" });
            parameters.AddChildContent("Content");
        });

        var image = component.Find("img.bit-acb-icu");

        Assert.AreEqual("/images/icon.svg", image.GetAttribute("src"));
        Assert.AreEqual("", image.GetAttribute("alt"));
        Assert.AreEqual("true", image.GetAttribute("aria-hidden"));
        Assert.IsTrue(image.ClassList.Contains("custom-icon"));
        Assert.AreEqual("width: 2rem;", image.GetAttribute("style"));
        Assert.AreEqual(0, component.FindAll(".bit-acb-ico").Count);
    }

    [TestMethod]
    public void BitActionButtonIconNameShouldTakePrecedenceOverIconUrl()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Add");
            parameters.Add(p => p.IconUrl, "/images/icon.svg");
        });

        Assert.AreEqual(1, component.FindAll(".bit-acb-ico").Count);
        Assert.AreEqual(0, component.FindAll(".bit-acb-icu").Count);
    }

    [TestMethod]
    public void BitActionButtonIconUrlShouldBeReplacedBySpinnerWhileLoading()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconUrl, "/images/icon.svg");
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-acb-spn").Count);
        Assert.AreEqual(0, component.FindAll(".bit-acb-icu").Count);
    }

    [TestMethod]
    public void BitActionButtonIconTemplateShouldRenderInTheIconSlotHiddenFromAssistiveTechnologies()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.Classes, new BitActionButtonClassStyles { Icon = "custom-icon" });
            parameters.Add(p => p.Styles, new BitActionButtonClassStyles { Icon = "width: 2rem;" });
            parameters.AddChildContent("Content");
        });

        var slot = component.Find(".bit-acb-ict");

        Assert.AreEqual("span", slot.TagName, ignoreCase: true);
        Assert.AreEqual("true", slot.GetAttribute("aria-hidden"));
        Assert.IsTrue(slot.ClassList.Contains("custom-icon"));
        Assert.AreEqual("width: 2rem;", slot.GetAttribute("style"));
        Assert.AreEqual(1, slot.QuerySelectorAll(".custom-svg").Length);

        // It is a direct child of the inner wrapper, ahead of the content, so IconPlacement flips it as it does the icon.
        var inner = component.Find(".bit-acb-inn");

        Assert.AreEqual(2, inner.Children.Length);
        Assert.IsTrue(inner.Children[0].ClassList.Contains("bit-acb-ict"));
        Assert.IsTrue(inner.Children[1].ClassList.Contains("bit-acb-con"));
    }

    [TestMethod,
        DataRow(null, null, false),
        DataRow("AriaLabel", "Close", true),
        DataRow("aria-label", "Close", true),
        DataRow("aria-labelledby", "close-label", true)]
    public void BitActionButtonIconTemplateShouldBeHiddenOnlyWhileSomethingElseNamesTheButton(string? name, string? value, bool hidden)
    {
        // With nothing else to name it, the template is all a screen reader has, so an svg naming itself names the button.
        var attributes = new Dictionary<string, object>
        {
            [nameof(BitActionButton.IconTemplate)] = (RenderFragment)(b => b.AddMarkupContent(0, "<svg role=\"img\" aria-label=\"Close\"></svg>"))
        };

        if (name is not null)
        {
            attributes[name] = value!;
        }

        var slot = RenderSplatted(attributes).Find(".bit-acb-ict");

        Assert.AreEqual(hidden ? "true" : null, slot.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(false, true),
        DataRow(true, false)]
    public void BitActionButtonIconTemplateShouldBeHiddenOnlyWhileTheContentNamesTheButton(bool iconOnly, bool hidden)
    {
        // IconOnly drops the content, and with it the only name the button had.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, iconOnly);
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.AddChildContent("Copy");
        });

        Assert.AreEqual(hidden ? "true" : null, component.Find(".bit-acb-ict").GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(null, false),
        DataRow("   ", false),
        DataRow("Copy", true)]
    public void BitActionButtonIconTemplateShouldBeHiddenOnlyWhileTheContentRendersSomething(string? text, bool hidden)
    {
        // A ChildContent written around an @if that is false is set and renders nothing, so it names nothing either:
        // the template is then what names the button and stays exposed.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg role=\"img\" aria-label=\"Copy\"></svg>");
            parameters.AddChildContent(b =>
            {
                if (text is not null)
                {
                    b.AddContent(0, text);
                }
            });
        });

        Assert.AreEqual(hidden ? "true" : null, component.Find(".bit-acb-ict").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitActionButtonIconTemplateShouldKeepNamingTheButtonWhileLoading()
    {
        // The spinner takes the template's slot, so a template that is the button's only name is kept as
        // screen-reader-only text for as long as the button loads, and is back in its slot once it is done.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconTemplate, "<svg role=\"img\" aria-label=\"Copy\"></svg>");
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-acb-spn").Count);
        Assert.AreEqual(0, component.FindAll(".bit-acb-ict").Count);
        var kept = component.Find(".bit-acb-icn");
        Assert.IsNull(kept.GetAttribute("aria-hidden"));
        Assert.AreEqual("Copy", kept.QuerySelector("svg")!.GetAttribute("aria-label"));

        component.Render(parameters => parameters.Add(p => p.Loading, false));

        Assert.AreEqual(0, component.FindAll(".bit-acb-icn").Count);
        Assert.IsNull(component.Find(".bit-acb-ict").GetAttribute("aria-hidden"));
        Assert.AreEqual("Copy", component.Find(".bit-acb-ict svg").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitActionButtonIconTemplateShouldNotBeKeptWhileLoadingWhenSomethingElseNamesTheButton()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("Copy");
        });

        Assert.AreEqual(0, component.FindAll(".bit-acb-icn").Count);
        Assert.AreEqual(0, component.FindAll(".custom-svg").Count);
    }

    [TestMethod]
    public void BitActionButtonIconTemplateShouldTakePrecedenceOverIconIconNameAndIconUrl()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid house"));
            parameters.Add(p => p.IconName, "Add");
            parameters.Add(p => p.IconUrl, "/images/icon.svg");
        });

        Assert.AreEqual(1, component.FindAll(".bit-acb-ict .custom-svg").Count);
        Assert.AreEqual(0, component.FindAll(".bit-acb-ico").Count);
        Assert.AreEqual(0, component.FindAll(".bit-acb-icu").Count);
    }

    [TestMethod]
    public void BitActionButtonIconTemplateShouldKeepTheIconOnlyShape()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.AriaLabel, "Copy");
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.AddChildContent("Copy");
        });

        Assert.IsTrue(component.Find(".bit-acb").ClassList.Contains("bit-acb-ion"));
        Assert.AreEqual(0, component.FindAll(".bit-acb-con").Count);
        Assert.AreEqual(1, component.FindAll(".bit-acb-ict .custom-svg").Count);
    }

    [TestMethod]
    public void BitActionButtonIconTemplateShouldBeReplacedBySpinnerWhileLoading()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-acb-spn").Count);
        Assert.AreEqual(0, component.FindAll(".bit-acb-ict").Count);
    }

    [TestMethod,
        DataRow(null, true),
        DataRow(null, false),
        DataRow("", true),
        DataRow("", false),
        DataRow(" ", true),
        DataRow(" ", false),
        DataRow("href", true),
        DataRow("href", false)
    ]
    public void BitActionButtonShouldRenderExpectedElementBasedOnHref(string href, bool isEnabled)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var button = component.Find(".bit-acb");

        var expectedTag = href.HasValue() ? "a" : "button";

        var actualTag = button.TagName;

        Assert.AreEqual(expectedTag, actualTag, ignoreCase: true);
    }

    [TestMethod,
        DataRow(BitButtonType.Button),
        DataRow(BitButtonType.Submit),
        DataRow(BitButtonType.Reset)
    ]
    public void BitActionButtonTypeOfButtonTest(BitButtonType buttonType)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.ButtonType, buttonType);
        });

        var button = component.Find(".bit-acb");

        var expectedType = buttonType switch
        {
            BitButtonType.Button => "button",
            BitButtonType.Submit => "submit",
            BitButtonType.Reset => "reset",
            _ => throw new NotSupportedException(),
        };

        var actualType = button.GetAttribute("type");

        Assert.AreEqual(expectedType, actualType);
    }

    [TestMethod]
    public void BitActionButtonSubmitStateInEditContextTest()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.EditContext, new EditContext(this));
        });

        var button = component.Find(".bit-acb");

        var expectedType = "submit";
        var actualType = button.GetAttribute("type");

        Assert.AreEqual(expectedType, actualType);
    }

    [TestMethod]
    public void BitActionButtonButtonStateNotOverriddenInEditContextTest()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.EditContext, new EditContext(this));
            parameters.Add(p => p.ButtonType, BitButtonType.Button);
        });

        var button = component.Find(".bit-acb");

        var expectedType = "button";
        var actualType = button.GetAttribute("type");

        Assert.AreEqual(expectedType, actualType);
    }

    [TestMethod]
    public void BitActionButtonTabIndexIsRespectedWhenEnabled()
    {
        const string expectedTabIndex = "3";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.TabIndex, expectedTabIndex);
        });

        var button = component.Find(".bit-acb");

        var actualTabIndex = button.GetAttribute("tabindex");

        Assert.AreEqual(expectedTabIndex, actualTabIndex);
    }

    [TestMethod,
        DataRow(true, "href1"),
        DataRow(false, "href2")
    ]
    public void BitActionButtonAnchorRespectsEnabledState(bool isEnabled, string href)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var button = component.Find(".bit-acb");

        var expectedHrefPresence = isEnabled;

        Assert.AreEqual(expectedHrefPresence, button.HasAttribute("href"));

        // The disabled attribute is invalid HTML on anchor elements and must never be rendered there.
        Assert.IsFalse(button.HasAttribute("disabled"));
        Assert.AreEqual(isEnabled is false, button.HasAttribute("aria-disabled"));

        if (isEnabled)
        {
            Assert.AreEqual(href, button.GetAttribute("href"));
        }
        else
        {
            // An anchor without href loses its implicit role, so the link role is restored explicitly.
            Assert.AreEqual("link", button.GetAttribute("role"));
        }
    }

    [TestMethod,
        DataRow(BitColor.Primary),
        DataRow(BitColor.Secondary),
        DataRow(BitColor.Tertiary),
        DataRow(BitColor.Info),
        DataRow(BitColor.Success),
        DataRow(BitColor.Warning),
        DataRow(BitColor.SevereWarning),
        DataRow(BitColor.Error),
        DataRow(BitColor.PrimaryBackground),
        DataRow(BitColor.SecondaryBackground),
        DataRow(BitColor.TertiaryBackground),
        DataRow(BitColor.PrimaryForeground),
        DataRow(BitColor.SecondaryForeground),
        DataRow(BitColor.TertiaryForeground),
        DataRow(BitColor.PrimaryBorder),
        DataRow(BitColor.SecondaryBorder),
        DataRow(BitColor.TertiaryBorder),
        ]
    public void BitActionButtonColorClassTest(BitColor color)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var button = component.Find(".bit-acb");

        var expectedClass = GetColorClass(color);

        Assert.IsTrue(button.ClassList.Contains(expectedClass));
    }

    [TestMethod,
        DataRow(BitSize.Small),
        DataRow(BitSize.Medium),
        DataRow(BitSize.Large),
    ]
    public void BitActionButtonSizeClassTest(BitSize size)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        var button = component.Find(".bit-acb");

        var expectedClass = GetSizeClass(size);

        Assert.IsTrue(button.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitActionButtonShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitActionButton>();

        // An unset Color or Size publishes nothing, so the public --bit-ActionButton-* variables restyle the default
        // while an explicit value - which does publish its class - wins over them.
        var button = component.Find(".bit-acb");

        foreach (var color in Enum.GetValues<BitColor>())
        {
            Assert.IsFalse(button.ClassList.Contains(GetColorClass(color)), $"An unset Color published {GetColorClass(color)}.");
        }

        foreach (var size in Enum.GetValues<BitSize>())
        {
            Assert.IsFalse(button.ClassList.Contains(GetSizeClass(size)), $"An unset Size published {GetSizeClass(size)}.");
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonFullWidthClassTest(bool fullWidth)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.FullWidth, fullWidth);
        });

        var button = component.Find(".bit-acb");

        var expectedClassPresence = fullWidth;

        Assert.AreEqual(expectedClassPresence, button.ClassList.Contains("bit-acb-fwi"));
    }

    [TestMethod,
        DataRow(BitPlacement.Start),
        DataRow(BitPlacement.End),
        DataRow(null)
    ]
    public void BitActionButtonIconPlacementClassTest(BitPlacement? iconPosition)
    {
        var com = RenderComponent<BitActionButton>(parameters =>
        {
            if (iconPosition.HasValue)
            {
                parameters.Add(p => p.IconPlacement, iconPosition.Value);
            }
        });

        var bitButton = com.Find(".bit-acb");

        var expectedClassPresence = iconPosition == BitPlacement.End;

        Assert.AreEqual(expectedClassPresence, bitButton.ClassList.Contains("bit-acb-eni"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonUnderlinedClassTest(bool underlined)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Underlined, underlined);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Underlined content");
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(underlined, button.ClassList.Contains("bit-acb-und"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonIconOnlyClassTest(bool iconOnly)
    {
        // The class is what squares the box off, so it has to follow the parameter at runtime too.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, iconOnly);
            parameters.Add(p => p.IconName, "Phone");
            parameters.Add(p => p.AriaLabel, "Call");
            parameters.AddChildContent("Call");
        });

        Assert.AreEqual(iconOnly, component.Find(".bit-acb").ClassList.Contains("bit-acb-ion"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.IconOnly, iconOnly is false);
            parameters.Add(p => p.IconName, "Phone");
            parameters.Add(p => p.AriaLabel, "Call");
            parameters.AddChildContent("Call");
        });

        Assert.AreEqual(iconOnly is false, component.Find(".bit-acb").ClassList.Contains("bit-acb-ion"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonNoWrapClassTest(bool noWrap)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.NoWrap, noWrap);
            parameters.Add(p => p.FullWidth, true);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("A label longer than the room it has been given");
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(noWrap, button.ClassList.Contains("bit-acb-nwr"));

        // The class is registered on the builder, so flipping the parameter has to re-render it.
        component.Render(parameters =>
        {
            parameters.Add(p => p.NoWrap, noWrap is false);
            parameters.Add(p => p.FullWidth, true);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("A label longer than the room it has been given");
        });

        Assert.AreEqual(noWrap is false, component.Find(".bit-acb").ClassList.Contains("bit-acb-nwr"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonLoadingClassAndSpinnerTest(bool isLoading)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, isLoading);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Content");
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(isLoading, button.ClassList.Contains("bit-acb-lod"));
        Assert.AreEqual(isLoading, button.HasAttribute("aria-busy"));
        Assert.AreEqual(isLoading ? "true" : null, button.GetAttribute("aria-busy"));

        var spinners = component.FindAll(".bit-acb-spn");
        Assert.AreEqual(isLoading, spinners.Count == 1);

        // When loading, icon should be hidden
        var icons = component.FindAll(".bit-acb-ico");
        Assert.HasCount(isLoading ? 0 : 1, icons);
    }

    [TestMethod]
    public void BitActionButtonLoadingTemplateShouldReplaceDefaultSpinner()
    {
        const string loadingContent = "custom-loading";
        const string buttonContent = "Content";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconName, "Add");
            parameters.Add(p => p.LoadingTemplate, builder =>
            {
                builder.AddContent(0, loadingContent);
            });
            parameters.AddChildContent(buttonContent);
        });

        var button = component.Find(".bit-acb");

        // Default spinner should not be rendered
        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));

        // Icon should not be visible when loading
        Assert.IsEmpty(component.FindAll(".bit-acb-ico"));

        // Custom loading template should be rendered instead
        Assert.Contains(loadingContent, button.InnerHtml);

        // Content should not be rendered with LoadingTemplate
        Assert.DoesNotContain(buttonContent, button.InnerHtml);
    }

    [TestMethod,
        DataRow("https://bitplatform.dev", BitLinkRels.NoOpener | BitLinkRels.NoReferrer, "noopener noreferrer"),
        DataRow("#section", BitLinkRels.NoOpener | BitLinkRels.NoReferrer, null)
    ]
    public void BitActionButtonRelAttributeShouldFollowHrefRules(string href, BitLinkRels rel, string? expectedRel)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Rel, rel);
        });

        var button = component.Find(".bit-acb");

        var hasRelAttribute = button.HasAttribute("rel");

        Assert.AreEqual(string.IsNullOrEmpty(expectedRel) is false, hasRelAttribute);

        if (expectedRel is not null)
        {
            Assert.AreEqual(expectedRel, button.GetAttribute("rel"));
        }
    }

    [TestMethod]
    public void BitActionButtonShouldNotRenderIconWhenIconNameIsNull()
    {
        var component = RenderComponent<BitActionButton>();

        Assert.IsEmpty(component.FindAll(".bit-acb-ico"));
    }

    [TestMethod]
    public void BitActionButtonShouldHideContentWhenIconOnlyIsTrue()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Emoji2");
            parameters.AddChildContent("<span>content</span>");
        });

        var icon = component.Find(".bit-acb-ico");

        Assert.IsNotNull(icon);
        Assert.IsEmpty(component.FindAll(".bit-acb-con"));
    }

    [TestMethod]
    public void BitActionButtonShouldHideContentWhenIconOnlyIsTrueWithBody()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Emoji2");
            parameters.Add(p => p.Body, builder => builder.AddContent(0, "Body content"));
        });

        var icon = component.Find(".bit-acb-ico");

        Assert.IsNotNull(icon);
        Assert.IsEmpty(component.FindAll(".bit-acb-con"));
    }

    [TestMethod]
    public void BitActionButtonShouldApplyCustomClasses()
    {
        var rootClass = "root-class";
        var iconClass = "icon-class";
        var contentClass = "content-class";

        var classes = new BitActionButtonClassStyles
        {
            Root = rootClass,
            Icon = iconClass,
            Content = contentClass
        };

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Add");
            parameters.Add(p => p.Classes, classes);
            parameters.AddChildContent("<span>bit</span>");
        });

        var button = component.Find(".bit-acb");
        var icon = component.Find(".bit-acb-ico");
        var content = component.Find(".bit-acb-con");

        Assert.IsTrue(button.ClassList.Contains(rootClass));
        Assert.IsTrue(icon.ClassList.Contains(iconClass));
        Assert.IsTrue(content.ClassList.Contains(contentClass));
    }

    [TestMethod]
    public void BitActionButtonShouldApplyCustomStyles()
    {
        var rootStyle = "color: red;";
        var iconStyle = "margin: 4px;";
        var contentStyle = "padding: 8px;";

        var styles = new BitActionButtonClassStyles
        {
            Root = rootStyle,
            Icon = iconStyle,
            Content = contentStyle
        };

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Share");
            parameters.Add(p => p.Styles, styles);
            parameters.AddChildContent("<span>bit</span>");
        });

        var button = component.Find(".bit-acb");
        var icon = component.Find(".bit-acb-ico");
        var content = component.Find(".bit-acb-con");

        Assert.IsTrue(button.GetAttribute("style")?.Contains(rootStyle));
        Assert.AreEqual(iconStyle, icon.GetAttribute("style"));
        Assert.AreEqual(contentStyle, content.GetAttribute("style"));
    }

    [TestMethod]
    public void BitActionButtonShouldRenderChildContentWhenIconOnlyIsFalse()
    {
        const string content = "Action content";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.AddChildContent(content);
            parameters.Add(p => p.IconOnly, false);
        });

        var button = component.Find(".bit-acb");

        Assert.Contains(content, button.TextContent);
    }

    [TestMethod]
    public void BitActionButtonShouldRenderBodyWhenIconOnlyIsFalse()
    {
        const string bodyContent = "Body content";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Body, builder => builder.AddContent(0, bodyContent));
            parameters.Add(p => p.IconOnly, false);
        });

        var button = component.Find(".bit-acb");

        Assert.Contains(bodyContent, button.TextContent);
    }

    [TestMethod,
        DataRow("data-value", "ID-123"),
        DataRow("aria-test", "this is test")
    ]
    public void BitActionButtonShouldRespectArbitraryHtmlAttributes(string name, string value)
    {
        // Arbitrary HTML attributes are captured by BitComponentBase from unmatched parameters, so
        // supply them as raw component attributes (as real markup would) rather than via the builder,
        // which rejects unmatched params on components without [Parameter(CaptureUnmatchedValues)].
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitActionButton>(0);
            builder.AddAttribute(1, name, value);
            builder.CloseComponent();
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual(value, button.GetAttribute(name));
    }

    [TestMethod]
    public void BitActionButtonShouldRespectCascadingDir()
    {
        var component = RenderComponent<CascadingValue<BitDir>>(parameters =>
        {
            parameters.Add(p => p.Value, BitDir.Rtl);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitActionButton>(0);
                builder.CloseComponent();
            });
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual("rtl", button.GetAttribute("dir"));
    }

    [TestMethod]
    public void BitActionButtonInsideEditFormShouldSubmitForm()
    {
        var submitted = false;

        var component = RenderComponent<EditForm>(parameters =>
        {
            parameters.Add(p => p.Model, new object());
            parameters.Add(p => p.OnValidSubmit, _ => submitted = true);
            parameters.Add(p => p.ChildContent, (RenderFragment<EditContext>)((ec) => builder =>
            {
                builder.OpenComponent<BitActionButton>(0);
                builder.CloseComponent();
            }));
        });

        var form = component.Find("form");

        form.Submit();

        Assert.IsTrue(submitted);
    }

    [TestMethod]
    public void BitActionButtonTargetAttributeShouldRenderWhenHrefProvided()
    {
        const string href = "https://bitplatform.dev";
        const string target = "_blank";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Target, target);
        });

        var anchor = component.Find(".bit-acb");

        Assert.AreEqual(target, anchor.GetAttribute("target"));

        // A _blank target without an explicit Rel gets an automatic noopener for security.
        Assert.AreEqual("noopener", anchor.GetAttribute("rel"));
    }

    [TestMethod,
        DataRow("_BLANK", BitLinkRels.NoFollow, "nofollow noopener"),
        DataRow("_Blank", null, "noopener"),
        DataRow("_blank", BitLinkRels.Opener, "opener")
    ]
    public void BitActionButtonShouldHardenAnyCaseOfTheBlankTarget(string target, BitLinkRels? rel, string expectedRel)
    {
        // The browser matches the target keyword case-insensitively, so every spelling of _blank opens a new
        // tab - and an explicit Opener is the author asking for the opener back on purpose.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, target);
            parameters.Add(p => p.Rel, rel);
        });

        Assert.AreEqual(expectedRel, component.Find(".bit-acb").GetAttribute("rel"));
    }

    [TestMethod]
    public void BitActionButtonRenderPerformanceSmokeTest()
    {
        const int renderCount = 200;

        var stopwatch = Stopwatch.StartNew();

        for (var i = 0; i < renderCount; i++)
        {
            RenderComponent<BitActionButton>(parameters =>
            {
                parameters.Add(p => p.Title, $"title-{i}");
                parameters.Add(p => p.IconName, "Add");
                parameters.Add(p => p.Disabled, i % 3 == 0);
                parameters.Add(p => p.FullWidth, i % 2 == 0);
                parameters.Add(p => p.Href, i % 5 == 0 ? "https://bitplatform.dev" : null);
            });
        }

        stopwatch.Stop();

        Assert.IsTrue(stopwatch.Elapsed < TimeSpan.FromSeconds(5),
            $"Rendering {renderCount} BitActionButton instances took {stopwatch.Elapsed}.");
    }

    [TestMethod]
    public void BitActionButtonDynamicParameterUpdateShouldRefreshMarkup()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.IconName, "Add");
        });

        var button = component.Find(".bit-acb");
        var icon = component.Find(".bit-acb-ico");

        Assert.IsFalse(button.ClassList.Contains("bit-dis"));
        Assert.IsTrue(icon.ClassList.Contains("bit-icon--Add"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.IconName, "Delete");
        });

        Assert.IsTrue(button.ClassList.Contains("bit-dis"));
        Assert.IsTrue(icon.ClassList.Contains("bit-icon--Delete"));
    }

    [TestMethod]
    public void BitActionButtonRelShouldUpdateWhenHrefChanges()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev/docs");
            parameters.Add(p => p.Rel, BitLinkRels.NoOpener | BitLinkRels.NoReferrer);
        });

        var anchor = component.Find(".bit-acb");

        Assert.AreEqual("noopener noreferrer", anchor.GetAttribute("rel"));

        component.Render(parameters => parameters.Add(p => p.Href, "#section-one"));

        anchor = component.Find(".bit-acb");
        Assert.IsFalse(anchor.HasAttribute("rel"));

        component.Render(parameters => parameters.Add(p => p.Href, "/resources"));

        anchor = component.Find(".bit-acb");
        Assert.AreEqual("noopener noreferrer", anchor.GetAttribute("rel"));
    }

    [TestMethod,
        DataRow("5"),
        DataRow("50"),
    ]
    public void BitActionButtonTabIndexShouldRecoverAfterReEnable(string tabIndex)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.TabIndex, tabIndex);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual("-1", button.GetAttribute("tabindex"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        Assert.AreEqual(tabIndex, button.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitActionButtonShouldRenderInnerWrapper()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Content");
        });

        var innerWrapper = component.Find(".bit-acb-inn");

        Assert.IsNotNull(innerWrapper);
    }

    [TestMethod]
    public void BitActionButtonBodyParameterShouldWorkAsAliasForChildContent()
    {
        const string bodyContent = "Body content";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add<RenderFragment>(p => p.Body, builder => builder.AddContent(0, bodyContent));
        });

        var button = component.Find(".bit-acb");

        Assert.Contains(bodyContent, button.TextContent);
    }

    [TestMethod]
    public void BitActionButtonBodyShouldTakePrecedenceOverChildContent()
    {
        const string bodyContent = "Body content";
        const string childContent = "Child content";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add<RenderFragment>(p => p.Body, builder => builder.AddContent(0, bodyContent));
            parameters.AddChildContent(childContent);
        });

        var button = component.Find(".bit-acb");

        Assert.Contains(bodyContent, button.TextContent);
        Assert.DoesNotContain(childContent, button.TextContent);
    }

    [TestMethod]
    public void BitActionButtonLoadingShouldHideIconAndShowSpinner()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Content");
        });

        var icons = component.FindAll(".bit-acb-ico");
        var spinners = component.FindAll(".bit-acb-spn");

        Assert.IsEmpty(icons);
        Assert.HasCount(1, spinners);
    }

    [TestMethod]
    public void BitActionButtonLoadingWithLoadingTemplateShouldNotShowSpinner()
    {
        const string loadingText = "Loading...";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconName, "Add");
            parameters.Add(p => p.LoadingTemplate, builder => builder.AddContent(0, loadingText));
            parameters.AddChildContent("Content");
        });

        var spinners = component.FindAll(".bit-acb-spn");
        var button = component.Find(".bit-acb");

        Assert.IsEmpty(spinners);
        Assert.Contains(loadingText, button.TextContent);
    }

    [TestMethod]
    public void BitActionButtonLoadingWithIconOnlyShouldShowSpinner()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Add");
        });

        var spinners = component.FindAll(".bit-acb-spn");
        var icons = component.FindAll(".bit-acb-ico");

        Assert.HasCount(1, spinners);
        Assert.IsEmpty(icons);
    }

    [TestMethod]
    public void BitActionButtonLoadingStateShouldUpdateDynamically()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, false);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Content");
        });

        var button = component.Find(".bit-acb");

        Assert.IsFalse(button.ClassList.Contains("bit-acb-lod"));
        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));

        component.Render(parameters => parameters.Add(p => p.Loading, true));

        Assert.IsTrue(button.ClassList.Contains("bit-acb-lod"));
        Assert.HasCount(1, component.FindAll(".bit-acb-spn"));
    }

    [TestMethod]
    public void BitActionButtonIconPlacementEndShouldApplyClass()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconPlacement, BitPlacement.End);
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Content");
        });

        var button = component.Find(".bit-acb");
        var icon = component.Find(".bit-acb-ico");
        var content = component.Find(".bit-acb-con");

        Assert.IsTrue(button.ClassList.Contains("bit-acb-eni"));
        Assert.IsNotNull(icon);
        Assert.IsNotNull(content);
    }

    [TestMethod]
    public void BitActionButtonUnderlinedShouldApplyToInnerWrapper()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Underlined, true);
            parameters.Add(p => p.IconName, "Link");
            parameters.AddChildContent("Link text");
        });

        var button = component.Find(".bit-acb");
        var innerWrapper = component.Find(".bit-acb-inn");

        Assert.IsTrue(button.ClassList.Contains("bit-acb-und"));
        Assert.IsNotNull(innerWrapper);
    }

    [TestMethod]
    public void BitActionButtonShouldApplySpinnerClassesAndStyles()
    {
        var spinnerClass = "custom-spinner-class";
        var spinnerStyle = "border-color: red;";

        var classes = new BitActionButtonClassStyles
        {
            Spinner = spinnerClass
        };

        var styles = new BitActionButtonClassStyles
        {
            Spinner = spinnerStyle
        };

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.AddChildContent("Content");
        });

        var spinner = component.Find(".bit-acb-spn");

        Assert.IsTrue(spinner.ClassList.Contains(spinnerClass));
        Assert.IsTrue(spinner.GetAttribute("style")?.Contains(spinnerStyle));
    }

    [TestMethod]
    public void BitActionButtonFullWidthWithIconPlacementEndShouldWork()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.FullWidth, true);
            parameters.Add(p => p.IconPlacement, BitPlacement.End);
            parameters.Add(p => p.IconName, "Forward");
            parameters.AddChildContent("Full width");
        });

        var button = component.Find(".bit-acb");

        Assert.IsTrue(button.ClassList.Contains("bit-acb-fwi"));
        Assert.IsTrue(button.ClassList.Contains("bit-acb-eni"));
    }

    [TestMethod]
    public void BitActionButtonUnderlinedWithIconOnlyShouldWork()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Underlined, true);
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Link");
        });

        var button = component.Find(".bit-acb");

        Assert.IsTrue(button.ClassList.Contains("bit-acb-und"));
        Assert.IsNotNull(component.Find(".bit-acb-ico"));
    }

    [TestMethod]
    public void BitActionButtonLoadingTemplateWithIconAndContent()
    {
        const string loadingText = "Processing...";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconName, "Save");
            parameters.Add(p => p.LoadingTemplate, builder => builder.AddContent(0, loadingText));
            parameters.AddChildContent("Save changes");
        });

        var button = component.Find(".bit-acb");
        var spinners = component.FindAll(".bit-acb-spn");

        Assert.IsEmpty(spinners);
        Assert.Contains(loadingText, button.TextContent);
    }

    [TestMethod]
    public void BitActionButtonDisabledShouldIgnoreTheClickEvenWhileLoading()
    {
        var clicked = false;

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        var button = component.Find(".bit-acb");

        button.Click();

        Assert.IsFalse(clicked);
    }

    [TestMethod]
    public void BitActionButtonAnchorWithLoadingShouldRenderLoadingState()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("Content");
        });

        var anchor = component.Find(".bit-acb");

        Assert.AreEqual("true", anchor.GetAttribute("aria-busy"));
        Assert.IsTrue(anchor.ClassList.Contains("bit-acb-lod"));
        Assert.HasCount(1, component.FindAll(".bit-acb-spn"));

        // The href is removed while loading to prevent keyboard-driven navigation.
        Assert.IsFalse(anchor.HasAttribute("href"));
        Assert.AreEqual("link", anchor.GetAttribute("role"));
    }

    [TestMethod]
    public void BitActionButtonShouldRenderInnerWrapperForAnchor()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.IconName, "Globe");
            parameters.AddChildContent("Link");
        });

        var innerWrapper = component.Find(".bit-acb-inn");

        Assert.IsNotNull(innerWrapper);
    }


    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonDisabledSemanticsShouldFollowAllowDisabledFocus(bool allowDisabledFocus)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        var button = component.Find(".bit-acb");

        // With AllowDisabledFocus the native disabled attribute is replaced by aria-disabled,
        // keeping the button focusable and discoverable while its action stays suppressed.
        Assert.AreEqual(allowDisabledFocus is false, button.HasAttribute("disabled"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitActionButtonFocusableDisabledShouldNotInvokeOnClick()
    {
        var clicked = false;

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AllowDisabledFocus, true);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        component.Find(".bit-acb").Click();

        Assert.IsFalse(clicked);
    }

    [TestMethod]
    public async Task BitActionButtonAutoLoadingShouldEnterLoadingStateWhileAwaitingOnClick()
    {
        var tcs = new TaskCompletionSource();

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.OnClick, (MouseEventArgs _) => tcs.Task);
            parameters.AddChildContent("Content");
        });

        var button = component.Find(".bit-acb");

        var clickTask = button.ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() =>
        {
            Assert.IsTrue(component.Find(".bit-acb").ClassList.Contains("bit-acb-lod"));
            Assert.AreEqual("true", component.Find(".bit-acb").GetAttribute("aria-busy"));
            Assert.HasCount(1, component.FindAll(".bit-acb-spn"));
        });

        tcs.SetResult();
        await clickTask;

        component.WaitForAssertion(() =>
        {
            Assert.IsFalse(component.Find(".bit-acb").ClassList.Contains("bit-acb-lod"));
            Assert.IsEmpty(component.FindAll(".bit-acb-spn"));
        });
    }

    [TestMethod,
        DataRow(false, 1),
        DataRow(true, 2)
    ]
    public async Task BitActionButtonAutoLoadingShouldGuardAgainstDoubleClicks(bool reclickable, int expectedClickCount)
    {
        var clickCount = 0;
        var tcs = new TaskCompletionSource();

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.Reclickable, reclickable);
            parameters.Add(p => p.OnClick, (MouseEventArgs _) =>
            {
                clickCount++;
                return tcs.Task;
            });
        });

        var button = component.Find(".bit-acb");

        var firstClick = button.ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-acb").ClassList.Contains("bit-acb-lod")));

        var secondClick = button.ClickAsync(new MouseEventArgs());

        tcs.SetResult();
        await firstClick;
        await secondClick;

        Assert.AreEqual(expectedClickCount, clickCount);
    }

    [TestMethod]
    public async Task BitActionButtonAutoLoadingShouldResetLoadingWhenOnClickThrows()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.OnClick, (MouseEventArgs _) => throw new InvalidOperationException("test"));
        });

        var button = component.Find(".bit-acb");

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => button.ClickAsync(new MouseEventArgs()));

        Assert.IsFalse(component.Instance.Loading);
        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));
    }

    [TestMethod]
    public async Task BitActionButtonReclickShouldKeepTheLoadingStateUntilTheRunOfTheLastClickEnds()
    {
        var loadingStates = new List<bool>();
        var firstTcs = new TaskCompletionSource();
        var secondTcs = new TaskCompletionSource();
        var clickCount = 0;

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.Reclickable, true);
            parameters.Add(p => p.LoadingChanged, (bool value) => loadingStates.Add(value));
            parameters.Add(p => p.OnClick, (MouseEventArgs _) => ++clickCount == 1 ? firstTcs.Task : secondTcs.Task);
        });

        var button = component.Find(".bit-acb");

        var firstClick = button.ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.IsTrue(component.Instance.Loading));

        var secondClick = button.ClickAsync(new MouseEventArgs());

        component.WaitForAssertion(() => Assert.AreEqual(2, clickCount));

        // The first run ending must not clear the spinner of the second one, which is still in flight.
        firstTcs.SetResult();
        await firstClick;

        Assert.IsTrue(component.Instance.Loading);
        CollectionAssert.AreEqual(new List<bool> { true }, loadingStates);

        secondTcs.SetResult();
        await secondClick;

        Assert.IsFalse(component.Instance.Loading);
        CollectionAssert.AreEqual(new List<bool> { true, false }, loadingStates);
    }

    [TestMethod]
    public async Task BitActionButtonAutoLoadingShouldNotifyLoadingChanged()
    {
        var loadingStates = new List<bool>();
        var tcs = new TaskCompletionSource();

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.LoadingChanged, (bool value) => loadingStates.Add(value));
            parameters.Add(p => p.OnClick, (MouseEventArgs _) => tcs.Task);
        });

        var clickTask = component.Find(".bit-acb").ClickAsync(new MouseEventArgs());

        tcs.SetResult();
        await clickTask;

        CollectionAssert.AreEqual(new List<bool> { true, false }, loadingStates);
    }

    [TestMethod]
    public void BitActionButtonClickShouldBeIgnoredWhileLoading()
    {
        var clicked = false;

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        component.Find(".bit-acb").Click();

        Assert.IsFalse(clicked);
    }

    [TestMethod]
    public void BitActionButtonLoadingLabelShouldReplaceBodyAndFillStatusRegion()
    {
        const string loadingLabel = "Saving...";
        const string content = "Save";

        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingLabel, loadingLabel);
            parameters.AddChildContent(content);
        });

        var label = component.Find(".bit-acb-lbl");
        var status = component.Find(".bit-acb-sts");

        Assert.AreEqual(loadingLabel, label.TextContent);
        Assert.AreEqual("status", status.GetAttribute("role"));
        Assert.AreEqual(loadingLabel, status.TextContent);
        Assert.IsEmpty(component.FindAll(".bit-acb-con"));
    }

    [TestMethod]
    public void BitActionButtonStatusRegionShouldExistBeforeTheLoadingStarts()
    {
        // A live region only announces what changes inside one already in the document, so the region is rendered
        // from the first render - and left out altogether for a button whose loading has nothing to announce.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.AddChildContent("Save");
        });

        var status = component.Find(".bit-acb-sts");

        Assert.AreEqual(string.Empty, status.TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.LoadingLabel, null);
            parameters.AddChildContent("Save");
        });

        Assert.IsEmpty(component.FindAll(".bit-acb-sts"));
    }

    [TestMethod]
    public void BitActionButtonLoadingDelayShouldDeferSpinnerButGuardImmediately()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            // The delay runs on the wall clock from the render on, so it is long enough that a test thread held
            // up by a busy runner still reads the markup before the spinner arrives.
            parameters.Add(p => p.LoadingDelay, 500);
            parameters.AddChildContent("Content");
        });

        var button = component.Find(".bit-acb");

        // The click-guard applies immediately, but the spinner is deferred to avoid a flash on fast operations.
        Assert.IsTrue(button.ClassList.Contains("bit-acb-lod"));
        Assert.AreEqual("true", button.GetAttribute("aria-busy"));
        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));

        component.WaitForAssertion(() => Assert.HasCount(1, component.FindAll(".bit-acb-spn")), TimeSpan.FromSeconds(5));
    }

    [TestMethod,
        DataRow(null),
        DataRow(""),
        DataRow("report.pdf")
    ]
    public void BitActionButtonDownloadShouldRenderOnAnchor(string? download)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev/file");
            parameters.Add(p => p.Download, download);
        });

        var anchor = component.Find(".bit-acb");

        Assert.AreEqual(download is not null, anchor.HasAttribute("download"));

        if (download is not null)
        {
            Assert.AreEqual(download, anchor.GetAttribute("download"));
        }
    }

    [TestMethod,
        DataRow("_blank", null, "noopener"),
        DataRow("_blank", BitLinkRels.NoFollow, "nofollow noopener"),
        DataRow("_blank", BitLinkRels.NoReferrer, "noreferrer"),
        DataRow("_blank", BitLinkRels.NoOpener, "noopener"),
        DataRow("_self", null, null),
        DataRow(null, null, null)
    ]
    public void BitActionButtonShouldAutoAppendNoOpenerForBlankTarget(string? target, BitLinkRels? rel, string? expectedRel)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, target);

            if (rel.HasValue)
            {
                parameters.Add(p => p.Rel, rel.Value);
            }
        });

        var anchor = component.Find(".bit-acb");

        Assert.AreEqual(expectedRel is not null, anchor.HasAttribute("rel"));

        if (expectedRel is not null)
        {
            Assert.AreEqual(expectedRel, anchor.GetAttribute("rel"));
        }
    }

    [TestMethod]
    public void BitActionButtonIconShouldBeAriaHidden()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Add");
            parameters.AddChildContent("Content");
        });

        var icon = component.Find(".bit-acb-ico");

        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitActionButtonSpinnerShouldBeAriaHidden()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("Content");
        });

        var spinner = component.Find(".bit-acb-spn");

        Assert.AreEqual("true", spinner.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(false, false, null, "-1"),
        DataRow(false, true, null, "0"),
        DataRow(false, true, "3", "3"),
        DataRow(true, false, null, null),
        DataRow(true, false, "3", "3")
    ]
    public void BitActionButtonDisabledAnchorShouldOnlyBeFocusableWithAllowDisabledFocus(bool isEnabled, bool allowDisabledFocus, string? tabIndex, string? expectedTabIndex)
    {
        // A disabled anchor has no href, and an anchor without one is only focusable through an explicit tabindex.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
            parameters.Add(p => p.TabIndex, tabIndex);
        });

        var anchor = component.Find("a.bit-acb");

        Assert.AreEqual(expectedTabIndex, anchor.GetAttribute("tabindex"));
        Assert.AreEqual(isEnabled, anchor.HasAttribute("href"));
    }

    [TestMethod,
        DataRow(null, "0"),
        DataRow("3", "3")
    ]
    public void BitActionButtonLoadingAnchorShouldStayFocusable(string? tabIndex, string expectedTabIndex)
    {
        // The href is dropped while loading, so without an explicit tabindex the focus a keyboard user gave the
        // link would jump to the document the moment the click started the loading state.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.TabIndex, tabIndex);
        });

        var anchor = component.Find("a.bit-acb");

        Assert.IsFalse(anchor.HasAttribute("href"));
        Assert.AreEqual("true", anchor.GetAttribute("aria-busy"));
        Assert.AreEqual(expectedTabIndex, anchor.GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public void BitActionButtonAriaHiddenShouldRemoveTheButtonFromTheTabOrder(string? href)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.AriaHidden, true);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual("true", button.GetAttribute("aria-hidden"));
        Assert.AreEqual("-1", button.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitActionButtonIconAndContentShouldSitInsideInnerWrapperForIconPlacementEnd()
    {
        // The end position is a flex-direction flip on the inner wrapper, so the icon and the content have to
        // be its direct children for the flip to reorder them.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Forward");
            parameters.Add(p => p.IconPlacement, BitPlacement.End);
            parameters.AddChildContent("Next");
        });

        var inner = component.Find(".bit-acb-eni > .bit-acb-inn");

        Assert.IsNotNull(inner);
        Assert.AreEqual(2, inner.Children.Length);
        Assert.IsTrue(inner.Children[0].ClassList.Contains("bit-acb-ico"));
        Assert.IsTrue(inner.Children[1].ClassList.Contains("bit-acb-con"));
    }

    [TestMethod]
    public void BitActionButtonStatusRegionShouldSitOutsideTheControl()
    {
        // The live region carries the loading label for screen readers, and the button already shows it. Inside the
        // control the two would concatenate into its accessible name ("Saving... Saving..."), so it is a sibling.
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.AddChildContent("Save");
        });

        var control = component.Find(".bit-acb");
        var status = component.Find(".bit-acb-sts");

        Assert.IsFalse(control.Contains(status));
        Assert.AreEqual("Saving...", control.TextContent.Trim());
    }

    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public void BitActionButtonDescriptionShouldSitOutsideTheControl(string? href)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.AriaDescription, "SVG, 12 kilobytes");
            parameters.AddChildContent("Download");
        });

        var control = component.Find(".bit-acb");
        var description = component.Find(".bit-acb-dsc");

        Assert.IsFalse(control.Contains(description));
        Assert.AreEqual(description.Id, control.GetAttribute("aria-describedby"));
        Assert.AreEqual("Download", control.TextContent.Trim());
    }

    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public void BitActionButtonShouldKeepTheSplattedAriaAttributes(string? href)
    {
        // A hyphenated aria-* name never reaches the parameter that mirrors it, so it arrives as a splatted attribute -
        // which the component's own null would silently remove rather than leave alone.
        var control = RenderSplatted(new()
        {
            ["Href"] = href!,
            ["aria-label"] = "Splatted label",
            ["aria-describedby"] = "page-hint",
            ["aria-disabled"] = "true",
            ["aria-busy"] = "true"
        }).Find(".bit-acb");

        Assert.AreEqual("Splatted label", control.GetAttribute("aria-label"));
        Assert.AreEqual("page-hint", control.GetAttribute("aria-describedby"));
        Assert.AreEqual("true", control.GetAttribute("aria-disabled"));
        Assert.AreEqual("true", control.GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitActionButtonAriaDescriptionShouldJoinTheSplattedDescribedBy()
    {
        // aria-describedby is a list of ids, so the component's description is added to the page's rather than replacing it.
        var component = RenderSplatted(new()
        {
            ["AriaDescription"] = "SVG, 12 kilobytes",
            ["aria-describedby"] = "page-hint"
        });

        var describedBy = component.Find(".bit-acb").GetAttribute("aria-describedby");

        Assert.AreEqual($"page-hint {component.Find(".bit-acb-dsc").Id}", describedBy);
    }

    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public void BitActionButtonSplattedAriaHiddenShouldRemoveTheControlFromTheTabOrder(string? href)
    {
        var control = RenderSplatted(new()
        {
            ["Href"] = href!,
            ["AutoFocus"] = true,
            ["aria-hidden"] = "true"
        }).Find(".bit-acb");

        Assert.AreEqual("true", control.GetAttribute("aria-hidden"));
        Assert.AreEqual("-1", control.GetAttribute("tabindex"));
        Assert.IsFalse(control.HasAttribute("autofocus"));
    }

    [TestMethod]
    public void BitActionButtonSplattedRoleShouldSurviveTheDisabledAnchorsLinkRole()
    {
        var control = RenderSplatted(new()
        {
            ["Href"] = "https://bitplatform.dev",
            ["Disabled"] = false,
            ["role"] = "menuitem"
        }).Find(".bit-acb");

        Assert.AreEqual("menuitem", control.GetAttribute("role"));
    }

    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public async Task BitActionButtonFocusAsyncShouldFocusTheRootElement(string? href)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.AddChildContent("Focus me");
        });

        await component.Instance.FocusAsync();

        var invocation = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.HasCount(1, invocation);
    }

    [TestMethod]
    public void BitActionButtonShouldRenderTheBaseParametersOnItsRoot()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Id, "the-id");
            parameters.Add(p => p.Class, "the-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.ForceAnimation, true);
        });

        var button = component.Find(".bit-acb");

        Assert.AreEqual("the-id", button.Id);
        Assert.IsTrue(button.ClassList.Contains("the-class"));
        Assert.IsTrue(button.ClassList.Contains("bit-rtl"));
        Assert.IsTrue(button.ClassList.Contains("bit-fam"));
        Assert.AreEqual("rtl", button.GetAttribute("dir"));
        StringAssert.Contains(button.GetAttribute("style"), "margin: 1px;");
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitActionButtonShouldFollowTheVisibility(BitVisibility visibility, string? expectedStyle)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-acb").GetAttribute("style") ?? string.Empty;

        if (expectedStyle is null)
        {
            Assert.IsFalse(style.Contains("visibility") || style.Contains("display"));
        }
        else
        {
            StringAssert.Contains(style, expectedStyle);
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitActionButtonStopPropagationShouldBeRenderedOnTheClick(bool stopPropagation)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.StopPropagation, stopPropagation);
        });

        Assert.AreEqual(stopPropagation, component.Markup.Contains("onclick:stopPropagation"));
    }

    [TestMethod,
        DataRow(false, false, false, false),
        DataRow(true, false, false, true),
        DataRow(false, true, false, true),
        DataRow(false, true, true, false)
    ]
    public void BitActionButtonShouldSuppressTheNativeClickExactlyWhileItRefusesTheClick(bool disabled, bool isLoading, bool reclickable, bool expected)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, disabled);
            parameters.Add(p => p.Loading, isLoading);
            parameters.Add(p => p.Reclickable, reclickable);
        });

        Assert.AreEqual(expected, component.Markup.Contains("onclick:preventDefault"));
    }

    [TestMethod]
    public void BitActionButtonShouldKeepTheSplattedTitleAndDir()
    {
        // Both are written by the component, so without the resolution its null would remove what the page wrote by hand.
        var button = RenderSplatted(new() { ["title"] = "Splatted title", ["dir"] = "rtl" }).Find(".bit-acb");

        Assert.AreEqual("Splatted title", button.GetAttribute("title"));
        Assert.AreEqual("rtl", button.GetAttribute("dir"));
    }

    [TestMethod]
    public void BitActionButtonAnchorShouldKeepTheSplattedTargetAndDownload()
    {
        var anchor = RenderSplatted(new()
        {
            ["Href"] = "https://bitplatform.dev",
            ["target"] = "_blank",
            ["download"] = "logo.svg"
        }).Find("a.bit-acb");

        Assert.AreEqual("_blank", anchor.GetAttribute("target"));
        Assert.AreEqual("logo.svg", anchor.GetAttribute("download"));
        // a hand-written target opens the same new browsing context the parameter does, so it closes the same hole
        Assert.AreEqual("noopener", anchor.GetAttribute("rel"));
    }

    [TestMethod,
        DataRow("nofollow sponsored", "nofollow sponsored noopener"),
        DataRow("opener", "opener"),
        DataRow("noreferrer", "noreferrer")
    ]
    public void BitActionButtonBlankTargetShouldKeepTheSplattedRel(string splattedRel, string expectedRel)
    {
        // With no Rel parameter, the rel written by hand is the one the anchor carries: the new-tab noopener is
        // added to it, never put in its place, and one that already says what the opener should be is left alone.
        var anchor = RenderSplatted(new()
        {
            ["Href"] = "https://bitplatform.dev",
            ["Target"] = "_blank",
            ["rel"] = splattedRel
        }).Find("a.bit-acb");

        Assert.AreEqual(expectedRel, anchor.GetAttribute("rel"));
    }

    [TestMethod]
    public void BitActionButtonParametersShouldWinOverTheSplattedTitleTargetAndDir()
    {
        // Blazor matches parameter names regardless of case, so the splatted twins go through HtmlAttributes itself.
        var anchor = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "Parameter title");
            parameters.Add(p => p.Target, "_self");
            parameters.Add(p => p.Dir, BitDir.Ltr);
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object>
            {
                ["title"] = "Splatted title",
                ["target"] = "_blank",
                ["dir"] = "rtl"
            });
        }).Find("a.bit-acb");

        Assert.AreEqual("Parameter title", anchor.GetAttribute("title"));
        Assert.AreEqual("_self", anchor.GetAttribute("target"));
        Assert.AreEqual("ltr", anchor.GetAttribute("dir"));
        // the target the anchor actually renders stays in this tab, so there is nothing to harden
        Assert.IsFalse(anchor.HasAttribute("rel"));
    }

    [TestMethod]
    public void BitActionButtonIconOnlyShouldAnnounceTheLoadingLabelWithoutShowingIt()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconName, "Save");
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.AddChildContent("Save");
        });

        // the square of one glyph keeps its shape: the spinner alone is shown, and the label goes to the live region
        Assert.IsEmpty(component.FindAll(".bit-acb-lbl"));
        Assert.IsEmpty(component.FindAll(".bit-acb-con"));
        Assert.HasCount(1, component.FindAll(".bit-acb-spn"));
        Assert.AreEqual("Saving...", component.Find(".bit-acb-sts").TextContent);
    }

    [TestMethod]
    public void BitActionButtonShouldApplyLoadingLabelClassesAndStyles()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.Add(p => p.Classes, new BitActionButtonClassStyles { LoadingLabel = "custom-label" });
            parameters.Add(p => p.Styles, new BitActionButtonClassStyles { LoadingLabel = "color: red;" });
            parameters.AddChildContent("Save");
        });

        var label = component.Find(".bit-acb-lbl");

        Assert.IsTrue(label.ClassList.Contains("custom-label"));
        Assert.AreEqual("color: red;", label.GetAttribute("style"));
    }

    [TestMethod]
    public void BitActionButtonLoadingDelayShouldNeverShowTheSpinnerForALoadThatEndsInsideIt()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingDelay, 5000);
            parameters.AddChildContent("Save");
        });

        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));

        component.Render(parameters => parameters.Add(p => p.Loading, false));

        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));
        Assert.IsFalse(component.Find(".bit-acb").HasAttribute("aria-busy"));
        Assert.IsFalse(component.Find(".bit-acb").ClassList.Contains("bit-acb-lod"));
    }

    [TestMethod]
    public async Task BitActionButtonShouldDisposeCleanlyWhileALoadingDelayIsPending()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingDelay, 5000);
            parameters.AddChildContent("Save");
        });

        Assert.IsEmpty(component.FindAll(".bit-acb-spn"));

        // the pending delay is cancelled with the component rather than left to render into a disposed one
        await Context.DisposeComponentsAsync();
    }

    private static string GetColorClass(BitColor color) => color switch
    {
        BitColor.Primary => "bit-acb-pri",
        BitColor.Secondary => "bit-acb-sec",
        BitColor.Tertiary => "bit-acb-ter",
        BitColor.Info => "bit-acb-inf",
        BitColor.Success => "bit-acb-suc",
        BitColor.Warning => "bit-acb-wrn",
        BitColor.SevereWarning => "bit-acb-swr",
        BitColor.Error => "bit-acb-err",
        BitColor.PrimaryBackground => "bit-acb-pbg",
        BitColor.SecondaryBackground => "bit-acb-sbg",
        BitColor.TertiaryBackground => "bit-acb-tbg",
        BitColor.PrimaryForeground => "bit-acb-pfg",
        BitColor.SecondaryForeground => "bit-acb-sfg",
        BitColor.TertiaryForeground => "bit-acb-tfg",
        BitColor.PrimaryBorder => "bit-acb-pbr",
        BitColor.SecondaryBorder => "bit-acb-sbr",
        BitColor.TertiaryBorder => "bit-acb-tbr",
        _ => throw new ArgumentOutOfRangeException(nameof(color))
    };

    private static string GetSizeClass(BitSize size) => size switch
    {
        BitSize.Small => "bit-acb-sm",
        BitSize.Medium => "bit-acb-md",
        BitSize.Large => "bit-acb-lg",
        _ => throw new ArgumentOutOfRangeException(nameof(size))
    };

    [TestMethod,
        DataRow(true, 1),
        DataRow(false, 0)
    ]
    public void BitActionButtonAutoFocusShouldFocusTheButtonOnceOnTheFirstRender(bool autoFocus, int expectedFocusCalls)
    {
        // A browser honors the autofocus attribute only while the document loads, so the first interactive render
        // gives the focus itself - once, never again on a later render.
        var com = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, autoFocus);
            parameters.AddChildContent("Focus me");
        });

        com.Render();

        Assert.HasCount(expectedFocusCalls, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [TestMethod]
    public void BitActionButtonAutoFocusShouldNotFocusADisabledButtonThatIsNotKeptFocusable()
    {
        RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.HasCount(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [TestMethod,
        DataRow(false, true),
        DataRow(true, false)
    ]
    public void BitActionButtonLoadingShouldTakeThePointerAwayOnlyWhileItRefusesTheClick(bool reclickable, bool expectRefusingClass)
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Reclickable, reclickable);
            parameters.AddChildContent("Content");
        });

        var button = component.Find(".bit-acb");

        Assert.IsTrue(button.ClassList.Contains("bit-acb-lod"));
        Assert.AreEqual(expectRefusingClass, button.ClassList.Contains("bit-acb-lnc"));
    }

    [TestMethod]
    public void BitActionButtonLoadingShouldDropThePointerGuardOnceTheLoadingEnds()
    {
        var component = RenderComponent<BitActionButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("Content");
        });

        Assert.IsTrue(component.Find(".bit-acb").ClassList.Contains("bit-acb-lnc"));

        component.Render(parameters => parameters.Add(p => p.Loading, false));

        Assert.IsFalse(component.Find(".bit-acb").ClassList.Contains("bit-acb-lnc"));
    }
}
