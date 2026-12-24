using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Buttons.Button;

[TestClass]
public class BitButtonTests : BunitTestContext
{
    [TestMethod,
        DataRow(true, BitVariant.Fill, "title"),
        DataRow(true, BitVariant.Outline, "title"),
        DataRow(false, BitVariant.Fill, "title"),
        DataRow(false, BitVariant.Outline, "title")
    ]
    public void BitButtonTest(bool isEnabled, BitVariant variant, string title)
    {
        var clicked = false;
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Variant, variant);
            parameters.Add(p => p.Title, title);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        var bitButton = com.Find(".bit-btn");

        if (isEnabled)
        {
            Assert.IsFalse(bitButton.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(bitButton.ClassList.Contains("bit-dis"));
        }

        if (variant == BitVariant.Fill)
        {
            Assert.IsTrue(bitButton.ClassList.Contains("bit-btn-fil"));
            Assert.IsFalse(bitButton.ClassList.Contains("bit-btn-otl"));
        }

        if (variant == BitVariant.Outline)
        {
            Assert.IsFalse(bitButton.ClassList.Contains("bit-btn-fil"));
            Assert.IsTrue(bitButton.ClassList.Contains("bit-btn-otl"));
        }

        Assert.AreEqual(title, bitButton.GetAttribute("title"));

        bitButton.Click();

        Assert.AreEqual(isEnabled, clicked);
    }

