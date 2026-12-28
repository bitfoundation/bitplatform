using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Surfaces.Card;

[TestClass]
public class BitCardTests : BunitTestContext
{
    [TestMethod]
    public void BitCardShouldRenderChildContent()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Hello Card</div>");
        });

        var card = component.Find(".bit-crd");
        Assert.IsNotNull(card);
        Assert.IsTrue(card.OuterHtml.Contains("Hello Card"));
    }

    [TestMethod]
    public void BitCardShouldRenderTheDefaultClasses()
    {
        var component = RenderComponent<BitCard>();

        var card = component.Find(".bit-crd");

        // A plain card carries no class of a parameter it was not given: its surface is left to --bit-Card-background,
        // or to the secondary background of the theme, and its size to the --bit-Card-* size variables, or to the
        // medium card, rather than pinned by a class that would win over the variable.
        Assert.IsFalse(card.ClassList.Contains("bit-crd-bsg"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-sm"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-md"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-lg"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-sct"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-int"));
    }

    [TestMethod]
    public void BitCardWithoutPartsShouldNotRenderTheSectionedDom()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.AddChildContent("<span>plain</span>");
        });

        // The plain card keeps the padded box it has always been: the content is a direct child of the root.
        Assert.AreEqual(0, component.FindAll(".bit-crd-mai").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-bdy").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-hdr").Count);
    }

    #region Background & Border

    [TestMethod]
    [DataRow(BitColorKind.Primary, "bit-crd-bpg")]
    [DataRow(BitColorKind.Secondary, "bit-crd-bsg")]
    [DataRow(BitColorKind.Tertiary, "bit-crd-btg")]
    [DataRow(BitColorKind.Transparent, "bit-crd-brg")]
    public void BitCardBackgroundClassTest(BitColorKind background, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Background, background);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains(expected));
    }

    [TestMethod]
    public void BitCardWithoutBackgroundShouldNotRenderABackgroundClass()
    {
        var component = RenderComponent<BitCard>();

        var classes = component.Find(".bit-crd").ClassList;

        foreach (var background in new[] { "bit-crd-bpg", "bit-crd-bsg", "bit-crd-btg", "bit-crd-brg" })
        {
            Assert.IsFalse(classes.Contains(background), $"An unset Background rendered {background}.");
        }
    }

    [TestMethod]
    [DataRow(BitColorKind.Primary, "bit-crd-bpr")]
    [DataRow(BitColorKind.Secondary, "bit-crd-bsr")]
    [DataRow(BitColorKind.Tertiary, "bit-crd-btr")]
    [DataRow(BitColorKind.Transparent, "bit-crd-brr")]
    public void BitCardBorderClassTest(BitColorKind border, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Border, border);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-brd"));
        Assert.IsTrue(card.ClassList.Contains(expected));
    }

    [TestMethod]
    public void BitCardWithoutBorderShouldNotRenderTheBorderClass()
    {
        var component = RenderComponent<BitCard>();

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-brd"));
    }

    #endregion

    #region Color & Variant

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-crd-pri")]
    [DataRow(BitColor.Secondary, "bit-crd-sec")]
    [DataRow(BitColor.Tertiary, "bit-crd-ter")]
    [DataRow(BitColor.Info, "bit-crd-inf")]
    [DataRow(BitColor.Success, "bit-crd-suc")]
    [DataRow(BitColor.Warning, "bit-crd-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-crd-swr")]
    [DataRow(BitColor.Error, "bit-crd-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-crd-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-crd-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-crd-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-crd-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-crd-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-crd-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-crd-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-crd-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-crd-tbr")]
    public void BitCardColorClassTest(BitColor color, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains(expected));
    }

    [TestMethod]
    public void BitCardWithoutColorShouldNotRenderAColorClass()
    {
        var component = RenderComponent<BitCard>();

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-pri"));
    }

    [TestMethod]
    [DataRow(BitVariant.Fill, "bit-crd-vfl")]
    [DataRow(BitVariant.Outline, "bit-crd-vot")]
    [DataRow(BitVariant.Text, "bit-crd-vtx")]
    [DataRow(null, "bit-crd-vfl")]
    public void BitCardVariantClassTest(BitVariant? variant, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Color, BitColor.Primary);

            if (variant.HasValue)
            {
                parameters.Add(p => p.Variant, variant.Value);
            }
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains(expected));
    }

    [TestMethod]
    public void BitCardVariantWithoutColorShouldNotRenderAVariantClass()
    {
        // A variant paints in a role color, so it means nothing until there is a role to paint in.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Variant, BitVariant.Outline);
        });

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-vot"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-vfl"));
    }

    #endregion

    #region Accent

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-crd-acc-pri")]
    [DataRow(BitColor.Secondary, "bit-crd-acc-sec")]
    [DataRow(BitColor.Tertiary, "bit-crd-acc-ter")]
    [DataRow(BitColor.Info, "bit-crd-acc-inf")]
    [DataRow(BitColor.Success, "bit-crd-acc-suc")]
    [DataRow(BitColor.Warning, "bit-crd-acc-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-crd-acc-swr")]
    [DataRow(BitColor.Error, "bit-crd-acc-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-crd-acc-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-crd-acc-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-crd-acc-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-crd-acc-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-crd-acc-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-crd-acc-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-crd-acc-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-crd-acc-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-crd-acc-tbr")]
    public void BitCardAccentClassTest(BitColor accent, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Accent, accent);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains(expected));

        // The accent is a bar of its own rather than a paint of the card: it renders neither a Color nor a Variant class.
        Assert.IsFalse(card.ClassList.Contains(expected.Replace("-acc-", "-")));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-vfl"));
    }

    [TestMethod]
    public void BitCardWithoutAccentShouldNotRenderAnAccentClass()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Color, BitColor.Primary);
        });

        // An unset Accent publishes nothing, which leaves the bar to --bit-Card-accent-color, or to no bar at all - and a
        // Color is no Accent.
        foreach (var name in component.Find(".bit-crd").ClassList)
        {
            Assert.IsFalse(name.StartsWith("bit-crd-acc", StringComparison.Ordinal), $"An unset Accent rendered {name}.");
        }
    }

    [TestMethod]
    public void BitCardAccentShouldGoAlongWithAColorAndAVariant()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Accent, BitColor.Warning);
            parameters.Add(p => p.Color, BitColor.Primary);
            parameters.Add(p => p.Variant, BitVariant.Outline);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-acc-wrn"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-pri"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-vot"));
    }

    [TestMethod]
    public void BitCardAccentShouldFollowItsParameter()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Accent, BitColor.Success);
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-acc-suc"));

        component.Render(parameters => parameters.Add(p => p.Accent, BitColor.Error));

        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-acc-suc"));
        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-acc-err"));

        component.Render(parameters => parameters.Add(p => p.Accent, (BitColor?)null));

        foreach (var name in component.Find(".bit-crd").ClassList)
        {
            Assert.IsFalse(name.StartsWith("bit-crd-acc", StringComparison.Ordinal), $"A cleared Accent left {name}.");
        }
    }

    #endregion

    #region Size

    [TestMethod]
    [DataRow(BitSize.Small, "bit-crd-sm")]
    [DataRow(BitSize.Medium, "bit-crd-md")]
    [DataRow(BitSize.Large, "bit-crd-lg")]
    public void BitCardSizeClassTest(BitSize? size, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            if (size.HasValue)
            {
                parameters.Add(p => p.Size, size.Value);
            }
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains(expected));
    }

    #endregion

    #region Sizing

    [TestMethod]
    public void BitCardFullSizeShouldApplyCorrectCssClasses()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.FullSize, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-fhe"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-fwi"));
    }

    [TestMethod]
    public void BitCardFullHeightShouldApplyCorrectCssClass()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.FullHeight, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-fhe"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-fwi"));
    }

    [TestMethod]
    public void BitCardFullWidthShouldApplyCorrectCssClass()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.FullWidth, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-fwi"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-fhe"));
    }

    [TestMethod]
    [DataRow("300px")]
    [DataRow("50%")]
    [DataRow("20rem")]
    public void BitCardWidthShouldApplyCorrectStyle(string width)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Width, width);
        });

        var card = component.Find(".bit-crd");
        Assert.IsTrue(card.GetAttribute("style")!.Contains($"width:{width}"));
    }

    [TestMethod]
    [DataRow("200px")]
    [DataRow("50%")]
    [DataRow("10rem")]
    public void BitCardHeightShouldApplyCorrectStyle(string height)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Height, height);
        });

        var card = component.Find(".bit-crd");
        Assert.IsTrue(card.GetAttribute("style")!.Contains($"height:{height}"));
    }

    [TestMethod]
    public void BitCardWidthAndHeightShouldApplyBothStyles()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Width, "300px");
            parameters.Add(p => p.Height, "200px");
        });

        var card = component.Find(".bit-crd");
        var style = card.GetAttribute("style")!;
        Assert.IsTrue(style.Contains("width:300px"));
        Assert.IsTrue(style.Contains("height:200px"));
    }

    [TestMethod]
    public void BitCardWidthAndHeightShouldNotRenderWhenNull()
    {
        var component = RenderComponent<BitCard>();

        var card = component.Find(".bit-crd");
        var style = card.GetAttribute("style");
        Assert.IsTrue(style is null || (style.Contains("width") is false && style.Contains("height") is false));
    }

    [TestMethod]
    public void BitCardMinAndMaxSizesShouldApplyTheirStyles()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.MinWidth, "10rem");
            parameters.Add(p => p.MaxWidth, "20rem");
            parameters.Add(p => p.MinHeight, "5rem");
            parameters.Add(p => p.MaxHeight, "15rem");
        });

        var style = component.Find(".bit-crd").GetAttribute("style")!;

        Assert.IsTrue(style.Contains("min-width:10rem"));
        Assert.IsTrue(style.Contains("max-width:20rem"));
        Assert.IsTrue(style.Contains("min-height:5rem"));
        Assert.IsTrue(style.Contains("max-height:15rem"));
    }

    #endregion

    #region Elevation & shadow

    [TestMethod]
    [DataRow(0)]
    [DataRow(1)]
    [DataRow(12)]
    [DataRow(24)]
    public void BitCardElevationShouldApplyCorrectClass(int elevation)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Elevation, elevation);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains($"bit-crd-e{elevation}"));
    }

    [TestMethod]
    [DataRow(25)]
    [DataRow(-1)]
    [DataRow(100)]
    public void BitCardElevationOutOfRangeShouldBeIgnored(int elevation)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Elevation, elevation);
        });

        var card = component.Find(".bit-crd");

        for (var i = 0; i <= 24; i++)
        {
            Assert.IsFalse(card.ClassList.Contains($"bit-crd-e{i}"));
        }
    }

    [TestMethod]
    public void BitCardWithoutElevationShouldNotRenderAnElevationClass()
    {
        var component = RenderComponent<BitCard>();

        var card = component.Find(".bit-crd");

        for (var i = 0; i <= 24; i++)
        {
            Assert.IsFalse(card.ClassList.Contains($"bit-crd-e{i}"));
        }
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardNoShadowTest(bool noShadow)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.NoShadow, noShadow);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(noShadow, card.ClassList.Contains("bit-crd-nsd"));
    }

    #endregion

    #region Shape & padding

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardNoPaddingTest(bool noPadding)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.NoPadding, noPadding);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(noPadding, card.ClassList.Contains("bit-crd-npd"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardOutlinedTest(bool outlined)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Outlined, outlined);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(outlined, card.ClassList.Contains("bit-crd-otl"));
    }

    [TestMethod]
    public void BitCardOutlinedShouldNotTakeTheBorderClassOff()
    {
        // Outlined is a shorthand: an explicit Border still decides the color of the rule.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Outlined, true);
            parameters.Add(p => p.Border, BitColorKind.Tertiary);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-otl"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-brd"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-btr"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardSquareTest(bool square)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Square, square);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(square, card.ClassList.Contains("bit-crd-sqr"));
    }

    #endregion

    #region Header

    [TestMethod]
    public void BitCardTitleShouldRenderTheHeaderAndSectionTheCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Card title");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual("Card title", component.Find(".bit-crd-ttl").TextContent);
        Assert.AreEqual(1, component.FindAll(".bit-crd-mai").Count);
    }

    [TestMethod]
    public void BitCardSubtitleShouldRender()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Subtitle, "Subtitle");
        });

        Assert.AreEqual("Subtitle", component.Find(".bit-crd-sub").TextContent);
    }

    [TestMethod]
    public void BitCardSubtitleAloneShouldStillRenderTheHeader()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Subtitle, "Subtitle");
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-hdr").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-ttl").Count);
        Assert.AreEqual("Subtitle", component.Find(".bit-crd-sub").TextContent);
    }

    [TestMethod]
    public void BitCardIconNameShouldRenderTheHeaderIcon()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.IconName, "Album");
        });

        var icon = component.Find(".bit-crd-hic");

        Assert.IsTrue(icon.ClassList.Contains("bit-icon--Album"));
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitCardIconTemplateShouldRenderInTheLeadingSlotAndKeepTheHeaderText()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Subtitle, "Subtitle");
            parameters.Add(p => p.IconTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-avatar");
                builder.AddContent(2, "AL");
                builder.CloseElement();
            }));
        });

        var slot = component.Find(".bit-crd-hic");

        Assert.AreEqual("DIV", slot.TagName);
        Assert.AreEqual(1, component.FindAll(".bit-crd-hic .custom-avatar").Count);
        Assert.IsNull(slot.GetAttribute("aria-hidden"));
        Assert.AreEqual("Title", component.Find(".bit-crd-ttl").TextContent);
        Assert.AreEqual("Subtitle", component.Find(".bit-crd-sub").TextContent);
    }

    [TestMethod]
    public void BitCardIconTemplateShouldWinOverTheIconName()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.IconName, "Album");
            parameters.Add(p => p.IconTemplate, (RenderFragment)(builder => builder.AddContent(0, "Avatar")));
        });

        var slot = component.Find(".bit-crd-hic");

        Assert.AreEqual(1, component.FindAll(".bit-crd-hic").Count);
        Assert.IsFalse(slot.ClassList.Contains("bit-icon--Album"));
        Assert.AreEqual("Avatar", slot.TextContent);
    }

    [TestMethod]
    public void BitCardIconTemplateAloneShouldSectionTheCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, (RenderFragment)(builder => builder.AddContent(0, "Avatar")));
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-mai > .bit-crd-hdr > .bit-crd-hic").Count);
    }

    [TestMethod]
    public void BitCardHeaderTemplateShouldWinOverTheIconTemplate()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.IconTemplate, (RenderFragment)(builder => builder.AddContent(0, "Avatar")));
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-header");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".custom-header").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-hic").Count);
    }

    [TestMethod]
    public void BitCardIconUrlShouldRenderTheHeaderIconAsADecorativeImage()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.IconUrl, "/images/logo.svg");
            parameters.Add(p => p.Classes, new BitCardClassStyles { Icon = "c-icon" });
            parameters.Add(p => p.Styles, new BitCardClassStyles { Icon = "color:indigo" });
        });

        var icon = component.Find(".bit-crd-hdr > .bit-crd-hic");

        // The picture says nothing the title beside it does not, so it is decoration like the glyph is.
        Assert.AreEqual("IMG", icon.TagName);
        Assert.AreEqual("/images/logo.svg", icon.GetAttribute("src"));
        Assert.AreEqual("", icon.GetAttribute("alt"));
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
        Assert.IsTrue(icon.ClassList.Contains("c-icon"));
        Assert.AreEqual("color:indigo", icon.GetAttribute("style"));
    }

    [TestMethod]
    public void BitCardIconUrlAloneShouldSectionTheCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.IconUrl, "/images/logo.svg");
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-mai > .bit-crd-hdr > img.bit-crd-hic").Count);
    }

    [TestMethod,
        DataRow("IconName"),
        DataRow("Icon"),
        DataRow("IconTemplate")
    ]
    public void BitCardIconUrlShouldGiveWayToTheOtherIcons(string other)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.IconUrl, "/images/logo.svg");

            if (other == "IconName") parameters.Add(p => p.IconName, "Album");
            if (other == "Icon") parameters.Add(p => p.Icon, BitIconInfo.Css("fa-solid fa-house"));
            if (other == "IconTemplate") parameters.Add(p => p.IconTemplate, (RenderFragment)(builder => builder.AddContent(0, "Avatar")));
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-hic").Count);
        Assert.AreEqual(0, component.FindAll("img.bit-crd-hic").Count);
    }

    [TestMethod]
    public void BitCardHeaderTemplateShouldReplaceTheTitleAndSubtitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Subtitle, "Subtitle");
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-header");
                builder.AddContent(2, "Custom");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".custom-header").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-ttl").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-sub").Count);
    }

    [TestMethod]
    public void BitCardHeaderTemplateShouldKeepTheActions()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "Custom")));
            parameters.Add(p => p.Actions, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "act-btn");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-act .act-btn").Count);
    }

    // The class lets the stylesheet move the actions to a line of their own, title or not, and a HeaderTemplate lays
    // itself out.
    [TestMethod]
    [DataRow("Title", false, true, true)]
    [DataRow(null, false, true, true)]
    [DataRow("Title", false, false, false)]
    [DataRow("Title", true, true, false)]
    public void BitCardShouldMarkOnlyAHeaderOfItsOwnWithActions(string? title, bool template, bool actions, bool marked)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, title);
            if (template)
            {
                parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "Custom")));
            }
            if (actions)
            {
                parameters.Add(p => p.Actions, (RenderFragment)(builder => builder.AddContent(0, "Act")));
            }
        });

        Assert.AreEqual(marked, component.Find(".bit-crd-hdr").ClassList.Contains("bit-crd-hac"));
    }

    [TestMethod]
    [DataRow(1)]
    [DataRow(3)]
    [DataRow(6)]
    public void BitCardHeadingLevelShouldMakeTheTitleAHeading(int level)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.HeadingLevel, level);
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.AreEqual("heading", title.GetAttribute("role"));
        Assert.AreEqual(level.ToString(), title.GetAttribute("aria-level"));
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(7)]
    [DataRow(-1)]
    public void BitCardHeadingLevelOutOfRangeShouldBeIgnored(int level)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.HeadingLevel, level);
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.IsNull(title.GetAttribute("role"));
        Assert.IsNull(title.GetAttribute("aria-level"));
    }

    [TestMethod]
    public void BitCardHeadingLevelShouldSurviveAClickableCard()
    {
        // The button of a clickable card is stretched over the content rather than wrapped around it, so the
        // title is not inside a control whose children are presentational and stays a heading.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.HeadingLevel, 3);
            parameters.Add(p => p.OnClick, () => { });
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("role"));
        Assert.AreEqual("heading", title.GetAttribute("role"));
        Assert.AreEqual("3", title.GetAttribute("aria-level"));
    }

    [TestMethod]
    [DataRow("button")]
    [DataRow("option")]
    [DataRow("tab")]
    [DataRow("switch")]
    public void BitCardHeadingLevelShouldBeDroppedOnAnyRoleThatPresentsItsChildren(string role)
    {
        // What is inside one of these roles is read as its name rather than as structure.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Title), "Title");
            builder.AddAttribute(2, nameof(BitCard.HeadingLevel), 3);
            builder.AddAttribute(3, "role", role);
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.IsNull(title.GetAttribute("role"));
        Assert.IsNull(title.GetAttribute("aria-level"));
    }

    [TestMethod]
    public void BitCardHeadingLevelShouldSurviveARoleThatIsNotAButton()
    {
        // The card only gives the heading up where it actually ended up reporting itself as a button; a card that
        // splatted a role of its own in is whatever that role says it is.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Title), "Title");
            builder.AddAttribute(2, nameof(BitCard.HeadingLevel), 3);
            builder.AddAttribute(3, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(4, "role", "article");
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.AreEqual("article", component.Find(".bit-crd").GetAttribute("role"));
        Assert.AreEqual("heading", title.GetAttribute("role"));
        Assert.AreEqual("3", title.GetAttribute("aria-level"));
    }

    [TestMethod]
    public void BitCardHeadingLevelShouldSurviveALinkedCard()
    {
        // A linked card is not a button - the anchor stretched over it is the control - so the title of one is
        // still the heading of the section the card is.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.HeadingLevel, 2);
            parameters.Add(p => p.Href, "https://bitplatform.dev");
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.AreEqual("heading", title.GetAttribute("role"));
        Assert.AreEqual("2", title.GetAttribute("aria-level"));
    }

    [TestMethod]
    public void BitCardWithoutHeadingLevelShouldLeaveTheTitlePlain()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
        });

        var title = component.Find(".bit-crd-ttl");

        Assert.IsNull(title.GetAttribute("role"));
        Assert.IsNull(title.GetAttribute("aria-level"));
    }

    #endregion

    #region Cover, body & footer

    [TestMethod]
    public void BitCardImageUrlShouldRenderTheCoverImage()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
        });

        var image = component.Find(".bit-crd-img");

        Assert.AreEqual("/images/a.png", image.GetAttribute("src"));
        Assert.AreEqual(string.Empty, image.GetAttribute("alt"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-cvr").Count);
    }

    [TestMethod]
    public void BitCardImageAltShouldNameTheCoverImage()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.ImageAlt, "A picture");
        });

        Assert.AreEqual("A picture", component.Find(".bit-crd-img").GetAttribute("alt"));
    }

    [TestMethod]
    public void BitCardImageHeightShouldRenderItsCustomProperty()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.ImageHeight, "9rem");
        });

        Assert.IsTrue(component.Find(".bit-crd").GetAttribute("style")!.Contains("--bit-crd-img-height:9rem"));
    }

    [TestMethod]
    [DataRow(BitImageLoading.Lazy, "lazy")]
    [DataRow(BitImageLoading.Eager, "eager")]
    public void BitCardImageLoadingShouldReachTheCoverImage(BitImageLoading loading, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.ImageLoading, loading);
        });

        Assert.AreEqual(expected, component.Find(".bit-crd-img").GetAttribute("loading"));
    }

    [TestMethod]
    public void BitCardWithoutImageLoadingShouldLeaveTheAttributeOff()
    {
        // No attribute at all rather than an explicit eager: eager is what the browser does anyway, and a card
        // that says so out loud cannot be told apart from one that was asked for it.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
        });

        Assert.IsNull(component.Find(".bit-crd-img").GetAttribute("loading"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardCoverOverlayTest(bool coverOverlay)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.CoverOverlay, coverOverlay);
        });

        Assert.AreEqual(coverOverlay, component.Find(".bit-crd").ClassList.Contains("bit-crd-ovl"));
    }

    [TestMethod]
    public void BitCardCoverOverlayShouldKeepTheCoverAndTheMainColumn()
    {
        // The overlay is only a layer change: the same cover and the same column of content are rendered, and
        // the raised slots are still inside that column so a linked hero card keeps its controls.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.CoverOverlay, true);
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Footer, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "ftr-btn");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-sct > .bit-crd-cvr > .bit-crd-img").Count);
        Assert.AreEqual(1, component.FindAll(".bit-crd-sct > .bit-crd-mai > .bit-crd-ftr > .ftr-btn").Count);
    }

    [TestMethod]
    public void BitCardCoverWidthShouldRenderItsCustomProperty()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Horizontal, true);
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.CoverWidth, "8rem");
        });

        Assert.IsTrue(component.Find(".bit-crd").GetAttribute("style")!.Contains("--bit-crd-cvr-width:8rem"));
    }

    [TestMethod]
    public void BitCardCoverRatioShouldRenderItsClassAndCustomProperty()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.CoverRatio, "16 / 9");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-cra"));
        Assert.IsTrue(card.GetAttribute("style")!.Contains("--bit-crd-cvr-ratio:16 / 9"));
    }

    [TestMethod]
    public void BitCardWithoutCoverRatioShouldNotRenderTheRatioClass()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
        });

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-cra"));
        Assert.IsFalse(card.GetAttribute("style")?.Contains("--bit-crd-cvr-ratio") ?? false);
    }

    [TestMethod]
    public void BitCardCoverRatioAloneShouldNotSectionTheCard()
    {
        // The ratio only sizes a cover; a card that has none is still the plain padded box it started as.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.CoverRatio, "1 / 1");
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-cra"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-cvr").Count);
    }

    [TestMethod]
    public void BitCardImagePositionShouldRenderItsCustomProperty()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/img.png");
            parameters.Add(p => p.ImagePosition, "top");
        });

        Assert.IsTrue(component.Find(".bit-crd").GetAttribute("style")!.Contains("--bit-crd-img-position:top"));
    }

    [TestMethod]
    public void BitCardWithoutImagePositionShouldNotRenderItsCustomProperty()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/img.png");
        });

        Assert.IsFalse((component.Find(".bit-crd").GetAttribute("style") ?? string.Empty).Contains("--bit-crd-img-position"));
    }

    [TestMethod]
    public void BitCardImagePositionAloneShouldNotSectionTheCard()
    {
        // It is only the crop of a cover the card already has; on its own there is nothing for it to move.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImagePosition, "top");
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-cvr").Count);
    }

    [TestMethod]
    public void BitCardCoverShouldTakePrecedenceOverImageUrl()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.Cover, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "class", "custom-cover");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-cvr .custom-cover").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-img").Count);
    }

    [TestMethod]
    public void BitCardChildContentShouldRenderIntoTheBodyOfASectionedCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-bdy .inner").Count);
    }

    [TestMethod]
    public void BitCardWithoutChildContentShouldNotRenderABody()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
        });

        Assert.AreEqual(0, component.FindAll(".bit-crd-bdy").Count);
    }

    [TestMethod]
    public void BitCardWithOnlyACoverShouldNotRenderAnEmptyMainColumn()
    {
        // An empty main column would hang its own block padding under the picture.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-cvr").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-mai").Count);
    }

    [TestMethod]
    public void BitCardFooterShouldRenderAndSectionTheCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Footer, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "ftr-btn");
                builder.CloseElement();
            }));
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-ftr .ftr-btn").Count);
    }

    [TestMethod]
    public void BitCardPartsShouldRenderInDocumentOrder()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Footer, (RenderFragment)(builder => builder.AddContent(0, "footer")));
            parameters.AddChildContent("<span>body</span>");
        });

        var html = component.Find(".bit-crd").InnerHtml;

        // The stylesheet and the layout both depend on this shape: cover, then main with the header, the body
        // and the footer inside it.
        var cover = html.IndexOf("bit-crd-cvr");
        var main = html.IndexOf("bit-crd-mai");
        var header = html.IndexOf("bit-crd-hdr");
        var body = html.IndexOf("bit-crd-bdy");
        var footer = html.IndexOf("bit-crd-ftr");

        Assert.IsTrue(cover >= 0 && main > cover && header > main && body > header && footer > body);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardDividerTest(bool divider)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Divider, divider);
        });

        Assert.AreEqual(divider, component.Find(".bit-crd").ClassList.Contains("bit-crd-dvd"));
    }

    [TestMethod]
    public void BitCardDividerAloneShouldNotSectionTheCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Divider, true);
            parameters.AddChildContent("<div>Body</div>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-dvd"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-sct"));
    }

    #endregion

    #region Floating actions

    [TestMethod]
    public void BitCardFloatingActionsShouldRenderAsADirectChildOfTheRoot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder => builder.AddContent(0, "star")));
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        var floating = component.Find(".bit-crd-fac");

        // It floats over the whole surface, so it hangs off the root rather than off the column of parts.
        Assert.AreEqual(1, component.FindAll(".bit-crd > .bit-crd-fac").Count);
        Assert.AreEqual("star", floating.TextContent);
    }

    [TestMethod]
    public void BitCardFloatingActionsAloneShouldNotSectionTheCard()
    {
        // A slot that is positioned over the card needs no column of parts under it.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder => builder.AddContent(0, "star")));
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-mai").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-bdy").Count);
        Assert.AreEqual(1, component.FindAll(".bit-crd > .inner").Count);
    }

    [TestMethod]
    public void BitCardFloatingActionsShouldStayOutsideTheMainColumnOfASectionedCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder => builder.AddContent(0, "star")));
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(1, component.FindAll(".bit-crd > .bit-crd-fac").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-mai .bit-crd-fac").Count);
    }

    [TestMethod]
    public void BitCardFloatingActionsShouldRenderAfterTheStretchedLink()
    {
        // The anchor is painted under the slot, which is what keeps the control in it clickable on a linked card.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder => builder.AddContent(0, "star")));
        });

        var children = component.Find(".bit-crd").Children;

        Assert.IsTrue(children[0].ClassList.Contains("bit-crd-lnk"));
        Assert.IsTrue(children[1].ClassList.Contains("bit-crd-fac"));
    }

    [TestMethod]
    public void BitCardWithoutFloatingActionsShouldNotRenderTheSlot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
        });

        Assert.AreEqual(0, component.FindAll(".bit-crd-fac").Count);
    }

    #endregion

    #region Reactivity

    [TestMethod]
    public void BitCardShouldSectionItselfWhenAPartArrivesLater()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-sct"));

        component.Render(parameters =>
        {
            parameters.AddChildContent("<span class=\"inner\">body</span>");
            parameters.Add(p => p.Footer, (RenderFragment)(builder => builder.AddContent(0, "footer")));
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-bdy .inner").Count);
    }

    [TestMethod]
    public void BitCardShouldSectionItselfWhenAnIconTemplateArrivesLater()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.AddChildContent("<div class=\"content\">Body</div>");
        });

        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-sct"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.IconTemplate, (RenderFragment)(builder => builder.AddContent(0, "Avatar")));
            parameters.AddChildContent("<div class=\"content\">Body</div>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-hic").Count);
        Assert.AreEqual(1, component.FindAll(".bit-crd-bdy .content").Count);
    }

    [TestMethod]
    public void BitCardShouldBecomeAControlWhenAClickHandlerArrivesLater()
    {
        var component = RenderComponent<BitCard>();

        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-int"));

        component.Render(parameters => parameters.Add(p => p.OnClick, () => { }));

        var card = component.Find(".bit-crd");
        Assert.IsTrue(card.ClassList.Contains("bit-crd-int"));
        Assert.AreEqual(1, component.FindAll("button.bit-crd-lnk").Count);
    }

    [TestMethod]
    public void BitCardShouldTakeTheStretchedButtonOffWhenTheClickHandlerGoesAway()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        component.Render(parameters => parameters.Add(p => p.OnClick, default(EventCallback<MouseEventArgs>)));

        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-int"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-lnk").Count);
    }

    [TestMethod]
    public void BitCardShouldStopBeingAControlWhenTheHrefGoesAway()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-int"));

        component.Render(parameters => parameters.Add(p => p.Href, (string?)null));

        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-int"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-lnk").Count);
    }

    #endregion

    #region Loading

    [TestMethod]
    public void BitCardLoadingShouldStandInForTheBody()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-ldg"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual("true", card.GetAttribute("aria-busy"));
        Assert.AreEqual(1, component.FindAll(".bit-crd-bdy .bit-crd-skl").Count);
        Assert.AreEqual(0, component.FindAll(".inner").Count);

        // The card draws its own placeholder bars rather than rendering another component of the library.
        Assert.AreEqual(3, component.FindAll(".bit-crd-skl .bit-crd-skb").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-skl .bit-smr").Count);
        Assert.AreEqual("true", component.Find(".bit-crd-skl").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitCardLoadingShouldKeepTheHeader()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Title, "Weekly report");
        });

        Assert.AreEqual("Weekly report", component.Find(".bit-crd-ttl").TextContent);
    }

    [TestMethod]
    public void BitCardLoadingTemplateShouldReplaceTheDefaultPlaceholder()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "class", "custom-loading");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual(1, component.FindAll(".bit-crd-bdy .custom-loading").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-skl").Count);
    }

    [TestMethod]
    public void BitCardLoadedCardShouldGiveTheContentBack()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        component.Render(parameters => parameters.Add(p => p.Loading, false));

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-ldg"));
        Assert.IsNull(card.GetAttribute("aria-busy"));
        Assert.AreEqual(1, component.FindAll(".inner").Count);
        Assert.AreEqual(0, component.FindAll(".bit-crd-skl").Count);
    }

    #endregion

    #region Horizontal, Reversed & Hoverable

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardHorizontalTest(bool horizontal)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Horizontal, horizontal);
        });

        Assert.AreEqual(horizontal, component.Find(".bit-crd").ClassList.Contains("bit-crd-hrz"));
    }

    // Each breakpoint carries the orientation of the one below it up until a value of its own replaces it, with
    // Horizontal as the base, and the card names the bands it is horizontal in - or the one class of a card that
    // comes out the same at every width.
    [TestMethod]
    [DataRow(false, null, true, null, null, null, null, "sm md lg xl xxl")]
    [DataRow(true, null, null, false, null, null, null, "xs sm")]
    [DataRow(false, true, null, false, null, true, null, "xs sm xl xxl")]
    [DataRow(true, false, true, false, true, false, true, "sm lg xxl")]
    [DataRow(false, null, null, null, null, null, true, "xxl")]
    [DataRow(true, null, null, null, true, null, null, "all")]
    [DataRow(false, null, null, false, null, null, null, "")]
    public void BitCardHorizontalBreakpointsTest(bool horizontal, bool? xs, bool? sm, bool? md, bool? lg, bool? xl, bool? xxl, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Horizontal, horizontal);
            parameters.Add(p => p.HorizontalXs, xs);
            parameters.Add(p => p.HorizontalSm, sm);
            parameters.Add(p => p.HorizontalMd, md);
            parameters.Add(p => p.HorizontalLg, lg);
            parameters.Add(p => p.HorizontalXl, xl);
            parameters.Add(p => p.HorizontalXxl, xxl);
        });

        var classes = component.Find(".bit-crd").ClassList;
        var bands = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        Assert.AreEqual(expected == "all", classes.Contains("bit-crd-hrz"));

        foreach (var band in new[] { "xs", "sm", "md", "lg", "xl", "xxl" })
        {
            Assert.AreEqual(Array.IndexOf(bands, band) >= 0, classes.Contains($"bit-crd-hrz-{band}"), band);
        }
    }

    [TestMethod]
    public void BitCardHorizontalBreakpointsShouldFollowAChangeOfTheirValue()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.HorizontalMd, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.ClassList.Contains("bit-crd-hrz-sm"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-hrz-md"));

        component.Render(parameters => parameters.Add(p => p.HorizontalSm, true));

        card = component.Find(".bit-crd");
        Assert.IsTrue(card.ClassList.Contains("bit-crd-hrz-sm"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-hrz-md"));

        // Every breakpoint unset again leaves the base alone, which is the one class or none at all.
        component.Render(parameters =>
        {
            parameters.Add(p => p.HorizontalSm, null);
            parameters.Add(p => p.HorizontalMd, null);
        });

        card = component.Find(".bit-crd");
        Assert.IsFalse(card.ClassList.Contains("bit-crd-hrz"));
        Assert.IsFalse(card.ClassName!.Contains("bit-crd-hrz-"));
    }

    [TestMethod]
    public void BitCardHorizontalBreakpointsShouldComposeWithReversed()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.HorizontalLg, true);
            parameters.Add(p => p.Reversed, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-hrz-lg"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-rev"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardReversedTest(bool reversed)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Reversed, reversed);
        });

        Assert.AreEqual(reversed, component.Find(".bit-crd").ClassList.Contains("bit-crd-rev"));
    }

    [TestMethod]
    public void BitCardReversedShouldComposeWithHorizontal()
    {
        // The two are independent: one picks the axis, the other picks which end of it the cover goes on.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Horizontal, true);
            parameters.Add(p => p.Reversed, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-hrz"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-rev"));
    }

    [TestMethod]
    public void BitCardReversedShouldNotChangeTheDocumentOrderOfTheParts()
    {
        // The order is reversed by the layout rather than by the markup, so the reading order of the card - the
        // one a screen reader and a stylesheet-less page follow - is the same either way.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Reversed, true);
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.ImageUrl, "/img.png");
        });

        var children = component.Find(".bit-crd").Children;

        Assert.IsTrue(children[0].ClassList.Contains("bit-crd-cvr"));
        Assert.IsTrue(children[1].ClassList.Contains("bit-crd-mai"));
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardScrollableBodyTest(bool scrollableBody)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ScrollableBody, scrollableBody);
        });

        Assert.AreEqual(scrollableBody, component.Find(".bit-crd").ClassList.Contains("bit-crd-scb"));
    }

    [TestMethod]
    public void BitCardScrollableBodyAloneShouldNotSectionTheCard()
    {
        // It says what the content does inside the card, not that the card grew any parts.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.ScrollableBody, true);
            parameters.AddChildContent("<span class=\"inner\">body</span>");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-scb"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-bdy").Count);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardHoverableTest(bool hoverable)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Hoverable, hoverable);
        });

        Assert.AreEqual(hoverable, component.Find(".bit-crd").ClassList.Contains("bit-crd-hov"));
    }

    #endregion

    #region Click

    [TestMethod]
    public void BitCardOnClickShouldStretchANativeButtonOverTheCard()
    {
        // The root is not made the button: the children of a button are presentational, so the controls of the
        // card would be buried in it. A native button laid over the surface is the control instead.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        var card = component.Find(".bit-crd");
        var button = component.Find(".bit-crd-lnk");

        Assert.AreEqual("BUTTON", button.TagName);
        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual(1, component.FindAll(".bit-crd > button.bit-crd-lnk").Count);
        Assert.IsNull(card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("tabindex"));
        Assert.IsNull(button.GetAttribute("tabindex"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-int"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-btn"));
    }

    [TestMethod]
    public void BitCardStretchedButtonShouldBeNamedByTheTitleAndDescribedByTheSubtitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "crd");
            parameters.Add(p => p.Title, "Backups");
            parameters.Add(p => p.Subtitle, "$4 / month");
            parameters.Add(p => p.OnClick, () => { });
        });

        var button = component.Find(".bit-crd-lnk");

        Assert.AreEqual("crd-ttl", button.GetAttribute("aria-labelledby"));
        Assert.AreEqual("crd-sub", button.GetAttribute("aria-describedby"));
        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitCardStretchedButtonShouldTakeTheAriaLabelOffTheRoot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Backups");
            parameters.Add(p => p.AriaLabel, "Add backups");
            parameters.Add(p => p.OnClick, () => { });
        });

        var card = component.Find(".bit-crd");
        var button = component.Find(".bit-crd-lnk");

        Assert.AreEqual("Add backups", button.GetAttribute("aria-label"));
        Assert.IsNull(button.GetAttribute("aria-labelledby"));
        Assert.IsNull(card.GetAttribute("aria-label"));
        Assert.IsNull(card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardStretchedButtonWithNothingToNameItShouldBeNamedByWhatTheCardSays()
    {
        // A plain padded box has no title to point at, so the button is named by the card's own content rather
        // than left nameless.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "crd");
            parameters.Add(p => p.OnClick, () => { });
            parameters.AddChildContent("Open the report");
        });

        Assert.AreEqual("crd", component.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardStretchedButtonWithACustomHeaderShouldBeNamedByTheBody()
    {
        // A card whose header is a template has no title to point at. Naming it by the whole card would fold the
        // controls of its actions and its footer into the name, each of which is announced on its own as well, so
        // the body names it instead.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "crd");
            parameters.Add(p => p.OnClick, () => { });
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "Ada Lovelace")));
            parameters.Add(p => p.Actions, (RenderFragment)(builder => builder.AddContent(0, "More")));
            parameters.Add(p => p.Footer, (RenderFragment)(builder => builder.AddContent(0, "Open")));
            parameters.AddChildContent("The first programmer.");
        });

        var body = component.Find(".bit-crd-bdy");

        Assert.AreEqual("crd-bdy", body.Id);
        Assert.AreEqual("crd-bdy", component.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardBodyShouldOnlyCarryAnIdWhereItNamesTheStretchedControl()
    {
        // The title names the button here, so nothing points at the body and it is given no id to be pointed at.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "crd");
            parameters.Add(p => p.Title, "Backups");
            parameters.Add(p => p.OnClick, () => { });
            parameters.AddChildContent("Nightly, kept for a month.");
        });

        Assert.IsFalse(component.Find(".bit-crd-bdy").HasAttribute("id"));
        Assert.AreEqual("crd-ttl", component.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLoadingCardShouldNotBeNamedByItsPlaceholder()
    {
        // The placeholder of a loading card says nothing, so a body that holds it is no name at all.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "crd");
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.OnClick, () => { });
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "Ada Lovelace")));
            parameters.AddChildContent("The first programmer.");
        });

        Assert.AreEqual("crd", component.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardClickOnTheStretchedButtonShouldFireOnClick()
    {
        var clicked = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find(".bit-crd-lnk").Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitCardSplattedRoleShouldMakeTheRootTheControl()
    {
        // An option of a listbox or a tab of a tab strip is that control itself, so no button is stretched over it.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(2, "role", "option");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("option", card.GetAttribute("role"));
        Assert.AreEqual("0", card.GetAttribute("tabindex"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-lnk").Count);
    }

    [TestMethod]
    [DataRow("listitem")]
    [DataRow("article")]
    [DataRow("region")]
    [DataRow("group")]
    [DataRow("none")]
    [DataRow("presentation")]
    public void BitCardSplattedStructuralRoleShouldKeepTheStretchedButton(string role)
    {
        // A structural role says what the card is on the page rather than what it does, so it does not make the
        // root a control: the button is still stretched over it, and it is the button that reports the state.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Selected), true);
            builder.AddAttribute(2, nameof(BitCard.SelectedChanged), EventCallback.Factory.Create<bool>(this, _ => { }));
            builder.AddAttribute(3, "role", role);
        });

        var card = component.Find(".bit-crd");
        var button = component.Find(".bit-crd > button.bit-crd-lnk");

        Assert.AreEqual(role, card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("tabindex"));
        Assert.IsNull(card.GetAttribute("aria-pressed"));
        Assert.AreEqual("true", button.GetAttribute("aria-pressed"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void BitCardBlankSplattedRoleShouldCountAsNoRole(string role)
    {
        // A blank role says nothing: it neither makes the root the control nor ends up on the element as an empty
        // attribute, and the role the card picks for itself takes its place.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(2, "role", role);
        });

        var card = component.Find(".bit-crd");

        Assert.IsFalse(card.HasAttribute("role"));
        Assert.IsNull(card.GetAttribute("tabindex"));
        Assert.AreEqual(1, component.FindAll(".bit-crd > button.bit-crd-lnk").Count);
    }

    [TestMethod]
    [DataRow("checkbox")]
    [DataRow("switch")]
    [DataRow("radio")]
    [DataRow("menuitemcheckbox")]
    [DataRow("menuitemradio")]
    public void BitCardSelectedShouldReportAriaCheckedOnARoleThatCarriesIt(string role)
    {
        // A card made a box to tick is that control itself, and reports its selection as the state it answers to.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Selected), true);
            builder.AddAttribute(2, nameof(BitCard.SelectedChanged), EventCallback.Factory.Create<bool>(this, _ => { }));
            builder.AddAttribute(3, "role", role);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("true", card.GetAttribute("aria-checked"));
        Assert.AreEqual("0", card.GetAttribute("tabindex"));
        Assert.IsNull(card.GetAttribute("aria-pressed"));
        Assert.IsNull(card.GetAttribute("aria-selected"));
        Assert.AreEqual(0, component.FindAll(".bit-crd-lnk").Count);
    }

    [TestMethod]
    public void BitCardWithoutOnClickShouldNotBeAControl()
    {
        var component = RenderComponent<BitCard>();

        var card = component.Find(".bit-crd");

        Assert.IsNull(card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("tabindex"));
        Assert.IsFalse(card.ClassList.Contains("bit-crd-int"));
    }

    [TestMethod]
    public void BitCardOnClickShouldFireOnClick()
    {
        var clicked = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        component.Find(".bit-crd").Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitCardSplattedRoleShouldRegisterTheButtonKeysOnTheRoot()
    {
        // A root made the control answers Enter and Space in the browser, where Space can wait for the key to come
        // back up and neither key scrolls the page - which a Blazor keydown handler cannot do per key.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(2, "role", "option");
        });

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys");

        Assert.AreEqual(component.FindComponent<BitCard>().Instance.RootElement.Id, ((ElementReference)invocation.Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitCardShouldRegisterTheButtonKeysOnlyOnce()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(2, "role", "option");
        });

        component.Render();
        component.Render();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys", calledTimes: 1);
    }

    [TestMethod]
    public void BitCardWithAStretchedControlShouldNotRegisterTheButtonKeys()
    {
        var selected = false;

        RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
        });

        // The stretched button is a native one, which answers Enter and Space on its own.
        RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        RenderComponent<BitCard>(parameters =>
        {
            parameters.Bind(p => p.Selected, selected, v => selected = v);
        });

        // A linked card is reached through its anchor, which answers Enter on its own.
        RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.OnClick, () => { });
        });

        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.Utils.registerButtonKeys");
    }

    [TestMethod]
    public void BitCardShouldNotAnswerAKeyInBlazor()
    {
        // The keys are the browser's job; a Blazor keydown handler would fire the card a second time and cost a
        // round trip on every keystroke of a Blazor Server app.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.Find(".bit-crd").KeyDown(new KeyboardEventArgs { Key = "Enter" }));
        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.Find(".bit-crd-lnk").KeyDown(new KeyboardEventArgs { Key = "Enter" }));
    }

    [TestMethod]
    public void BitCardDisabledShouldNotFireOnClick()
    {
        var clicked = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        var card = component.Find(".bit-crd");
        card.Click();

        var button = component.Find(".bit-crd-lnk");

        Assert.AreEqual(0, clicked);
        Assert.IsTrue(card.ClassList.Contains("bit-dis"));
        Assert.IsTrue(button.HasAttribute("disabled"));
        Assert.IsNull(card.GetAttribute("aria-disabled"));
        Assert.IsNull(card.GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCardWithoutOnClickShouldKeepThePagesOwnOnclick()
    {
        // A card with no click of its own writes the page's onclick back rather than an empty handler, which would
        // take the page's off the root.
        var pageClicks = 0;

        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => pageClicks++));
        });

        component.Find(".bit-crd").Click();

        Assert.AreEqual(1, pageClicks);
        Assert.IsFalse(component.Find(".bit-crd").ClassList.Contains("bit-crd-int"));
    }

    [TestMethod]
    public void BitCardDisabledWithoutOnClickShouldDropThePagesOwnOnclick()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Disabled), true);
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
        });

        Assert.IsFalse(component.Find(".bit-crd").HasAttribute("blazor:onclick"));
    }

    [TestMethod]
    public void BitCardTabIndexShouldReachTheStretchedButtonAndNotTheRoot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
            parameters.Add(p => p.TabIndex, "3");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("tabindex"));
        Assert.AreEqual("3", component.Find(".bit-crd-lnk").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCardTabIndexShouldOverrideTheDefaultOfARootThatIsTheControl()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(2, "role", "option");
            builder.AddAttribute(3, nameof(BitCard.TabIndex), "-1");
        });

        Assert.AreEqual("-1", component.Find(".bit-crd").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCardActionsShouldNotFireTheClickOfACardThatIsAButton()
    {
        // Pressing the overflow menu of a card is pressing the menu, not the card under it.
        var cardClicks = 0;
        var actionClicks = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.OnClick, () => cardClicks++);
            parameters.Add(p => p.Actions, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "action");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => actionClicks++));
                builder.CloseElement();
            }));
        });

        component.Find(".action").Click();

        Assert.AreEqual(1, actionClicks);
        Assert.AreEqual(0, cardClicks);

        // And the card itself still answers the pointer.
        component.Find(".bit-crd").Click();

        Assert.AreEqual(1, cardClicks);
    }

    [TestMethod]
    public void BitCardFooterShouldNotFireTheClickOfACardThatIsAButton()
    {
        var cardClicks = 0;
        var footerClicks = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => cardClicks++);
            parameters.Add(p => p.Footer, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "footer-button");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => footerClicks++));
                builder.CloseElement();
            }));
        });

        component.Find(".footer-button").Click();

        Assert.AreEqual(1, footerClicks);
        Assert.AreEqual(0, cardClicks);
    }

    [TestMethod]
    public void BitCardFloatingActionsShouldNotFireTheClickOfACardThatIsAButton()
    {
        var cardClicks = 0;
        var floatingClicks = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => cardClicks++);
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "floating-button");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => floatingClicks++));
                builder.CloseElement();
            }));
        });

        component.Find(".floating-button").Click();

        Assert.AreEqual(1, floatingClicks);
        Assert.AreEqual(0, cardClicks);
    }

    [TestMethod]
    [DataRow(nameof(BitCard.Actions))]
    [DataRow(nameof(BitCard.Footer))]
    [DataRow(nameof(BitCard.FloatingActions))]
    public void BitCardSlotKeyPressShouldNotReachTheAncestorsOfACardThatIsAButton(string slot)
    {
        // A key pressed on a control in one of the slots is that control's: on a card that is a control of its own it
        // stops there, so Enter on a footer button does not also act on the list or the grid the card is an item of.
        var selected = false;
        var slotKeys = 0;
        var outerKeys = 0;

        var component = Context.Render(builder =>
        {
            builder.OpenElement(0, "div");
            builder.AddAttribute(1, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => outerKeys++));
            builder.OpenComponent<BitCard>(2);
            builder.AddAttribute(3, nameof(BitCard.Title), "Title");
            builder.AddAttribute(4, nameof(BitCard.Selected), selected);
            builder.AddAttribute(5, nameof(BitCard.SelectedChanged), EventCallback.Factory.Create<bool>(this, v => selected = v));
            builder.AddAttribute(6, slot, (RenderFragment)(b =>
            {
                b.OpenElement(0, "button");
                b.AddAttribute(1, "class", "slot-button");
                b.AddAttribute(2, "onkeydown", EventCallback.Factory.Create<KeyboardEventArgs>(this, () => slotKeys++));
                b.CloseElement();
            }));
            builder.CloseComponent();
            builder.CloseElement();
        });

        component.Find(".slot-button").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual(1, slotKeys);
        Assert.AreEqual(0, outerKeys);
        Assert.IsFalse(selected);
    }

    [TestMethod]
    public void BitCardFooterShouldNotFireTheClickOfALinkedCardEither()
    {
        // A linked card is not a button, but its click handler is still its own: the buttons the block-link
        // pattern keeps reachable in the footer must not fire it on their way past.
        var cardClicks = 0;
        var footerClicks = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.OnClick, () => cardClicks++);
            parameters.Add(p => p.Footer, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "button");
                builder.AddAttribute(1, "class", "footer-button");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => footerClicks++));
                builder.CloseElement();
            }));
        });

        component.Find(".footer-button").Click();

        Assert.AreEqual(1, footerClicks);
        Assert.AreEqual(0, cardClicks);

        component.Find(".bit-crd").Click();

        Assert.AreEqual(1, cardClicks);
    }

    [TestMethod]
    public void BitCardFooterClickShouldStillLeaveAPlainCard()
    {
        // A card that is not a control of its own swallows nothing: whatever the app wrapped the card in still
        // sees the clicks of the buttons inside it, the way it would without a card in between.
        var outerClicks = 0;

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, []);
            parameters.AddChildContent(builder =>
            {
                builder.OpenElement(0, "div");
                builder.AddAttribute(1, "class", "outer");
                builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => outerClicks++));

                builder.OpenComponent<BitCard>(3);
                builder.AddAttribute(4, nameof(BitCard.Footer), (RenderFragment)(inner =>
                {
                    inner.OpenElement(0, "button");
                    inner.AddAttribute(1, "class", "footer-button");
                    inner.CloseElement();
                }));
                builder.CloseComponent();

                builder.CloseElement();
            });
        });

        component.Find(".footer-button").Click();

        Assert.AreEqual(1, outerClicks);
    }

    #endregion

    #region Link

    [TestMethod]
    public void BitCardHrefShouldRenderTheStretchedLink()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.AreEqual("https://bitplatform.dev", link.GetAttribute("href"));
        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-int"));
    }

    [TestMethod]
    public void BitCardWithoutHrefShouldNotRenderTheStretchedLink()
    {
        var component = RenderComponent<BitCard>();

        Assert.AreEqual(0, component.FindAll(".bit-crd-lnk").Count);
    }

    [TestMethod]
    public void BitCardLinkShouldNotMakeTheRootAButton()
    {
        // The anchor over the surface is the control; a role on the root as well would be a second one.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.OnClick, () => { });
        });

        Assert.AreNotEqual("button", component.Find(".bit-crd").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardLinkShouldBeNamedByTheTitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "bit BlazorUI");
        });

        var link = component.Find(".bit-crd-lnk");
        var title = component.Find(".bit-crd-ttl");

        Assert.AreEqual(title.Id, link.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLinkNamedByTheTitleShouldBeDescribedByTheSubtitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "Theming");
            parameters.Add(p => p.Subtitle, "5 min read");
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.AreEqual(component.Find(".bit-crd-ttl").Id, link.GetAttribute("aria-labelledby"));
        Assert.AreEqual(component.Find(".bit-crd-sub").Id, link.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCardLinkShouldNotBeDescribedByTheSubtitleThatNamesIt()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Subtitle, "blazorui.bitplatform.dev");
        });

        Assert.IsNull(component.Find(".bit-crd-lnk").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCardLinkNamedByTheAppShouldNotBeDescribedByTheSubtitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "Theming");
            parameters.Add(p => p.Subtitle, "5 min read");
            parameters.Add(p => p.AriaLabel, "Read the theming guide");
        });

        Assert.IsNull(component.Find(".bit-crd-lnk").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCardLinkAriaLabelShouldWinOverTheTitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "bit BlazorUI");
            parameters.Add(p => p.AriaLabel, "Open the docs");
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.AreEqual("Open the docs", link.GetAttribute("aria-label"));
        Assert.IsNull(link.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLinkShouldFallBackToTheSubtitleForItsName()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Subtitle, "blazorui.bitplatform.dev");
        });

        var link = component.Find(".bit-crd-lnk");
        var subtitle = component.Find(".bit-crd-sub");

        Assert.AreEqual(subtitle.Id, link.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLinkShouldNotBeNamedByATitleACustomHeaderTookOff()
    {
        // A custom header replaces the title and the subtitle, so neither id is on the page. Pointing the link
        // at one of them anyway would name it after an element that was never rendered, which leaves it with no
        // accessible name at all. The link is named by everything the card says instead.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "crd");
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "bit BlazorUI");
            parameters.Add(p => p.Subtitle, "blazorui.bitplatform.dev");
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "Custom")));
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.AreEqual(0, component.FindAll(".bit-crd-ttl").Count);
        Assert.AreEqual("crd", link.GetAttribute("aria-labelledby"));
        Assert.IsNull(link.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCardLinkAriaLabelShouldStillNameACustomHeaderCard()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "bit BlazorUI");
            parameters.Add(p => p.HeaderTemplate, (RenderFragment)(builder => builder.AddContent(0, "Custom")));
            parameters.Add(p => p.AriaLabel, "Open the docs");
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.AreEqual("Open the docs", link.GetAttribute("aria-label"));
        Assert.IsNull(link.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLinkShouldTakeTheNameOffTheRoot()
    {
        // The name belongs to the control the reader lands on; a copy on the wrapper reads the words twice.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.AriaLabel, "Open the docs");
        });

        var card = component.Find(".bit-crd");

        Assert.IsNull(card.GetAttribute("aria-label"));
        Assert.IsNull(card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardTargetBlankShouldGetNoOpener()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, "_blank");
        });

        Assert.AreEqual("noopener", component.Find(".bit-crd-lnk").GetAttribute("rel"));
    }

    [TestMethod]
    public void BitCardExplicitRelShouldWinOverTheDefault()
    {
        // noreferrer already keeps the opened page from reaching back, so noopener is not added on top of it.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, "_blank");
            parameters.Add(p => p.Rel, BitLinkRels.NoFollow | BitLinkRels.NoReferrer);
        });

        var rel = component.Find(".bit-crd-lnk").GetAttribute("rel")!;

        Assert.IsTrue(rel.Contains("nofollow"));
        Assert.IsTrue(rel.Contains("noreferrer"));
        Assert.IsFalse(rel.Contains("noopener"));
    }

    [TestMethod]
    public void BitCardExplicitRelShouldStillGetNoOpenerForTargetBlank()
    {
        // A rel that says nothing about the opener does not waive the protection against reverse tabnabbing.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, "_blank");
            parameters.Add(p => p.Rel, BitLinkRels.NoFollow);
        });

        var rel = component.Find(".bit-crd-lnk").GetAttribute("rel")!;

        Assert.IsTrue(rel.Contains("nofollow"));
        Assert.IsTrue(rel.Contains("noopener"));
    }

    [TestMethod]
    public void BitCardOpenerRelShouldHandTheNewTabItsOpenerBack()
    {
        // Opener is the one way an author asks for the opener relationship back, so no noopener is added to
        // contradict it - the same rule every anchor of the library follows.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Target, "_blank");
            parameters.Add(p => p.Rel, BitLinkRels.Opener);
        });

        Assert.AreEqual("opener", component.Find(".bit-crd-lnk").GetAttribute("rel"));
    }

    [TestMethod]
    public void BitCardFragmentHrefShouldNotGetARel()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "#section");
            parameters.Add(p => p.Target, "_blank");
        });

        Assert.IsNull(component.Find(".bit-crd-lnk").GetAttribute("rel"));
    }

    [TestMethod]
    public void BitCardDownloadShouldReachTheStretchedLink()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "/files/a.pdf");
            parameters.Add(p => p.Download, "a.pdf");
        });

        Assert.AreEqual("a.pdf", component.Find(".bit-crd-lnk").GetAttribute("download"));
    }

    [TestMethod]
    public void BitCardDisabledLinkShouldLoseItsHrefAndFocus()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Disabled, true);
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.IsNull(link.GetAttribute("href"));
        Assert.AreEqual("-1", link.GetAttribute("tabindex"));
        Assert.AreEqual("true", link.GetAttribute("aria-disabled"));
        // An anchor without an href is a generic element, which may carry neither aria-disabled nor a name.
        Assert.AreEqual("link", link.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardEnabledLinkShouldKeepItsImplicitRole()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
        });

        Assert.IsNull(component.Find(".bit-crd-lnk").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardSplattedLabelledByShouldNameTheStretchedLink()
    {
        // The name of a linked card belongs to the anchor a reader lands on, whichever way the card was named -
        // and a second copy of it left on the wrapper would have the same words announced twice.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Href), "https://bitplatform.dev");
            builder.AddAttribute(2, nameof(BitCard.Title), "Title");
            builder.AddAttribute(3, "aria-labelledby", "some-heading");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-labelledby"));
        Assert.AreEqual("some-heading", component.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardSplattedLabelledByShouldStayOnAnUnlinkedCard()
    {
        var component = RenderSplattedCard(builder => builder.AddAttribute(1, "aria-labelledby", "some-heading"));

        Assert.AreEqual("some-heading", component.Find(".bit-crd").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLinkTabIndexShouldReachTheAnchorAndNotTheRoot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.TabIndex, "3");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("tabindex"));
        Assert.AreEqual("3", component.Find(".bit-crd-lnk").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCardLinkShouldNotTakeATabStopOfItsOwn()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.OnClick, () => { });
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("tabindex"));
        Assert.IsNull(component.Find(".bit-crd-lnk").GetAttribute("tabindex"));
    }

    #endregion

    #region Selection

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitCardSelectedShouldApplyItsClass(bool selected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Selected, selected);
        });

        Assert.AreEqual(selected, component.Find(".bit-crd").ClassList.Contains("bit-crd-sel"));
    }

    [TestMethod]
    public void BitCardBoundSelectedShouldMakeTheCardAToggle()
    {
        var selected = false;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Bind(p => p.Selected, selected, v => selected = v);
        });

        var button = component.Find(".bit-crd-lnk");

        Assert.AreEqual("false", button.GetAttribute("aria-pressed"));

        button.Click();

        Assert.IsTrue(selected);
        Assert.AreEqual("true", component.Find(".bit-crd-lnk").GetAttribute("aria-pressed"));
        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-pressed"));
        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-sel"));
    }

    [TestMethod]
    public void BitCardDisabledShouldNotToggleTheSelection()
    {
        var selected = false;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Bind(p => p.Selected, selected, v => selected = v);
        });

        component.Find(".bit-crd").Click();

        Assert.IsFalse(selected);
    }

    [TestMethod]
    public void BitCardLinkedShouldNotToggleTheSelectionButShouldStillClick()
    {
        var selected = false;
        var clicked = false;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.OnClick, () => clicked = true);
            parameters.Bind(p => p.Selected, selected, v => selected = v);
        });

        component.Find(".bit-crd").Click();

        Assert.IsFalse(selected);
        Assert.IsTrue(clicked);
    }

    [TestMethod]
    public void BitCardClickableSelectedShouldReportAriaPressedWithoutABinding()
    {
        // The app flipped the value itself rather than binding it. The card is still a button that is pressed, and a
        // button whose state only the sighted reader can see has no state at all.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
            parameters.Add(p => p.Selected, true);
        });

        Assert.AreEqual("true", component.Find(".bit-crd-lnk").GetAttribute("aria-pressed"));
        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-sel"));
    }

    [TestMethod]
    public void BitCardClickableWithoutAnySelectionShouldNotReportAriaPressed()
    {
        // A card that only does something is a plain button, and a plain button is not a toggle.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
        });

        Assert.IsNull(component.Find(".bit-crd-lnk").GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public void BitCardLinkedSelectedShouldNotReportAriaPressed()
    {
        // aria-pressed belongs to a button, and a linked card is not one.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Selected, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsNull(card.GetAttribute("aria-pressed"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-sel"));
    }

    [TestMethod]
    [DataRow("option")]
    [DataRow("row")]
    [DataRow("gridcell")]
    [DataRow("tab")]
    [DataRow("treeitem")]
    [DataRow("columnheader")]
    [DataRow("rowheader")]
    public void BitCardSelectedShouldReportAriaSelectedOnARoleThatCarriesIt(string role)
    {
        // aria-pressed belongs to a button. A card made an item of a listbox, a grid, a tree or a tab strip
        // reports the very same selection with the state its own role answers to.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Selected), true);
            builder.AddAttribute(2, nameof(BitCard.SelectedChanged), EventCallback.Factory.Create<bool>(this, _ => { }));
            builder.AddAttribute(3, "role", role);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(role, card.GetAttribute("role"));
        Assert.AreEqual("true", card.GetAttribute("aria-selected"));
        Assert.IsNull(card.GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public void BitCardUnselectedShouldStillReportAriaSelectedOnARoleThatCarriesIt()
    {
        // A toggle that only says so while it is on is a toggle whose off state cannot be told from no state.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.SelectedChanged), EventCallback.Factory.Create<bool>(this, _ => { }));
            builder.AddAttribute(2, "role", "option");
        });

        Assert.AreEqual("false", component.Find(".bit-crd").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitCardWithoutASelectionShouldNotReportAriaSelected()
    {
        var component = RenderSplattedCard(builder => builder.AddAttribute(1, "role", "option"));

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitCardSelectedShouldReportNeitherStateOnARoleThatCarriesNeither()
    {
        // An article is not a control and has no selection to report; the ring is all such a card has to show
        // for it, which is what the Selected docs warn about.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Selected), true);
            builder.AddAttribute(2, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(3, "role", "article");
        });

        var card = component.Find(".bit-crd");

        Assert.IsNull(card.GetAttribute("aria-pressed"));
        Assert.IsNull(card.GetAttribute("aria-selected"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-sel"));
    }

    [TestMethod]
    public void BitCardSelectableCardShouldNotReportAriaSelectedOnItsOwnRole()
    {
        // The button stretched over a clickable card does not carry a selection, so nothing but aria-pressed is
        // reported there, and nothing at all on the root.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => { });
            parameters.Add(p => p.Selected, true);
        });

        var button = component.Find(".bit-crd-lnk");

        Assert.AreEqual("true", button.GetAttribute("aria-pressed"));
        Assert.IsNull(button.GetAttribute("aria-selected"));
        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitCardUnboundSelectedShouldNotReportAriaPressed()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Selected, true);
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-pressed"));
    }

    #endregion

    #region Accessibility & attributes

    [TestMethod]
    public void BitCardAriaLabelShouldGiveTheCardAGroupRole()
    {
        // aria-label on an element with no role of its own is not guaranteed to be announced.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "A card");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("A card", card.GetAttribute("aria-label"));
        Assert.AreEqual("group", card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardSplattedLabelledByShouldGiveTheCardAGroupRole()
    {
        // A name pointing at a heading elsewhere on the page names the card just as an AriaLabel does, and it is
        // just as unlikely to be announced on an element that reports no role at all.
        var component = RenderSplattedCard(builder => builder.AddAttribute(1, "aria-labelledby", "some-heading"));

        var card = component.Find(".bit-crd");

        Assert.AreEqual("some-heading", card.GetAttribute("aria-labelledby"));
        Assert.AreEqual("group", card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardWithNoNameAtAllShouldNotReportAGroupRole()
    {
        // A group is the role of a box that was given a name; an unnamed one is just a box.
        var component = RenderComponent<BitCard>(parameters => parameters.Add(p => p.Title, "Title"));

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardLinkedCardShouldNotBecomeAGroupFromItsLabelledBy()
    {
        // The name of a linked card belongs to the anchor stretched over it, which is the control a reader lands
        // on, so the wrapper stays a plain box rather than becoming a second named thing.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Href), "https://bitplatform.dev");
            builder.AddAttribute(2, "aria-labelledby", "some-heading");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardSplattedRoleShouldWinOverTheOneTheCardPicks()
    {
        // The splat only reaches the card through the render tree: HtmlAttributes is a plain parameter on
        // BitComponentBase rather than a CaptureUnmatchedValues one, so bUnit's AddUnmatched cannot feed it.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.AriaLabel), "A card");
            builder.AddAttribute(2, "role", "article");
        });

        Assert.AreEqual("article", component.Find(".bit-crd").GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardTabIndexShouldReachAPlainCard()
    {
        // A card the page asked to be focusable is focusable, control or not - and the stylesheet gives every
        // focusable card a ring, so it is one the keyboard can see it has reached.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.TabIndex, "0");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("0", card.GetAttribute("tabindex"));
        Assert.IsNull(card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardDisabledPlainCardShouldLeaveTheTabOrder()
    {
        // A stop the keyboard can still land on but nothing answers on is worse than no stop at all, and that
        // holds for a card the page made focusable itself just as much as for one the card made a button.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.TabIndex, "0");
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCardDisabledSplattedTabIndexShouldLeaveTheTabOrderToo()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Disabled), true);
            builder.AddAttribute(2, "tabindex", "0");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitCardIdShouldLandOnTheRoot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "my-card");
        });

        Assert.AreEqual("my-card", component.Find(".bit-crd").Id);
    }

    [TestMethod]
    public void BitCardTitleIdShouldBeDerivedFromTheCardId()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Id, "my-card");
            parameters.Add(p => p.Title, "Title");
        });

        Assert.AreEqual("my-card-ttl", component.Find(".bit-crd-ttl").Id);
    }

    [TestMethod]
    [DataRow(BitDir.Ltr, "ltr")]
    [DataRow(BitDir.Rtl, "rtl")]
    [DataRow(BitDir.Auto, "auto")]
    public void BitCardDirShouldLandOnTheRoot(BitDir dir, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(expected, card.GetAttribute("dir"));
        Assert.AreEqual(dir == BitDir.Rtl, card.ClassList.Contains("bit-rtl"));
    }

    [TestMethod]
    [DataRow(BitVisibility.Visible, "")]
    [DataRow(BitVisibility.Hidden, "visibility:hidden")]
    [DataRow(BitVisibility.Collapsed, "display:none")]
    public void BitCardVisibilityTest(BitVisibility visibility, string expected)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-crd").GetAttribute("style") ?? string.Empty;

        if (expected.HasValue())
        {
            Assert.IsTrue(style.Contains(expected));
        }
        else
        {
            Assert.IsFalse(style.Contains("visibility:hidden"));
            Assert.IsFalse(style.Contains("display:none"));
        }
    }

    [TestMethod]
    public void BitCardHtmlAttributesShouldLandOnTheRoot()
    {
        var component = RenderSplattedCard(builder => builder.AddAttribute(1, "data-test", "card"));

        Assert.AreEqual("card", component.Find(".bit-crd").GetAttribute("data-test"));
    }

    private IRenderedComponent<BitParams> RenderSplattedCard(Action<RenderTreeBuilder> attributes)
    {
        return RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, []);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                attributes(builder);
                builder.CloseComponent();
            });
        });
    }

    [TestMethod]
    public void BitCardDisabledPlainCardShouldNotReportAriaDisabled()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-dis"));
        Assert.IsNull(card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitCardDisabledNamedCardShouldReportAriaDisabled()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Release notes");
            parameters.Add(p => p.Disabled, true);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("group", card.GetAttribute("role"));
        Assert.AreEqual("true", card.GetAttribute("aria-disabled"));
    }

    #endregion

    #region Element

    [TestMethod]
    public void BitCardShouldRenderADivByDefault()
    {
        var component = RenderComponent<BitCard>(parameters => parameters.Add(p => p.Title, "Title"));

        Assert.AreEqual("DIV", component.Find(".bit-crd").TagName);
    }

    [TestMethod]
    [DataRow("article")]
    [DataRow("section")]
    [DataRow("aside")]
    [DataRow("li")]
    public void BitCardElementShouldRenderTheRootAsThatTag(string element)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, element);
            parameters.Add(p => p.Id, "my-card");
            parameters.Add(p => p.Outlined, true);
            parameters.Add(p => p.Title, "Title");
            parameters.AddChildContent("<p class=\"content\">Body</p>");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(element.ToUpperInvariant(), card.TagName);
        Assert.AreEqual("my-card", card.Id);
        Assert.IsTrue(card.ClassList.Contains("bit-crd-otl"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-sct"));
        Assert.IsNotNull(card.QuerySelector(".bit-crd-ttl"));
        Assert.IsNotNull(card.QuerySelector(".bit-crd-bdy .content"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    [DataRow("my card")]
    [DataRow("<section>")]
    [DataRow("1section")]
    [DataRow("hr")]
    [DataRow("img")]
    [DataRow("a")]
    [DataRow("button")]
    [DataRow("p")]
    [DataRow("h2")]
    [DataRow("ul")]
    [DataRow("table")]
    [DataRow("template")]
    [DataRow("textarea")]
    [DataRow("SELECT")]
    public void BitCardInvalidOrVoidElementShouldFallBackToADiv(string element)
    {
        // A name carrying whitespace or a "<" would write markup of its own, one that is not a name throws where the
        // browser builds the element, and a void element would drop the content of the card.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, element);
            parameters.AddChildContent("<p class=\"content\">Body</p>");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("DIV", card.TagName);
        Assert.IsNotNull(card.QuerySelector(".content"));
    }

    [TestMethod]
    public void BitCardElementShouldBeTrimmed()
    {
        var component = RenderComponent<BitCard>(parameters => parameters.Add(p => p.Element, " section "));

        Assert.AreEqual("SECTION", component.Find(".bit-crd").TagName);
    }

    [TestMethod]
    public void BitCardElementShouldReplaceTheRootWhenItChanges()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "section");
            parameters.Add(p => p.Title, "Title");
        });

        Assert.AreEqual("SECTION", component.Find(".bit-crd").TagName);

        component.Render(parameters => parameters.Add(p => p.Element, "article"));

        var card = component.Find(".bit-crd");

        Assert.AreEqual("ARTICLE", card.TagName);
        Assert.AreEqual(card.QuerySelector(".bit-crd-ttl")!.Id, card.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    [DataRow("article")]
    [DataRow("aside")]
    [DataRow("nav")]
    [DataRow("section")]
    [DataRow("SECTION")]
    public void BitCardSectioningElementShouldBeTitledByItsTitle(string element)
    {
        // A section named by its heading is a region a reader finds among the landmarks of the page.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, element);
            parameters.Add(p => p.Title, "Getting started");
            parameters.Add(p => p.Subtitle, "5 min read");
        });

        var card = component.Find(".bit-crd");
        var title = component.Find(".bit-crd-ttl");

        Assert.IsTrue(title.Id.HasValue());
        Assert.AreEqual(title.Id, card.GetAttribute("aria-labelledby"));
        // A sectioning element has a role of its own, which the group role of a named div would take away.
        Assert.IsNull(card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("aria-label"));
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("div")]
    [DataRow("li")]
    [DataRow("header")]
    public void BitCardElementThatIsNotSectioningShouldNotBeTitledByItsTitle(string? element)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, element);
            parameters.Add(p => p.Title, "Title");
        });

        var card = component.Find(".bit-crd");

        Assert.IsNull(card.GetAttribute("aria-labelledby"));
        Assert.IsNull(card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardSectioningElementWithoutATitleShouldNotBeLabelled()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "section");
            parameters.Add(p => p.Subtitle, "Only a subtitle");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardSectioningElementShouldNotPointAtATitleACustomHeaderTookOff()
    {
        // An aria-labelledby aimed at an element that was never rendered leaves the section with no name at all.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "section");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.HeaderTemplate, "<span>Custom header</span>");
        });

        Assert.IsNull(component.Find(".bit-crd").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardSectioningElementAriaLabelShouldWinOverTheTitle()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "section");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.AriaLabel, "Release notes");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("Release notes", card.GetAttribute("aria-label"));
        Assert.IsNull(card.GetAttribute("aria-labelledby"));
        Assert.IsNull(card.GetAttribute("role"));
    }

    [TestMethod]
    public void BitCardSectioningElementShouldKeepThePagesOwnName()
    {
        var labelledBy = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "section");
            builder.AddAttribute(2, nameof(BitCard.Title), "Title");
            builder.AddAttribute(3, "aria-labelledby", "some-heading");
        });

        Assert.AreEqual("some-heading", labelledBy.Find(".bit-crd").GetAttribute("aria-labelledby"));
        Assert.IsNull(labelledBy.Find(".bit-crd").GetAttribute("role"));

        var label = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "section");
            builder.AddAttribute(2, nameof(BitCard.Title), "Title");
            builder.AddAttribute(3, "aria-label", "The page's own name");
        });

        Assert.AreEqual("The page's own name", label.Find(".bit-crd").GetAttribute("aria-label"));
        Assert.IsNull(label.Find(".bit-crd").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardSectioningElementWithASplattedRoleShouldNotBeTitledByItsTitle()
    {
        // A role of the page's own says what the card is instead of the tag, and is the page's to name.
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "article");
            builder.AddAttribute(2, nameof(BitCard.Title), "Title");
            builder.AddAttribute(3, "role", "listitem");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("listitem", card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardLinkedSectioningElementShouldLeaveTheNameToTheLink()
    {
        // The title already names the link stretched over the card; a section named by it as well would have the
        // same words announced twice.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "article");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Href, "https://bitplatform.dev");
        });

        var card = component.Find(".bit-crd");
        var title = component.Find(".bit-crd-ttl");

        Assert.AreEqual("ARTICLE", card.TagName);
        Assert.IsNull(card.GetAttribute("aria-labelledby"));
        Assert.AreEqual(title.Id, component.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardClickableSectioningElementShouldKeepItsStretchedButton()
    {
        var clicked = 0;

        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "section");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.OnClick, () => clicked++);
        });

        var card = component.Find(".bit-crd");
        var button = component.Find("button.bit-crd-lnk");

        Assert.AreEqual("SECTION", card.TagName);
        Assert.IsTrue(card.ClassList.Contains("bit-crd-btn"));
        Assert.IsNull(card.GetAttribute("aria-labelledby"));
        Assert.AreEqual(component.Find(".bit-crd-ttl").Id, button.GetAttribute("aria-labelledby"));

        card.Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitCardNamedElementWithARoleOfItsOwnShouldNotBecomeAGroup()
    {
        // A named section is already a region; the group role would take that away.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "section");
            parameters.Add(p => p.AriaLabel, "A card");
            parameters.Add(p => p.Disabled, true);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("A card", card.GetAttribute("aria-label"));
        Assert.IsNull(card.GetAttribute("role"));
        Assert.IsNull(card.GetAttribute("aria-disabled"));
        Assert.IsTrue(card.ClassList.Contains("bit-dis"));
    }

    [TestMethod]
    [DataRow("span")]
    [DataRow("em")]
    [DataRow("header")]
    [DataRow("footer")]
    public void BitCardNamedElementWhoseRoleCannotBeNamedShouldBecomeAGroup(string element)
    {
        // These tags map to roles that prohibit a name (or to no role at all), so the name would never be read.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, element);
            parameters.Add(p => p.AriaLabel, "A card");
            parameters.Add(p => p.Disabled, true);
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual(element.ToUpperInvariant(), card.TagName);
        Assert.AreEqual("A card", card.GetAttribute("aria-label"));
        Assert.AreEqual("group", card.GetAttribute("role"));
        Assert.AreEqual("true", card.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitCardElementRootControlShouldRegisterTheButtonKeysOnTheRoot()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(2, nameof(BitCard.Element), "article");
            builder.AddAttribute(3, "role", "option");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("ARTICLE", card.TagName);
        Assert.AreEqual("0", card.GetAttribute("tabindex"));

        var invocation = Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys");

        Assert.AreEqual(component.FindComponent<BitCard>().Instance.RootElement.Id, ((ElementReference)invocation.Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitCardRootControlShouldRegisterTheButtonKeysAgainOnANewElement()
    {
        // A new tag is a new element, which has none of the listeners the last one was given.
        var element = "div";

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, []);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
                builder.AddAttribute(2, nameof(BitCard.Element), element);
                builder.AddAttribute(3, "role", "option");
                builder.CloseComponent();
            });
        });

        component.Render();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys", calledTimes: 1);

        element = "article";
        component.Render();

        Assert.AreEqual("ARTICLE", component.Find(".bit-crd").TagName);

        var invocations = Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys", calledTimes: 2);

        Assert.AreEqual(component.FindComponent<BitCard>().Instance.RootElement.Id, ((ElementReference)invocations[1].Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitCardRootControlShouldRegisterTheButtonKeysAgainAfterItsTagChangedWhileNotAControl()
    {
        // The root is replaced on each change of tag, including the one made while its root was not a control, so
        // coming back to the first tag is a new element that needs the keys again.
        var element = "div";
        var role = "option";

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, []);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
                builder.AddAttribute(2, nameof(BitCard.Element), element);
                if (role is not null)
                {
                    builder.AddAttribute(3, "role", role);
                }
                builder.CloseComponent();
            });
        });

        component.Render();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys", calledTimes: 1);

        element = "article";
        role = null;
        component.Render();

        Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys", calledTimes: 1);

        element = "div";
        role = "option";
        component.Render();

        Assert.AreEqual("DIV", component.Find(".bit-crd").TagName);

        var invocations = Context.JSInterop.VerifyInvoke("BitBlazorUI.Utils.registerButtonKeys", calledTimes: 2);

        Assert.AreEqual(component.FindComponent<BitCard>().Instance.RootElement.Id, ((ElementReference)invocations[1].Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitCardDisabledElementShouldDropThePagesOwnOnclick()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "section");
            builder.AddAttribute(2, nameof(BitCard.Disabled), true);
            builder.AddAttribute(3, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(4, "tabindex", "0");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("SECTION", card.TagName);
        Assert.IsTrue(card.ClassList.Contains("bit-dis"));
        Assert.IsNull(card.GetAttribute("tabindex"));
        Assert.IsFalse(card.HasAttribute("blazor:onclick"));
    }

    [TestMethod]
    public void BitCardDisabledFieldsetElementShouldBeNativelyDisabled()
    {
        // A fieldset is the one tag the card can be that HTML defines a disabled attribute on, which also disables
        // every form control inside it.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, "fieldset");
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.ChildContent, "<input class=\"inner\" />");
        });

        var card = component.Find(".bit-crd");

        Assert.AreEqual("FIELDSET", card.TagName);
        Assert.IsTrue(card.HasAttribute("disabled"));
        Assert.AreEqual("true", card.GetAttribute("aria-disabled"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        card = component.Find(".bit-crd");

        Assert.IsFalse(card.HasAttribute("disabled"));
        Assert.IsNull(card.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitCardDisabledFieldsetElementShouldWinOverTheSplattedAriaDisabled()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "fieldset");
            builder.AddAttribute(2, nameof(BitCard.Disabled), true);
            builder.AddAttribute(3, "aria-disabled", "false");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.HasAttribute("disabled"));
        Assert.AreEqual("true", card.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitCardEnabledFieldsetElementShouldKeepThePagesOwnDisabledState()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "fieldset");
            builder.AddAttribute(2, "disabled", true);
            builder.AddAttribute(3, "aria-disabled", "true");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.HasAttribute("disabled"));
        Assert.AreEqual("true", card.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    [DataRow("div")]
    [DataRow("section")]
    [DataRow("button")]
    public void BitCardDisabledElementThatIsNotAFieldsetShouldNotWriteDisabled(string element)
    {
        // A button root is not supported and falls back to a div; no other tag the card can be has a disabled attribute.
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Element, element);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsFalse(component.Find(".bit-crd").HasAttribute("disabled"));
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("   ")]
    public void BitCardBlankSplattedAriaLabelledByShouldFallBackToTheTitle(string labelledBy)
    {
        var section = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Element), "section");
            builder.AddAttribute(2, nameof(BitCard.Title), "Title");
            builder.AddAttribute(3, "aria-labelledby", labelledBy);
        });

        Assert.AreEqual(section.Find(".bit-crd-ttl").Id, section.Find(".bit-crd").GetAttribute("aria-labelledby"));

        var linked = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, nameof(BitCard.Href), "https://bitplatform.dev");
            builder.AddAttribute(2, nameof(BitCard.Title), "Title");
            builder.AddAttribute(3, "aria-labelledby", labelledBy);
        });

        Assert.AreEqual(linked.Find(".bit-crd-ttl").Id, linked.Find(".bit-crd-lnk").GetAttribute("aria-labelledby"));
        Assert.IsNull(linked.Find(".bit-crd").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitCardBlankSplattedAriaLabelledByShouldNotNameAPlainCard()
    {
        var component = RenderSplattedCard(builder => builder.AddAttribute(1, "aria-labelledby", " "));

        var card = component.Find(".bit-crd");

        Assert.IsNull(card.GetAttribute("aria-labelledby"));
        Assert.IsNull(card.GetAttribute("role"));
    }

    #endregion

    #region Classes & Styles

    [TestMethod]
    public void BitCardClassAndStyleShouldLandOnTheRoot()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "color: red");
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("custom-class"));
        Assert.IsTrue(card.GetAttribute("style")!.Contains("color: red"));
    }

    [TestMethod]
    public void BitCardClassesShouldReachEveryPart()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Subtitle, "Subtitle");
            parameters.Add(p => p.IconName, "Album");
            parameters.Add(p => p.Actions, (RenderFragment)(builder => builder.AddContent(0, "actions")));
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder => builder.AddContent(0, "star")));
            parameters.Add(p => p.Footer, (RenderFragment)(builder => builder.AddContent(0, "footer")));
            parameters.AddChildContent("<span>body</span>");
            parameters.Add(p => p.Classes, new BitCardClassStyles
            {
                Root = "c-root",
                Link = "c-link",
                FloatingActions = "c-floating",
                Cover = "c-cover",
                Image = "c-image",
                Main = "c-main",
                Header = "c-header",
                Icon = "c-icon",
                HeaderText = "c-headertext",
                Title = "c-title",
                Subtitle = "c-subtitle",
                Actions = "c-actions",
                Body = "c-body",
                Footer = "c-footer"
            });
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("c-root"));
        Assert.IsTrue(component.Find(".bit-crd-lnk").ClassList.Contains("c-link"));
        Assert.IsTrue(component.Find(".bit-crd-fac").ClassList.Contains("c-floating"));
        Assert.IsTrue(component.Find(".bit-crd-cvr").ClassList.Contains("c-cover"));
        Assert.IsTrue(component.Find(".bit-crd-img").ClassList.Contains("c-image"));
        Assert.IsTrue(component.Find(".bit-crd-mai").ClassList.Contains("c-main"));
        Assert.IsTrue(component.Find(".bit-crd-hdr").ClassList.Contains("c-header"));
        Assert.IsTrue(component.Find(".bit-crd-hic").ClassList.Contains("c-icon"));
        Assert.IsTrue(component.Find(".bit-crd-htx").ClassList.Contains("c-headertext"));
        Assert.IsTrue(component.Find(".bit-crd-ttl").ClassList.Contains("c-title"));
        Assert.IsTrue(component.Find(".bit-crd-sub").ClassList.Contains("c-subtitle"));
        Assert.IsTrue(component.Find(".bit-crd-act").ClassList.Contains("c-actions"));
        Assert.IsTrue(component.Find(".bit-crd-bdy").ClassList.Contains("c-body"));
        Assert.IsTrue(component.Find(".bit-crd-ftr").ClassList.Contains("c-footer"));
    }

    [TestMethod]
    public void BitCardStylesShouldReachEveryPart()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.ImageUrl, "/images/a.png");
            parameters.Add(p => p.Title, "Title");
            parameters.Add(p => p.Subtitle, "Subtitle");
            parameters.Add(p => p.IconName, "Album");
            parameters.Add(p => p.Actions, (RenderFragment)(builder => builder.AddContent(0, "actions")));
            parameters.Add(p => p.FloatingActions, (RenderFragment)(builder => builder.AddContent(0, "star")));
            parameters.Add(p => p.Footer, (RenderFragment)(builder => builder.AddContent(0, "footer")));
            parameters.AddChildContent("<span>body</span>");
            parameters.Add(p => p.Styles, new BitCardClassStyles
            {
                Root = "color:red",
                Link = "color:navy",
                FloatingActions = "color:crimson",
                Cover = "color:orange",
                Image = "color:yellow",
                Main = "color:green",
                Header = "color:blue",
                Icon = "color:indigo",
                HeaderText = "color:violet",
                Title = "color:black",
                Subtitle = "color:white",
                Actions = "color:teal",
                Body = "color:gray",
                Footer = "color:brown"
            });
        });

        Assert.IsTrue(component.Find(".bit-crd").GetAttribute("style")!.Contains("color:red"));
        Assert.AreEqual("color:navy", component.Find(".bit-crd-lnk").GetAttribute("style"));
        Assert.AreEqual("color:crimson", component.Find(".bit-crd-fac").GetAttribute("style"));
        Assert.AreEqual("color:orange", component.Find(".bit-crd-cvr").GetAttribute("style"));
        Assert.AreEqual("color:yellow", component.Find(".bit-crd-img").GetAttribute("style"));
        Assert.AreEqual("color:green", component.Find(".bit-crd-mai").GetAttribute("style"));
        Assert.AreEqual("color:blue", component.Find(".bit-crd-hdr").GetAttribute("style"));
        Assert.AreEqual("color:indigo", component.Find(".bit-crd-hic").GetAttribute("style"));
        Assert.AreEqual("color:violet", component.Find(".bit-crd-htx").GetAttribute("style"));
        Assert.AreEqual("color:black", component.Find(".bit-crd-ttl").GetAttribute("style"));
        Assert.AreEqual("color:white", component.Find(".bit-crd-sub").GetAttribute("style"));
        Assert.AreEqual("color:teal", component.Find(".bit-crd-act").GetAttribute("style"));
        Assert.AreEqual("color:gray", component.Find(".bit-crd-bdy").GetAttribute("style"));
        Assert.AreEqual("color:brown", component.Find(".bit-crd-ftr").GetAttribute("style"));
    }

    [TestMethod]
    public void BitCardSkeletonClassesAndStylesShouldReachThePlaceholder()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Classes, new BitCardClassStyles { Skeleton = "c-skeleton", SkeletonBar = "c-bar" });
            parameters.Add(p => p.Styles, new BitCardClassStyles { Skeleton = "color:red", SkeletonBar = "color:blue" });
        });

        var skeleton = component.Find(".bit-crd-skl");
        Assert.IsTrue(skeleton.ClassList.Contains("c-skeleton"));
        Assert.AreEqual("color:red", skeleton.GetAttribute("style"));

        var bars = component.FindAll(".bit-crd-skb");
        Assert.AreEqual(3, bars.Count);
        foreach (var bar in bars)
        {
            Assert.IsTrue(bar.ClassList.Contains("c-bar"));
            Assert.AreEqual("color:blue", bar.GetAttribute("style"));
        }
    }

    [TestMethod]
    public void BitCardSelectedClassAndStyleShouldOnlyApplyWhileSelected()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Selected, true);
            parameters.Add(p => p.Classes, new BitCardClassStyles { Selected = "c-selected" });
            parameters.Add(p => p.Styles, new BitCardClassStyles { Selected = "color:hotpink" });
        });

        var card = component.Find(".bit-crd");
        Assert.IsTrue(card.ClassList.Contains("c-selected"));
        Assert.IsTrue(card.GetAttribute("style")!.Contains("color:hotpink"));

        component.Render(parameters => parameters.Add(p => p.Selected, false));

        card = component.Find(".bit-crd");
        Assert.IsFalse(card.ClassList.Contains("c-selected"));
        Assert.IsFalse((card.GetAttribute("style") ?? string.Empty).Contains("color:hotpink"));
    }

    #endregion

    #region BitParams

    [TestMethod]
    public void BitCardParamsShouldHaveCorrectParamName()
    {
        var paramName = BitCardParams.ParamName;
        var expectedName = $"{nameof(BitParams)}.{nameof(BitCard)}";

        Assert.AreEqual(expectedName, paramName);
    }

    [TestMethod]
    public void BitCardParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitCardParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitCardParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitCardShouldApplyCascadingParametersFromBitParams()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams
            {
                Accent = BitColor.Warning,
                Color = BitColor.Success,
                Variant = BitVariant.Outline,
                Size = BitSize.Large,
                Elevation = 6,
                Square = true,
                NoPadding = true,
                Hoverable = true,
                Horizontal = true,
                Divider = true,
                Background = BitColorKind.Tertiary,
                Border = BitColorKind.Primary,
                Width = "20rem",
                MaxWidth = "30rem"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.CloseComponent();
            });
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-acc-wrn"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-suc"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-vot"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-lg"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-e6"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-sqr"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-npd"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-hov"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-hrz"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-dvd"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-btg"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-bpr"));

        var style = card.GetAttribute("style")!;
        Assert.IsTrue(style.Contains("width:20rem"));
        Assert.IsTrue(style.Contains("max-width:30rem"));
    }

    [TestMethod]
    public void BitCardDirectParametersShouldOverrideCascadingParameters()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                Elevation = 6
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.Color), BitColor.Error);
                builder.AddAttribute(2, nameof(BitCard.Size), BitSize.Small);
                builder.CloseComponent();
            });
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-err"));
        Assert.IsTrue(card.ClassList.Contains("bit-crd-sm"));

        // The elevation was not set directly, so the cascaded one still applies.
        Assert.IsTrue(card.ClassList.Contains("bit-crd-e6"));
    }

    [TestMethod]
    public void BitCardCascadedCoverParametersShouldReachTheCover()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams
            {
                CoverOverlay = true,
                ImageLoading = BitImageLoading.Lazy
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.ImageUrl), "/images/a.png");
                builder.CloseComponent();
            });
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-ovl"));
        Assert.AreEqual("lazy", component.Find(".bit-crd-img").GetAttribute("loading"));
    }

    [TestMethod]
    public void BitCardCascadedCoverRatioShouldReachTheCardAsAClassAndAProperty()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams { CoverRatio = "4 / 3" }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.ImageUrl), "/images/a.png");
                builder.CloseComponent();
            });
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-cra"));
        Assert.IsTrue(card.GetAttribute("style")!.Contains("--bit-crd-cvr-ratio:4 / 3"));
    }

    [TestMethod]
    public void BitCardCascadedReversedAndImagePositionShouldReachTheCard()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams { Reversed = true, ImagePosition = "top" }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.ImageUrl), "/img.png");
                builder.CloseComponent();
            });
        });

        var card = component.Find(".bit-crd");

        Assert.IsTrue(card.ClassList.Contains("bit-crd-rev"));
        Assert.IsTrue(card.GetAttribute("style")!.Contains("--bit-crd-img-position:top"));
    }

    [TestMethod]
    public void BitCardCascadedDownloadShouldReachTheStretchedLink()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams { Download = "report.pdf" }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.Href), "/report.pdf");
                builder.CloseComponent();
            });
        });

        Assert.AreEqual("report.pdf", component.Find(".bit-crd-lnk").GetAttribute("download"));
    }

    [TestMethod]
    public void BitCardCascadedScrollableBodyShouldReachTheCard()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams { ScrollableBody = true }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.CloseComponent();
            });
        });

        Assert.IsTrue(component.Find(".bit-crd").ClassList.Contains("bit-crd-scb"));
    }

    [TestMethod]
    public void BitCardCascadedLoadingShouldStandInForTheBodyOfEveryCard()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams
            {
                Loading = true,
                LoadingTemplate = builder => builder.AddMarkupContent(0, "<span class=\"cascaded-placeholder\"></span>")
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.ChildContent), (RenderFragment)(b => b.AddContent(0, "Loaded")));
                builder.CloseComponent();

                builder.OpenComponent<BitCard>(2);
                builder.AddAttribute(3, nameof(BitCard.Loading), false);
                builder.AddAttribute(4, nameof(BitCard.ChildContent), (RenderFragment)(b => b.AddContent(0, "Own")));
                builder.CloseComponent();
            });
        });

        var cards = component.FindAll(".bit-crd");

        Assert.IsTrue(cards[0].ClassList.Contains("bit-crd-ldg"));
        Assert.IsTrue(cards[0].ClassList.Contains("bit-crd-sct"));
        Assert.AreEqual("true", cards[0].GetAttribute("aria-busy"));
        Assert.AreEqual(1, cards[0].QuerySelectorAll(".cascaded-placeholder").Length);
        Assert.IsFalse(cards[0].TextContent.Contains("Loaded"));

        // A card that set Loading itself keeps it, whatever the cascade says.
        Assert.IsFalse(cards[1].ClassList.Contains("bit-crd-ldg"));
        Assert.IsNull(cards[1].GetAttribute("aria-busy"));
        Assert.AreEqual("Own", cards[1].TextContent);
    }

    [TestMethod]
    public void BitCardCascadedTargetShouldStillProduceTheDefaultRel()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitCardParams { Target = "_blank" }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitCard>(0);
                builder.AddAttribute(1, nameof(BitCard.Href), "https://bitplatform.dev");
                builder.CloseComponent();
            });
        });

        var link = component.Find(".bit-crd-lnk");

        Assert.AreEqual("_blank", link.GetAttribute("target"));
        Assert.AreEqual("noopener", link.GetAttribute("rel"));
    }

    #endregion

    [TestMethod]
    public void BitCardShouldKeepTheSplattedStatesItDoesNotReportItself()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitCard>(0);
            builder.AddAttribute(1, "role", "button");
            builder.AddAttribute(2, "aria-pressed", "true");
            builder.AddAttribute(3, "aria-busy", "true");
            builder.AddAttribute(4, "aria-disabled", "true");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-crd");

        Assert.AreEqual("true", root.GetAttribute("aria-pressed"));
        Assert.AreEqual("true", root.GetAttribute("aria-busy"));
        Assert.AreEqual("true", root.GetAttribute("aria-disabled"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCardStopPropagationShouldStopTheClickOfTheRoot(bool stopPropagation)
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.StopPropagation, stopPropagation);
            parameters.Add(p => p.OnClick, () => { });
        });

        // The modifier is rendered on the root, where the click of the card - and of the button stretched over it,
        // which bubbles up to the root - is handled.
        Assert.AreEqual(stopPropagation, component.Find(".bit-crd").HasAttribute("blazor:onclick:stoppropagation"));
    }

    [TestMethod]
    public async Task BitCardFocusAsyncShouldFocusTheStretchedControl()
    {
        var component = RenderComponent<BitCard>(parameters =>
        {
            parameters.Add(p => p.Href, "https://bitplatform.dev");
            parameters.Add(p => p.Title, "Title");
        });

        await component.InvokeAsync(() => component.Instance.FocusAsync());

        // The link is what a reader lands on, so it is what takes the focus: one call, and nothing thrown.
        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitCardFocusAsyncShouldFocusTheRootOfACardThatIsItsOwnControl()
    {
        var component = RenderSplattedCard(builder =>
        {
            builder.AddAttribute(1, "role", "option");
            builder.AddAttribute(2, nameof(BitCard.OnClick), EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
        });

        var card = component.FindComponent<BitCard>();

        await card.InvokeAsync(() => card.Instance.FocusAsync());

        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }
}
