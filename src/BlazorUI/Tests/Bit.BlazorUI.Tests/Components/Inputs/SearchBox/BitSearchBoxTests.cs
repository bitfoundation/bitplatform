using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Inputs.SearchBox;

[TestClass]
public class BitSearchBoxTests : BunitTestContext
{
    private static readonly IReadOnlyList<string> Fruits =
    [
        "Apple", "Red Apple", "Blue Apple", "Green Apple", "Banana", "Orange", "Grape"
    ];

    private void SetupGetPropertyResult(string? result)
    {
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult(result!);
    }

    /// <summary>
    /// Answers whether the input element took the inline completion, which it only refuses when it no longer
    /// holds the term the completion was worked out for.
    /// </summary>
    private void SetupFillAndSelectResult(bool filled)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.SearchBox.fillAndSelect", _ => true).SetResult(filled);
    }

    /// <summary>
    /// Focuses the input and waits for the suggest callout to actually open, because the component
    /// deliberately delays the opening to let Blazor render the items first.
    /// </summary>
    private static void OpenTheCallout(IRenderedComponent<BitSearchBox> component)
    {
        component.Find(".bit-srb-inp").FocusIn();

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");
    }

    /// <summary>
    /// Waits for the callout to be dismissed. The closing goes through an awaited JS interop call
    /// before the re-render, so the new markup is not necessarily there when the dispatch returns.
    /// </summary>
    private static void WaitForClosedCallout(IRenderedComponent<BitSearchBox> component)
    {
        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "false");
    }

    /// <summary>
    /// Waits for the virtual focus to land on the given suggest item. Moving the highlight scrolls the
    /// item into view through JS interop before the re-render, hence the wait.
    /// </summary>
    private static void WaitForSelectedItem(IRenderedComponent<BitSearchBox> component, int index)
    {
        component.WaitForState(() => component.FindAll(".bit-srb-itm")[index].GetAttribute("aria-selected") == "true");

        Assert.AreEqual(1, component.FindAll(".bit-srb-sel").Count);
    }

    /// <summary>
    /// Types into the input of a focused search box, which is what the component needs to consider the
    /// suggest list visible and therefore worth opening and announcing.
    /// </summary>
    private static void FocusAndType(IRenderedComponent<BitSearchBox> component, string text)
    {
        component.Find(".bit-srb-inp").FocusIn();
        component.Find(".bit-srb-inp").Input(text);
    }

    /// <summary>
    /// Reads the text of the live region without the zero width space the component alternates to
    /// force screen readers to re-announce an otherwise identical message.
    /// </summary>
    private static string GetAnnouncement(IRenderedComponent<BitSearchBox> component)
    {
        return component.Find(".bit-srb-lvr").TextContent.Replace("\u200B", string.Empty).Trim();
    }



    [TestMethod,
        DataRow("Search"),
        DataRow("Filter")]
    public void SearchBoxPlaceholderMeetEnteredValue(string componentPlaceholder)
    {
        var component = RenderComponent<BitSearchBox>(parameter => parameter.Add(p => p.Placeholder, componentPlaceholder));

        var input = component.Find(".bit-srb-inp");
        var inputPlaceholder = input.GetAttribute("placeholder");

        Assert.AreEqual(componentPlaceholder, inputPlaceholder);
    }

    [TestMethod,
        DataRow("Search"),
        DataRow("Closed Issue"),
        DataRow("fake value")]
    public void SearchBoxDefaultValueMeetEnteredValue(string value)
    {
        var component = RenderComponent<BitSearchBox>(parameter => parameter.Add(p => p.Value, value));

        var input = component.Find(".bit-srb-inp");
        var inputValue = input.GetAttribute("value");

        Assert.AreEqual(value, inputValue);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void SearchBoxNoAnimationShouldHaveClassName(bool disableAnimation)
    {
        var component = RenderComponent<BitSearchBox>(parameter => parameter.Add(p => p.DisableAnimation, disableAnimation));

        var searchBox = component.Find(".bit-srb");

        Assert.AreEqual(disableAnimation, searchBox.ClassList.Contains("bit-srb-nan"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void SearchBoxUnderlinedShouldHaveClassName(bool isUnderlined)
    {
        var component = RenderComponent<BitSearchBox>(parameter => parameter.Add(p => p.Underlined, isUnderlined));

        var searchBox = component.Find(".bit-srb");

        Assert.AreEqual(isUnderlined, searchBox.ClassList.Contains("bit-srb-und"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void SearchBoxNoBorderShouldHaveClassName(bool noBorder)
    {
        var component = RenderComponent<BitSearchBox>(parameter => parameter.Add(p => p.NoBorder, noBorder));

        Assert.AreEqual(noBorder, component.Find(".bit-srb").ClassList.Contains("bit-srb-nbr"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void SearchBoxFullWidthShouldHaveClassName(bool fullWidth)
    {
        var component = RenderComponent<BitSearchBox>(parameter => parameter.Add(p => p.FullWidth, fullWidth));

        Assert.AreEqual(fullWidth, component.Find(".bit-srb").ClassList.Contains("bit-srb-flw"));
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-srb-sm"),
        DataRow(BitSize.Medium, "bit-srb-md"),
        DataRow(BitSize.Large, "bit-srb-lg"),
        DataRow(null, null)]
    public void BitSearchBoxSizeShouldHaveCorrectClassName(BitSize? size, string? expectedClass)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Size, size));

        var searchBox = component.Find(".bit-srb");

        if (expectedClass is null)
        {
            Assert.IsFalse(searchBox.ClassList.Contains("bit-srb-sm"));
            Assert.IsFalse(searchBox.ClassList.Contains("bit-srb-md"));
            Assert.IsFalse(searchBox.ClassList.Contains("bit-srb-lg"));
        }
        else
        {
            Assert.IsTrue(searchBox.ClassList.Contains(expectedClass));
        }
    }

    [TestMethod,
        DataRow(BitColorKind.Primary, "bit-srb-bpr"),
        DataRow(BitColorKind.Secondary, "bit-srb-bse"),
        DataRow(BitColorKind.Tertiary, "bit-srb-btr"),
        DataRow(BitColorKind.Transparent, "bit-srb-btn")]
    public void BitSearchBoxBackgroundShouldHaveCorrectClassName(BitColorKind background, string expectedClass)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Background, background));

        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains(expectedClass));
    }

    [TestMethod,
        DataRow("Detailed label")]
    public void BitSearchBoxAriaLabelTest(string ariaLabel)
    {
        var com = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.AriaLabel, ariaLabel));

        var bitSearchBox = com.Find(".bit-srb-inp");

        Assert.AreEqual(ariaLabel, bitSearchBox.GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSearchBoxLabelShouldBeConnectedToTheInput()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Label, "Search products"));

        var label = component.Find("label.bit-srb-lbl");
        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual("Search products", label.TextContent.Trim());
        Assert.AreEqual(input.GetAttribute("id"), label.GetAttribute("for"));
        Assert.AreEqual(label.GetAttribute("id"), input.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitSearchBoxLabelTemplateShouldRender()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, "<span id='custom-label'>custom</span>");
        });

        Assert.IsNotNull(component.Find("#custom-label"));
        Assert.IsNotNull(component.Find(".bit-srb-inp").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitSearchBoxWithoutLabelShouldNotRenderLabelledBy()
    {
        var component = RenderComponent<BitSearchBox>();

        Assert.AreEqual(0, component.FindAll("label.bit-srb-lbl").Count);
        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-labelledby"));
    }

    [TestMethod,
        DataRow("hello bit"),
        DataRow("hello world")
    ]
    public void BitSearchBoxShouldTakeDefaultValueWhenValueIsNotBound(string defaultValue)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual(defaultValue, input.GetAttribute("value"));
    }

    [TestMethod,
        DataRow("hello world", "hello bit"),
        DataRow("hello world", null)
    ]
    public void BitSearchBoxShouldIgnoreDefaultValueWhenValueIsBound(string value, string? defaultValue)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        var input = component.Find(".bit-srb-inp");

        // When Value is bound (controlled mode), DefaultValue is ignored.
        Assert.AreEqual(value, input.GetAttribute("value"));
    }

    [TestMethod,
        DataRow("hello world", true),
        DataRow("hello world", false)
    ]
    public void BitSearchBoxedMustShowSearchIconEvenHasValueWhenShowIconTrue(string value, bool fixedIcon)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.FixedIcon, fixedIcon);
        });

        var bitSearchBox = component.Find(".bit-srb");

        Assert.AreEqual(fixedIcon, bitSearchBox.ClassList.Contains("bit-srb-fic"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitSearchBoxHideIconShouldRemoveTheIcon(bool hideIcon)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.HideIcon, hideIcon));

        Assert.AreEqual(hideIcon ? 0 : 1, component.FindAll(".bit-srb-iwp").Count);
        Assert.AreEqual(hideIcon, component.Find(".bit-srb").ClassList.Contains("bit-srb-hic"));
    }

    [TestMethod]
    public void BitSearchBoxCustomIconNameShouldRender()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.IconName, "Filter"));

        Assert.IsTrue(component.Find(".bit-srb-iwp i").ClassList.Contains("bit-icon--Filter"));
    }

    [TestMethod,
        DataRow(null),
        DataRow("off"),
        DataRow("email")
    ]
    public void BitSearchBoxAutoCompleteTest(string autoComplete)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.AutoComplete, autoComplete);
            parameters.Add(p => p.Disabled, false);
        });

        var input = component.Find(".bit-srb-inp");

        if (autoComplete.HasValue())
        {
            Assert.IsTrue(input.HasAttribute("autocomplete"));
            Assert.AreEqual(autoComplete, input.GetAttribute("autocomplete"));
        }
        else
        {
            Assert.IsFalse(input.HasAttribute("autocomplete"));
        }
    }

    [TestMethod]
    public void BitSearchBoxShouldTurnOffTheNativeAutoCompleteWhenItHasSuggestItems()
    {
        // the native autofill dropdown of the browser would otherwise cover the suggest callout.
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));

        Assert.AreEqual("off", component.Find(".bit-srb-inp").GetAttribute("autocomplete"));
    }

    [TestMethod]
    public void BitSearchBoxMaxLengthShouldRenderTheHtmlAttribute()
    {
        var withMaxLength = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.MaxLength, 10));
        Assert.AreEqual("10", withMaxLength.Find(".bit-srb-inp").GetAttribute("maxlength"));

        var withoutMaxLength = RenderComponent<BitSearchBox>();
        Assert.IsFalse(withoutMaxLength.Find(".bit-srb-inp").HasAttribute("maxlength"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    // The asterisk of a required label is a ::after pseudo-element driven by the bit-srb-req class,
    // so the class on the root is as far as this can assert; the marker itself is not in the DOM.
    public void BitSearchBoxRequiredShouldRenderTheHtmlAttributeAndTheRootClass(bool required)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Required, required);
            parameters.Add(p => p.Label, "Search");
        });

        Assert.AreEqual(required, component.Find(".bit-srb-inp").HasAttribute("required"));
        Assert.AreEqual(required, component.Find(".bit-srb").ClassList.Contains("bit-srb-req"));
    }

    [TestMethod]
    public void BitSearchBoxTrimShouldTrimTheBoundValue()
    {
        string? value = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-srb-inp").Input("  bit  ");

        Assert.AreEqual("bit", value);
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void BitSearchBoxTrimShouldShowTheTrimmedValueOnceTheChangeCommitsIt(bool immediate)
    {
        string? value = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.Immediate, immediate);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        var input = component.Find(".bit-srb-inp");

        input.Input("  bit  ");

        // While typing, the input keeps the text typed, whitespace included.
        Assert.AreEqual("  bit  ", component.Find(".bit-srb-inp").GetAttribute("value"));

        component.Find(".bit-srb-inp").Change("  bit  ");

        Assert.AreEqual("bit", value);
        Assert.AreEqual("bit", component.Find(".bit-srb-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitSearchBoxWithoutTrimShouldKeepTheWhiteSpaces()
    {
        string? value = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-srb-inp").Input("  bit  ");

        Assert.AreEqual("  bit  ", value);
    }

    [TestMethod]
    public void BitSearchBoxPrefixAndSuffixShouldRender()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Prefix, "https://");
            parameters.Add(p => p.Suffix, ".com");
        });

        Assert.AreEqual("https://", component.Find(".bit-srb-pre").TextContent.Trim());
        Assert.AreEqual(".com", component.Find(".bit-srb-suf").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxPrefixAndSuffixTemplatesShouldReplaceTheTextVariants()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Prefix, "https://");
            parameters.Add(p => p.Suffix, ".com");
            parameters.Add(p => p.PrefixTemplate, "<span id='pre-tpl'>pre</span>");
            parameters.Add(p => p.SuffixTemplate, "<span id='suf-tpl'>suf</span>");
        });

        Assert.IsNotNull(component.Find("#pre-tpl"));
        Assert.IsNotNull(component.Find("#suf-tpl"));
        Assert.AreEqual(0, component.FindAll(".bit-srb-pre").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-suf").Count);
    }

    [TestMethod,
        DataRow(null, "search"),
        DataRow(BitEnterKeyHint.Go, "go"),
        DataRow(BitEnterKeyHint.Done, "done"),
        DataRow(BitEnterKeyHint.Enter, "enter"),
        DataRow(BitEnterKeyHint.Next, "next"),
        DataRow(BitEnterKeyHint.Previous, "previous"),
        DataRow(BitEnterKeyHint.Send, "send"),
        DataRow(BitEnterKeyHint.Search, "search")]
    public void BitSearchBoxEnterKeyHintShouldRenderTheHtmlAttribute(BitEnterKeyHint? enterKeyHint, string expected)
    {
        // it defaults to search because pressing enter in a search box always runs a search.
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.EnterKeyHint, enterKeyHint));

        Assert.AreEqual(expected, component.Find(".bit-srb-inp").GetAttribute("enterkeyhint"));
    }

    [TestMethod,
        DataRow(null, null),
        DataRow(true, "true"),
        DataRow(false, "false")]
    public void BitSearchBoxSpellCheckShouldRenderTheHtmlAttribute(bool? spellCheck, string? expected)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SpellCheck, spellCheck));

        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual(expected is not null, input.HasAttribute("spellcheck"));
        Assert.AreEqual(expected, input.GetAttribute("spellcheck"));
    }

    [TestMethod,
        DataRow(BitInputMode.Search, "search"),
        DataRow(BitInputMode.Numeric, "numeric"),
        DataRow(null, null)]
    public void BitSearchBoxInputModeShouldRenderTheHtmlAttribute(BitInputMode? inputMode, string? expected)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.InputMode, inputMode));

        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual(expected is not null, input.HasAttribute("inputmode"));
        Assert.AreEqual(expected, input.GetAttribute("inputmode"));
    }

    [TestMethod,
        DataRow(BitColor.Primary, "bit-srb-pri"),
        DataRow(BitColor.Secondary, "bit-srb-sec"),
        DataRow(BitColor.Error, "bit-srb-err"),
        DataRow(BitColor.Success, "bit-srb-suc")]
    public void BitSearchBoxColorShouldHaveCorrectClassName(BitColor color, string expectedClass)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Color, color));

        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitSearchBoxShouldPublishNoColorBackgroundOrSizeWhileTheyAreUnset()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));

        // An unset Color, Background or Size publishes nothing - on the root, nor on the callout that is given the
        // same classes - so the public --bit-SearchBox-* variables restyle the default while an explicit value, which
        // does publish its class, wins over them.
        var published = new[]
        {
            "bit-srb-pri", "bit-srb-sec", "bit-srb-ter", "bit-srb-inf", "bit-srb-suc", "bit-srb-wrn", "bit-srb-swr", "bit-srb-err",
            "bit-srb-pbg", "bit-srb-sbg", "bit-srb-tbg", "bit-srb-pfg", "bit-srb-sfg", "bit-srb-tfg", "bit-srb-pbr", "bit-srb-sbr", "bit-srb-tbr",
            "bit-srb-bpr", "bit-srb-bse", "bit-srb-btr", "bit-srb-btn",
            "bit-srb-sm", "bit-srb-md", "bit-srb-lg",
        };

        foreach (var element in new[] { component.Find(".bit-srb"), component.Find(".bit-srb-cal") })
        {
            foreach (var cssClass in published)
            {
                Assert.IsFalse(element.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
            }
        }
    }

    [TestMethod]
    public void BitSearchBoxStylesAndClassesShouldReachTheInternalParts()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Label, "Search");
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.Classes, new BitSearchBoxClassStyles
            {
                Root = "root-cls",
                Label = "label-cls",
                Input = "input-cls",
                ClearButton = "clear-cls",
                SearchButton = "search-cls",
                InputContainer = "container-cls"
            });
            parameters.Add(p => p.Styles, new BitSearchBoxClassStyles
            {
                Root = "z-index: 1;",
                Input = "color: red;"
            });
        });

        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("root-cls"));
        Assert.IsTrue(component.Find("label.bit-srb-lbl").ClassList.Contains("label-cls"));
        Assert.IsTrue(component.Find(".bit-srb-cnt").ClassList.Contains("container-cls"));
        Assert.IsTrue(component.Find(".bit-srb-inp").ClassList.Contains("input-cls"));
        Assert.IsTrue(component.Find(".bit-srb-cbt").ClassList.Contains("clear-cls"));
        Assert.IsTrue(component.Find(".bit-srb-sbn").ClassList.Contains("search-cls"));

        StringAssert.Contains(component.Find(".bit-srb").GetAttribute("style"), "z-index: 1;");
        StringAssert.Contains(component.Find(".bit-srb-inp").GetAttribute("style"), "color: red;");
    }



    #region clear button

    [TestMethod]
    public void BitSearchBoxClearButtonShouldOnlyRenderWhenThereIsAValue()
    {
        var empty = RenderComponent<BitSearchBox>();
        Assert.AreEqual(0, empty.FindAll(".bit-srb-cbt").Count);

        var filled = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Value, "bit"));
        Assert.AreEqual(1, filled.FindAll(".bit-srb-cbt").Count);
    }

    [TestMethod]
    public void BitSearchBoxClearButtonShouldFollowTheTypedTextWithoutImmediate()
    {
        // without Immediate the model is only updated on change, but the field visibly holds text
        // from the very first keystroke, so the clear button (and the icon collapsing state) must follow it.
        var component = RenderComponent<BitSearchBox>();

        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt").Count);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-hvl"));

        component.Find(".bit-srb-inp").Input("bit");

        Assert.AreEqual(1, component.FindAll(".bit-srb-cbt").Count);
        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("bit-srb-hvl"));

        component.Find(".bit-srb-inp").Input(string.Empty);

        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt").Count);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-hvl"));
    }

    [TestMethod]
    public void BitSearchBoxRendersTheTypedTextWhileAThrottleHoldsItBack()
    {
        // The first keystroke a throttle lets through commits at once, and the render of that commit reaches the element
        // a round trip behind the typing on a server circuit: carrying the older value, it would write the text of that
        // keystroke back over the keys typed since, and the next key would go onto the shorter text.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ThrottleTime, 10_000);
        });

        component.Find(".bit-srb-inp").Input("a");
        component.WaitForAssertion(() => Assert.AreEqual("a", component.Instance.Value));

        component.Find(".bit-srb-inp").Input("ab");
        component.Find(".bit-srb-inp").Input("abc");
        component.Render();

        Assert.AreEqual("a", component.Instance.Value);
        Assert.AreEqual("abc", component.Find(".bit-srb-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitSearchBoxRendersTheTypedTextUntilTheValueHoldsIt()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "a");
            parameters.Add(p => p.ValueChanged, (string? _) => { });
        });

        component.Find(".bit-srb-inp").Input("abc");
        component.Render();

        Assert.AreEqual("a", component.Instance.Value);
        Assert.AreEqual("abc", component.Find(".bit-srb-inp").GetAttribute("value"));

        component.Find(".bit-srb-inp").Change("abc");

        Assert.AreEqual("abc", component.Instance.Value);
        Assert.AreEqual("abc", component.Find(".bit-srb-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitSearchBoxShowsAValueThePageSetsOverTheTypedText()
    {
        // The page emptying the field after a search, say: what it set is what the field shows, whatever was typed.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "a");
            parameters.Add(p => p.ValueChanged, (string? _) => { });
        });

        component.Find(".bit-srb-inp").Input("abc");
        component.Render(parameters => parameters.Add(p => p.Value, "zzz"));

        Assert.AreEqual("zzz", component.Find(".bit-srb-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitSearchBoxClearButtonShouldDisappearAfterClearingTheUncommittedText()
    {
        var component = RenderComponent<BitSearchBox>();

        component.Find(".bit-srb-inp").Input("bit");
        Assert.AreEqual(1, component.FindAll(".bit-srb-cbt").Count);

        component.Find(".bit-srb-cbt").Click();

        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt").Count);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-hvl"));
    }

    [TestMethod]
    public void BitSearchBoxReadOnlyShouldNotTrackTheTypedText()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.ReadOnly, true));

        component.Find(".bit-srb-inp").Input("bit");

        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt").Count);
    }

    [TestMethod]
    public void BitSearchBoxCustomClearAndSearchButtonIconsShouldRender()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.ClearButtonIconName, "RemoveFilter");
            parameters.Add(p => p.SearchButtonIconName, "PageListFilter");
        });

        Assert.IsTrue(component.Find(".bit-srb-cbt i").ClassList.Contains("bit-icon--RemoveFilter"));
        Assert.IsTrue(component.Find(".bit-srb-sbn i").ClassList.Contains("bit-icon--PageListFilter"));
    }

    [TestMethod]
    public void BitSearchBoxClearAndSearchButtonTemplatesShouldReplaceTheIcons()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.ClearButtonTemplate, "<span id='clear-tpl'>x</span>");
            parameters.Add(p => p.SearchButtonTemplate, "<span id='search-tpl'>go</span>");
        });

        Assert.IsNotNull(component.Find(".bit-srb-cbt #clear-tpl"));
        Assert.IsNotNull(component.Find(".bit-srb-sbn #search-tpl"));
        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt i").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-sbn i").Count);
    }

    [TestMethod]
    public void BitSearchBoxClearButtonShouldNotRenderInReadOnlyOrWhenHidden()
    {
        var readOnly = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.ReadOnly, true);
        });
        Assert.AreEqual(0, readOnly.FindAll(".bit-srb-cbt").Count);

        var hidden = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.HideClearButton, true);
        });
        Assert.AreEqual(0, hidden.FindAll(".bit-srb-cbt").Count);
    }

    [TestMethod]
    public void BitSearchBoxClearButtonShouldBeAccessibleAndOutOfTheTabOrder()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.ClearButtonAriaLabel, "Pak kardan");
        });

        var button = component.Find(".bit-srb-cbt");

        Assert.AreEqual("Pak kardan", button.GetAttribute("aria-label"));
        Assert.AreEqual("Pak kardan", button.GetAttribute("title"));
        Assert.AreEqual("-1", button.GetAttribute("tabindex"));
        // a focusable element must never be hidden from the accessibility tree.
        Assert.IsFalse(button.HasAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitSearchBoxClearButtonClickShouldClearTheValueAndInvokeOnClear()
    {
        string? value = "bit";
        var clearCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Find(".bit-srb-cbt").Click();

        Assert.IsNull(value);
        Assert.AreEqual(1, clearCount);
        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt").Count);
    }

    [TestMethod]
    public async Task BitSearchBoxClearMethodShouldClearTheValueAndInvokeOnClear()
    {
        string? value = "bit";
        var clearCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        await component.InvokeAsync(() => component.Instance.Clear());

        Assert.IsNull(value);
        Assert.AreEqual(1, clearCount);
    }

    #endregion



    #region search button

    [TestMethod,
        DataRow(true),
        DataRow(false)]
    public void BitSearchBoxSearchButtonShouldRenderWhenRequested(bool showSearchButton)
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.ShowSearchButton, showSearchButton));

        Assert.AreEqual(showSearchButton ? 1 : 0, component.FindAll(".bit-srb-sbn").Count);
        Assert.AreEqual(showSearchButton, component.Find(".bit-srb").ClassList.Contains("bit-srb-ssb"));
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonShouldBeAccessible()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.SearchButtonAriaLabel, "Jostoju");
        });

        var button = component.Find(".bit-srb-sbn");

        Assert.AreEqual("Jostoju", button.GetAttribute("aria-label"));
        Assert.AreEqual("Jostoju", button.GetAttribute("title"));
        Assert.IsFalse(button.HasAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonClickShouldInvokeOnSearch()
    {
        string? searched = null;
        var searchCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.OnSearch, v => { searched = v; searchCount++; });
        });

        component.Find(".bit-srb-sbn").Click();

        Assert.AreEqual(1, searchCount);
        Assert.AreEqual("bit", searched);
    }

    [TestMethod]
    public void BitSearchBoxDisabledButtonsShouldBeDisabled()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.ShowSearchButton, true);
        });

        Assert.IsTrue(component.Find(".bit-srb-sbn").HasAttribute("disabled"));
        Assert.IsTrue(component.Find(".bit-srb-cbt").HasAttribute("disabled"));
    }

    #endregion



    #region keyboard

    [TestMethod]
    public void BitSearchBoxEnterShouldInvokeOnSearchWithTheTypedValue()
    {
        SetupGetPropertyResult("bit blazor");

        string? searched = null;
        var searchCount = 0;
        string? value = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnSearch, v => { searched = v; searchCount++; });
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual(1, searchCount);
        Assert.AreEqual("bit blazor", searched);
        Assert.AreEqual("bit blazor", value);
    }

    [TestMethod]
    public void BitSearchBoxEnterShouldInvokeOnSearchEvenWhenTheValueBindingIsOneWay()
    {
        SetupGetPropertyResult("bit");

        var searchCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.OnSearch, _ => searchCount++);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual(1, searchCount);
    }

    [TestMethod]
    public void BitSearchBoxEscapeShouldClearTheValueAndInvokeTheCallbacks()
    {
        string? value = "bit";
        var clearCount = 0;
        var escapeCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.OnEscape, () => escapeCount++);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.IsNull(value);
        Assert.AreEqual(1, clearCount);
        Assert.AreEqual(1, escapeCount);
    }

    [TestMethod]
    public void BitSearchBoxEscapeShouldNotInvokeOnClearWhenThereIsNoValue()
    {
        var clearCount = 0;
        var escapeCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.OnEscape, () => escapeCount++);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, clearCount);
        Assert.AreEqual(1, escapeCount);
    }

    [TestMethod]
    public void BitSearchBoxNoClearOnEscapeShouldKeepTheValue()
    {
        string? value = "bit";
        var clearCount = 0;
        var escapeCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.NoClearOnEscape, true);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.OnEscape, () => escapeCount++);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual("bit", value);
        Assert.AreEqual(0, clearCount);
        Assert.AreEqual(1, escapeCount);
    }

    [TestMethod]
    public void BitSearchBoxReadOnlyEscapeShouldNotClearTheValue()
    {
        string? value = "bit";

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual("bit", value);
    }

    [TestMethod]
    public void BitSearchBoxOnKeyDownAndOnKeyUpShouldBeInvoked()
    {
        var downCount = 0;
        var upCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.OnKeyDown, _ => downCount++);
            parameters.Add(p => p.OnKeyUp, _ => upCount++);
        });

        var input = component.Find(".bit-srb-inp");
        input.KeyDown(new KeyboardEventArgs { Key = "a" });
        input.KeyUp(new KeyboardEventArgs { Key = "a" });

        Assert.AreEqual(1, downCount);
        Assert.AreEqual(1, upCount);
    }

    [TestMethod]
    public void BitSearchBoxDisabledShouldNotRaiseTheKeyboardCallbacks()
    {
        var downCount = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnKeyDown, _ => downCount++);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "a" });

        Assert.AreEqual(0, downCount);
    }

    [TestMethod]
    public void BitSearchBoxArrowKeysShouldMoveTheHighlightedSuggestItem()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        var input = component.Find(".bit-srb-inp");
        input.Input("apple");

        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-sel").Count);

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 1);

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        WaitForSelectedItem(component, 0);

        // wraps around to the last item
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        WaitForSelectedItem(component, 3);

        // wraps around to the first item
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);
    }

    [TestMethod]
    public void BitSearchBoxEnterShouldPickTheHighlightedSuggestItem()
    {
        string? value = null;
        string? selected = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnSuggestItemSelect, i => selected = i);
        });

        var input = component.Find(".bit-srb-inp");
        input.Input("apple");
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);

        input.KeyDown(new KeyboardEventArgs { Key = "Enter" });

        Assert.AreEqual("Apple", value);
        Assert.AreEqual("Apple", selected);
    }

    [TestMethod]
    public void BitSearchBoxAutoSelectSuggestItemShouldHighlightTheFirstItem()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoSelectSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        WaitForSelectedItem(component, 0);
    }

    [TestMethod]
    public void BitSearchBoxHomeAndEndShouldJumpToTheEdgesOfTheSuggestList()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        // Home & End only take over the list navigation while the callout is open and an item is
        // virtually focused, so the input is focused and an arrow key is pressed first.
        OpenTheCallout(component);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "End" });
        WaitForSelectedItem(component, 3);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Home" });
        WaitForSelectedItem(component, 0);

        Assert.AreEqual(1, component.FindAll(".bit-srb-sel").Count);
    }

    [TestMethod]
    public void BitSearchBoxHomeAndEndShouldBeIgnoredWhileNoItemIsHighlighted()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        // they must keep their default behavior of moving the caret inside the input.
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "End" });
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Home" });

        Assert.AreEqual(0, component.FindAll(".bit-srb-sel").Count);
    }

    [TestMethod]
    public void BitSearchBoxPageKeysShouldJumpAWholePageOfSuggestItems()
    {
        var many = Enumerable.Range(1, 12).Select(i => $"Apple {i:00}").ToList();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MaxSuggestCount, 0);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, many);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        // page down starts the highlight at the top of the list...
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageDown" });
        WaitForSelectedItem(component, 4);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageDown" });
        WaitForSelectedItem(component, 9);

        // ...and clamps at the last item instead of wrapping around like the arrow keys do.
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageDown" });
        WaitForSelectedItem(component, 11);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageUp" });
        WaitForSelectedItem(component, 6);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageUp" });
        WaitForSelectedItem(component, 1);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageUp" });
        WaitForSelectedItem(component, 0);
    }

    [TestMethod]
    public void BitSearchBoxPageKeysShouldBeIgnoredWhileTheCalloutIsClosed()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "PageDown" });

        Assert.AreEqual(0, component.FindAll(".bit-srb-sel").Count);
    }

    [TestMethod]
    public void BitSearchBoxAltArrowKeysShouldOpenAndCloseTheSuggestCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        // alt + up dismisses the list without touching the value...
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", AltKey = true });
        WaitForClosedCallout(component);

        // ...and alt + down brings it back without highlighting anything.
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });
        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        Assert.AreEqual(0, component.FindAll(".bit-srb-sel").Count);
    }

    [TestMethod]
    public async Task BitSearchBoxAListClosedRightAfterTheFocusShouldStayClosed()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");
        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowUp", AltKey = true });
        WaitForClosedCallout(component);
        component.Find(".bit-srb-inp").FocusOut();

        // The focus coming back re-checks the list the field still holds results for a moment later. The user
        // types and then dismisses the list before that moment: the dismissal is the last word, so the re-check
        // that runs after it must not bring the list back. The three events are raised in one turn of the
        // renderer's dispatcher, where the 100 ms waits of the re-check and of the opening resume, so both always
        // resume after the dismissal: raised one after the other from the test, a test thread held up for longer
        // than that would let them run first, and the test would pass without the re-check ever following it.
        Task focusIn = Task.CompletedTask;
        Task typing = Task.CompletedTask;
        Task dismissing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            focusIn = component.Find(".bit-srb-inp").FocusInAsync(new FocusEventArgs());
            typing = component.Find(".bit-srb-inp").InputAsync(new ChangeEventArgs { Value = "appl" });
            dismissing = component.Find(".bit-srb-inp").KeyDownAsync(new KeyboardEventArgs { Key = "ArrowUp", AltKey = true });
        });

        await dismissing;
        await typing;
        await focusIn;

        Assert.AreEqual("false", component.Find(".bit-srb-inp").GetAttribute("aria-expanded"));
        Assert.IsFalse(component.Instance.IsSuggestItemsOpen);
    }

    [TestMethod]
    public async Task BitSearchBoxAListClosedWhileItIsBeingOpenedShouldNotBeReportedAsOpen()
    {
        var toggles = new List<bool>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "apple");
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.OnSuggestItemsToggle, (bool open) => toggles.Add(open));
        });

        // The opening waits for the items to be rendered before it shows the list; one closed in that moment is neither
        // shown nor reported as open by the opening that resumes afterwards.
        Task opening = Task.CompletedTask;
        Task closing = Task.CompletedTask;
        RunWhileRendersWait(() =>
        {
            opening = component.Instance.ShowSuggestItems();
            Assert.IsTrue(component.Instance.IsSuggestItemsOpen);
            closing = component.Instance.HideSuggestItems();
        });

        await closing;
        await opening;

        Assert.IsFalse(component.Instance.IsSuggestItemsOpen);
        Assert.AreEqual("false", component.Find(".bit-srb-inp").GetAttribute("aria-expanded"));
        Assert.IsFalse(toggles.Contains(true));
    }

    [TestMethod]
    public async Task BitSearchBoxShouldNotAskTheProviderAboutASupersededTerm()
    {
        var requests = new List<bool>();
        var toggles = new List<bool>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "ap");
            parameters.Add(p => p.OnSuggestItemsToggle, (bool open) => toggles.Add(open));
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) =>
            {
                var term = req.SearchTerm ?? string.Empty;

                requests.Add(req.CancellationToken.IsCancellationRequested);

                return ValueTask.FromResult<IEnumerable<string>>(Fruits.Where(f => f.Contains(term, StringComparison.OrdinalIgnoreCase)));
            });
        });

        // The first search opens the list before it asks the provider, and the opening waits for a render; the second
        // one supersedes it in the meantime, so the first one never asks at all.
        Task first = Task.CompletedTask;
        Task second = Task.CompletedTask;
        RunWhileRendersWait(() =>
        {
            first = component.Instance.ShowSuggestItems();
            Assert.HasCount(0, requests);
            second = component.Instance.ShowSuggestItems();
        });

        await first;
        await second;

        Assert.IsTrue(toggles.Contains(true));
        Assert.HasCount(1, requests);
        Assert.IsFalse(requests[0]);
    }

    [TestMethod]
    public void BitSearchBoxShouldShowTheListOnceItsItemsAreRendered()
    {
        IRenderedComponent<BitSearchBox>? component = null;
        int? itemsWhenShown = null;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", invocation =>
        {
            if (invocation.Arguments[6] is true)
            {
                itemsWhenShown ??= component!.FindAll(".bit-srb-itm").Count;
            }
            return true;
        }).SetResult(true);

        component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").FocusIn();
        component.Find(".bit-srb-inp").Input("apple");

        // No timer stands between the render and the opening any more.
        Assert.AreEqual(4, itemsWhenShown);
        Assert.IsTrue(component.Instance.IsSuggestItemsOpen);
    }

    // The renders asked for while a component is told that its own is over are put off until everyone has been told, the
    // way the renders of a Blazor Server page wait for the browser to have taken the one before.
    private void RunWhileRendersWait(Action action)
        => RenderComponent<AfterRenderAction>(parameters => parameters.Add(p => p.Action, action));

    private sealed class AfterRenderAction : ComponentBase
    {
        [Parameter] public Action Action { get; set; } = default!;

        protected override void OnAfterRender(bool firstRender)
        {
            if (firstRender) Action();
        }
    }

    [TestMethod]
    public void BitSearchBoxTabShouldCloseTheSuggestCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        WaitForClosedCallout(component);
    }

    // The Escape the field acts on is claimed through data-bit-esc (Utils.claimEscape), so a dialog around it does
    // not close on the same press: always while there is a value to clear, and while there is text otherwise.
    [TestMethod]
    public void BitSearchBoxShouldClaimTheEscapeThatClearsIt()
    {
        var empty = RenderComponent<BitSearchBox>();
        Assert.AreEqual("text", empty.Find(".bit-srb-inp").GetAttribute("data-bit-esc"));

        var filled = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "apple");
        });
        Assert.AreEqual("claim", filled.Find(".bit-srb-inp").GetAttribute("data-bit-esc"));
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(false, true)
    ]
    public void BitSearchBoxShouldNotClaimTheEscapeItDoesNotClearWith(bool readOnly, bool noClearOnEscape)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.NoClearOnEscape, noClearOnEscape);
            parameters.Add(p => p.DefaultValue, "apple");
        });

        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitSearchBoxShouldLeaveTheEscapeOfAOneWayBindingAlone()
    {
        var clearCount = 0;

        // A Value with neither a ValueChanged nor an OnChange refuses the empty value, so the Escape clears nothing,
        // raises nothing and is not claimed: it goes on to the dialog around the field.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "apple");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        var input = component.Find(".bit-srb-inp");
        Assert.IsFalse(input.HasAttribute("data-bit-esc"));

        input.KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual("apple", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitSearchBoxShouldLeaveAModifiedEscapeAlone()
    {
        var clearCount = 0;

        // Utils.claimEscape never claims an Escape with a modifier, so the dialog around the field closes on it - and
        // the field must not clear on the same press.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "apple");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape", ShiftKey = true });

        Assert.AreEqual("apple", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
    }

    [TestMethod]
    public void BitSearchBoxShouldClaimTheEscapeThatClosesTheCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.NoClearOnEscape, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("data-bit-esc"));

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        // The list closes whether or not the field may be cleared, so the press is the field's either way.
        Assert.AreEqual("claim", component.Find(".bit-srb-inp").GetAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitSearchBoxEscapeShouldCloseTheCalloutBeforeClearingTheValue()
    {
        string? value = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        // the first escape only dismisses the callout...
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        WaitForClosedCallout(component);
        Assert.AreEqual("apple", value);

        // ...and the second one clears the value.
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });
        component.WaitForState(() => value is null);
    }

    [TestMethod]
    public void BitSearchBoxOverlayClickShouldCloseTheSuggestCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        Assert.AreEqual("display:block;", component.Find(".bit-srb-ovl").GetAttribute("style"));

        component.Find(".bit-srb-ovl").Click();

        WaitForClosedCallout(component);
        Assert.AreEqual("display:none;", component.Find(".bit-srb-ovl").GetAttribute("style"));
    }

    [TestMethod]
    public void BitSearchBoxActiveDescendantShouldPointToTheHighlightedItem()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-activedescendant"));

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });

        WaitForSelectedItem(component, 0);

        Assert.AreEqual(component.FindAll(".bit-srb-itm")[0].GetAttribute("id"),
                        component.Find(".bit-srb-inp").GetAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public void BitSearchBoxFocusShortcutShouldBeAdvertisedOnTheInputAndListenedFor()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.FocusShortcut, "Control+K Meta+K");
        });

        // The very same string drives the listener and tells assistive technologies about it.
        Assert.AreEqual("Control+K Meta+K", component.Find(".bit-srb-inp").GetAttribute("aria-keyshortcuts"));

        var registration = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.SearchBox.registerShortcut");

        Assert.AreEqual(component.Find(".bit-srb-inp").Id, registration.Arguments[0]);
        Assert.AreEqual("Control+K Meta+K", registration.Arguments[1]);
    }

    [TestMethod]
    public void BitSearchBoxWithoutAFocusShortcutShouldNeitherAdvertiseNorRegisterOne()
    {
        var component = RenderComponent<BitSearchBox>();

        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-keyshortcuts"));
        Assert.AreEqual(0, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.SearchBox.registerShortcut"));
    }

    [TestMethod]
    public void BitSearchBoxChangingTheFocusShortcutShouldTakeThePreviousOneBackOff()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.FocusShortcut, "Control+K");
        });

        component.Render(parameters => parameters.Add(p => p.FocusShortcut, "Alt+S"));

        // The listener sits on the document, so the second registration would otherwise leave the
        // first one armed for the rest of the life of the page.
        var registrations = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.SearchBox.registerShortcut").ToList();

        Assert.AreEqual(2, registrations.Count);
        Assert.AreEqual("Alt+S", registrations[1].Arguments[1]);

        component.Render(parameters => parameters.Add(p => p.FocusShortcut, (string?)null));

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.SearchBox.unregisterShortcut"));
    }

    #endregion



    #region suggest items

    [TestMethod]
    public void BitSearchBoxWithoutSuggestSourceShouldNotRenderTheCallout()
    {
        var component = RenderComponent<BitSearchBox>();

        Assert.AreEqual(0, component.FindAll(".bit-srb-cal").Count);
        Assert.AreEqual("searchbox", component.Find(".bit-srb-inp").GetAttribute("role"));
    }

    [TestMethod]
    public void BitSearchBoxWithSuggestItemsShouldExposeTheComboboxSemantics()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));

        var input = component.Find(".bit-srb-inp");
        var listbox = component.Find(".bit-srb-scn");

        Assert.AreEqual("combobox", input.GetAttribute("role"));
        Assert.AreEqual("list", input.GetAttribute("aria-autocomplete"));
        Assert.AreEqual("listbox", input.GetAttribute("aria-haspopup"));
        Assert.AreEqual("false", input.GetAttribute("aria-expanded"));
        Assert.AreEqual(listbox.GetAttribute("id"), input.GetAttribute("aria-controls"));
        Assert.AreEqual("listbox", listbox.GetAttribute("role"));
        Assert.AreEqual("Suggestions", listbox.GetAttribute("aria-label"));
        Assert.IsFalse(input.HasAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemsShouldExposeThePositionInTheSet()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        var items = component.FindAll(".bit-srb-itm");

        Assert.AreEqual(4, items.Count);
        for (var i = 0; i < items.Count; i++)
        {
            Assert.AreEqual("option", items[i].GetAttribute("role"));
            Assert.AreEqual("-1", items[i].GetAttribute("tabindex"));
            Assert.AreEqual("4", items[i].GetAttribute("aria-setsize"));
            Assert.AreEqual((i + 1).ToString(), items[i].GetAttribute("aria-posinset"));
        }
    }

    [TestMethod]
    public void BitSearchBoxShouldNotSearchBeforeTheMinSuggestTriggerChars()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 3);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        var input = component.Find(".bit-srb-inp");

        input.Input("ap");
        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);

        input.Input("app");
        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxZeroMinSuggestTriggerCharsShouldSearchWithAnEmptyTerm()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MaxSuggestCount, 0);
            parameters.Add(p => p.MinSuggestTriggerChars, 0);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        var input = component.Find(".bit-srb-inp");

        input.Input("apple");
        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);

        // an empty term now matches everything instead of clearing the list.
        input.Input(string.Empty);
        Assert.AreEqual(Fruits.Count, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxMaxSuggestCountShouldLimitTheRenderedItems()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MaxSuggestCount, 2);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        Assert.AreEqual(2, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxNonPositiveMaxSuggestCountShouldNotLimitTheRenderedItems()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MaxSuggestCount, 0);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("a");

        Assert.AreEqual(Fruits.Count(f => f.Contains('a', StringComparison.OrdinalIgnoreCase)),
                        component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxSuggestFilterFunctionShouldReplaceTheDefaultMatching()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.SuggestFilterFunction,
                (string? term, string? item) => item?.StartsWith(term ?? string.Empty, StringComparison.OrdinalIgnoreCase) ?? false);
        });

        component.Find(".bit-srb-inp").Input("apple");

        var items = component.FindAll(".bit-srb-itm");

        Assert.AreEqual(1, items.Count);
        Assert.AreEqual("Apple", items[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemClickShouldSetTheValueAndInvokeTheCallbacks()
    {
        string? value = null;
        string? selected = null;
        string? searched = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnSearch, v => searched = v);
            parameters.Add(p => p.OnSuggestItemSelect, i => selected = i);
        });

        component.Find(".bit-srb-inp").Input("apple");
        component.FindAll(".bit-srb-itm")[1].Click();

        Assert.AreEqual("Red Apple", value);
        Assert.AreEqual("Red Apple", selected);
        Assert.AreEqual("Red Apple", searched);
    }

    [TestMethod]
    public async Task BitSearchBoxReadOnlyShouldNotAllowPickingASuggestItem()
    {
        string? value = "apple";

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        // read-only blocks editing, not browsing, so the suggestions are rendered as usual.
        await component.InvokeAsync(() => component.Instance.ShowSuggestItems());
        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 4);

        component.FindAll(".bit-srb-itm")[0].Click();

        Assert.AreEqual("apple", value);
    }

    [TestMethod]
    public void BitSearchBoxDuplicateSuggestItemsShouldHighlightOnlyTheNavigatedOne()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, new List<string> { "Apple", "Apple", "Apple" });
        });

        var input = component.Find(".bit-srb-inp");
        input.Input("apple");
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 1);

        var items = component.FindAll(".bit-srb-itm");

        Assert.AreEqual(3, items.Count);
        Assert.AreEqual(1, component.FindAll(".bit-srb-sel").Count);
        Assert.AreEqual("false", items[0].GetAttribute("aria-selected"));
        Assert.AreEqual("true", items[1].GetAttribute("aria-selected"));
        Assert.AreEqual("false", items[2].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitSearchBoxHighlightSuggestItemsShouldMarkTheMatchedText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.HighlightSuggestItems, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, new List<string> { "Red Apple" });
        });

        component.Find(".bit-srb-inp").Input("app");

        var marks = component.FindAll(".bit-srb-itm mark");

        Assert.AreEqual(1, marks.Count);
        Assert.AreEqual("App", marks[0].TextContent);
        Assert.AreEqual("Red Apple", component.Find(".bit-srb-itm").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxWithoutHighlightShouldNotRenderAnyMark()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, new List<string> { "Red Apple" });
        });

        component.Find(".bit-srb-inp").Input("app");

        Assert.AreEqual(0, component.FindAll(".bit-srb-itm mark").Count);
    }

    [TestMethod]
    public void BitSearchBoxShouldSayAFruitlessSearchFoundNothingInItsDefaultWords()
    {
        // No NoResultsText of its own: the callout still opens on a search that matched nothing, and says so.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("zzz");

        Assert.AreEqual("No results found", component.Find(".bit-srb-nor").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxWithoutSuggestionsShouldNeverSayItFoundNothing()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Immediate, true));

        component.Find(".bit-srb-inp").Input("zzz");

        Assert.AreEqual(0, component.FindAll(".bit-srb-nor").Count);
    }

    [TestMethod]
    public void BitSearchBoxNoResultsTextShouldRenderOnlyAfterAFruitlessSearch()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.NoResultsText, "Nothing here");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.AreEqual(0, component.FindAll(".bit-srb-nor").Count);

        var input = component.Find(".bit-srb-inp");

        input.Input("apple");
        Assert.AreEqual(0, component.FindAll(".bit-srb-nor").Count);

        input.Input("zzz");
        Assert.AreEqual("Nothing here", component.Find(".bit-srb-nor").TextContent.Trim());
        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxCalloutHeaderAndFooterTemplatesShouldRender()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.CalloutHeaderTemplate, "<span id='cal-header'>header</span>");
            parameters.Add(p => p.CalloutFooterTemplate, "<span id='cal-footer'>footer</span>");
        });

        Assert.IsNotNull(component.Find("#cal-header"));
        Assert.IsNotNull(component.Find("#cal-footer"));
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemTemplateShouldReplaceTheDefaultItemContent()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, new List<string> { "Apple" });
            parameters.Add(p => p.SuggestItemTemplate, item => builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-item");
                builder.AddContent(2, $"[{item}]");
                builder.CloseElement();
            });
        });

        component.Find(".bit-srb-inp").Input("app");

        Assert.AreEqual("[Apple]", component.Find(".bit-srb-itm .custom-item").TextContent);
    }

    [TestMethod]
    public void BitSearchBoxModelessShouldNotRenderTheOverlay()
    {
        var withOverlay = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));
        Assert.AreEqual(1, withOverlay.FindAll(".bit-srb-ovl").Count);

        var modeless = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Modeless, true);
            parameters.Add(p => p.SuggestItems, Fruits);
        });
        Assert.AreEqual(0, modeless.FindAll(".bit-srb-ovl").Count);
    }

    [TestMethod]
    public void BitSearchBoxCalloutShouldCarryTheDirectionAndTheAnimationOptOutOfTheComponent()
    {
        // the callout is rendered outside of the root element, so it inherits neither of them on its own.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.DisableAnimation, true);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        var callout = component.Find(".bit-srb-cal");

        Assert.AreEqual("rtl", callout.GetAttribute("dir"));
        Assert.IsTrue(callout.ClassList.Contains("bit-srb-nan"));

        var ltr = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));

        Assert.IsFalse(ltr.Find(".bit-srb-cal").HasAttribute("dir"));
        Assert.IsFalse(ltr.Find(".bit-srb-cal").ClassList.Contains("bit-srb-nan"));
    }

    [TestMethod]
    public void BitSearchBoxReopeningTheCalloutShouldNotRestoreTheOldHighlight()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);

        // the overlay dismisses the callout without going through any of the keyboard handlers.
        component.Find(".bit-srb-ovl").Click();
        WaitForClosedCallout(component);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });
        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        Assert.AreEqual(0, component.FindAll(".bit-srb-sel").Count);
        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-activedescendant"));
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemsProviderShouldRenderItems()
    {
        string? receivedSearchTerm = null;
        int receivedTake = 0;

        var component = RenderComponent<BitSearchBox>(p =>
        {
            p.Add(x => x.Immediate, true);
            p.Add(x => x.MinSuggestTriggerChars, 3);
            p.Add(x => x.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) =>
            {
                receivedSearchTerm = req.SearchTerm;
                receivedTake = req.Take;
                return req.SearchTerm == "app"
                    ? ValueTask.FromResult<IEnumerable<string>>(new List<string> { "apple", "application" })
                    : ValueTask.FromResult<IEnumerable<string>>(new List<string> { "banana" });
            });
        });

        var input = component.Find(".bit-srb-inp");
        input.Input("app");

        var items = component.FindAll(".bit-srb-itm");

        Assert.AreEqual("app", receivedSearchTerm);
        // the provider is handed the MaxSuggestCount of the component, which was left at its default.
        Assert.AreEqual(5, component.Instance.MaxSuggestCount);
        Assert.AreEqual(5, receivedTake);
        Assert.AreEqual(2, items.Count);
        Assert.AreEqual("apple", items[0].TextContent.Trim());
        Assert.AreEqual("application", items[1].TextContent.Trim());

        input.Input("ban");

        items = component.FindAll(".bit-srb-itm");

        Assert.AreEqual("ban", receivedSearchTerm);
        Assert.AreEqual(1, items.Count);
        Assert.AreEqual("banana", items[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemsProviderShouldRespectMaxSuggestCount()
    {
        var component = RenderComponent<BitSearchBox>(p =>
        {
            p.Add(x => x.Immediate, true);
            p.Add(x => x.MaxSuggestCount, 2);
            p.Add(x => x.MinSuggestTriggerChars, 1);
            p.Add(x => x.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) =>
                ValueTask.FromResult<IEnumerable<string>>(new List<string> { "a", "b", "c", "d" }));
        });

        component.Find(".bit-srb-inp").Input("a");

        Assert.AreEqual(2, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemsProviderFailureShouldNotCrashNorBeToldAsAnEmptyResult()
    {
        var component = RenderComponent<BitSearchBox>(p =>
        {
            p.Add(x => x.Immediate, true);
            p.Add(x => x.MinSuggestTriggerChars, 1);
            p.Add(x => x.NoResultsText, "Nothing here");
            p.Add(x => x.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) =>
                ValueTask.FromException<IEnumerable<string>>(new InvalidOperationException("boom")));
        });

        FocusAndType(component, "a");

        component.WaitForState(() => component.Find(".bit-srb-lvr").TextContent.Contains("could not be loaded"));

        // A faulted ValueTask is a search that could not run, so the message for a search that ran and
        // found nothing must not stand in for it - the live region says what actually happened.
        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-nor").Count);
    }

    [TestMethod]
    public async Task BitSearchBoxLoadingTemplateAndTextShouldRenderWhileTheProviderIsRunning()
    {
        var tcs = new TaskCompletionSource<IEnumerable<string>>(TaskCreationOptions.RunContinuationsAsynchronously);

        var component = RenderComponent<BitSearchBox>(p =>
        {
            p.Add(x => x.Immediate, true);
            p.Add(x => x.MinSuggestTriggerChars, 1);
            p.Add(x => x.LoadingText, "Searching...");
            p.Add(x => x.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) => new(tcs.Task));
        });

        FocusAndType(component, "a");

        component.WaitForState(() => component.FindAll(".bit-srb-lod").Count == 1);

        Assert.AreEqual("Searching...", component.Find(".bit-srb-lod").TextContent.Trim());
        Assert.AreEqual("true", component.Find(".bit-srb-scn").GetAttribute("aria-busy"));
        // the visible indicator is muted for screen readers, the live region is what reports the state.
        Assert.AreEqual("true", component.Find(".bit-srb-lod").GetAttribute("aria-hidden"));
        Assert.AreEqual("Searching...", GetAnnouncement(component));

        await component.InvokeAsync(() => tcs.SetResult(["Apple"]));

        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 1);

        Assert.AreEqual(0, component.FindAll(".bit-srb-lod").Count);
        Assert.IsFalse(component.Find(".bit-srb-scn").HasAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitSearchBoxNoResultsTemplateShouldRenderInsteadOfTheText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.NoResultsText, "Nothing here");
            parameters.Add(p => p.NoResultsTemplate, "<span id='nrs-tpl'>nope</span>");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("zzz");

        Assert.IsNotNull(component.Find(".bit-srb-nor #nrs-tpl"));
        Assert.AreEqual("true", component.Find(".bit-srb-nor").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitSearchBoxShowSuggestItemsOnFocusShouldOpenTheCalloutWithoutTyping()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSuggestItemsOnFocus, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 0);
            parameters.Add(p => p.MaxSuggestCount, 0);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);

        component.Find(".bit-srb-inp").FocusIn();

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        Assert.AreEqual(Fruits.Count, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxModelessShouldCloseTheCalloutOnFocusOut()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Modeless, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        component.Find(".bit-srb-inp").FocusOut();

        WaitForClosedCallout(component);
    }

    [TestMethod]
    public async Task BitSearchBoxDisposeShouldNotThrow()
    {
        var component = RenderComponent<BitSearchBox>(p =>
        {
            p.Add(x => x.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) =>
                ValueTask.FromResult<IEnumerable<string>>(new List<string> { "a", "b" }));
        });

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public void BitSearchBoxSuggestItemsReplacedWhileTheCalloutIsOpenShouldBeReFiltered()
    {
        var items = new List<string> { "Apple", "Banana" };

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, items);
        });

        FocusAndType(component, "a");

        Assert.AreEqual(2, component.FindAll(".bit-srb-itm").Count);

        // The kind of list a parent hands over once it has finished loading it.
        component.Render(parameters => parameters.Add(p => p.SuggestItems, new List<string> { "Apple", "Banana", "Avocado" }));

        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 3);

        Assert.AreEqual("Avocado", component.FindAll(".bit-srb-itm")[2].TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxRootShouldRiseAboveTheOverlayOnlyWhileTheCalloutIsOpen()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-opn"));

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb").ClassList.Contains("bit-srb-opn"));

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        component.WaitForState(() => component.Find(".bit-srb").ClassList.Contains("bit-srb-opn") is false);
    }

    [TestMethod]
    public async Task BitSearchBoxReadOnlySuggestItemsShouldSayThatTheyCannotBeChosen()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.DefaultValue, "apple");
        });

        await component.InvokeAsync(() => component.Instance.ShowSuggestItems());
        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 4);

        // Read-only blocks picking a suggestion but not browsing the list, so the rows stay in the
        // accessibility tree and say that they cannot be chosen rather than swallowing the attempt.
        Assert.IsTrue(component.FindAll(".bit-srb-itm").All(i => i.GetAttribute("aria-disabled") == "true"));

        // Both the root and the callout carry it, because the callout is not a child of the root.
        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("bit-srb-rol"));
        Assert.IsTrue(component.Find(".bit-srb-cal").ClassList.Contains("bit-srb-rol"));
    }

    [TestMethod]
    public void BitSearchBoxEditableSuggestItemsShouldNotBeMarkedDisabled()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");
        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 4);

        Assert.IsTrue(component.FindAll(".bit-srb-itm").All(i => i.HasAttribute("aria-disabled") is false));
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-rol"));
    }

    [TestMethod]
    public void BitSearchBoxTakingTheSuggestSourceAwayShouldDismissAnOpenCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");
        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        component.Render(parameters => parameters.Add(p => p.SuggestItems, (IEnumerable<string>?)null));

        // The callout leaves the markup on its own, but the full screen overlay it opened with is
        // dismissed by nothing unless the component closes itself.
        component.WaitForState(() => component.FindAll(".bit-srb-cal").Count == 0);
        Assert.AreEqual(0, component.FindAll(".bit-srb-ovl").Count);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-opn"));
    }

    [TestMethod]
    public void BitSearchBoxCalloutShouldCarryTheColorRoleOfTheComponent()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Color, BitColor.Success);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");
        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 4);

        // The callout is a sibling of the root element, so it never inherits the role tokens and has to
        // be given the class itself - which is what paints the ring of the highlighted row and the spinner.
        var callout = component.Find(".bit-srb-cal");

        Assert.IsTrue(callout.ClassList.Contains("bit-srb-suc"));

        // The Size is left unset, so the callout carries no size class either: its rows are the medium ones unless
        // the public --bit-SearchBox-* variables say otherwise.
        Assert.IsFalse(callout.ClassList.Contains("bit-srb-sm"));
        Assert.IsFalse(callout.ClassList.Contains("bit-srb-md"));
        Assert.IsFalse(callout.ClassList.Contains("bit-srb-lg"));
    }

    [TestMethod]
    public void BitSearchBoxFailingSuggestItemsProviderShouldBeReportedInsteadOfLookingEmpty()
    {
        Exception? logged = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.NoResultsText, "No matching item found.");
            parameters.Add(p => p.SuggestFailedText, "Suggestions are unavailable.");
            parameters.Add(p => p.OnSuggestFailed, ex => logged = ex);
            parameters.Add<BitSearchBoxSuggestItemsProvider>(p => p.SuggestItemsProvider,
                _ => throw new InvalidOperationException("boom"));
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.FindAll(".bit-srb-fld").Count == 1);

        // A search that could not run must not be told as a search that found nothing.
        Assert.AreEqual("Suggestions are unavailable.", component.Find(".bit-srb-fld").TextContent.Trim());
        Assert.AreEqual(0, component.FindAll(".bit-srb-nor").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);

        // The exception is the one failure an app would otherwise never get to see.
        Assert.IsInstanceOfType<InvalidOperationException>(logged);
        Assert.AreEqual("boom", logged!.Message);
    }

    [TestMethod]
    public void BitSearchBoxFailingSuggestItemsProviderShouldBeAnnounced()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestFailedText, "Suggestions are unavailable.");
            parameters.Add<BitSearchBoxSuggestItemsProvider>(p => p.SuggestItemsProvider,
                _ => throw new InvalidOperationException("boom"));
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb-lvr").TextContent.Contains("unavailable"));
    }

    [TestMethod]
    public async Task BitSearchBoxRecoveringSuggestItemsProviderShouldClearTheFailure()
    {
        var shouldFail = true;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestFailedText, "Suggestions are unavailable.");
            parameters.Add<BitSearchBoxSuggestItemsProvider>(p => p.SuggestItemsProvider, _ =>
            {
                if (shouldFail) throw new InvalidOperationException("boom");

                return ValueTask.FromResult<IEnumerable<string>>(["Apple"]);
            });
        });

        FocusAndType(component, "apple");
        component.WaitForState(() => component.FindAll(".bit-srb-fld").Count == 1);

        shouldFail = false;

        // The failed search is still finishing its renders (the callout it opens re-renders the input) when the
        // failure first shows, so the input is found and typed into on the renderer's dispatcher: found out here,
        // its handler could be replaced by the next render before the event reaches it.
        await component.InvokeAsync(() => component.Find(".bit-srb-inp").Input("apples"));

        // The next search starts from a clean slate, so a provider that recovers is not left reported as broken.
        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count == 1);
        Assert.AreEqual(0, component.FindAll(".bit-srb-fld").Count);
    }

    [TestMethod]
    public void BitSearchBoxWithoutFailureContentShouldNotKeepTheCalloutOpenOnAFailure()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add<BitSearchBoxSuggestItemsProvider>(p => p.SuggestItemsProvider,
                _ => throw new InvalidOperationException("boom"));
        });

        FocusAndType(component, "apple");

        // Nothing was given to report it with, so the callout closes the way an empty result does.
        WaitForClosedCallout(component);
        Assert.AreEqual(0, component.FindAll(".bit-srb-fld").Count);
    }

    #endregion



    #region diacritics & highlight

    [TestMethod]
    public void BitSearchBoxSuggestIgnoreDiacriticsShouldMatchTheFoldedText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestIgnoreDiacritics, true);
            parameters.Add(p => p.SuggestItems, new List<string> { "José", "Jürgen", "Bob" });
        });

        component.Find(".bit-srb-inp").Input("jo");

        var items = component.FindAll(".bit-srb-itm");

        Assert.AreEqual(1, items.Count);
        Assert.AreEqual("José", items[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxWithoutIgnoreDiacriticsShouldNotMatchTheFoldedText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, new List<string> { "José", "Bob" });
        });

        component.Find(".bit-srb-inp").Input("jose");

        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxIgnoreDiacriticsShouldHighlightTheOriginalAccentedText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestIgnoreDiacritics, true);
            parameters.Add(p => p.HighlightSuggestItems, true);
            parameters.Add(p => p.SuggestItems, new List<string> { "José Álvarez" });
        });

        component.Find(".bit-srb-inp").Input("jose");

        var mark = component.Find(".bit-srb-itm mark");

        // The match is found in the folded copy but always cut out of the original text, so the
        // accent the user did not type is still the one that ends up on the screen.
        Assert.AreEqual("José", mark.TextContent);
        Assert.AreEqual("José Álvarez", component.Find(".bit-srb-itm").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxHighlightShouldFallBackToTheWordsOfAMultiWordTerm()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.HighlightSuggestItems, true);
            parameters.Add(p => p.SuggestItems, new List<string> { "Green Apple Pie" });
            // The kind of matching a SuggestItemsProvider does on the server: every word has to be
            // in the item, in any order, so the term never appears in it as a whole.
            parameters.Add(p => p.SuggestFilterFunction, (string? term, string? item) =>
                term is null || item is null ||
                term.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .All(w => item.Contains(w, StringComparison.OrdinalIgnoreCase)));
        });

        component.Find(".bit-srb-inp").Input("pie green");

        var marks = component.FindAll(".bit-srb-itm mark");

        Assert.AreEqual(2, marks.Count);
        Assert.AreEqual("Green", marks[0].TextContent);
        Assert.AreEqual("Pie", marks[1].TextContent);
    }

    [TestMethod]
    public void BitSearchBoxHighlightShouldStillPreferTheWholeTermWhenItIsThere()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.HighlightSuggestItems, true);
            parameters.Add(p => p.SuggestItems, new List<string> { "Green Apple" });
        });

        component.Find(".bit-srb-inp").Input("green apple");

        var marks = component.FindAll(".bit-srb-itm mark");

        Assert.AreEqual(1, marks.Count);
        Assert.AreEqual("Green Apple", marks[0].TextContent);
    }

    #endregion



    #region navigation & focus options

    [TestMethod]
    public void BitSearchBoxNoWrapNavigationShouldStopTheHighlightAtBothEnds()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.NoWrapNavigation, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        var input = component.Find(".bit-srb-inp");
        input.Input("apple");

        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        WaitForSelectedItem(component, 0);

        // Would have wrapped around to the last item without NoWrapNavigation.
        input.KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });
        WaitForSelectedItem(component, 0);

        for (var i = 0; i < 5; i++)
        {
            input.KeyDown(new KeyboardEventArgs { Key = "ArrowDown" });
        }

        WaitForSelectedItem(component, 3);
    }

    [TestMethod]
    public void BitSearchBoxNoWrapNavigationShouldStillOpenTheListOnTheLastItemWithTheUpArrow()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.NoWrapNavigation, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        var input = component.Find(".bit-srb-inp");
        input.Input("apple");

        input.KeyDown(new KeyboardEventArgs { Key = "ArrowUp" });

        WaitForSelectedItem(component, 3);
    }

    [TestMethod]
    public void BitSearchBoxSelectTextOnFocusShouldSelectTheTypedTerm()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.SelectTextOnFocus, true);
            parameters.Add(p => p.DefaultValue, "Apple");
        });

        // The select-all is registered with the input once and made by the browser at the focus event itself (an
        // empty field has nothing to select, which it checks there): a select() sent from .NET in answer to the focus
        // would land a round trip late, on the keys the user typed by then.
        var registrations = Context.JSInterop.Invocations["BitBlazorUI.Utils.registerSelectOnFocus"];
        Assert.AreEqual(1, registrations.Count);
        Assert.AreEqual(true, registrations[0].Arguments[1]);

        component.Find(".bit-srb-inp").FocusIn();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.selectText"].Count);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.registerSelectOnFocus"].Count);
    }

    [TestMethod]
    public void BitSearchBoxSelectTextOnFocusShouldBeTurnedOffInPlace()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.SelectTextOnFocus, true);
        });

        component.Render(parameters => parameters.Add(p => p.SelectTextOnFocus, false));

        var registrations = Context.JSInterop.Invocations["BitBlazorUI.Utils.registerSelectOnFocus"];
        Assert.AreEqual(2, registrations.Count);
        Assert.AreEqual(false, registrations[1].Arguments[1]);
    }

    [TestMethod]
    public void BitSearchBoxWithoutSelectTextOnFocusShouldNotSelectTheTypedTerm()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "Apple");
        });

        component.Find(".bit-srb-inp").FocusIn();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.selectText"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.registerSelectOnFocus"].Count);
    }

    #endregion



    #region inline auto completion

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldCompleteTheTypedTermInPlace()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count > 0);

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Single();

        // The rest of the first match is appended to what was typed and left selected, so the next
        // keystroke replaces it rather than landing behind it. The typed part keeps the casing it was
        // typed with: re-casing it under the caret is what makes a completion feel like it is fighting back.
        Assert.AreEqual("apple", invocation.Arguments[1]);
        Assert.AreEqual("ap", invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldKeepTheTypedTermUncommitted()
    {
        string? boundValue = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, boundValue, v => boundValue = v);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count > 0);

        // Only the input element is written to: the completion is accepted by enter, by the search
        // button or by tabbing out, and until then the value still follows what the user typed.
        Assert.AreEqual("ap", boundValue);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldOnlyCompleteAnItemThatStartsWithTheTerm()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        // "Apple" matches "pple" the way every other suggestion is matched, but completing it would
        // mean rewriting what the user already typed instead of adding to it.
        FocusAndType(component, "pple");

        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count > 0);

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldNotPutBackWhatBackspaceTakesAway()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 1);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Backspace" });
        component.Find(".bit-srb-inp").Input("a");

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);

        // ... while the very next character typed is completed again.
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "p" });
        component.Find(".bit-srb-inp").Input("ap");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 2);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldNotPutBackTextThatWasCutOut()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "appl");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 1);

        // A cut or a drag out of the field takes text away without a key ever being pressed, and
        // completing the shorter term again would simply put it back.
        component.Find(".bit-srb-inp").Input("ap");

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldNotCompletePastTheMaxLength()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.MaxLength, 3);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count > 0);

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldNotRunWhileTheFieldIsNotBeingTypedIn()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        // A value that arrives from the outside must not rewrite a field nobody is typing into.
        component.Render(parameters => parameters.Add(p => p.Value, "ap"));

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxEscapeShouldTakeBackTheInlineCompletion()
    {
        SetupFillAndSelectResult(true);

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");
        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 1);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        // Dismissing the list gives the typed term back rather than leaving the completion behind.
        component.WaitForAssertion(() =>
            Assert.AreEqual("ap", Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Last().Arguments[2]));
    }

    [TestMethod]
    public void BitSearchBoxEscapeShouldLeaveAloneACompletionTheFieldRefused()
    {
        // The field refuses a completion when a keystroke has landed in it since the term was committed
        // (under a DebounceTime), so there is nothing to take back and the text typed since must stay.
        SetupFillAndSelectResult(false);

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");
        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 1);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        WaitForClosedCallout(component);

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Count);
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonShouldAcceptTheInlineCompletion()
    {
        SetupFillAndSelectResult(true);
        SetupGetPropertyResult("apple");

        string? boundValue = null;
        string? searched = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.OnSearch, v => searched = v);
            parameters.Bind(p => p.Value, boundValue, v => boundValue = v);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 1);

        component.Find(".bit-srb-sbn").Click();

        // The search runs for what the field shows, not for the part of it the user typed.
        component.WaitForAssertion(() => Assert.AreEqual("apple", searched));
        Assert.AreEqual("apple", boundValue);
    }

    [TestMethod]
    public void BitSearchBoxTabShouldAcceptTheInlineCompletion()
    {
        SetupFillAndSelectResult(true);
        SetupGetPropertyResult("apple");

        string? boundValue = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, boundValue, v => boundValue = v);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count == 1);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        // The completion only ever reached the input element, so tabbing out is what commits it.
        component.WaitForAssertion(() => Assert.AreEqual("apple", boundValue));
        WaitForClosedCallout(component);
    }

    [TestMethod]
    public void BitSearchBoxTabWithoutAnInlineCompletionShouldNotReadTheField()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.getProperty"].Count);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldNotCompleteASearchTheFocusStarted()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "ap");
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.ShowSuggestItemsOnFocus, true);
            parameters.Add(p => p.SelectTextOnFocus, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        // Focusing the field opens the list for the term already in it, but nobody typed that term, so the
        // field keeps it as it was - and the select-all of SelectTextOnFocus is not undone by a completion.
        OpenTheCallout(component);

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxAutoFillSuggestItemShouldNotCompleteASearchTheAltArrowDownStarted()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "ap");
            parameters.Add(p => p.AutoFillSuggestItem, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").FocusIn();
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "ArrowDown", AltKey = true });

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxWithoutAutoFillSuggestItemShouldNotCompleteAnything()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count > 0);

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.fillAndSelect"].Count);
    }

    [TestMethod]
    public void BitSearchBoxInlineAutoCompletionShouldBeAdvertisedToAssistiveTechnologies()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.AreEqual("list", component.Find(".bit-srb-inp").GetAttribute("aria-autocomplete"));

        component.Render(parameters => parameters.Add(p => p.AutoFillSuggestItem, true));

        Assert.AreEqual("both", component.Find(".bit-srb-inp").GetAttribute("aria-autocomplete"));
    }

    [TestMethod]
    public void BitSearchBoxNullSuggestItemsShouldBeDroppedInsteadOfBeingRendered()
    {
        var items = new List<string> { "Apple", null!, "Apricot" };

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, items);
            // A filter function of the app's own is free not to guard against a null item.
            parameters.Add(p => p.SuggestFilterFunction, (string? term, string? item) => true);
        });

        FocusAndType(component, "ap");

        component.WaitForState(() => component.FindAll(".bit-srb-itm").Count > 0);

        Assert.AreEqual(2, component.FindAll(".bit-srb-itm").Count);
    }

    #endregion



    #region min chars hint

    [TestMethod]
    public void BitSearchBoxMinSuggestTriggerCharsTextShouldOpenTheCalloutWithTheRemainingCount()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 3);
            parameters.Add(p => p.MinSuggestTriggerCharsText, "Type {0} more");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "a");

        component.WaitForState(() => component.FindAll(".bit-srb-hnt").Count == 1);

        Assert.AreEqual("Type 2 more", component.Find(".bit-srb-hnt").TextContent.Trim());
        Assert.AreEqual("true", component.Find(".bit-srb-inp").GetAttribute("aria-expanded"));
        Assert.AreEqual(0, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxMinSuggestTriggerCharsTextShouldDisappearOnceTheTermIsLongEnough()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 3);
            parameters.Add(p => p.MinSuggestTriggerCharsText, "Type {0} more");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        Assert.AreEqual("Type 1 more", component.Find(".bit-srb-hnt").TextContent.Trim());

        component.Find(".bit-srb-inp").Input("app");

        component.WaitForState(() => component.FindAll(".bit-srb-hnt").Count == 0);

        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);
    }

    [TestMethod]
    public void BitSearchBoxMinSuggestTriggerCharsTextShouldStayHiddenForAnEmptyField()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 3);
            parameters.Add(p => p.MinSuggestTriggerCharsText, "Type {0} more");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, string.Empty);

        Assert.AreEqual(0, component.FindAll(".bit-srb-hnt").Count);
        Assert.AreEqual("false", component.Find(".bit-srb-inp").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitSearchBoxMinSuggestTriggerCharsTextShouldReplaceTheBuiltInAnnouncement()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 3);
            parameters.Add(p => p.MinSuggestTriggerCharsText, "Type {0} more");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "a");

        component.WaitForState(() => GetAnnouncement(component) == "Type 2 more");
    }

    [TestMethod]
    public void BitSearchBoxMinSuggestTriggerCharsTextShouldBeIgnoredWithoutAMinimum()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 0);
            parameters.Add(p => p.MinSuggestTriggerCharsText, "Type {0} more");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "a");

        Assert.AreEqual(0, component.FindAll(".bit-srb-hnt").Count);
    }

    #endregion



    #region announcements

    [TestMethod]
    public void BitSearchBoxWithoutSuggestSourceShouldNotRenderTheLiveRegion()
    {
        var component = RenderComponent<BitSearchBox>();

        Assert.AreEqual(0, component.FindAll(".bit-srb-lvr").Count);
    }

    [TestMethod]
    public void BitSearchBoxLiveRegionShouldBeAPoliteAtomicStatus()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));

        var liveRegion = component.Find(".bit-srb-lvr");

        Assert.AreEqual("status", liveRegion.GetAttribute("role"));
        Assert.AreEqual("polite", liveRegion.GetAttribute("aria-live"));
        Assert.AreEqual("true", liveRegion.GetAttribute("aria-atomic"));
        // it must start empty, otherwise the very first announcement is swallowed.
        Assert.AreEqual(string.Empty, GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxShouldAnnounceTheNumberOfSuggestItems()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");

        StringAssert.StartsWith(GetAnnouncement(component), "4 suggestions available.");

        component.Find(".bit-srb-inp").Input("banana");

        StringAssert.StartsWith(GetAnnouncement(component), "1 suggestion available.");
    }

    [TestMethod]
    public void BitSearchBoxShouldAnnounceThatNothingWasFound()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "zzz");

        Assert.AreEqual("No results found", GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxShouldAnnounceTheNoResultsTextWhenOneIsGiven()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.NoResultsText, "Nothing here");
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "zzz");

        Assert.AreEqual("Nothing here", GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxShouldAnnounceHowManyCharactersAreStillNeeded()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 3);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "ap");

        Assert.AreEqual("Type 3 or more characters for suggestions.", GetAnnouncement(component));

        // an empty field is the starting state rather than a failed search, so it says nothing.
        component.Find(".bit-srb-inp").Input(string.Empty);

        Assert.AreEqual(string.Empty, GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxShouldMakeARepeatedAnnouncementUniqueSoItGetsReadAgain()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "zzz");
        var first = component.Find(".bit-srb-lvr").TextContent;

        component.Find(".bit-srb-inp").Input("yyy");
        var second = component.Find(".bit-srb-lvr").TextContent;

        // the wording is identical, so the raw text has to differ for a screen reader to read it twice.
        Assert.AreEqual("No results found", GetAnnouncement(component));
        Assert.AreNotEqual(first, second);
    }

    [TestMethod]
    public void BitSearchBoxAnnouncementProviderShouldReplaceTheBuiltInTexts()
    {
        BitSearchBoxAnnouncementArgs? received = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.AnnouncementProvider, args =>
            {
                received = args;
                return $"{args.SuggestItems.Count} nataye baraye {args.SearchTerm}";
            });
        });

        FocusAndType(component, "apple");

        Assert.AreEqual("4 nataye baraye apple", GetAnnouncement(component));
        Assert.IsNotNull(received);
        Assert.AreEqual("apple", received.SearchTerm);
        Assert.AreEqual(4, received.SuggestItems.Count);
        Assert.IsFalse(received.IsLoading);
        Assert.IsFalse(received.IsSearchTermTooShort);
        Assert.AreEqual(1, received.MinSuggestTriggerChars);
    }

    [TestMethod]
    public void BitSearchBoxAnnouncementProviderShouldBeAbleToStaySilent()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.AnnouncementProvider, _ => null);
        });

        FocusAndType(component, "apple");

        Assert.AreEqual(string.Empty, GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxAnnouncementProviderShouldSeeTheTooShortTerm()
    {
        BitSearchBoxAnnouncementArgs? received = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 4);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.AnnouncementProvider, args => { received = args; return "x"; });
        });

        FocusAndType(component, "ap");

        Assert.IsNotNull(received);
        Assert.IsTrue(received.IsSearchTermTooShort);
        Assert.AreEqual(0, received.SuggestItems.Count);
        Assert.AreEqual(4, received.MinSuggestTriggerChars);
    }

    [TestMethod]
    public void BitSearchBoxShouldShowAndAnnounceAFruitlessSearchWithoutANoResultsTextOfItsOwn()
    {
        // Without a NoResultsText the callout still opens on a search that matched nothing, in the default words,
        // and the live region says the same to a screen reader user.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");

        component.Find(".bit-srb-inp").Input("zzz");

        Assert.AreEqual("true", component.Find(".bit-srb-inp").GetAttribute("aria-expanded"));
        Assert.AreEqual("No results found", component.Find(".bit-srb-nor").TextContent.Trim());
        Assert.AreEqual("No results found", GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxShouldKeepTheLastAnnouncementWhenTheCalloutIsDismissed()
    {
        // a live region only speaks when its text changes, so a dismissed callout can leave its last
        // message behind; wiping it would cost the announcements of the searches that close the callout.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");
        var announcement = GetAnnouncement(component);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        WaitForClosedCallout(component);
        Assert.AreEqual(announcement, GetAnnouncement(component));
    }

    [TestMethod]
    public void BitSearchBoxShouldStaySilentWhileTheInputIsNotFocused()
    {
        // a suggest list nobody can see (the callout does not open when the field is not focused)
        // must not be announced either.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);
        Assert.AreEqual(string.Empty, GetAnnouncement(component));
    }

    #endregion



    #region public api

    [TestMethod]
    public async Task BitSearchBoxShowAndHideSuggestItemsShouldDriveTheCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "apple");
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.IsFalse(component.Instance.IsSuggestItemsOpen);
        Assert.AreEqual("false", component.Find(".bit-srb-inp").GetAttribute("aria-expanded"));

        // it forces the callout open even though the input never got the focus.
        await component.InvokeAsync(() => component.Instance.ShowSuggestItems());

        component.WaitForState(() => component.Find(".bit-srb-inp").GetAttribute("aria-expanded") == "true");
        Assert.IsTrue(component.Instance.IsSuggestItemsOpen);
        Assert.AreEqual(4, component.FindAll(".bit-srb-itm").Count);

        await component.InvokeAsync(() => component.Instance.HideSuggestItems());

        WaitForClosedCallout(component);
        Assert.IsFalse(component.Instance.IsSuggestItemsOpen);
    }

    [TestMethod]
    public async Task BitSearchBoxShowSuggestItemsShouldAnnounceTheResult()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "apple");
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        await component.InvokeAsync(() => component.Instance.ShowSuggestItems());

        StringAssert.StartsWith(GetAnnouncement(component), "4 suggestions available.");
    }

    [TestMethod]
    public async Task BitSearchBoxDisabledShouldIgnoreThePublicMethods()
    {
        string? value = "apple";

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await component.InvokeAsync(() => component.Instance.Clear());
        await component.InvokeAsync(() => component.Instance.ShowSuggestItems());

        Assert.AreEqual("apple", value);
        Assert.IsFalse(component.Instance.IsSuggestItemsOpen);
    }

    [TestMethod]
    public void BitSearchBoxOnSuggestItemsToggleShouldReportBothTransitions()
    {
        var toggles = new List<bool>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.OnSuggestItemsToggle, v => toggles.Add(v));
        });

        FocusAndType(component, "apple");

        component.WaitForState(() => toggles.Count == 1);
        Assert.IsTrue(toggles[0]);

        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Tab" });

        component.WaitForState(() => toggles.Count == 2);
        Assert.IsFalse(toggles[1]);
    }

    [TestMethod]
    public void BitSearchBoxOnSuggestItemsToggleShouldNotFireForAnAlreadyClosedCallout()
    {
        var toggles = new List<bool>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.OnSuggestItemsToggle, v => toggles.Add(v));
        });

        // no suggestion matches, so the callout never opens and there is nothing to report.
        component.Find(".bit-srb-inp").Input("zzz");
        component.Find(".bit-srb-inp").KeyDown(new KeyboardEventArgs { Key = "Escape" });

        Assert.AreEqual(0, toggles.Count);
    }

    #endregion



    #region validation

    [TestMethod,
        DataRow(null),
        DataRow("abc123"),
        DataRow("test@bit-components.com"),
        DataRow("test@bit.com"),
    ]
    public void BitSearchBoxValidationFormTest(string value)
    {
        var component = RenderComponent<BitSearchBoxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitSearchBoxTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Immediate, true);
        });

        var isValid = value == "test@bit.com" || value == "test@bit-components.com";

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isValid ? 1 : 0, component.Instance.ValidCount);
        Assert.AreEqual(isValid ? 0 : 1, component.Instance.InvalidCount);

        var input = component.Find("input.bit-srb-inp");
        if (isValid)
        {
            // a valid initial value is replaced by an invalid one, and the other way around,
            // so that the second submit always lands on the opposite outcome of the first one.
            input.Input("bit.com");
        }
        else
        {
            input.Input("test@bit.com");
        }

        form.Submit();

        Assert.AreEqual(1, component.Instance.ValidCount);
        Assert.AreEqual(1, component.Instance.InvalidCount);
    }

    [TestMethod,
        DataRow(null),
        DataRow("abc123"),
        DataRow("test@bit-components.com"),
        DataRow("test@bit.com"),
    ]
    public void BitSearchBoxValidationInvalidHtmlAttributeTest(string value)
    {
        var component = RenderComponent<BitSearchBoxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitSearchBoxTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Immediate, true);
        });

        var isInvalid = value != "test@bit.com" && value != "test@bit-components.com";

        var input = component.Find("input");
        Assert.IsFalse(input.HasAttribute("aria-invalid"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isInvalid, input.HasAttribute("aria-invalid"));
        if (input.HasAttribute("aria-invalid"))
        {
            Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        }

        if (isInvalid)
        {
            input.Input("test@bit.com");
            Assert.IsFalse(input.HasAttribute("aria-invalid"));
        }
        else
        {
            input.Input("bit-components");
            Assert.IsTrue(input.HasAttribute("aria-invalid"));
        }
    }

    [TestMethod,
        DataRow("abc123"),
        DataRow("test@bit.com")
    ]
    public void BitSearchBoxValidationInvalidCssClassTest(string value)
    {
        var component = RenderComponent<BitSearchBoxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitSearchBoxTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Immediate, true);
        });

        var isInvalid = value != "test@bit.com";

        var bitSearchBox = component.Find(".bit-srb");

        Assert.IsFalse(bitSearchBox.ClassList.Contains("bit-inv"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isInvalid, bitSearchBox.ClassList.Contains("bit-inv"));

        var input = component.Find("input");
        if (isInvalid)
        {
            input.Input("test@bit.com");
        }
        else
        {
            input.Input("abc123");
        }

        Assert.AreEqual(isInvalid is false, bitSearchBox.ClassList.Contains("bit-inv"));
    }

    #endregion

    #region description & error message

    [TestMethod]
    public void BitSearchBoxDescriptionShouldRenderAndDescribeTheInput()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Description, "Searches products by name.");
        });

        var description = component.Find(".bit-srb-des");
        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual("Searches products by name.", description.TextContent.Trim());
        Assert.AreEqual(description.GetAttribute("id"), input.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitSearchBoxDescriptionTemplateShouldReplaceTheDescriptionText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Description, "plain");
            parameters.Add(p => p.DescriptionTemplate, "<span id='custom-description'>custom</span>");
        });

        var description = component.Find(".bit-srb-des");

        Assert.IsNotNull(component.Find("#custom-description"));
        Assert.IsFalse(description.TextContent.Contains("plain"));
        Assert.AreEqual(description.GetAttribute("id"), component.Find(".bit-srb-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitSearchBoxAriaDescriptionShouldRenderHiddenAndDescribeTheInput()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.AriaDescription, "Results update as you type.");
        });

        var ariaDescription = component.Find(".bit-srb-ard");

        Assert.AreEqual("Results update as you type.", ariaDescription.TextContent.Trim());
        Assert.AreEqual(ariaDescription.GetAttribute("id"), component.Find(".bit-srb-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitSearchBoxWithoutDescriptionsShouldNotRenderDescribedBy()
    {
        var component = RenderComponent<BitSearchBox>();

        Assert.AreEqual(0, component.FindAll(".bit-srb-des").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-ard").Count);
        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitSearchBoxDescribedByShouldKeepTheConsumerOwnValueFirst()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-describedby", "outside-hint" } });
            parameters.Add(p => p.ErrorMessage, "Rejected.");
            parameters.Add(p => p.Description, "A hint.");
            parameters.Add(p => p.AriaDescription, "For screen readers.");
        });

        var describedBy = component.Find(".bit-srb-inp").GetAttribute("aria-describedby")!.Split(' ');

        Assert.AreEqual(4, describedBy.Length);
        Assert.AreEqual("outside-hint", describedBy[0]);
        Assert.AreEqual(component.Find(".bit-srb-erm").GetAttribute("id"), describedBy[1]);
        Assert.AreEqual(component.Find(".bit-srb-des").GetAttribute("id"), describedBy[2]);
        Assert.AreEqual(component.Find(".bit-srb-ard").GetAttribute("id"), describedBy[3]);
    }

    [TestMethod]
    public void BitSearchBoxErrorMessageShouldMarkTheFieldInvalidAndBeAnnounced()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "The term is too short.");
        });

        var input = component.Find(".bit-srb-inp");

        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        Assert.AreEqual("The term is too short.", component.Find(".bit-srb-erm").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-srb-erm").GetAttribute("id"), input.GetAttribute("aria-describedby"));
        Assert.AreEqual("The term is too short.", component.Find(".bit-srb-elv").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxErrorLiveRegionShouldAlwaysBeRendered()
    {
        var component = RenderComponent<BitSearchBox>();

        var liveRegion = component.Find(".bit-srb-elv");

        Assert.AreEqual("status", liveRegion.GetAttribute("role"));
        Assert.AreEqual(string.Empty, liveRegion.TextContent);
    }

    [TestMethod]
    public void BitSearchBoxErrorMessageTemplateShouldReplaceTheErrorText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageTemplate, "<span id='custom-error'>custom</span>");
        });

        Assert.IsNotNull(component.Find("#custom-error"));
        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("bit-inv"));

        // A template is free to render anything at all, so the region says the value was rejected rather than
        // staying silent and leaving the field sounding accepted.
        Assert.AreEqual("Invalid input", component.Find(".bit-srb-elv").TextContent);
    }

    [TestMethod]
    public void BitSearchBoxErrorMessageAriaLabelShouldSpeakForTheTemplate()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, "عبارت جستجو کوتاه است");
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, "<i class='warning-icon'></i>");
        });

        var label = component.Find($"#{component.Find(".bit-srb-inp").GetAttribute("aria-describedby")}");

        Assert.AreEqual("عبارت جستجو کوتاه است", component.Find(".bit-srb-elv").TextContent);
        Assert.AreEqual("عبارت جستجو کوتاه است", label.TextContent);
        Assert.IsTrue(label.ClassList.Contains("bit-srb-ard"));

        // Once the template goes, the plain text is on screen, and it is its own accessible text.
        component.Render(parameters => parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment?)null));

        Assert.AreEqual("the plain text", component.Find(".bit-srb-elv").TextContent);
        Assert.AreEqual(component.Find(".bit-srb-erm").Id, component.Find(".bit-srb-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod, DataRow(""), DataRow("  ")]
    public void BitSearchBoxBlankErrorMessageAriaLabelShouldFallBackToTheDefault(string label)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, label);
            parameters.Add(p => p.ErrorMessageTemplate, "<i class='warning-icon'></i>");
        });

        Assert.AreEqual("Invalid input", component.Find(".bit-srb-elv").TextContent);
        Assert.AreEqual(component.Find(".bit-srb-erm").Id, component.Find(".bit-srb-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitSearchBoxWithoutErrorMessageShouldNotBeInvalid()
    {
        var component = RenderComponent<BitSearchBox>();

        Assert.AreEqual(0, component.FindAll(".bit-srb-erm").Count);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitSearchBoxAriaLabelShouldWinOverTheLabelElement()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Label, "Search products");
            parameters.Add(p => p.AriaLabel, "Search the whole catalog");
        });

        var input = component.Find(".bit-srb-inp");

        // aria-labelledby takes precedence over aria-label, so pointing at the visible label while a
        // name of its own was given would quietly throw that name away.
        Assert.AreEqual("Search the whole catalog", input.GetAttribute("aria-label"));
        Assert.IsFalse(input.HasAttribute("aria-labelledby"));
        Assert.AreEqual(input.GetAttribute("id"), component.Find("label.bit-srb-lbl").GetAttribute("for"));
    }

    [TestMethod]
    public void BitSearchBoxShouldRenderTheAutoCapitalizeAndAutoCorrectAttributes()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.AutoCapitalize, "none");
            parameters.Add(p => p.AutoCorrect, false);
        });

        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual("none", input.GetAttribute("autocapitalize"));
        Assert.AreEqual("off", input.GetAttribute("autocorrect"));

        var without = RenderComponent<BitSearchBox>();

        Assert.IsFalse(without.Find(".bit-srb-inp").HasAttribute("autocapitalize"));
        Assert.IsFalse(without.Find(".bit-srb-inp").HasAttribute("autocorrect"));
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-srb-sm"),
        DataRow(BitSize.Medium, "bit-srb-md"),
        DataRow(BitSize.Large, "bit-srb-lg")
    ]
    public void BitSearchBoxCalloutShouldCarryTheSizeClass(BitSize size, string expectedClass)
    {
        // The callout is rendered as a sibling of the root element, so the size class of the
        // component never reaches it through the cascade and it has to be given one of its own.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Size, size);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        Assert.IsTrue(component.Find(".bit-srb-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitSearchBoxRequiredShouldRenderAriaRequired()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        // The combobox role replaces the implicit one of the input, so the required state is stated in
        // the ARIA property rather than left to the mapping of the native attribute.
        Assert.AreEqual("true", component.Find(".bit-srb-inp").GetAttribute("aria-required"));
    }

    [TestMethod]
    public void BitSearchBoxOnlyTheDefaultSearchGlyphShouldBeMirroredInRtl()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSearchButton, true);
        });

        // The default glyph is a directional arrow, which an RTL layout has to turn around.
        Assert.IsTrue(component.Find(".bit-srb-sbn i").ClassList.Contains("bit-srb-dsi"));

        component.Render(parameters => parameters.Add(p => p.SearchButtonIconName, "Search"));

        // A magnifier means the same thing both ways, and mirroring it would only render it backwards.
        Assert.IsFalse(component.Find(".bit-srb-sbn i").ClassList.Contains("bit-srb-dsi"));
    }

    #endregion

    #region loading & search button text

    [TestMethod]
    public void BitSearchBoxLoadingShouldShowTheSpinnerInPlaceOfTheClearButton()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "apple");
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-srb-lsp .bit-srb-spn").Count);
        Assert.AreEqual(0, component.FindAll(".bit-srb-cbt").Count);
        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("bit-srb-lng"));
        Assert.AreEqual("true", component.Find(".bit-srb-inp").GetAttribute("aria-busy"));
        Assert.AreEqual("Searching", component.Find(".bit-srb-elv").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxSpinnerClassAndStyleShouldReachTheFieldSpinner()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Classes, new BitSearchBoxClassStyles { Spinner = "custom-spinner" });
            parameters.Add(p => p.Styles, new BitSearchBoxClassStyles { Spinner = "color: red;" });
        });

        var spinner = component.Find(".bit-srb-lsp .bit-srb-spn");

        Assert.IsTrue(spinner.ClassList.Contains("custom-spinner"));
        Assert.AreEqual("color: red;", spinner.GetAttribute("style"));
    }

    [TestMethod]
    public async Task BitSearchBoxSpinnerClassAndStyleShouldReachTheCalloutSpinner()
    {
        var tcs = new TaskCompletionSource<IEnumerable<string>>(TaskCreationOptions.RunContinuationsAsynchronously);

        var component = RenderComponent<BitSearchBox>(p =>
        {
            p.Add(x => x.Immediate, true);
            p.Add(x => x.MinSuggestTriggerChars, 1);
            p.Add(x => x.Classes, new BitSearchBoxClassStyles { Spinner = "custom-spinner" });
            p.Add(x => x.Styles, new BitSearchBoxClassStyles { Spinner = "color: red;" });
            p.Add(x => x.SuggestItemsProvider, (BitSearchBoxSuggestItemsProviderRequest req) => new(tcs.Task));
        });

        FocusAndType(component, "a");

        component.WaitForState(() => component.FindAll(".bit-srb-lod .bit-srb-spn").Count == 1);

        var spinner = component.Find(".bit-srb-lod .bit-srb-spn");

        Assert.IsTrue(spinner.ClassList.Contains("custom-spinner"));
        Assert.AreEqual("color: red;", spinner.GetAttribute("style"));

        await component.InvokeAsync(() => tcs.SetResult(["Apple"]));
    }

    [TestMethod]
    public void BitSearchBoxWithoutLoadingShouldKeepTheClearButton()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.DefaultValue, "apple"));

        Assert.AreEqual(0, component.FindAll(".bit-srb-lsp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-srb-cbt").Count);
        Assert.IsFalse(component.Find(".bit-srb-inp").HasAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitSearchBoxLoadingAriaLabelShouldBeAnnounced()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingAriaLabel, "Looking for matches");
        });

        Assert.AreEqual("Looking for matches", component.Find(".bit-srb-elv").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxErrorMessageShouldWinOverTheLoadingAnnouncement()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.ErrorMessage, "The search failed.");
        });

        Assert.AreEqual("The search failed.", component.Find(".bit-srb-elv").TextContent.Trim());
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonTextShouldRenderAndNameTheButton()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.SearchButtonText, "Search");
            parameters.Add(p => p.SearchButtonAriaLabel, "Run the search");
        });

        var button = component.Find(".bit-srb-sbn");

        Assert.AreEqual("Search", component.Find(".bit-srb-sbx").TextContent.Trim());
        Assert.IsTrue(component.Find(".bit-srb").ClassList.Contains("bit-srb-sbt"));

        // The visible label already names the button, so an aria-label on top of it would replace what is
        // written on it with a second, unrelated string, and a tooltip repeating it is pure noise.
        Assert.IsFalse(button.HasAttribute("aria-label"));
        Assert.IsFalse(button.HasAttribute("title"));
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonWithoutTextShouldKeepItsAriaLabel()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.SearchButtonAriaLabel, "Run the search");
        });

        Assert.AreEqual(0, component.FindAll(".bit-srb-sbx").Count);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-sbt"));
        Assert.AreEqual("Run the search", component.Find(".bit-srb-sbn").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonTemplateShouldReplaceTheTextAndTheIcon()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.SearchButtonText, "Search");
            parameters.Add(p => p.SearchButtonTemplate, "<span id='custom-search'>go</span>");
        });

        Assert.IsNotNull(component.Find("#custom-search"));
        Assert.AreEqual(0, component.FindAll(".bit-srb-sbx").Count);
    }

    [TestMethod]
    public void BitSearchBoxSearchButtonTemplateShouldKeepTheAriaLabelEvenWithASearchButtonText()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.ShowSearchButton, true);
            parameters.Add(p => p.SearchButtonText, "Search");
            parameters.Add(p => p.SearchButtonAriaLabel, "Run the search");
            parameters.Add(p => p.SearchButtonTemplate, "<i class='custom-icon'></i>");
        });

        // The template replaces the visible label, so without the aria-label the button would have no name.
        var button = component.Find(".bit-srb-sbn");

        Assert.AreEqual("Run the search", button.GetAttribute("aria-label"));
        Assert.AreEqual("Run the search", button.GetAttribute("title"));
    }

    [TestMethod]
    public void BitSearchBoxCalloutShouldCarryOnlyItsOwnStyle()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.Style, "--bit-SearchBox-item-color: red; margin: 4px");
            parameters.Add(p => p.Styles, new BitSearchBoxClassStyles
            {
                Root = "--bit-SearchBox-callout-background:#222;padding:2px",
                Callout = "--bit-SearchBox-item-color:blue;"
            });
        });

        // The callout renders outside the root and is relocated to the body while it is open, but the public
        // variables set on the component are no longer copied onto it: Callouts.ts carries what the root
        // declares into the popup, so its inline style is only what was written for the callout itself.
        Assert.AreEqual("--bit-SearchBox-item-color:blue;", component.Find(".bit-srb-cal").GetAttribute("style"));

        // ... and the root keeps everything it was given.
        var root = component.Find(".bit-srb").GetAttribute("style");
        Assert.IsNotNull(root);
        StringAssert.Contains(root, "--bit-SearchBox-item-color: red");
        StringAssert.Contains(root, "margin: 4px");
        StringAssert.Contains(root, "--bit-SearchBox-callout-background:#222");
        StringAssert.Contains(root, "padding:2px");
    }

    [TestMethod]
    public void BitSearchBoxShouldNameItsRootWhenItTogglesTheCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.Style, "--bit-SearchBox-item-color: red");
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        // The root is what Callouts.ts copies into the chain it relocates the callout into, which is how the
        // public variables of the instance still reach the suggest list once it sits under the body. The
        // component waits for the list to render before it positions it, so the call comes a moment later.
        var rootId = component.Find(".bit-srb").Id;

        Assert.IsFalse(string.IsNullOrEmpty(rootId));

        component.WaitForAssertion(() =>
        {
            var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
            Assert.AreEqual(rootId, toggle.Arguments[^2]);
        });
    }

    [TestMethod]
    public void BitSearchBoxOverlayShouldBeHiddenFromAssistiveTechnologies()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.SuggestItems, Fruits));

        Assert.AreEqual("true", component.Find(".bit-srb-ovl").GetAttribute("aria-hidden"));
    }

    #endregion
    #region disabled, base parameters & lifecycle

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitSearchBoxShouldPairTheDisabledAttributesOfItsControls(bool disabled)
    {
        // A native control rendered disabled writes disabled and aria-disabled both, so :disabled and
        // [aria-disabled="true"] each find it - the input and both of its buttons alike - and the root says so once.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Value, "bit");
            parameters.Add(p => p.Disabled, disabled);
            parameters.Add(p => p.ShowSearchButton, true);
        });

        Assert.AreEqual(disabled, component.Find(".bit-srb").ClassList.Contains("bit-dis"));

        foreach (var selector in new[] { ".bit-srb-inp", ".bit-srb-cbt", ".bit-srb-sbn" })
        {
            var control = component.Find(selector);

            Assert.AreEqual(disabled, control.HasAttribute("disabled"), selector);
            Assert.AreEqual(disabled ? "true" : null, control.GetAttribute("aria-disabled"), selector);
        }
    }

    [TestMethod]
    public void BitSearchBoxShouldKeepThePagesAriaDisabledOnTheInputWhileEnabled()
    {
        // The input writes its own aria-disabled after the splat of the InputHtmlAttributes, so the value the page
        // wrote there is carried over rather than overwritten with the parameter's null.
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-disabled", "true" } });
        });

        var input = component.Find(".bit-srb-inp");

        Assert.IsFalse(input.HasAttribute("disabled"));
        Assert.AreEqual("true", input.GetAttribute("aria-disabled"));
    }

    [TestMethod,
        DataRow(true, 0),
        DataRow(false, 1)
    ]
    public void BitSearchBoxShouldDropTheSplattedActivationHandlersWhileDisabled(bool disabled, int expected)
    {
        // A screen reader activates what it announces by dispatching a click, which pointer-events: none does not
        // stop, so a disabled search box drops the page's handlers of the activating events (see
        // BitComponentBase.DisabledAwareHtmlAttributes) rather than running them for a state it announces as unavailable.
        var clicks = 0;

        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitSearchBox>(0);
            builder.AddAttribute(1, nameof(BitSearchBox.Disabled), disabled);
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++));
            builder.CloseComponent();
        });

        try
        {
            component.Find(".bit-srb").Click();
        }
        catch (MissingEventHandlerException) { }

        Assert.AreEqual(expected, clicks);
    }

    [TestMethod]
    public void BitSearchBoxShouldRaiseTheClickAndFocusCallbacks()
    {
        var clicks = 0;
        var focuses = 0;
        var focusIns = 0;
        var focusOuts = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.OnClick, () => clicks++);
            parameters.Add(p => p.OnFocus, () => focuses++);
            parameters.Add(p => p.OnFocusIn, () => focusIns++);
            parameters.Add(p => p.OnFocusOut, () => focusOuts++);
        });

        var input = component.Find(".bit-srb-inp");

        input.Click();
        input.Focus();
        input.FocusIn();
        input.FocusOut();

        Assert.AreEqual(1, clicks);
        Assert.AreEqual(1, focuses);
        Assert.AreEqual(1, focusIns);
        Assert.AreEqual(1, focusOuts);
    }

    [TestMethod]
    public void BitSearchBoxShouldNotRaiseTheClickAndFocusCallbacksWhileDisabled()
    {
        var clicks = 0;
        var focuses = 0;
        var focusIns = 0;
        var focusOuts = 0;
        var keyUps = 0;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.OnClick, () => clicks++);
            parameters.Add(p => p.OnFocus, () => focuses++);
            parameters.Add(p => p.OnFocusIn, () => focusIns++);
            parameters.Add(p => p.OnFocusOut, () => focusOuts++);
            parameters.Add(p => p.OnKeyUp, () => keyUps++);
        });

        var input = component.Find(".bit-srb-inp");

        input.Click();
        input.Focus();
        input.FocusIn();
        input.FocusOut();
        input.KeyUp(new KeyboardEventArgs { Key = "a" });

        Assert.AreEqual(0, clicks);
        Assert.AreEqual(0, focuses);
        Assert.AreEqual(0, focusIns);
        Assert.AreEqual(0, focusOuts);
        Assert.AreEqual(0, keyUps);
        Assert.IsFalse(component.Find(".bit-srb").ClassList.Contains("bit-srb-foc"));
    }

    [TestMethod]
    public void BitSearchBoxIconClickShouldFocusTheInput()
    {
        // The icon sits inside the field and advertises a text cursor, so clicking it has to put the caret in the
        // input the same way clicking the empty space of the field does.
        var component = RenderComponent<BitSearchBox>();

        component.Find(".bit-srb-iwp").Click();

        var focuses = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(1, focuses.Count);
        Assert.AreEqual(component.Instance.InputElement.Id, ((ElementReference)focuses[0].Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitSearchBoxIconClickShouldNotFocusADisabledInput()
    {
        var component = RenderComponent<BitSearchBox>(parameters => parameters.Add(p => p.Disabled, true));

        component.Find(".bit-srb-iwp").Click();

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitSearchBoxShouldMarkTheFocusedState()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Classes, new BitSearchBoxClassStyles { Focused = "custom-focused" });
            parameters.Add(p => p.Styles, new BitSearchBoxClassStyles { Root = "padding: 2px;", Focused = "color: red;" });
        });

        var root = component.Find(".bit-srb");

        Assert.IsFalse(root.ClassList.Contains("bit-srb-foc"));
        Assert.IsFalse(root.ClassList.Contains("custom-focused"));
        Assert.IsFalse((root.GetAttribute("style") ?? string.Empty).Contains("color: red;"));
        Assert.IsFalse(root.HasAttribute("data-bit-popup-style"));

        component.Find(".bit-srb-inp").FocusIn();

        root = component.Find(".bit-srb");

        Assert.IsTrue(root.ClassList.Contains("bit-srb-foc"));
        Assert.IsTrue(root.ClassList.Contains("custom-focused"));
        StringAssert.Contains(root.GetAttribute("style"), "color: red;");

        // The style of a passing state never reaches the popup: while it is applied, the root publishes the style it
        // has without it for the callout chain to copy instead.
        var popupStyle = root.GetAttribute("data-bit-popup-style");

        Assert.IsNotNull(popupStyle);
        StringAssert.Contains(popupStyle, "padding: 2px;");
        StringAssert.Contains(popupStyle, "margin: 1px;");
        Assert.IsFalse(popupStyle.Contains("color: red;"));

        component.Find(".bit-srb-inp").FocusOut();

        root = component.Find(".bit-srb");

        Assert.IsFalse(root.ClassList.Contains("bit-srb-foc"));
        Assert.IsFalse(root.ClassList.Contains("custom-focused"));
        Assert.IsFalse(root.HasAttribute("data-bit-popup-style"));
    }

    [TestMethod]
    public void BitSearchBoxWithoutImmediateShouldCommitOnChangeOnly()
    {
        string? value = null;

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-srb-inp").Input("bit");

        Assert.IsNull(value);

        component.Find(".bit-srb-inp").Change("bit");

        Assert.AreEqual("bit", value);
    }

    [TestMethod]
    public void BitSearchBoxWithImmediateShouldCommitOnEveryInput()
    {
        var values = new List<string?>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.OnChange, v => values.Add(v));
        });

        component.Find(".bit-srb-inp").Input("b");
        component.Find(".bit-srb-inp").Input("bi");

        CollectionAssert.AreEqual(new List<string?> { "b", "bi" }, values);
    }

    [TestMethod]
    public void BitSearchBoxWithImmediateShouldNotCommitTheSameTextAgainOnBlur()
    {
        var changedValues = new List<string?>();
        var changes = new List<string?>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ValueChanged, v => changedValues.Add(v));
            parameters.Add(p => p.OnChange, v => changes.Add(v));
        });

        component.Find(".bit-srb-inp").Input("bit");

        // The change event the browser raises as the field loses focus carries the text the input event committed.
        component.Find(".bit-srb-inp").Change("bit");

        CollectionAssert.AreEqual(new List<string?> { "bit" }, changedValues);
        CollectionAssert.AreEqual(new List<string?> { "bit" }, changes);
    }

    [TestMethod]
    public void BitSearchBoxWithoutImmediateShouldReportEveryChangeEvent()
    {
        var changes = new List<string?>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.OnChange, v => changes.Add(v));
        });

        component.Find(".bit-srb-inp").Change("bit");

        // Without Immediate the change event is the only word of an edit there is, so it is reported whatever it carries.
        component.Find(".bit-srb-inp").Change("bit");

        CollectionAssert.AreEqual(new List<string?> { "bit", "bit" }, changes);
    }

    [TestMethod]
    public async Task BitSearchBoxShouldNotPutTheClearedTextBackFromADebouncedInputOnceTheFieldWasLeft()
    {
        var values = new List<string?>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 60_000);
            parameters.Add(p => p.ValueChanged, v => values.Add(v));
        });

        var typing = component.Find(".bit-srb-inp").InputAsync(new ChangeEventArgs { Value = "bit" });

        // The change event raised on blur commits the text the keystroke is still waiting to, and drops the keystroke.
        component.Find(".bit-srb-inp").Change("bit");

        component.Find(".bit-srb-cbt").Click();

        // Only a dropped keystroke ends before its minute is up, and a kept one would put "bit" back once it is.
        await typing.WaitAsync(TimeSpan.FromSeconds(10));

        CollectionAssert.AreEqual(new List<string?> { "bit", null }, values);
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public async Task BitSearchBoxShouldNotPutTheClearedTextBackFromADebouncedInput()
    {
        var values = new List<string?>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 60_000);
            parameters.Add(p => p.ValueChanged, v => values.Add(v));
        });

        var typing = component.Find(".bit-srb-inp").InputAsync(new ChangeEventArgs { Value = "bit" });

        // The press on the clear button leaves the focus in the field, so no change event comes before the click.
        component.Find(".bit-srb-cbt").Click();

        await typing.WaitAsync(TimeSpan.FromSeconds(10));

        // Nothing was ever committed, so the clearing moved nothing either.
        Assert.AreEqual(0, values.Count);
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitSearchBoxClearButtonShouldLeaveTheFocusInTheField()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "bit");
        });

        // Taking the focus on the press would blur the field, and the commit of the change event raised for it can
        // re-render the app between the press and the click.
        Assert.IsTrue(component.Find(".bit-srb-cbt").Attributes.Any(a => a.Name.Equals("blazor:onmousedown:preventDefault", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void BitSearchBoxShouldRefuseTheTypedTextOfAOneWayBoundValue()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Value, "bit");
        });

        component.Find(".bit-srb-inp").Input("blazor");
        component.Find(".bit-srb-inp").Change("blazor");

        Assert.AreEqual("bit", component.Instance.Value);
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, ""),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitSearchBoxShouldRespectVisibility(BitVisibility visibility, string expectedStyle)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-srb").GetAttribute("style") ?? string.Empty;

        if (expectedStyle.HasValue())
        {
            StringAssert.Contains(style, expectedStyle);
        }
        else
        {
            Assert.AreEqual(string.Empty, style);
        }
    }

    [TestMethod]
    public void BitSearchBoxShouldRenderTheBaseParametersOnItsRoot()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Id, "search-id");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.TabIndex, "4");
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { { "data-test", "search" } });
        });

        var root = component.Find(".bit-srb");

        Assert.AreEqual("search-id", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.AreEqual("search", root.GetAttribute("data-test"));
        Assert.AreEqual("4", component.Find(".bit-srb-inp").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitSearchBoxShouldRenderTheNameAndTheAutoFocusOnTheInput()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Name, "q");
            parameters.Add(p => p.AutoFocus, true);
        });

        var input = component.Find(".bit-srb-inp");

        Assert.AreEqual("q", input.GetAttribute("name"));
        Assert.IsTrue(input.HasAttribute("autofocus"));
        Assert.AreEqual("text", input.GetAttribute("type"));
    }

    [TestMethod]
    public void BitSearchBoxShouldSetUpTheKeyboardGuardOfItsInputOnce()
    {
        var component = RenderComponent<BitSearchBox>();

        var setups = Context.JSInterop.Invocations["BitBlazorUI.SearchBox.setupInput"];

        Assert.AreEqual(1, setups.Count);
        Assert.AreEqual(component.Instance.InputElement.Id, ((ElementReference)setups[0].Arguments[0]!).Id);

        component.Render();

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.setupInput"].Count);
    }

    [TestMethod]
    public async Task BitSearchBoxShouldTearDownTheCalloutAndTheShortcutOnDispose()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.FocusShortcut, "Control+K");
        });

        var calloutId = component.Find(".bit-srb-cal").Id;
        var inputId = component.Find(".bit-srb-inp").Id;

        await component.Instance.DisposeAsync();

        // The shortcut listens on the document, so it would outlive the component unless it is taken off, and the
        // callout may still be relocated under the body.
        var unregistrations = Context.JSInterop.Invocations["BitBlazorUI.SearchBox.unregisterShortcut"];
        var clears = Context.JSInterop.Invocations["BitBlazorUI.Callouts.clear"];

        Assert.AreEqual(1, unregistrations.Count);
        Assert.AreEqual(inputId, unregistrations[0].Arguments[0]);
        Assert.AreEqual(1, clears.Count);
        Assert.AreEqual(calloutId, clears[0].Arguments[0]);
    }

    [TestMethod]
    public async Task BitSearchBoxDisposeShouldKeepItsDotNetReferenceUntilTheCalloutIsCleared()
    {
        // The script answers later, the way it does in a browser: until the callout is cleared a click outside of it
        // still calls back through the reference it was opened with.
        var clear = Context.JSInterop.SetupVoid("BitBlazorUI.Callouts.clear", _ => true);

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        component.WaitForAssertion(() => Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Callouts.toggle")));

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        var reference = (DotNetObjectReference<BitSearchBox>)toggle.Arguments[0]!;
        var searchBox = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        // The disposal is dispatched to the renderer, which may still be busy with the input's debounced work, so
        // the teardown does not necessarily reach the clear before DisposeComponentsAsync returns.
        component.WaitForAssertion(() => Assert.HasCount(1, clear.Invocations));
        Assert.AreSame(searchBox, reference.Value);

        clear.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitSearchBoxShouldIgnoreACloseItsCalloutSendsWhileItIsBeingDisposed()
    {
        // An outer callout cleared as it goes away along with the search box dismisses the suggestions too, through
        // the reference that is alive until the teardown returns - which is no toggle of them to report.
        var clear = Context.JSInterop.SetupVoid("BitBlazorUI.Callouts.clear", _ => true);
        var toggles = new List<bool>();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.OnSuggestItemsToggle, (bool open) => toggles.Add(open));
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        component.WaitForAssertion(() => CollectionAssert.Contains(toggles, true));

        var searchBox = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        await component.InvokeAsync(() => searchBox._CloseCalloutBeforeAnotherCalloutIsOpened());

        clear.SetVoidResult();
        await disposal;

        CollectionAssert.DoesNotContain(toggles, false);
    }

    [TestMethod]
    public async Task BitSearchBoxWithoutAFocusShortcutShouldNotUnregisterOneOnDispose()
    {
        var component = RenderComponent<BitSearchBox>();

        await component.Instance.DisposeAsync();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.SearchBox.unregisterShortcut"].Count);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitSearchBoxShouldHandFixedCalloutWidthToTheCallout(bool fixedCalloutWidth)
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
            parameters.Add(p => p.FixedCalloutWidth, fixedCalloutWidth);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        component.WaitForAssertion(() =>
        {
            var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

            // The callout always takes the width of the component; whether it is held at exactly that width is the
            // parameter's.
            Assert.AreEqual(true, toggle.Arguments[14]);
            Assert.AreEqual(fixedCalloutWidth, toggle.Arguments[15]);
        });
    }

    [TestMethod]
    public void BitSearchBoxShouldHandTheDirectionItNamesToTheCallout()
    {
        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").Input("apple");

        OpenTheCallout(component);

        component.WaitForAssertion(() =>
        {
            var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

            Assert.AreEqual(true, toggle.Arguments[9]);
        });
    }

    [TestMethod]
    public void BitSearchBoxShouldDropACalloutToggleCancelledAsTheCircuitGoesAway()
    {
        // A keystroke starts a search nobody awaits, and the circuit can go away while it is opening the list: the call
        // into JS is then cancelled, which is no failure for the renderer to report.
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", _ => true).SetCanceled();

        var component = RenderComponent<BitSearchBox>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSuggestTriggerChars, 1);
            parameters.Add(p => p.SuggestItems, Fruits);
        });

        component.Find(".bit-srb-inp").FocusIn();
        component.Find(".bit-srb-inp").Input("apple");

        // A cancelled toggle renders nothing after it, so it is waited for rather than a render - on the dispatcher, which
        // the search runs on, so it has also run what the cancelled call left it to do by the time it is seen.
        Assert.IsTrue(System.Threading.SpinWait.SpinUntil(
            () => Renderer.Dispatcher.InvokeAsync(() => Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Callouts.toggle")).GetAwaiter().GetResult(),
            TimeSpan.FromSeconds(5)));

        Assert.IsFalse(Renderer.UnhandledException.IsCompleted);
    }

    #endregion
}