    [TestMethod,
        DataRow(true, BitVariant.Fill, false, false),
        DataRow(true, BitVariant.Outline, true, false),
        DataRow(false, BitVariant.Fill, false, true),
        DataRow(false, BitVariant.Outline, true, false),
    ]
    public void BitButtonDisabledFocusTest(bool isEnabled, BitVariant variant, bool allowDisabledFocus, bool expectedResult)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Variant, variant);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        var bitButton = com.Find(".bit-btn");

        var hasTabIndexAttr = bitButton.HasAttribute("tabindex");

        Assert.AreEqual(expectedResult, hasTabIndexAttr);

        if (hasTabIndexAttr)
        {
            Assert.IsTrue(bitButton?.GetAttribute("tabindex")?.Equals("-1"));
        }
    }

    [TestMethod,
         DataRow(true, BitVariant.Fill, "https://github.com/bitfoundation", "bit", "_blank"),
         DataRow(true, BitVariant.Outline, "https://github.com/bitfoundation", "bit", "_blank"),
         DataRow(false, BitVariant.Fill, "https://github.com/bitfoundation", "bit", "_blank"),
         DataRow(false, BitVariant.Outline, "https://github.com/bitfoundation", "bit", "_blank")
    ]
    public void BitAnchorButtonTest(bool isEnabled, BitVariant variant, string href, string title, string target)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Variant, variant);
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Title, title);
            parameters.Add(p => p.Target, target);
        });

        var bitButton = com.Find(".bit-btn");

        if (isEnabled)
        {
            Assert.AreEqual(target, bitButton.GetAttribute("target"));
            Assert.IsTrue(bitButton.HasAttribute("href"));
            Assert.IsFalse(bitButton.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(bitButton.ClassList.Contains("bit-dis"));
        }

        Assert.AreEqual(title, bitButton.GetAttribute("title"));
    }

    [TestMethod, DataRow("Detailed description")]
    public void BitButtonAriaDescriptionTest(string ariaDescription)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AriaDescription, ariaDescription);
        });

        var bitButton = com.Find(".bit-btn");

        var descriptionElement = com.Find(".bit-btn-dsc");

        Assert.AreEqual(descriptionElement.Id, bitButton.GetAttribute("aria-describedby"));

        Assert.AreEqual(ariaDescription, descriptionElement.TextContent);
    }

    [TestMethod, DataRow("Detailed label")]
    public void BitButtonAriaLabelTest(string ariaLabel)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, ariaLabel);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.IsTrue(bitButton.HasAttribute("aria-label"));
    }

    [TestMethod, DataRow(true), DataRow(false)]
    public void BitButtonAriaHiddenTest(bool ariaHidden)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AriaHidden, ariaHidden);
        });

        var bitButton = com.Find(".bit-btn");

        // A valueless aria-hidden is not "true" to assistive technologies, so the attribute is either "true" or absent.
        Assert.AreEqual(ariaHidden, bitButton.HasAttribute("aria-hidden"));
        Assert.AreEqual(ariaHidden ? "true" : null, bitButton.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(BitButtonType.Button),
        DataRow(BitButtonType.Submit),
        DataRow(BitButtonType.Reset)
    ]
    public void BitButtonTypeOfButtonTest(BitButtonType buttonType)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.ButtonType, buttonType);
        });

        var bitButton = com.Find(".bit-btn");

        var buttonTypeName = buttonType switch
        {
            BitButtonType.Button => "button",
            BitButtonType.Submit => "submit",
            BitButtonType.Reset => "reset",
            _ => throw new NotSupportedException(),
        };

        Assert.AreEqual(buttonTypeName, bitButton.GetAttribute("type"));
    }

    [TestMethod]
    public void BitButtonSubmitStateInEditContextTest()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.EditContext, new EditContext(this));
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("submit", bitButton.GetAttribute("type"));
    }

    [TestMethod]
    public void BitButtonButtonStateNotOverriddenInEditContextTest()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.EditContext, new EditContext(this));
            parameters.Add(p => p.ButtonType, BitButtonType.Button);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("button", bitButton.GetAttribute("type"));
    }

    [TestMethod,
         DataRow(BitColor.Info),
         DataRow(BitColor.Success),
         DataRow(BitColor.Warning),
         DataRow(BitColor.SevereWarning),
         DataRow(BitColor.Error),
    ]
    public void BitColorOfButtonTest(BitColor color)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var bitButton = com.Find(".bit-btn");

        var colorClassName = color switch
        {
            BitColor.Info => "bit-btn-inf",
            BitColor.Success => "bit-btn-suc",
            BitColor.Warning => "bit-btn-wrn",
            BitColor.SevereWarning => "bit-btn-swr",
            BitColor.Error => "bit-btn-err",
            _ => throw new ArgumentOutOfRangeException(nameof(color))
        };

        Assert.IsTrue(bitButton.ClassList.Contains(colorClassName));
    }

    [TestMethod,
         DataRow(BitSize.Small),
         DataRow(BitSize.Medium),
         DataRow(BitSize.Large),
    ]
    public void BitSizeOfButtonTest(BitSize size)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        var bitButton = com.Find(".bit-btn");

        var sizeClassName = size switch
        {
            BitSize.Small => "bit-btn-sm",
            BitSize.Medium => "bit-btn-md",
            BitSize.Large => "bit-btn-lg",
            _ => throw new ArgumentOutOfRangeException(nameof(size))
        };

        Assert.IsTrue(bitButton.ClassList.Contains(sizeClassName));
    }

    [TestMethod]
    public void BitButtonShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var com = RenderComponent<BitButton>();

        // An unset Color or Size publishes nothing, so the public --bit-Button-* variables restyle the default while
        // an explicit value - which does publish its class - wins over them.
        var bitButton = com.Find(".bit-btn");
        var published = new[]
        {
            "bit-btn-pri", "bit-btn-sec", "bit-btn-ter", "bit-btn-inf", "bit-btn-suc", "bit-btn-wrn", "bit-btn-swr", "bit-btn-err",
            "bit-btn-pbg", "bit-btn-sbg", "bit-btn-tbg", "bit-btn-pfg", "bit-btn-sfg", "bit-btn-tfg", "bit-btn-pbr", "bit-btn-sbr", "bit-btn-tbr",
            "bit-btn-sm", "bit-btn-md", "bit-btn-lg",
            "bit-btn-rnd",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(bitButton.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }

        // What is left is the root, the variant and the icon-only box a button with no content is.
        Assert.AreEqual(3, bitButton.ClassList.Length);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitButtonLoadingContentTest(bool isLoading)
    {
        const string textContent = "Hi";

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.PrimaryTemplate, textContent);
            parameters.Add(p => p.Loading, isLoading);
        });

        var bitButton = com.Find(".bit-btn");

        if (isLoading)
        {
            Assert.IsTrue(bitButton.ClassList.Contains("bit-btn-lda"));
            Assert.IsNotNull(com.Find(".bit-btn-ldg"));

            var hiddenContent = com.Find(".bit-btn-hcn");
            Assert.AreEqual(textContent, hiddenContent.TextContent.Trim());
        }
        else
        {
            Assert.IsFalse(bitButton.ClassList.Contains("bit-btn-lda"));
            Assert.AreEqual(textContent, bitButton.TextContent);
        }
    }

    [TestMethod,
        DataRow(BitPlacement.Top),
        DataRow(BitPlacement.End),
        DataRow(BitPlacement.Bottom),
        DataRow(BitPlacement.Start),
        DataRow(null),
    ]
    public void BitButtonLoaderTest(BitPlacement? labelPosition)
    {
        const string loadingLabel = "I'm Loading Label";

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingLabel, loadingLabel);
            if (labelPosition.HasValue)
            {
                parameters.Add(p => p.LoadingLabelPlacement, labelPosition.Value);
            }
        });

        var labelPositionClass = labelPosition switch
        {
            BitPlacement.Top => "bit-btn-top",
            BitPlacement.End => "bit-btn-end",
            BitPlacement.Bottom => "bit-btn-btm",
            BitPlacement.Start => "bit-btn-srt",
            _ => "bit-btn-end"
        };

        var loadingContainer = com.Find(".bit-btn-ldg");

        Assert.AreEqual(loadingLabel, com.Find(".bit-btn-lbl").TextContent.Trim());

        Assert.IsTrue(loadingContainer.ClassList.Contains(labelPositionClass));
    }

    [TestMethod,
        DataRow(BitPlacement.Start),
        DataRow(BitPlacement.End),
        DataRow(null)
    ]
    public void BitButtonIconPlacementClassTest(BitPlacement? iconPosition)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            if (iconPosition.HasValue)
            {
                parameters.Add(p => p.IconPlacement, iconPosition.Value);
            }
        });

        var bitButton = com.Find(".bit-btn");

        var expectedClassPresence = iconPosition == BitPlacement.End;

        Assert.AreEqual(expectedClassPresence, bitButton.ClassList.Contains("bit-btn-eni"));
    }

    [TestMethod,
        DataRow("5"),
        DataRow("50"),
        DataRow(null),
    ]
    public void BitButtonTabIndexShouldRecoverAfterReEnable(string? tabIndex)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AllowDisabledFocus, false);
            parameters.Add(p => p.TabIndex, tabIndex);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("-1", bitButton.GetAttribute("tabindex"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
        });

        if (tabIndex is null)
        {
            Assert.IsFalse(bitButton.HasAttribute("tabindex"));
        }
        else
        {
            Assert.AreEqual(tabIndex, bitButton.GetAttribute("tabindex"));
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonFullWidthClassTest(bool fullWidth)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.FullWidth, fullWidth);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(fullWidth, bitButton.ClassList.Contains("bit-btn-flw"));
    }

    [TestMethod,
        DataRow(BitColor.Primary),
        DataRow(BitColor.Secondary),
        DataRow(BitColor.Tertiary),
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
    public void BitButtonAllColorClassesTest(BitColor color)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var bitButton = com.Find(".bit-btn");

        var expectedClass = color switch
        {
            BitColor.Primary => "bit-btn-pri",
            BitColor.Secondary => "bit-btn-sec",
            BitColor.Tertiary => "bit-btn-ter",
            BitColor.Info => "bit-btn-inf",
            BitColor.Success => "bit-btn-suc",
            BitColor.Warning => "bit-btn-wrn",
            BitColor.SevereWarning => "bit-btn-swr",
            BitColor.Error => "bit-btn-err",
            BitColor.PrimaryBackground => "bit-btn-pbg",
            BitColor.SecondaryBackground => "bit-btn-sbg",
            BitColor.TertiaryBackground => "bit-btn-tbg",
            BitColor.PrimaryForeground => "bit-btn-pfg",
            BitColor.SecondaryForeground => "bit-btn-sfg",
            BitColor.TertiaryForeground => "bit-btn-tfg",
            BitColor.PrimaryBorder => "bit-btn-pbr",
            BitColor.SecondaryBorder => "bit-btn-sbr",
            BitColor.TertiaryBorder => "bit-btn-tbr",
            _ => "bit-btn-pri"
        };

        Assert.IsTrue(bitButton.ClassList.Contains(expectedClass));
    }

    [TestMethod,
        DataRow(null, true),
        DataRow(null, false),
        DataRow("", true),
        DataRow("", false),
        DataRow("href", true),
        DataRow("href", false)
    ]
    public void BitButtonShouldRenderExpectedElementBasedOnHref(string? href, bool isEnabled)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitButton = com.Find(".bit-btn");

        var expectedTag = href.HasValue() ? "a" : "button";

        Assert.AreEqual(expectedTag, bitButton.TagName, ignoreCase: true);
    }

    [TestMethod,
        DataRow("https://bitplatform.dev", BitLinkRels.NoOpener | BitLinkRels.NoReferrer, "noopener noreferrer"),
        DataRow("#section", BitLinkRels.NoOpener | BitLinkRels.NoReferrer, null)
    ]
    public void BitButtonRelAttributeShouldFollowHrefRules(string href, BitLinkRels rel, string? expectedRel)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Rel, rel);
        });

        var bitButton = com.Find(".bit-btn");

        var hasRelAttribute = bitButton.HasAttribute("rel");

        Assert.AreEqual(string.IsNullOrEmpty(expectedRel) is false, hasRelAttribute);

        if (expectedRel is not null)
        {
            Assert.AreEqual(expectedRel, bitButton.GetAttribute("rel"));
        }
    }

    [TestMethod]
    public void BitButtonDynamicParameterUpdateShouldRefreshMarkup()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.IconName, "Emoji");
        });

        var bitButton = com.Find(".bit-btn");

        Assert.IsFalse(bitButton.ClassList.Contains("bit-dis"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(bitButton.ClassList.Contains("bit-dis"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonFixedColorClassTest(bool fixedColor)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.FixedColor, fixedColor);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(fixedColor, bitButton.ClassList.Contains("bit-btn-fxc"));
    }

    [TestMethod,
        DataRow(true, true, false, null),
        DataRow(true, false, false, null),
        DataRow(false, true, false, "true"),
        DataRow(false, false, true, "true")
    ]
    public void BitButtonDisabledSemanticsTest(bool isEnabled, bool allowDisabledFocus, bool expectedDisabledAttribute, string? expectedAriaDisabled)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(expectedDisabledAttribute, bitButton.HasAttribute("disabled"));

        Assert.AreEqual(expectedAriaDisabled, bitButton.GetAttribute("aria-disabled"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonAriaBusyTest(bool isLoading)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, isLoading);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(isLoading ? "true" : null, bitButton.GetAttribute("aria-busy"));
    }

    [TestMethod,
        DataRow(false, false, null),
        DataRow(true, false, "true"),
        DataRow(true, true, null)
    ]
    public void BitButtonLoadingShouldBeReportedAsDisabledUnlessItIsReclickable(bool isLoading, bool reclickable, string? expectedAriaDisabled)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, isLoading);
            parameters.Add(p => p.Reclickable, reclickable);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(expectedAriaDisabled, bitButton.GetAttribute("aria-disabled"));

        // the class that stops the button pointing, and that keeps the hover and press rules off it, follows the same rule
        Assert.AreEqual(expectedAriaDisabled is not null, bitButton.ClassList.Contains("bit-btn-lnc"));
    }

    [TestMethod,
        DataRow("https://bitplatform.dev", "_blank", "noopener"),
        DataRow("https://bitplatform.dev", "_BLANK", "noopener"),
        DataRow("https://bitplatform.dev", "_self", null),
        DataRow("https://bitplatform.dev", null, null)
    ]
    public void BitButtonAutoRelNoOpenerTest(string href, string? target, string? expectedRel)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.Add(p => p.Target, target);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(expectedRel, bitButton.GetAttribute("rel"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonAnchorShouldRenderLoadingAndRespectReclickable(bool reclickable)
    {
        var clicked = false;
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Reclickable, reclickable);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("a", bitButton.TagName, ignoreCase: true);

        Assert.IsFalse(bitButton.HasAttribute("href"));

        Assert.AreEqual("0", bitButton.GetAttribute("tabindex"));

        Assert.IsNotNull(com.Find(".bit-btn-ldg"));

        bitButton.Click();

        Assert.AreEqual(reclickable, clicked);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonLoadingShouldRespectReclickable(bool reclickable)
    {
        var clicked = false;
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Reclickable, reclickable);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        com.Find(".bit-btn").Click();

        Assert.AreEqual(reclickable, clicked);
    }

    [TestMethod]
    public void BitButtonShouldApplyHiddenContentClassStyles()
    {
        var hiddenContentClass = "hidden-content-class";
        var hiddenContentStyle = "opacity: 0.5;";

        var classes = new BitButtonClassStyles
        {
            HiddenContent = hiddenContentClass
        };

        var styles = new BitButtonClassStyles
        {
            HiddenContent = hiddenContentStyle
        };

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.AddChildContent("Content");
        });

        var hiddenContent = com.Find(".bit-btn-hcn");

        Assert.IsTrue(hiddenContent.ClassList.Contains(hiddenContentClass));
        Assert.AreEqual(hiddenContentStyle, hiddenContent.GetAttribute("style"));
    }

    [TestMethod]
    public void BitButtonFormIdTest()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.FormId, "external-form");
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("external-form", bitButton.GetAttribute("form"));
    }

    [TestMethod]
    public void BitButtonDownloadTest()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev/report.pdf");
            parameters.Add(p => p.Download, "report.pdf");
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("report.pdf", bitButton.GetAttribute("download"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonAutoFocusTest(bool autoFocus)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, autoFocus);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(autoFocus, bitButton.HasAttribute("autofocus"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonNoWrapClassTest(bool noWrap)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.NoWrap, noWrap);
            parameters.AddChildContent("A very long label that does not fit");
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual(noWrap, bitButton.ClassList.Contains("bit-btn-nwr"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitButtonLoadingShouldOnlyBlockThePointerWhenItIsNotReclickable(bool reclickable)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Reclickable, reclickable);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.IsTrue(bitButton.ClassList.Contains("bit-btn-lda"));
        Assert.AreEqual(reclickable is false, bitButton.ClassList.Contains("bit-btn-lnc"));
    }

    [TestMethod]
    public void BitButtonIconShouldBeHiddenFromAssistiveTechnologies()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Emoji");
            parameters.AddChildContent("Label");
        });

        Assert.AreEqual("true", com.Find(".bit-btn-icn").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitButtonIconUrlShouldRenderAnEmptyAltAndBeHiddenFromAssistiveTechnologies()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconUrl, "/images/bit-logo.svg");
            parameters.AddChildContent("Label");
        });

        var img = com.Find(".bit-btn-icnu");

        Assert.AreEqual("/images/bit-logo.svg", img.GetAttribute("src"));
        Assert.AreEqual(string.Empty, img.GetAttribute("alt"));
        Assert.AreEqual("true", img.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitButtonLoadingLabelShouldBeAnnouncedFromALiveRegionAndKeptOutOfTheAccessibleName()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.AddChildContent("Save");
        });

        // the region exists from the first render, empty, so that the text arriving in it is a change it can announce
        var status = com.Find("span[role=status]");
        Assert.AreEqual(string.Empty, status.TextContent.Trim());

        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.AddChildContent("Save");
        });

        Assert.AreEqual("Saving...", com.Find("span[role=status]").TextContent.Trim());

        // the visual half of the loading state stays out of the accessible name, which keeps saying "Save"
        Assert.AreEqual("true", com.Find(".bit-btn-ldg").GetAttribute("aria-hidden"));
        Assert.IsFalse(com.Find(".bit-btn-hcn").HasAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitButtonWithoutLoadingLabelShouldRenderNoLiveRegion()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("Save");
        });

        Assert.AreEqual(0, com.FindAll("span[role=status]").Count);
    }

    [TestMethod]
    public void BitButtonAriaHiddenShouldTakeTheButtonOutOfTheTabOrderAndSuppressAutoFocus()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AriaHidden, true);
            parameters.Add(p => p.AutoFocus, true);
        });

        var bitButton = com.Find(".bit-btn");

        Assert.AreEqual("-1", bitButton.GetAttribute("tabindex"));
        Assert.IsFalse(bitButton.HasAttribute("autofocus"));
    }

    [TestMethod,
        DataRow(true, true),
        DataRow(false, false)
    ]
    public void BitButtonDisabledShouldSuppressAutoFocusUnlessDisabledFocusIsAllowed(bool allowDisabledFocus, bool expectedAutoFocus)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        Assert.AreEqual(expectedAutoFocus, com.Find(".bit-btn").HasAttribute("autofocus"));
    }

    [TestMethod,
        DataRow(false, true, "link"),
        DataRow(true, true, "link"),
        DataRow(true, false, null)
    ]
    public void BitButtonAnchorShouldKeepTheLinkRoleWhenItLosesItsHref(bool isEnabled, bool isLoading, string? expectedRole)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Loading, isLoading);
        });

        Assert.AreEqual(expectedRole, com.Find(".bit-btn").GetAttribute("role"));
    }

    [TestMethod]
    public void BitButtonShouldKeepTheSplattedAriaLabelAndForm()
    {
        var bitButton = RenderSplatted(new() { ["aria-label"] = "Splatted label", ["form"] = "splatted-form", ["autofocus"] = true }).Find(".bit-btn");

        Assert.AreEqual("Splatted label", bitButton.GetAttribute("aria-label"));
        Assert.AreEqual("splatted-form", bitButton.GetAttribute("form"));
        Assert.IsTrue(bitButton.HasAttribute("autofocus"));
    }

    [TestMethod]
    public void BitButtonParametersShouldWinOverTheSplattedAttributes()
    {
        var bitButton = RenderSplatted(new()
        {
            ["aria-label"] = "Splatted label",
            ["form"] = "splatted-form",
            [nameof(BitButton.AriaLabel)] = "Parameter label",
            [nameof(BitButton.FormId)] = "parameter-form"
        }).Find(".bit-btn");

        Assert.AreEqual("Parameter label", bitButton.GetAttribute("aria-label"));
        Assert.AreEqual("parameter-form", bitButton.GetAttribute("form"));
    }

    [TestMethod]
    public void BitButtonShouldMergeTheSplattedAriaDescribedByWithItsOwnDescription()
    {
        var com = RenderSplatted(new()
        {
            ["aria-describedby"] = "external-hint",
            [nameof(BitButton.AriaDescription)] = "The description"
        });

        var bitButton = com.Find(".bit-btn");
        var description = com.Find(".bit-btn-dsc");

        Assert.AreEqual($"external-hint {description.Id}", bitButton.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitButtonAriaHiddenShouldRemoveTheSplattedAutoFocus()
    {
        var bitButton = RenderSplatted(new() { ["autofocus"] = true, [nameof(BitButton.AriaHidden)] = true }).Find(".bit-btn");

        Assert.IsFalse(bitButton.HasAttribute("autofocus"));
    }

    [TestMethod]
    public void BitButtonShouldKeepTheSplattedTitleDirAndTabIndex()
    {
        var bitButton = RenderSplatted(new() { ["title"] = "Splatted title", ["dir"] = "rtl", ["tabindex"] = "3" }).Find(".bit-btn");

        Assert.AreEqual("Splatted title", bitButton.GetAttribute("title"));
        Assert.AreEqual("rtl", bitButton.GetAttribute("dir"));
        Assert.AreEqual("3", bitButton.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitButtonAnchorShouldKeepTheSplattedTargetAndDownload()
    {
        var anchor = RenderSplatted(new()
        {
            [nameof(BitButton.Href)] = "https://bitplatform.dev",
            ["target"] = "_blank",
            ["download"] = "logo.svg"
        }).Find(".bit-btn");

        Assert.AreEqual("_blank", anchor.GetAttribute("target"));
        Assert.AreEqual("logo.svg", anchor.GetAttribute("download"));
        // a hand-written target opens the same new browsing context the parameter does, so it closes the same hole
        Assert.AreEqual("noopener", anchor.GetAttribute("rel"));
    }

    [TestMethod]
    public void BitButtonSplattedBlankTargetShouldNotDuplicateAnAlreadyAskedForRel()
    {
        var anchor = RenderSplatted(new()
        {
            [nameof(BitButton.Href)] = "https://bitplatform.dev",
            [nameof(BitButton.Rel)] = BitLinkRels.NoReferrer,
            ["target"] = "_blank"
        }).Find(".bit-btn");

        Assert.AreEqual("noreferrer", anchor.GetAttribute("rel"));
    }

    [TestMethod,
        DataRow("nofollow sponsored", "nofollow sponsored noopener"),
        DataRow("opener", "opener"),
        DataRow("noreferrer", "noreferrer")
    ]
    public void BitButtonBlankTargetParameterShouldKeepTheSplattedRel(string splattedRel, string expectedRel)
    {
        // With no Rel parameter, the rel written by hand is the one the anchor carries: the new-tab noopener is
        // added to it, never put in its place, and one that already says what the opener should be is left alone.
        var anchor = RenderSplatted(new()
        {
            [nameof(BitButton.Href)] = "https://bitplatform.dev",
            [nameof(BitButton.Target)] = "_blank",
            ["rel"] = splattedRel
        }).Find(".bit-btn");

        Assert.AreEqual(expectedRel, anchor.GetAttribute("rel"));
    }

    [TestMethod]
    public void BitButtonSplattedBlankTargetShouldNotAddARelToAHashOnlyHref()
    {
        var anchor = RenderSplatted(new()
        {
            [nameof(BitButton.Href)] = "#section",
            ["target"] = "_blank"
        }).Find(".bit-btn");

        Assert.IsFalse(anchor.HasAttribute("rel"));
    }

    [TestMethod]
    public void BitButtonIconOnlyShouldKeepTheLabelAsTheAccessibleName()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Emoji");
            parameters.AddChildContent("Add an item");
        });

        Assert.IsEmpty(com.FindAll(".bit-btn-tcn"));
        Assert.AreEqual("Add an item", com.Find(".bit-btn-srl").TextContent.Trim());
    }

    [TestMethod]
    public void BitButtonIconOnlyWithoutAPrimaryLabelShouldFallBackToTheSecondaryText()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.SecondaryText, "secondary");
        });

        Assert.AreEqual("secondary", com.Find(".bit-btn-srl").TextContent.Trim());
    }

    [TestMethod,
        DataRow("aria-label"),
        DataRow("aria-labelledby")]
    public void BitButtonIconOnlyShouldDropTheScreenReaderLabelWhenTheButtonIsNamedByHand(string attribute)
    {
        var com = RenderSplatted(new()
        {
            [nameof(BitButton.IconOnly)] = true,
            [nameof(BitButton.IconName)] = "Emoji",
            [attribute] = "the-name"
        });

        Assert.IsEmpty(com.FindAll(".bit-btn-srl"));
    }

    [TestMethod]
    public void BitButtonIconOnlyShouldDropTheScreenReaderLabelWhenAnAriaLabelNamesIt()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.AriaLabel, "Add");
            parameters.AddChildContent("Add an item");
        });

        Assert.IsEmpty(com.FindAll(".bit-btn-srl"));
    }

    [TestMethod]
    public void BitButtonIconOnlyShouldKeepTheAccessibleNameWhileItIsLoading()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconName, "Emoji");
            parameters.AddChildContent("Add an item");
        });

        Assert.AreEqual("Add an item", com.Find(".bit-btn-hcn .bit-btn-srl").TextContent.Trim());
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitButtonRoundedClassTest(bool rounded)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Rounded, rounded);
        });

        Assert.AreEqual(rounded, com.Find(".bit-btn").ClassList.Contains("bit-btn-rnd"));
    }

    // The attributes a page writes by hand reach the component the way @attributes sends them, which is the
    // only path a lowercase name matching a parameter of the component can take.
    private IRenderedComponent<BitButton> RenderSplatted(Dictionary<string, object> attributes)
    {
        return Context.Render<BitButton>(builder =>
        {
            builder.OpenComponent<BitButton>(0);
            builder.AddMultipleAttributes(1, attributes);
            builder.CloseComponent();
        });
    }

    [TestMethod]
    public void BitButtonLoadingDelayShouldDeferTheSpinnerButNotTheState()
    {
        // The delay runs on the wall clock from the render on, so it is long enough that a test thread held up by
        // a busy runner still reads the markup before the spinner arrives, and the spinner is then waited for
        // rather than slept for.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingDelay, 500);
            parameters.AddChildContent("Save");
        });

        // the state is immediate - the click is already blocked and aria-busy is already rendered
        Assert.AreEqual("true", com.Find(".bit-btn").GetAttribute("aria-busy"));
        Assert.AreEqual(0, com.FindAll(".bit-btn-spn").Count);

        com.WaitForAssertion(() => Assert.AreEqual(1, com.FindAll(".bit-btn-spn").Count), TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task BitButtonLoadingDelayShouldShowTheSpinnerOfAnAutoLoadingClickThatOutlastsIt()
    {
        var tsc = new TaskCompletionSource();

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            // long enough that a test thread held up by a busy runner still reads the markup inside it
            parameters.Add(p => p.LoadingDelay, 500);
            parameters.Add(p => p.OnClick, EventCallback.Factory.Create<bool>(this, () => tsc.Task));
            parameters.AddChildContent("Save");
        });

        var click = com.Find(".bit-btn").ClickAsync(new());

        // the handler is still running, but the spinner is still being held back by the delay
        Assert.AreEqual(0, com.FindAll(".bit-btn-spn").Count);

        com.WaitForAssertion(() => Assert.AreEqual(1, com.FindAll(".bit-btn-spn").Count), TimeSpan.FromSeconds(5));

        tsc.SetResult();
        await click;

        Assert.AreEqual(0, com.FindAll(".bit-btn-spn").Count);
    }

    [TestMethod]
    public async Task BitButtonAutoLoadingShouldLeaveTheLoadingStateWhenTheHandlerThrows()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.OnClick, EventCallback.Factory.Create<bool>(this, () => throw new InvalidOperationException("boom")));
            parameters.AddChildContent("Save");
        });

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => com.Find(".bit-btn").ClickAsync(new()));

        Assert.IsFalse(com.Instance.Loading);
        Assert.AreEqual(0, com.FindAll(".bit-btn-spn").Count);
    }

    [TestMethod]
    public void BitButtonFloatOffsetShouldWriteThePublicCssVariable()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.FloatOffset, "2rem");
        });

        StringAssert.Contains(com.Find(".bit-btn").GetAttribute("style"), "--bit-Button-float-offset:2rem");
    }

    [TestMethod,
        DataRow("16", "16px"),
        DataRow(" 12.5 ", "12.5px"),
        DataRow("0", "0px"),
        DataRow("2rem", "2rem"),
        DataRow("5%", "5%"),
        DataRow("calc(1rem + 2px)", "calc(1rem + 2px)")]
    public void BitButtonFloatOffsetShouldReadABareNumberAsPixels(string offset, string expected)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.FloatOffset, offset);
        });

        StringAssert.Contains(com.Find(".bit-btn").GetAttribute("style"), $"--bit-Button-float-offset:{expected}");
    }

    [TestMethod,
        DataRow(null),
        DataRow(BitVariant.Fill)]
    public void BitButtonGradientShouldFillAFillButton(BitVariant? variant)
    {
        const string gradient = "linear-gradient(96deg, #524add 10%, #0d71bf 90%)";

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Variant, variant);
            parameters.Add(p => p.Gradient, gradient);
        });

        var root = com.Find(".bit-btn");

        // The class carries the layering, the border and the states, and the gradient itself is published as a private
        // variable rather than as an inline background-image, which would outrank the disabled and forced-colors rules.
        Assert.IsTrue(root.ClassList.Contains("bit-btn-grd"));
        Assert.AreEqual($"--bit-btn-grd:{gradient}", root.GetAttribute("style"));
    }

    [TestMethod,
        DataRow(BitVariant.Outline),
        DataRow(BitVariant.Text)]
    public void BitButtonGradientShouldBeIgnoredByAVariantWithoutAFill(BitVariant variant)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Variant, variant);
            parameters.Add(p => p.Gradient, "linear-gradient(red, blue)");
        });

        var root = com.Find(".bit-btn");

        Assert.IsFalse(root.ClassList.Contains("bit-btn-grd"));
        Assert.IsFalse(root.HasAttribute("style"));
    }

    [TestMethod]
    public void BitButtonGradientShouldFollowTheVariantAndTheValue()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Gradient, "linear-gradient(red, blue)");
        });

        com.Render(parameters => parameters.Add(p => p.Variant, BitVariant.Outline));

        Assert.IsFalse(com.Find(".bit-btn").ClassList.Contains("bit-btn-grd"));
        Assert.IsFalse(com.Find(".bit-btn").HasAttribute("style"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Variant, BitVariant.Fill);
            parameters.Add(p => p.Gradient, "radial-gradient(gold, orange)");
        });

        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-grd"));
        Assert.AreEqual("--bit-btn-grd:radial-gradient(gold, orange)", com.Find(".bit-btn").GetAttribute("style"));

        com.Render(parameters => parameters.Add(p => p.Gradient, (string?)null));

        Assert.IsFalse(com.Find(".bit-btn").ClassList.Contains("bit-btn-grd"));
        Assert.IsFalse(com.Find(".bit-btn").HasAttribute("style"));
    }

    [TestMethod]
    public void BitButtonGradientShouldStayOnADisabledButtonForTheStylesheetToTakeAway()
    {
        // The disabled fill is the stylesheet's to paint (.bit-btn-grd.bit-dis), so the markup keeps saying what was asked
        // for and a button enabled again gets its gradient back without a render of its own.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Gradient, "linear-gradient(red, blue)");
        });

        var root = com.Find(".bit-btn");

        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        Assert.IsTrue(root.ClassList.Contains("bit-btn-grd"));
    }

    [TestMethod,
        DataRow("linear-gradient(red,blue);position:fixed;inset:0;z-index:9999"),
        DataRow("linear-gradient(red, blue)}.x{color:red"),
        DataRow("linear-gradient(red, blue));color:red"),
        DataRow("linear-gradient(red, blue"),
        DataRow("linear-gradient(red, blue) /* ( */;color:red"),
        DataRow("url(\"a\nb\");color:red"),
        DataRow("url('a.png)"),
        DataRow("url(a\");color:red;--x:\")"),
        DataRow("url(a');color:red;--x:')"),
        DataRow("url(a();color:red;--x:)"),
        DataRow("URL(a();color:red;--x:)"),
        DataRow("\\75 rl(a();color:red;--x:)"),
        DataRow("u\\rl(a();color:red;--x:)"),
        DataRow("url(a b;color:red;--x:)"),
        DataRow("url(a\\\n;color:red;--x:)"),
        DataRow("url(a.png")]
    public void BitButtonGradientShouldIgnoreAValueThatIsNotOneCssValue(string gradient)
    {
        // The gradient is written into the style attribute of the root, where a semicolon or a brace at its top level would
        // add declarations of the value's own to the button.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Gradient, gradient);
        });

        var root = com.Find(".bit-btn");

        Assert.IsFalse(root.ClassList.Contains("bit-btn-grd"));
        Assert.IsFalse(root.HasAttribute("style"));
    }

    [TestMethod,
        DataRow("linear-gradient(96deg, #524add 10%, #0d71bf 90%), radial-gradient(circle at 0 0, gold, transparent)"),
        DataRow("url(\"data:image/svg+xml;utf8,<svg xmlns='http://www.w3.org/2000/svg'/>\"), linear-gradient(red, blue)"),
        DataRow("url(data:image/png;base64,iVBORw0KGgo=)"),
        DataRow("linear-gradient(\"a;b\", red)"),
        DataRow("URL( \"a;b.png\" ), linear-gradient(red, blue)"),
        DataRow("url( data:image/png;base64,iVBORw0KGgo= ), linear-gradient(red, blue)"),
        DataRow("url(a\\)b.png), linear-gradient(red, blue)"),
        DataRow("my-url(a(b), \"c\")")]
    public void BitButtonGradientShouldKeepASemicolonInsideABracketOrAString(string gradient)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Gradient, gradient);
        });

        var root = com.Find(".bit-btn");

        Assert.IsTrue(root.ClassList.Contains("bit-btn-grd"));
        Assert.AreEqual($"--bit-btn-grd:{gradient}", root.GetAttribute("style"));
    }

    [TestMethod]
    public void BitButtonShouldNotAddNoOpenerWhenNoReferrerIsAlreadyAskedFor()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, "_blank");
            parameters.Add(p => p.Rel, BitLinkRels.NoReferrer);
        });

        Assert.AreEqual("noreferrer", com.Find(".bit-btn").GetAttribute("rel"));
    }

    [TestMethod,
        DataRow("Emoji"),
        DataRow("Save")
    ]
    public void BitButtonIconNameShouldRenderTheBuiltInGlyph(string iconName)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
        });

        var icon = com.Find(".bit-btn-icn");

        Assert.IsTrue(icon.ClassList.Contains("bit-icon"));
        Assert.IsTrue(icon.ClassList.Contains($"bit-icon--{iconName}"));
    }

    [TestMethod]
    public void BitButtonIconInfoHelpersShouldRenderTheExternalLibrarysOwnClasses()
    {
        var css = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Css("fa-solid fa-heart"));
        });

        Assert.IsTrue(css.Find(".bit-btn-icn").ClassList.Contains("fa-solid"));
        Assert.IsTrue(css.Find(".bit-btn-icn").ClassList.Contains("fa-heart"));

        var fa = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid rocket"));
        });

        Assert.IsTrue(fa.Find(".bit-btn-icn").ClassList.Contains("fa-solid"));
        Assert.IsTrue(fa.Find(".bit-btn-icn").ClassList.Contains("fa-rocket"));

        var bi = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Bi("github"));
        });

        Assert.IsTrue(bi.Find(".bit-btn-icn").ClassList.Contains("bi"));
        Assert.IsTrue(bi.Find(".bit-btn-icn").ClassList.Contains("bi-github"));
    }

    [TestMethod]
    public void BitButtonIconShouldTakePrecedenceOverIconNameAndIconUrl()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid house"));
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.IconUrl, "/images/bit-logo.svg");
        });

        var icon = com.Find(".bit-btn-icn");

        Assert.IsTrue(icon.ClassList.Contains("fa-house"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--Emoji"));
        Assert.IsEmpty(com.FindAll(".bit-btn-icnu"));
    }

    [TestMethod]
    public void BitButtonIconNameShouldTakePrecedenceOverIconUrl()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.IconUrl, "/images/bit-logo.svg");
        });

        Assert.HasCount(1, com.FindAll(".bit-btn-icn"));
        Assert.IsEmpty(com.FindAll(".bit-btn-icnu"));
    }

    [TestMethod]
    public void BitButtonIconUrlShouldRenderAnImageThatKeepsTheIconClassStyles()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconUrl, "/images/bit-logo.svg");
            parameters.Add(p => p.Classes, new BitButtonClassStyles { Icon = "custom-icon" });
            parameters.AddChildContent("Download");
        });

        var image = com.Find(".bit-btn-icnu");

        Assert.AreEqual("img", image.TagName, ignoreCase: true);
        Assert.AreEqual("/images/bit-logo.svg", image.GetAttribute("src"));
        Assert.IsTrue(image.ClassList.Contains("custom-icon"));
    }

    [TestMethod]
    public void BitButtonIconTemplateShouldRenderInTheIconSlotHiddenFromAssistiveTechnologies()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.Classes, new BitButtonClassStyles { Icon = "custom-icon" });
            parameters.Add(p => p.Styles, new BitButtonClassStyles { Icon = "color: red;" });
            parameters.AddChildContent("Label");
        });

        var slot = com.Find(".bit-btn-ict");

        Assert.AreEqual("span", slot.TagName, ignoreCase: true);
        Assert.AreEqual("true", slot.GetAttribute("aria-hidden"));
        Assert.IsTrue(slot.ClassList.Contains("custom-icon"));
        Assert.AreEqual("color: red;", slot.GetAttribute("style"));
        Assert.HasCount(1, slot.QuerySelectorAll(".custom-svg"));

        // It takes the place the icon has: ahead of the text, which IconPlacement moves it after through the root.
        Assert.IsTrue(com.Find(".bit-btn").FirstElementChild!.ClassList.Contains("bit-btn-ict"));
        Assert.AreEqual("Label", com.Find(".bit-btn-prt").TextContent.Trim());
    }

    [TestMethod,
        DataRow(null, null, false),
        DataRow("AriaLabel", "Close", true),
        DataRow("aria-label", "Close", true),
        DataRow("aria-labelledby", "close-label", true),
        DataRow("SecondaryText", "Close", true)]
    public void BitButtonIconTemplateShouldBeHiddenOnlyWhileSomethingElseNamesTheButton(string? name, string? value, bool hidden)
    {
        // With nothing else to name it, the template is all a screen reader has, so an svg naming itself names the button.
        var attributes = new Dictionary<string, object>
        {
            [nameof(BitButton.IconTemplate)] = (RenderFragment)(b => b.AddMarkupContent(0, "<svg role=\"img\" aria-label=\"Close\"></svg>"))
        };

        if (name is not null)
        {
            attributes[name] = value!;
        }

        var slot = RenderSplatted(attributes).Find(".bit-btn-ict");

        Assert.AreEqual(hidden ? "true" : null, slot.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(null, false),
        DataRow("   ", false),
        DataRow("Menu", true)]
    public void BitButtonIconTemplateShouldBeHiddenOnlyWhileTheTextRendersSomething(string? text, bool hidden)
    {
        // A ChildContent written around an @if that is false is set and renders nothing, so it names nothing either:
        // the template is then what names the button and stays exposed.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg role=\"img\" aria-label=\"Menu\"></svg>");
            parameters.AddChildContent(b =>
            {
                if (text is not null)
                {
                    b.AddContent(0, text);
                }
            });
        });

        Assert.AreEqual(hidden ? "true" : null, com.Find(".bit-btn-ict").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitButtonIconTemplateShouldBeHiddenWhenIconOnlyKeepsTheTextAsTheName()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.AddChildContent("Menu");
        });

        Assert.AreEqual("true", com.Find(".bit-btn-ict").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitButtonIconTemplateShouldTakePrecedenceOverIconIconNameAndIconUrl()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid house"));
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.IconUrl, "/images/bit-logo.svg");
            parameters.AddChildContent("Label");
        });

        Assert.HasCount(1, com.FindAll(".bit-btn-ict .custom-svg"));
        Assert.IsEmpty(com.FindAll(".bit-btn-icn"));
        Assert.IsEmpty(com.FindAll(".bit-btn-icnu"));
    }

    [TestMethod]
    public void BitButtonIconTemplateShouldKeepTheShapeOfAnIconButton()
    {
        // With no text at all the button is squared off as an icon one, the shape an svg put in its content loses.
        var alone = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.Add(p => p.AriaLabel, "Menu");
        });

        Assert.IsTrue(alone.Find(".bit-btn").ClassList.Contains("bit-btn-ntx"));
        Assert.IsEmpty(alone.FindAll(".bit-btn-tcn"));
        Assert.HasCount(1, alone.FindAll(".bit-btn-ict .custom-svg"));

        // IconOnly drops the text out of the box and keeps it as the name, beside the template.
        var iconOnly = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.AddChildContent("Menu");
        });

        Assert.IsTrue(iconOnly.Find(".bit-btn").ClassList.Contains("bit-btn-ntx"));
        Assert.IsEmpty(iconOnly.FindAll(".bit-btn-tcn"));
        Assert.AreEqual("Menu", iconOnly.Find(".bit-btn-srl").TextContent.Trim());
        Assert.HasCount(1, iconOnly.FindAll(".bit-btn-ict .custom-svg"));
    }

    [TestMethod]
    public void BitButtonIconTemplateShouldStayUnderTheSpinnerWhileLoading()
    {
        // The content is kept in the flow under the spinner so the box holds its size, the template with it.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.IconTemplate, "<svg class=\"custom-svg\"></svg>");
            parameters.AddChildContent("Save");
        });

        Assert.HasCount(1, com.FindAll(".bit-btn-hcn .bit-btn-ict .custom-svg"));
        Assert.HasCount(1, com.FindAll(".bit-btn-spn"));
    }

    [TestMethod]
    public void BitButtonIconOnlyShouldDropTheTextAndSquareTheBox()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconOnly, true);
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.SecondaryText, "secondary");
            parameters.AddChildContent("Primary");
        });

        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-ntx"));
        Assert.IsEmpty(com.FindAll(".bit-btn-tcn"));
        Assert.HasCount(1, com.FindAll(".bit-btn-icn"));
    }

    [TestMethod]
    public void BitButtonWithoutAnyTextShouldBeSquaredOffLikeAnIconButton()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Emoji");
        });

        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-ntx"));
    }

    [TestMethod]
    public void BitButtonSecondaryTextShouldRenderASecondLineAndTopAlignTheIcon()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.IconName, "Emoji");
            parameters.Add(p => p.SecondaryText, "secondary");
            parameters.AddChildContent("Primary");
        });

        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-hsc"));
        Assert.AreEqual("Primary", com.Find(".bit-btn-prt").TextContent.Trim());
        Assert.AreEqual("secondary", com.Find(".bit-btn-sct").TextContent.Trim());
    }

    [TestMethod]
    public void BitButtonTemplatesShouldReplaceEachLineOfText()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.PrimaryTemplate, "<span class=\"primary-template\">P</span>");
            parameters.Add(p => p.SecondaryTemplate, "<span class=\"secondary-template\">S</span>");
        });

        Assert.HasCount(1, com.FindAll(".bit-btn-prt .primary-template"));
        Assert.HasCount(1, com.FindAll(".bit-btn-sct .secondary-template"));
        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-hsc"));
    }

    [TestMethod]
    public void BitButtonPrimaryTemplateShouldWinOverTheChildContent()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.AddChildContent("child content");
            parameters.Add(p => p.PrimaryTemplate, "<span>template</span>");
        });

        Assert.AreEqual("template", com.Find(".bit-btn-prt").TextContent.Trim());
    }

    [TestMethod]
    public void BitButtonLoadingTemplateShouldReplaceTheSpinnerWhileTheContentStillHoldsTheSize()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingLabel, "Wait...");
            parameters.Add(p => p.LoadingTemplate, "<span class=\"custom-loading\">Wait...</span>");
            parameters.AddChildContent("Click me");
        });

        Assert.HasCount(1, com.FindAll(".custom-loading"));
        Assert.IsEmpty(com.FindAll(".bit-btn-spn"));
        Assert.HasCount(1, com.FindAll(".bit-btn-hcn"));

        // The template is the visual half of the loading state, like the spinner it replaces, so it is hidden
        // from assistive technologies: the content underneath it is what keeps the button's accessible name.
        Assert.AreEqual("true", com.Find(".bit-btn-ldg").GetAttribute("aria-hidden"));
        Assert.HasCount(1, com.FindAll(".bit-btn-ldg .custom-loading"));
    }

    [TestMethod,
        DataRow(false, 1),
        DataRow(true, 2)
    ]
    public async Task BitButtonAutoLoadingShouldGuardAgainstDoubleClicks(bool reclickable, int expectedClickCount)
    {
        var clickCount = 0;
        var tcs = new TaskCompletionSource();

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.Reclickable, reclickable);
            parameters.Add(p => p.OnClick, (bool _) =>
            {
                clickCount++;
                return tcs.Task;
            });
        });

        var button = com.Find(".bit-btn");

        var firstClick = button.ClickAsync(new MouseEventArgs());

        com.WaitForAssertion(() => Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-lda")));

        var secondClick = button.ClickAsync(new MouseEventArgs());

        tcs.SetResult();
        await firstClick;
        await secondClick;

        Assert.AreEqual(expectedClickCount, clickCount);
    }

    [TestMethod]
    public async Task BitButtonAutoLoadingShouldNotifyLoadingChanged()
    {
        var loadingStates = new List<bool>();
        var tcs = new TaskCompletionSource();

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.LoadingChanged, (bool value) => loadingStates.Add(value));
            parameters.Add(p => p.OnClick, (bool _) => tcs.Task);
        });

        var clickTask = com.Find(".bit-btn").ClickAsync(new MouseEventArgs());

        tcs.SetResult();
        await clickTask;

        CollectionAssert.AreEqual(new List<bool> { true, false }, loadingStates);
    }

    [TestMethod]
    public async Task BitButtonReclickShouldRaiseTheEventWithoutTouchingTheLoadingState()
    {
        var loadingStates = new List<bool>();
        var firstTcs = new TaskCompletionSource();
        var secondTcs = new TaskCompletionSource();
        var clickCount = 0;

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.Reclickable, true);
            parameters.Add(p => p.LoadingChanged, (bool value) => loadingStates.Add(value));
            // the second click abandons the run the first one started, the way a handler that replaces
            // its own in-flight work does
            parameters.Add(p => p.OnClick, (bool _) =>
            {
                clickCount++;
                if (clickCount == 1) return firstTcs.Task;
                firstTcs.TrySetException(new TaskCanceledException());
                return secondTcs.Task;
            });
        });

        var button = com.Find(".bit-btn");

        var firstClick = button.ClickAsync(new MouseEventArgs());
        var secondClick = button.ClickAsync(new MouseEventArgs());

        // WhenAny rather than an await, since the abandoned run ends on the exception thrown into it
        await Task.WhenAny(firstClick);

        // the abandoned first run is gone, but the second one is still in flight and still loading
        Assert.AreEqual(2, clickCount);
        Assert.IsTrue(com.Instance.Loading);
        CollectionAssert.AreEqual(new List<bool> { true }, loadingStates);

        secondTcs.SetResult();
        await secondClick;

        Assert.IsFalse(com.Instance.Loading);
        CollectionAssert.AreEqual(new List<bool> { true, false }, loadingStates);
    }

    [TestMethod]
    public void BitButtonOnClickShouldReportTheLoadingStateTheClickArrivedIn()
    {
        var reported = new List<bool>();

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Reclickable, true);
            parameters.Add(p => p.OnClick, (bool loading) => reported.Add(loading));
        });

        com.Find(".bit-btn").Click();

        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, true);
        });

        com.Find(".bit-btn").Click();

        CollectionAssert.AreEqual(new List<bool> { false, true }, reported);
    }

    [TestMethod,
        DataRow(BitPosition.TopLeft, "bit-btn-tlf"),
        DataRow(BitPosition.TopCenter, "bit-btn-tcr"),
        DataRow(BitPosition.TopRight, "bit-btn-trg"),
        DataRow(BitPosition.TopStart, "bit-btn-tst"),
        DataRow(BitPosition.TopEnd, "bit-btn-ten"),
        DataRow(BitPosition.CenterLeft, "bit-btn-clf"),
        DataRow(BitPosition.Center, "bit-btn-ctr"),
        DataRow(BitPosition.CenterRight, "bit-btn-crg"),
        DataRow(BitPosition.CenterStart, "bit-btn-cst"),
        DataRow(BitPosition.CenterEnd, "bit-btn-cen"),
        DataRow(BitPosition.BottomLeft, "bit-btn-blf"),
        DataRow(BitPosition.BottomCenter, "bit-btn-bcr"),
        DataRow(BitPosition.BottomRight, "bit-btn-brg"),
        DataRow(BitPosition.BottomStart, "bit-btn-bst"),
        DataRow(BitPosition.BottomEnd, "bit-btn-ben")
    ]
    public void BitButtonFloatPositionClassTest(BitPosition position, string expectedClass)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.FloatPosition, position);
        });

        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitButtonFloatShouldPickItsAnchoringModeAndIgnoreThePositionWhenItIsNotFloating()
    {
        var viewport = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
        });

        Assert.IsTrue(viewport.Find(".bit-btn").ClassList.Contains("bit-btn-ffx"));

        // FloatAbsolute outranks Float: a button asked for both is pinned to its container.
        var container = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.FloatAbsolute, true);
        });

        Assert.IsTrue(container.Find(".bit-btn").ClassList.Contains("bit-btn-fab"));
        Assert.IsFalse(container.Find(".bit-btn").ClassList.Contains("bit-btn-ffx"));

        var stationary = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.FloatPosition, BitPosition.TopLeft);
        });

        Assert.IsFalse(stationary.Find(".bit-btn").ClassList.Contains("bit-btn-tlf"));
    }

    [TestMethod]
    public void BitButtonDraggableShouldOnlyEnableTheDragScriptWhileTheButtonIsFloating()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Draggable, true);
        });

        // Dragging means nothing for a button that is laid out with the rest of the page.
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.enable"));
        Assert.IsFalse(com.Find(".bit-btn").ClassList.Contains("bit-btn-drg"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Float, true);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.enable"));
        Assert.IsTrue(com.Find(".bit-btn").ClassList.Contains("bit-btn-drg"));

        // A re-render that changes nothing about the dragging leaves the listeners where they are.
        com.Render(parameters =>
        {
            parameters.Add(p => p.Title, "Move me");
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.enable"));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.disable"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Draggable, false);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.disable"));
        Assert.IsFalse(com.Find(".bit-btn").ClassList.Contains("bit-btn-drg"));
    }

    [TestMethod]
    public void BitButtonDraggableShouldNameTheKeysThatMoveItWithoutADrag()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        Assert.AreEqual("ArrowUp ArrowDown ArrowLeft ArrowRight", com.Find(".bit-btn").GetAttribute("aria-keyshortcuts"));

        // Nothing to announce on a button that cannot be moved.
        var stationary = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Draggable, true);
        });

        Assert.IsFalse(stationary.Find(".bit-btn").HasAttribute("aria-keyshortcuts"));
    }

    /// <summary>
    /// The drag script invokes all three callbacks with the pointer's position. The interop dispatcher
    /// matches a call to a method by the number of arguments and throws when they differ, and the script
    /// swallows what it throws - so a callback declared without the coordinates is never reached at all,
    /// and the drag it is there to report goes unnoticed.
    /// </summary>
    [TestMethod,
        DataRow("_OnDragStart"),
        DataRow("_OnDragging"),
        DataRow("_OnDragEnd")
    ]
    public void BitButtonDragCallbacksShouldTakeTheCoordinatesTheScriptSendsThem(string name)
    {
        var method = typeof(BitButton).GetMethod(name);

        Assert.IsNotNull(method, $"BitButton has no {name} for the drag script to call.");
        Assert.HasCount(2, method!.GetParameters());
    }

    [TestMethod]
    public async Task BitButtonShouldSwallowTheClickThatEndsADragButNotTheNextPress()
    {
        var clicks = 0;

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
            parameters.Add(p => p.OnClick, () => clicks++);
        });

        await com.Instance._OnDragging(10, 10);

        com.Find(".bit-btn").Click();

        Assert.AreEqual(0, clicks);

        com.Find(".bit-btn").Click();

        Assert.AreEqual(1, clicks);
    }

    [TestMethod,
        DataRow(null),
        DataRow("https://bitplatform.dev")
    ]
    public async Task BitButtonFocusAsyncShouldFocusTheRootElement(string? href)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, href);
            parameters.AddChildContent("Focus me");
        });

        await com.Instance.FocusAsync();

        Assert.HasCount(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [TestMethod]
    public void BitButtonShouldRespectCascadingDir()
    {
        var com = RenderComponent<CascadingValue<BitDir>>(parameters =>
        {
            parameters.Add(p => p.Value, BitDir.Rtl);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitButton>(0);
                builder.CloseComponent();
            });
        });

        Assert.AreEqual("rtl", com.Find(".bit-btn").GetAttribute("dir"));
    }

    [TestMethod]
    public void BitButtonInsideAnEditFormShouldBeItsSubmitButton()
    {
        var submitted = false;

        var com = RenderComponent<EditForm>(parameters =>
        {
            parameters.Add(p => p.Model, new object());
            parameters.Add(p => p.OnValidSubmit, _ => submitted = true);
            parameters.Add(p => p.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<BitButton>(0);
                builder.CloseComponent();
            }));
        });

        Assert.AreEqual("submit", com.Find(".bit-btn").GetAttribute("type"));

        com.Find("form").Submit();

        Assert.IsTrue(submitted);
    }

    [TestMethod]
    public void BitButtonShouldRenderTheBaseParametersOnItsRoot()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Id, "the-id");
            parameters.Add(p => p.Class, "the-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.ForceAnimation, true);
            parameters.Add(p => p.TabIndex, "2");
        });

        var root = com.Find(".bit-btn");

        Assert.AreEqual("the-id", root.Id);
        Assert.IsTrue(root.ClassList.Contains("the-class"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.IsTrue(root.ClassList.Contains("bit-fam"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
        Assert.AreEqual("2", root.GetAttribute("tabindex"));
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitButtonShouldFollowTheVisibility(BitVisibility visibility, string? expectedStyle)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = com.Find(".bit-btn").GetAttribute("style") ?? string.Empty;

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
    public void BitButtonStopPropagationShouldBeRenderedOnTheClick(bool stopPropagation)
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.StopPropagation, stopPropagation);
        });

        Assert.AreEqual(stopPropagation, com.Markup.Contains("onclick:stopPropagation"));
    }

    [TestMethod,
        DataRow(false, false, false, false),
        DataRow(true, false, false, true),
        DataRow(false, true, false, true),
        DataRow(false, true, true, false)
    ]
    public void BitButtonShouldSuppressTheNativeClickExactlyWhileItRefusesTheClick(bool disabled, bool isLoading, bool reclickable, bool expected)
    {
        // A disabled button kept in the tab order and a loading one carry no native disabled attribute, so without
        // this the Enter key would still submit the form they sit in.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Disabled, disabled);
            parameters.Add(p => p.Loading, isLoading);
            parameters.Add(p => p.Reclickable, reclickable);
        });

        Assert.AreEqual(expected, com.Markup.Contains("onclick:preventDefault"));
    }

    [TestMethod,
        DataRow(false, false, null, "-1"),
        DataRow(false, true, null, "0"),
        DataRow(false, true, "3", "3"),
        DataRow(true, true, null, null),
        DataRow(true, true, "3", "3")
    ]
    public void BitButtonDisabledAnchorShouldOnlyBeFocusableWithAllowDisabledFocus(bool isEnabled, bool allowDisabledFocus, string? tabIndex, string? expectedTabIndex)
    {
        // A disabled anchor has no href, and an anchor without one is only focusable through an explicit tabindex.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
            parameters.Add(p => p.TabIndex, tabIndex);
        });

        var anchor = com.Find("a.bit-btn");

        Assert.AreEqual(expectedTabIndex, anchor.GetAttribute("tabindex"));
        Assert.AreEqual(isEnabled, anchor.HasAttribute("href"));
        Assert.IsFalse(anchor.HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitButtonShouldKeepTheSplattedAriaBusyAndAriaDisabled()
    {
        var bitButton = RenderSplatted(new() { ["aria-busy"] = "true", ["aria-disabled"] = "true" }).Find(".bit-btn");

        Assert.AreEqual("true", bitButton.GetAttribute("aria-busy"));
        Assert.AreEqual("true", bitButton.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitButtonSecondaryTemplateAloneShouldStillRenderTheTextColumn()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.SecondaryTemplate, "<span class=\"secondary-template\">S</span>");
        });

        var root = com.Find(".bit-btn");

        Assert.HasCount(1, com.FindAll(".bit-btn-sct .secondary-template"));
        Assert.IsEmpty(com.FindAll(".bit-btn-prt"));
        Assert.IsTrue(root.ClassList.Contains("bit-btn-hsc"));
        Assert.IsFalse(root.ClassList.Contains("bit-btn-ntx"));
    }

    [TestMethod]
    public void BitButtonHiddenFromAssistiveTechnologiesShouldRenderNoLiveRegion()
    {
        // aria-hidden on the button cannot reach a sibling, so a region left there would speak for a button that is not there.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AriaHidden, true);
            parameters.Add(p => p.LoadingLabel, "Saving...");
            parameters.Add(p => p.Loading, true);
        });

        Assert.IsEmpty(com.FindAll("span[role=status]"));
    }

    [TestMethod]
    public void BitButtonLoadingDelayShouldNeverShowTheSpinnerForALoadThatEndsInsideIt()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingDelay, 5000);
            parameters.AddChildContent("Save");
        });

        var bitButton = com.Find(".bit-btn");

        // the state is immediate, the spinner and the stacking layout wait out the delay
        Assert.AreEqual("true", bitButton.GetAttribute("aria-busy"));
        Assert.IsFalse(bitButton.ClassList.Contains("bit-btn-lda"));
        Assert.IsEmpty(com.FindAll(".bit-btn-spn"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, false);
        });

        Assert.IsFalse(com.Find(".bit-btn").HasAttribute("aria-busy"));
        Assert.IsFalse(com.Find(".bit-btn").ClassList.Contains("bit-btn-lda"));
        Assert.IsEmpty(com.FindAll(".bit-btn-spn"));
    }

    // How many calls the drag script has had so far. bUnit keeps them by identifier, so the order is the E2E tests' to check.
    private (int Enable, int Disable, int Reset) DragCalls()
    {
        return (Count("enable"), Count("disable"), Count("reset"));

        int Count(string name) => Context.JSInterop.Invocations.Count(i => i.Identifier == $"BitBlazorUI.Draggables.{name}");
    }

    [TestMethod]
    public void BitButtonShouldDropTheMoveOfAButtonThatIsNotDraggableAnyMore()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        com.Render(parameters => parameters.Add(p => p.Draggable, false));
        com.Render(parameters => parameters.Add(p => p.FloatPosition, BitPosition.TopLeft));

        Assert.AreEqual((1, 1, 1), DragCalls());

        // Made draggable again by the very render that sets the anchor.
        com.Render(parameters =>
        {
            parameters.Add(p => p.Draggable, true);
            parameters.Add(p => p.FloatPosition, BitPosition.TopRight);
        });

        Assert.AreEqual((2, 1, 2), DragCalls());

        // The move is kept while the button is locked, and let go of with the button.
        Assert.IsTrue((bool)Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Draggables.disable").Arguments[1]!);
    }

    [TestMethod]
    public void BitButtonShouldDropTheMoveMadeInAnotherBox()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        Assert.AreEqual((1, 0, 0), DragCalls());

        com.Render(parameters => parameters.Add(p => p.FloatAbsolute, true));
        Assert.AreEqual((1, 0, 1), DragCalls());

        // FloatAbsolute wins over Float, so the box is the same one with or without it.
        com.Render(parameters => parameters.Add(p => p.Float, false));
        Assert.AreEqual((1, 0, 1), DragCalls());

        com.Render(parameters => parameters.Add(p => p.FloatAbsolute, false));
        Assert.AreEqual((1, 1, 2), DragCalls());
    }

    [TestMethod]
    public void BitButtonShouldNotCallTheDragScriptForAButtonThatWasNeverDraggable()
    {
        var com = RenderComponent<BitButton>(parameters => parameters.Add(p => p.Float, true));

        com.Render(parameters => parameters.Add(p => p.FloatPosition, BitPosition.TopLeft));
        com.Render(parameters => parameters.Add(p => p.FloatAbsolute, true));

        Assert.AreEqual((0, 0, 0), DragCalls());
    }

    [TestMethod]
    public void BitButtonShouldNameItselfTheSameToTheDragScriptWhenItsIdChanges()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Id, "first");
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        com.Render(parameters =>
        {
            parameters.Add(p => p.Id, "second");
            parameters.Add(p => p.FloatPosition, BitPosition.TopLeft);
        });
        com.Render(parameters => parameters.Add(p => p.Draggable, false));

        var ids = Context.JSInterop.Invocations.Where(i => i.Identifier.StartsWith("BitBlazorUI.Draggables."))
                                               .Select(i => i.Arguments[0]).ToList();

        Assert.HasCount(3, ids);
        Assert.IsTrue(ids.All(id => Equals(id, com.Instance.UniqueId)));
    }

    [TestMethod]
    public void BitButtonShouldHandTheDragScriptTheElementAnHrefReplacesItsOwnWith()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        com.Render(parameters => parameters.Add(p => p.Href, "https://bitplatform.dev"));

        var elements = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Draggables.enable")
                                                    .Select(i => ((ElementReference)i.Arguments[2]!).Id).ToList();

        Assert.HasCount(2, elements);
        Assert.AreNotEqual(elements[0], elements[1]);
        Assert.AreEqual(com.Instance.RootElement.Id, elements[1]);
    }

    [TestMethod]
    public void BitButtonShouldHandTheDragScriptTheElementAnHrefReplacesItsOwnWithWhileNotDraggable()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        com.Render(parameters => parameters.Add(p => p.Draggable, false));
        com.Render(parameters => parameters.Add(p => p.Href, "https://bitplatform.dev"));

        // A render that changes neither has nothing to tell the script.
        com.Render(parameters => parameters.Add(p => p.Title, "A link"));

        Assert.AreEqual((1, 2, 0), DragCalls());

        var disable = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Draggables.disable");
        Assert.IsTrue((bool)disable.Arguments[1]!);
        Assert.AreEqual(com.Instance.RootElement.Id, ((ElementReference)disable.Arguments[2]!).Id);
    }

    [TestMethod]
    public async Task BitButtonShouldTearDownTheDragScriptWhenItIsDisposed()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.enable"));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.disable"));

        await Context.DisposeComponentsAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.disable"));
    }

    [TestMethod]
    public async Task BitButtonDisposeShouldKeepItsDotNetReferenceUntilTheDragScriptLetsGo()
    {
        // The script answers later, the way it does in a browser: until it lets go of the button a drag still calls
        // back through the reference the script was handed.
        var disable = Context.JSInterop.SetupVoid("BitBlazorUI.Draggables.disable", _ => true);

        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Float, true);
            parameters.Add(p => p.Draggable, true);
        });

        var enable = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Draggables.enable");
        var reference = (DotNetObjectReference<BitButton>)enable.Arguments[1]!;
        var button = com.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, disable.Invocations);
        Assert.AreSame(button, reference.Value);

        disable.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitButtonShouldDisposeWithoutTouchingTheDragScriptWhenItNeverDragged()
    {
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingDelay, 5000);
        });

        Assert.IsEmpty(com.FindAll(".bit-btn-spn"));

        // a pending loading delay is cancelled on the way out, and a button that never enabled the drag script never disables it
        await Context.DisposeComponentsAsync();

        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Draggables.disable"));
    }

    [TestMethod,
        DataRow(true, 1),
        DataRow(false, 0)
    ]
    public void BitButtonAutoFocusShouldFocusTheButtonOnceOnTheFirstRender(bool autoFocus, int expectedFocusCalls)
    {
        // A browser honors the autofocus attribute only while the document loads, so the first interactive render
        // gives the focus itself - once, never again on a later render.
        var com = RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, autoFocus);
            parameters.AddChildContent("Focus me");
        });

        com.Render();

        Assert.HasCount(expectedFocusCalls, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }

    [TestMethod]
    public void BitButtonAutoFocusShouldNotFocusAButtonHiddenFromAssistiveTechnologies()
    {
        RenderComponent<BitButton>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.AriaHidden, true);
        });

        Assert.HasCount(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"]);
    }
}
