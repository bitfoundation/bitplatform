using System.Globalization;
using System.Threading.Tasks;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Utilities.Icon;

[TestClass]
public class BitIconTests : BunitTestContext
{
    // An unset Color and Size publish no class, so the public --bit-Icon-* variables restyle the default while an
    // explicit value - which does publish its class - wins over them.
    private const string CLASS = "bit-ico bit-ico-txt";

    // An icon with nothing to name it is decorative, so it is hidden from assistive technology and
    // carries no role. Every markup expectation that does not set a name therefore carries this.
    private const string HIDDEN = @"aria-hidden=""true""";

    [TestMethod]
    public void BitIconShouldRenderExpectedElement()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i {HIDDEN} class=""{CLASS}"" id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitIcon>();

        // An unset Color or Size publishes nothing, so the public --bit-Icon-* variables restyle the default while an
        // explicit value - which does publish its class - wins over them.
        var root = component.Find(".bit-ico");
        var published = new[]
        {
            "bit-ico-pri", "bit-ico-sec", "bit-ico-ter", "bit-ico-inf", "bit-ico-suc", "bit-ico-wrn", "bit-ico-swr", "bit-ico-err",
            "bit-ico-pbg", "bit-ico-sbg", "bit-ico-tbg", "bit-ico-pfg", "bit-ico-sfg", "bit-ico-tfg", "bit-ico-pbr", "bit-ico-sbr", "bit-ico-tbr",
            "bit-ico-sm", "bit-ico-md", "bit-ico-lg",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(root.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitIconShouldRespectDisabled(bool isEnabled)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var cssClass = isEnabled ? null : " bit-dis";

        component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectDisabledChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-dis"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow("VisualStudioForWindows"),
        DataRow("AzureIcon"),
        DataRow(""),
        DataRow(null)
    ]
    public void BitIconShouldRespectIconName(string iconName)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
        });

        var icoClass = iconName.HasValue() ? $" bit-icon bit-icon--{iconName}" : null;

        component.MarkupMatches(@$"<i class=""{CLASS}{icoClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectIconNameChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.IconName, "AzureIcon");
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-icon bit-icon--AzureIcon"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectIcon()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid house"));
        });

        component.MarkupMatches(@$"<i class=""{CLASS} fa-solid fa-house"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldPreferIconOverIconName()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Bi("house"));
            parameters.Add(p => p.IconName, "AzureIcon");
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bi bi-house"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldFallBackToIconNameWhenIconNamesNothing()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, new BitIconInfo());
            parameters.Add(p => p.IconName, "AzureIcon");
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-icon bit-icon--AzureIcon"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRenderTheLigatureOfALigatureBasedIconSet()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Ms("home"));
        });

        component.MarkupMatches(@$"<i class=""{CLASS} material-symbols-outlined"" {HIDDEN} translate=""no"" id:ignore>home</i>");
    }

    [TestMethod]
    public void BitIconShouldNotMarkAClassBasedIconAsNotToTranslate()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Accept");
        });

        Assert.IsFalse(component.Find("i").HasAttribute("translate"));
    }

    [TestMethod]
    public void BitIconShouldKeepASplattedTranslate()
    {
        var component = RenderComponent<BitIconTranslateTest>();

        // A ligature the app has decided is worth translating stays translatable.
        Assert.AreEqual("yes", component.Find("i").GetAttribute("translate"));
    }

    [TestMethod]
    public void BitIconShouldRenderChildContent()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.AddChildContent("<svg viewBox=\"0 0 1 1\"></svg>");
        });

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore><svg viewBox=""0 0 1 1""></svg></i>");
    }

    [TestMethod,
        DataRow("font-size: 14px; color: red;"),
        DataRow("padding: 1rem;"),
        DataRow(null)
    ]
    public void BitIconShouldRespectStyle(string style)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Style, style);
        });

        if (style.HasValue())
        {
            component.MarkupMatches(@$"<i style=""{style}"" class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
        else
        {
            component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
    }

    [TestMethod]
    public void BitIconShouldRespectStyleChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Style, "padding: 1rem;");
        });

        component.MarkupMatches(@$"<i style=""padding: 1rem;"" class=""{CLASS}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow("test-class"),
        DataRow(null)
    ]
    public void BitIconShouldRespectClass(string @class)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Class, @class);
        });

        var cssClass = @class.HasValue() ? $" {@class}" : null;

        component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectClassChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Class, "test-class");
        });

        component.MarkupMatches(@$"<i class=""{CLASS} test-class"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow("test-id"),
        DataRow(null)
    ]
    public void BitIconShouldRespectId(string id)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Id, id);
            // The id rendered when none is given is the unique one, once AutoId asks for it.
            parameters.Add(p => p.AutoId, true);
        });

        var expectedId = id.HasValue() ? id : component.Instance.UniqueId.ToString();

        component.MarkupMatches(@$"<i id=""{expectedId}"" class=""{CLASS}"" {HIDDEN} />");
    }

    [TestMethod,
        DataRow(BitDir.Rtl),
        DataRow(BitDir.Ltr),
        DataRow(BitDir.Auto),
        DataRow(null)
    ]
    public void BitIconShouldRespectDir(BitDir? dir)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        if (dir.HasValue)
        {
            var cssClass = dir is BitDir.Rtl ? " bit-rtl" : null;
            component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" dir=""{dir.Value.ToString().ToLower()}"" {HIDDEN} id:ignore />");
        }
        else
        {
            component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
    }

    [TestMethod]
    public void BitIconShouldRespectDirChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Ltr);
        });

        component.MarkupMatches(@$"<i dir=""ltr"" class=""{CLASS}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(BitVisibility.Visible),
        DataRow(BitVisibility.Collapsed),
        DataRow(BitVisibility.Hidden)
    ]
    public void BitIconShouldRespectVisibility(BitVisibility visibility)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        switch (visibility)
        {
            case BitVisibility.Visible:
                component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");
                break;
            case BitVisibility.Hidden:
                component.MarkupMatches(@$"<i style=""visibility: hidden;"" class=""{CLASS}"" {HIDDEN} id:ignore />");
                break;
            case BitVisibility.Collapsed:
                component.MarkupMatches(@$"<i style=""display: none;"" class=""{CLASS}"" {HIDDEN} id:ignore />");
                break;
        }
    }

    [TestMethod]
    public void BitIconShouldRespectVisibilityChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Visibility, BitVisibility.Collapsed);
        });

        component.MarkupMatches(@$"<i style=""display: none;"" class=""{CLASS}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow("Bit Blazor UI"),
        DataRow(null)
    ]
    public void BitIconShouldRespectAriaLabel(string ariaLabel)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, ariaLabel);
        });

        if (ariaLabel.HasValue())
        {
            // A named icon is a picture worth announcing: it takes the img role and stops being hidden.
            component.MarkupMatches(@$"<i aria-label=""{ariaLabel}"" class=""{CLASS}"" role=""img"" id:ignore />");
        }
        else
        {
            component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
    }

    [TestMethod]
    public void BitIconShouldBecomeNamedWhenAriaLabelIsSetAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Saved");
        });

        component.MarkupMatches(@$"<i aria-label=""Saved"" role=""img"" class=""{CLASS}"" id:ignore />");
    }

    [TestMethod,
        DataRow("Delete this row"),
        DataRow(null)
    ]
    public void BitIconShouldRespectTitle(string title)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Title, title);
        });

        if (title.HasValue())
        {
            // A title is read out as well as shown, so it names the icon exactly as an aria-label does.
            component.MarkupMatches(@$"<i title=""{title}"" role=""img"" class=""{CLASS}"" id:ignore />");
        }
        else
        {
            component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
    }

    [TestMethod]
    public void BitIconShouldStayHiddenBehindAnAriaLabelledByOfItsOwn()
    {
        var component = RenderComponent<BitIconLabelledByTest>();

        component.MarkupMatches(@$"<i aria-labelledby=""some-id"" role=""img"" class=""{CLASS}"" id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldKeepASplattedAriaHidden()
    {
        var component = RenderComponent<BitIconAriaHiddenTest>();

        // An icon named by the app, but hidden by the app as well: neither decision is second-guessed.
        component.MarkupMatches(@$"<i aria-hidden=""false"" aria-label=""Attention"" role=""img"" class=""{CLASS}"" id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldKeepASplattedAriaDisabled()
    {
        var component = RenderComponent<BitIconAriaDisabledTest>();

        // An attribute the icon writes after the splat replaces the app's, and writing null there takes
        // it off the element altogether - so the one the app gave is read back and written on.
        component.MarkupMatches(@$"<i aria-disabled=""true"" aria-label=""Sync"" role=""img"" class=""{CLASS}"" id:ignore />");
    }

    [TestMethod,
        DataRow(BitSize.Small),
        DataRow(BitSize.Medium),
        DataRow(BitSize.Large),
        DataRow(null)
    ]
    public void BitIconShouldRespectSize(BitSize? size)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        var sizeClass = size switch
        {
            BitSize.Small => " bit-ico-sm",
            BitSize.Medium => " bit-ico-md",
            BitSize.Large => " bit-ico-lg",
            _ => string.Empty
        };

        component.MarkupMatches(@$"<i class=""bit-ico bit-ico-txt{sizeClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectSizeChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Size, BitSize.Large);
        });

        component.MarkupMatches(@$"<i class=""bit-ico bit-ico-txt bit-ico-lg"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow("2rem"),
        DataRow("inherit"),
        DataRow(null)
    ]
    public void BitIconShouldRespectFontSize(string fontSize)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.FontSize, fontSize);
        });

        if (fontSize.HasValue())
        {
            component.MarkupMatches(@$"<i style=""font-size:{fontSize}"" class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
        else
        {
            component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");
        }
    }

    [TestMethod]
    public void BitIconShouldRespectFontSizeChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.FontSize, "3rem");
        });

        component.MarkupMatches(@$"<i style=""font-size:3rem"" class=""{CLASS}"" {HIDDEN} id:ignore />");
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
        DataRow(null)
    ]
    public void BitIconShouldRespectColor(BitColor? color)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var colorClass = color switch
        {
            BitColor.Primary => " bit-ico-pri",
            BitColor.Secondary => " bit-ico-sec",
            BitColor.Tertiary => " bit-ico-ter",
            BitColor.Info => " bit-ico-inf",
            BitColor.Success => " bit-ico-suc",
            BitColor.Warning => " bit-ico-wrn",
            BitColor.SevereWarning => " bit-ico-swr",
            BitColor.Error => " bit-ico-err",
            BitColor.PrimaryBackground => " bit-ico-pbg",
            BitColor.SecondaryBackground => " bit-ico-sbg",
            BitColor.TertiaryBackground => " bit-ico-tbg",
            BitColor.PrimaryForeground => " bit-ico-pfg",
            BitColor.SecondaryForeground => " bit-ico-sfg",
            BitColor.TertiaryForeground => " bit-ico-tfg",
            BitColor.PrimaryBorder => " bit-ico-pbr",
            BitColor.SecondaryBorder => " bit-ico-sbr",
            BitColor.TertiaryBorder => " bit-ico-tbr",
            _ => string.Empty
        };

        component.MarkupMatches(@$"<i class=""bit-ico bit-ico-txt{colorClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectColorChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Color, BitColor.Error);
        });

        component.MarkupMatches(@$"<i class=""bit-ico bit-ico-txt bit-ico-err"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(BitVariant.Fill),
        DataRow(BitVariant.Outline),
        DataRow(BitVariant.Text),
        DataRow(null)
    ]
    public void BitIconShouldRespectVariant(BitVariant? variant)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Variant, variant);
        });

        var variantClass = variant switch
        {
            BitVariant.Fill => "bit-ico-fil",
            BitVariant.Outline => "bit-ico-out",
            BitVariant.Text => "bit-ico-txt",
            _ => "bit-ico-txt"
        };

        component.MarkupMatches(@$"<i class=""bit-ico {variantClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectVariantChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Variant, BitVariant.Fill);
        });

        component.MarkupMatches(@$"<i class=""bit-ico bit-ico-fil"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(BitIconRotate.Rotate90, "bit-ico-rt90"),
        DataRow(BitIconRotate.Rotate180, "bit-ico-rt180"),
        DataRow(BitIconRotate.Rotate270, "bit-ico-rt270")
    ]
    public void BitIconShouldRespectRotate(BitIconRotate rotate, string expectedClass)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Rotate, rotate);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} {expectedClass} bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRenderNoTransformWithoutRotateOrFlip()
    {
        var component = RenderComponent<BitIcon>();

        Assert.IsFalse(component.Find("i").ClassList.Contains("bit-ico-trn"));
    }

    [TestMethod,
        DataRow(BitIconFlip.Horizontal, "bit-ico-flh"),
        DataRow(BitIconFlip.Vertical, "bit-ico-flv"),
        DataRow(BitIconFlip.Both, "bit-ico-flb")
    ]
    public void BitIconShouldRespectFlip(BitIconFlip flip, string expectedClass)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Flip, flip);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} {expectedClass} bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldComposeRotateAndFlip()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Rotate, BitIconRotate.Rotate90);
            parameters.Add(p => p.Flip, BitIconFlip.Horizontal);
        });

        // One transform class for both, so neither rule can overwrite the other's transform.
        component.MarkupMatches(@$"<i class=""{CLASS} bit-ico-rt90 bit-ico-flh bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(45),
        DataRow(200),
        DataRow(-30),
        DataRow(0)
    ]
    public void BitIconShouldRespectRotateAngle(int angle)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.RotateAngle, angle);
        });

        // The CSS value is culture-free, so the expected one is too: a culture such as fa-IR or ar-SA writes a
        // negative number with a bidi mark in front of its sign.
        component.MarkupMatches(@$"<i style=""--bit-ico-rotate:{angle.ToString(CultureInfo.InvariantCulture)}deg"" class=""{CLASS} bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldWriteRotateAngleWhereItWinsOverRotate()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Rotate, BitIconRotate.Rotate90);
            parameters.Add(p => p.RotateAngle, 45);
        });

        // The quarter-turn class stays on the element - the angle wins because an inline style beats
        // the custom property that class sets, not because the class was taken away.
        component.MarkupMatches(@$"<i style=""--bit-ico-rotate:45deg"" class=""{CLASS} bit-ico-rt90 bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldComposeRotateAngleAndFlip()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.RotateAngle, 45);
            parameters.Add(p => p.Flip, BitIconFlip.Horizontal);
        });

        component.MarkupMatches(@$"<i style=""--bit-ico-rotate:45deg"" class=""{CLASS} bit-ico-flh bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectRotateAngleChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.RotateAngle, 15);
        });

        component.MarkupMatches(@$"<i style=""--bit-ico-rotate:15deg"" class=""{CLASS} bit-ico-trn"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldWriteTheRotateAngleInvariantly()
    {
        var culture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = new CultureInfo("fa-IR");

        try
        {
            // The angle is a whole number, so the only part of it a culture writes differently is the sign: fa-IR puts
            // a bidi mark in front of it, which no CSS parser reads as a number.
            var component = RenderComponent<BitIcon>(parameters =>
            {
                parameters.Add(p => p.RotateAngle, -45);
            });

            Assert.AreEqual("--bit-ico-rotate:-45deg", component.Find("i").GetAttribute("style"));
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitIconShouldRespectFlipRtl(bool flipRtl)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.FlipRtl, flipRtl);
        });

        var cssClass = flipRtl ? " bit-ico-frt bit-ico-trn" : null;

        component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitIconShouldRespectFixedWidth(bool fixedWidth)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.FixedWidth, fixedWidth);
        });

        var cssClass = fixedWidth ? " bit-ico-fxw" : null;

        component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitIconShouldRespectCircular(bool circular)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Circular, circular);
        });

        var cssClass = circular ? " bit-ico-cir" : null;

        component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectCircularChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Circular, true);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-ico-cir"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitIconShouldRespectInline(bool inline)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Inline, inline);
        });

        var cssClass = inline ? " bit-ico-inl" : null;

        component.MarkupMatches(@$"<i class=""{CLASS}{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(BitIconAnimation.Spin, "bit-ico-spn"),
        DataRow(BitIconAnimation.SpinReverse, "bit-ico-spr"),
        DataRow(BitIconAnimation.Pulse, "bit-ico-pls"),
        DataRow(BitIconAnimation.Beat, "bit-ico-bet"),
        DataRow(BitIconAnimation.Fade, "bit-ico-fad"),
        DataRow(BitIconAnimation.Shake, "bit-ico-shk"),
        DataRow(BitIconAnimation.Bounce, "bit-ico-bnc"),
        DataRow(BitIconAnimation.BeatFade, "bit-ico-btf")
    ]
    public void BitIconShouldRespectAnimation(BitIconAnimation animation, string expectedClass)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, animation);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} {expectedClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectAnimationChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>();

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Spin);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-ico-spn"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitIconShouldRespectForceAnimation(bool forceAnimation)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.ForceAnimation, forceAnimation);
            parameters.Add(p => p.Animation, BitIconAnimation.Spin);
        });

        var cssClass = forceAnimation ? " bit-fam" : null;

        component.MarkupMatches(@$"<i class=""{CLASS} bit-ico-spn{cssClass}"" {HIDDEN} id:ignore />");
    }

    [TestMethod,
        DataRow("2s"),
        DataRow("500ms")
    ]
    public void BitIconShouldRespectAnimationDuration(string duration)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Spin);
            parameters.Add(p => p.AnimationDuration, duration);
        });

        component.MarkupMatches(@$"<i style=""--bit-ico-anm-dur:{duration}"" class=""{CLASS} bit-ico-spn bit-ico-anm"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRenderNoDurationClassWithoutADuration()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Spin);
        });

        // The rule that class carries resolves to nothing without a duration behind it, which would
        // stop the animation rather than leave it at its default speed.
        Assert.IsFalse(component.Find("i").ClassList.Contains("bit-ico-anm"));
    }

    [TestMethod]
    public void BitIconShouldRespectAnimationDurationChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Beat);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-ico-bet"" {HIDDEN} id:ignore />");

        component.Render(parameters =>
        {
            parameters.Add(p => p.AnimationDuration, "3s");
        });

        component.MarkupMatches(@$"<i style=""--bit-ico-anm-dur:3s"" class=""{CLASS} bit-ico-bet bit-ico-anm"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldComposeEveryStyleItWrites()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.FontSize, "2rem");
            parameters.Add(p => p.RotateAngle, 45);
            parameters.Add(p => p.Animation, BitIconAnimation.Spin);
            parameters.Add(p => p.AnimationDuration, "2s");
        });

        var style = component.Find("i").GetAttribute("style");

        StringAssert.Contains(style, "font-size:2rem");
        StringAssert.Contains(style, "--bit-ico-rotate:45deg");
        StringAssert.Contains(style, "--bit-ico-anm-dur:2s");
    }

    [TestMethod]
    public void BitIconShouldRenderNoTabIndexByDefault()
    {
        var component = RenderComponent<BitIcon>();

        Assert.IsFalse(component.Find("i").HasAttribute("tabindex"));
    }

    [TestMethod]
    public void BitIconShouldRespectTabIndex()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.TabIndex, "3");
        });

        // A tab stop is never hidden: aria-hidden on an element the focus lands on is a stop the screen reader
        // has been told does not exist. With no glyph to fall back to it has no name either, which the Title
        // docs tell the author to give it.
        component.MarkupMatches(@$"<i tabindex=""3"" class=""{CLASS}"" id:ignore />");
    }

    [TestMethod]
    public void BitIconThatIsATabStopShouldNotFallBackToAClassList()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("fa-solid fa-circle-info"));
            parameters.Add(p => p.TabIndex, "0");
        });

        // "fa-solid fa-circle-info" is a class list and not a name, so it is never read out.
        var icon = component.Find("i");

        Assert.IsFalse(icon.HasAttribute("aria-label"));
        Assert.IsFalse(icon.HasAttribute("role"));
        Assert.IsFalse(icon.HasAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitIconThatIsATabStopShouldBeNamedByItsTitleWhateverItDraws()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("fa-solid fa-circle-info"));
            parameters.Add(p => p.TabIndex, "0");
            parameters.Add(p => p.Title, "More about this field");
        });

        var icon = component.Find("i");

        Assert.AreEqual("img", icon.GetAttribute("role"));
        Assert.AreEqual("More about this field", icon.GetAttribute("title"));
        Assert.IsFalse(icon.HasAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitIconWithANegativeTabIndexShouldStayHidden()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.TabIndex, "-1");
        });

        component.MarkupMatches(@$"<i tabindex=""-1"" class=""{CLASS}"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconThatIsATabStopShouldFallBackToTheIconNameAsAPicture()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Info");
            parameters.Add(p => p.TabIndex, "0");
        });

        // Focusable without a handler, it is a picture rather than a control, named the way an unnamed button is.
        component.MarkupMatches(@$"<i role=""img"" tabindex=""0"" aria-label=""Info"" class=""{CLASS} bit-icon bit-icon--Info"" id:ignore />");
    }

    [TestMethod]
    public void BitIconThatIsATabStopShouldKeepItsOwnName()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Info");
            parameters.Add(p => p.TabIndex, "0");
            parameters.Add(p => p.Title, "More about this field");
        });

        component.MarkupMatches(@$"<i role=""img"" title=""More about this field"" tabindex=""0"" class=""{CLASS} bit-icon bit-icon--Info"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldBecomeAButton()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Delete this row");
            parameters.Add(p => p.OnClick, () => { });
        });

        component.MarkupMatches(@$"<i role=""button"" tabindex=""0"" aria-label=""Delete this row"" class=""{CLASS} bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickAndNothingToNameItShouldNotBecomeAButton()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        // The button role and the name arrive together: an icon with a handler, no name of its own and
        // nothing to fall back to would be announced as "button" with nothing to read out, so it keeps
        // the handler and the tab stop and is left without the role.
        component.MarkupMatches(@$"<i tabindex=""0"" class=""{CLASS} bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldFallBackToTheIconNameAsItsAccessibleName()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Delete");
            parameters.Add(p => p.OnClick, () => { });
        });

        // A button role with nothing to read out is a control a screen reader stops at and announces as
        // "button", so an unnamed interactive icon falls back to the name of the glyph it draws.
        component.MarkupMatches(@$"<i role=""button"" tabindex=""0"" aria-label=""Delete"" class=""{CLASS} bit-icon bit-icon--Delete bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldPreferItsOwnNameOverTheIconName()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Delete");
            parameters.Add(p => p.AriaLabel, "Delete this row");
            parameters.Add(p => p.OnClick, () => { });
        });

        component.MarkupMatches(@$"<i role=""button"" tabindex=""0"" aria-label=""Delete this row"" class=""{CLASS} bit-icon bit-icon--Delete bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldBeNamedByItsTitleOverItsGlyph()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "FavoriteStar");
            parameters.Add(p => p.Title, "Favorite");
            parameters.Add(p => p.OnClick, () => { });
        });

        // A button takes its name from its content before its title, and the glyph drawn through ::before is
        // content, so the Title is written as the aria-label too rather than left to describe a private-use character.
        var icon = component.Find("i");

        Assert.AreEqual("button", icon.GetAttribute("role"));
        Assert.AreEqual("Favorite", icon.GetAttribute("aria-label"));
        Assert.AreEqual("Favorite", icon.GetAttribute("title"));
    }

    [TestMethod]
    public void BitIconWithOnClickShouldPreferItsAriaLabelOverItsTitle()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Delete this row");
            parameters.Add(p => p.Title, "Deletes it for good");
            parameters.Add(p => p.OnClick, () => { });
        });

        Assert.AreEqual("Delete this row", component.Find("i").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitIconWithoutOnClickShouldKeepItsTitleAsItsOnlyName()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Info");
            parameters.Add(p => p.Title, "More about this field");
        });

        // An img takes no name from its content, so its title already is its name.
        Assert.IsFalse(component.Find("i").HasAttribute("aria-label"));
    }

    [TestMethod]
    public void BitIconWithOnClickShouldFallBackToTheNameTheResolverWasGiven()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "heart");
            parameters.Add(p => p.IconResolver, name => BitIconInfo.Fa($"solid {name}"));
            parameters.Add(p => p.OnClick, () => { });
        });

        // The name is what the author wrote and what a reader would recognize; the classes it resolved
        // to are not.
        component.MarkupMatches(@$"<i role=""button"" tabindex=""0"" aria-label=""heart"" class=""{CLASS} fa-solid fa-heart bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldNotFallBackToAClassList()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Fa("solid heart"));
            parameters.Add(p => p.OnClick, () => { });
        });

        // A set like FontAwesome names its glyph with a class list rather than with a name, and
        // "fa-solid fa-heart, button" reads worse than "button": naming it stays the author's, and with
        // nothing to announce the button role is left off along with the name.
        component.MarkupMatches(@$"<i tabindex=""0"" class=""{CLASS} fa-solid fa-heart bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldFallBackToTheLigatureOfALigatureSet()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Ms("home"));
            parameters.Add(p => p.OnClick, () => { });
        });

        // A ligature set writes the name of the glyph as the element's own text, and that name is a
        // name.
        component.MarkupMatches(@$"<i role=""button"" tabindex=""0"" aria-label=""home"" translate=""no"" class=""{CLASS} material-symbols-outlined bit-ico-int"" id:ignore>home</i>");
    }

    [TestMethod]
    public void BitIconWithoutOnClickShouldNotFallBackToTheIconName()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Delete");
        });

        // A decorative icon is hidden rather than named: the label beside it already says the same thing.
        component.MarkupMatches(@$"<i class=""{CLASS} bit-icon bit-icon--Delete"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconWithOnClickShouldRespectTabIndex()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Delete");
            parameters.Add(p => p.OnClick, () => { });
            parameters.Add(p => p.TabIndex, "2");
        });

        component.MarkupMatches(@$"<i role=""button"" tabindex=""2"" aria-label=""Delete"" class=""{CLASS} bit-icon bit-icon--Delete bit-ico-int"" id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectOnClick()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitIconShouldNotRespectOnClickWhenDisabled()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Delete");
            parameters.Add(p => p.OnClick, () => clicked++);
            parameters.Add(p => p.Disabled, true);
        });

        component.MarkupMatches(@$"<i role=""button"" tabindex=""-1"" aria-label=""Delete"" aria-disabled=""true"" class=""{CLASS} bit-icon bit-icon--Delete bit-ico-int bit-dis"" id:ignore />");

        component.Find("i").Click();

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitIconShouldActivateOnEnterKeyDown()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitIconShouldActivateOnSpaceKeyUp()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = " ", Code = "Space" });

        // The press alone does nothing: a reader who pressed Space by mistake can move off the icon
        // before releasing it, exactly as they can on a native button.
        Assert.AreEqual(0, clicked);

        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " ", Code = "Space" });

        Assert.AreEqual(1, clicked);
    }

    [TestMethod,
        DataRow("Spacebar", null),
        DataRow("Unidentified", "Space")
    ]
    public void BitIconShouldReadTheSpaceKeyHoweverTheBrowserSpellsIt(string key, string? code)
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        // The legacy "Spacebar" name of the older engines, and a code of "Space" beside a key the engine could not name.
        component.Find("i").KeyDown(new KeyboardEventArgs { Key = key, Code = code! });
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = key, Code = code! });

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitIconShouldNotActivateOnASpaceItNeverSawPressed()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        // The focus landed on the icon while Space was already held down somewhere else, so the release
        // that arrives here is the end of someone else's keystroke.
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " ", Code = "Space" });

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitIconShouldActivateOncePerSpacePress()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = " ", Code = "Space" });
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " ", Code = "Space" });
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " ", Code = "Space" });

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitIconShouldForgetASpacePressTheFocusLeftBeforeReleasing()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = " ", Code = "Space" });
        component.Find("i").Blur();

        // The press ended somewhere else, so the release that arrives here later - a Space held down
        // while the focus came back, say - is not the end of it.
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " ", Code = "Space" });

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitIconShouldForgetASpacePressItWasDisabledDuring()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = " ", Code = "Space" });

        component.Render(parameters => parameters.Add(p => p.Disabled, true));
        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " ", Code = "Space" });

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitIconShouldPassTheModifiersOfTheKeystrokeOnAsAClickWithNoPointerBehindIt()
    {
        MouseEventArgs? args = null;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, (MouseEventArgs e) => args = e);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = "Enter", CtrlKey = true, ShiftKey = true });

        Assert.IsNotNull(args);
        Assert.AreEqual(0, args.Detail);
        Assert.IsTrue(args.CtrlKey);
        Assert.IsTrue(args.ShiftKey);
        Assert.IsFalse(args.AltKey);
        Assert.IsFalse(args.MetaKey);
    }

    [TestMethod]
    public void BitIconShouldRegisterTheSpaceKeyItStopsFromScrollingThePage()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerPreventKeys");
    }

    [TestMethod]
    public void BitIconShouldRegisterNoPreventedKeysWithoutAHandler()
    {
        var component = RenderComponent<BitIcon>();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.registerPreventKeys"].Count);
    }

    [TestMethod]
    public void BitIconShouldRegisterThePreventedKeysOnlyOnce()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Color, BitColor.Error);
        });

        // The listener stays on the element and reads the key list on every event, so re-registering it
        // on every render would be a round trip per render for nothing.
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.registerPreventKeys"].Count);
    }

    [TestMethod]
    public void BitIconShouldEmptyThePreventedKeysWhenItLosesItsHandler()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.OnClick, default(EventCallback<MouseEventArgs>));
        });

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Utils.registerPreventKeys"];

        Assert.AreEqual(2, invocations.Count);
        Assert.AreEqual(0, ((string[])invocations[1].Arguments[1]!).Length);
    }

    [TestMethod]
    public void BitIconShouldTryRegisteringThePreventedKeysAgainAfterAFailedCall()
    {
        Context.JSInterop.SetupVoid("BitBlazorUI.Utils.registerPreventKeys", _ => true).SetException(new Microsoft.JSInterop.JSException("boom"));

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        // A call that did not land is not a listener: flagging it beforehand would leave the guard believing one is
        // installed and never let it be tried again. The failure itself only costs the page-scroll prevention.
        component.Render(parameters => parameters.Add(p => p.Color, BitColor.Error));

        Assert.AreEqual(2, Context.JSInterop.Invocations["BitBlazorUI.Utils.registerPreventKeys"].Count);
    }

    [TestMethod]
    public void BitIconShouldRegisterThePreventedKeysOnTheRoot()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerPreventKeys");

        Assert.AreEqual(component.Instance.RootElement, invocation.Arguments[0]);
        CollectionAssert.AreEquivalent(new[] { " ", "Spacebar" }, (string[])invocation.Arguments[1]!);
    }

    [TestMethod]
    public void BitIconShouldResolveTheIconOncePerRender()
    {
        var calls = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "house");
            parameters.Add(p => p.IconResolver, name => { calls++; return BitIconInfo.Fa($"solid {name}"); });
        });

        // The markup and the class attribute are two readers of one answer, not two questions.
        Assert.AreEqual(1, calls);
    }

    [TestMethod]
    public void BitIconShouldIgnoreOtherKeys()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = "a" });
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = "a" });

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitIconShouldResolveTheIconNameThroughAResolver()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "house");
            parameters.Add(p => p.IconResolver, name => BitIconInfo.Fa($"solid {name}"));
        });

        component.MarkupMatches(@$"<i class=""{CLASS} fa-solid fa-house"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldResolveALigatureSetThroughAResolver()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "home");
            parameters.Add(p => p.IconResolver, name => BitIconInfo.Ms(name));
        });

        component.MarkupMatches(@$"<i class=""{CLASS} material-symbols-outlined"" {HIDDEN} translate=""no"" id:ignore>home</i>");
    }

    [TestMethod]
    public void BitIconShouldLetTheIconWinOverTheResolver()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Bi("github"));
            parameters.Add(p => p.IconName, "house");
            parameters.Add(p => p.IconResolver, name => BitIconInfo.Fa($"solid {name}"));
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bi bi-github"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldFallBackToTheBuiltInSetWhenTheResolverAnswersWithNothing()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Accept");
            parameters.Add(p => p.IconResolver, name => null);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-icon bit-icon--Accept"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldFallBackToTheBuiltInSetWhenTheResolverAnswersWithAnEmptyIcon()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconName, "Accept");
            parameters.Add(p => p.IconResolver, name => new BitIconInfo());
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-icon bit-icon--Accept"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldNotCallTheResolverWithoutAnIconName()
    {
        var calls = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.IconResolver, name => { calls++; return null; });
        });

        component.MarkupMatches(@$"<i class=""{CLASS}"" {HIDDEN} id:ignore />");

        Assert.AreEqual(0, calls);
    }

    [TestMethod,
        DataRow("2s"),
        DataRow("250ms")
    ]
    public void BitIconShouldRespectAnimationDelay(string delay)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Fade);
            parameters.Add(p => p.AnimationDelay, delay);
        });

        component.MarkupMatches(@$"<i style=""--bit-ico-anm-dly:{delay}"" class=""{CLASS} bit-ico-fad bit-ico-dly"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRenderNoDelayClassWithoutADelay()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Fade);
        });

        Assert.IsFalse(component.Find("i").ClassList.Contains("bit-ico-dly"));
    }

    [TestMethod,
        DataRow(3, "3"),
        DataRow(1, "1"),
        DataRow(0, "0"),
        DataRow(-2, "0")
    ]
    public void BitIconShouldRespectAnimationIterationCount(int count, string expected)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Shake);
            parameters.Add(p => p.AnimationIterationCount, count);
        });

        // A negative count would be dropped by the browser and leave the animation looping, so it is clamped.
        component.MarkupMatches(@$"<i style=""--bit-ico-anm-itr:{expected}"" class=""{CLASS} bit-ico-shk bit-ico-itr"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldLoopWithoutAnIterationCount()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Shake);
        });

        Assert.IsFalse(component.Find("i").ClassList.Contains("bit-ico-itr"));
        Assert.IsFalse((component.Find("i").GetAttribute("style") ?? "").Contains("--bit-ico-anm-itr"));
    }

    [TestMethod]
    public void BitIconShouldRespectAnimationIterationCountChangingAfterRender()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.Animation, BitIconAnimation.Bounce);
            parameters.Add(p => p.AnimationIterationCount, 2);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.AnimationIterationCount, (int?)null);
        });

        component.MarkupMatches(@$"<i class=""{CLASS} bit-ico-bnc"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldNotActivateFromTheKeyboardWhenDisabled()
    {
        var clicked = 0;

        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
            parameters.Add(p => p.Disabled, true);
        });

        component.Find("i").KeyDown(new KeyboardEventArgs { Key = "Enter" });
        component.Find("i").KeyUp(new KeyboardEventArgs { Key = " " });

        Assert.AreEqual(0, clicked);
    }

    [TestMethod]
    public void BitIconShouldRespectHtmlAttributes()
    {
        var component = RenderComponent<BitIconHtmlAttributesTest>();

        component.MarkupMatches(@$"<i data-val-test=""bit"" {HIDDEN} class=""{CLASS}"" id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldRespectCascadingParameters()
    {
        var component = RenderComponent<BitIconParamsTest>();

        component.MarkupMatches(@$"<i style=""--bit-ico-rotate:90deg;--bit-ico-anm-dur:2s;--bit-ico-anm-itr:3"" class=""bit-ico bit-ico-err bit-ico-lg bit-ico-out bit-ico-fxw bit-ico-cir bit-ico-inl bit-ico-trn bit-ico-spn bit-ico-anm bit-ico-itr"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public void BitIconShouldLetItsOwnParametersWinOverTheCascadedOnes()
    {
        var component = RenderComponent<BitIconParamsOverrideTest>();

        component.MarkupMatches(@$"<i style=""--bit-ico-rotate:90deg;--bit-ico-anm-dur:2s;--bit-ico-anm-itr:3"" class=""bit-ico bit-ico-suc bit-ico-lg bit-ico-out bit-ico-fxw bit-ico-cir bit-ico-inl bit-ico-trn bit-ico-spn bit-ico-anm bit-ico-itr"" {HIDDEN} id:ignore />");
    }

    [TestMethod]
    public async Task BitIconShouldRespectFocusAsync()
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        await component.InvokeAsync(() => component.Instance.FocusAsync());

        Context.JSInterop.VerifyFocusAsyncInvoke();
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public async Task BitIconFocusAsyncShouldPassThePreventScrollFlagItIsGiven(bool preventScroll)
    {
        var component = RenderComponent<BitIcon>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        if (preventScroll)
        {
            await component.Instance.FocusAsync(true);
        }
        else
        {
            await component.Instance.FocusAsync();
        }

        var invocations = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(1, invocations.Count);
        Assert.AreEqual(component.Instance.RootElement, invocations[0].Arguments[0]);
        Assert.AreEqual(preventScroll, invocations[0].Arguments[1]);
    }

    [TestMethod]
    public void BitIconShouldFindTheSplattedAriaHiddenAndAriaLabelledByWhateverTheyAreCased()
    {
        // Attribute names are case insensitive, so a differently cased aria-hidden or aria-labelledby is still the
        // page's own: the icon neither hides an icon the page kept visible nor leaves a named one unnamed.
        var visible = Context.Render(builder =>
        {
            builder.OpenComponent<BitIcon>(0);
            builder.AddAttribute(1, nameof(BitIcon.IconName), "Add");
            builder.AddAttribute(2, "Aria-Hidden", "false");
            builder.CloseComponent();
        });

        Assert.AreEqual("false", visible.Find(".bit-ico").GetAttribute("aria-hidden"));

        var named = Context.Render(builder =>
        {
            builder.OpenComponent<BitIcon>(0);
            builder.AddAttribute(1, nameof(BitIcon.IconName), "Add");
            builder.AddAttribute(2, "Aria-Labelledby", "add-caption");
            builder.CloseComponent();
        });

        var root = named.Find(".bit-ico");

        Assert.AreEqual("img", root.GetAttribute("role"));
        Assert.IsFalse(root.HasAttribute("aria-hidden"));
    }
}
