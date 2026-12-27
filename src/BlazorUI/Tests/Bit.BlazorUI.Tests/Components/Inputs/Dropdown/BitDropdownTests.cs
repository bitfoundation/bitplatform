using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using AngleSharp.Dom;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Inputs.Dropdown;

[TestClass]
public class BitDropdownTests : BunitTestContext
{
    private string? _bitDropdownValue;
    private IEnumerable<string?>? _bitDropdownValues;

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownTest(bool isEnabled)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitDropdown = component.Find(".bit-drp");

        if (isEnabled)
        {
            Assert.IsFalse(bitDropdown.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(bitDropdown.ClassList.Contains("bit-dis"));
        }
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void ResponsiveDropdownShouldTakeCorrectClassNameAndRenderElements(bool isResponsiveModeEnabled)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Responsive, isResponsiveModeEnabled);
            parameters.Add(p => p.Label, "Fruits");
            parameters.Add(p => p.ResponsiveCloseButtonAriaLabel, "Schließen");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual(isResponsiveModeEnabled, component.Find(".bit-drp-cal").ClassList.Contains("bit-drp-res"));
        Assert.AreEqual(isResponsiveModeEnabled ? 1 : 0, component.FindAll(".bit-drp-rlc").Count);

        // Whether the callout opens as a panel on a narrow screen is the script's decision, made from the mode it is
        // handed with every toggle.
        component.Find(".bit-drp-wrp").Click();

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        Assert.AreEqual((int)(isResponsiveModeEnabled ? BitResponsiveMode.Panel : BitResponsiveMode.None), toggle.Arguments[7]);

        if (isResponsiveModeEnabled is false) return;

        // The panel repeats the label and offers a close button of its own, named as asked, which dismisses it.
        Assert.AreEqual("Fruits", component.Find(".bit-drp-rlc > label").TextContent.Trim());

        var close = component.Find(".bit-drp-cls");
        Assert.AreEqual("Schließen", close.GetAttribute("aria-label"));
        Assert.AreEqual("Schließen", close.GetAttribute("title"));

