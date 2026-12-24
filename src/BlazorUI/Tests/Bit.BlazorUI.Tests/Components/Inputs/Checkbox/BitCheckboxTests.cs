using System.Linq;
using System.Reflection;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Inputs.Checkbox;

[TestClass]
public class BitCheckboxTests : BunitTestContext
{
    private bool BitCheckBoxIsChecked;
    private bool BitCheckBoxIsIndeterminate = true;

    [TestMethod,
        DataRow(true, true),
        DataRow(false, true),
        DataRow(true, false),
        DataRow(false, false),
    ]
    public void BitCheckboxOnClickShouldWorkUnlessDisabled(bool defaultValue, bool isEnabled)
    {
        var clicked = false;
        var changed = false;
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.DefaultValue, defaultValue);
            parameters.Add(p => p.OnClick, () => clicked = true);
            parameters.Add(p => p.OnChange, () => changed = true);
        });

        var checkBox = component.Find(".bit-chb");
        var chbCheckbox = component.Find("input");

        if (isEnabled)
        {
            Assert.IsFalse(checkBox.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(checkBox.ClassList.Contains("bit-dis"));
        }

        Assert.AreEqual(defaultValue, checkBox.ClassList.Contains("bit-chb-ckd"));

        chbCheckbox.Click();

        Assert.AreEqual(isEnabled, clicked);
        Assert.AreEqual(isEnabled, changed);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitCheckboxReversedTest(bool reversed)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Reversed, reversed);
        });

        var checkBox = component.Find(".bit-chb");

        if (reversed)
        {
            Assert.IsTrue(checkBox.ClassList.Contains("bit-chb-rvs"));
        }
        else
        {
            Assert.IsFalse(checkBox.ClassList.Contains("bit-chb-rvs"));
        }
    }

    /// <summary>
    /// A click on an enabled mixed checkbox leaves the mixed state for the checked one; a disabled one keeps the state it
    /// was given, since the click never reaches its handler.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void IndeterminateBitCheckboxShouldHaveCorrectClassNameUnlessDisabled(bool isEnabled)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.DefaultIndeterminate, true);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-ind"));

        component.Find("input").Click();

        var chb = component.Find(".bit-chb");

        Assert.AreEqual(isEnabled is false, chb.ClassList.Contains("bit-chb-ind"));
        Assert.AreEqual(isEnabled, chb.ClassList.Contains("bit-chb-ckd"));
    }

    [TestMethod,
        DataRow("Detailed label"),
        DataRow(null)
    ]
    public void BitCheckboxAriaLabelTest(string ariaLabel)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, ariaLabel);
        });

        var chbInput = component.Find("input");

        if (string.IsNullOrEmpty(ariaLabel) is false)
        {
            Assert.IsTrue(chbInput?.GetAttribute("aria-label")?.Equals(ariaLabel));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("aria-label"));
        }
    }

    [TestMethod,
        DataRow("Detailed description"),
        DataRow(null)
    ]
    public void BitCheckboxAriaDescriptionTest(string ariaDescription)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaDescription, ariaDescription);
        });

        var chbInput = component.Find("input");

        if (string.IsNullOrEmpty(ariaDescription) is false)
        {
            var descriptionId = chbInput.GetAttribute("aria-describedby");

            Assert.IsNotNull(descriptionId);

            var description = component.Find($"[id='{descriptionId}']");

            Assert.IsTrue(description.ClassList.Contains("bit-chb-dsc"));
            Assert.AreEqual(ariaDescription, description.TextContent);
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("aria-describedby"));
        }
    }

    [TestMethod,
        DataRow("Detailed label"),
        DataRow(null)
    ]
    public void BitCheckboxAriaLabelledbyTest(string ariaLabelledby)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaLabelledby, ariaLabelledby);
        });

        var chbInput = component.Find("input");

        if (string.IsNullOrEmpty(ariaLabelledby) is false)
        {
            Assert.IsTrue(chbInput?.GetAttribute("aria-labelledby")?.Equals(ariaLabelledby));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("aria-labelledby"));
        }
    }

    [TestMethod,
        DataRow("Title"),
        DataRow(null)
    ]
    public void BitCheckboxTitleTest(string title)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Title, title);
        });

        var chbInput = component.Find("label");

        if (string.IsNullOrEmpty(title) is false)
        {
            Assert.IsTrue(chbInput?.GetAttribute("title")?.Equals(title));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("title"));
        }
    }

    [TestMethod,
        DataRow("Name"),
        DataRow(null)
    ]
    public void BitCheckboxNameTest(string name)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Name, name);
        });

        var chbInput = component.Find("input");

        if (name is not null)
        {
            Assert.IsTrue(chbInput?.GetAttribute("name")?.Equals(name));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("name"));
        }
    }

    [TestMethod,
        DataRow(3),
        DataRow(null)
    ]
    public void BitCheckboxAriaPosInSetTest(int? ariaPosInSet)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaPositionInSet, ariaPosInSet);
        });

        var chbInput = component.Find("input");

        if (ariaPosInSet is not null)
        {
            Assert.IsTrue(chbInput?.GetAttribute("aria-posinset")?.Equals(ariaPosInSet.ToString()));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("aria-posinset"));
        }
    }

    [TestMethod,
        DataRow(3),
        DataRow(null)
    ]
    public void BitCheckboxAriaSetSizeTest(int? ariaSetSize)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaSetSize, ariaSetSize);
        });

        var chbInput = component.Find("input");

        if (ariaSetSize is not null)
        {
            Assert.IsTrue(chbInput?.GetAttribute("aria-setsize")?.Equals(ariaSetSize.ToString()));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("aria-setsize"));
        }
    }

    [TestMethod,
        DataRow("Emoji2"),
        DataRow("MicrosoftFlowLogo"),
    ]
    public void BitCheckboxCustomCheckmarkIconTest(string checkmarkIconName)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.CheckIconName, checkmarkIconName);
        });

        var icon = component.Find(".bit-chb-box i.bit-icon");

        Assert.IsTrue(icon.ClassList.Contains($"bit-icon--{checkmarkIconName}"));
    }

    [TestMethod,
        DataRow("Icon aria-label"),
        DataRow(null)
    ]
    public void BitCheckboxCheckmarkIconAriaLabelTest(string ariaLabel)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Value, true);
            parameters.Add(p => p.CheckIconAriaLabel, ariaLabel);
        });

        var icon = component.Find(".bit-chb-box i.bit-icon");

        if (ariaLabel is not null)
        {
            Assert.AreEqual(ariaLabel, icon.GetAttribute("aria-label"));
        }
        else
        {
            Assert.IsNull(icon.GetAttribute("aria-label"));
        }
    }

    /// <summary>
    /// An empty box holds the check mark at zero opacity, to be previewed on hover - so a name given to the
    /// glyph does not expose it to assistive technologies while it is not on the screen.
    /// </summary>
    [TestMethod]
    public void BitCheckboxNamedCheckIconStaysHiddenWhileTheBoxIsEmptyTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.CheckIconAriaLabel, "Accepted");
        });

        var icon = component.Find(".bit-chb-box i.bit-icon");

        Assert.IsNull(icon.GetAttribute("aria-label"));
        Assert.IsNull(icon.GetAttribute("role"));
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));

        // an unchecked icon is drawn rather than previewed, so there the name has something to name
        component.Render(parameters =>
        {
            parameters.Add(p => p.CheckIconAriaLabel, "Accepted");
            parameters.Add(p => p.UncheckedIconName, "Cancel");
        });

        icon = component.Find(".bit-chb-box i.bit-icon");

        Assert.AreEqual("Accepted", icon.GetAttribute("aria-label"));
        Assert.AreEqual("img", icon.GetAttribute("role"));
    }

    [TestMethod,
        DataRow("Child with label tag <label>This is the label</label>"),
        DataRow("BitCheckBox (controlled)")
    ]
    public void BitCheckboxCustomChildContentTest(string childContent)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ChildContent, childContent);
        });

        var chbChildContent = component.Find("label").ChildNodes;
        chbChildContent.MarkupMatches(childContent);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckBoxIsCheckedTwoWayBoundWithCustomHandlerTest(bool value)
    {
        BitCheckBoxIsChecked = value;

        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.ValueChanged, HandleValueChanged);
        });

        var chb = component.Find("input");
        chb.Click();

        var expectedValue = !value;

        Assert.AreEqual(expectedValue, BitCheckBoxIsChecked);
    }

    [TestMethod]
    public void BitCheckBoxIsIndeterminateTwoWayBoundWithCustomHandlerTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Indeterminate, true);
            parameters.Add(p => p.IndeterminateChanged, HandleIsIndeterminateChanged);
        });

        var chb = component.Find("input");
        chb.Click();

        Assert.IsFalse(BitCheckBoxIsIndeterminate);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckBoxValidationFormTest(bool value)
    {
        var component = RenderComponent<BitCheckboxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitCheckboxTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
        });

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(value ? 0 : 1, component.Instance.ValidCount);
        Assert.AreEqual(value ? 1 : 0, component.Instance.InvalidCount);

        var checkbox = component.Find("input");
        checkbox.Click();
        form.Submit();

        Assert.AreEqual(1, component.Instance.ValidCount);
        Assert.AreEqual(1, component.Instance.InvalidCount);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckBoxValidationInvalidHtmlAttributeTest(bool value)
    {
        var component = RenderComponent<BitCheckboxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitCheckboxTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
        });

        var checkBoxInput = component.Find("input[type='checkbox']");
        Assert.IsFalse(checkBoxInput.HasAttribute("aria-invalid"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(value, checkBoxInput.HasAttribute("aria-invalid"));
        if (checkBoxInput.HasAttribute("aria-invalid"))
        {
            Assert.AreEqual("true", checkBoxInput.GetAttribute("aria-invalid"));
        }

        var checkBox = component.Find("input");
        checkBox.Click();

        Assert.AreEqual(value is false, checkBoxInput.HasAttribute("aria-invalid"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitCheckBoxValidationInvalidCssClassTest(bool value)
    {
        var component = RenderComponent<BitCheckboxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitCheckboxTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
        });

        var bitCheckBox = component.Find(".bit-chb");

        Assert.IsFalse(bitCheckBox.ClassList.Contains("bit-inv"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(value, bitCheckBox.ClassList.Contains("bit-inv"));

        var checkBox = component.Find("input");
        checkBox.Click();

        Assert.AreEqual(value is false, bitCheckBox.ClassList.Contains("bit-inv"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxReadOnlyTest(bool readOnly)
    {
        var clicked = false;
        var changed = false;
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.OnClick, () => clicked = true);
            parameters.Add(p => p.OnChange, () => changed = true);
        });

        var chbInput = component.Find("input");

        if (readOnly)
        {
            Assert.AreEqual("true", chbInput.GetAttribute("aria-readonly"));
            Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-rdl"));
        }
        else
        {
            Assert.IsNull(chbInput.GetAttribute("aria-readonly"));
            Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-chb-rdl"));
        }

        chbInput.Click();

        Assert.AreEqual(readOnly is false, clicked);
        Assert.AreEqual(readOnly is false, changed);
        Assert.AreEqual(readOnly is false, component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
    }

    [TestMethod]
    public void BitCheckboxThreeStateShouldCycleThroughStates()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ThreeState, true);
        });

        var chbInput = component.Find("input");

        var chb = component.Find(".bit-chb");
        Assert.IsFalse(chb.ClassList.Contains("bit-chb-ckd"));
        Assert.IsFalse(chb.ClassList.Contains("bit-chb-ind"));

        chbInput.Click();
        chb = component.Find(".bit-chb");
        Assert.IsTrue(chb.ClassList.Contains("bit-chb-ckd"));
        Assert.IsFalse(chb.ClassList.Contains("bit-chb-ind"));

        chbInput.Click();
        chb = component.Find(".bit-chb");
        Assert.IsFalse(chb.ClassList.Contains("bit-chb-ckd"));
        Assert.IsTrue(chb.ClassList.Contains("bit-chb-ind"));

        chbInput.Click();
        chb = component.Find(".bit-chb");
        Assert.IsFalse(chb.ClassList.Contains("bit-chb-ckd"));
        Assert.IsFalse(chb.ClassList.Contains("bit-chb-ind"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxOnChangingShouldBeCancellable(bool cancel)
    {
        var changed = false;
        BitCheckboxChangeArgs changingArgs = default!;
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.OnChanging, (BitCheckboxChangeArgs args) =>
            {
                changingArgs = args;
                args.Cancel = cancel;
            });
            parameters.Add(p => p.OnChange, () => changed = true);
        });

        component.Find("input").Click();

        Assert.IsNotNull(changingArgs);
        Assert.IsTrue(changingArgs.Value);
        Assert.IsFalse(changingArgs.Indeterminate);

        Assert.AreEqual(cancel is false, changed);
        Assert.AreEqual(cancel is false, component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
    }

    [TestMethod,
        DataRow(BitPlacement.Top, "bit-chb-ltp"),
        DataRow(BitPlacement.Bottom, "bit-chb-lbt"),
        DataRow(BitPlacement.Start, "bit-chb-lst"),
        DataRow(BitPlacement.End, "bit-chb-lnd"),
        DataRow(null, null)
    ]
    public void BitCheckboxLabelPositionTest(BitPlacement? labelPosition, string expectedClass)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.LabelPlacement, labelPosition);
        });

        var chb = component.Find(".bit-chb");

        if (expectedClass is not null)
        {
            Assert.IsTrue(chb.ClassList.Contains(expectedClass));
        }
        else
        {
            Assert.IsFalse(chb.ClassList.Contains("bit-chb-ltp"));
            Assert.IsFalse(chb.ClassList.Contains("bit-chb-lbt"));
            Assert.IsFalse(chb.ClassList.Contains("bit-chb-lst"));
            Assert.IsFalse(chb.ClassList.Contains("bit-chb-lnd"));
        }
    }

    [TestMethod,
        DataRow(true, true),
        DataRow(true, false),
        DataRow(false, true),
        DataRow(false, false)
    ]
    public void BitCheckboxRequiredTest(bool required, bool isEnabled)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Label");
            parameters.Add(p => p.Required, required);
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var chbInput = component.Find("input");

        Assert.AreEqual(required && isEnabled, chbInput.HasAttribute("required"));
        Assert.AreEqual(required && isEnabled, component.Find(".bit-chb").ClassList.Contains("bit-chb-req"));
    }

    /// <summary>
    /// The native disabled attribute is what keeps a disabled checkbox out of its form and out of that
    /// form's validation, so a checkbox kept focusable - which trades that attribute away - has to be kept
    /// out of both by hand. An unchecked required one would otherwise block the very submit it cannot join.
    /// The requirement is still announced though: the checkbox is reachable, so it is read out, and it must
    /// not be read out as optional.
    /// </summary>
    [TestMethod]
    public void BitCheckboxDisabledButFocusableIsNotSubmittedOrRequiredTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Label");
            parameters.Add(p => p.Name, "terms");
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AllowDisabledFocus, true);
        });

        var input = component.Find("input");

        Assert.IsFalse(input.HasAttribute("disabled"));
        Assert.IsFalse(input.HasAttribute("name"));
        Assert.IsFalse(input.HasAttribute("required"));
        Assert.AreEqual("true", input.GetAttribute("aria-required"));

        component.Render(parameters => parameters.Add(p => p.Disabled, false));

        Assert.AreEqual("terms", component.Find("input").GetAttribute("name"));
        Assert.IsTrue(component.Find("input").HasAttribute("required"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-required"));
    }

    /// <summary>
    /// A disabled checkbox that is not kept focusable carries the native disabled attribute instead, which
    /// already drops it out of the form - but aria-required is written all the same, so that the two
    /// disabled checkboxes say the same thing about themselves whichever way they were disabled.
    /// </summary>
    [TestMethod]
    public void BitCheckboxDisabledRequiredIsStillAnnouncedAsRequiredTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Label");
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.Disabled, true);
        });

        var input = component.Find("input");

        Assert.IsTrue(input.HasAttribute("disabled"));
        Assert.IsFalse(input.HasAttribute("required"));
        Assert.AreEqual("true", input.GetAttribute("aria-required"));
    }

    /// <summary>
    /// The asterisk is drawn after the label, so a checkbox with no label of any kind has nowhere to put
    /// one and says it is required through the native attribute alone. A templated label is a label too.
    /// </summary>
    [TestMethod]
    public void BitCheckboxRequiredMarkerNeedsALabelTest()
    {
        var unlabeled = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.AriaLabel, "Accept");
        });

        Assert.IsTrue(unlabeled.Find("input").HasAttribute("required"));
        Assert.IsFalse(unlabeled.Find(".bit-chb").ClassList.Contains("bit-chb-req"));

        var templated = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder => builder.AddContent(0, "Terms")));
        });

        Assert.IsTrue(templated.Find(".bit-chb").ClassList.Contains("bit-chb-req"));
        Assert.IsTrue(templated.Find(".bit-chb-tpl").TextContent.Contains("Terms"));
    }

    [TestMethod]
    public void BitCheckboxUncheckedIconTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.UncheckedIconName, "Cancel");
        });

        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-uci"));
        Assert.IsTrue(component.Find(".bit-chb-box i").ClassList.Contains("bit-icon--Cancel"));

        component.Find("input").Click();

        Assert.IsTrue(component.Find(".bit-chb-box i").ClassList.Contains("bit-icon--Accept"));
    }

    [TestMethod,
        DataRow("Blocked"),
        DataRow(null)
    ]
    public void BitCheckboxIndeterminateIconTest(string indeterminateIconName)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Indeterminate, true);
            parameters.Add(p => p.IndeterminateIconName, indeterminateIconName);
        });

        var chb = component.Find(".bit-chb");
        var icon = component.Find(".bit-chb-box i");

        if (indeterminateIconName is not null)
        {
            Assert.IsTrue(chb.ClassList.Contains("bit-chb-cii"));
            Assert.IsTrue(icon.ClassList.Contains($"bit-icon--{indeterminateIconName}"));
            Assert.IsFalse(icon.ClassList.Contains("bit-chb-idi"));
        }
        else
        {
            Assert.IsFalse(chb.ClassList.Contains("bit-chb-cii"));
            Assert.IsTrue(icon.ClassList.Contains("bit-chb-idi"));
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxAutoFocusTest(bool autoFocus)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, autoFocus);
        });

        Assert.AreEqual(autoFocus, component.Find("input").HasAttribute("autofocus"));
    }

    [TestMethod]
    public void BitCheckboxInputShouldBeFocusable()
    {
        var component = RenderComponent<BitCheckbox>();

        var chbInput = component.Find("input");

        Assert.IsFalse(chbInput.HasAttribute("hidden"));
        Assert.IsTrue(chbInput.ClassList.Contains("bit-chb-inp"));
    }

    /// <summary>
    /// The visible description is a line of its own outside the label - inside it the sentence would join
    /// the accessible name of the checkbox instead of being read after it - and it is pointed at through
    /// aria-describedby.
    /// </summary>
    [TestMethod]
    public void BitCheckboxDescriptionTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Auto renew");
            parameters.Add(p => p.Description, "Renewed one day before it expires.");
        });

        var description = component.Find(".bit-chb-des");

        Assert.AreEqual("Renewed one day before it expires.", description.TextContent.Trim());
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-hds"));
        Assert.IsNull(description.Closest("label"));

        var describedBy = component.Find("input").GetAttribute("aria-describedby");

        Assert.IsNotNull(describedBy);
        CollectionAssert.Contains(describedBy.Split(' '), description.Id);
    }

    [TestMethod]
    public void BitCheckboxDescriptionTemplateTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Auto renew");
            parameters.Add(p => p.DescriptionTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "b");
                builder.AddContent(1, "Templated");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual("Templated", component.Find(".bit-chb-des b").TextContent);
    }

    /// <summary>
    /// aria-describedby is a list of ids, so everything that describes the checkbox ends up in it together,
    /// in the order the three are read: the visible line, the screen-reader-only one, then whatever the page
    /// already shows and pointed at by hand.
    /// </summary>
    [TestMethod]
    public void BitCheckboxDescribedByComposesEveryDescriptionTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Auto renew");
            parameters.Add(p => p.Description, "Visible");
            parameters.Add(p => p.AriaDescription, "Announced");
            parameters.Add(p => p.AriaDescribedby, "external-hint");
        });

        var ids = component.Find("input").GetAttribute("aria-describedby")!.Split(' ');

        Assert.AreEqual(3, ids.Length);
        Assert.AreEqual(component.Find(".bit-chb-des").Id, ids[0]);
        Assert.AreEqual(component.Find(".bit-chb-dsc").Id, ids[1]);
        Assert.AreEqual("external-hint", ids[2]);
    }

    /// <summary>
    /// A null written over a splatted attribute removes it rather than leaving it alone, so the aria-* the
    /// component also writes itself are resolved against what InputHtmlAttributes wrote.
    /// </summary>
    [TestMethod]
    public void BitCheckboxKeepsTheAriaAttributesWrittenByHandTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object>
            {
                { "aria-label", "Written by hand" },
                { "aria-describedby", "external-hint" },
                { "aria-controls", "external-list" },
                { "aria-setsize", "10" },
                { "aria-posinset", "3" },
                { "aria-busy", "true" },
                { "aria-disabled", "true" },
                { "aria-readonly", "true" }
            });
        });

        var input = component.Find("input");

        Assert.AreEqual("Written by hand", input.GetAttribute("aria-label"));
        Assert.AreEqual("external-hint", input.GetAttribute("aria-describedby"));
        Assert.AreEqual("external-list", input.GetAttribute("aria-controls"));
        Assert.AreEqual("10", input.GetAttribute("aria-setsize"));
        Assert.AreEqual("3", input.GetAttribute("aria-posinset"));
        Assert.AreEqual("true", input.GetAttribute("aria-busy"));
        Assert.AreEqual("true", input.GetAttribute("aria-disabled"));
        Assert.AreEqual("true", input.GetAttribute("aria-readonly"));
    }

    [TestMethod]
    public void BitCheckboxAriaLabelParameterWinsOverTheSplattedOneTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "From the parameter");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object>
            {
                { "aria-label", "Written by hand" }
            });
        });

        Assert.AreEqual("From the parameter", component.Find("input").GetAttribute("aria-label"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxFullWidthTest(bool fullWidth)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Label");
            parameters.Add(p => p.FullWidth, fullWidth);
        });

        Assert.AreEqual(fullWidth, component.Find(".bit-chb").ClassList.Contains("bit-chb-fwi"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxNoWrapTest(bool noWrap)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "A label long enough to need more than one line");
            parameters.Add(p => p.NoWrap, noWrap);
        });

        Assert.AreEqual(noWrap, component.Find(".bit-chb").ClassList.Contains("bit-chb-nwr"));
    }

    /// <summary>
    /// The focus ring is drawn around the box, which a custom face replaces - so the root says it has none
    /// and the stylesheet can put the ring around the whole face instead of nowhere.
    /// </summary>
    [TestMethod]
    public void BitCheckboxCustomContentIsMarkedAsHavingNoBoxTest()
    {
        var withBox = RenderComponent<BitCheckbox>(parameters => parameters.Add(p => p.Label, "Label"));

        Assert.IsFalse(withBox.Find(".bit-chb").ClassList.Contains("bit-chb-cct"));

        var custom = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => builder.AddContent(0, "Face")));
        });

        Assert.IsTrue(custom.Find(".bit-chb").ClassList.Contains("bit-chb-cct"));
    }

    [TestMethod,
        DataRow("3"),
        DataRow(null)
    ]
    public void BitCheckboxTabIndexTest(string tabIndex)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.TabIndex, tabIndex);
        });

        Assert.AreEqual(tabIndex, component.Find("input").GetAttribute("tabindex"));
    }

    /// <summary>
    /// A disabled checkbox is out of the tab order, which is also where an autofocus must not pull the
    /// focus - unless AllowDisabledFocus keeps it in, which trades the native attribute for aria-disabled.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxAllowDisabledFocusTest(bool allowDisabledFocus)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Label");
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.AllowDisabledFocus, allowDisabledFocus);
        });

        var input = component.Find("input");

        Assert.AreEqual(allowDisabledFocus is false, input.HasAttribute("disabled"));
        Assert.AreEqual(allowDisabledFocus, input.HasAttribute("autofocus"));
        Assert.AreEqual("true", input.GetAttribute("aria-disabled"));
    }

    /// <summary>
    /// A disabled checkbox that stays focusable carries no native disabled attribute, so its click has to
    /// be turned away by the handler rather than by the browser.
    /// </summary>
    [TestMethod]
    public void BitCheckboxDisabledButFocusableDoesNotToggleTest()
    {
        var changed = false;
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.AllowDisabledFocus, true);
            parameters.Add(p => p.OnChange, () => changed = true);
        });

        component.Find("input").Click();

        Assert.IsFalse(changed);
        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
    }

    [TestMethod]
    public void BitCheckboxFocusCallbacksTest()
    {
        var focused = false;
        var blurred = false;
        var focusedIn = false;
        var focusedOut = false;

        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.OnFocus, () => focused = true);
            parameters.Add(p => p.OnFocusIn, () => focusedIn = true);
            parameters.Add(p => p.OnFocusOut, () => focusedOut = true);
            parameters.Add(p => p.OnBlur, () => blurred = true);
        });

        var input = component.Find("input");

        input.Focus();
        input.FocusIn();
        input.FocusOut();
        input.Blur();

        Assert.IsTrue(focused);
        Assert.IsTrue(focusedIn);
        Assert.IsTrue(focusedOut);
        Assert.IsTrue(blurred);
    }

    /// <summary>
    /// The glyph is decorative next to the state the input itself announces, so it is hidden from assistive
    /// technologies - unless it was given a name of its own, which is an explicit ask for it to be read.
    /// </summary>
    [TestMethod,
        DataRow("Agreed"),
        DataRow(null)
    ]
    public void BitCheckboxCheckIconIsHiddenUnlessNamedTest(string ariaLabel)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Value, true);
            parameters.Add(p => p.CheckIconAriaLabel, ariaLabel);
        });

        var icon = component.Find(".bit-chb-box i");

        if (ariaLabel is null)
        {
            Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
            Assert.IsNull(icon.GetAttribute("role"));
        }
        else
        {
            Assert.IsNull(icon.GetAttribute("aria-hidden"));
            Assert.AreEqual("img", icon.GetAttribute("role"));
        }
    }

    /// <summary>
    /// The value ends up in the attribute a form posts, so it is the invariant "true"/"false" rather than
    /// whatever ToString would give it.
    /// </summary>
    [TestMethod,
        DataRow(true, "true"),
        DataRow(false, "false")
    ]
    public void BitCheckboxPostedValueTest(bool value, string expected)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, value);
        });

        Assert.AreEqual(expected, component.Find("input").GetAttribute("value"));
    }

    /// <summary>
    /// The mixed state of a native checkbox is a DOM property that no markup can carry, so it is pushed
    /// from JavaScript once the element exists. aria-checked="mixed" is the same state in markup, which is
    /// what a statically rendered page - and a screen reader reading before that push lands - has to go on.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxIndeterminateIsAnnouncedAsMixedTest(bool indeterminate)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Indeterminate, indeterminate);
        });

        var chbInput = component.Find("input");

        if (indeterminate)
        {
            Assert.AreEqual("mixed", chbInput.GetAttribute("aria-checked"));
        }
        else
        {
            Assert.IsFalse(chbInput.HasAttribute("aria-checked"));
        }
    }

    /// <summary>
    /// The mixed state a three-state cycle reaches is announced the same way the one set from outside is.
    /// </summary>
    [TestMethod]
    public void BitCheckboxThreeStateAnnouncesTheMixedStateTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ThreeState, true);
        });

        var chbInput = component.Find("input");

        Assert.IsFalse(chbInput.HasAttribute("aria-checked"));

        chbInput.Click(); // checked
        Assert.IsFalse(component.Find("input").HasAttribute("aria-checked"));

        chbInput.Click(); // indeterminate
        Assert.AreEqual("mixed", component.Find("input").GetAttribute("aria-checked"));

        chbInput.Click(); // unchecked
        Assert.IsFalse(component.Find("input").HasAttribute("aria-checked"));
    }

    /// <summary>
    /// An aria-checked written by hand is left alone while the checkbox is not in the mixed state, the same
    /// way the other aria-* attributes a page can splat onto the input are.
    /// </summary>
    [TestMethod]
    public void BitCheckboxKeepsTheAriaCheckedWrittenByHandTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-checked", "false" } });
        });

        Assert.AreEqual("false", component.Find("input").GetAttribute("aria-checked"));
    }

    /// <summary>
    /// A read-only checkbox drops the native required for the same reason a disabled one does: an unchecked
    /// box nobody is allowed to check would refuse the submit over a click that does nothing. The
    /// requirement is still announced, and the asterisk on the label stays.
    /// </summary>
    [TestMethod]
    public void BitCheckboxReadOnlyIsNotNativelyRequiredTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "I accept the terms");
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.ReadOnly, true);
        });

        var chbInput = component.Find("input");

        Assert.IsFalse(chbInput.HasAttribute("required"));
        Assert.AreEqual("true", chbInput.GetAttribute("aria-required"));
        Assert.AreEqual("true", chbInput.GetAttribute("aria-readonly"));
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-req"));
    }

    /// <summary>
    /// An editable required checkbox is required natively, and says so without a second aria-* attribute
    /// repeating what the attribute already carries.
    /// </summary>
    [TestMethod]
    public void BitCheckboxEditableRequiredKeepsTheNativeAttributeTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "I accept the terms");
            parameters.Add(p => p.Required, true);
        });

        var chbInput = component.Find("input");

        Assert.IsTrue(chbInput.HasAttribute("required"));
        Assert.IsFalse(chbInput.HasAttribute("aria-required"));
    }

    /// <summary>
    /// The id of the list a select-all checkbox governs travels to aria-controls.
    /// </summary>
    [TestMethod,
        DataRow("fruits-list"),
        DataRow(null)
    ]
    public void BitCheckboxAriaControlsTest(string ariaControls)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AriaControls, ariaControls);
        });

        Assert.AreEqual(ariaControls, component.Find("input").GetAttribute("aria-controls"));
    }

    /// <summary>
    /// A busy checkbox replaces its glyph with a spinner, is announced as busy and unavailable, and turns
    /// clicks away without giving up the focus - the state of a change that is still being carried out.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxLoadingTest(bool loading)
    {
        var clicked = false;
        var changed = false;
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Loading, loading);
            parameters.Add(p => p.OnClick, () => clicked = true);
            parameters.Add(p => p.OnChange, () => changed = true);
        });

        var chbInput = component.Find("input");

        Assert.AreEqual(loading, component.Find(".bit-chb").ClassList.Contains("bit-chb-ldg"));
        Assert.AreEqual(loading ? "true" : null, chbInput.GetAttribute("aria-busy"));
        Assert.AreEqual(loading ? "true" : null, chbInput.GetAttribute("aria-disabled"));
        Assert.IsFalse(chbInput.HasAttribute("disabled"));
        Assert.AreEqual(loading, component.FindAll(".bit-chb-spn").Count == 1);
        Assert.AreEqual(loading is false, component.FindAll(".bit-chb-ico").Count == 1);

        chbInput.Click();

        Assert.AreEqual(loading is false, clicked);
        Assert.AreEqual(loading is false, changed);
        Assert.AreEqual(loading is false, component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
    }

    /// <summary>
    /// A busy required checkbox drops the native required attribute, which would otherwise refuse the submit
    /// over a box no click can currently check, and says so through aria-required instead.
    /// </summary>
    [TestMethod]
    public void BitCheckboxBusyRequiredIsNotEnforcedNativelyTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "I accept the terms");
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.Loading, true);
        });

        var chbInput = component.Find("input");

        Assert.IsFalse(chbInput.HasAttribute("required"));
        Assert.AreEqual("true", chbInput.GetAttribute("aria-required"));
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-req"));
    }

    /// <summary>
    /// AutoLoading raises the busy state for as long as the callbacks behind a change are still running,
    /// and clears it once they are done.
    /// </summary>
    [TestMethod]
    public async Task BitCheckboxAutoLoadingRaisesTheBusyStateAroundTheChangeTest()
    {
        var release = new TaskCompletionSource();
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.AutoLoading, true);
            parameters.Add(p => p.OnChanging, async (BitCheckboxChangeArgs _) => await release.Task);
        });

        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-chb-ldg"));

        var click = component.Find("input").ClickAsync(new());

        component.WaitForAssertion(() => Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-ldg")));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-busy"));

        release.SetResult();
        await click;

        component.WaitForAssertion(() => Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-chb-ldg")));
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
    }

    /// <summary>
    /// A second click landing while the awaited callbacks of the first one are still running is dropped
    /// rather than starting a competing change - which on a three-state checkbox would skip a state.
    /// </summary>
    [TestMethod]
    public async Task BitCheckboxDropsAClickLandingWhileAChangeIsStillRunningTest()
    {
        var changingCount = 0;
        var release = new TaskCompletionSource();
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ThreeState, true);
            parameters.Add(p => p.OnChanging, async (BitCheckboxChangeArgs _) =>
            {
                changingCount++;
                await release.Task;
            });
        });

        var chbInput = component.Find("input");

        var firstClick = chbInput.ClickAsync(new());
        await chbInput.ClickAsync(new());

        Assert.AreEqual(1, changingCount);

        release.SetResult();
        await firstClick;

        Assert.AreEqual(1, changingCount);
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-chb-ind"));
    }

    /// <summary>
    /// A disabled checkbox says so the same way everywhere: the root carries bit-dis, and the native control carries
    /// both the disabled attribute and aria-disabled="true", so :disabled and [aria-disabled="true"] each find it.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxDisabledShouldPairTheNativeAndTheAriaAttributes(bool disabled)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Label");
            parameters.Add(p => p.Disabled, disabled);
        });

        var input = component.Find("input");

        Assert.AreEqual(disabled, component.Find(".bit-chb").ClassList.Contains("bit-dis"));
        Assert.AreEqual(disabled, input.HasAttribute("disabled"));
        Assert.AreEqual(disabled ? "true" : null, input.GetAttribute("aria-disabled"));
    }

    /// <summary>
    /// A disabled checkbox runs none of the page's activation handlers: the ones splatted onto it for a click are
    /// left off its root while it is disabled, and put back once it is enabled; a hover handler stays either way.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxShouldDropTheSplattedActivationHandlersWhileDisabled(bool disabled)
    {
        var clicks = 0;

        var component = Context.Render(builder =>
        {
            builder.OpenComponent<BitCheckbox>(0);
            builder.AddAttribute(1, nameof(BitCheckbox.Disabled), disabled);
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++));
            builder.AddAttribute(3, "onmouseover", EventCallback.Factory.Create<MouseEventArgs>(this, () => { }));
            builder.AddAttribute(4, "data-splatted", "yes");
            builder.CloseComponent();
        });

        var root = component.Find(".bit-chb");

        Assert.AreEqual("yes", root.GetAttribute("data-splatted"));
        Assert.AreEqual(disabled is false, root.HasAttribute("blazor:onclick"));
        Assert.IsTrue(root.HasAttribute("blazor:onmouseover"));

        if (disabled) return;

        root.Click();

        Assert.AreEqual(1, clicks);
    }

    [TestMethod]
    public void BitCheckboxShouldRenderTheBaseParameters()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Id, "the-id");
            parameters.Add(p => p.Class, "the-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Visibility, BitVisibility.Hidden);
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-test"] = "root" });
        });

        var root = component.Find(".bit-chb");

        Assert.AreEqual("the-id", root.Id);
        Assert.IsTrue(root.ClassList.Contains("the-class"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("margin: 1px;"));
        Assert.IsTrue(root.GetAttribute("style")!.Contains("visibility:hidden"));
        Assert.AreEqual("root", root.GetAttribute("data-test"));

        component.Render(parameters => parameters.Add(p => p.Visibility, BitVisibility.Collapsed));

        Assert.IsTrue(component.Find(".bit-chb").GetAttribute("style")!.Contains("display:none"));
    }

    /// <summary>
    /// The class and the style of a state land on the root only while the checkbox is in that state, and the spinner
    /// of a busy checkbox takes the slot of its own.
    /// </summary>
    [TestMethod]
    public void BitCheckboxShouldApplyTheClassesAndStylesOfItsStates()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, false);
            parameters.Add(p => p.Classes, new BitCheckboxClassStyles { Checked = "is-checked", Indeterminate = "is-mixed", Spinner = "the-spinner" });
            parameters.Add(p => p.Styles, new BitCheckboxClassStyles { Checked = "color: red;", Indeterminate = "color: blue;", Spinner = "opacity: 0.5;" });
        });

        var root = component.Find(".bit-chb");

        Assert.IsFalse(root.ClassList.Contains("is-checked"));
        Assert.IsFalse(root.ClassList.Contains("is-mixed"));
        Assert.IsFalse((root.GetAttribute("style") ?? string.Empty).Contains("color"));

        component.Find("input").Click();

        root = component.Find(".bit-chb");

        Assert.IsTrue(root.ClassList.Contains("is-checked"));
        StringAssert.Contains(root.GetAttribute("style"), "color: red;");

        component.Render(parameters =>
        {
            parameters.Add(p => p.Indeterminate, true);
            parameters.Add(p => p.Loading, true);
        });

        root = component.Find(".bit-chb");

        Assert.IsTrue(root.ClassList.Contains("is-mixed"));
        StringAssert.Contains(root.GetAttribute("style"), "color: blue;");
        Assert.IsTrue(component.Find(".bit-chb-spn").ClassList.Contains("the-spinner"));
        Assert.AreEqual("opacity: 0.5;", component.Find(".bit-chb-spn").GetAttribute("style"));
    }

    /// <summary>
    /// StopPropagation keeps the click to the checkbox: the directive is rendered on the root and on the input, both of
    /// which hear the click a label forwards, and on neither while it is off.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxStopPropagationTest(bool stopPropagation)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.StopPropagation, stopPropagation);
        });

        Assert.AreEqual(stopPropagation, component.Find(".bit-chb").HasAttribute("blazor:onclick:stopPropagation"));
        Assert.AreEqual(stopPropagation, component.Find("input").HasAttribute("blazor:onclick:stopPropagation"));
    }

    [TestMethod]
    public void BitCheckboxOnChangeShouldReceiveTheNewValue()
    {
        var changes = new List<bool>();
        MouseEventArgs? clickArgs = null;

        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.OnChange, (bool value) => changes.Add(value));
            parameters.Add(p => p.OnClick, (MouseEventArgs args) => clickArgs ??= args);
        });

        component.Find("input").Click(new MouseEventArgs { ClientX = 7 });
        component.Find("input").Click();

        CollectionAssert.AreEqual(new[] { true, false }, changes);
        Assert.IsNotNull(clickArgs);
        Assert.AreEqual(7, clickArgs!.ClientX);
    }

    /// <summary>
    /// A Value bound one way with nothing to write it back to is the app's: a click changes nothing, and the native
    /// checked property the browser already toggled is put back onto the element.
    /// </summary>
    [TestMethod]
    public void BitCheckboxOneWayBoundValueShouldNotChangeOnClick()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Value, false);
        });

        component.Find("input").Click();

        Assert.IsFalse(component.Instance.Value);
        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));

        var restored = Context.JSInterop.Invocations.Single(i => i.Identifier == "BitBlazorUI.Utils.setProperty" && Equals(i.Arguments[1], "checked"));

        Assert.AreEqual(false, restored.Arguments[2]);
    }

    /// <summary>
    /// A freshly rendered input already has its indeterminate property at false, so only a checkbox that starts out
    /// mixed has anything to push - which keeps a grid of selection checkboxes from opening with one interop call per
    /// row that changes nothing.
    /// </summary>
    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitCheckboxShouldPushTheIndeterminatePropertyOnlyWhenItStartsMixed(bool indeterminate)
    {
        RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Indeterminate, indeterminate);
        });

        var pushes = Context.JSInterop.Invocations.Where(i => i.Identifier == "BitBlazorUI.Utils.setProperty").ToList();

        Assert.AreEqual(indeterminate ? 1 : 0, pushes.Count);

        if (indeterminate)
        {
            Assert.AreEqual("indeterminate", pushes[0].Arguments[1]);
            Assert.AreEqual(true, pushes[0].Arguments[2]);
        }
    }

    /// <summary>
    /// The step a three-state checkbox is about to take is described in full: from checked it moves to the mixed
    /// state, which is neither checked nor unchecked.
    /// </summary>
    [TestMethod]
    public void BitCheckboxThreeStateOnChangingShouldDescribeTheMixedStep()
    {
        BitCheckboxChangeArgs? changingArgs = null;

        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ThreeState, true);
            parameters.Add(p => p.DefaultValue, true);
            parameters.Add(p => p.OnChanging, (BitCheckboxChangeArgs args) => changingArgs = args);
        });

        component.Find("input").Click();

        Assert.IsNotNull(changingArgs);
        Assert.IsFalse(changingArgs!.Value);
        Assert.IsTrue(changingArgs.Indeterminate);
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-ind"));
    }

    [TestMethod]
    public void BitCheckboxLabelTest()
    {
        var unlabeled = RenderComponent<BitCheckbox>();

        Assert.AreEqual(0, unlabeled.FindAll(".bit-chb-txt").Count);
        Assert.AreEqual(0, unlabeled.FindAll(".bit-chb-tpl").Count);

        var labeled = RenderComponent<BitCheckbox>(parameters => parameters.Add(p => p.Label, "Remember me"));

        Assert.AreEqual("Remember me", labeled.Find(".bit-chb-txt").TextContent.Trim());

        // A templated label is wrapped so the required asterisk and NoWrap still have a label to hang on, and it wins
        // over the plain text.
        var templated = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Plain");
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "b");
                builder.AddContent(1, "Templated");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual("Templated", templated.Find(".bit-chb-tpl b").TextContent);
        Assert.AreEqual(0, templated.FindAll(".bit-chb-txt").Count);

        // Only a plain label shares a row of its own with the box, whose first line the box stands on.
        Assert.AreEqual(1, labeled.FindAll(".bit-chb-lbl > .bit-chb-fln > .bit-chb-box").Count);
        Assert.AreEqual(1, unlabeled.FindAll(".bit-chb-lbl > .bit-chb-box").Count);
        Assert.AreEqual(1, templated.FindAll(".bit-chb-lbl > .bit-chb-box").Count);
    }

    /// <summary>
    /// An icon given as a BitIconInfo renders the classes of its own library and wins over the built-in name beside it,
    /// for each of the three states.
    /// </summary>
    [TestMethod]
    public void BitCheckboxExternalIconsShouldWinOverTheBuiltInNames()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.UncheckedIconName, "Cancel");
            parameters.Add(p => p.UncheckedIcon, BitIconInfo.Fa("regular square"));
            parameters.Add(p => p.CheckIconName, "Accept");
            parameters.Add(p => p.CheckIcon, BitIconInfo.Bi("check-lg"));
            parameters.Add(p => p.IndeterminateIconName, "Remove");
            parameters.Add(p => p.IndeterminateIcon, BitIconInfo.Css("my-dash"));
        });

        var icon = component.Find(".bit-chb-box i");

        Assert.IsTrue(icon.ClassList.Contains("fa-regular"));
        Assert.IsTrue(icon.ClassList.Contains("fa-square"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--Cancel"));
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-uci"));

        component.Find("input").Click();

        icon = component.Find(".bit-chb-box i");

        Assert.IsTrue(icon.ClassList.Contains("bi"));
        Assert.IsTrue(icon.ClassList.Contains("bi-check-lg"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--Accept"));

        component.Render(parameters => parameters.Add(p => p.Indeterminate, true));

        icon = component.Find(".bit-chb-box i");

        Assert.IsTrue(icon.ClassList.Contains("my-dash"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--Remove"));
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-cii"));
    }

    /// <summary>
    /// NoValidate keeps the checkbox out of the EditContext: the form still rejects the model, but the checkbox neither
    /// turns invalid nor says so to assistive technologies.
    /// </summary>
    [TestMethod]
    public void BitCheckBoxNoValidateShouldLeaveTheInvalidStateToTheForm()
    {
        var component = RenderComponent<BitCheckboxValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitCheckboxTestModel { Value = true });
            parameters.Add(p => p.NoValidate, true);
        });

        component.Find("form").Submit();

        Assert.AreEqual(1, component.Instance.InvalidCount);
        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
    }

    /// <summary>
    /// The mixed state and the autofocus are pushed from the after-render pass, which a prerender never reaches, so
    /// the markup alone has to carry both for the page a visitor sees before it is interactive.
    /// </summary>
    [TestMethod]
    public async Task BitCheckboxShouldPrerenderWithoutJavaScript()
    {
        var html = await Prerenderer.RenderAsync<BitCheckbox>(new Dictionary<string, object?>
        {
            [nameof(BitCheckbox.Label)] = "Prerendered",
            [nameof(BitCheckbox.Indeterminate)] = true,
            [nameof(BitCheckbox.AutoFocus)] = true,
        });

        StringAssert.Contains(html, "bit-chb-ind");
        StringAssert.Contains(html, "aria-checked=\"mixed\"");
        StringAssert.Contains(html, "autofocus");
        StringAssert.Contains(html, "Prerendered");
    }

    [TestMethod]
    public async Task BitCheckboxDisposeShouldNotThrow()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Indeterminate, true);
            parameters.Add(p => p.Loading, true);
        });

        await component.Instance.DisposeAsync();
    }

    [TestMethod]
    public void BitCheckboxErrorMessageShouldRenderItsOwnLineAndMarkTheCheckboxInvalid()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Send paper invoices");
            parameters.Add(p => p.ErrorMessage, "Not available on the free plan.");
        });

        Assert.AreEqual("Not available on the free plan.", component.Find(".bit-chb-erm").TextContent.Trim());

        // a message saying what is wrong with the state is a rejection of it, so it marks the checkbox the same
        // way the flag does instead of leaving a red line under a box that still looks accepted
        var root = component.Find(".bit-chb");
        Assert.IsTrue(root.ClassList.Contains("bit-inv"));
        Assert.IsTrue(root.ClassList.Contains("bit-chb-her"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));

        // the line sits outside the label, so it is no part of the accessible name or the click target
        Assert.AreEqual(0, component.FindAll(".bit-chb-lbl .bit-chb-erm").Count);
    }

    [TestMethod]
    public void BitCheckboxWithoutAnErrorMessageShouldRenderNoneOfIt()
    {
        var component = RenderComponent<BitCheckbox>(parameters => parameters.Add(p => p.Label, "No error"));

        var root = component.Find(".bit-chb");

        Assert.AreEqual(0, component.FindAll(".bit-chb-erm").Count);
        Assert.IsFalse(root.ClassList.Contains("bit-chb-her"));
        Assert.IsFalse(root.ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-describedby"));

        // a list of plain checkboxes does not carry an empty live region per row
        Assert.AreEqual(0, component.FindAll("[role=status]").Count);
    }

    [TestMethod]
    public void BitCheckboxInvalidShouldMarkTheCheckboxWithoutRenderingAMessage()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Marked invalid");
            parameters.Add(p => p.Invalid, true);
        });

        var root = component.Find(".bit-chb");

        Assert.IsTrue(root.ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));

        // the flag says the state was rejected; it does not invent a line saying why
        Assert.AreEqual(0, component.FindAll(".bit-chb-erm").Count);
        Assert.IsFalse(root.ClassList.Contains("bit-chb-her"));

        component.Render(parameters => parameters.Add(p => p.Invalid, false));

        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitCheckboxErrorMessageTemplateShouldReplaceThePlainMessage()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "Plain message");
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-error");
                builder.AddContent(2, "Templated message");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual("Templated message", component.Find(".bit-chb-erm .custom-error").TextContent.Trim());
        Assert.IsFalse(component.Find(".bit-chb-erm").TextContent.Contains("Plain message"));

        // the plain text is not on screen, so it is not what the live region announces either
        Assert.AreEqual("Invalid input", component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-chb-erm").Id, component.Find("input").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCheckboxErrorMessageAriaLabelShouldSpeakForTheTemplate()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Share my activity");
            parameters.Add(p => p.ErrorMessageAriaLabel, "با تنظیمات حریم خصوصی شما در تضاد است");
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "i");
                builder.AddAttribute(1, "class", "warning-icon");
                builder.CloseElement();
            }));
        });

        var label = component.Find($"#{component.Find("input").GetAttribute("aria-describedby")}");

        Assert.AreEqual("با تنظیمات حریم خصوصی شما در تضاد است", component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual("با تنظیمات حریم خصوصی شما در تضاد است", label.TextContent);
        Assert.IsTrue(label.ClassList.Contains("bit-chb-dsc"));

        // once the template goes, the plain text is on screen, and it is its own accessible text
        component.Render(parameters => parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment?)null));

        Assert.AreEqual("the plain text", component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-chb-erm").Id, component.Find("input").GetAttribute("aria-describedby"));
    }

    [TestMethod, DataRow(""), DataRow("  ")]
    public void BitCheckboxBlankErrorMessageAriaLabelShouldFallBackToTheDefault(string label)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Share my activity");
            parameters.Add(p => p.ErrorMessageAriaLabel, label);
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder => builder.AddContent(0, "!")));
        });

        Assert.AreEqual("Invalid input", component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual(component.Find(".bit-chb-erm").Id, component.Find("input").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitCheckboxInvalidShouldOnlyBeAnnouncedWithAnErrorMessageAriaLabel()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Share my activity");
            parameters.Add(p => p.Invalid, true);
        });

        // the flag on its own has nothing to say, and so no live region to say it in
        Assert.AreEqual(0, component.FindAll("[role=status]").Count);
        Assert.IsFalse(component.Find("input").HasAttribute("aria-describedby"));

        component.Render(parameters => parameters.Add(p => p.ErrorMessageAriaLabel, "مقدار نامعتبر"));

        Assert.AreEqual("مقدار نامعتبر", component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual("مقدار نامعتبر", component.Find($"#{component.Find("input").GetAttribute("aria-describedby")}").TextContent);
    }

    [TestMethod]
    public void BitCheckboxLiveRegionShouldBeRenderedEmptyUntilThereIsAMessage()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Live region");
            parameters.Add(p => p.ErrorMessage, null);
        });

        // a live region that arrives with its text already in it is the one thing screen readers are known to
        // miss, so a checkbox wired for a message has the region in the markup and only its text comes and goes
        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, "Rejected by the server."));

        Assert.AreEqual("Rejected by the server.", component.Find("[role=status]").TextContent.Trim());

        component.Render(parameters => parameters.Add(p => p.ErrorMessage, null));

        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent.Trim());
        Assert.IsFalse(component.Find(".bit-chb").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void BitCheckboxShouldAnnounceTheSameErrorMessageAgainAfterAnotherAttempt()
    {
        const string message = "Rejected by the server.";

        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, message);
            parameters.Add(p => p.OnChanging, (BitCheckboxChangeArgs args) => args.Cancel = true);
        });

        var liveTextId = typeof(BitCheckbox).GetField("_liveTextId", BindingFlags.Instance | BindingFlags.NonPublic)!;

        var before = (int)liveTextId.GetValue(component.Instance)!;

        component.Find("input").Click();

        // the message sits in a keyed element, so a rejection with the very same message re-keys it and the
        // element is replaced, rather than leaving a live region in which nothing changed and nothing is read out
        Assert.AreEqual(message, component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual(before + 1, (int)liveTextId.GetValue(component.Instance)!);

        // a re-render with nothing new to say says nothing again
        component.Render(parameters => parameters.Add(p => p.ErrorMessage, message));

        Assert.AreEqual(before + 1, (int)liveTextId.GetValue(component.Instance)!);
    }

    [TestMethod]
    public void BitCheckboxShouldAnnounceAnErrorMessageTheChangeBroughtOnlyOnceTheChangeIsOver()
    {
        IRenderedComponent<BitCheckbox> component = default!;

        // the app answers the change with a message of its own, while the change is still running
        component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, null);
            parameters.Add(p => p.OnChange, (bool value) =>
            {
                component.Render(ps => ps.Add(p => p.ErrorMessage, value ? "Not available on the free plan." : null));

                // nothing is announced while the change is in flight
                Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent.Trim());
            });
        });

        component.Find("input").Click();

        Assert.AreEqual("Not available on the free plan.", component.Find("[role=status]").TextContent.Trim());
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitCheckboxErrorMessageShouldBeDescribedBeforeTheDescription()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Send paper invoices");
            parameters.Add(p => p.Description, "A printed copy of every invoice.");
            parameters.Add(p => p.AriaDescription, "Posted to the billing address.");
            parameters.Add(p => p.AriaDescribedby, "billing-hint");
            parameters.Add(p => p.ErrorMessage, "Not available on the free plan.");
        });

        var describedBy = component.Find("input").GetAttribute("aria-describedby")!.Split(' ');

        var errorId = component.Find(".bit-chb-erm").Id;
        var descriptionId = component.Find(".bit-chb-des").Id;
        var ariaDescriptionId = component.Find("span.bit-chb-dsc:not([role])").Id;

        // what is wrong with the state is read before what checking the box means, which is the order the two
        // lines are rendered in as well
        CollectionAssert.AreEqual(new[] { errorId, descriptionId, ariaDescriptionId, "billing-hint" }, describedBy);

        var lines = component.FindAll(".bit-chb-erm, .bit-chb-des").Select(e => e.ClassList.Contains("bit-chb-erm") ? "error" : "description").ToArray();

        CollectionAssert.AreEqual(new[] { "error", "description" }, lines);
    }

    [TestMethod]
    public void BitCheckboxErrorMessageStyleAndClassTest()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "Rejected.");
            parameters.Add(p => p.Styles, new BitCheckboxClassStyles
            {
                ErrorMessage = "font-style: italic",
                ErrorMessageContainer = "margin-top: 1rem"
            });
            parameters.Add(p => p.Classes, new BitCheckboxClassStyles
            {
                ErrorMessage = "custom-error",
                ErrorMessageContainer = "custom-error-container"
            });
        });

        var container = component.Find(".bit-chb-erm");

        Assert.IsTrue(container.ClassList.Contains("custom-error-container"));
        Assert.AreEqual("margin-top: 1rem", container.GetAttribute("style"));

        Assert.AreEqual("font-style: italic", component.Find(".bit-chb-erm .custom-error").GetAttribute("style"));
    }

    [TestMethod]
    public async Task BitCheckboxAStateTheEditContextRejectsShouldNotBeMarkedInvalidTwice()
    {
        var model = new BitCheckboxTestModel { Value = true };
        var editContext = new EditContext(model);
        editContext.EnableDataAnnotationsValidation(Context.Services);

        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.AddCascadingValue(editContext);
            parameters.Add(p => p.Value, model.Value);
            parameters.Add(p => p.ValueChanged, (bool v) => model.Value = v);
            parameters.Add(p => p.ValueExpression, () => model.Value);
            parameters.Add(p => p.Invalid, true);
            parameters.Add(p => p.ErrorMessage, "Rejected by the server.");
        });

        await component.InvokeAsync(() => editContext.Validate());

        // the base class already registers the class for a state the EditContext rejected, so the checkbox only
        // adds it for a rejection of its own - two identical classes say nothing the one does not
        Assert.AreEqual(1, component.Find(".bit-chb").ClassList.Count(c => c == "bit-inv"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));

        // and once the app drops its own rejection, the form's still stands
        component.Render(parameters =>
        {
            parameters.Add(p => p.Invalid, false);
            parameters.Add(p => p.ErrorMessage, null);
        });

        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitCheckboxShouldKeepAnAriaInvalidThePageWroteWhileTheAppRejectsNothing()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-invalid", "grammar" } });
        });

        Assert.AreEqual("grammar", component.Find("input").GetAttribute("aria-invalid"));

        // a rejection by the app says "true", whatever the page wrote
        component.Render(parameters => parameters.Add(p => p.Invalid, true));

        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));
    }

    [TestMethod,
        DataRow(BitVariant.Outline, "bit-chb-otl"),
        DataRow(BitVariant.Fill, "bit-chb-fil")
    ]
    public void BitCheckboxShouldApplyTheCardVariantClass(BitVariant variant, string expectedClass)
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Push notifications");
            parameters.Add(p => p.Description, "On phones, computers and browsers.");
            parameters.Add(p => p.Variant, variant);
        });

        var root = component.Find(".bit-chb");

        Assert.IsTrue(root.ClassList.Contains(expectedClass));

        // Exactly one variant class, so a re-render never leaves the previous one behind.
        Assert.AreEqual(1, root.ClassList.Count(c => c is "bit-chb-otl" or "bit-chb-fil"));

        // The card is the root itself: the markup inside it - the input, the label and the lines under it - is the
        // markup of the bare checkbox, plus the hit area the stylesheet lays under it.
        Assert.AreEqual(1, component.FindAll(".bit-chb-inp").Count);
        Assert.AreEqual(1, component.FindAll(".bit-chb-lbl").Count);
        Assert.AreEqual(1, component.FindAll(".bit-chb-des").Count);

        // The hit area is a label of the input, so a click anywhere on the card is handed to it. It carries no text and no
        // title - the Title stays on the visible label - and is hidden from assistive technologies. It follows the input
        // and precedes the label, which is what its focus ring and the press of the box are styled through.
        var hit = component.Find(".bit-chb-hit");
        var input = component.Find(".bit-chb-inp");

        Assert.AreEqual("LABEL", hit.TagName);
        Assert.AreEqual(input.Id, hit.GetAttribute("for"));
        Assert.AreEqual("true", hit.GetAttribute("aria-hidden"));
        Assert.AreEqual(string.Empty, hit.TextContent);
        Assert.IsFalse(hit.HasAttribute("title"));
        Assert.AreEqual(input, hit.PreviousElementSibling);
        Assert.IsTrue(hit.NextElementSibling!.ClassList.Contains("bit-chb-lbl"));
    }

    [TestMethod,
        DataRow(null),
        DataRow(BitVariant.Text)
    ]
    public void BitCheckboxShouldRenderNoVariantClassForTheTextLook(BitVariant? variant)
    {
        var bare = RenderComponent<BitCheckbox>(parameters => parameters.Add(p => p.Label, "Push notifications"));
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Push notifications");
            parameters.Add(p => p.Variant, variant);
        });

        var root = component.Find(".bit-chb");

        // Text is the bare box and label the checkbox has always been, so it renders exactly what it rendered before.
        Assert.IsFalse(root.ClassList.Any(c => c is "bit-chb-otl" or "bit-chb-fil"));
        Assert.AreEqual(bare.Find(".bit-chb").GetAttribute("class"), root.GetAttribute("class"));
        Assert.AreEqual(0, component.FindAll(".bit-chb-hit").Count);
    }

    [TestMethod]
    public void BitCheckboxShouldSwapTheVariantClassOnARerender()
    {
        var component = RenderComponent<BitCheckbox>(parameters => parameters.Add(p => p.Variant, BitVariant.Outline));

        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-otl"));

        component.Render(parameters => parameters.Add(p => p.Variant, BitVariant.Fill));

        var root = component.Find(".bit-chb");

        Assert.IsTrue(root.ClassList.Contains("bit-chb-fil"));
        Assert.IsFalse(root.ClassList.Contains("bit-chb-otl"));

        component.Render(parameters => parameters.Add(p => p.Variant, null));

        Assert.IsFalse(component.Find(".bit-chb").ClassList.Any(c => c is "bit-chb-otl" or "bit-chb-fil"));
    }

    [TestMethod]
    public void BitCheckboxCardShouldToggleThroughItsLabel()
    {
        var component = RenderComponent<BitCheckbox>(parameters =>
        {
            parameters.Add(p => p.Label, "Push notifications");
            parameters.Add(p => p.Variant, BitVariant.Fill);
        });

        // The label is still the one element that hands a click to the input, and it still labels the input.
        Assert.AreEqual(component.Find("input").Id, component.Find(".bit-chb-lbl").GetAttribute("for"));

        component.Find("input").Click();

        Assert.IsTrue(component.Instance.Value);
        Assert.IsTrue(component.Find(".bit-chb").ClassList.Contains("bit-chb-ckd"));
    }

    private void HandleValueChanged(bool isChecked) => BitCheckBoxIsChecked = isChecked;

    private void HandleIsIndeterminateChanged(bool isIndeterminate) => BitCheckBoxIsIndeterminate = isIndeterminate;
}