        close.Click();

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(null),
      DataRow("BitDrop")
    ]
    public void ResponsiveDropdownShouldRenderLabel(string labelFragment)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Label, labelFragment);
        });

        if (string.IsNullOrEmpty(labelFragment))
        {
            Assert.Throws<ElementNotFoundException>(() => component.Find(".bit-drp-rlc > label"));
        }
        else
        {
            Assert.AreEqual(labelFragment, component.Find(".bit-drp-rlc > label").InnerHtml);
        }
    }

    [TestMethod,
      DataRow(null),
      DataRow("<div>This is labelFragment</div>"),
    ]
    public void ResponsiveDropdownShouldRenderLabelFragment(string labelFragment)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);

            if (string.IsNullOrEmpty(labelFragment) is false)
            {
                parameters.Add(p => p.LabelTemplate, labelFragment);
            }
        });

        if (string.IsNullOrEmpty(labelFragment))
        {
            Assert.Throws<ElementNotFoundException>(() => component.Find(".bit-drp-rlc > label"));
        }
        else
        {
            var labelChild = component.Find(".bit-drp-rlc > :first-child");
            labelChild.MarkupMatches(labelFragment);
        }
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownOnClickShouldWorkCorrect(bool isEnabled)
    {
        var clicked = false;
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnClick, () => clicked = true);
        });

        var wrapper = component.Find(".bit-drp-wrp");
        wrapper.Click();

        Assert.AreEqual(isEnabled, clicked);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownIsMultiSelectShouldWorkCorrect(bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var isOpen = true;

        var items = BitDropdownTests.GetDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
        });

        var bitDropdown = component.Find(".bit-drp");

        if (isMultiSelect)
        {
            Assert.AreEqual(items.FindAll(i => i.ItemType == BitDropdownItemType.Normal).Count, component.FindAll(".bit-drp-iwr").Count);
        }
        else
        {
            Assert.Throws<ElementNotFoundException>(() => component.Find(".bit-drp-iwr"));
        }
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownItemsShouldRenderCorrect(bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var isOpen = true;
        var items = BitDropdownTests.GetDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.IsOpenChanged, v => isOpen = v);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
        });

        Assert.AreEqual(items.FindAll(i => i.ItemType == BitDropdownItemType.Header).Count, component.FindAll(".bit-drp-ihd").Count);
        Assert.AreEqual(items.FindAll(i => i.ItemType == BitDropdownItemType.Divider).Count, component.FindAll(".bit-drp-sep").Count);

        if (isMultiSelect)
        {
            Assert.AreEqual(items.FindAll(i => i.ItemType == BitDropdownItemType.Normal).Count, component.FindAll(".bit-drp-iwr").Count);
        }
        else
        {
            Assert.AreEqual(items.FindAll(i => i.ItemType == BitDropdownItemType.Normal).Count, component.FindAll(".bit-drp-itm").Count);
        }
    }

    [TestMethod,
      DataRow("f-ban"),
      DataRow("f-app")
    ]
    public void BitDropdownTextWithDefaultValueShouldInitCorrect(string defaultValue)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        var textSpan = component.Find(".bit-drp-tdp");
        var expectedText = items?.Find(i => i.Value == defaultValue && i.ItemType == BitDropdownItemType.Normal)?.Text;

        Assert.AreEqual(expectedText, textSpan.TextContent);
    }

    [TestMethod,
      DataRow("f-ban"),
      DataRow("f-app,f-ban")
    ]
    public void BitDropdownTextWithDefaultValuesShouldInitCorrect(string defaultValues)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetDropdownItems();
        var defaultSelectedMultipleValueList = defaultValues.Split(",").ToArray();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.DefaultValues, defaultSelectedMultipleValueList);
        });

        var textSpan = component.Find(".bit-drp-tdp");
        var defaultSelectedItems = component.Instance.SelectedItems.ToList();
        var expectedText = "";

        defaultSelectedItems.ForEach(i =>
        {
            if (expectedText.HasValue())
            {
                expectedText += component.Instance.MultiSelectDelimiter;
            }

            expectedText += i.Text;
        });

        Assert.AreEqual(expectedText, textSpan.TextContent);
    }

    [TestMethod,
      DataRow("f-ban", "f-app"),
      DataRow("f-app", null)
    ]
    public void BitDropdownTextWithValueShouldInitCorrect(string value, string defaultValue)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValue, defaultValue);
            parameters.Add(p => p.Value, value);
        });

        var textSpan = component.Find(".bit-drp-tdp");
        var expectedText = items?.Find(i => i.Value == value && i.ItemType == BitDropdownItemType.Normal)?.Text;

        Assert.AreEqual(expectedText, textSpan.TextContent);
    }

    [TestMethod,
      DataRow("f-ban", "f-app,f-ban"),
      DataRow("f-app,f-ban", "f-ban")
    ]
    public void BitDropdownTextWithValuesAndDefaultValuesShouldInitCorrect(string defaultValues, string values)
    {
        var items = GetDropdownItems();
        var defaultSelectedMultipleValueList = defaultValues.Split(",").ToArray();
        var selectedMultipleValueList = values.Split(",").ToArray();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.DefaultValues, defaultSelectedMultipleValueList);
            parameters.Add(p => p.Values, selectedMultipleValueList);
        });

        var textSpan = component.Find(".bit-drp-tdp");
        var selectedItems = component.Instance.SelectedItems.ToList();
        var expectedText = new StringBuilder();

        selectedItems.ForEach(i =>
        {
            if (expectedText.Length > 0)
            {
                expectedText.Append(component.Instance.MultiSelectDelimiter);
            }

            expectedText.Append(i.Text);
        });

        Assert.AreEqual(expectedText.ToString(), textSpan.TextContent);
    }

    [TestMethod,
      DataRow(null, "f-app,f-ban", true, "Select options"),
      DataRow(null, null, true, "Select options"),
      DataRow("f-ban", null, false, "Select option"),
      DataRow(null, null, false, "Select option")
    ]
    public void BitDropdownPlaceholderShouldWorkCorrect(string value, string values, bool isMultiSelect, string placeholder)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var selectedMultipleValueList = values is not null ? values.Split(",").ToArray() : Array.Empty<string>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
            parameters.Add(p => p.Values, selectedMultipleValueList);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Placeholder, placeholder);
        });

        var targetSpan = component.Find(".bit-drp-tdp");
        var expectedText = new StringBuilder();

        if (isMultiSelect)
        {
            if (values is not null)
            {
                var selectedItems = items.FindAll(i => selectedMultipleValueList.Contains(i.Value) && i.ItemType == BitDropdownItemType.Normal);
                selectedItems.ForEach(item =>
                {
                    if (expectedText.Length > 0)
                    {
                        expectedText.Append(component.Instance.MultiSelectDelimiter);
                    }

                    expectedText.Append(item.Text);
                });
            }
            else
            {
                expectedText.Append(placeholder);
            }
        }
        else
        {
            if (value is not null)
            {
                expectedText.Append(items?.Find(i => i.Value == value)?.Text);
            }
            else
            {
                expectedText.Append(placeholder);
            }
        }

        Assert.AreEqual(expectedText.ToString(), targetSpan.TextContent);
    }

    [TestMethod,
        DataRow("Drop down"),
        DataRow(null)
    ]
    public void BitDropdownLabelShouldWorkCorrect(string label)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Label, label);
        });

        if (label is not null)
        {
            Assert.AreEqual(label, component.Find("label").InnerHtml);
        }
        else
        {
            Assert.Throws<ElementNotFoundException>(() => component.Find("label"));
        }
    }

    [TestMethod,
        DataRow("<div>This is labelFragment</div>")
    ]
    public void BitDropdownLabelFragmentTest(string labelFragment)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.LabelTemplate, labelFragment);
        });

        var drpLabelChild = component.Find("div > label > :first-child");
        drpLabelChild.MarkupMatches(labelFragment);
    }

    [TestMethod,
        DataRow("Drop Down"),
        DataRow(null)
    ]
    public void BitDropdownTitleTest(string title)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Title, title);
        });

        var drpWrapper = component.Find(".bit-drp-wrp");

        Assert.AreEqual(title, drpWrapper.GetAttribute("title"));
    }

    [TestMethod,
        DataRow(true, "f-app"),
        DataRow(false, "f-app"),
    ]
    public void BitDropdownNotifyOnReselectShouldWorkCorrect(bool notifyOnReselect, string defaultValue)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var items = BitDropdownTests.GetShortDropdownItems();
        var itemSelected = false;
        var isOpen = true;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.IsOpenChanged, v => isOpen = v);
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Reselectable, notifyOnReselect);
            parameters.Add(p => p.DefaultValue, defaultValue);
            parameters.Add(p => p.OnSelectItem, () => itemSelected = true);
        });

        var selectedItem = component.Find(".bit-drp-sel");
        selectedItem.Click();

        Assert.AreEqual(notifyOnReselect, itemSelected);
    }

    [TestMethod,
        DataRow(true, true),
        DataRow(false, true),

        DataRow(true, false),
        DataRow(false, false)
    ]
    public void BitDropdownEnableItemSelectionShouldWorkCorrect(bool itemIsEnabled, bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var itemsSelected = 0;
        var valuesChanged = 0;
        var isOpen = true;

        var items = new List<BitDropdownItem<string>>()
        {
            new() { Value = "Apple", Text = "f-app", IsDisabled = itemIsEnabled is false },
            new() { Value = "Banana", Text = "f-ban", IsDisabled = itemIsEnabled is false }
        };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.IsOpenChanged, v => isOpen = v);
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
            parameters.Add(p => p.OnSelectItem, () => itemsSelected++);
            parameters.Add(p => p.OnValuesChange, () => valuesChanged++);
        });

        if (isMultiSelect)
        {
            var drpItems = component.FindAll(".bit-drp-iwr");
            drpItems[0].GetElementsByTagName("button").First().Click();
            drpItems[1].GetElementsByTagName("button").First().Click();
            var expectedResult = itemIsEnabled ? 2 : 0;
            Assert.AreEqual(expectedResult, itemsSelected);
            Assert.AreEqual(expectedResult, valuesChanged);
        }
        else
        {
            var drpItems = component.FindAll(".bit-drp-itm");
            drpItems[0].Click();
            var expectedResult = itemIsEnabled ? 1 : 0;
            Assert.AreEqual(expectedResult, itemsSelected);
            // Values only exists in multi select mode, so OnValuesChange stays quiet here.
            Assert.AreEqual(0, valuesChanged);
        }
    }

    [TestMethod,
        DataRow("f-ban"),
        DataRow("f-ora"),
        DataRow("v-bro")
    ]
    public void BitDropdownTwoWayBoundWithCustomHandlerShouldWorkCorrect(string value)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        _bitDropdownValue = value;
        var isOpen = true;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.IsOpenChanged, v => isOpen = v);
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Value, _bitDropdownValue);
            parameters.Add(p => p.ValueChanged, HandleValueChanged);
        });

        var drpItems = component.FindAll(".bit-drp-itm");
        drpItems[3].Click();

        var expectedValue = items[3].Value;

        Assert.AreEqual(expectedValue, _bitDropdownValue);
    }

    [TestMethod,
        DataRow("f-ban,v-bro"),
        DataRow("f-ora")
    ]
    public void BitDropdownMultiSelectTwoWayBoundWithCustomHandlerShouldWorkCorrect(string values)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        var isOpen = true;

        _bitDropdownValues = [.. values.Split(",")];
        var initialValuesCount = _bitDropdownValues.Count();
        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, isOpen);
            parameters.Add(p => p.IsOpenChanged, v => isOpen = v);
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Values, _bitDropdownValues);
            parameters.Add(p => p.ValuesChanged, HandleValuesChanged);
        });

        var drpItems = component.FindAll(".bit-drp-iwr");
        drpItems[3].Children[0].Children[0].Click();

        int expectedResult;
        if (values.Contains(items[3].Value!))
        {
            expectedResult = initialValuesCount - 1;
        }
        else
        {
            expectedResult = initialValuesCount + 1;
        }

        Assert.AreEqual(expectedResult, _bitDropdownValues.Count());
    }

    [TestMethod,
        DataRow(null),
        DataRow("f-ora")
    ]
    public void BitDropdownValidationFormTest(string value)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdownValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.IsMultiSelect, false);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.TestModel, new BitDropdownTestModel { Value = value });
        });

        var isValid = value.HasValue();

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isValid ? 1 : 0, component.Instance.ValidCount);
        Assert.AreEqual(isValid ? 0 : 1, component.Instance.InvalidCount);

        if (isValid is false)
        {
            // open dropdown
            var drp = component.Find(".bit-drp-wrp");
            drp.Click();

            // select item
            var drpItems = component.FindAll(".bit-drp-itm");
            drpItems[0].Click();

            form.Submit();

            Assert.AreEqual(1, component.Instance.ValidCount);
            Assert.AreEqual(1, component.Instance.InvalidCount);
            Assert.AreEqual(component.Instance.ValidCount, component.Instance.InvalidCount);
        }
    }

    [TestMethod,
        DataRow(null),
        DataRow("f-ban,v-bro"),
        DataRow("f-ora")
    ]
    public void BitDropdownMultiSelectValidationFormTest(string values)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        _bitDropdownValues = values.HasValue() ? values.Split(",").ToArray() : null;
        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdownMultiSelectValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.IsMultiSelect, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.TestModel, new BitDropdownMultiSelectTestModel { Values = _bitDropdownValues });
        });

        var isValid = (_bitDropdownValues?.Count() ?? 0) == 2;

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isValid ? 1 : 0, component.Instance.ValidCount);
        Assert.AreEqual(isValid ? 0 : 1, component.Instance.InvalidCount);

        if (isValid is false)
        {
            // open dropdown
            var drp = component.Find(".bit-drp-wrp");
            drp.Click();

            // select as many items as the model asks for: exactly two.
            var missing = 2 - (_bitDropdownValues?.Count() ?? 0);
            for (var i = 0; i < missing; i++)
            {
                component.FindAll(".bit-drp-iwr button")[i].Click();
            }

            form.Submit();

            Assert.AreEqual(1, component.Instance.ValidCount);
            Assert.AreEqual(1, component.Instance.InvalidCount);
        }
    }

    [TestMethod,
        DataRow(null),
        DataRow("f-ora")
    ]
    public void BitDropdownValidationInvalidHtmlAttributeTest(string value)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdownValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.IsMultiSelect, false);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.TestModel, new BitDropdownTestModel { Value = value });
        });

        var isInvalid = value.HasNoValue();

        var selectTag = component.Find("select");
        Assert.IsFalse(selectTag.HasAttribute("aria-invalid"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isInvalid, selectTag.HasAttribute("aria-invalid"));
        if (selectTag.HasAttribute("aria-invalid"))
        {
            Assert.AreEqual("true", selectTag.GetAttribute("aria-invalid"));
        }

        if (isInvalid)
        {
            // open dropdown
            var drp = component.Find(".bit-drp-wrp");
            drp.Click();

            // select item
            var drpItems = component.FindAll(".bit-drp-itm");
            drpItems[0].Click();

            Assert.IsFalse(selectTag.HasAttribute("aria-invalid"));
        }
    }

    [TestMethod,
        DataRow(null),
        DataRow("f-ban,v-bro"),
        DataRow("f-ora")
    ]
    public void BitDropdownMultiSelectValidationInvalidHtmlAttributeTest(string values)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        _bitDropdownValues = values.HasValue() ? values.Split(",").ToArray() : null;
        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdownMultiSelectValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.IsMultiSelect, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.TestModel, new BitDropdownMultiSelectTestModel { Values = _bitDropdownValues });
        });

        var isInvalid = (_bitDropdownValues?.Count() ?? 0) != 2;

        var selectTag = component.Find("select");
        Assert.IsFalse(selectTag.HasAttribute("aria-invalid"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(selectTag.HasAttribute("aria-invalid"), isInvalid);
        if (selectTag.HasAttribute("aria-invalid"))
        {
            Assert.AreEqual("true", selectTag.GetAttribute("aria-invalid"));
        }

        if (isInvalid)
        {
            // open dropdown
            var drp = component.Find(".bit-drp-wrp");
            drp.Click();

            // select as many items as the model asks for: exactly two.
            var missing = 2 - (_bitDropdownValues?.Count() ?? 0);
            for (var i = 0; i < missing; i++)
            {
                component.FindAll(".bit-drp-iwr button")[i].Click();
            }

            form.Submit();

            Assert.IsFalse(component.Find("select").HasAttribute("aria-invalid"));
        }
    }

    [TestMethod,
        DataRow(null),
        DataRow("f-ora")
    ]
    public void BitDropdownValidationInvalidCssClassTest(string value)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdownValidationTest>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.TestModel, new BitDropdownTestModel { Value = value });
        });

        var isInvalid = value.HasNoValue();

        var bitDropdown = component.Find(".bit-drp");

        Assert.IsFalse(bitDropdown.ClassList.Contains("bit-inv"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(bitDropdown.ClassList.Contains("bit-inv"), isInvalid);

        if (isInvalid)
        {
            // open dropdown
            var drp = component.Find(".bit-drp-wrp");
            drp.Click();

            // select item
            var drpItems = component.FindAll(".bit-drp-itm");
            drpItems[0].Click();
        }

        Assert.IsFalse(bitDropdown.ClassList.Contains("bit-inv"));
    }

    [TestMethod,
        DataRow(true, null),
        DataRow(true, "Search items"),
        DataRow(false, null),
        DataRow(false, "Search items")
    ]
    public void BitDropdownShowSearchBoxTest(bool showSearchBox, string searchBoxPlaceholder)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.ShowSearchBox, showSearchBox);
            parameters.Add(p => p.SearchBoxPlaceholder, searchBoxPlaceholder);
            parameters.Add(p => p.Items, items);
        });

        var bitDropdown = component.Find(".bit-drp-wrp");
        bitDropdown.Click();

        var searchBox = component.FindAll(".bit-drp-cal .bit-drp-sb");
        if (showSearchBox)
        {
            Assert.AreEqual(1, searchBox.Count);

            var searchInput = component.Find(".bit-drp-sin");
            var inputPlaceholder = searchInput.GetAttribute("placeholder");

            Assert.AreEqual(searchBoxPlaceholder, inputPlaceholder);
        }
        else
        {
            Assert.AreEqual(0, searchBox.Count);
        }
    }

    [TestMethod,
        DataRow(null, false),
        DataRow("app", false),
        DataRow(null, true),
        DataRow("app", true)
    ]
    public void BitDropdownSearchItemTest(string search, bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
            parameters.Add(p => p.Items, items);
        });

        var bitDropdown = component.Find(".bit-drp-wrp");
        bitDropdown.Click();

        var drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");

        Assert.AreEqual(items.Count, drpItems.Count);

        var searchInput = component.Find(".bit-drp-sin");
        searchInput.Input(search);

        var itemCount = string.IsNullOrEmpty(search) ? items.Count : items.Count(item => item.Text?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
        // bUnit v2 removed auto-refreshing FindAll collections, so re-query after the DOM changes.
        drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
        Assert.AreEqual(itemCount, drpItems.Count);

        if (string.IsNullOrEmpty(search) is false)
        {
            searchInput.Input(string.Empty);
            drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
            Assert.AreEqual(items.Count, drpItems.Count);
        }
    }

    [TestMethod,
        DataRow(null, false),
        DataRow("app", false),
        DataRow(null, true),
        DataRow("app", true)
    ]
    public void BitDropdownSearchItemOnChangeTest(string search, bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
            parameters.Add(p => p.Items, items);
        });

        var bitDropdown = component.Find(".bit-drp-wrp");
        bitDropdown.Click();

        var drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");

        Assert.AreEqual(items.Count, drpItems.Count);

        var searchInput = component.Find(".bit-drp-sin");

        // Without Immediate, typing (oninput) should not filter the items.
        searchInput.Input(search);
        // bUnit v2 removed auto-refreshing FindAll collections, so re-query after the DOM changes.
        drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
        Assert.AreEqual(items.Count, drpItems.Count);

        // Filtering happens on the change event instead.
        searchInput.Change(search);

        var itemCount = string.IsNullOrEmpty(search) ? items.Count : items.Count(item => item.Text?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
        drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
        Assert.AreEqual(itemCount, drpItems.Count);
    }

    [TestMethod,
        DataRow(null, false),
        DataRow("app", false),
        DataRow(null, true),
        DataRow("app", true)
    ]
    public void BitDropdownComboSearchItemTest(string search, bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
            parameters.Add(p => p.Items, items);
        });

        var bitDropdown = component.Find(".bit-drp-wrp");
        bitDropdown.Click();

        var drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");

        Assert.AreEqual(items.Count, drpItems.Count);

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input(search);

        var itemCount = string.IsNullOrEmpty(search) ? items.Count : items.Count(item => item.Text?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
        // bUnit v2 removed auto-refreshing FindAll collections, so re-query after the DOM changes.
        drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
        Assert.AreEqual(itemCount, drpItems.Count);

        if (string.IsNullOrEmpty(search) is false)
        {
            comboInput.Input(string.Empty);
            drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
            Assert.AreEqual(items.Count, drpItems.Count);
        }
    }

    [TestMethod,
        DataRow(null, false),
        DataRow("app", false),
        DataRow(null, true),
        DataRow("app", true)
    ]
    public void BitDropdownComboSearchItemOnChangeTest(string search, bool isMultiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.MultiSelect, isMultiSelect);
            parameters.Add(p => p.Items, items);
        });

        var bitDropdown = component.Find(".bit-drp-wrp");
        bitDropdown.Click();

        var drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");

        Assert.AreEqual(items.Count, drpItems.Count);

        var comboInput = component.Find(".bit-drp-inp");

        // The non-Immediate combo commits its search on the change event (HandleOnComboChange).
        comboInput.Change(search);

        var itemCount = string.IsNullOrEmpty(search) ? items.Count : items.Count(item => item.Text?.Contains(search, StringComparison.OrdinalIgnoreCase) ?? false);
        // bUnit v2 removed auto-refreshing FindAll collections, so re-query after the DOM changes.
        drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
        Assert.AreEqual(itemCount, drpItems.Count);
    }

    [TestMethod,
        DataRow(false, null, null, false),
        DataRow(false, 3_000_000, null, false),
        DataRow(false, null, 4, false),
        DataRow(false, 3_000_000, 4, false),

        DataRow(true, null, null, false),
        DataRow(true, 3_000_000, null, false),
        DataRow(true, null, 4, false),
        DataRow(true, 3_000_000, 4, false),

        DataRow(false, null, null, true),
        DataRow(false, 3_000_000, null, true),
        DataRow(false, null, 4, true),
        DataRow(false, 3_000_000, 4, true),

        DataRow(true, null, null, true),
        DataRow(true, 3_000_000, null, true),
        DataRow(true, null, 4, true),
        DataRow(true, 3_000_000, 4, true)
    ]
    public void BitDropdownVirtualizeTest(bool virtualize, int? itemSize, int? overscanCount, bool isMultiSelect)
    {
        //https://bunit.dev/docs/test-doubles/emulating-ijsruntime.html#-jsinterop-emulation
        const double viewportHeight = 1_000_000_000;
        var items = GetRangeDropdownItems(500);
        var maxItemCount = 100;

        // To ensure a consistent display structure in the Virtualize component across .NET 10 and .NET 11,
        // we've set the default value of MaxItemCount to 100. This means that even if a higher value is specified,
        // only a maximum of 100 items will be rendered by default.
        AppContext.SetData("Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize.MaxItemCount", maxItemCount);

        // The switch is process-wide, so it is cleared in a finally: a row that fails would otherwise leave the cap of
        // 100 on every Virtualize rendered by the tests that run after it in this process.
        try
        {
            var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
            {
                parameters.Add(p => p.Disabled, false);
                parameters.Add(p => p.Virtualize, virtualize);
                parameters.Add(p => p.MultiSelect, isMultiSelect);
                parameters.Add(p => p.Items, items);

                if (itemSize.HasValue)
                {
                    parameters.Add(p => p.ItemSize, itemSize.Value);
                }

                if (overscanCount.HasValue)
                {
                    parameters.Add(p => p.OverscanCount, overscanCount.Value);
                }
            });

            var bitDropdown = component.Find(".bit-drp-wrp");
            bitDropdown.Click();

            var drpItems = component.FindAll(isMultiSelect ? ".bit-drp-iwr" : ".bit-drp-itm");
            var actualRenderedItemCount = drpItems.Count;

            if (virtualize)
            {
                //When virtualize is true, number of rendered items is greater than number of items shown in the list by "2 * OverScanCount".
                var overscanItemsCount = 2 * component.Instance.OverscanCount;

                maxItemCount += overscanItemsCount;

                var expectedRenderedItemCount = Math.Ceiling((decimal)(viewportHeight / component.Instance.ItemSize)) + overscanItemsCount;
                expectedRenderedItemCount = Math.Min(expectedRenderedItemCount, maxItemCount);

                //When actualRenderedItemCount is smaller than expectedRenderedItemCount, so show all items in viewport then actualRenderedItemCount equals total items count
                if (actualRenderedItemCount < expectedRenderedItemCount)
                {
                    Assert.AreEqual(items.Count, actualRenderedItemCount);
                }
                else
                {
                    Assert.AreEqual(expectedRenderedItemCount, actualRenderedItemCount);
                }
            }
            else
            {
                Assert.AreEqual(items.Count, actualRenderedItemCount);
            }
        }
        finally
        {
            AppContext.SetData("Microsoft.AspNetCore.Components.Web.Virtualization.Virtualize.MaxItemCount", null);
        }
    }

    [TestMethod,
        DataRow("WindowsLogo"),
        DataRow("ChevronUp"),
        DataRow(null)
    ]
    public void BitDropdownCaretDownIconNameTest(string? iconName)
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            if (iconName is not null)
            {
                parameters.Add(p => p.CaretDownIconName, iconName);
            }
        });

        if (iconName is not null)
        {
            Assert.IsTrue(component.Find(".bit-drp-wrp > .bit-drp-icn > i").ClassList.Contains($"bit-icon--{iconName}"));
        }
        else
        {
            Assert.IsTrue(component.Find(".bit-drp-wrp > .bit-drp-icn > i").ClassList.Contains("bit-ico-r90"));
            Assert.IsTrue(component.Find(".bit-drp-wrp > .bit-drp-icn > i").ClassList.Contains("bit-icon--ChevronRight"));
        }
    }

    [TestMethod,
        DataRow("<i>This is CaretDownTemplate</i>"),
        DataRow(null)
    ]
    public void BitDropdownCaretDownTemplateTest(string iconFragment)
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            if (string.IsNullOrEmpty(iconFragment) is false)
            {
                parameters.Add(p => p.CaretDownTemplate, iconFragment);
            }
        });

        if (string.IsNullOrEmpty(iconFragment))
        {
            Assert.IsTrue(component.Find(".bit-drp-wrp > .bit-drp-icn > i").ClassList.Contains("bit-ico-r90"));
            Assert.IsTrue(component.Find(".bit-drp-wrp > .bit-drp-icn > i").ClassList.Contains("bit-icon--ChevronRight"));
        }
        else
        {
            var drpCaretDownChild = component.Find(".bit-drp-wrp > .bit-drp-icn").ChildNodes;
            drpCaretDownChild.MarkupMatches(iconFragment);
        }
    }

    [TestMethod,
        DataRow("WindowsLogo"),
        DataRow("ChevronUp"),
        DataRow(null)
    ]
    public void BitDropdownChipsRemoveIconNameTest(string? iconName)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValues, new[] { "f-app" });

            if (iconName is not null)
            {
                parameters.Add(p => p.ChipsRemoveIconName, iconName);
            }
        });

        var chipIcon = component.Find(".bit-drp-chp > .bit-drp-crb > i");

        if (iconName is not null)
        {
            Assert.IsTrue(chipIcon.ClassList.Contains($"bit-icon--{iconName}"));
        }
        else
        {
            Assert.IsTrue(chipIcon.ClassList.Contains("bit-icon--Cancel"));
        }
    }

    [TestMethod,
        DataRow("WindowsLogo"),
        DataRow("ChevronUp"),
        DataRow(null)
    ]
    public void BitDropdownClearButtonIconNameTest(string? iconName)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.Items, items);

            if (iconName is not null)
            {
                parameters.Add(p => p.ClearButtonIconName, iconName);
            }
        });

        var clearIcon = component.Find(".bit-drp-clr > i");

        if (iconName is not null)
        {
            Assert.IsTrue(clearIcon.ClassList.Contains($"bit-icon--{iconName}"));
        }
        else
        {
            Assert.IsTrue(clearIcon.ClassList.Contains("bit-icon--Cancel"));
        }
    }

    [TestMethod,
        DataRow("WindowsLogo"),
        DataRow("ChevronUp"),
        DataRow(null)
    ]
    public void BitDropdownResponsiveCloseIconNameTest(string? iconName)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Responsive, true);

            if (iconName is not null)
            {
                parameters.Add(p => p.ResponsiveCloseIconName, iconName);
            }
        });

        var closeIcon = component.Find(".bit-drp-cls > span > i");

        if (iconName is not null)
        {
            Assert.IsTrue(closeIcon.ClassList.Contains($"bit-icon--{iconName}"));
        }
        else
        {
            Assert.IsTrue(closeIcon.ClassList.Contains("bit-icon--Cancel"));
        }
    }

    [TestMethod,
        DataRow("WindowsLogo"),
        DataRow("ChevronUp"),
        DataRow(null)
    ]
    public void BitDropdownSearchBoxIconNameTest(string? iconName)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, items);

            if (iconName is not null)
            {
                parameters.Add(p => p.SearchBoxIconName, iconName);
            }
        });

        var searchIcon = component.Find(".bit-drp-sic > i");

        if (iconName is not null)
        {
            Assert.IsTrue(searchIcon.ClassList.Contains($"bit-icon--{iconName}"));
        }
        else
        {
            Assert.IsTrue(searchIcon.ClassList.Contains("bit-icon--Search"));
        }
    }

    [TestMethod,
        DataRow("WindowsLogo"),
        DataRow("ChevronUp"),
        DataRow(null)
    ]
    public void BitDropdownSearchBoxClearIconNameTest(string? iconName)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, items);

            if (iconName is not null)
            {
                parameters.Add(p => p.SearchBoxClearIconName, iconName);
            }
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("app");

        var clearIcon = component.Find(".bit-drp-sbc > span > i");

        if (iconName is not null)
        {
            Assert.IsTrue(clearIcon.ClassList.Contains($"bit-icon--{iconName}"));
        }
        else
        {
            Assert.IsTrue(clearIcon.ClassList.Contains("bit-icon--Cancel"));
        }
    }

    [TestMethod,
        DataRow(BitDir.Rtl),
        DataRow(BitDir.Ltr)
    ]
    public void BitDropdownDirTest(BitDir dir)
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
        });

        var bitDrp = component.Find(".bit-drp");

        if (dir is BitDir.Rtl)
        {
            Assert.IsTrue(bitDrp.ClassList.Contains("bit-rtl"));
        }
        else
        {
            Assert.IsFalse(bitDrp.ClassList.Contains("bit-rtl"));
        }
    }

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-drp-pri")]
    [DataRow(BitColor.Secondary, "bit-drp-sec")]
    [DataRow(BitColor.Tertiary, "bit-drp-ter")]
    [DataRow(BitColor.Info, "bit-drp-inf")]
    [DataRow(BitColor.Success, "bit-drp-suc")]
    [DataRow(BitColor.Warning, "bit-drp-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-drp-swr")]
    [DataRow(BitColor.Error, "bit-drp-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-drp-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-drp-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-drp-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-drp-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-drp-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-drp-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-drp-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-drp-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-drp-tbr")]
    public void BitDropdownColorTest(BitColor color, string expectedClass)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var bitDrp = component.Find(".bit-drp");

        Assert.IsTrue(bitDrp.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    [DataRow(BitColor.Primary, "bit-drp-pri")]
    [DataRow(BitColor.Secondary, "bit-drp-sec")]
    [DataRow(BitColor.Tertiary, "bit-drp-ter")]
    [DataRow(BitColor.Info, "bit-drp-inf")]
    [DataRow(BitColor.Success, "bit-drp-suc")]
    [DataRow(BitColor.Warning, "bit-drp-wrn")]
    [DataRow(BitColor.SevereWarning, "bit-drp-swr")]
    [DataRow(BitColor.Error, "bit-drp-err")]
    [DataRow(BitColor.PrimaryBackground, "bit-drp-pbg")]
    [DataRow(BitColor.SecondaryBackground, "bit-drp-sbg")]
    [DataRow(BitColor.TertiaryBackground, "bit-drp-tbg")]
    [DataRow(BitColor.PrimaryForeground, "bit-drp-pfg")]
    [DataRow(BitColor.SecondaryForeground, "bit-drp-sfg")]
    [DataRow(BitColor.TertiaryForeground, "bit-drp-tfg")]
    [DataRow(BitColor.PrimaryBorder, "bit-drp-pbr")]
    [DataRow(BitColor.SecondaryBorder, "bit-drp-sbr")]
    [DataRow(BitColor.TertiaryBorder, "bit-drp-tbr")]
    public void BitDropdownColorCalloutTest(BitColor color, string expectedClass)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Color, color);
        });

        var callout = component.Find(".bit-drp-cal");

        Assert.IsTrue(callout.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitDropdownShouldPublishNoColorOrSizeWhileTheyAreUnset()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>();

        // An unset Color or Size publishes nothing - on the root or on the callout, which carries the classes of its
        // dropdown - so the public --bit-Dropdown-* variables restyle the default while an explicit value, which
        // does publish its class, wins over them.
        var published = new[]
        {
            "bit-drp-pri", "bit-drp-sec", "bit-drp-ter", "bit-drp-inf", "bit-drp-suc", "bit-drp-wrn", "bit-drp-swr", "bit-drp-err",
            "bit-drp-pbg", "bit-drp-sbg", "bit-drp-tbg", "bit-drp-pfg", "bit-drp-sfg", "bit-drp-tfg", "bit-drp-pbr", "bit-drp-sbr", "bit-drp-tbr",
            "bit-drp-sm", "bit-drp-md", "bit-drp-lg",
        };

        foreach (var element in new[] { component.Find(".bit-drp"), component.Find(".bit-drp-cal") })
        {
            foreach (var cssClass in published)
            {
                Assert.IsFalse(element.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
            }
        }

        // An empty class is left out of the callout's class list rather than joined into it.
        Assert.IsFalse(component.Find(".bit-drp-cal").GetAttribute("class")!.Contains("  "));
    }

    [TestMethod]
    [DataRow(BitSize.Small, "bit-drp-sm")]
    [DataRow(BitSize.Medium, "bit-drp-md")]
    [DataRow(BitSize.Large, "bit-drp-lg")]
    public void BitDropdownShouldPublishAnExplicitSizeOnTheRootAndTheCallout(BitSize size, string expectedClass)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(component.Find(".bit-drp").ClassList.Contains(expectedClass));
        Assert.IsTrue(component.Find(".bit-drp-cal").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitDropdownCalloutShouldCarryOnlyItsOwnStyle()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Style, "margin:1rem;--bit-Dropdown-accent-color:red; --bit-Dropdown-item-height:3rem");
            parameters.Add(p => p.Styles, new BitDropdownClassStyles { Root = "--bit-Dropdown-callout-radius:1rem", Callout = "z-index:9" });
        });

        // The callout is a sibling of the root and is relocated to the body while it is open, but the public
        // variables set on the dropdown are no longer copied onto it: Callouts.ts carries what the root
        // declares into the popup, so its inline style is only what was written for the callout itself.
        Assert.AreEqual("z-index:9", component.Find(".bit-drp-cal").GetAttribute("style"));

        // ... and the root keeps everything it was given.
        var root = component.Find(".bit-drp").GetAttribute("style");
        Assert.IsNotNull(root);
        StringAssert.Contains(root, "margin:1rem");
        StringAssert.Contains(root, "--bit-Dropdown-accent-color:red");
        StringAssert.Contains(root, "--bit-Dropdown-item-height:3rem");
        StringAssert.Contains(root, "--bit-Dropdown-callout-radius:1rem");
    }

    [TestMethod]
    public void BitDropdownShouldNameItsRootWhenItTogglesTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Style, "--bit-Dropdown-accent-color:red");
        });

        component.Find(".bit-drp-wrp").Click();

        // The root is what Callouts.ts copies into the chain it relocates the callout and the overlay into,
        // which is how the public variables of the instance still reach them once they sit under the body.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        var rootId = component.Find(".bit-drp").Id;

        Assert.IsFalse(string.IsNullOrEmpty(rootId));
        Assert.AreEqual(rootId, toggle.Arguments[^2]);
    }

    [TestMethod]
    public void BitDropdownSearchBoxShouldNameTheListItFilters()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // The search box sits outside the listbox, so without aria-controls it is a field that narrows
        // nothing a screen reader can tie it to.
        var listId = component.Find(".bit-drp-scn").GetAttribute("id");

        Assert.IsFalse(string.IsNullOrEmpty(listId));
        Assert.AreEqual(listId, component.Find(".bit-drp-sin").GetAttribute("aria-controls"));
    }

    [TestMethod]
    public void BitDropdownComboTypingWhileClosedShouldOpenAndKeepFilter()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, items);
        });

        // Typing into the combo input while the callout is closed opens it, and the very term that
        // opened it must stay as the filter (the open used to clear the search text and lose it).
        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("app");

        var drpItems = component.FindAll(".bit-drp-itm");
        Assert.AreEqual(1, drpItems.Count);
        Assert.AreEqual("Apple", drpItems[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownCtrlAShouldToggleSelectAll()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, items);
        });

        component.Find(".bit-drp-wrp").Click();

        var callout = component.Find(".bit-drp-cal");
        callout.KeyDown(Key.Get('a') + Key.Control);

        Assert.AreEqual(items.Count, component.FindAll(".bit-drp-iwr.bit-drp-chd").Count);

        // A second Ctrl+A clears the selection, since every item is selected already.
        callout.KeyDown(Key.Get('a') + Key.Control);

        Assert.AreEqual(0, component.FindAll(".bit-drp-iwr.bit-drp-chd").Count);
    }

    [TestMethod]
    public async Task BitDropdownUnselectItemShouldIgnoreUnselectedItems()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var values = new[] { items[0].Value };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Values, values);
            parameters.Add(p => p.ValuesChanged, v => values = v?.ToArray());
        });

        // Unselecting an item that is not selected must be a no-op instead of selecting it.
        await component.InvokeAsync(() => component.Instance.UnselectItem(items[1]));
        Assert.AreEqual(1, values!.Length);
        Assert.AreEqual(items[0].Value, values[0]);

        await component.InvokeAsync(() => component.Instance.UnselectItem(items[0]));
        Assert.AreEqual(0, values!.Length);
    }

    [TestMethod]
    public async Task BitDropdownUnselectItemShouldOnlyClearTheSelectedItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var value = items[0].Value;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, v => value = v);
        });

        // Unselecting an item other than the selected one must not clear the selection.
        await component.InvokeAsync(() => component.Instance.UnselectItem(items[1]));
        Assert.AreEqual(items[0].Value, value);

        await component.InvokeAsync(() => component.Instance.UnselectItem(items[0]));
        Assert.IsNull(value);
    }

    [TestMethod,
      DataRow(null),
      DataRow("Favorite fruit")
    ]
    public void BitDropdownAriaLabelShouldOverrideAriaLabelledby(string ariaLabel)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Label, "Fruits");
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());

            if (ariaLabel is not null)
            {
                parameters.Add(p => p.AriaLabel, ariaLabel);
            }
        });

        var wrapper = component.Find(".bit-drp-wrp");

        if (ariaLabel is null)
        {
            Assert.IsFalse(wrapper.HasAttribute("aria-label"));
            Assert.IsTrue(wrapper.HasAttribute("aria-labelledby"));
        }
        else
        {
            Assert.AreEqual(ariaLabel, wrapper.GetAttribute("aria-label"));
            Assert.IsFalse(wrapper.HasAttribute("aria-labelledby"));
        }
    }

    [TestMethod]
    public void BitDropdownProgrammaticIsOpenShouldToggleCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var opened = false;
        var closed = false;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.OnOpen, () => opened = true);
            parameters.Add(p => p.OnClose, () => closed = true);
        });

        int CountToggles() => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        Assert.AreEqual(0, CountToggles());

        // Opening the callout from the outside through the IsOpen parameter has no internal flow that
        // toggles the callout, so the parameter hook itself has to reach the JS side.
        component.Render(parameters => parameters.Add(p => p.IsOpen, true));

        Assert.AreEqual(1, CountToggles());
        Assert.IsTrue(opened);

        component.Render(parameters => parameters.Add(p => p.IsOpen, false));

        Assert.AreEqual(2, CountToggles());
        Assert.IsTrue(closed);
    }

    [TestMethod]
    public void BitDropdownInitialIsOpenShouldToggleCalloutAfterRender()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // An initial IsOpen fires the parameter hook before the first render, when no callout element
        // exists to toggle (and during prerendering no JS runtime is available at all), so the open
        // state has to be applied after the first render instead.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.toggle"));
    }

    [TestMethod]
    public void BitDropdownOneWayIsOpenShouldNotBlockSelection()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        BitDropdownItem<string>? selectedItem = null;
        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            // A one-way bound IsOpen (no IsOpenChanged) keeps the callout state controlled by the
            // parent, but must not block selecting items.
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.OnSelectItem, (BitDropdownItem<string> i) => selectedItem = i);
        });

        component.Find(".bit-drp-itm").Click();

        Assert.IsNotNull(selectedItem);
        Assert.AreEqual(items[0].Value, selectedItem.Value);
    }

    [TestMethod]
    public void BitDropdownDynamicItemsShouldSurviveSelectionChanges()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("New Item");

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("New Item");
        comboInput.KeyDown(Key.Enter);

        Assert.AreEqual(1, component.Instance.SelectedItems.Count);
        Assert.AreEqual("New Item", component.Instance.SelectedItems[0].Text);

        // Selecting a normal item afterwards rebuilds the selection from Items; the dynamic item is
        // not part of Items but its value is still selected, so it must survive the rebuild.
        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-iwr button").Click();

        Assert.AreEqual(2, component.Instance.SelectedItems.Count);
        Assert.IsTrue(component.Instance.SelectedItems.Any(i => i.Text == "New Item"));
        Assert.IsTrue(component.Instance.SelectedItems.Any(i => i.Value == items[0].Value));
    }

    [TestMethod,
      DataRow(true, true),
      DataRow(true, false),
      DataRow(false, true),
      DataRow(false, false)
    ]
    public void BitDropdownAriaRequiredAndDisabledShouldRenderTokenValues(bool required, bool isEnabled)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Required, required);
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");

        // The ARIA state attributes take explicit true/false tokens; a bool-valued Blazor
        // attribute would render an empty string, which assistive technologies do not honor.
        // Each attribute follows its own parameter, so neither can borrow the state of the other.
        if (required)
        {
            Assert.AreEqual("true", wrapper.GetAttribute("aria-required"));
        }
        else
        {
            Assert.IsFalse(wrapper.HasAttribute("aria-required"));
        }

        if (isEnabled)
        {
            Assert.IsFalse(wrapper.HasAttribute("aria-disabled"));
        }
        else
        {
            Assert.AreEqual("true", wrapper.GetAttribute("aria-disabled"));
        }
    }

    [TestMethod]
    public void BitDropdownNameShouldRenderOnTheHiddenSelect()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Name, "fruit");
            parameters.Add(p => p.DefaultValue, items[0].Value);
        });

        // Without a name the mirrored select cannot take part in a plain HTML form post at all.
        var select = component.Find("select.bit-input-hidden");
        Assert.AreEqual("fruit", select.GetAttribute("name"));

        // It duplicates the selection, so it stays out of the accessibility tree and the tab order.
        Assert.AreEqual("true", select.GetAttribute("aria-hidden"));
        Assert.AreEqual("-1", select.GetAttribute("tabindex"));

        var option = component.Find("select.bit-input-hidden option");
        Assert.AreEqual("f-app", option.GetAttribute("value"));
    }

    [TestMethod]
    public void BitDropdownDisabledShouldDisableTheHiddenSelect()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        // A disabled control must not contribute its value to a form post.
        Assert.IsTrue(component.Find("select.bit-input-hidden").HasAttribute("disabled"));
    }

    [TestMethod,
      DataRow(null, "0"),
      DataRow("3", "3")
    ]
    public void BitDropdownTabIndexShouldWorkCorrect(string? tabIndex, string expectedTabIndex)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.TabIndex, tabIndex);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        Assert.AreEqual(expectedTabIndex, component.Find(".bit-drp-wrp").GetAttribute("tabindex"));

        // A disabled dropdown is out of the tab order whatever the requested index is.
        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual("-1", component.Find(".bit-drp-wrp").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitDropdownOptionsShouldStayOutOfTheTabOrder()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.ShowSelectAll, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        // The options are reached with the arrow keys; Tab closes the callout instead of walking them.
        foreach (var option in component.FindAll("[role=option]"))
        {
            Assert.AreEqual("-1", option.GetAttribute("tabindex"));
        }

        Assert.AreEqual("-1", component.Find(".bit-drp-sab").GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitDropdownAriaLabelsShouldBeCustomizable()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValues, new[] { items[0].Value });
            parameters.Add(p => p.ChipsRemoveButtonAriaLabel, "Weg mit {0}");
            parameters.Add(p => p.ClearButtonAriaLabel, "Alles löschen");
            parameters.Add(p => p.SearchBoxAriaLabel, "Suchtext");
        });

        Assert.AreEqual("Weg mit Apple", component.Find(".bit-drp-crb").GetAttribute("aria-label"));
        Assert.AreEqual("Alles löschen", component.Find(".bit-drp-clr").GetAttribute("aria-label"));
        Assert.AreEqual("Suchtext", component.Find(".bit-drp-sin").GetAttribute("aria-label"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDropdownChipsShouldNameTheComboboxWithoutTheRemoveButtons(bool disabled)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Disabled, disabled);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValues, new[] { items[0].Value });
        });

        // While the chips carry remove buttons the name comes from a hidden element holding the selection
        // text alone, so the visible display (whose subtree holds those buttons) must not keep the id the
        // combobox is labelled by. A disabled dropdown renders no remove button, so the display keeps it.
        var display = component.Find(".bit-drp-tdp");
        var hiddenName = component.FindAll("span[hidden]");

        Assert.AreEqual(disabled is false, component.FindAll(".bit-drp-crb").Count > 0);
        Assert.AreEqual(disabled, display.HasAttribute("id"));
        Assert.AreEqual(disabled ? 0 : 1, hiddenName.Count);
    }

    [TestMethod]
    public void BitDropdownOverflowChipShouldNameTheItemsItHides()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxDisplayedItems, 1);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.DefaultValues, items.Select(i => i.Value).ToArray());
        });

        // The count alone says nothing about what got collapsed, so the hidden items are named. The names are
        // RENDERED rather than asserted through aria-label, which is not exposed on an element with no role of
        // its own: the counter is hidden from a screen reader and the visually hidden list takes its place,
        // both in the accessible name of the combobox (computed from this subtree) and in what a reader walks.
        var overflow = component.Find(".bit-drp-ovf");
        Assert.AreEqual("Orange, Banana, Broccoli", overflow.GetAttribute("title"));
        Assert.IsFalse(overflow.HasAttribute("aria-label"));

        var counter = overflow.QuerySelector("[aria-hidden='true']");
        Assert.IsNotNull(counter);
        Assert.AreEqual("+3", counter.TextContent.Trim());

        var names = overflow.QuerySelector(".bit-drp-vhd");
        Assert.IsNotNull(names);
        Assert.AreEqual("Orange, Banana, Broccoli", names.TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownAltArrowUpShouldNotOpenTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.IsOpenChanged, v => isOpen = v);
        });

        var wrapper = component.Find(".bit-drp-wrp");

        // Alt+ArrowUp dismisses the popup per the APG combobox pattern, so it must not open it.
        wrapper.KeyDown(Key.Up + Key.Alt);
        Assert.IsFalse(isOpen);

        wrapper.KeyDown(Key.Up);
        Assert.IsTrue(isOpen);
    }

    [TestMethod]
    public void BitDropdownItemsShouldBeDescribedByTheirHeader()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetDropdownItems());
        });

        // A flat listbox cannot nest the items inside their header, so each item points at the header
        // that names it and a screen reader reads the group along with the item.
        var headers = component.FindAll(".bit-drp-ihd");
        var options = component.FindAll("[role=option]");

        Assert.AreEqual(2, headers.Count);
        Assert.IsTrue(headers[0].GetAttribute("id").HasValue());
        Assert.AreNotEqual(headers[0].GetAttribute("id"), headers[1].GetAttribute("id"));

        // Apple, Orange and Banana belong to the first header, Broccoli to the second one.
        Assert.AreEqual(headers[0].GetAttribute("id"), options[0].GetAttribute("aria-describedby"));
        Assert.AreEqual(headers[0].GetAttribute("id"), options[2].GetAttribute("aria-describedby"));
        Assert.AreEqual(headers[1].GetAttribute("id"), options[3].GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownItemHeaderIdShouldPreferTheOneOfTheItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = new List<BitDropdownItem<string>>
        {
            new() { Text = "Fruits", Id = "my-fruits", ItemType = BitDropdownItemType.Header },
            new() { Text = "Apple", Value = "f-app" }
        };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
        });

        Assert.AreEqual("my-fruits", component.Find(".bit-drp-ihd").GetAttribute("id"));
        Assert.AreEqual("my-fruits", component.Find("[role=option]").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownComboInputShouldRaiseOnSearch()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var searches = new List<string?>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.OnSearch, v => searches.Add(v));
        });

        // OnSearch covers the ComboBox input as well as the search box, so a consumer loading its own
        // data does not have to know which of the two the user is typing in. The combo box searches as it
        // is typed, so it is the input event that reports it; the change event the browser raises later
        // only restates the term.
        component.Find(".bit-drp-inp").Input("app");

        CollectionAssert.AreEqual(new[] { "app" }, searches);

        component.Find(".bit-drp-inp").Change("app");

        CollectionAssert.AreEqual(new[] { "app" }, searches);
    }

    [TestMethod]
    public void BitDropdownComboEscapeShouldClearTheSearch()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var searches = new List<string?>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.OnSearch, v => searches.Add(v));
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("app");
        Assert.AreEqual(1, component.FindAll(".bit-drp-itm").Count);

        // Escape abandons the term, which has to reach the filtering (and its subscribers) rather than
        // only blanking the input: an ItemsProvider would otherwise keep serving the abandoned term.
        comboInput.KeyDown(Key.Escape);

        Assert.AreEqual(4, component.FindAll(".bit-drp-itm").Count);
        Assert.IsTrue(component.Find(".bit-drp-inp").GetAttribute("value").HasNoValue());
        CollectionAssert.AreEqual(new string?[] { "app", null }, searches);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownStickyHeadersShouldWorkCorrect(bool stickyHeaders)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.StickyHeaders, stickyHeaders);
            parameters.Add(p => p.Items, BitDropdownTests.GetDropdownItems());
        });

        // The wrapper of a header, and not the header element itself, is the direct child of the
        // scroll container, so it is the one that carries the class the sticky rule applies to.
        Assert.AreEqual(2, component.FindAll(".bit-drp-ihw").Count);
        Assert.AreEqual(stickyHeaders, component.Find(".bit-drp-cal").ClassList.Contains("bit-drp-sth"));
    }

    [TestMethod]
    public void BitDropdownItemClassShouldSurviveTheHeaderWrapperClass()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = new List<BitDropdownItem<string>>
        {
            new() { Text = "Fruits", Class = "my-header", ItemType = BitDropdownItemType.Header },
            new() { Text = "Apple", Value = "f-app", Class = "my-item" }
        };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
        });

        var wrappers = component.FindAll(".bit-drp-scn > div");

        Assert.IsTrue(wrappers[0].ClassList.Contains("bit-drp-ihw"));
        Assert.IsTrue(wrappers[0].ClassList.Contains("my-header"));
        Assert.IsFalse(wrappers[1].ClassList.Contains("bit-drp-ihw"));
        Assert.IsTrue(wrappers[1].ClassList.Contains("my-item"));
    }

    [TestMethod]
    public void BitDropdownSelectedItemsShouldFollowTheOrderOfTheValues()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            // Deliberately not the order of the item list, so the assertions below cannot pass by accident.
            parameters.Add(p => p.Values, new[] { "v-bro", "f-app" });
        });

        CollectionAssert.AreEqual(new[] { "Broccoli", "Apple" },
                                  component.Instance.SelectedItems.Select(i => i.Text).ToArray());

        Assert.AreEqual("Broccoli, Apple", component.Find(".bit-drp-tdp").TextContent);
    }

    [TestMethod]
    public void BitDropdownSelectedItemsShouldFollowTheOrderTheyWerePickedIn()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.DefaultValues, Array.Empty<string>());
        });

        var options = component.FindAll(".bit-drp-scn button");

        // The last item first, then the first one: the selection has to report that order, not the list's.
        options[3].Click();
        options[0].Click();

        CollectionAssert.AreEqual(new[] { "Broccoli", "Apple" },
                                  component.Instance.SelectedItems.Select(i => i.Text).ToArray());
    }

    [TestMethod]
    public void BitDropdownHideSelectedItemsShouldDropTheHeadersItEmpties()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.HideSelectedItems, true);
            parameters.Add(p => p.DefaultValues, Array.Empty<string>());
        });

        Assert.AreEqual(2, component.FindAll(".bit-drp-ihd").Count);

        // Broccoli is the only item of the Vegetables group, so hiding it leaves that header naming nothing.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.HideSelectedItems, true);
            parameters.Add(p => p.Values, new[] { "v-bro" });
        });

        var headers = component.FindAll(".bit-drp-ihd");

        Assert.AreEqual(1, headers.Count);
        Assert.AreEqual("Fruits", headers[0].TextContent);

        // The divider between the two groups now has the Vegetables side missing, so it separates
        // nothing and goes with the header it framed.
        Assert.AreEqual(0, component.FindAll(".bit-drp-sep").Count);
    }

    [TestMethod]
    public void BitDropdownHideSelectedItemsShouldDropTheDividerItLeavesLeading()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = new List<BitDropdownItem<string>>
        {
            new() { Text = "Apple", Value = "f-app" },
            new() { ItemType = BitDropdownItemType.Divider },
            new() { Text = "Broccoli", Value = "v-bro" }
        };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.HideSelectedItems, true);
            parameters.Add(p => p.DefaultValues, Array.Empty<string>());
        });

        Assert.AreEqual(1, component.FindAll(".bit-drp-sep").Count);

        // Hiding the only item above the divider would leave the list opening with a rule.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.HideSelectedItems, true);
            parameters.Add(p => p.Values, new[] { "f-app" });
        });

        Assert.AreEqual(0, component.FindAll(".bit-drp-sep").Count);
        Assert.AreEqual(1, component.FindAll("[role=option]").Count);
    }

    [TestMethod]
    public void BitDropdownOnDeselectItemShouldOnlyReportTheUnselectedOnes()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetShortDropdownItems();
        List<string?> selected = [];
        List<string?> deselected = [];

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.DefaultValues, Array.Empty<string>());
            parameters.Add(p => p.OnSelectItem, (BitDropdownItem<string> item) => selected.Add(item.Value));
            parameters.Add(p => p.OnDeselectItem, (BitDropdownItem<string> item) => deselected.Add(item.Value));
        });

        var option = component.FindAll(".bit-drp-scn button")[0];

        option.Click();
        option.Click();

        CollectionAssert.AreEqual(new[] { "f-app", "f-app" }, selected.ToArray());
        CollectionAssert.AreEqual(new[] { "f-app" }, deselected.ToArray());
    }

    [TestMethod]
    public void BitDropdownOnClickShouldFireEvenWhenTheOpenIsRefused()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var clicks = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            // A one-way bound IsOpen refuses the opening, which must not swallow the click callback.
            parameters.Add(p => p.IsOpen, false);
            parameters.Add(p => p.OnClick, () => clicks++);
        });

        component.Find(".bit-drp-wrp").Click();

        Assert.AreEqual(1, clicks);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownAltArrowDownShouldOpenWithoutMovingTheFocus()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");

        // Alt+ArrowDown reveals the popup without moving the focus into it, per the APG combobox pattern.
        wrapper.KeyDown(Key.Down + Key.Alt);

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"].Count);

        // The plain ArrowDown keeps opening the popup with the focus on the selected (or first) option.
        wrapper.KeyDown(Key.Up + Key.Alt);
        wrapper.KeyDown(Key.Down);

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"].Count);
    }

    // The combobox role belongs on the element the keyboard lands on, which is the field itself only
    // while it has nothing focusable inside it. The ComboBox mode has an input, so the role - and the
    // state that goes with it - moves onto that, leaving the dropdown one tab stop rather than two.
    [TestMethod]
    public void BitDropdownComboboxRoleShouldFollowTheFocusedElement()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var field = component.Find(".bit-drp-wrp");
        Assert.AreEqual("combobox", field.GetAttribute("role"));
        Assert.AreEqual("false", field.GetAttribute("aria-expanded"));
        Assert.AreEqual("0", field.GetAttribute("tabindex"));
        Assert.IsFalse(field.HasAttribute("aria-autocomplete"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Combo, true);
        });

        field = component.Find(".bit-drp-wrp");
        Assert.IsFalse(field.HasAttribute("role"));
        Assert.IsFalse(field.HasAttribute("aria-expanded"));
        Assert.IsFalse(field.HasAttribute("aria-haspopup"));
        Assert.AreEqual("-1", field.GetAttribute("tabindex"));

        var comboInput = component.Find(".bit-drp-inp");
        Assert.AreEqual("combobox", comboInput.GetAttribute("role"));
        Assert.AreEqual("listbox", comboInput.GetAttribute("aria-haspopup"));
        Assert.AreEqual("list", comboInput.GetAttribute("aria-autocomplete"));
        Assert.AreEqual("false", comboInput.GetAttribute("aria-expanded"));

        component.Find(".bit-drp-wrp").Click();

        Assert.AreEqual("true", component.Find(".bit-drp-inp").GetAttribute("aria-expanded"));
    }

    [TestMethod]
    public void BitDropdownClearButtonShouldAlsoClearTheComboInput()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DefaultValue, "f-app");
        });

        component.Find(".bit-drp-inp").Input("ban");
        Assert.AreEqual("ban", component.Find(".bit-drp-inp").GetAttribute("value"));

        // The button says it clears the selection, so it must not leave a filter behind in the input.
        component.Find(".bit-drp-clr").Click();

        Assert.IsTrue(component.Find(".bit-drp-inp").GetAttribute("value").HasNoValue());
        Assert.AreEqual(4, component.FindAll(".bit-drp-itm").Count);
    }

    [TestMethod]
    public void BitDropdownSearchIgnoreDiacriticsShouldMatchTheFoldedText()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetAccentedDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.HighlightSearch, true);
        });

        component.Find(".bit-drp-wrp").Click();

        // Without the folding an unaccented term finds nothing, which is exactly what makes a search
        // box useless to anyone typing on a keyboard that has no accented keys.
        component.Find(".bit-drp-sin").Change("Jose");
        Assert.AreEqual(0, component.FindAll(".bit-drp-itm").Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.HighlightSearch, true);
            parameters.Add(p => p.SearchIgnoreDiacritics, true);
        });

        var options = component.FindAll(".bit-drp-itm");
        Assert.AreEqual(1, options.Count);
        Assert.AreEqual("José", options[0].TextContent.Trim());

        // Folding keeps one character per character, so the highlighted range still lines up with the
        // original (accented) text rather than sliding along it.
        Assert.AreEqual("José", component.Find(".bit-drp-hlt").TextContent);

        component.Find(".bit-drp-sin").Change("Muller");

        options = component.FindAll(".bit-drp-itm");
        Assert.AreEqual(1, options.Count);
        Assert.AreEqual("Müller", options[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownSearchIgnoreDiacriticsShouldTolerateAstralCharacters()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // An emoji is a surrogate pair, whose halves are not valid strings of their own; folding the
        // text one character at a time must pass them through instead of normalizing (and throwing).
        var items = new List<BitDropdownItem<string>>
        {
            new() { Text = "🍎 Pomme", Value = "f-pom" },
            new() { Text = "🍌 Banane", Value = "f-ban" },
            new() { Text = "Pêche 🍑", Value = "f-pec" }
        };

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchIgnoreDiacritics, true);
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Change("Peche");

        var options = component.FindAll(".bit-drp-itm");
        Assert.AreEqual(1, options.Count);
        Assert.AreEqual("Pêche 🍑", options[0].TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownKeyboardOpenShouldHonorAutoFocusSearchBox()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
        });

        // A search-first dropdown hands the focus to the search box on open, so an Enter open must
        // not pull it onto an option like the plain open does.
        component.Find(".bit-drp-wrp").KeyDown(Key.Enter);

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"].Count);
    }

    [TestMethod]
    public void BitDropdownShouldStayOpenWhenFocusingTheSearchBoxFailsOnTheJsSide()
    {
        // A search box taken out of the document before the focus call reaches it fails in the browser,
        // which reaches .NET as a JSException: the callout still opens, and nothing is thrown.
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetException(new JSException("Unable to focus an invalid element."));

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitDropdownShouldClearTheSearchBoxWhenFocusingItFailsOnTheJsSide()
    {
        // The clear button hands the focus back to the search box it emptied; a search box that left the
        // document in between fails that focus in the browser, which must not fail the clear itself.
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetException(new JSException("Unable to focus an invalid element."));

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("ap");

        component.Find(".bit-drp-sbc").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(0, component.FindAll(".bit-drp-sbc").Count);
        Assert.IsTrue(Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count > 0);
    }

    [TestMethod]
    public void BitDropdownShouldCloseOnEscapeWhenRestoringTheFocusFailsOnTheJsSide()
    {
        // Dismissing the callout hands the focus back to the trigger; a trigger that is no longer in the
        // document fails that focus in the browser, which must not fail the dismissal itself.
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.SetupVoid("Blazor._internal.domWrapper.focus", _ => true).SetException(new JSException("Unable to focus an invalid element."));

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OpenOnFocus, true);
        });

        component.Find(".bit-drp-wrp").FocusIn();
        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-drp-cal").KeyDown(Key.Escape);
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);

        // The move never happened, so there is no focus event of its own to swallow: the next focus is
        // the user coming in, and it opens the callout.
        component.Find(".bit-drp-wrp").FocusIn();
        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownBoundOpenShouldHonorAutoFocusSearchBox()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var isOpen = false;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
            parameters.Bind(p => p.IsOpen, isOpen, v => isOpen = v);
        });

        // An open pushed through the binding is the third way of opening the callout, next to the
        // pointer and the keyboard, so it hands the focus to the search box the same way they do.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
            parameters.Bind(p => p.IsOpen, true, v => isOpen = v);
        });

        Assert.IsTrue(component.Instance.IsOpen);

        var focused = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].ToList();

        Assert.AreEqual(1, focused.Count);
        Assert.AreEqual(component.Instance.SearchInputElement!.Value.Id, ((ElementReference)focused[0].Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitDropdownInitiallyOpenShouldHonorAutoFocusSearchBox()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // A dropdown that starts out open reaches the hook before there is a callout to show, so the
        // first render applies the open state - and with it the focus the search box would have taken.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
            parameters.Add(p => p.IsOpen, true);
        });

        var focused = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].ToList();

        Assert.AreEqual(1, focused.Count);
        focused[0].Arguments[0].ShouldBeElementReferenceTo(component.Find(".bit-drp-sin"));
    }

    [TestMethod]
    public void BitDropdownComboShouldFocusItsInputWithoutScrollingWhenAClickOpensIt()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Combo, true);
        });

        // Read before the click: a re-render leaves the reference off the markup of an element it keeps.
        var input = component.Find(".bit-drp-inp").GetAttribute("blazor:elementReference");

        component.Find(".bit-drp-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);

        var focused = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].ToList();

        // The input is part of the field just clicked, so it is in view, and a focus that scrolled to it would
        // scroll a sticky header's container back to where the header sits in the flow.
        Assert.AreEqual(1, focused.Count);
        Assert.AreEqual(input, ((ElementReference)focused[0].Arguments[0]!).Id);
        Assert.AreEqual(true, focused[0].Arguments[1]);
    }

    [TestMethod]
    public void BitDropdownOpenOnFocusShouldHonorAutoFocusSearchBox()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OpenOnFocus, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
        });

        // Tabbing in is the fourth way of opening the callout, and the only one with no click behind it
        // to do the focus work instead: without it the list shows and the focus stays on the trigger.
        component.Find(".bit-drp-wrp").FocusIn();

        Assert.IsTrue(component.Instance.IsOpen);

        var focused = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].ToList();

        Assert.AreEqual(1, focused.Count);
        Assert.AreEqual(component.Instance.SearchInputElement!.Value.Id, ((ElementReference)focused[0].Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitDropdownBoundOpenShouldHonorASearchBoxTurnedOnInTheSameBatch()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.AutoFocusSearchBox, true);
        });

        // The IsOpen hook runs while the rest of the batch is still being applied, so the search box
        // this very batch turns on is not on the page yet - and an input that does not exist cannot take
        // the focus. The focus waits for the render that puts it there instead of being dropped.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.AutoFocusSearchBox, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.IsOpen, true);
        });

        Assert.IsTrue(component.Instance.IsOpen);

        var focused = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].ToList();

        Assert.AreEqual(1, focused.Count);
        Assert.HasCount(1, component.FindAll(".bit-drp-sin"));

        // The same element the dropdown itself takes for its search box.
        component.InvokeAsync(() => component.Instance.FocusSearchInputAsync().AsTask());
        Assert.AreEqual(Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Last().Arguments[0], focused[0].Arguments[0]);
    }

    [TestMethod]
    public void BitDropdownComboInputShouldBeNamedAfterTheLabel()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // The input does not inherit the accessible name of the combobox element around it, so
        // without an AriaLabel it has to be tied to the label by hand.
        var input = component.Find(".bit-drp-inp");
        var labelId = component.Find(".bit-drp-lbl").Id;
        Assert.AreEqual(labelId, input.GetAttribute("aria-labelledby"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.AriaLabel, "Pick a fruit");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // An explicit AriaLabel names the input itself, and a labelledby reference would override it.
        input = component.Find(".bit-drp-inp");
        Assert.AreEqual("Pick a fruit", input.GetAttribute("aria-label"));
        Assert.IsFalse(input.HasAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitDropdownTokenSeparatorsShouldCommitEachTerm()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var added = new List<BitDropdownItem<string>>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.TokenSeparators, new[] { ',' });
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> i) => added.Add(i));
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        // A pasted list splits on the separators and each term is committed like Enter would commit
        // it: the ones naming existing items select them, the rest become new (dynamic) items.
        component.Find(".bit-drp-inp").Input("Apple, Cherry, Banana");

        CollectionAssert.AreEqual(
            new[] { "Apple", "Cherry", "Banana" },
            component.Instance.SelectedItems.Select(i => i.Text).ToArray());
        CollectionAssert.AreEqual(new[] { "Cherry" }, added.Select(i => i.Text).ToArray());

        // The committed terms must leave the input, or the leftover text would filter the next pick.
        Assert.IsTrue(component.Find(".bit-drp-inp").GetAttribute("value").HasNoValue());
    }

    [TestMethod]
    public void BitDropdownTokenSeparatorsShouldCommitALongPasteWithoutQuadraticRebuilds()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.TokenSeparators, new[] { ',' });
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        var watch = System.Diagnostics.Stopwatch.StartNew();
        component.Find(".bit-drp-inp").Input(string.Join(',', Enumerable.Range(0, 1_500).Select(i => $"t{i}")));

        Assert.IsTrue(watch.Elapsed < TimeSpan.FromSeconds(5), $"the paste took {watch.Elapsed}");
        Assert.AreEqual(1_500, component.Instance.SelectedItems.Count);
    }

    [TestMethod]
    public void BitDropdownOpenOnFocusShouldOpenTheCalloutButNotReopenAfterADismissal()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OpenOnFocus, true);
        });

        component.Find(".bit-drp-wrp").FocusIn();
        Assert.IsTrue(component.Instance.IsOpen);

        // A dismissal moves the focus back to the trigger itself; the focus event that move produces
        // must not reopen the callout the user just closed.
        component.Find(".bit-drp-cal").KeyDown(Key.Escape);
        Assert.IsFalse(component.Instance.IsOpen);

        component.Find(".bit-drp-wrp").FocusIn();
        Assert.IsFalse(component.Instance.IsOpen);

        // The suppression only stands for that one internal move; the next focus is the user again.
        component.Find(".bit-drp-wrp").FocusIn();
        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownOpenOnFocusShouldNotSwallowTheFocusWorkOfTheClickBesideIt()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.OpenOnFocus, true);
            parameters.Add(p => p.DefaultValue, "f-ban");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");

        // Clicking the dropdown focuses it first, so with OpenOnFocus the callout is already open by the
        // time the click itself is handled - which used to end the click there and leave the focus at the
        // top of the page instead of on the selected item.
        wrapper.FocusIn();
        wrapper.Click();

        Assert.IsTrue(component.Instance.IsOpen);
        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual(1, invocations.Count);
        Assert.AreEqual("selected", invocations[^1].Arguments[1]);

        // The callout is only toggled once for the two events: a second toggle would hide what the
        // focus just opened.
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Callouts.toggle"].Count);

        // A click that comes long after the focus (with the callout dismissed in between) opens the
        // callout itself again, so the note the focus left cannot outlive the interaction it belongs to.
        component.Find(".bit-drp-cal").KeyDown(Key.Escape);
        Assert.IsFalse(component.Instance.IsOpen);

        wrapper.Click();
        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownCloseOnSelectShouldOverrideTheDefaultOfEachMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // A single select pick closes the callout by default, because the pick is the whole
        // interaction; CloseOnSelect=false keeps it open so the user can try another option.
        var single = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.CloseOnSelect, false);
        });

        single.Find(".bit-drp-wrp").Click();
        Assert.IsTrue(single.Instance.IsOpen);

        single.FindAll("[role=option]")[1].Click();

        Assert.IsTrue(single.Instance.IsOpen);
        Assert.AreEqual("f-ora", single.Instance.Value);

        // A multi select callout stays open by default so the next item can be picked right away;
        // CloseOnSelect=true turns each pick into a complete interaction of its own.
        var multi = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.CloseOnSelect, true);
        });

        multi.Find(".bit-drp-wrp").Click();
        Assert.IsTrue(multi.Instance.IsOpen);

        multi.FindAll("[role=option]")[0].Click();

        Assert.IsFalse(multi.Instance.IsOpen);
        Assert.AreEqual(1, multi.Instance.SelectedItems.Count);
    }

    [TestMethod]
    public void BitDropdownCloseOnSelectShouldKeepTheDefaultsWhenNotSet()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var single = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        single.Find(".bit-drp-wrp").Click();
        single.FindAll("[role=option]")[0].Click();

        Assert.IsFalse(single.Instance.IsOpen);

        var multi = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.MultiSelect, true);
        });

        multi.Find(".bit-drp-wrp").Click();
        multi.FindAll("[role=option]")[0].Click();

        Assert.IsTrue(multi.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownAutoSelectFirstMatchShouldCommitAPartiallyTypedTerm()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("ban");

        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, items);
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("ban");
        comboInput.KeyDown(Key.Enter);

        // Without the parameter a term that matches no item exactly commits to nothing at all.
        Assert.IsNull(component.Instance.Value);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.AutoSelectFirstMatch, true);
        });

        comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("ban");
        comboInput.KeyDown(Key.Enter);

        Assert.AreEqual("f-ban", component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownAutoSelectFirstMatchShouldTakePrecedenceOverDynamic()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("ora");

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoSelectFirstMatch, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("ora");
        comboInput.KeyDown(Key.Enter);

        // A term that names an item the list already has selects that item instead of creating a
        // second one that only looks like it.
        Assert.AreEqual("f-ora", component.Instance.Value);
        Assert.AreEqual("Orange", component.Instance.SelectedItem?.Text);
    }

    [TestMethod]
    public void BitDropdownAutoSelectFirstMatchShouldWaitForMinSearchLength()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("b");

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MinSearchLength, 3);
            parameters.Add(p => p.AutoSelectFirstMatch, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("b");
        comboInput.KeyDown(Key.Enter);

        // The list is not filtered by a term shorter than MinSearchLength, so its first item is not a
        // match of anything the user typed and must not be committed.
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownComboDebounceShouldAlsoDelayTheFiltering()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 3000);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-inp").Input("app");

        // The input shows the typed text at once - it is what the user is looking at...
        Assert.AreEqual("app", component.Find(".bit-drp-inp").GetAttribute("value"));

        // ...while the list is only filtered once the debounce elapses, which is the whole point of
        // configuring one. Applying the term as it was typed used to leave the rate limit governing
        // nothing but the OnSearch callback and the ItemsProvider.
        Assert.AreEqual(4, component.FindAll(".bit-drp-itm").Count);
    }

    [TestMethod]
    public void BitDropdownTabOnTheTriggerShouldCloseTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");

        // Alt+ArrowDown reveals the popup without moving the focus into it, so the Tab that leaves the
        // dropdown is seen by the trigger and not by the callout - and must still dismiss the popup,
        // which is rendered at the end of the document and would otherwise be left behind, open.
        wrapper.KeyDown(Key.Down + Key.Alt);
        Assert.IsTrue(component.Instance.IsOpen);

        wrapper.KeyDown(Key.Tab);

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitDropdownSelectItemShouldMirrorUnselectItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, items);
        });

        await component.InvokeAsync(() => component.Instance.SelectItem(items[1]));
        Assert.AreEqual(1, component.Instance.SelectedItems.Count);

        // An item that is already selected is left alone: picking it again would unselect it, which
        // is what UnselectItem is for.
        await component.InvokeAsync(() => component.Instance.SelectItem(items[1]));
        Assert.AreEqual(1, component.Instance.SelectedItems.Count);

        await component.InvokeAsync(() => component.Instance.SelectItem(items[2]));
        Assert.AreEqual(2, component.Instance.SelectedItems.Count);

        await component.InvokeAsync(() => component.Instance.UnselectItem(items[1]));
        Assert.AreEqual(1, component.Instance.SelectedItems.Count);
        Assert.AreEqual("f-ban", component.Instance.SelectedItems[0].Value);
    }

    [TestMethod]
    public void BitDropdownTemplatedHeaderShouldStillCarryTheGroupIdAndHiddenState()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = new List<BitDropdownItem<string>>
        {
            new() { Text = "Fruits", ItemType = BitDropdownItemType.Header },
            new() { Text = "Apple", Value = "f-app" },
            new() { Text = "Vegetables", IsHidden = true, ItemType = BitDropdownItemType.Header },
            new() { Text = "Broccoli", Value = "v-bro" }
        };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.HeaderTemplate, (BitDropdownItem<string> item) =>
                builder => builder.AddContent(0, item.Text));
        });

        var headers = component.FindAll(".bit-drp-ihw");
        var options = component.FindAll("[role=option]");

        // A custom template renders whatever it likes, so the generated id its items point at (and the
        // hidden state) have to land on the wrapper, or the reference dangles on a missing element.
        Assert.AreEqual(2, headers.Count);
        Assert.IsTrue(headers[0].GetAttribute("id").HasValue());
        Assert.AreEqual(headers[0].GetAttribute("id"), options[0].GetAttribute("aria-describedby"));

        // A hidden header names nothing, so it is not rendered and its items are left without a group.
        Assert.IsTrue(headers[1].GetAttribute("style")?.Contains("display:none") is true);
        Assert.IsFalse(options[1].HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownOnDynamicAddShouldNotFireForARefusedSelection()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("New Item");

        var added = new List<BitDropdownItem<string>>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxSelectedItems, 1);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> i) => added.Add(i));
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("New Item");
        comboInput.KeyDown(Key.Enter);

        Assert.AreEqual(1, added.Count);
        Assert.AreEqual(1, component.Instance.SelectedItems.Count);

        // The limit is reached, so the second item is refused - and a refused selection is not an item
        // that was added, however much it was typed.
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("Another Item");

        comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("Another Item");
        comboInput.KeyDown(Key.Enter);

        Assert.AreEqual(1, added.Count);
        Assert.AreEqual(1, component.Instance.SelectedItems.Count);
    }

    [TestMethod]
    public void BitDropdownSelectAllShouldClearWhenTheSelectionLimitIsReached()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.ShowSelectAll, true);
            parameters.Add(p => p.MaxSelectedItems, 2);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // The limit stops the select all halfway, which is as far as it can go.
        component.Find(".bit-drp-sab").Click();
        Assert.AreEqual(2, component.Instance.SelectedItems.Count);
        Assert.AreEqual("mixed", component.Find(".bit-drp-sab").GetAttribute("aria-checked"));

        // It can never reach "all selected", so without this the item would be a control that does
        // nothing at all from here on; clearing is the only move left, and the list below it says the
        // same thing, since every unselected item is disabled while the limit holds.
        component.Find(".bit-drp-sab").Click();
        Assert.AreEqual(0, component.Instance.SelectedItems.Count);
    }

    [TestMethod]
    public void BitDropdownSearchShouldKeepTheHeadersOfTheGroupsItLeaves()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        Assert.AreEqual(2, component.FindAll(".bit-drp-ihd").Count);

        component.Find(".bit-drp-sin").Input("app");

        // A group is part of what an item is, so a search that flattened the result into a bare list
        // would take that away exactly when the list is hardest to read: the group of the one match
        // stays, and every option still points at the header that names it.
        var headers = component.FindAll(".bit-drp-ihd");
        var options = component.FindAll("[role=option]");
        Assert.AreEqual(1, headers.Count);
        Assert.AreEqual("Fruits", headers[0].TextContent.Trim());
        Assert.AreEqual(1, options.Count);
        Assert.AreEqual(headers[0].GetAttribute("id"), options[0].GetAttribute("aria-describedby"));

        // The other group has nothing left under it, and the divider between the two has lost the
        // items on one of its sides, so neither is left standing for nothing.
        Assert.AreEqual(0, component.FindAll(".bit-drp-sep").Count);

        // Clearing the term brings the whole list back, groups and all.
        component.Find(".bit-drp-sin").Input(string.Empty);
        Assert.AreEqual(2, component.FindAll(".bit-drp-ihd").Count);
        Assert.AreEqual(1, component.FindAll(".bit-drp-sep").Count);
    }

    [TestMethod]
    public void BitDropdownSearchWithNoResultShouldLeaveNoGroupBehind()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("zzz");

        // Nothing matched, so the callout says so instead of showing the group names of an empty list.
        Assert.AreEqual(0, component.FindAll(".bit-drp-ihd").Count);
        Assert.AreEqual(0, component.FindAll(".bit-drp-sep").Count);
        Assert.AreEqual(1, component.FindAll(".bit-drp-nor").Count);
    }

    [TestMethod]
    public void BitDropdownHiddenItemShouldStayHiddenBesideACustomStyle()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = new List<BitDropdownItem<string>>
        {
            new() { Text = "Apple", Value = "f-app" },
            new() { Text = "Orange", Value = "f-ora", IsHidden = true }
        };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Styles, new BitDropdownClassStyles { ItemButton = "color:red" });
        });

        // The two declarations have to be separated: "display:none color:red" is one invalid
        // declaration rather than two, and the item that was meant to be hidden would stay on screen.
        var style = component.FindAll("[role=option]")[1].GetAttribute("style");
        Assert.AreEqual("display:none;color:red", style);
    }

    [TestMethod]
    public void BitDropdownComboChangeShouldNotReopenTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        // Tab dismisses the callout, and the browser then raises the change event of the input the
        // focus is leaving. That commit must not reveal the popup again behind the user.
        component.Find(".bit-drp-wrp").KeyDown(Key.Tab);
        Assert.IsFalse(component.Instance.IsOpen);

        component.Find(".bit-drp-inp").Change("app");

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownEscapeOnTheFieldShouldReclaimAFocusTheOpeningMovedIntoTheList()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        // The press reached the field, but the focus the opening hands to the list may have landed on an option since:
        // the close asks the script to bring a focus it stranded back to the field.
        component.Find(".bit-drp-wrp").KeyDown(Key.Escape);

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.reclaimFocus"].Count);
    }

    [TestMethod]
    public void BitDropdownComboChangeAfterTheCloseShouldNotBringTheDiscardedTermBack()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var searches = new List<string?>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnSearch, v => searches.Add(v));
        });

        component.Find(".bit-drp-inp").Input("app");
        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(1, component.FindAll(".bit-drp-itm").Count);

        // Tab closes the list, which discards the term that never became a selection; the change event
        // the browser raises on the blur arrives after that and restates the term. Taking it would put the
        // term back into the input and filter the next opening by it.
        component.Find(".bit-drp-wrp").KeyDown(Key.Tab);
        Assert.IsFalse(component.Instance.IsOpen);

        component.Find(".bit-drp-inp").Change("app");

        Assert.IsTrue(component.Find(".bit-drp-inp").GetAttribute("value").HasNoValue());
        CollectionAssert.AreEqual(new string?[] { "app", null }, searches);

        component.Find(".bit-drp-wrp").Click();

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(4, component.FindAll(".bit-drp-itm").Count);
    }

    [TestMethod]
    public void BitDropdownSelectAllShouldNotRenderWithoutCandidates()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSelectAll, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        Assert.AreEqual(1, component.FindAll(".bit-drp-sab").Count);

        // A search that matched nothing leaves the item with nothing to select, so it goes with the
        // list instead of topping the empty state with a control that cannot do anything at all.
        component.Find(".bit-drp-sin").Input("zzz");
        Assert.AreEqual(0, component.FindAll(".bit-drp-sab").Count);

        component.Find(".bit-drp-sin").Input(string.Empty);
        Assert.AreEqual(1, component.FindAll(".bit-drp-sab").Count);
    }

    [TestMethod]
    public void BitDropdownUnderlinedShouldTakeTheCorrectClass()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.IsFalse(component.Find(".bit-drp").ClassList.Contains("bit-drp-und"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Underlined, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.IsTrue(component.Find(".bit-drp").ClassList.Contains("bit-drp-und"));
    }

    [TestMethod]
    public void BitDropdownDescriptionShouldDescribeTheDropdown()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // Nothing is described, so nothing points at an element that is not there.
        Assert.IsFalse(component.Find("[role=combobox]").HasAttribute("aria-describedby"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Description, "Pick the one you like");
        });

        var description = component.Find(".bit-drp-des");
        Assert.AreEqual("Pick the one you like", description.TextContent.Trim());

        // Both the combobox and the editable input it wraps are described by it, so the text is read
        // along with the dropdown instead of being left as text that only happens to sit under it.
        Assert.AreEqual(description.GetAttribute("id"), component.Find("[role=combobox]").GetAttribute("aria-describedby"));
        Assert.AreEqual(description.GetAttribute("id"), component.Find(".bit-drp-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownDescriptionTemplateShouldReplaceTheDescription()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Description, "Plain text");
            parameters.Add(p => p.DescriptionTemplate, "<b>Templated</b>");
        });

        var description = component.Find(".bit-drp-des");

        Assert.AreEqual("Templated", description.TextContent.Trim());
        Assert.AreEqual(description.GetAttribute("id"), component.Find("[role=combobox]").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownChipTemplateShouldReplaceTheChipContent()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DefaultValues, new[] { "f-app" });
            parameters.Add(p => p.ChipTemplate, (BitDropdownItem<string> item) =>
                builder => builder.AddContent(0, $"[{item.Text}]"));
        });

        var chip = component.Find(".bit-drp-chp");

        // The template draws the content of the chip; the remove button is still rendered after it, so
        // a chip stays removable however it is drawn.
        Assert.IsTrue(chip.TextContent.Contains("[Apple]"));
        Assert.AreEqual(1, component.FindAll(".bit-drp-crb").Count);
    }

    [TestMethod]
    public void BitDropdownSelectionShouldFollowAValuesCollectionMutatedInPlace()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var values = new List<string?> { "f-app" };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Values, values);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual(1, component.Instance.SelectedItems.Count);

        // The selection is looked up in a set built from Values, which a parameter set has to rebuild:
        // a consumer that mutates the same collection instead of replacing it would otherwise keep
        // seeing the selection it had when the set was built.
        values.Add("f-ban");
        component.Render(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Values, values);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual(2, component.Instance.SelectedItems.Count);
    }

    [TestMethod]
    public void BitDropdownHomeAndEndShouldJumpFromTheClosedTrigger()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");

        // Reaching the last item of a long list should not take opening it and then pressing a second
        // key, so Home and End jump to the ends of the list from the closed dropdown as well.
        wrapper.KeyDown(Key.End);

        Assert.IsTrue(component.Instance.IsOpen);
        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual("last", invocations[^1].Arguments[1]);

        wrapper.KeyDown(Key.Escape);
        wrapper.KeyDown(Key.Home);

        invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual("first", invocations[^1].Arguments[1]);
    }

    [TestMethod]
    public void BitDropdownMaxHeightShouldReachTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MaxHeight, 180);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // The callout sets the height of its scrollable list from the viewport with an inline style, so
        // a cap the consumer asks for can only be applied there - a stylesheet rule would never win.
        var toggle = Context.JSInterop.Invocations["BitBlazorUI.Callouts.toggle"];
        // The cap is the 18th argument of the positioning call; the ones after it are the optional extras
        // (the arrow, the gap and the dismissal opt-out) that only the callout component itself passes.
        Assert.AreEqual(180, toggle[^1].Arguments[17]);
    }

    [TestMethod]
    public void BitDropdownVirtualizeShouldScrollToTheSelectedItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.ItemSize, 40);
            parameters.Add(p => p.DefaultValue, "300");
            parameters.Add(p => p.Items, GetRangeDropdownItems(500));
        });

        component.Find(".bit-drp-wrp").Click();

        // Only the items around the visible window exist in the DOM, so a selection further down cannot
        // be found - let alone focused - before the list has been scrolled to it. The index it sits at,
        // and the height of a row, are what the scroll is computed from.
        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual("selected", invocations[^1].Arguments[1]);
        Assert.AreEqual(299, invocations[^1].Arguments[4]);
        Assert.AreEqual(40, invocations[^1].Arguments[5]);
    }

    [TestMethod]
    public void BitDropdownSelectedItemIndexShouldNotBeReportedWithoutVirtualization()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "f-ban");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Every item is in the DOM here, so the selected one is found by its own markup and there is
        // nothing to scroll to first.
        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual("selected", invocations[^1].Arguments[1]);
        Assert.AreEqual(-1, invocations[^1].Arguments[4]);
    }

    [TestMethod]
    public void BitDropdownValueComparerShouldDecideWhichItemAValueSelects()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = GetShortDropdownItems();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "F-APP");
            parameters.Add(p => p.Items, items);
        });

        // The default equality of the value type is case sensitive, so a value that only differs in case
        // names no item at all.
        Assert.AreEqual(0, component.Instance.SelectedItems.Count);
        Assert.IsNull(component.Instance.SelectedItem);

        component.Render(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "F-APP");
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.ValueComparer, StringComparer.OrdinalIgnoreCase);
        });

        // A comparer of your own is what a value arriving from a form, a query string or a fresh fetch
        // needs to be recognized as the item it names.
        Assert.AreEqual("Apple", component.Instance.SelectedItem?.Text);
    }

    [TestMethod]
    public void BitDropdownValueComparerShouldGovernTheMultiSelectLookup()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ValueComparer, StringComparer.OrdinalIgnoreCase);
            parameters.Add(p => p.DefaultValues, new[] { "F-APP", "V-BRO" });
        });

        // The set the selection is looked up in has to answer exactly what a scan of Values would, so
        // the fast path is built with the same comparer as every other comparison.
        Assert.AreEqual(2, component.Instance.SelectedItems.Count);
        CollectionAssert.AreEqual(new[] { "Apple", "Broccoli" }, component.Instance.SelectedItems.Select(i => i.Text).ToArray());

        var options = component.FindAll("[role=option]");
        Assert.AreEqual("true", options[0].GetAttribute("aria-selected"));
        Assert.AreEqual("false", options[1].GetAttribute("aria-selected"));
        Assert.AreEqual("true", options[3].GetAttribute("aria-selected"));
    }

    [TestMethod]
    public void BitDropdownComboShouldShowWhichItemEnterWouldTake()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        // Enter reads what the input actually holds rather than the (possibly debounced) search term.
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("b");

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.AutoSelectFirstMatch, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Nothing is typed yet, so there is nothing Enter would take and nothing to point at.
        Assert.AreEqual(0, component.FindAll(".bit-drp-ctg").Count);
        Assert.IsFalse(component.Find(".bit-drp-inp").HasAttribute("aria-activedescendant"));

        component.Find(".bit-drp-inp").Input("b");

        // A partially typed term stands for the first item it still matches, and the list says so before
        // Enter is pressed rather than only after - by sight, and through aria-activedescendant for the
        // users who have none.
        var target = component.Find(".bit-drp-ctg");
        Assert.AreEqual("Banana", target.TextContent.Trim());
        Assert.AreEqual(target.GetAttribute("id"), component.Find(".bit-drp-inp").GetAttribute("aria-activedescendant"));

        component.Find(".bit-drp-inp").KeyDown(Key.Enter);

        Assert.AreEqual("f-ban", component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownComboShouldPointAtTheExactMatchWithoutAutoSelect()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Without AutoSelectFirstMatch only a term that names an item exactly commits to anything, so a
        // partial one points at nothing...
        component.Find(".bit-drp-inp").Input("ban");
        Assert.AreEqual(0, component.FindAll(".bit-drp-ctg").Count);

        // ...while the full name of an item is a commit that stands, and is shown as one.
        component.Find(".bit-drp-inp").Input("Banana");
        Assert.AreEqual("Banana", component.Find(".bit-drp-ctg").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownShouldAnnounceThatTheSelectionLimitIsReached()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxSelectedItems, 2);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DefaultValues, new[] { "f-app" });
        });

        var liveRegion = component.Find(".bit-drp-lvr");
        Assert.AreEqual(string.Empty, liveRegion.TextContent.Trim());

        component.FindAll("[role=option]")[1].Click();

        // Reaching the limit disables every item that is not selected yet, which is a change only a
        // sighted user notices on their own.
        Assert.AreEqual("Maximum of 2 items selected", component.Find(".bit-drp-lvr").TextContent.Trim());

        component.FindAll("[role=option]")[1].Click();

        // ...and it goes quiet again as soon as there is room, so nothing keeps saying a limit that no
        // longer holds.
        Assert.AreEqual(string.Empty, component.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownMaxSelectedItemsTextShouldBeCustomizable()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxSelectedItems, 1);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DefaultValues, new[] { "f-app" });
            parameters.Add(p => p.MaxSelectedItemsText, "Höchstens {0} Einträge");
        });

        Assert.AreEqual("Höchstens 1 Einträge", component.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownReselectShouldFollowTheValueAndNotTheInstance()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var selected = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnSelectItem, (BitDropdownItem<string> _) => selected++);
        });

        // The items are rebuilt on every render here, so the option carrying the current value is a
        // different instance each time - and picking it is still a reselection, which only Reselectable
        // reports.
        component.FindAll("[role=option]")[0].Click();
        Assert.AreEqual(0, selected);

        component.FindAll("[role=option]")[1].Click();
        Assert.AreEqual(1, selected);
    }

    private void HandleValueChanged(string value)
    {
        _bitDropdownValue = value;
    }

    private void HandleValuesChanged(IEnumerable<string?>? values)
    {
        _bitDropdownValues = values;
    }

    // The ComboBox mode filters through the input of the dropdown itself, so the search box is not
    // rendered there and the reference to its input is never assigned. Opening the callout used to
    // focus that reference all the same, which throws rather than doing nothing.
    [TestMethod]
    public void BitDropdownShowSearchBoxShouldStayInertInTheComboMode()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoFocusSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        Assert.AreEqual(0, component.FindAll(".bit-drp-sin").Count);
        Assert.IsNull(component.Instance.SearchInputElement);

        // The same key press that opens a non-combo dropdown onto its search box.
        component.Find(".bit-drp-wrp").KeyDown(Key.Enter);
    }

    // A dropdown that is not typed into is named after the element that shows the selection, and an
    // input inside that element would contribute its value to the name, making the field report back
    // whatever is being typed. In the ComboBox mode the input is the combobox and names itself after
    // the label, so its value never reaches the name in the first place.
    [TestMethod]
    public void BitDropdownComboInputShouldStayOutOfTheTriggerAccessibleName()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Value, "f-app");
        });

        var labelledBy = component.Find(".bit-drp-wrp").GetAttribute("aria-labelledby");
        var namedBy = component.Find($"#{labelledBy!.Split(' ')[^1]}");

        Assert.AreEqual("Apple", namedBy.TextContent.Trim());
        Assert.AreEqual(0, namedBy.QuerySelectorAll("input").Length);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Value, "f-app");
        });

        var comboInput = component.Find(".bit-drp-inp");

        Assert.AreEqual(1, component.FindAll(".bit-drp-inp").Count);
        Assert.AreEqual(component.Find(".bit-drp-lbl").GetAttribute("id"), comboInput.GetAttribute("aria-labelledby"));
        Assert.IsFalse(component.Find(".bit-drp-wrp").HasAttribute("aria-labelledby"));
    }

    // A live region only announces while it is in the accessibility tree, and the callout is hidden
    // whenever it is closed - which is exactly when the loading state has to be announced.
    [TestMethod]
    public void BitDropdownLiveRegionShouldLiveOutsideTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingText, "Fetching");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var liveRegion = component.Find(".bit-drp-lvr");

        Assert.AreEqual("Fetching", liveRegion.TextContent.Trim());
        Assert.IsNull(liveRegion.Closest(".bit-drp-cal"));
        Assert.IsNotNull(liveRegion.Closest(".bit-drp"));
    }

    // The placeholder and the chips display sit in the same element, so the one must not swallow the
    // other while nothing is selected yet.
    [TestMethod]
    public void BitDropdownChipsShouldStillShowThePlaceholderWhenNothingIsSelected()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Placeholder, "Select options");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual("Select options", component.Find(".bit-drp-tdp").TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Placeholder, "Select options");
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Values, new[] { "f-app" });
        });

        Assert.AreEqual(1, component.FindAll(".bit-drp-chp").Count);
        Assert.AreEqual("Apple", component.Find(".bit-drp-tdp").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownDynamicShouldOfferToCreateTheTypedTextAsAnItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Nothing is typed, so there is nothing to create out of.
        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn").Count);

        component.Find(".bit-drp-inp").Input("Kiwi");

        // A term that names no item is one the list offers to create, and the ComboBox input points at
        // that offer, because it is exactly what Enter would take.
        var dynamicItem = component.Find(".bit-drp-dyn");
        Assert.AreEqual("Add \"Kiwi\"", dynamicItem.TextContent.Trim());
        Assert.AreEqual("option", dynamicItem.GetAttribute("role"));
        Assert.AreEqual(dynamicItem.GetAttribute("id"), component.Find(".bit-drp-inp").GetAttribute("aria-activedescendant"));

        // The empty state is not shown beside it: a list that says "no results" while offering to create
        // the very thing that was searched for contradicts itself.
        Assert.AreEqual(0, component.FindAll(".bit-drp-emp, .bit-drp-nor").Count);

        // A term that names an existing item is a selection rather than a creation, so the offer goes.
        component.Find(".bit-drp-inp").Input("Apple");
        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn").Count);
    }

    [TestMethod]
    public void BitDropdownDynamicItemShouldCommitTheTypedTextWhenItIsClicked()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        BitDropdownItem<string>? added = null;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, item => added = item);
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-inp").Input("Kiwi");

        component.Find(".bit-drp-dyn").Click();

        // Picking the row is the pointer equivalent of pressing Enter: the item is created, reported and
        // selected, and the term it was created from is gone from the input along with the row itself.
        Assert.IsNotNull(added);
        Assert.AreEqual("Kiwi", added!.Text);
        CollectionAssert.AreEqual(new[] { "Kiwi" }, component.Instance.Values!.ToArray());
        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn").Count);

        // A multi select callout stays open so the next term can be typed right away.
        Assert.IsTrue(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(false),
      DataRow(true)
    ]
    public void BitDropdownDynamicShouldCommitTheTypedTextWhenItIsLeftWithTab(bool multiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var added = new List<BitDropdownItem<string>>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, multiSelect);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> i) => added.Add(i));
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        component.Find(".bit-drp-inp").Input("Kiwi");
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);

        // What was typed is kept as Enter would have kept it, and the list closes in either mode: the focus is moving on.
        Assert.AreEqual("Kiwi", added.Single().Text);
        Assert.AreEqual("Kiwi", (multiSelect ? component.Instance.SelectedItems.Single() : component.Instance.SelectedItem)?.Value);
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.IsTrue(component.Find(".bit-drp-inp").GetAttribute("value").HasNoValue());

        // The change event the browser raises on the blur restates a text that is committed already.
        component.Find(".bit-drp-inp").Change("Kiwi");
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);

        Assert.AreEqual(1, added.Count);
        Assert.AreEqual("Kiwi", (multiSelect ? component.Instance.SelectedItems.Single() : component.Instance.SelectedItem)?.Value);
    }

    [TestMethod]
    public void BitDropdownDynamicShouldSelectTheItemTheTypedTextNamesWhenItIsLeftWithTab()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var addCount = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++);
        });

        component.Find(".bit-drp-inp").Input("apple");
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);

        Assert.AreEqual("f-app", component.Instance.Value);
        Assert.AreEqual(0, addCount);
    }

    [TestMethod]
    public void BitDropdownDynamicShouldCommitTheTypedTextWhenItIsLeftWithAClickOutside()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        BitDropdownItem<string>? added = null;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, item => added = item);
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        component.Find(".bit-drp-inp").Input("Kiwi");
        component.Find(".bit-drp-ovl").Click();

        Assert.AreEqual("Kiwi", added?.Text);
        Assert.AreEqual("Kiwi", component.Instance.Value);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownDynamicTabInTheResponsivePanelShouldCommitFromItsInputAlone(bool fromTheInput)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", _ => true).SetResult(true);

        var addCount = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++);
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-icb").FocusIn();
        component.Find(".bit-drp-icb").Input("App");

        int CountFocuses() => Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");
        var focuses = CountFocuses();

        if (fromTheInput)
        {
            component.Find(".bit-drp-icb").KeyDown(Key.Tab);
        }
        else
        {
            // The arrow keys took the focus from the input to an option, whose text the typed one only led to.
            component.Find(".bit-drp-icb").FocusOut();
            component.FindAll("[role=option]").Last().KeyDown(Key.Tab);
        }

        Assert.AreEqual(fromTheInput ? 1 : 0, addCount);
        Assert.AreEqual(fromTheInput ? "App" : null, component.Instance.Value);

        // Either way the panel closes and hands the focus back to the field.
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(focuses + 1, CountFocuses());
    }

    [TestMethod]
    public void BitDropdownDynamicShouldStillDropTheTypedTextOnEscape()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var addCount = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++);
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        component.Find(".bit-drp-inp").Input("Kiwi");
        component.Find(".bit-drp-inp").KeyDown(Key.Escape);
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);

        // Escape is the way to take a text back, so leaving the field afterwards has nothing to keep.
        Assert.AreEqual(0, addCount);
        Assert.IsNull(component.Instance.Value);
        Assert.IsNull(component.Instance.SelectedItem);
    }

    [TestMethod]
    public void BitDropdownComboWithoutDynamicShouldDropTheTypedTextWhenItIsLeft()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-inp").Input("Apple");
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);
        Assert.IsNull(component.Instance.Value);

        component.Find(".bit-drp-inp").Input("Apple");
        component.Find(".bit-drp-ovl").Click();
        Assert.IsNull(component.Instance.Value);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownDynamicShouldNotCommitTheTextThatLedToAPick(bool clickOutside)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var addCount = 0;
        var component = RenderDynamicCombo(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++);
        });

        component.Find(".bit-drp-inp").Input("App");
        component.FindAll("[role=option]").Single(o => o.TextContent.Trim() == "Apple").Click();
        Assert.IsTrue(component.Instance.IsOpen);

        if (clickOutside)
        {
            component.Find(".bit-drp-ovl").Click();
        }
        else
        {
            component.Find(".bit-drp-inp").KeyDown(Key.Tab);
        }

        Assert.AreEqual("f-app", component.Instance.SelectedItems.Single().Value);
        Assert.AreEqual(0, addCount);
        Assert.IsFalse(component.Instance.IsOpen);

        // A text typed after the pick is a new one, not the filter of that pick.
        component.Find(".bit-drp-inp").Input("Kiwi");
        component.Find(".bit-drp-ovl").Click();
        Assert.AreEqual(1, addCount);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public void BitDropdownDynamicShouldNotCommitOnAClickOutsideOnceTheFocusIsInTheList(bool backToTheInput)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var addCount = 0;
        var component = RenderDynamicCombo(parameters => parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++));

        component.Find(".bit-drp-inp").FocusIn();
        component.Find(".bit-drp-inp").Input("App");
        component.Find(".bit-drp-inp").FocusOut();
        component.Find(".bit-drp-scn").FocusIn();

        if (backToTheInput)
        {
            component.Find(".bit-drp-inp").FocusIn();
        }

        component.Find(".bit-drp-ovl").Click();

        Assert.AreEqual(backToTheInput ? 1 : 0, addCount);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(50, 20, 0),
      DataRow(50, 300, 1)
    ]
    public void BitDropdownDynamicShouldNotCommitOnAClickOverItsOwnField(double x, double y, int expectedAdds)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        SetupFieldRect(left: 10, top: 10, width: 200, height: 32);

        var addCount = 0;
        var component = RenderDynamicCombo(parameters => parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++));

        component.Find(".bit-drp-inp").Input("Kiwi");
        component.Find(".bit-drp-ovl").Click(new MouseEventArgs { ClientX = x, ClientY = y });

        Assert.AreEqual(expectedAdds, addCount);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(false, false),
      DataRow(false, true),
      DataRow(true, false),
      DataRow(true, true)
    ]
    public void BitDropdownDynamicShouldCloseBeforeASlowOnDynamicAdd(bool multiSelect, bool clickOutside)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var save = new TaskCompletionSource();
        var addCount = 0;
        var component = RenderDynamicCombo(parameters =>
        {
            parameters.Add(p => p.MultiSelect, multiSelect);
            parameters.Add(p => p.OnDynamicAdd, async (BitDropdownItem<string> _) =>
            {
                addCount++;
                await save.Task;
            });
        });

        int CountFocuses() => Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus");
        int CountToggles() => Context.JSInterop.Invocations.Count(i => i.Identifier == "BitBlazorUI.Callouts.toggle");

        component.Find(".bit-drp-inp").Input("Kiwi");
        var focuses = CountFocuses();

        if (clickOutside)
        {
            component.Find(".bit-drp-ovl").Click();
        }
        else
        {
            component.Find(".bit-drp-inp").KeyDown(Key.Tab);
        }

        // The save is still running, and everything the user sees is done.
        Assert.AreEqual(1, addCount);
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(focuses + (clickOutside ? 1 : 0), CountFocuses());
        Assert.IsTrue(component.Markup.Contains("Kiwi"));

        // The user comes back and types another text, which the end of the save leaves alone.
        component.Find(".bit-drp-inp").Input("Man");
        focuses = CountFocuses();
        var toggles = CountToggles();

        component.InvokeAsync(save.SetResult);

        component.WaitForAssertion(() => Assert.IsTrue(save.Task.IsCompleted));
        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual("Man", component.Find(".bit-drp-inp").GetAttribute("value"));
        Assert.AreEqual(focuses, CountFocuses());
        Assert.AreEqual(toggles, CountToggles());
    }

    [TestMethod,
      DataRow(false, false),
      DataRow(false, true),
      DataRow(true, false)
    ]
    public void BitDropdownDynamicShouldCommitOnceWhenItIsLeftAgainDuringASlowClose(bool multiSelect, bool reselectable)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var close = new TaskCompletionSource();
        var added = new List<string?>();
        var component = RenderDynamicCombo(parameters =>
        {
            parameters.Add(p => p.MultiSelect, multiSelect);
            parameters.Add(p => p.Reselectable, reselectable);
            parameters.Add(p => p.IsOpenChanged, (bool isOpen) => isOpen ? Task.CompletedTask : close.Task);
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> item) => added.Add(item.Text));
        });

        string?[] Selected() => [.. multiSelect ? component.Instance.SelectedItems.Select(i => i.Value) : [component.Instance.Value]];

        component.Find(".bit-drp-inp").Input("Kiwi");
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);
        component.InvokeAsync(close.SetResult);

        component.WaitForAssertion(() => CollectionAssert.AreEqual(new[] { "Kiwi" }, added));
        CollectionAssert.AreEqual(new[] { "Kiwi" }, Selected());

        // Another text is another commit.
        component.Find(".bit-drp-inp").Input("Mango");
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);

        CollectionAssert.AreEqual(new[] { "Kiwi", "Mango" }, added);
        CollectionAssert.AreEqual(multiSelect ? new[] { "Kiwi", "Mango" } : ["Mango"], Selected());
    }

    [TestMethod,
      DataRow("Kiwi", false, "s-kiwi"),
      DataRow("Kiw", true, "s-kiwi"),
      DataRow("Mango", true, "Mango")
    ]
    public void BitDropdownDynamicShouldAskTheItemsProviderForTheTextItIsLeftWith(string text, bool autoSelectFirstMatch, string expected)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        BitDropdownItem<string>[] server = [new() { Text = "Apple", Value = "s-apple" }, new() { Text = "Kiwi", Value = "s-kiwi" }];
        var searches = new List<string?>();
        var addCount = 0;

        ValueTask<BitDropdownItemsProviderResult<BitDropdownItem<string>>> provider(BitDropdownItemsProviderRequest<BitDropdownItem<string>> request)
        {
            searches.Add(request.Search);
            var found = server.Where(i => request.Search is null || i.Text!.StartsWith(request.Search)).ToList();
            return ValueTask.FromResult(BitDropdownItemsProviderResult.From<BitDropdownItem<string>>(found, found.Count));
        }

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 60_000);
            parameters.Add(p => p.ItemsProvider, provider);
            parameters.Add(p => p.AutoSelectFirstMatch, autoSelectFirstMatch);
            parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++);
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
        });

        component.Find(".bit-drp-inp").Input(text);
        component.Find(".bit-drp-inp").KeyDown(Key.Tab);

        CollectionAssert.Contains(searches, text);
        Assert.AreEqual(expected, component.Instance.Value);
        Assert.AreEqual(expected, component.Instance.SelectedItem?.Value);
        Assert.AreEqual(expected == text ? 1 : 0, addCount);
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod,
      DataRow(true),
      DataRow(false)
    ]
    public async Task BitDropdownDynamicShouldCommitWhenTheScriptClosesItForAClickAlone(bool byClick)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.takeClickDismissal", _ => true).SetResult(byClick);

        var addCount = 0;
        var component = RenderDynamicCombo(parameters => parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++));

        component.Find(".bit-drp-inp").Input("Kiwi");
        await component.InvokeAsync(component.Instance._CloseCalloutBeforeAnotherCalloutIsOpened);

        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual(byClick ? 1 : 0, addCount);
        Assert.AreEqual(byClick ? "Kiwi" : null, component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownDynamicShouldLeaveTheTabOfAnImeCompositionAlone()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var addCount = 0;
        var component = RenderDynamicCombo(parameters => parameters.Add(p => p.OnDynamicAdd, (BitDropdownItem<string> _) => addCount++));

        component.Find(".bit-drp-inp").Input("きう");
        component.Find(".bit-drp-inp").KeyDown(new KeyboardEventArgs { Key = "Tab", IsComposing = true });

        Assert.AreEqual(0, addCount);
        Assert.IsTrue(component.Instance.IsOpen);

        component.Find(".bit-drp-inp").KeyDown(Key.Tab);
        Assert.AreEqual(1, addCount);
    }

    [TestMethod]
    public void BitDropdownShouldSurviveAFormatThatCannotBeFilledIn()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderDynamicCombo(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxDisplayedItems, 1);
            parameters.Add(p => p.OverflowTextFormat, "{1} more");
            parameters.Add(p => p.DynamicItemTextFormat, "Create {0");
            parameters.Add(p => p.ChipsRemoveButtonAriaLabel, "{1} entfernen");
            parameters.Add(p => p.DefaultValues, ["f-app", "f-ban"]);
        });

        component.Find(".bit-drp-inp").Input("Kiwi");

        Assert.IsTrue(component.FindAll("button").Any(b => b.GetAttribute("aria-label") == "Remove Apple"));
        Assert.IsTrue(component.Markup.Contains("+1"));
        Assert.IsTrue(component.FindAll("[role=option]").Any(o => o.TextContent.Trim() == "Add \"Kiwi\""));
    }

    // The rect the script answers with is internal, so its handler is made through reflection.
    private void SetupFieldRect(double left, double top, double width, double height)
    {
        var type = typeof(BitDropdownParams<,>).Assembly.GetType("Bit.BlazorUI.BoundingClientRect")!;
        var rect = Activator.CreateInstance(type)!;
        void Set(string name, double value) => type.GetProperty(name)!.SetValue(rect, value);
        Set("Left", left);
        Set("Top", top);
        Set("Width", width);
        Set("Height", height);
        Set("Right", left + width);
        Set("Bottom", top + height);

        InvocationMatcher matcher = invocation => invocation.Identifier == "BitBlazorUI.Utils.getBoundingClientRect";
        var setup = typeof(BunitJSInteropSetupExtensions).GetMethods()
                                                         .Single(m => m.Name == nameof(BunitJSInteropSetupExtensions.Setup)
                                                                   && m.GetParameters() is [_, { ParameterType: var second }, _] && second == typeof(InvocationMatcher));
        var handler = setup.MakeGenericMethod(type).Invoke(null, [Context.JSInterop, matcher, false])!;
        handler.GetType().GetMethod("SetResult")!.Invoke(handler, [rect]);
    }

    private IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> RenderDynamicCombo(
        Action<ComponentParameterCollectionBuilder<BitDropdown<BitDropdownItem<string>, string>>> configure)
    {
        return RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DynamicValueGenerator, (BitDropdownItem<string>? item) => item?.Text ?? string.Empty);
            configure(parameters);
        });
    }

    [TestMethod]
    public void BitDropdownDynamicItemTextFormatShouldBeCustomizable()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DynamicItemTextFormat, "Create the new tag '{0}'");
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-inp").Input("Kiwi");

        Assert.AreEqual("Create the new tag 'Kiwi'", component.Find(".bit-drp-dyn").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownDynamicItemShouldNotOfferWhatTheCommitWouldRefuse()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxSelectedItems, 1);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Values, new[] { "f-app" });
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-inp").Input("Kiwi");

        // The selection limit leaves no room for another item, so the row would offer an addition the
        // commit refuses.
        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn").Count);

        // A term that names one of the selections already is the same story from the other side.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Values, new[] { "f-app" });
        });

        component.Find(".bit-drp-inp").Input("apple");
        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn").Count);
    }

    [TestMethod]
    public void BitDropdownDynamicItemShouldNotBeOfferedInAReadOnlyDropdown()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-inp").Input("Kiwi");

        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn").Count);
    }

    [TestMethod]
    public void BitDropdownComboTypingShouldRevealTheCalloutWithoutImmediate()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var searches = new List<string?>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnSearch, v => searches.Add(v));
        });

        Assert.IsFalse(component.Instance.IsOpen);

        // A combo box filters as it is typed whatever Immediate says, so the list it filters has to be
        // on the screen: typing at a closed dropdown filtered a list nobody could see.
        component.Find(".bit-drp-inp").Input("app");

        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual(1, component.FindAll(".bit-drp-itm").Count);
        CollectionAssert.AreEqual(new[] { "app" }, searches);

        // The commit of the very term the input handler already searched for reports nothing new.
        component.Find(".bit-drp-inp").Change("app");
        CollectionAssert.AreEqual(new[] { "app" }, searches);
    }

    [TestMethod]
    public void BitDropdownDividerShouldNotBeExposedAsAListboxChild()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, GetDropdownItems());
        });

        // The only children a listbox may have are its options and their groups, and a rule between two
        // groups carries nothing a screen reader has to hear, so it is drawn for the eye alone.
        var divider = component.Find(".bit-drp-sep");
        Assert.AreEqual("presentation", divider.GetAttribute("role"));
        Assert.AreEqual("true", divider.GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitDropdownLoadingShouldMarkTheListboxAsBusy()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual("true", component.Find(".bit-drp-scn").GetAttribute("aria-busy"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Loading, false);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.IsFalse(component.Find(".bit-drp-scn").HasAttribute("aria-busy"));
    }

    [TestMethod]
    public async Task BitDropdownFocusHelpersShouldDoNothingWithoutTheirElement()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // The search box lives in the callout, so while the callout is closed there is no element to
        // report - and none to focus either, which used to throw on a reference that was never assigned.
        Assert.IsNull(component.Instance.SearchInputElement);
        Assert.IsNull(component.Instance.ComboInputElement);

        await component.InvokeAsync(async () => await component.Instance.FocusSearchInputAsync());
        await component.InvokeAsync(async () => await component.Instance.FocusComboInputAsync());
    }

    [TestMethod]
    public void BitDropdownNoWrapNavigationShouldReachTheFocusHelper()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Whether the arrow keys wrap around is decided where the focus is actually moved, which is the
        // JS side, so the parameter has to be part of every call that moves it.
        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual(false, invocations[^1].Arguments[6]);

        component.Render(parameters =>
        {
            parameters.Add(p => p.NoWrapNavigation, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").KeyDown(Key.Down);

        invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual(true, invocations[^1].Arguments[6]);
    }

    [TestMethod]
    public void BitDropdownSearchBoxShouldReplaceTheTypeAhead()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        var callout = component.Find(".bit-drp-cal");
        callout.KeyDown(Key.Get('b'));

        // Without a search box a printable key is a type-ahead, which is a move of the focus.
        var invocations = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"];
        Assert.AreEqual("char", invocations[^1].Arguments[1]);
        Assert.AreEqual("b", invocations[^1].Arguments[2]);

        var countBefore = invocations.Count;

        component.Render(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        callout.KeyDown(Key.Get('b'));

        // With one, the key belongs to the search box - the keydown listener of Dropdowns.ts hands it
        // back to it - so the component must not move the focus away from the field being typed into.
        Assert.AreEqual(countBefore, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"].Count);
    }

    // What each key typed into the list handed the script: the search string, whether the focused option is searched
    // too, and the culture it is matched in.
    private List<(string? Text, bool FromCurrent, string? Culture)> TypeaheadSearches()
    {
        return Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"]
                      .Where(i => (string?)i.Arguments[1] == "char")
                      .Select(i => ((string?)i.Arguments[2], (bool)i.Arguments[7]!, (string?)i.Arguments[8]))
                      .ToList();
    }

    private IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> RenderOpenForTypeahead()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        return component;
    }

    [TestMethod]
    public void BitDropdownTypeaheadShouldCycleWhenTheSameLetterIsTypedAgainInTheOtherCase()
    {
        var component = RenderOpenForTypeahead();

        component.Find(".bit-drp-cal").KeyDown(Key.Get('b'));
        component.Find(".bit-drp-cal").KeyDown(Key.Get('B'));

        CollectionAssert.AreEqual(new[] { ("b", false), ("b", false) },
                                  TypeaheadSearches().Select(s => (s.Text, s.FromCurrent)).ToList());
    }

    [TestMethod]
    public void BitDropdownTypeaheadShouldSearchAStringTypedFurtherFromTheFocusedOption()
    {
        var component = RenderOpenForTypeahead();

        component.Find(".bit-drp-cal").KeyDown(Key.Get('b'));
        component.Find(".bit-drp-cal").KeyDown(Key.Get('r'));

        CollectionAssert.AreEqual(new[] { ("b", false), ("br", true) },
                                  TypeaheadSearches().Select(s => (s.Text, s.FromCurrent)).ToList());
    }

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("sv-SE")]
    public void BitDropdownTypeaheadShouldHandTheScriptTheCurrentCultureToMatchIn(string name)
    {
        var culture = System.Globalization.CultureInfo.CurrentCulture;
        System.Globalization.CultureInfo.CurrentCulture = System.Globalization.CultureInfo.GetCultureInfo(name);

        try
        {
            var component = RenderOpenForTypeahead();

            component.Find(".bit-drp-cal").KeyDown(Key.Get('b'));

            Assert.AreEqual(name, TypeaheadSearches().Single().Culture);
        }
        finally
        {
            System.Globalization.CultureInfo.CurrentCulture = culture;
        }
    }

    [TestMethod]
    public void BitDropdownTypeaheadShouldStartOverWhenTheListIsOpenedAgain()
    {
        var component = RenderOpenForTypeahead();

        component.Find(".bit-drp-cal").KeyDown(Key.Get('b'));
        component.Find(".bit-drp-cal").KeyDown(Key.Escape);
        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-cal").KeyDown(Key.Get('r'));

        CollectionAssert.AreEqual(new[] { ("b", false), ("r", false) },
                                  TypeaheadSearches().Select(s => (s.Text, s.FromCurrent)).ToList());
    }

    [TestMethod]
    public void BitDropdownTypingOnTheClosedTriggerShouldGoIntoTheSearchBox()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
        });

        var trigger = component.Find(".bit-drp-wrp");
        trigger.KeyDown(Key.Get('b'));

        // The key opens the list, and it is the search box that it lands in: the callout leaves every
        // printable key to that box, so a type-ahead here would spend the character on a focus move and
        // drop it from the term the next characters go on building.
        Assert.IsTrue(component.Instance.IsOpen);
        Assert.AreEqual("b", component.Find(".bit-drp-sin").GetAttribute("value"));
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusItem"].Count);

        // The box takes the focus with the caret behind that character, so the browser types the rest of
        // the term into it natively rather than in front of what is already there.
        var focus = Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.focusSearchBox"];
        Assert.AreEqual(1, focus[^1].Arguments[1]);

        trigger.KeyDown(Key.Get('a'));

        Assert.AreEqual("ba", component.Find(".bit-drp-sin").GetAttribute("value"));
    }

    [TestMethod]
    public void BitDropdownOverlayShouldCarryOnlyItsDisplayAndItsOwnStyle()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Style, "margin:1rem;--bit-Dropdown-overlay-background:rgba(0,0,0,.4)");
            parameters.Add(p => p.Styles, new BitDropdownClassStyles { Root = "--bit-Dropdown-accent-color:red", Overlay = "z-index:9" });
        });

        // The overlay is relocated to the body along with the callout, and the public variables reach it the
        // same way they reach the callout - through what Callouts.ts carries from the root - so its inline
        // style is only the display the component toggles it with, followed by Styles.Overlay.
        Assert.AreEqual("display:none;z-index:9", component.Find(".bit-drp-ovl").GetAttribute("style"));

        var root = component.Find(".bit-drp").GetAttribute("style");
        Assert.IsNotNull(root);
        StringAssert.Contains(root, "margin:1rem");
        StringAssert.Contains(root, "--bit-Dropdown-overlay-background:rgba(0,0,0,.4)");
        StringAssert.Contains(root, "--bit-Dropdown-accent-color:red");
    }

    [TestMethod]
    public void BitDropdownMinSearchLengthShouldSayHowManyCharactersAreMissing()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.MinSearchLength, 3);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Nothing typed yet, so the full list under the search box needs no explaining.
        Assert.AreEqual(0, component.FindAll(".bit-drp-shn").Count);

        component.Find(".bit-drp-sin").Input("a");

        // The list is still the whole list, which is the one state where what is on the screen has
        // nothing to do with what was typed - so it is said, on the screen and to a screen reader alike.
        Assert.AreEqual("Type 2 more characters to search", component.Find(".bit-drp-shn").TextContent.Trim());
        Assert.AreEqual("Type 2 more characters to search", component.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual(4, component.FindAll("[role=option]").Count);

        component.Find(".bit-drp-sin").Input("ap");

        Assert.AreEqual("Type 1 more character to search", component.Find(".bit-drp-shn").TextContent.Trim());

        component.Find(".bit-drp-sin").Input("app");

        // The term filters the list now, so the hint gives way to the result count.
        Assert.AreEqual(0, component.FindAll(".bit-drp-shn").Count);
        Assert.AreEqual("1 result available", component.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownMinSearchLengthTextShouldBeLocalizable()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.MinSearchLength, 4);
            parameters.Add(p => p.MinSearchLengthText, "Noch {0} Zeichen");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("ap");

        Assert.AreEqual("Noch 2 Zeichen", component.Find(".bit-drp-shn").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownMinSearchLengthHintShouldFollowTheComboInput()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.MinSearchLength, 3);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // The ComboBox mode has no search box: the input of the dropdown itself is what the items are
        // filtered by, so it is the text the hint has to be measured against.
        component.Find(".bit-drp-inp").Input("a");

        Assert.AreEqual("Type 2 more characters to search", component.Find(".bit-drp-shn").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownSearchResultCountShouldFollowTheRenderedList()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.HideSelectedItems, true);
            parameters.Add(p => p.Values, new[] { "f-app" });
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("a");

        // Apple, Orange and Banana match, but Apple is already selected and HideSelectedItems takes it
        // out of the list - so counting it would announce a result nobody can reach.
        Assert.AreEqual(2, component.FindAll("[role=option]").Count);
        Assert.AreEqual("2 results available", component.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownListboxShouldBeNamedByTheAriaLabelWithoutALabel()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "Fruits");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // Without a label element there is nothing for the listbox to point at, so the name given to the
        // dropdown stands in - a listbox that reports no name at all leaves its options unattributed.
        var listbox = component.Find(".bit-drp-scn");
        Assert.AreEqual("Fruits", listbox.GetAttribute("aria-label"));
        Assert.IsFalse(listbox.HasAttribute("aria-labelledby"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.AriaLabel, "Fruits");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        listbox = component.Find(".bit-drp-scn");
        Assert.IsFalse(listbox.HasAttribute("aria-label"));
        Assert.IsTrue(listbox.HasAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitDropdownCalloutShouldCarryTheDirectionOfTheDropdown()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // The callout is rendered outside the root element (and reparented to the body while open), so
        // it never inherits the direction the root declares - an RTL dropdown on an LTR page would
        // otherwise open a list whose text starts against the wrong edge.
        Assert.AreEqual("rtl", component.Find(".bit-drp-cal").GetAttribute("dir"));

        var undirected = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // Without a direction of its own the callout follows the page, like every other element.
        Assert.IsFalse(undirected.Find(".bit-drp-cal").HasAttribute("dir"));
    }

    [TestMethod]
    public void BitDropdownSearchBoxClearButtonShouldFollowTheTypedTextWithoutImmediate()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.MinSearchLength, 3);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        Assert.AreEqual(0, component.FindAll(".bit-drp-sbc").Count);

        component.Find(".bit-drp-sin").Input("ap");

        // The search itself waits for the input to be committed here, but the parts that describe the
        // field - the clear button and the too-short hint - are about what is in it, so they follow the
        // typing. The list is untouched, since no term has been applied yet.
        Assert.AreEqual(1, component.FindAll(".bit-drp-sbc").Count);
        Assert.AreEqual("Type 1 more character to search", component.Find(".bit-drp-shn").TextContent.Trim());
        Assert.AreEqual(4, component.FindAll("[role=option]").Count);

        component.Find(".bit-drp-sbc").Click();

        // Clearing an uncommitted term only empties the input: there is no search behind it to re-run.
        Assert.AreEqual(0, component.FindAll(".bit-drp-sbc").Count);
        Assert.AreEqual(0, component.FindAll(".bit-drp-shn").Count);
        Assert.IsNull(component.Find(".bit-drp-sin").GetAttribute("value"));
    }

    [TestMethod]
    public void BitDropdownSearchBoxShouldStillClearACommittedTerm()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var searches = new List<string?>();
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnSearch, (string? text) => searches.Add(text));
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Change("app");

        Assert.AreEqual(1, component.FindAll("[role=option]").Count);
        CollectionAssert.AreEqual(new[] { "app" }, searches);

        component.Find(".bit-drp-sbc").Click();

        // A term that was applied is a search to take back, so the list comes back and the callback is
        // told about it - which is what tells an ItemsProvider to stop serving the abandoned term.
        Assert.AreEqual(4, component.FindAll("[role=option]").Count);
        CollectionAssert.AreEqual(new string?[] { "app", null }, searches);
    }

    [TestMethod]
    public void BitDropdownItemsProviderShouldNotKeepTheItemOfAReplacedValue()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        static ValueTask<BitDropdownItemsProviderResult<BitDropdownItem<string>>> provider(BitDropdownItemsProviderRequest<BitDropdownItem<string>> _)
            => ValueTask.FromResult(BitDropdownItemsProviderResult.From<BitDropdownItem<string>>([], 0));

        var initial = new List<BitDropdownItem<string>> { new() { Text = "Apple", Value = "f-app" } };

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.ItemsProvider, provider);
            parameters.Add(p => p.InitialSelectedItems, initial);
        });

        Assert.AreEqual("Apple", component.Find(".bit-drp-tdp").TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.ItemsProvider, provider);
            parameters.Add(p => p.InitialSelectedItems, initial);
            parameters.Add(p => p.Value, "f-ban");
        });

        // The item of a value the provider has not handed over yet is kept, since it usually only means
        // the window it lives in was never fetched - but only while it still stands for the value the
        // dropdown holds, or the trigger goes on naming the selection before it.
        Assert.AreEqual(string.Empty, component.Find(".bit-drp-tdp").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownComboShouldNotCommitADisabledItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("Orange");

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, GetDropdownItemsWithDisabled());
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("Orange");

        // The item the list shows as unavailable is not one a commit may take, so it is not marked as
        // the one Enter is about to select either.
        Assert.AreEqual(0, component.FindAll(".bit-drp-ctg").Count);
        Assert.IsNull(comboInput.GetAttribute("aria-activedescendant"));

        comboInput.KeyDown(Key.Enter);

        // Typing the exact text of a disabled item must not select what clicking it would refuse.
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownComboShouldNotCommitAGroupHeader()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("Fruits");

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, GetDropdownItems());
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("Fruits");
        comboInput.KeyDown(Key.Enter);

        // A header names the items under it and is not one of them, so its text cannot be committed.
        Assert.IsNull(component.Instance.Value);
        Assert.IsNull(component.Instance.SelectedItem);
    }

    [TestMethod]
    public void BitDropdownComboShouldNotCommitAHiddenItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.JSInterop.Setup<string>("BitBlazorUI.Utils.getProperty", _ => true).SetResult("Banana");

        var items = GetShortDropdownItems();
        items[2].IsHidden = true;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, items);
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("Banana");
        comboInput.KeyDown(Key.Enter);

        // An item that is not on the screen cannot be clicked, so it cannot be typed into either.
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownShouldResyncTheSelectionWhenItemsAreMutatedInPlace()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = new List<BitDropdownItem<string>> { new() { Text = "Apple", Value = "f-app" } };

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
            parameters.Add(p => p.Value, "f-ban");
        });

        // The value names an item the list does not hold yet, so the trigger has nothing to show.
        Assert.AreEqual(string.Empty, component.Find(".bit-drp-tdp").TextContent.Trim());

        items.Add(new() { Text = "Banana", Value = "f-ban" });
        component.Render();

        // A list the consumer adds to in place keeps its reference, so the item of an already selected
        // value would otherwise never reach the trigger.
        Assert.AreEqual("Banana", component.Find(".bit-drp-tdp").TextContent.Trim());
        Assert.AreEqual(2, component.FindAll("[role=option]").Count);
    }

    [TestMethod]
    public void BitDropdownClearOnEscapeShouldOnlyClearWithNothingLeftToDismiss()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var clearCount = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        var wrapper = component.Find(".bit-drp-wrp");
        wrapper.KeyDown(Key.Enter);
        Assert.IsTrue(component.Instance.IsOpen);

        wrapper.KeyDown(Key.Escape);

        // The callout is what the first press dismisses; the selection is left alone.
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual("f-app", component.Instance.Value);
        Assert.AreEqual(0, clearCount);

        wrapper.KeyDown(Key.Escape);

        // With nothing left to dismiss the press reaches the selection, through the very same clear the
        // clear button goes through - so it reports itself the same way.
        Assert.IsNull(component.Instance.Value);
        Assert.AreEqual(1, clearCount);
    }

    [TestMethod,
        DataRow(true, false, "f-app", "claim"),
        DataRow(false, false, "f-app", null),
        DataRow(true, true, "f-app", null),
        DataRow(true, false, null, null)
    ]
    public void BitDropdownShouldClaimTheEscapeThatClearsTheSelection(bool clearOnEscape, bool readOnly, string? value, string? claim)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // The field carries data-bit-esc (Utils.claimEscape) for the press it acts on, so a dialog around the
        // dropdown does not close on the press that takes back the selection - and only for that one.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, clearOnEscape);
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.DefaultValue, value);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual(claim, component.Find(".bit-drp-wrp").GetAttribute("data-bit-esc"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDropdownShouldLeaveTheEscapeOfAOneWayBindingAlone(bool multiSelect)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var clearCount = 0;

        // A Value or a Values bound one way refuses the empty selection, so the Escape clears nothing, raises
        // nothing and is not claimed: it goes on to the dialog around the dropdown.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.MultiSelect, multiSelect);
            if (multiSelect)
            {
                parameters.Add(p => p.Values, ["f-app"]);
            }
            else
            {
                parameters.Add(p => p.Value, "f-app");
            }
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");
        Assert.IsFalse(wrapper.HasAttribute("data-bit-esc"));

        wrapper.KeyDown(Key.Escape);

        Assert.AreEqual(0, clearCount);
        Assert.IsFalse(component.Find(".bit-drp-wrp").HasAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitDropdownShouldLeaveAModifiedEscapeAlone()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var clearCount = 0;

        // Utils.claimEscape never claims an Escape with a modifier, so the dialog around the dropdown closes on it -
        // and the selection must not be taken back on the same press.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").KeyDown(Key.Escape + Key.Shift);

        Assert.AreEqual(0, clearCount);
        Assert.AreEqual("f-app", component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownShouldClaimTheEscapeThatClosesTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");
        Assert.IsFalse(wrapper.HasAttribute("data-bit-esc"));

        wrapper.KeyDown(Key.Enter);
        Assert.IsTrue(component.Instance.IsOpen);

        Assert.AreEqual("claim", component.Find(".bit-drp-wrp").GetAttribute("data-bit-esc"));
    }

    [TestMethod,
        DataRow(false, null, null),
        DataRow(true, "f-app", "claim"),
        DataRow(true, null, null)
    ]
    public void BitDropdownComboShouldClaimTheEscapeThatDropsTheTypedTerm(bool clearOnEscape, string? value, string? claim)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        // The ComboBox input drops the term typed into it on Escape, and with nothing typed, nothing open and
        // nothing to clear it leaves the key alone; once a term is typed, the press is the input's.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.ClearOnEscape, clearOnEscape);
            parameters.Add(p => p.DefaultValue, value);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual(claim, component.Find(".bit-drp-inp").GetAttribute("data-bit-esc"));

        component.Find(".bit-drp-inp").Input("ban");

        Assert.AreEqual("claim", component.Find(".bit-drp-inp").GetAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitDropdownShouldKeepTheSelectionOnEscapeWithoutClearOnEscape()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").KeyDown(Key.Escape);

        Assert.AreEqual("f-app", component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownComboClearOnEscapeShouldDropTheTypedTermFirst()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.FocusIn();
        comboInput.Input("ban");
        comboInput.KeyDown(Key.Escape);

        // The typed term (and the callout it revealed) is what this press takes back. The keydown of
        // the input bubbles through the trigger, which must not act on the same press a second time.
        Assert.IsFalse(component.Instance.IsOpen);
        Assert.AreEqual("f-app", component.Instance.Value);

        component.Find(".bit-drp-inp").KeyDown(Key.Escape);

        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownSelectTextOnFocusShouldSelectTheComboInputText()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.SelectTextOnFocus, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // The browser selects the term at the focus event itself, from the mark on the input: a select() sent from .NET
        // in answer to the focus would land on the first letters typed.
        Assert.IsTrue(component.Find(".bit-drp-inp").HasAttribute("data-bit-select-focus"));

        component.Find(".bit-drp-inp").Input("ban");
        component.Find(".bit-drp-inp").FocusIn();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.selectText"].Count);

        // The text of a read-only input cannot be typed over, so it is not selected.
        component.Render(parameters => parameters.Add(p => p.ReadOnly, true));

        Assert.IsFalse(component.Find(".bit-drp-inp").HasAttribute("data-bit-select-focus"));
    }

    [TestMethod]
    public void BitDropdownShouldNotSelectTheComboInputTextWithoutTheParameter()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var comboInput = component.Find(".bit-drp-inp");
        comboInput.Input("ban");
        component.Find(".bit-drp-inp").FocusIn();

        Assert.IsFalse(component.Find(".bit-drp-inp").HasAttribute("data-bit-select-focus"));
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.selectText"].Count);
    }

    [TestMethod]
    public void BitDropdownComboEscapeOnTheTriggerShouldStillCloseTheCallout()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var wrapper = component.Find(".bit-drp-wrp");
        wrapper.KeyDown(Key.Down + Key.Alt);
        Assert.IsTrue(component.Instance.IsOpen);

        // The trigger around the ComboBox input answers the keys the input did not: the focus never
        // reached it here, so nothing else is going to dismiss the callout.
        wrapper.KeyDown(Key.Escape);

        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public async Task BitDropdownShouldSurviveAnItemsProviderReturningTheDefaultResult()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        static ValueTask<BitDropdownItemsProviderResult<BitDropdownItem<string>>> provider(BitDropdownItemsProviderRequest<BitDropdownItem<string>> _)
            => ValueTask.FromResult(default(BitDropdownItemsProviderResult<BitDropdownItem<string>>));

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Virtualize, true);
            parameters.Add(p => p.ItemsProvider, provider);
            parameters.Add(p => p.ItemsProviderDebounceTime, 0);
        });

        component.Find(".bit-drp-wrp").Click();

        // The result is a struct, so a provider that hands back the default one carries no Items
        // collection at all - which must be an empty window rather than a crash.
        await component.InvokeAsync(() => component.Instance.RefreshItemsAsync());

        Assert.AreEqual(0, component.FindAll("[role=option]").Count);
    }

    [TestMethod]
    public void BitDropdownShouldRenderErrorMessageAndMarkItselfInvalid()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.ErrorMessage, "Pick a fruit.");
        });

        var error = component.Find(".bit-drp-erm");
        Assert.AreEqual("Pick a fruit.", error.TextContent.Trim());

        // A message is a rejection, so it gives the dropdown the same look and the same attribute the
        // EditContext would.
        Assert.IsTrue(component.Find(".bit-drp").ClassList.Contains("bit-inv"));

        var trigger = component.Find(".bit-drp-wrp");
        Assert.AreEqual("true", trigger.GetAttribute("aria-invalid"));
        Assert.AreEqual(error.GetAttribute("id"), trigger.GetAttribute("aria-describedby"));

        // Announced the moment it shows up rather than only on the next focus.
        Assert.AreEqual("Pick a fruit.", component.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownInvalidShouldMarkItselfInvalidWithoutAMessage()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsTrue(component.Find(".bit-drp").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-drp-wrp").GetAttribute("aria-invalid"));
        Assert.AreEqual(0, component.FindAll(".bit-drp-erm").Count);
        Assert.IsFalse(component.Find(".bit-drp-wrp").HasAttribute("aria-describedby"));

        // The flag on its own has nothing to say, unless a label gives it something.
        Assert.AreEqual(string.Empty, component.Find(".bit-drp-lvr").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.ErrorMessageAriaLabel, "انتخاب نامعتبر"));

        Assert.AreEqual("انتخاب نامعتبر", component.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual("انتخاب نامعتبر", component.Find($"#{component.Find(".bit-drp-wrp").GetAttribute("aria-describedby")}").TextContent);
    }

    [TestMethod]
    public void BitDropdownErrorMessageTemplateShouldBeAnnouncedAsARejection()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder => builder.AddContent(0, "!")));
        });

        // A template is free to render anything at all, so the region says the selection was rejected - never
        // the plain text the template hides.
        Assert.AreEqual("Invalid input", component.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-drp-erm").Id, component.Find(".bit-drp-wrp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownErrorMessageAriaLabelShouldSpeakForTheTemplate()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.ErrorMessageAriaLabel, "این میوه موجود نیست");
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "i");
                builder.AddAttribute(1, "class", "warning-icon");
                builder.CloseElement();
            }));
        });

        var label = component.Find($"#{component.Find(".bit-drp-wrp").GetAttribute("aria-describedby")}");

        Assert.AreEqual("این میوه موجود نیست", component.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual("این میوه موجود نیست", label.TextContent);
        Assert.IsTrue(label.ClassList.Contains("bit-drp-vhd"));

        // Once the template goes, the plain text is on screen, and it is its own accessible text.
        component.Render(parameters => parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment?)null));

        Assert.AreEqual("the plain text", component.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-drp-erm").Id, component.Find(".bit-drp-wrp").GetAttribute("aria-describedby"));
    }

    [TestMethod, DataRow(""), DataRow("  ")]
    public void BitDropdownBlankErrorMessageAriaLabelShouldFallBackToTheDefault(string label)
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.ErrorMessageAriaLabel, label);
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder => builder.AddContent(0, "!")));
        });

        Assert.AreEqual("Invalid input", component.Find(".bit-drp-lvr").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-drp-erm").Id, component.Find(".bit-drp-wrp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownShouldDescribeItselfByEveryDescriptionItCarries()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.ErrorMessage, "Pick a fruit.");
            parameters.Add(p => p.Description, "Only what is in season.");
            parameters.Add(p => p.AriaDescription, "The list is refreshed every morning.");
        });

        // In reading order: what is wrong with the value, the visible helper text, then the text
        // written for a screen reader alone.
        var expected = string.Join(' ',
            component.Find(".bit-drp-erm").GetAttribute("id"),
            component.Find(".bit-drp-des").GetAttribute("id"),
            component.Find(".bit-drp-vhd").GetAttribute("id"));

        Assert.AreEqual(expected, component.Find(".bit-drp-wrp").GetAttribute("aria-describedby"));
        Assert.AreEqual("The list is refreshed every morning.", component.Find(".bit-drp-vhd").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownComboInputShouldCarryTheDescriptionsAndTheInvalidState()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.ErrorMessage, "Pick a fruit.");
            parameters.Add(p => p.AriaDescription, "The list is refreshed every morning.");
        });

        // The combobox role sits on the input in this mode, so it is the element that has to report
        // both of them - the field around it is out of the tab order and out of the accessibility tree.
        var input = component.Find(".bit-drp-inp");
        var expected = string.Join(' ',
            component.Find(".bit-drp-erm").GetAttribute("id"),
            component.Find(".bit-drp-vhd").GetAttribute("id"));

        Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        Assert.AreEqual(expected, input.GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitDropdownCollapsedTextDisplayShouldStillNameEverySelectedItem()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxDisplayedItems, 1);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Values, new[] { "f-app", "f-ora" });
        });

        // What is on the screen is a count of the selection, which is all a screen reader would be told
        // the field holds; the names are rendered in its place instead.
        var summary = component.Find(".bit-drp-tdp > [aria-hidden=true]");
        Assert.AreEqual("2 items selected", summary.TextContent.Trim());
        Assert.AreEqual("Apple, Orange", summary.GetAttribute("title"));
        Assert.AreEqual("Apple, Orange", component.Find(".bit-drp-tdp .bit-drp-vhd").TextContent.Trim());
    }

    [TestMethod]
    public async Task BitDropdownClearAsyncShouldClearTheWholeSelection()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var cleared = 0;
        var values = new List<string?> { "f-app", "f-ora" };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Values, values);
            parameters.Add(p => p.ValuesChanged, v => values = v?.ToList() ?? []);
            parameters.Add(p => p.OnClear, () => cleared++);
        });

        await component.InvokeAsync(() => component.Instance.ClearAsync());

        Assert.AreEqual(0, values.Count);
        Assert.AreEqual(1, cleared);
    }

    [TestMethod]
    public async Task BitDropdownClearAsyncShouldBeRefusedByAReadOnlyDropdown()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var values = new List<string?> { "f-app" };
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Values, values);
            parameters.Add(p => p.ValuesChanged, v => values = v?.ToList() ?? []);
        });

        await component.InvokeAsync(() => component.Instance.ClearAsync());

        Assert.AreEqual(1, values.Count);
    }

    [TestMethod]
    public void BitDropdownParamsShouldHaveCorrectParamName()
    {
        var paramName = BitDropdownParams<BitDropdownItem<string>, string>.ParamName;
        var expectedName = $"{nameof(BitParams)}.{nameof(BitDropdown<BitDropdownItem<string>, string>)}";

        Assert.AreEqual(expectedName, paramName);
    }

    [TestMethod]
    public void BitDropdownParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitDropdownParams<BitDropdownItem<string>, string>();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitDropdownParams<BitDropdownItem<string>, string>.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitDropdownShouldApplyCascadingParametersFromBitParams()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDropdownParams<BitDropdownItem<string>, string>
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                NoBorder = true,
                Underlined = true,
                Placeholder = "Cascaded placeholder",
                Title = "Cascaded title"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
                builder.AddAttribute(1, nameof(BitDropdown<BitDropdownItem<string>, string>.Items), BitDropdownTests.GetShortDropdownItems());
                builder.CloseComponent();
            });
        });

        var dropdown = component.Find(".bit-drp");
        var instance = component.FindComponent<BitDropdown<BitDropdownItem<string>, string>>().Instance;

        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-suc"));
        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-lg"));
        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-nbd"));
        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-und"));
        Assert.AreEqual("Cascaded placeholder", instance.Placeholder);
        Assert.AreEqual("Cascaded title", instance.Title);
    }

    [TestMethod]
    public void BitDropdownDirectParametersShouldOverrideCascadingParameters()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDropdownParams<BitDropdownItem<string>, string>
            {
                Color = BitColor.Success,
                Size = BitSize.Large,
                Placeholder = "Cascaded placeholder",
                Underlined = true
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
                builder.AddAttribute(1, nameof(BitDropdown<BitDropdownItem<string>, string>.Items), BitDropdownTests.GetShortDropdownItems());
                builder.AddAttribute(2, nameof(BitDropdown<BitDropdownItem<string>, string>.Color), BitColor.Error);
                builder.AddAttribute(3, nameof(BitDropdown<BitDropdownItem<string>, string>.Size), BitSize.Small);
                builder.AddAttribute(4, nameof(BitDropdown<BitDropdownItem<string>, string>.Placeholder), "Direct placeholder");
                builder.CloseComponent();
            });
        });

        var dropdown = component.Find(".bit-drp");
        var instance = component.FindComponent<BitDropdown<BitDropdownItem<string>, string>>().Instance;

        // Direct parameters should override cascading ones
        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-err"));
        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-sm"));
        Assert.AreEqual("Direct placeholder", instance.Placeholder);

        // Underlined from cascading params should still apply (not overridden)
        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-und"));
    }

    [TestMethod]
    public void BitDropdownShouldIgnoreCascadingParametersOfOtherTypeArguments()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDropdownParams<BitDropdownItem<int>, int>
            {
                Color = BitColor.Success,
                Size = BitSize.Large
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
                builder.AddAttribute(1, nameof(BitDropdown<BitDropdownItem<string>, string>.Items), BitDropdownTests.GetShortDropdownItems());
                builder.CloseComponent();
            });
        });

        var dropdown = component.Find(".bit-drp");
        var instance = component.FindComponent<BitDropdown<BitDropdownItem<string>, string>>().Instance;

        Assert.IsNull(instance.CascadingParameters);
        Assert.IsFalse(dropdown.ClassList.Contains("bit-drp-suc"));
        Assert.IsFalse(dropdown.ClassList.Contains("bit-drp-lg"));
    }

    [TestMethod]
    public void BitDropdownShouldMatchTheCascadingParametersOfItsOwnTypeArguments()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var paramsList = new List<IBitComponentParams>
        {
            new BitDropdownParams<BitDropdownItem<int>, int> { Color = BitColor.Error },
            new BitDropdownParams<BitDropdownItem<string>, string> { Color = BitColor.Success }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
                builder.AddAttribute(1, nameof(BitDropdown<BitDropdownItem<string>, string>.Items), BitDropdownTests.GetShortDropdownItems());
                builder.CloseComponent();
            });
        });

        var dropdown = component.Find(".bit-drp");

        Assert.IsTrue(dropdown.ClassList.Contains("bit-drp-suc"));
        Assert.IsFalse(dropdown.ClassList.Contains("bit-drp-err"));
    }

    [TestMethod]
    public void BitDropdownParamsUpdateParametersShouldSetAllProperties()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var items = BitDropdownTests.GetShortDropdownItems();
        var @params = new BitDropdownParams<BitDropdownItem<string>, string>
        {
            AriaDescription = "Test description",
            AutoFocus = true,
            CaretDownIconName = "ChevronDown",
            Chips = true,
            CloseOnSelect = false,
            Color = BitColor.Warning,
            Combo = true,
            DebounceTime = 300,
            Description = "Test description text",
            DropDirection = BitDropDirection.All,
            FitWidth = true,
            Loading = true,
            Items = items,
            ItemSize = 40,
            Label = "Test label",
            MaxHeight = 200,
            MultiSelect = true,
            MultiSelectDelimiter = " | ",
            NoBorder = true,
            Placeholder = "Test placeholder",
            Prefix = "Pre",
            SearchBoxPlaceholder = "Test search",
            SearchMode = BitDropdownSearchMode.StartsWith,
            ShowClearButton = true,
            ShowSearchBox = true,
            Size = BitSize.Small,
            Suffix = "Suf",
            Title = "Test title",
            Transparent = true,
            Underlined = true,
            Virtualize = true,
            AriaLabel = "Test aria label",
            Disabled = true,
            TabIndex = "5"
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, new List<IBitComponentParams> { @params });
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
                builder.CloseComponent();
            });
        });

        var instance = component.FindComponent<BitDropdown<BitDropdownItem<string>, string>>().Instance;

        Assert.AreEqual("Test description", instance.AriaDescription);
        Assert.IsTrue(instance.AutoFocus);
        Assert.AreEqual("ChevronDown", instance.CaretDownIconName);
        Assert.IsTrue(instance.Chips);
        Assert.IsFalse(instance.CloseOnSelect);
        Assert.AreEqual(BitColor.Warning, instance.Color);
        Assert.IsTrue(instance.Combo);
        Assert.AreEqual(300, instance.DebounceTime);
        Assert.AreEqual("Test description text", instance.Description);
        Assert.AreEqual(BitDropDirection.All, instance.DropDirection);
        Assert.IsTrue(instance.FitWidth);
        Assert.IsTrue(instance.Loading);
        Assert.AreSame(items, instance.Items);
        Assert.AreEqual(40, instance.ItemSize);
        Assert.AreEqual("Test label", instance.Label);
        Assert.AreEqual(200, instance.MaxHeight);
        Assert.IsTrue(instance.MultiSelect);
        Assert.AreEqual(" | ", instance.MultiSelectDelimiter);
        Assert.IsTrue(instance.NoBorder);
        Assert.AreEqual("Test placeholder", instance.Placeholder);
        Assert.AreEqual("Pre", instance.Prefix);
        Assert.AreEqual("Test search", instance.SearchBoxPlaceholder);
        Assert.AreEqual(BitDropdownSearchMode.StartsWith, instance.SearchMode);
        Assert.IsTrue(instance.ShowClearButton);
        Assert.IsTrue(instance.ShowSearchBox);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual("Suf", instance.Suffix);
        Assert.AreEqual("Test title", instance.Title);
        Assert.IsTrue(instance.Transparent);
        Assert.IsTrue(instance.Underlined);
        Assert.IsTrue(instance.Virtualize);
        Assert.AreEqual("Test aria label", instance.AriaLabel);
        Assert.IsTrue(instance.Disabled);
        Assert.AreEqual("5", instance.TabIndex);
    }

    [TestMethod]
    public void BitDropdownParamsUpdateParametersShouldNotOverwriteExistingValues()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var @params = new BitDropdownParams<BitDropdownItem<string>, string>
        {
            Color = BitColor.Success,
            Size = BitSize.Large,
            Placeholder = "Params placeholder"
        };

        // First render with direct parameters
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, BitDropdownTests.GetShortDropdownItems());
            parameters.Add(p => p.Color, BitColor.Error);
            parameters.Add(p => p.Size, BitSize.Small);
            parameters.Add(p => p.Placeholder, "Existing placeholder");
        });

        var instance = component.Instance;

        // Verify initial values
        Assert.AreEqual(BitColor.Error, instance.Color);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual("Existing placeholder", instance.Placeholder);

        // Now try to update with param, should not overwrite since properties were already set
        @params.UpdateParameters(instance);

        // Values should remain unchanged because HasNotBeenSet returns false
        Assert.AreEqual(BitColor.Error, instance.Color);
        Assert.AreEqual(BitSize.Small, instance.Size);
        Assert.AreEqual("Existing placeholder", instance.Placeholder);
    }

    [TestMethod]
    public void BitDropdownParamsShouldApplyClassesAndStyles()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;

        var classes = new BitDropdownClassStyles { Root = "custom-root" };
        var styles = new BitDropdownClassStyles { Root = "color: red;" };

        var paramsList = new List<IBitComponentParams>
        {
            new BitDropdownParams<BitDropdownItem<string>, string>
            {
                Classes = classes,
                Styles = styles
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
                builder.AddAttribute(1, nameof(BitDropdown<BitDropdownItem<string>, string>.Items), BitDropdownTests.GetShortDropdownItems());
                builder.CloseComponent();
            });
        });

        var dropdown = component.Find(".bit-drp");

        Assert.IsTrue(dropdown.ClassList.Contains("custom-root"));
        Assert.IsTrue(dropdown.GetAttribute("style")?.Contains("color: red;"));
    }

    [TestMethod]
    public void BitDropdownShouldRenderThePrefixAndTheSuffixAndLetTheirTemplatesTakeOver()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Prefix, "Fruit:");
            parameters.Add(p => p.Suffix, "(pick one)");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        Assert.AreEqual("Fruit:", component.Find(".bit-drp-pre > span").TextContent.Trim());
        Assert.AreEqual("(pick one)", component.Find(".bit-drp-suf > span").TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.PrefixTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"my-prefix\">Pre</b>")));
            parameters.Add(p => p.SuffixTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"my-suffix\">Suf</b>")));
        });

        Assert.AreEqual("Pre", component.Find(".bit-drp-wrp .my-prefix").TextContent);
        Assert.AreEqual("Suf", component.Find(".bit-drp-wrp .my-suffix").TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-drp-pre").Count);
        Assert.AreEqual(0, component.FindAll(".bit-drp-suf").Count);
    }

    [TestMethod]
    public void BitDropdownPlaceholderAndTextTemplatesShouldDrawTheSelectionDisplay()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Placeholder, "Pick");
            parameters.Add(p => p.PlaceholderTemplate, (BitDropdown<BitDropdownItem<string>, string> d) => builder => builder.AddMarkupContent(0, $"<em class=\"my-placeholder\">{d.Placeholder}?</em>"));
            parameters.Add(p => p.TextTemplate, (BitDropdown<BitDropdownItem<string>, string> d) => builder => builder.AddMarkupContent(0, $"<em class=\"my-text\">{d.SelectedItem?.Text}!</em>"));
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // Nothing selected: the placeholder template draws the display, and is handed the dropdown itself.
        Assert.AreEqual("Pick?", component.Find(".bit-drp-tdp .my-placeholder").TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-drp-tdp .my-text").Count);

        component.FindAll("[role=option]")[1].Click();

        // Something selected: the text template draws it instead.
        Assert.AreEqual("Orange!", component.Find(".bit-drp-tdp .my-text").TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-drp-tdp .my-placeholder").Count);
    }

    [TestMethod]
    public void BitDropdownShouldRenderTheEmptyAndTheNoResultsTexts()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, new List<BitDropdownItem<string>>());
        });

        Assert.AreEqual("No items found", component.Find(".bit-drp-emp").TextContent.Trim());
        Assert.AreEqual("presentation", component.Find(".bit-drp-emp").GetAttribute("role"));

        component.Render(parameters => parameters.Add(p => p.EmptyText, "Nothing here"));

        Assert.AreEqual("Nothing here", component.Find(".bit-drp-emp").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.EmptyTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<i class=\"my-empty\">Empty</i>"))));

        Assert.AreEqual("Empty", component.Find(".bit-drp-emp .my-empty").TextContent);

        // A search that matched nothing says so with the text written for that, not the one of an empty list.
        var searched = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        searched.Find(".bit-drp-wrp").Click();
        searched.Find(".bit-drp-sin").Input("zzz");

        Assert.AreEqual("No results found", searched.Find(".bit-drp-nor").TextContent.Trim());
        Assert.AreEqual("presentation", searched.Find(".bit-drp-nor").GetAttribute("role"));
        Assert.AreEqual(0, searched.FindAll(".bit-drp-emp").Count);

        // The text of an empty list is not the text of a search: it never stands in for the no-results one.
        searched.Render(parameters => parameters.Add(p => p.EmptyText, "Nothing here"));
        Assert.AreEqual("No results found", searched.Find(".bit-drp-nor").TextContent.Trim());

        searched.Render(parameters => parameters.Add(p => p.NoResultsText, "No match"));
        Assert.AreEqual("No match", searched.Find(".bit-drp-nor").TextContent.Trim());

        searched.Render(parameters => parameters.Add(p => p.NoResultsTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<i class=\"my-none\">None</i>"))));
        Assert.AreEqual("None", searched.Find(".bit-drp-nor .my-none").TextContent);
    }

    [TestMethod]
    public void BitDropdownWithNoItemsShouldStayEmptyWhileSearched()
    {
        // There is nothing a search could have missed: the list is empty, searched or not.
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, new List<BitDropdownItem<string>>());
            parameters.Add(p => p.NoResultsText, "No match");
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("zzz");

        Assert.AreEqual("No items found", component.Find(".bit-drp-emp").TextContent.Trim());
        Assert.AreEqual(0, component.FindAll(".bit-drp-nor").Count);
    }

    [TestMethod]
    public void BitDropdownShouldApplyTheClassesAndStylesOfItsEmptyAndNoResultsParts()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.Classes, new BitDropdownClassStyles { Empty = "c-empty", NoResults = "c-none" });
            parameters.Add(p => p.Styles, new BitDropdownClassStyles { Empty = "margin:1px", NoResults = "margin:2px" });
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("zzz");

        var none = component.Find(".bit-drp-nor");
        Assert.IsTrue(none.ClassList.Contains("c-none"));
        Assert.AreEqual("margin:2px", none.GetAttribute("style"));

        component.Render(parameters => parameters.Add(p => p.Items, new List<BitDropdownItem<string>>()));

        var empty = component.Find(".bit-drp-emp");
        Assert.IsTrue(empty.ClassList.Contains("c-empty"));
        Assert.AreEqual("margin:1px", empty.GetAttribute("style"));
    }

    [TestMethod]
    public void BitDropdownLoadingTemplateShouldReplaceTheSpinnerButNotTheAnnouncement()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingText, "Fetching");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var loading = component.Find(".bit-drp-ldc");
        Assert.AreEqual("presentation", loading.GetAttribute("role"));
        Assert.AreEqual(1, loading.QuerySelectorAll(".bit-drp-spn").Length);
        Assert.AreEqual("Fetching", loading.TextContent.Trim());
        // The trigger shows the busy state in place of its caret.
        Assert.AreEqual(1, component.FindAll(".bit-drp-wrp .bit-drp-icn .bit-drp-spn").Count);
        Assert.AreEqual(0, component.FindAll("[role=option]").Count);

        component.Render(parameters => parameters.Add(p => p.LoadingTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<i class=\"my-loading\">wait</i>"))));

        loading = component.Find(".bit-drp-ldc");
        Assert.AreEqual("wait", loading.QuerySelector(".my-loading")!.TextContent);
        Assert.AreEqual(0, loading.QuerySelectorAll(".bit-drp-spn").Length);
        // The live region reads the text, never the template.
        Assert.AreEqual("Fetching", component.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownCalloutHeaderAndFooterTemplatesShouldRenderAndBeNamedToTheScript()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        // Without the templates the script is handed no header and no footer to measure.
        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        Assert.AreEqual(string.Empty, toggle.Arguments[12]);
        Assert.AreEqual(string.Empty, toggle.Arguments[13]);

        component.Render(parameters =>
        {
            parameters.Add(p => p.CalloutHeaderTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"my-header\">Head</b>")));
            parameters.Add(p => p.CalloutFooterTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"my-footer\">Foot</b>")));
            parameters.Add(p => p.Classes, new BitDropdownClassStyles { CalloutHeader = "c-header", CalloutFooter = "c-footer" });
            parameters.Add(p => p.Styles, new BitDropdownClassStyles { CalloutHeader = "--s: header;", CalloutFooter = "--s: footer;" });
        });

        var header = component.Find(".bit-drp-cal .c-header");
        var footer = component.Find(".bit-drp-cal .c-footer");

        Assert.AreEqual("Head", header.TextContent);
        Assert.AreEqual("Foot", footer.TextContent);
        Assert.AreEqual("--s: header;", header.GetAttribute("style"));
        Assert.AreEqual("--s: footer;", footer.GetAttribute("style"));

        // The header sits above the list and the footer below it, which the positioning has to leave room for.
        component.Find(".bit-drp-cal").KeyDown(Key.Escape);
        component.Find(".bit-drp-wrp").Click();

        toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        Assert.AreEqual(header.Id, toggle.Arguments[12]);
        Assert.AreEqual(footer.Id, toggle.Arguments[13]);
    }

    [TestMethod]
    public void BitDropdownItemTemplateShouldDrawEveryItem()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.ItemTemplate, (BitDropdownItem<string> item) => builder => builder.AddMarkupContent(0, $"<b class=\"my-item\">{item.Text!.ToUpperInvariant()}</b>"));
        });

        CollectionAssert.AreEqual(new[] { "APPLE", "ORANGE", "BANANA", "BROCCOLI" },
                                  component.FindAll("[role=option] .my-item").Select(e => e.TextContent).ToArray());
        Assert.AreEqual(0, component.FindAll(".bit-drp-itx").Count);

        // The template is what the option holds, and picking it still selects the item it was drawn for.
        component.FindAll("[role=option]")[2].Click();
        Assert.AreEqual("f-ban", component.Instance.Value);
    }

    [TestMethod]
    public void BitDropdownItemCheckIconShouldReachEveryCheckBox()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.ShowSelectAll, true);
            parameters.Add(p => p.SelectAllText, "Everything");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        // The default glyph, on the items and on the select all row alike.
        Assert.IsTrue(component.FindAll(".bit-drp-chm").All(i => i.ClassList.Contains("bit-icon--Accept")));
        Assert.AreEqual(5, component.FindAll(".bit-drp-chm").Count);
        Assert.AreEqual("Everything", component.Find(".bit-drp-sab .bit-drp-itx").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.ItemCheckIconName, "CheckMark"));
        Assert.IsTrue(component.FindAll(".bit-drp-chm").All(i => i.ClassList.Contains("bit-icon--CheckMark")));

        // An icon object wins over the name beside it.
        component.Render(parameters => parameters.Add(p => p.ItemCheckIcon, BitIconInfo.Bi("check")));
        Assert.IsTrue(component.FindAll(".bit-drp-chm").All(i => i.ClassList.Contains("bi-check") && i.ClassList.Contains("bit-icon--CheckMark") is false));
    }

    [TestMethod]
    public void BitDropdownTextFormatsShouldBeCustomizable()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.MaxDisplayedItems, 1);
            parameters.Add(p => p.SelectedItemsTextFormat, "{0} picked");
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DefaultValues, new[] { "f-app", "f-ora", "f-ban" });
        });

        Assert.AreEqual("3 picked", component.Find(".bit-drp-tdp > [aria-hidden=true]").TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.OverflowTextFormat, "and {0} more");
        });

        Assert.AreEqual("and 2 more", component.Find(".bit-drp-ovf > [aria-hidden=true]").TextContent.Trim());

        var searched = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchResultsText, "{0} hits");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        searched.Find(".bit-drp-wrp").Click();
        searched.Find(".bit-drp-sin").Input("an");

        Assert.AreEqual("2 hits", searched.Find(".bit-drp-lvr").TextContent.Trim());
    }

    [TestMethod]
    public void BitDropdownShouldHandTheDropDirectionAndTheWidthRuleToTheScript()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();

        var toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        Assert.AreEqual((int)BitDropDirection.TopAndBottom, toggle.Arguments[8]);
        // The callout takes the width of the dropdown unless asked to keep its own.
        Assert.AreEqual(true, toggle.Arguments[14]);

        component.Find(".bit-drp-cal").KeyDown(Key.Escape);

        component.Render(parameters =>
        {
            parameters.Add(p => p.DropDirection, BitDropDirection.All);
            parameters.Add(p => p.PreserveCalloutWidth, true);
        });

        component.Find(".bit-drp-wrp").Click();

        toggle = Context.JSInterop.Invocations.Last(i => i.Identifier == "BitBlazorUI.Callouts.toggle");
        Assert.AreEqual((int)BitDropDirection.All, toggle.Arguments[8]);
        Assert.AreEqual(false, toggle.Arguments[14]);
    }

    [TestMethod]
    public void BitDropdownSearchBoxClearButtonAriaLabelShouldBeCustomizable()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchBoxClearButtonAriaLabel, "Leeren");
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("ap");

        var clear = component.Find(".bit-drp-sbc");
        Assert.AreEqual("Leeren", clear.GetAttribute("aria-label"));
        Assert.AreEqual("Leeren", clear.GetAttribute("title"));
    }

    [TestMethod]
    public void BitDropdownShouldInvokeTheFocusInAndFocusOutCallbacksUnlessDisabled()
    {
        var focusIns = 0;
        var focusOuts = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.OnFocusIn, () => focusIns++);
            parameters.Add(p => p.OnFocusOut, () => focusOuts++);
        });

        var wrapper = component.Find(".bit-drp-wrp");
        wrapper.FocusIn();
        wrapper.FocusOut();

        Assert.AreEqual(1, focusIns);
        Assert.AreEqual(1, focusOuts);

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        wrapper = component.Find(".bit-drp-wrp");
        wrapper.FocusIn();
        wrapper.FocusOut();

        Assert.AreEqual(1, focusIns);
        Assert.AreEqual(1, focusOuts);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public void BitDropdownAutoClearSearchShouldDropTheFilterAfterAMultiSelectPick(bool autoClearSearch)
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.AutoClearSearch, autoClearSearch);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("app");

        Assert.AreEqual(1, component.FindAll("[role=option]").Count);

        component.Find("[role=option]").Click();

        Assert.AreEqual(1, component.Instance.SelectedItems.Count);

        // The callout stays open after a multi select pick, so without the clearing the next item has to be
        // found through the filter left over from the previous one.
        Assert.AreEqual(autoClearSearch ? 4 : 1, component.FindAll("[role=option]").Count);
        Assert.AreEqual(autoClearSearch, component.Find(".bit-drp-sin").GetAttribute("value").HasNoValue());
    }

    private sealed class Fruit
    {
        public string? Name { get; set; }
        public string? Code { get; set; }
        public bool Off { get; set; }
        public string? Glyph { get; set; }
    }

    [TestMethod]
    public void BitDropdownNameSelectorsShouldReadACustomItemType()
    {
        var fruits = new List<Fruit>
        {
            new() { Name = "Apple", Code = "f-app", Glyph = "Emoji" },
            new() { Name = "Orange", Code = "f-ora", Off = true },
            new() { Name = "Banana", Code = "f-ban" }
        };

        var component = RenderComponent<BitDropdown<Fruit, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, fruits);
            parameters.Add(p => p.NameSelectors, new BitDropdownNameSelectors<Fruit, string>
            {
                Text = { Selector = f => f.Name },
                Value = { Selector = f => f.Code },
                IsDisabled = { Selector = f => f.Off },
                IconName = { Selector = f => f.Glyph },
            });
        });

        var options = component.FindAll("[role=option]");

        CollectionAssert.AreEqual(new[] { "Apple", "Orange", "Banana" }, options.Select(o => o.TextContent.Trim()).ToArray());
        Assert.AreEqual("true", options[1].GetAttribute("aria-disabled"));
        Assert.IsTrue(options[0].QuerySelector(".bit-drp-iic")!.ClassList.Contains("bit-icon--Emoji"));

        options[2].Click();

        Assert.AreEqual("f-ban", component.Instance.Value);
        Assert.AreSame(fruits[2], component.Instance.SelectedItem);
        Assert.AreEqual("Banana", component.Find(".bit-drp-tdp").TextContent.Trim());
        Assert.AreEqual("f-ban", component.Find("select.bit-input-hidden option").GetAttribute("value"));
    }

    [TestMethod]
    public void BitDropdownShouldRenderTheBaseParametersOnItsRoot()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Id, "fruit-field");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Visibility, BitVisibility.Hidden);
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-test"] = "root" });
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var root = component.Find(".bit-drp");

        Assert.AreEqual("fruit-field", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
        StringAssert.Contains(root.GetAttribute("style"), "visibility:hidden");
        Assert.AreEqual("root", root.GetAttribute("data-test"));
    }

    [TestMethod]
    public void BitDropdownDisabledShouldDropThePagesActivationHandlers()
    {
        var clicks = 0;
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object>
            {
                ["onclick"] = EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++),
                ["data-kept"] = "yes",
            });
        });

        component.Find(".bit-drp").Click();
        Assert.AreEqual(1, clicks);

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        var root = component.Find(".bit-drp");
        Assert.IsTrue(root.ClassList.Contains("bit-dis"));
        Assert.AreEqual("yes", root.GetAttribute("data-kept"));

        // A click reaching the root - one a screen reader dispatches, one bubbling up from inside - runs no
        // handler of the page while the dropdown is disabled.
        try
        {
            root.Click();
        }
        catch (MissingEventHandlerException) { }

        Assert.AreEqual(1, clicks);

        // ... and the field itself opens nothing.
        component.Find(".bit-drp-wrp").Click();
        Assert.IsFalse(component.Instance.IsOpen);
    }

    [TestMethod]
    public void BitDropdownShouldPublishItsStateClassesOnTheRoot()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        var root = component.Find(".bit-drp");
        foreach (var cssClass in new[] { "bit-drp-trn", "bit-drp-req", "bit-drp-rol", "bit-drp-hvl", "bit-drp-sch", "bit-drp-nbd" })
        {
            Assert.IsFalse(root.ClassList.Contains(cssClass), $"{cssClass} was published without its parameter.");
        }
        Assert.IsTrue(string.IsNullOrEmpty(root.GetAttribute("style")));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Transparent, true);
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.NoBorder, true);
            parameters.Add(p => p.FitWidth, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Values, new[] { "f-app" });
        });

        root = component.Find(".bit-drp");
        foreach (var cssClass in new[] { "bit-drp-trn", "bit-drp-req", "bit-drp-rol", "bit-drp-hvl", "bit-drp-sch", "bit-drp-nbd" })
        {
            Assert.IsTrue(root.ClassList.Contains(cssClass), $"{cssClass} is missing.");
        }
        StringAssert.Contains(root.GetAttribute("style"), "width:fit-content");

        // The callout is rendered outside the root, so it carries the read-only marker of its own.
        Assert.IsTrue(component.Find(".bit-drp-cal").ClassList.Contains("bit-drp-rol"));
        Assert.AreEqual("true", component.Find(".bit-drp-wrp").GetAttribute("aria-readonly"));
    }

    [TestMethod]
    public void BitDropdownClassesAndStylesShouldReachThePartsOfASingleSelect()
    {
        var classes = new BitDropdownClassStyles
        {
            Label = "c-label", Container = "c-container", TextContainer = "c-text", ClearButton = "c-clear", CaretDownIcon = "c-caret",
            Overlay = "c-overlay", Callout = "c-callout", SearchBoxContainer = "c-search", SearchBoxIconContainer = "c-search-icon-container",
            SearchBoxIcon = "c-search-icon", SearchBoxInput = "c-search-input", ScrollContainer = "c-scroll", ItemButton = "c-item",
            ItemText = "c-item-text", ItemIcon = "c-item-icon", ItemHeader = "c-item-header", ItemDivider = "c-item-divider",
            PrefixContainer = "c-prefix-container", Prefix = "c-prefix", SuffixContainer = "c-suffix-container", Suffix = "c-suffix",
            DescriptionContainer = "c-description-container", Description = "c-description", ErrorMessageContainer = "c-error-container", ErrorMessage = "c-error",
        };

        var styles = new BitDropdownClassStyles
        {
            Label = "--s: label;", Container = "--s: container;", TextContainer = "--s: text;", ClearButton = "--s: clear;", CaretDownIcon = "--s: caret;",
            Overlay = "--s: overlay;", Callout = "--s: callout;", SearchBoxContainer = "--s: search;", SearchBoxIconContainer = "--s: search-icon-container;",
            SearchBoxIcon = "--s: search-icon;", SearchBoxInput = "--s: search-input;", ScrollContainer = "--s: scroll;", ItemButton = "--s: item;",
            ItemText = "--s: item-text;", ItemIcon = "--s: item-icon;", ItemHeader = "--s: item-header;", ItemDivider = "--s: item-divider;",
            PrefixContainer = "--s: prefix-container;", Prefix = "--s: prefix;", SuffixContainer = "--s: suffix-container;", Suffix = "--s: suffix;",
            DescriptionContainer = "--s: description-container;", Description = "--s: description;", ErrorMessageContainer = "--s: error-container;", ErrorMessage = "--s: error;",
        };

        var items = GetDropdownItems();
        items[1].IconName = "Emoji";

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.Add(p => p.Label, "Fruit");
            parameters.Add(p => p.Prefix, "Pre");
            parameters.Add(p => p.Suffix, "Suf");
            parameters.Add(p => p.Description, "A hint");
            parameters.Add(p => p.ErrorMessage, "Wrong");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.DefaultValue, "f-app");
            parameters.Add(p => p.Items, items);
        });

        void AssertPart(string selector, string cssClass, string style)
        {
            var element = component.Find(selector);

            Assert.IsTrue(element.ClassList.Contains(cssClass), $"{selector} lacks {cssClass}.");
            StringAssert.Contains(element.GetAttribute("style") ?? string.Empty, style, $"{selector} lacks {style}.");
        }

        AssertPart(".bit-drp-lbl", "c-label", "--s: label;");
        AssertPart(".bit-drp-wrp", "c-container", "--s: container;");
        AssertPart(".bit-drp-tcn", "c-text", "--s: text;");
        AssertPart(".bit-drp-clr", "c-clear", "--s: clear;");
        AssertPart(".bit-drp-wrp > span.bit-drp-icn > i", "c-caret", "--s: caret;");
        AssertPart(".bit-drp-ovl", "c-overlay", "--s: overlay;");
        AssertPart(".bit-drp-cal", "c-callout", "--s: callout;");
        AssertPart(".bit-drp-sb", "c-search", "--s: search;");
        AssertPart(".bit-drp-sic", "c-search-icon-container", "--s: search-icon-container;");
        AssertPart(".bit-drp-sic > i", "c-search-icon", "--s: search-icon;");
        AssertPart(".bit-drp-sin", "c-search-input", "--s: search-input;");
        AssertPart(".bit-drp-scn", "c-scroll", "--s: scroll;");
        AssertPart(".bit-drp-itm", "c-item", "--s: item;");
        AssertPart(".bit-drp-itm .bit-drp-itx", "c-item-text", "--s: item-text;");
        AssertPart(".bit-drp-iic", "c-item-icon", "--s: item-icon;");
        AssertPart(".bit-drp-ihd", "c-item-header", "--s: item-header;");
        AssertPart(".bit-drp-sep", "c-item-divider", "--s: item-divider;");
        AssertPart(".bit-drp-pre", "c-prefix-container", "--s: prefix-container;");
        AssertPart(".bit-drp-pre > span", "c-prefix", "--s: prefix;");
        AssertPart(".bit-drp-suf", "c-suffix-container", "--s: suffix-container;");
        AssertPart(".bit-drp-suf > span", "c-suffix", "--s: suffix;");
        AssertPart(".bit-drp-des", "c-description-container", "--s: description-container;");
        AssertPart(".bit-drp-dtx", "c-description", "--s: description;");
        AssertPart(".bit-drp-erm", "c-error-container", "--s: error-container;");
        AssertPart(".bit-drp-erm > span", "c-error", "--s: error;");
    }

    [TestMethod]
    public void BitDropdownClassesAndStylesShouldReachThePartsOfAMultiSelect()
    {
        var classes = new BitDropdownClassStyles
        {
            ItemWrapper = "c-wrapper", ItemButton = "c-item", ItemCheckBox = "c-check-box", ItemCheckIcon = "c-check-icon",
            Chips = "c-chip", OverflowChip = "c-overflow", ChipsRemoveButton = "c-chip-remove", ChipsRemoveIcon = "c-chip-remove-icon",
            SelectAllContainer = "c-select-all", SelectAllButton = "c-select-all-button", SelectAllCheckBox = "c-select-all-box",
            SelectAllCheckIcon = "c-select-all-icon", SelectAllText = "c-select-all-text",
        };

        var styles = new BitDropdownClassStyles
        {
            ItemWrapper = "--s: wrapper;", ItemButton = "--s: item;", ItemCheckBox = "--s: check-box;", ItemCheckIcon = "--s: check-icon;",
            Chips = "--s: chip;", OverflowChip = "--s: overflow;", ChipsRemoveButton = "--s: chip-remove;", ChipsRemoveIcon = "--s: chip-remove-icon;",
            SelectAllContainer = "--s: select-all;", SelectAllButton = "--s: select-all-button;", SelectAllCheckBox = "--s: select-all-box;",
            SelectAllCheckIcon = "--s: select-all-icon;", SelectAllText = "--s: select-all-text;",
        };

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Classes, classes);
            parameters.Add(p => p.Styles, styles);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.ShowSelectAll, true);
            parameters.Add(p => p.MaxDisplayedItems, 1);
            parameters.Add(p => p.DefaultValues, new[] { "f-app", "f-ora" });
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        void AssertPart(string selector, string cssClass, string style)
        {
            var element = component.Find(selector);

            Assert.IsTrue(element.ClassList.Contains(cssClass), $"{selector} lacks {cssClass}.");
            StringAssert.Contains(element.GetAttribute("style") ?? string.Empty, style, $"{selector} lacks {style}.");
        }

        AssertPart(".bit-drp-iwr:not(.bit-drp-sac)", "c-wrapper", "--s: wrapper;");
        AssertPart(".bit-drp-iwr:not(.bit-drp-sac) > .bit-drp-mcn", "c-item", "--s: item;");
        AssertPart(".bit-drp-iwr:not(.bit-drp-sac) .bit-drp-chb", "c-check-box", "--s: check-box;");
        AssertPart(".bit-drp-iwr:not(.bit-drp-sac) .bit-drp-chm", "c-check-icon", "--s: check-icon;");
        AssertPart(".bit-drp-chp:not(.bit-drp-ovf)", "c-chip", "--s: chip;");
        AssertPart(".bit-drp-ovf", "c-overflow", "--s: overflow;");
        AssertPart(".bit-drp-crb", "c-chip-remove", "--s: chip-remove;");
        AssertPart(".bit-drp-crb > i", "c-chip-remove-icon", "--s: chip-remove-icon;");
        AssertPart(".bit-drp-sac", "c-select-all", "--s: select-all;");
        AssertPart(".bit-drp-sab", "c-select-all-button", "--s: select-all-button;");
        AssertPart(".bit-drp-sab .bit-drp-chb", "c-select-all-box", "--s: select-all-box;");
        AssertPart(".bit-drp-sab .bit-drp-chm", "c-select-all-icon", "--s: select-all-icon;");
        AssertPart(".bit-drp-sab .bit-drp-itx", "c-select-all-text", "--s: select-all-text;");
    }

    [TestMethod]
    public void BitDropdownIconObjectsShouldWinOverTheNamesBesideThem()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Chips, true);
            parameters.Add(p => p.MultiSelect, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.DefaultValues, new[] { "f-app" });
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.CaretDownIcon, BitIconInfo.Bi("caret-down"));
            parameters.Add(p => p.CaretDownIconName, "ChevronDown");
            parameters.Add(p => p.ChipsRemoveIcon, BitIconInfo.Bi("x"));
            parameters.Add(p => p.ChipsRemoveIconName, "Cancel");
            parameters.Add(p => p.ClearButtonIcon, BitIconInfo.Bi("x-circle"));
            parameters.Add(p => p.ClearButtonIconName, "Clear");
            parameters.Add(p => p.ResponsiveCloseIcon, BitIconInfo.Bi("x-lg"));
            parameters.Add(p => p.ResponsiveCloseIconName, "ChromeClose");
            parameters.Add(p => p.SearchBoxIcon, BitIconInfo.Bi("search"));
            parameters.Add(p => p.SearchBoxIconName, "Zoom");
            parameters.Add(p => p.SearchBoxClearIcon, BitIconInfo.Bi("eraser"));
            parameters.Add(p => p.SearchBoxClearIconName, "Delete");
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("ap");

        void AssertIcon(string selector, string cssClass, string nameClass)
        {
            var icon = component.Find(selector);

            Assert.IsTrue(icon.ClassList.Contains(cssClass), $"{selector} lacks {cssClass}.");
            Assert.IsFalse(icon.ClassList.Contains(nameClass), $"{selector} still carries {nameClass}.");
        }

        AssertIcon(".bit-drp-wrp > span.bit-drp-icn > i", "bi-caret-down", "bit-icon--ChevronDown");
        AssertIcon(".bit-drp-crb > i", "bi-x", "bit-icon--Cancel");
        AssertIcon(".bit-drp-clr > i", "bi-x-circle", "bit-icon--Clear");
        AssertIcon(".bit-drp-cls i", "bi-x-lg", "bit-icon--ChromeClose");
        AssertIcon(".bit-drp-sic > i", "bi-search", "bit-icon--Zoom");
        AssertIcon(".bit-drp-sbc i", "bi-eraser", "bit-icon--Delete");
    }

    [TestMethod]
    public void BitDropdownItemIconObjectShouldWinOverTheItemIconName()
    {
        var items = GetShortDropdownItems();
        items[0].IconName = "Emoji";
        items[1].Icon = BitIconInfo.Bi("egg");
        items[1].IconName = "Emoji";

        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.Items, items);
        });

        var icons = component.FindAll(".bit-drp-iic");

        Assert.AreEqual(2, icons.Count);
        Assert.IsTrue(icons[0].ClassList.Contains("bit-icon--Emoji"));
        Assert.IsTrue(icons[1].ClassList.Contains("bi-egg"));
        Assert.IsFalse(icons[1].ClassList.Contains("bit-icon--Emoji"));
    }

    [TestMethod,
        DataRow(BitDropdownSearchMode.Contains, "an", "Orange,Banana"),
        DataRow(BitDropdownSearchMode.StartsWith, "b", "Banana,Broccoli"),
        DataRow(BitDropdownSearchMode.EndsWith, "e", "Apple,Orange"),
        DataRow(BitDropdownSearchMode.ExactMatch, "apple", "Apple")
    ]
    public void BitDropdownSearchModeShouldDecideHowATermMatches(BitDropdownSearchMode mode, string term, string expected)
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.SearchMode, mode);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input(term);

        CollectionAssert.AreEqual(expected.Split(','), component.FindAll("[role=option]").Select(o => o.TextContent.Trim()).ToArray());
    }

    [TestMethod]
    public void BitDropdownSearchFunctionShouldReplaceTheBuiltInMatching()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.HighlightSearch, true);
            // Matches on the value rather than on the text.
            parameters.Add(p => p.SearchFunction, (ICollection<BitDropdownItem<string>> items, string term) => items.Where(i => i.Value?.StartsWith(term) is true).ToList());
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("v-");

        CollectionAssert.AreEqual(new[] { "Broccoli" }, component.FindAll("[role=option]").Select(o => o.TextContent.Trim()).ToArray());

        // The highlight follows the built-in text matching, which a term matched on the value does not satisfy.
        Assert.AreEqual(0, component.FindAll(".bit-drp-hlt").Count);

        component.Find(".bit-drp-sin").Input("f-b");

        CollectionAssert.AreEqual(new[] { "Banana" }, component.FindAll("[role=option]").Select(o => o.TextContent.Trim()).ToArray());
    }

    [TestMethod]
    public void BitDropdownHighlightSearchShouldMarkTheMatchedPartOfTheText()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-sin").Input("nan");

        // Off by default: the text is rendered whole.
        Assert.AreEqual(0, component.FindAll(".bit-drp-hlt").Count);
        Assert.AreEqual("Banana", component.Find(".bit-drp-itx").TextContent);

        component.Render(parameters => parameters.Add(p => p.HighlightSearch, true));

        var highlight = component.Find(".bit-drp-hlt");
        Assert.AreEqual("nan", highlight.TextContent);
        // The pieces around it still spell the whole name, in order.
        Assert.AreEqual("Banana", component.Find(".bit-drp-itx").TextContent);
    }

    [TestMethod]
    public void BitDropdownDynamicItemTemplateShouldDrawTheOffer()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Dynamic, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
            parameters.Add(p => p.DynamicItemTemplate, (string text) => builder => builder.AddMarkupContent(0, $"<b class=\"my-dynamic\">New: {text}</b>"));
        });

        component.Find(".bit-drp-wrp").Click();
        component.Find(".bit-drp-inp").Input("Kiwi");

        Assert.AreEqual("New: Kiwi", component.Find(".bit-drp-dyn .my-dynamic").TextContent);
        Assert.AreEqual(0, component.FindAll(".bit-drp-dyn .bit-drp-itx").Count);
    }

    [TestMethod]
    public async Task BitDropdownDisposeShouldReleaseTheScriptSide()
    {
        var component = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        await component.Instance.DisposeAsync();

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Dropdowns.dispose"].Count);
    }

    [TestMethod]
    public void BitDropdownBoxesShouldBeBoundToTheBrowsersText()
    {
        // The responsive panel, and with it its own combo input, is shown when the script says the screen is small.
        Context.JSInterop.Setup<bool>("BitBlazorUI.Callouts.toggle", _ => true).SetResult(true);

        var combo = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Combo, true);
            parameters.Add(p => p.Responsive, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        combo.Find(".bit-drp-wrp").Click();

        combo.AssertBoundToTheBrowsersText(Renderer, "bit-drp-inp");
        combo.AssertBoundToTheBrowsersText(Renderer, "bit-drp-icb");

        var search = RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.ShowSearchBox, true);
            parameters.Add(p => p.Items, GetShortDropdownItems());
        });

        search.Find(".bit-drp-wrp").Click();

        search.AssertBoundToTheBrowsersText(Renderer, "bit-drp-sin");
    }

    private static List<BitDropdownItem<string>> GetDropdownItemsWithDisabled() => new()
    {
        new() { Text = "Apple", Value = "f-app" },
        new() { Text = "Orange", Value = "f-ora", IsDisabled = true },
        new() { Text = "Banana", Value = "f-ban" }
    };

    private static List<BitDropdownItem<string>> GetDropdownItems() => new()
    {
        new() { Text = "Fruits", ItemType = BitDropdownItemType.Header },
        new() { Text = "Apple", Value = "f-app" },
        new() { Text = "Orange", Value = "f-ora" },
        new() { Text = "Banana", Value = "f-ban" },
        new() { ItemType = BitDropdownItemType.Divider },
        new() { Text = "Vegetables", ItemType = BitDropdownItemType.Header },
        new() { Text = "Broccoli", Value = "v-bro" }
    };

    private static List<BitDropdownItem<string>> GetShortDropdownItems() => new()
    {
        new() { Text = "Apple", Value = "f-app" },
        new() { Text = "Orange", Value = "f-ora" },
        new() { Text = "Banana", Value = "f-ban" },
        new() { Text = "Broccoli", Value = "v-bro" }
    };


    private static List<BitDropdownItem<string>> GetAccentedDropdownItems() => new()
    {
        new() { Text = "José", Value = "n-jos" },
        new() { Text = "Müller", Value = "n-mul" },
        new() { Text = "Smith", Value = "n-smi" }
    };


    private static ICollection<BitDropdownItem<string>> GetRangeDropdownItems(int count) =>
        Enumerable.Range(1, count).Select(item => new BitDropdownItem<string>
        {
            ItemType = BitDropdownItemType.Normal,
            Value = item.ToString(),
            Text = $"Item {item}"
        }).ToArray();

    [TestMethod]
    public void BitDropdownShouldKeepASplattedAriaOwnsWhileClosed()
    {
        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitDropdown<BitDropdownItem<string>, string>>(0);
            builder.AddAttribute(1, "aria-owns", "page-listbox");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-drp");

        Assert.AreEqual("page-listbox", root.GetAttribute("aria-owns"));
    }

    [TestMethod]
    [DataRow("Apple", "bit-drp-ltx")]
    [DataRow("EQS 450+", "bit-drp-ltx")]
    [DataRow("فارسی", "bit-drp-rtx")]
    [DataRow("🇸🇦 المملكة العربية السعودية", "bit-drp-rtx")]
    [DataRow("USB کابل شارژ سریع", null)]
    [DataRow("08:00 - 12:00", null)]
    [DataRow("$10 - $20", null)]
    [DataRow("日本語", "bit-drp-ltx")]
    [DataRow("עברית 12", "bit-drp-rtx")]
    [DataRow("کابل USB", null)]
    [DataRow("\u200Eفارسی", null)]
    public void BitDropdownShouldReadItsTextInItsOwnDirection(string text, string? directionClass)
    {
        List<BitDropdownItem<string>> items = [new() { Text = text, Value = "v" }];

        // The same whatever the Dir: the class is no dir attribute an Auto one would pass over.
        foreach (var dir in new BitDir?[] { null, BitDir.Ltr, BitDir.Rtl, BitDir.Auto })
        {
            var selected = RenderTextField(p => p.Add(x => x.Dir, dir).Add(x => x.DefaultValue, "v"), items);
            AssertDirection(selected.Find(".bit-drp-tcn .bit-drp-txo"), text, directionClass);

            var empty = RenderTextField(p => p.Add(x => x.Dir, dir).Add(x => x.Placeholder, text));
            AssertDirection(empty.Find(".bit-drp-tcn .bit-drp-txo"), text, directionClass);
        }

        var list = RenderTextField(p => p.Add(x => x.IsOpen, true), items);
        AssertDirection(list.Find(".bit-drp-itx > .bit-drp-txo"), text, directionClass);
    }

    [TestMethod]
    public void BitDropdownShouldPutNoDirectionOnTheElementsAnAppStyles()
    {
        var component = RenderTextField(p => p.Add(x => x.DefaultValue, "f-app").Add(x => x.IsOpen, true));

        Assert.AreEqual(0, component.FindAll(".bit-drp-tcn[dir], .bit-drp-tcn [dir], .bit-drp-itx[dir], .bit-drp-itx [dir]").Count);
        Assert.AreEqual(0, component.FindAll(".bit-drp-tcn.bit-drp-ltx, .bit-drp-itx.bit-drp-ltx").Count);
    }

    [TestMethod]
    public void BitDropdownShouldReadEachOfItsSelectedItemsInItsOwnDirection()
    {
        List<BitDropdownItem<string>> items =
        [
            new() { Text = "فارسی", Value = "fa" },
            new() { Text = "C++", Value = "cpp" },
            new() { Text = "Go", Value = "go" }
        ];

        var mixed = RenderTextField(p => p.Add(x => x.MultiSelect, true).Add(x => x.DefaultValues, ["fa", "cpp"]), items);
        var text = mixed.Find(".bit-drp-tdp > .bit-drp-txo");
        AssertDirection(text, "فارسی, C++", null);

        var parts = text.QuerySelectorAll(".bit-drp-txo");
        Assert.AreEqual(2, parts.Length);
        AssertDirection(parts[0], "فارسی", "bit-drp-rtx");
        AssertDirection(parts[1], "C++", "bit-drp-ltx");

        // Items of one direction are one text, which can be cut in the middle of an item.
        var same = RenderTextField(p => p.Add(x => x.MultiSelect, true).Add(x => x.DefaultValues, ["cpp", "go"]), items);
        AssertDirection(same.FindAll(".bit-drp-tcn .bit-drp-txo").Single(), "C++, Go", "bit-drp-ltx");
    }

    [TestMethod]
    public void BitDropdownShouldReadTheCountOfItsSelectionApartFromTheNamesItStandsFor()
    {
        var component = RenderTextField(p => p
            .Add(x => x.MultiSelect, true)
            .Add(x => x.MaxDisplayedItems, 1)
            .Add(x => x.SelectedItemsTextFormat, "{0} / 12")
            .Add(x => x.DefaultValues, ["fa", "en"]), [new() { Text = "فارسی", Value = "fa" }, new() { Text = "English", Value = "en" }]);

        AssertDirection(component.FindAll(".bit-drp-tcn .bit-drp-txo").Single(), "2 / 12", null);
        Assert.AreEqual("فارسی, English", component.Find(".bit-drp-tcn .bit-drp-vhd").TextContent);
    }

    [TestMethod]
    public void BitDropdownShouldTellTheStylesheetWhatItsTextContainerHolds()
    {
        void AssertContainer(string? expected, Action<ComponentParameterCollectionBuilder<BitDropdown<BitDropdownItem<string>, string>>> configure)
        {
            var classes = RenderTextField(configure).Find(".bit-drp-tcn").ClassList;

            Assert.AreEqual(expected == "bit-drp-tco", classes.Contains("bit-drp-tco"));
            Assert.AreEqual(expected == "bit-drp-tcc", classes.Contains("bit-drp-tcc"));
        }

        AssertContainer("bit-drp-tco", p => p.Add(x => x.DefaultValue, "f-app"));
        AssertContainer("bit-drp-tco", p => p.Add(x => x.Placeholder, "Pick"));
        AssertContainer("bit-drp-tcc", p => p.Add(x => x.Combo, true).Add(x => x.DefaultValue, "f-app"));
        AssertContainer(null, p => p.Add(x => x.MultiSelect, true).Add(x => x.Chips, true).Add(x => x.DefaultValues, ["f-app"]));
        AssertContainer(null, p => p.Add(x => x.DefaultValue, "f-app").Add(x => x.TextTemplate, _ => "<b>text</b>"));
        AssertContainer(null, p => p.Add(x => x.PlaceholderTemplate, _ => "<b>placeholder</b>"));

        // Each template counts only while it is the one showing.
        AssertContainer("bit-drp-tco", p => p.Add(x => x.Placeholder, "Pick").Add(x => x.TextTemplate, _ => "<b>text</b>"));
        AssertContainer("bit-drp-tco", p => p.Add(x => x.DefaultValue, "f-app").Add(x => x.PlaceholderTemplate, _ => "<b>placeholder</b>"));
    }

    [TestMethod]
    public void BitDropdownShouldReadThePlaceholderOfAnEmptyChipsOrComboFieldInItsOwnDirection()
    {
        var chips = RenderTextField(p => p.Add(x => x.MultiSelect, true).Add(x => x.Chips, true).Add(x => x.Placeholder, "Pick"));
        AssertDirection(chips.Find(".bit-drp-tcn .bit-drp-txo"), "Pick", "bit-drp-ltx");

        Assert.IsTrue(RenderTextField(p => p.Add(x => x.Combo, true).Add(x => x.Placeholder, "Pick")).Find(".bit-drp-inp").ClassList.Contains("bit-drp-ltp"));
        Assert.IsTrue(RenderTextField(p => p.Add(x => x.Combo, true).Add(x => x.Placeholder, "فارسی")).Find(".bit-drp-inp").ClassList.Contains("bit-drp-rtp"));
    }

    private static void AssertDirection(IElement element, string text, string? directionClass)
    {
        Assert.AreEqual(text, element.TextContent);
        Assert.AreEqual(directionClass == "bit-drp-ltx", element.ClassList.Contains("bit-drp-ltx"), text);
        Assert.AreEqual(directionClass == "bit-drp-rtx", element.ClassList.Contains("bit-drp-rtx"), text);
    }

    private IRenderedComponent<BitDropdown<BitDropdownItem<string>, string>> RenderTextField(Action<ComponentParameterCollectionBuilder<BitDropdown<BitDropdownItem<string>, string>>> configure, List<BitDropdownItem<string>>? items = null)
    {
        return RenderComponent<BitDropdown<BitDropdownItem<string>, string>>(parameters =>
        {
            parameters.Add(p => p.Items, items ?? GetShortDropdownItems());
            configure(parameters);
        });
    }
}
