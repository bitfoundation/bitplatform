using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Inputs.TextField;

[TestClass]
public class BitTextFieldTests : BunitTestContext
{
    [TestMethod,
        DataRow(true, true, true),
        DataRow(false, true, false),
        DataRow(true, false, true),
        DataRow(false, false, false),
        DataRow(false, false, true),
        DataRow(false, true, true)
    ]
    public void BitTextFieldShouldTakeCorrectTypeAndVisual(bool isEnabled, bool multiline, bool required)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Required, required);
        });

        var bitTextField = component.Find(".bit-tfl");
        var textField = component.Find(".bit-tfl-inp");

        Assert.AreEqual(isEnabled is false, bitTextField.ClassList.Contains("bit-dis"));

        // A native control says the state both ways, so :disabled and [aria-disabled="true"] each find it.
        Assert.AreEqual(isEnabled is false, textField.HasAttribute("disabled"));
        Assert.AreEqual(isEnabled ? null : "true", textField.GetAttribute("aria-disabled"));

        Assert.AreEqual(multiline ? "TEXTAREA" : "INPUT", textField.TagName);

        Assert.AreEqual(required, textField.HasAttribute("required"));

        // A disabled field cannot be submitted at all, so the asterisk demanding a value from it is left off.
        Assert.AreEqual(isEnabled && required, bitTextField.ClassList.Contains("bit-tfl-req"));
    }

    [TestMethod,
       DataRow(true, "hello world"),
       DataRow(false, "hello world")
    ]
    public void BitTextFieldShouldTakeValue(bool multiline, string value)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Multiline, multiline);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        Assert.AreEqual(bitTextField.GetAttribute("value"), value);
    }

    [TestMethod, DataRow("this is label")]
    public void BitTextFieldLabel(string label)
    {
        var com = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, label);
        });

        var bitTextFieldLabel = com.Find(".bit-tfl-lbl").TextContent;

        Assert.AreEqual(label, bitTextFieldLabel);
    }

    [TestMethod,
        DataRow(15, true, "this is placeholder", true),
        DataRow(15, true, "this is placeholder", false),
        DataRow(15, false, "this is placeholder", true),
        DataRow(15, false, "this is placeholder", false),
    ]
    public void BitTextFieldShouldTakeBaseParameters(int maxLength, bool multiline, string placeholder, bool readOnly)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.MaxLength, maxLength);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Placeholder, placeholder);
            parameters.Add(p => p.ReadOnly, readOnly);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        Assert.IsTrue(bitTextField.HasAttribute("maxlength"));
        Assert.AreEqual(bitTextField.GetAttribute("maxlength"), maxLength.ToString());

        Assert.IsTrue(bitTextField.HasAttribute("placeholder"));
        Assert.AreEqual(bitTextField.GetAttribute("placeholder"), placeholder);

        Assert.AreEqual(readOnly, bitTextField.HasAttribute("readonly"));
    }

    [TestMethod, DataRow("Emoji2")]
    public void BitTextFieldShouldAcceptIcon(string iconName)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
        });

        var bitTextFieldIcon = component.Find(".bit-tfl-ghw + .bit-icon");

        Assert.IsTrue(bitTextFieldIcon.ClassList.Contains($"bit-icon--{iconName}"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitTextFieldCanRevealPassword(bool isEnabled)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
        });

        var textField = component.Find(".bit-tfl-inp");
        var revealPasswordBtn = component.Find(".bit-tfl-rpb");
        var revealPasswordIcon = component.Find(".bit-tfl-rpb > span > i");

        Assert.AreEqual("password", textField.GetAttribute("type"));
        Assert.IsTrue(revealPasswordIcon.ClassList.Contains($"bit-icon--View"));

        // The button is natively disabled along with the field, and the handler guards the state too: a click a
        // script or an assistive technology dispatches reveals nothing on a disabled field.
        Assert.AreEqual(isEnabled is false, revealPasswordBtn.HasAttribute("disabled"));
        Assert.AreEqual(isEnabled ? null : "true", revealPasswordBtn.GetAttribute("aria-disabled"));

        revealPasswordBtn.Click();

        Assert.AreEqual(isEnabled ? "text" : "password", textField.GetAttribute("type"));
        Assert.IsTrue(revealPasswordIcon.ClassList.Contains(isEnabled ? "bit-icon--Hide3" : "bit-icon--View"));
    }

    [TestMethod,
        DataRow(BitInputType.Password),
        DataRow(BitInputType.Number),
        DataRow(BitInputType.Tel),
        DataRow(BitInputType.Search)
    ]
    public void BitInputTypeTest(BitInputType type)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, type);
        });

        var textField = component.Find(".bit-tfl-inp");

        Assert.AreEqual(type.GetDisplayName(toLowerDisplayName: true), textField.GetAttribute("type"));
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(true, true),
        DataRow(false, false),
        DataRow(false, true),
    ]
    public void BitTextFieldMustRespondToTheClickEvent(bool isEnabled, bool multiline)
    {
        int currentCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.OnClick, () => currentCount++);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        bitTextField.Click();

        Assert.AreEqual(isEnabled ? 1 : 0, currentCount);
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(true, true),
        DataRow(false, false),
        DataRow(false, true),
    ]
    public void BitTextFieldMustRespondToTheFocusEvent(bool isEnabled, bool multiline)
    {
        int focusedValue = 0;
        int focusedInValue = 0;
        int focusedOutValue = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.OnFocus, () => focusedValue++);
            parameters.Add(p => p.OnFocusIn, () => focusedInValue++);
            parameters.Add(p => p.OnFocusOut, () => focusedOutValue++);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        bitTextField.Focus();
        Assert.AreEqual(isEnabled ? 1 : 0, focusedValue);

        bitTextField.FocusIn();
        Assert.AreEqual(isEnabled ? 1 : 0, focusedInValue);

        bitTextField.FocusOut();
        Assert.AreEqual(isEnabled ? 1 : 0, focusedOutValue);
    }

    [TestMethod,
        DataRow(true, false, "u", "d"),
        DataRow(true, true, "u", "d"),
        DataRow(false, false, "u", "d"),
        DataRow(false, true, "u", "d"),
    ]
    public void BitTextFieldMustRespondToTheKeyEvent(bool isEnabled, bool multiline, string keyUpValue, string keyDownValue)
    {
        string? keyUppedValue = null;
        string? keyDownedValue = null;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.OnKeyUp, (KeyboardEventArgs e) => keyUppedValue = e.Key);
            parameters.Add(p => p.OnKeyDown, (KeyboardEventArgs e) => keyDownedValue = e.Key);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        bitTextField.KeyUp(keyUpValue);
        Assert.AreEqual(isEnabled ? keyUpValue : null, keyUppedValue);

        bitTextField.KeyDown(keyDownValue);
        Assert.AreEqual(isEnabled ? keyDownValue : null, keyDownedValue);
    }

    [TestMethod,
       DataRow(true, false),
       DataRow(true, true),
       DataRow(false, false),
       DataRow(false, true),
    ]
    public void BitTextFieldMustRespondToTheChangeEvent(bool isEnabled, bool multiline)
    {
        int currentCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.OnChange, () => currentCount++);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        bitTextField.Change("a");

        Assert.AreEqual(isEnabled ? 1 : 0, currentCount);
    }

    [TestMethod, DataRow("Prefix")]
    public void BitTextFieldShowPrefix(string prefix)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Prefix, prefix);
        });

        var bitTextFieldPrefix = component.Find(".bit-tfl-pre > span");
        Assert.AreEqual(prefix, bitTextFieldPrefix.TextContent);
    }

    [TestMethod, DataRow("Suffix")]
    public void BitTextFieldShowSuffix(string suffix)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Suffix, suffix);
        });

        var bitTextFieldSuffix = component.Find(".bit-tfl-suf > span");
        Assert.AreEqual(suffix, bitTextFieldSuffix.TextContent);
    }

    [TestMethod,
        DataRow(true, "hello world"),
        DataRow(false, "hello world"),
    ]
    public void BitTextFieldShouldTakeDefaultValue(bool multiline, string defaultValue)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, defaultValue);
            parameters.Add(p => p.Multiline, multiline);
        });

        var bitTextField = component.Find(".bit-tfl-inp");

        Assert.AreEqual(defaultValue, bitTextField.GetAttribute("value"));
    }

    [TestMethod, DataRow("test description")]
    public void BitTextFieldShouldTakeDescription(string description)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Description, description);
        });

        var bitTextFieldDescription = component.Find(".bit-tfl-des > span");
        Assert.AreEqual(description, bitTextFieldDescription.TextContent);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitTextFieldShouldRespectUnderLineStyle(bool underlined)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Underlined, underlined);
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.AreEqual(underlined, bitTextField.ClassList.Contains("bit-tfl-und"));
    }

    [TestMethod,
       DataRow(true),
       DataRow(false)
    ]
    public void BitTextFieldShouldRespectHasBorderStyle(bool noBorder)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.NoBorder, noBorder);
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.AreEqual(noBorder, bitTextField.ClassList.Contains("bit-tfl-nbd"));
    }

    [TestMethod, DataRow(5)]
    public void BitTextFieldShouldRespectRowsNumberWhenItIsMultiline(int rows)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.Rows, rows);
        });

        var input = component.Find(".bit-tfl textarea");
        Assert.AreEqual(rows.ToString(), input.GetAttribute("rows"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitTextFieldShouldRespectIsResizableWhenItIsMultiline(bool resizable)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.Resizable, resizable);
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.AreEqual(!resizable, bitTextField.ClassList.Contains("bit-tfl-mlf"));
    }

    [TestMethod,
        DataRow("Detailed label", true),
        DataRow("Detailed label", false)
    ]
    public void BitTextFieldAriaLabelTest(string ariaLabel, bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, ariaLabel);
            parameters.Add(p => p.Multiline, multiline);
        });


        var input = component.Find(".bit-tfl-inp");

        Assert.IsTrue(input.HasAttribute("aria-label"));
        Assert.AreEqual(input.GetAttribute("aria-label"), ariaLabel);
    }

    [TestMethod,
        DataRow(true, "this is label"),
        DataRow(false, "this is label"),
        DataRow(true, null),
        DataRow(false, null)
    ]
    public void BitTextFieldAriaLabelledbyTest(bool multiline, string label)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, label);
            parameters.Add(p => p.Multiline, multiline);
        });

        var input = component.Find(".bit-tfl-inp");
        Assert.AreEqual(label.HasValue(), input.HasAttribute("aria-labelledby"));
    }

    [TestMethod,
        DataRow(null),
        DataRow("off"),
        DataRow("email")
    ]
    public void BitTextFieldAutoCompleteTest(string autoComplete)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, false);
            parameters.Add(p => p.AutoComplete, autoComplete);
        });

        var input = component.Find(".bit-tfl-inp");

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

    [TestMethod,
        DataRow(null),
        DataRow("abc123"),
        DataRow("test@bit-components.com"),
        DataRow("test@bit.com"),
    ]
    public void BitTextFieldValidationFormTest(string value)
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitTextFieldTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
        });

        var isValid = value == "test@bit.com";

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(component.Instance.ValidCount, isValid ? 1 : 0);
        Assert.AreEqual(component.Instance.InvalidCount, isValid ? 0 : 1);

        var input = component.Find("input");
        if (isValid)
        {
            input.Change("");
        }
        else
        {
            input.Change("test@bit.com");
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
    public void BitTextFieldValidationFormTestWhenItIsMultiline(string value)
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitTextFieldTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Multiline, true);
        });

        var isValid = value == "test@bit.com";

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(component.Instance.ValidCount, isValid ? 1 : 0);
        Assert.AreEqual(component.Instance.InvalidCount, isValid ? 0 : 1);

        var textarea = component.Find("textarea");
        if (isValid)
        {
            textarea.Change("");
        }
        else
        {
            textarea.Change("test@bit.com");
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
    public void BitTextFieldValidationInvalidHtmlAttributeTest(string value)
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitTextFieldTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
        });

        var isInvalid = value != "test@bit.com";

        var input = component.Find("input");
        Assert.IsFalse(input.HasAttribute("aria-invalid"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(input.HasAttribute("aria-invalid"), isInvalid);
        if (input.HasAttribute("aria-invalid"))
        {
            Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        }

        if (isInvalid)
        {
            input.Change("test@bit.com");
            Assert.IsFalse(input.HasAttribute("aria-invalid"));
        }
        else
        {
            input.Change("");
            Assert.IsTrue(input.HasAttribute("aria-invalid"));
        }
    }

    [TestMethod,
        DataRow(null),
        DataRow("abc123"),
        DataRow("test@bit-components.com"),
        DataRow("test@bit.com"),
    ]
    public void BitTextFieldValidationInvalidHtmlAttributeTestWhenItIsMultiline(string value)
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitTextFieldTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
            parameters.Add(p => p.Multiline, true);
        });

        var isInvalid = value != "test@bit.com";

        var textarea = component.Find("textarea");
        Assert.IsFalse(textarea.HasAttribute("aria-invalid"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(textarea.HasAttribute("aria-invalid"), isInvalid);
        if (textarea.HasAttribute("aria-invalid"))
        {
            Assert.AreEqual("true", textarea.GetAttribute("aria-invalid"));
        }

        if (isInvalid)
        {
            textarea.Change("test@bit.com");
            Assert.IsFalse(textarea.HasAttribute("aria-invalid"));
        }
        else
        {
            textarea.Change("");
            Assert.IsTrue(textarea.HasAttribute("aria-invalid"));
        }
    }

    [TestMethod,
        DataRow("abc123"),
        DataRow("test@bit.com")
    ]
    public void BitTextFieldValidationInvalidCssClassTest(string value)
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.TestModel, new BitTextFieldTestModel { Value = value });
            parameters.Add(p => p.Disabled, false);
        });

        var isInvalid = value != "test@bit.com";

        var bitTextField = component.Find(".bit-tfl");

        Assert.IsFalse(bitTextField.ClassList.Contains("bit-inv"));

        var form = component.Find("form");
        form.Submit();

        Assert.AreEqual(isInvalid, bitTextField.ClassList.Contains("bit-inv"));

        var input = component.Find("input");

        if (isInvalid)
        {
            input.Change("test@bit.com");
        }
        else
        {
            input.Change("abc123");
        }

        Assert.AreEqual(isInvalid is false, bitTextField.ClassList.Contains("bit-inv"));
    }

    [TestMethod,
        DataRow("  bit"),
        DataRow("bit  "),
        DataRow(" bit component "),
        DataRow("  bit  "),
    ]
    public void BitTextFieldDefaultValueIsNotTrimmedTest(string value)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.DefaultValue, value);
        });

        var bitTextField = component.Find(".bit-tfl-inp");
        var actualValue = bitTextField.GetAttribute("value");

        // DefaultValue is assigned directly to Value, so the Trim parameter does not apply to it.
        Assert.AreEqual(value, actualValue);
    }

    [TestMethod,
        DataRow("  bit"),
        DataRow("bit  "),
        DataRow(" bit component "),
        DataRow("  bit  "),
    ]
    public void BitTextFieldTrimmedValueTest(string value)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
        });

        var input = component.Find("input");
        input.Change(value);

        Assert.AreEqual(value.Trim(), component.Instance.Value);
    }

    [TestMethod,
        DataRow(false, "suggestion"),
        DataRow(true, "suggestion"),
    ]
    public void BitTextFieldGhostTextIsRenderedWhenProvided(bool multiline, string ghostText)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.GhostText, ghostText);
        });

        var ghostOverlay = component.Find(".bit-tfl-gho");
        Assert.IsNotNull(ghostOverlay);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldGhostTextIsNotRenderedWhenNotProvided(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
        });

        var ghostOverlays = component.FindAll(".bit-tfl-gho");
        Assert.AreEqual(0, ghostOverlays.Count);
    }

    [TestMethod,
        DataRow(false, "hello", " world"),
        DataRow(true, "hello", " world"),
    ]
    public void BitTextFieldGhostTextOverlayIsEmptyBeforeJsSetup(bool multiline, string value, string ghostText)
    {
        // The overlay's content is managed entirely by JS at runtime.
        // In bUnit (no JS execution) the overlay div must be empty.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.GhostText, ghostText);
        });

        var overlay = component.Find(".bit-tfl-gho");
        Assert.AreEqual(string.Empty, overlay.TextContent.Trim());
    }

    [TestMethod,
        DataRow(false, "hello", " world"),
        DataRow(true, "hello", " world"),
    ]
    public void BitTextFieldGhostTextAcceptFiresOnGhostTextAcceptedCallback(bool multiline, string value, string ghostText)
    {
        // Ghost text acceptance is triggered by Tab/Enter/click/touch (handled in JS).
        // Invoke the JSInvokable callback directly to test the C# side.
        int callCount = 0;
        string? lastAccepted = null;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.GhostText, ghostText);
            parameters.Add(p => p.OnGhostTextAccepted, (string? g) => { callCount++; lastAccepted = g; });
        });

        component.Instance._NotifyGhostTextAccepted(ghostText).GetAwaiter().GetResult();

        Assert.AreEqual(1, callCount);
        Assert.AreEqual(ghostText, lastAccepted);
    }

    [TestMethod,
        DataRow(false, "hello", " world"),
        DataRow(true, "hello", " world"),
    ]
    public void BitTextFieldGhostTextNotAcceptedWhenDisabled(bool multiline, string value, string ghostText)
    {
        string? acceptedGhost = null;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.GhostText, ghostText);
            parameters.Add(p => p.OnGhostTextAccepted, (string? g) => acceptedGhost = g);
        });

        component.Instance._NotifyGhostTextAccepted(ghostText).GetAwaiter().GetResult();

        Assert.IsNull(acceptedGhost);
        Assert.AreEqual(value, component.Instance.Value);
    }

    [TestMethod,
        DataRow(false, "hello", " world"),
        DataRow(true, "hello", " world"),
    ]
    public void BitTextFieldGhostTextNotAcceptedWhenReadOnly(bool multiline, string value, string ghostText)
    {
        string? acceptedGhost = null;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.GhostText, ghostText);
            parameters.Add(p => p.OnGhostTextAccepted, (string? g) => acceptedGhost = g);
        });

        component.Instance._NotifyGhostTextAccepted(ghostText).GetAwaiter().GetResult();

        Assert.IsNull(acceptedGhost);
        Assert.AreEqual(value, component.Instance.Value);
    }

    [TestMethod,
        DataRow(false, "hello", " world"),
        DataRow(true, "hello", " world"),
    ]
    public void BitTextFieldChangeEventWhileGhostTextIsShownCommitsTheNewValue(bool multiline, string value, string ghostText)
    {
        // Accepting a ghost suggestion is done in JS: it writes the text into the element and then
        // dispatches both an input and a change event. Neither the acceptance nor the overlay it clears
        // is reachable from bUnit, so what is covered here is the half that is: the change event of a
        // field that is showing a suggestion has to end up bound even though Immediate is off.
        var boundValue = value;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Bind(p => p.Value, boundValue, v => boundValue = v);
            parameters.Add(p => p.GhostText, ghostText);
        });

        var input = component.Find(".bit-tfl-inp");
        input.Change(value + ghostText);

        Assert.AreEqual(value + ghostText, boundValue);
        Assert.AreEqual(value + ghostText, component.Instance.Value);
    }

    [TestMethod,
        DataRow(false, " world"),
        DataRow(true, " world"),
    ]
    public void BitTextFieldChangeEventWhileGhostTextIsShownCommitsWithNullCurrentValue(bool multiline, string ghostText)
    {
        string? boundValue = null;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Bind(p => p.Value, boundValue, v => boundValue = v);
            parameters.Add(p => p.GhostText, ghostText);
        });

        var input = component.Find(".bit-tfl-inp");
        input.Change(ghostText);

        Assert.AreEqual(ghostText, boundValue);
        Assert.AreEqual(ghostText, component.Instance.Value);
    }

    [TestMethod,
        DataRow(false, "suggestion"),
        DataRow(true, "suggestion"),
    ]
    public void BitTextFieldGhostTextOverlayHasAriaHidden(bool multiline, string ghostText)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.GhostText, ghostText);
        });

        var ghostOverlay = component.Find(".bit-tfl-gho");
        Assert.IsTrue(ghostOverlay.HasAttribute("aria-hidden"));
        Assert.AreEqual("true", ghostOverlay.GetAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(false, "suggestion", "my-ghost-wrapper", "my-ghost-overlay"),
        DataRow(true, "suggestion", "my-ghost-wrapper", "my-ghost-overlay"),
    ]
    public void BitTextFieldGhostTextCustomClassesAreApplied(bool multiline, string ghostText, string wrapperClass, string overlayClass)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.GhostText, ghostText);
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles
            {
                GhostTextWrapper = wrapperClass,
                GhostTextOverlay = overlayClass,
            });
        });

        var wrapper = component.Find(".bit-tfl-ghw");
        Assert.IsTrue(wrapper.ClassList.Contains(wrapperClass));

        var overlay = component.Find(".bit-tfl-gho");
        Assert.IsTrue(overlay.ClassList.Contains(overlayClass));
    }

    [TestMethod]
    public void BitTextFieldRendersTheTextTypeWhenTheTypeIsNotSet()
    {
        // The Type parameter resolves its html type through a CallOnSet handler, which only runs when the
        // parameter is actually assigned, so the unset case has to be resolved on initialization instead.
        var component = RenderComponent<BitTextField>();

        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual("text", input.GetAttribute("type"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldRendersNoLengthAttributesByDefault(bool multiline)
    {
        // A maxlength of -1 is not a valid html attribute value, so nothing should be rendered for it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.IsFalse(input.HasAttribute("maxlength"));
        Assert.IsFalse(input.HasAttribute("minlength"));
    }

    [TestMethod,
        DataRow(false, 3),
        DataRow(true, 3),
    ]
    public void BitTextFieldMinLengthTest(bool multiline, int minLength)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.MinLength, minLength);
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual(minLength.ToString(), input.GetAttribute("minlength"));
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-tfl-sm"),
        DataRow(BitSize.Medium, "bit-tfl-md"),
        DataRow(BitSize.Large, "bit-tfl-lg"),
    ]
    public void BitTextFieldSizeTest(BitSize size, string expectedClass)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        var bitTextField = component.Find(".bit-tfl");

        Assert.IsTrue(bitTextField.ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitTextFieldRendersNoSizeClassByDefault()
    {
        var component = RenderComponent<BitTextField>();

        var bitTextField = component.Find(".bit-tfl");

        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-sm"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-md"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-lg"));
    }

    [TestMethod]
    public void BitTextFieldShouldPublishNoAccentBackgroundOrBorderWhileTheyAreUnset()
    {
        var component = RenderComponent<BitTextField>();

        // An unset Accent, Background or Border publishes nothing, so the public --bit-TextField-* variables restyle
        // the default while an explicit value - which does publish its class - wins over them.
        var bitTextField = component.Find(".bit-tfl");
        var published = new[]
        {
            "bit-tfl-pri", "bit-tfl-sec", "bit-tfl-ter", "bit-tfl-inf", "bit-tfl-suc", "bit-tfl-wrn", "bit-tfl-swr", "bit-tfl-err",
            "bit-tfl-pbg", "bit-tfl-sbg", "bit-tfl-tbg", "bit-tfl-pfg", "bit-tfl-sfg", "bit-tfl-tfg", "bit-tfl-pbr", "bit-tfl-sbr", "bit-tfl-tbr",
            "bit-tfl-bpr", "bit-tfl-bse", "bit-tfl-btr", "bit-tfl-btn",
            "bit-tfl-brp", "bit-tfl-brs", "bit-tfl-brt", "bit-tfl-brn",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(bitTextField.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }
    }

    [TestMethod,
        DataRow(BitColor.Primary, "bit-tfl-pri"),
        DataRow(BitColor.Success, "bit-tfl-suc"),
        DataRow(BitColor.Error, "bit-tfl-err"),
    ]
    public void BitTextFieldAccentTest(BitColor accent, string expectedClass)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Accent, accent);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitTextFieldAccentIsResetWhenItChanges()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Accent, BitColor.Primary);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-pri"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Accent, BitColor.Error);
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.IsTrue(bitTextField.ClassList.Contains("bit-tfl-err"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-pri"));
    }

    [TestMethod,
        DataRow(BitColorKind.Primary, "bit-tfl-bpr"),
        DataRow(BitColorKind.Secondary, "bit-tfl-bse"),
        DataRow(BitColorKind.Tertiary, "bit-tfl-btr"),
        DataRow(BitColorKind.Transparent, "bit-tfl-btn"),
    ]
    public void BitTextFieldBackgroundTest(BitColorKind background, string expectedClass)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Background, background);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitTextFieldBackgroundIsResetWhenItChanges()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Background, BitColorKind.Primary);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-bpr"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Background, BitColorKind.Transparent);
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.IsTrue(bitTextField.ClassList.Contains("bit-tfl-btn"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-bpr"));
    }

    [TestMethod,
        DataRow(BitColorKind.Primary, "bit-tfl-brp"),
        DataRow(BitColorKind.Secondary, "bit-tfl-brs"),
        DataRow(BitColorKind.Tertiary, "bit-tfl-brt"),
        DataRow(BitColorKind.Transparent, "bit-tfl-brn"),
    ]
    public void BitTextFieldBorderTest(BitColorKind border, string expectedClass)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Border, border);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains(expectedClass));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitTextFieldFullWidthTest(bool fullWidth)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.FullWidth, fullWidth);
        });

        Assert.AreEqual(fullWidth, component.Find(".bit-tfl").ClassList.Contains("bit-tfl-fwd"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitTextFieldPermanentGhostTest(bool permanentGhost)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.PermanentGhost, permanentGhost);
        });

        Assert.AreEqual(permanentGhost, component.Find(".bit-tfl").ClassList.Contains("bit-tfl-pgt"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitTextFieldAutoHeightTest(bool autoHeight)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, autoHeight);
        });

        Assert.AreEqual(autoHeight, component.Find(".bit-tfl").ClassList.Contains("bit-tfl-mla"));
    }

    [TestMethod]
    public void BitTextFieldRequiredWithoutALabelMarksTheFieldGroup()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Required, true);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-rnl"));
    }

    [TestMethod]
    public void BitTextFieldRequiredWithALabelTemplateDoesNotMarkTheFieldGroup()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder => builder.AddContent(0, "custom")));
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-rnl"));
        Assert.IsTrue(component.Find(".bit-tfl-inp").HasAttribute("aria-labelledby"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldShowClearButtonOnlyShowsUpWithAValue(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ShowClearButton, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);

        component.Find(".bit-tfl-inp").Change("hello");

        Assert.AreEqual(1, component.FindAll(".bit-tfl-cbt").Count);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldClearButtonClearsTheValueAndFiresOnClear(bool multiline)
    {
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Find(".bit-tfl-cbt").Click();

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
        Assert.AreEqual(1, clearCount);
        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldClearButtonShouldLeaveTheFocusInTheField(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        // Taking the focus on the press would blur the field, and the commit of the change event raised for it can
        // re-render the app between the press and the click.
        Assert.IsTrue(component.Find(".bit-tfl-cbt").Attributes.Any(a => a.Name.Equals("blazor:onmousedown:preventDefault", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void BitTextFieldClearButtonHasADefaultAriaLabel()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual("Clear text", component.Find(".bit-tfl-cbt").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTextFieldClearButtonAriaLabelTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.ClearButtonAriaLabel, "Empty this field");
        });

        Assert.AreEqual("Empty this field", component.Find(".bit-tfl-cbt").GetAttribute("aria-label"));
    }

    [TestMethod,
        DataRow(true, true),
        DataRow(true, false),
        DataRow(false, true),
        DataRow(false, false),
    ]
    public void BitTextFieldClearButtonIsDisabledWhenItCannotClear(bool readOnly, bool isEnabled)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        var clearButton = component.Find(".bit-tfl-cbt");

        var cannotClear = readOnly || isEnabled is false;

        Assert.AreEqual(cannotClear, clearButton.HasAttribute("disabled"));
        Assert.AreEqual(cannotClear ? "true" : null, clearButton.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitTextFieldClearButtonTemplateTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.ClearButtonTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span class=\"custom-clear\">x</span>")));
        });

        Assert.AreEqual(1, component.FindAll(".bit-tfl-cbt .custom-clear").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt i").Count);
    }

    [TestMethod]
    public void BitTextFieldRevealPasswordButtonHasADefaultAriaLabelAndAStableName()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
        });

        var button = component.Find(".bit-tfl-rpb");

        Assert.AreEqual("Reveal password", button.GetAttribute("aria-label"));
        Assert.AreEqual("false", button.GetAttribute("aria-pressed"));

        button.Click();

        // The accessible name stays put while only the pressed state flips, which is the pattern screen
        // readers announce reliably.
        Assert.AreEqual("Reveal password", button.GetAttribute("aria-label"));
        Assert.AreEqual("true", button.GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public void BitTextFieldRevealPasswordTemplateTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
            parameters.Add(p => p.RevealPasswordTemplate, (RenderFragment<bool>)(revealed => builder => builder.AddMarkupContent(0, $"<span class=\"custom-reveal\">{(revealed ? "hide" : "show")}</span>")));
        });

        Assert.AreEqual("show", component.Find(".bit-tfl-rpb .custom-reveal").TextContent);

        component.Find(".bit-tfl-rpb").Click();

        Assert.AreEqual("hide", component.Find(".bit-tfl-rpb .custom-reveal").TextContent);
    }

    [TestMethod]
    public void BitTextFieldToggleRevealPasswordIsIgnoredWhenTheTypeIsNotPassword()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.CanRevealPassword, true);
        });

        component.InvokeAsync(component.Instance.ToggleRevealPassword).GetAwaiter().GetResult();

        Assert.AreEqual("text", component.Find(".bit-tfl-inp").GetAttribute("type"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldShowCountRendersTheCounter(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
            parameters.Add(p => p.DefaultValue, "abc");
        });

        Assert.AreEqual("3/10", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldShowCountWithoutAMaxLengthRendersOnlyTheCount()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.DefaultValue, "abcd");
        });

        Assert.AreEqual("4", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldCountFollowsTheKeystrokesWithoutImmediate()
    {
        // The counter reads the input event directly so it stays live even while the bound value is only
        // committed on the change event.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
        });

        Assert.AreEqual("0/10", component.Find(".bit-tfl-cnt").TextContent.Trim());

        component.Find(".bit-tfl-inp").Input("abcde");

        Assert.AreEqual("5/10", component.Find(".bit-tfl-cnt").TextContent.Trim());
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldCountIsNotRenderedByDefault()
    {
        var component = RenderComponent<BitTextField>();

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cnt").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tfl-ftr").Count);
    }

    [TestMethod]
    public void BitTextFieldCountTemplateTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.DefaultValue, "abc");
            parameters.Add(p => p.CountTemplate, (RenderFragment<int>)(count => builder => builder.AddContent(0, $"[{count}]")));
        });

        Assert.AreEqual("[3]", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldDescribedByPointsAtTheDescriptionAndTheCounter()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
            parameters.Add(p => p.Description, "a description");
        });

        var describedBy = component.Find(".bit-tfl-inp").GetAttribute("aria-describedby");

        Assert.IsNotNull(describedBy);

        var ids = describedBy!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.AreEqual(2, ids.Length);
        Assert.AreEqual(ids[0], component.Find(".bit-tfl-des").Id);
        Assert.AreEqual(ids[1], component.Find(".bit-tfl-cnt").Id);
    }

    [TestMethod]
    public void BitTextFieldDescribedByIgnoresACounterWithoutALimit()
    {
        // Without a MaxLength the counter is a bare number, which adds nothing to the announcement of the
        // field, so it is left out of the description.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
        });

        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-describedby"));
    }

    [TestMethod,
        DataRow("  bit  "),
        DataRow(" bit component "),
    ]
    public void BitTextFieldTrimIsNotAppliedWhileTyping(string value)
    {
        // Trimming on every keystroke would swallow the space the moment it is typed.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.Immediate, true);
        });

        component.Find(".bit-tfl-inp").Input(value);

        Assert.AreEqual(value, component.Instance.Value);

        component.Find(".bit-tfl-inp").Change(value);

        Assert.AreEqual(value.Trim(), component.Instance.Value);
    }

    [TestMethod,
        DataRow(true, "Enter"),
        DataRow(false, "Enter"),
    ]
    public void BitTextFieldMustRespondToTheEnterKey(bool isEnabled, string key)
    {
        var enterCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnEnter, () => enterCount++);
        });

        component.Find(".bit-tfl-inp").KeyDown(key);

        Assert.AreEqual(isEnabled ? 1 : 0, enterCount);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitTextFieldMustRespondToTheEscapeKey(bool isEnabled)
    {
        var escapeCount = 0;
        var enterCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.OnEnter, () => enterCount++);
            parameters.Add(p => p.OnEscape, () => escapeCount++);
        });

        component.Find(".bit-tfl-inp").KeyDown("Escape");

        Assert.AreEqual(isEnabled ? 1 : 0, escapeCount);
        Assert.AreEqual(0, enterCount);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldHtmlInputAttributesTest(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.SpellCheck, false);
            parameters.Add(p => p.AutoCorrect, false);
            parameters.Add(p => p.AutoCapitalize, "none");
            parameters.Add(p => p.EnterKeyHint, "search");
            parameters.Add(p => p.AutoComplete, "off");
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual("false", input.GetAttribute("spellcheck"));
        Assert.AreEqual("off", input.GetAttribute("autocorrect"));
        Assert.AreEqual("none", input.GetAttribute("autocapitalize"));
        Assert.AreEqual("search", input.GetAttribute("enterkeyhint"));
        // The autocomplete attribute is valid on a textarea too, so it is rendered in both modes.
        Assert.AreEqual("off", input.GetAttribute("autocomplete"));
    }

    [TestMethod]
    public void BitTextFieldPatternTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Pattern, "[A-Za-z]{3}");
        });

        Assert.AreEqual("[A-Za-z]{3}", component.Find(".bit-tfl-inp").GetAttribute("pattern"));
    }

    [TestMethod]
    public void BitTextFieldAutoCorrectOnTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.AutoCorrect, true);
            parameters.Add(p => p.SpellCheck, true);
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual("on", input.GetAttribute("autocorrect"));
        Assert.AreEqual("true", input.GetAttribute("spellcheck"));
    }

    [TestMethod]
    public void BitTextFieldFooterClassesAndStylesTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.Description, "a description");
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles { Footer = "custom-footer", Count = "custom-count" });
            parameters.Add(p => p.Styles, new BitTextFieldClassStyles { Footer = "color: red;", Count = "color: blue;" });
        });

        var footer = component.Find(".bit-tfl-ftr");
        Assert.IsTrue(footer.ClassList.Contains("custom-footer"));
        Assert.AreEqual("color: red;", footer.GetAttribute("style"));

        var count = component.Find(".bit-tfl-cnt");
        Assert.IsTrue(count.ClassList.Contains("custom-count"));
        Assert.AreEqual("color: blue;", count.GetAttribute("style"));
    }

    [TestMethod]
    public void BitTextFieldFocusedClassIsAppliedWithoutATrailingSpace()
    {
        var component = RenderComponent<BitTextField>();

        var bitTextField = component.Find(".bit-tfl");

        // The focused class is registered together with an optional custom one, so an unset custom class
        // must not leave the separator it would have been joined with behind.
        var cssClass = bitTextField.GetAttribute("class");
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-fcs"));
        Assert.AreEqual(cssClass?.Trim(), cssClass);
        Assert.IsFalse(cssClass?.Contains("  "));

        component.Find(".bit-tfl-inp").FocusIn();

        cssClass = bitTextField.GetAttribute("class");
        Assert.IsTrue(bitTextField.ClassList.Contains("bit-tfl-fcs"));
        Assert.AreEqual(cssClass?.Trim(), cssClass);
        Assert.IsFalse(cssClass?.Contains("  "));

        component.Find(".bit-tfl-inp").FocusOut();

        cssClass = bitTextField.GetAttribute("class");
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-fcs"));
        Assert.AreEqual(cssClass?.Trim(), cssClass);
        Assert.IsFalse(cssClass?.Contains("  "));
    }

    [TestMethod]
    public void BitTextFieldFocusedCustomClassTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles { Focused = "custom-focus" });
        });

        component.Find(".bit-tfl-inp").FocusIn();

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("custom-focus"));
    }

    [TestMethod]
    public void BitTextFieldRevealedPasswordIsMaskedAgainWhenTheRevealIsTakenAway()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
        });

        component.Find(".bit-tfl-rpb").Click();

        Assert.AreEqual("text", component.Find(".bit-tfl-inp").GetAttribute("type"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.CanRevealPassword, false);
        });

        Assert.AreEqual("password", component.Find(".bit-tfl-inp").GetAttribute("type"));
        Assert.AreEqual(0, component.FindAll(".bit-tfl-rpb").Count);
    }

    [TestMethod]
    public void BitTextFieldRevealedPasswordIsResetWhenTheTypeChanges()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
        });

        component.Find(".bit-tfl-rpb").Click();

        component.Render(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Email);
        });

        Assert.AreEqual("email", component.Find(".bit-tfl-inp").GetAttribute("type"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Password);
        });

        Assert.AreEqual("password", component.Find(".bit-tfl-inp").GetAttribute("type"));
        Assert.AreEqual("false", component.Find(".bit-tfl-rpb").GetAttribute("aria-pressed"));
    }

    [TestMethod]
    public void BitTextFieldMultilineAutoHeightClassIsIgnoredForNonTextTypes()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-mla"));
    }

    [TestMethod]
    public void BitTextFieldMultilineIsIgnoredForNonTextTypes()
    {
        // A password, a number or an email needs the behavior of a real input, so the textarea is only used
        // for the plain text types.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.Type, BitInputType.Password);
        });

        Assert.AreEqual("INPUT", component.Find(".bit-tfl-inp").TagName);
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-mlf"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldAriaDescriptionIsRenderedVisuallyHidden(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.AriaDescription, "a hidden description");
        });

        var ariaDescription = component.Find(".bit-tfl-dsc:not([role])");

        Assert.AreEqual("a hidden description", ariaDescription.TextContent);
        Assert.AreEqual(ariaDescription.Id, component.Find(".bit-tfl-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTextFieldAriaDescriptionIsNotRenderedWhenItIsNotSet()
    {
        var component = RenderComponent<BitTextField>();

        // Only the live region is left, which is visually hidden the same way but carries a role and is
        // never pointed at by aria-describedby.
        Assert.AreEqual(0, component.FindAll(".bit-tfl-dsc:not([role])").Count);
        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTextFieldDescribedByListsEveryPartInReadingOrder()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
            parameters.Add(p => p.Description, "a description");
            parameters.Add(p => p.AriaDescription, "a hidden description");
        });

        var describedBy = component.Find(".bit-tfl-inp").GetAttribute("aria-describedby");

        Assert.IsNotNull(describedBy);

        var ids = describedBy!.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        Assert.AreEqual(3, ids.Length);
        Assert.AreEqual(ids[0], component.Find(".bit-tfl-des").Id);
        Assert.AreEqual(ids[1], component.Find(".bit-tfl-dsc").Id);
        Assert.AreEqual(ids[2], component.Find(".bit-tfl-cnt").Id);
    }

    [TestMethod]
    public void BitTextFieldIconIsHiddenFromScreenReadersByDefault()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Emoji2");
        });

        var icon = component.Find(".bit-tfl-ico");

        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
        Assert.IsFalse(icon.HasAttribute("role"));
        Assert.IsFalse(icon.HasAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTextFieldIconAriaLabelTurnsTheIconIntoANamedImage()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Lock");
            parameters.Add(p => p.IconAriaLabel, "This value is encrypted");
        });

        var icon = component.Find(".bit-tfl-ico");

        Assert.AreEqual("img", icon.GetAttribute("role"));
        Assert.AreEqual("This value is encrypted", icon.GetAttribute("aria-label"));
        Assert.IsFalse(icon.HasAttribute("aria-hidden"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldTitleTest(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Title, "a tooltip");
        });

        // The frame carries it so the tooltip also covers the affixes and the icon around the input, and the
        // input carries it so it reaches a keyboard and an assistive technology.
        Assert.AreEqual("a tooltip", component.Find(".bit-tfl-fgp").GetAttribute("title"));
        Assert.AreEqual("a tooltip", component.Find(".bit-tfl-inp").GetAttribute("title"));
    }

    [TestMethod]
    public void BitTextFieldRendersNoTitleAttributeByDefault()
    {
        var component = RenderComponent<BitTextField>();

        Assert.IsFalse(component.Find(".bit-tfl-fgp").HasAttribute("title"));
        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("title"));
    }

    [TestMethod]
    public void BitTextFieldKeepsATitleWrittenOnTheInputAttributes()
    {
        // The explicit attribute of the input wins over the splatted ones, so a field with no Title of its
        // own must not write a null over the title the consumer splatted onto the input.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new() { { "title", "splatted" } });
        });

        Assert.AreEqual("splatted", component.Find(".bit-tfl-inp").GetAttribute("title"));
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(true, true),
        DataRow(false, false),
        DataRow(false, true),
    ]
    public void BitTextFieldMustRespondToTheBlurEvent(bool isEnabled, bool multiline)
    {
        var blurCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.OnBlur, () => blurCount++);
        });

        component.Find(".bit-tfl-inp").Blur();

        Assert.AreEqual(isEnabled ? 1 : 0, blurCount);
    }

    [TestMethod]
    public void BitTextFieldBlurTakesTheFocusedClassAway()
    {
        var component = RenderComponent<BitTextField>();

        component.Find(".bit-tfl-inp").FocusIn();

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-fcs"));

        component.Find(".bit-tfl-inp").FocusOut();

        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-fcs"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldSelectOnFocusIsWiredUpOnTheElement(bool selectOnFocus)
    {
        // The selection is made on the element itself rather than from the focus callback, because the
        // click that gives the input its focus would otherwise drop the selection again on its mouseup.
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.SelectOnFocus, selectOnFocus);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.TextField.setupSelectOnFocus"];

        Assert.AreEqual(selectOnFocus ? 1 : 0, invocations.Count);
    }

    [TestMethod]
    public void BitTextFieldSelectOnFocusIsTornDownWhenItIsTurnedOffLater()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.SelectOnFocus, true);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.SelectOnFocus, false);
        });

        var disposals = Context.JSInterop.Invocations["BitBlazorUI.TextField.disposeFeature"];

        Assert.AreEqual(1, disposals.Count);
        Assert.AreEqual("selectOnFocus", disposals.Single().Arguments[1]);
    }

    [TestMethod]
    public void BitTextFieldSelectAsyncSelectsTheValue()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
        });

        component.InvokeAsync(() => component.Instance.SelectAsync().AsTask()).GetAwaiter().GetResult();

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.Utils.selectText"].Count);
    }

    [TestMethod]
    public void BitTextFieldSelectRangeAsyncPassesThePositionsThrough()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "bit BlazorUI");
        });

        component.InvokeAsync(() => component.Instance.SelectRangeAsync(4, 10).AsTask()).GetAwaiter().GetResult();

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.TextField.setSelectionRange"].Single();

        Assert.AreEqual(4, invocation.Arguments[1]);
        Assert.AreEqual(10, invocation.Arguments[2]);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldClearAsyncEmptiesTheValueAndFiresOnClear(bool multiline)
    {
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Instance.ClearAsync().GetAwaiter().GetResult();

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
        Assert.AreEqual(1, clearCount);
    }

    [TestMethod]
    public void BitTextFieldClearAsyncDoesNotNeedTheClearButton()
    {
        // The method is the programmatic counterpart of the button, not a wrapper around it, so it works
        // whether or not the button is rendered.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);

        component.Instance.ClearAsync().GetAwaiter().GetResult();

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
    }

    [TestMethod]
    public void BitTextFieldClearAsyncResetsTheCounter()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual("5/10", component.Find(".bit-tfl-cnt").TextContent.Trim());

        component.Instance.ClearAsync().GetAwaiter().GetResult();

        Assert.AreEqual("0/10", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldClearLeavesTheCounterOnAValueItCouldNotClear()
    {
        // A one-way bound field with no way to report a change keeps its value, and a counter saying zero
        // next to a full input would be a lie.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "hello");
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
        });

        Assert.AreEqual("5/10", component.Find(".bit-tfl-cnt").TextContent.Trim());

        component.Instance.ClearAsync().GetAwaiter().GetResult();

        Assert.AreEqual("hello", component.Instance.Value);
        Assert.AreEqual("5/10", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod,
        DataRow(true, true),
        DataRow(false, false),
        DataRow(true, false),
    ]
    public void BitTextFieldClearAsyncIsIgnoredWhenTheFieldCannotBeEdited(bool readOnly, bool isEnabled)
    {
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.Disabled, isEnabled is false);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Instance.ClearAsync().GetAwaiter().GetResult();

        Assert.AreEqual("hello", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false),
    ]
    public void BitTextFieldClearButtonMarksTheRootSoTheNativeAffordanceCanBeHidden(bool showClearButton)
    {
        // A search input draws a clear affordance of its own, which the stylesheet takes away wherever the
        // component provides one, so the class has to be there even before a value shows the button.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Search);
            parameters.Add(p => p.ShowClearButton, showClearButton);
        });

        Assert.AreEqual(showClearButton, component.Find(".bit-tfl").ClassList.Contains("bit-tfl-clb"));
    }

    [TestMethod]
    public void BitTextFieldDisabledRequiredFieldWithoutALabelIsNotMarked()
    {
        // The asterisk of a required field follows the same rule as the one next to a label: a disabled
        // field cannot be submitted at all, so demanding a value from it says nothing.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-rnl"));
    }

    [TestMethod]
    public void BitTextFieldImmediateSetsUpTheCompositionGuard()
    {
        // The half-composed text of an input method editor must not reach the binding, which is only a
        // risk for a field that reports every keystroke in the first place.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
    }

    [TestMethod]
    public void BitTextFieldWithNothingToDisturbSetsUpNoCompositionGuard()
    {
        RenderComponent<BitTextField>();

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
    }

    [TestMethod]
    public void BitTextFieldEnterAndEscapeAlsoSetUpTheCompositionGuard()
    {
        // Enter commits the candidate of an input method editor and Escape cancels it, so a field that
        // gives either of them a meaning of its own has to know when a composition session is running.
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.OnEnter, () => { });
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
    }

    [TestMethod]
    public void BitTextFieldEscapeAloneSetsUpTheCompositionGuard()
    {
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.OnEscape, () => { });
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
    }

    [TestMethod]
    public void BitTextFieldCompositionGuardFollowsTheImmediateParameter()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Immediate, false);
        });

        var disposals = Context.JSInterop.Invocations["BitBlazorUI.TextField.disposeFeature"];

        Assert.AreEqual(1, disposals.Count);
        Assert.AreEqual("composition", disposals.Single().Arguments[1]);
    }

    [TestMethod]
    public void BitTextFieldShouldKeyItsScriptByTheUniqueIdRatherThanTheId()
    {
        // The script holds the field's features under a key it never looks up in the page, so the key is the unique id:
        // an Id can change, or be given to two fields alike, and either would cross their features.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Id, "named");
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
        });

        var setup = Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Single();

        Assert.AreEqual(component.Instance.UniqueId, setup.Arguments[0]);
    }

    [TestMethod]
    public void BitTextFieldMultilineIsWiredUpWhenItIsTurnedOnLater()
    {
        // The textarea only shows up once Multiline is on, so its behaviors cannot all be wired on the
        // first render of a field that starts out single-line.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.AutoHeight, true);
        });

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Count);
    }

    [TestMethod]
    public void BitTextFieldMultilineIsTornDownWhenItIsTurnedOffLater()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.Multiline, false);
        });

        var disposals = Context.JSInterop.Invocations["BitBlazorUI.TextField.disposeFeature"];

        Assert.AreEqual(1, disposals.Count);
        Assert.AreEqual("multiline", disposals.Single().Arguments[1]);
    }

    [TestMethod]
    public void BitTextFieldMultilineIsRewiredWhenItsBehaviorsChange()
    {
        // Both behaviors of the textarea are wired as listeners, so turning one of them on after the fact
        // has to reach the element instead of only being read once at the setup time.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.PreventEnter, true);
        });

        Assert.AreEqual(2, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Count);
    }

    [TestMethod,
        DataRow(BitPlacement.Top, "bit-tfl-ltp"),
        DataRow(BitPlacement.Bottom, "bit-tfl-lbt"),
        DataRow(BitPlacement.Start, "bit-tfl-lst"),
        DataRow(BitPlacement.End, "bit-tfl-led"),
    ]
    public void BitTextFieldLabelPositionTest(BitPlacement labelPosition, string expectedClass)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "a label");
            parameters.Add(p => p.LabelPlacement, labelPosition);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains(expectedClass));
    }

    [TestMethod]
    public void BitTextFieldRendersNoLabelPositionClassByDefault()
    {
        // Without a position each variant keeps the layout it comes with, so nothing is rendered for it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "a label");
        });

        var bitTextField = component.Find(".bit-tfl");

        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-ltp"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-lbt"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-lst"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-led"));
    }

    [TestMethod]
    public void BitTextFieldLabelPositionIsResetWhenItChanges()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "a label");
            parameters.Add(p => p.LabelPlacement, BitPlacement.Top);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-ltp"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.LabelPlacement, BitPlacement.Start);
        });

        var bitTextField = component.Find(".bit-tfl");
        Assert.IsTrue(bitTextField.ClassList.Contains("bit-tfl-lst"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-ltp"));
    }

    [TestMethod,
        DataRow(false, null, null),
        DataRow(true, null, "A label too long for the row"),
        DataRow(true, BitPlacement.Left, "A label too long for the row"),
        DataRow(true, BitPlacement.Top, null),
        DataRow(true, BitPlacement.Bottom, null),
        DataRow(true, BitPlacement.Start, null),
        DataRow(true, BitPlacement.End, null),
    ]
    public void BitTextFieldOffersTheLabelAsATooltipOnlyWhereItIsCutShort(bool underlined, BitPlacement? placement, string? expectedTitle)
    {
        // Only the underlined variant keeps the label on one row and cuts it with an ellipsis; a placement that
        // moves it off that row (the physical and combined values do not) lets it wrap, so nothing is hidden.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "A label too long for the row");
            parameters.Add(p => p.Underlined, underlined);
            parameters.Add(p => p.LabelPlacement, placement);
        });

        var label = component.Find(".bit-tfl-lbl");

        Assert.AreEqual(expectedTitle, label.GetAttribute("title"));
        Assert.AreEqual("A label too long for the row", label.QuerySelector(".bit-tfl-ltx")!.TextContent);
    }

    [TestMethod]
    public void BitTextFieldOffersNoTooltipForALabelTemplate()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Underlined, true);
            parameters.Add(p => p.LabelTemplate, builder => builder.AddContent(0, "Templated"));
        });

        Assert.IsFalse(component.Find(".bit-tfl-lbl").HasAttribute("title"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldLoadingRendersTheBusyIndicator(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual(1, component.FindAll(".bit-tfl-lod").Count);

        // The field draws its own spinner rather than rendering another component of the library.
        Assert.AreEqual(1, component.FindAll(".bit-tfl-lod .bit-tfl-spn").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tfl-lod .bit-ldn").Count);

        // The announcement comes from the live region of the field rather than from the indicator itself:
        // a region added to the page along with its text is regularly not announced at all.
        Assert.AreEqual("Loading", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldLoadingIsNotRenderedByDefault()
    {
        var component = RenderComponent<BitTextField>();

        Assert.AreEqual(0, component.FindAll(".bit-tfl-lod").Count);
    }

    [TestMethod]
    public void BitTextFieldLoadingAriaLabelTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingAriaLabel, "Checking the availability");
        });

        Assert.AreEqual("Checking the availability", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldLoadingTemplateTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span class=\"custom-loading\">...</span>")));
        });

        Assert.AreEqual(1, component.FindAll(".bit-tfl-lod .custom-loading").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tfl-lod .bit-tfl-spn").Count);
    }

    [TestMethod]
    public void BitTextFieldLoadingSlotHidesOnlyTheDefaultSpinnerFromAssistiveTechnologies()
    {
        // The live region is what says the field is busy, so the default spinner is muted rather than read out
        // a second time next to it; a template stays exposed, since it may carry content or actions of its own.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<em class=\"custom-loading\">wait</em>")));
        });

        Assert.IsFalse(component.Find(".bit-tfl-lod").HasAttribute("aria-hidden"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment?)null);
        });

        Assert.IsFalse(component.Find(".bit-tfl-lod").HasAttribute("aria-hidden"));
        Assert.AreEqual("true", component.Find(".bit-tfl-lod .bit-tfl-spn").GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitTextFieldLoadingIsAnnouncedAlongsideATemplate()
    {
        // A template that draws an indicator without saying anything - a bare spinner of its own - would
        // otherwise leave the busy state unannounced.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span class=\"custom-loading\">...</span>")));
        });

        Assert.AreEqual(1, component.FindAll(".bit-tfl-lod .custom-loading").Count);
        Assert.AreEqual("Loading", component.Find("[role=status]").TextContent);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.LoadingAriaLabel, "Checking the availability");
            parameters.Add(p => p.LoadingTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span class=\"custom-loading\">...</span>")));
        });

        Assert.AreEqual("Checking the availability", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldKeepsAnEmptyLiveRegionWhenThereIsNothingToAnnounce()
    {
        // A live region only announces what changes inside it after it is already on the page, so the
        // element is part of every field rather than arriving with the first thing it has to say.
        var component = RenderComponent<BitTextField>();

        var liveRegion = component.Find("[role=status]");

        Assert.IsTrue(liveRegion.ClassList.Contains("bit-tfl-dsc"));
        Assert.AreEqual(string.Empty, liveRegion.TextContent);
    }

    [TestMethod]
    public void BitTextFieldLiveRegionIsFilledAndEmptiedWithTheBusyState()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual("Loading", component.Find("[role=status]").TextContent);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Loading, false);
        });

        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldGhostTextIsAnnouncedThroughTheLiveRegion(bool multiline)
    {
        // The overlay itself is hidden from assistive technologies, so without the live region an inline
        // suggestion would be a feature only sighted users ever learn about.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.GhostText, "application form");
        });

        Assert.AreEqual("application form", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldBusyStateWinsOverTheSuggestionInTheLiveRegion()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.GhostText, "application form");
        });

        Assert.AreEqual("Loading", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldRequiredMarksALabelTemplateToo()
    {
        // A field rendered through a LabelTemplate is just as required as any other one, and the mark
        // belongs on its label rather than on the field group.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder => builder.AddContent(0, "custom")));
        });

        var bitTextField = component.Find(".bit-tfl");

        Assert.IsTrue(bitTextField.ClassList.Contains("bit-tfl-req"));
        Assert.IsFalse(bitTextField.ClassList.Contains("bit-tfl-rnl"));
        Assert.AreEqual(1, component.FindAll(".bit-tfl-wrp > label").Count);
    }

    [TestMethod]
    public void BitTextFieldLoadingKeepsTheFieldEditable()
    {
        // A busy field is still a field: whatever is running against the value must not stop the typing.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.IsFalse(input.HasAttribute("disabled"));
        Assert.IsFalse(input.HasAttribute("readonly"));

        input.Change("hello");

        Assert.AreEqual("hello", component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldLoadingCustomClassAndStyleTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles { Loading = "custom-loading" });
            parameters.Add(p => p.Styles, new BitTextFieldClassStyles { Loading = "color: red;" });
        });

        var loading = component.Find(".bit-tfl-lod");

        Assert.IsTrue(loading.ClassList.Contains("custom-loading"));
        Assert.AreEqual("color: red;", loading.GetAttribute("style"));
    }

    [TestMethod]
    public void BitTextFieldSpinnerClassAndStyleShouldReachTheDefaultSpinner()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles { Spinner = "custom-spinner" });
            parameters.Add(p => p.Styles, new BitTextFieldClassStyles { Spinner = "color: red;" });
        });

        var spinner = component.Find(".bit-tfl-spn");

        Assert.IsTrue(spinner.ClassList.Contains("custom-spinner"));
        Assert.AreEqual("color: red;", spinner.GetAttribute("style"));
    }

    [TestMethod,
        DataRow(BitInputMode.Numeric, "numeric"),
        DataRow(BitInputMode.Decimal, "decimal"),
        DataRow(BitInputMode.Email, "email"),
        DataRow(BitInputMode.None, "none"),
    ]
    public void BitTextFieldInputModeTest(BitInputMode inputMode, string expected)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputMode, inputMode);
        });

        Assert.AreEqual(expected, component.Find(".bit-tfl-inp").GetAttribute("inputmode"));
    }

    [TestMethod]
    public void BitTextFieldRendersNoInputModeAttributeByDefault()
    {
        // The inputmode of an input is decided by its type unless something says otherwise, so nothing is
        // rendered for the unset case.
        var component = RenderComponent<BitTextField>();

        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("inputmode"));
    }

    [TestMethod]
    public void BitTextFieldMultilineBehaviorsReachTheElement()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.PreventEnter, true);
            parameters.Add(p => p.MaxRows, 5);
        });

        var setup = Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Single();

        Assert.AreEqual(true, setup.Arguments[2]);   // autoHeight
        Assert.AreEqual(true, setup.Arguments[3]);   // preventEnter
        Assert.AreEqual(5, setup.Arguments[4]);      // maxRows

        // Setting the feature up measures the element once, so a field that is rendered with a value
        // already in it does not stay one row tall until the first keystroke.
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);
    }

    [TestMethod]
    public void BitTextFieldMaxRowsChangeIsPushedToTheElement()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.MaxRows, 5);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.MaxRows, 10);
        });

        var adjustments = Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"];

        Assert.AreEqual(2, adjustments.Count);
        Assert.AreEqual(10, adjustments.Last().Arguments[2]);
    }

    [TestMethod]
    public void BitTextFieldWiresNoJavaScriptForAPlainField()
    {
        // A plain single-line field is the most common one by far, so it must not pay for any of the
        // features that need listeners on its element.
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "a label");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupMultilineInput"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupGhostText"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupSelectOnFocus"].Count);
    }

    [TestMethod]
    public void BitTextFieldGhostTextIsRewiredWhenTheElementIsSwapped()
    {
        // The listeners of the ghost text sit on the element itself, and Multiline swaps that element
        // between an input and a textarea, so they have to follow it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.GhostText, "suggestion");
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupGhostText"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
        });

        Assert.AreEqual(2, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupGhostText"].Count);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldClearButtonShowsUpFromTheFirstKeystrokeWithoutImmediate(bool multiline)
    {
        // The button follows what the input holds rather than the bound value, which on a field without
        // Immediate is only committed on the change event.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ShowClearButton, true);
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);

        component.Find(".bit-tfl-inp").Input("h");

        Assert.AreEqual(1, component.FindAll(".bit-tfl-cbt").Count);
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldClearButtonGoesAwayWhenTheInputIsEmptiedByHand()
    {
        // Emptying the input by hand leaves nothing to clear, so the button goes away right then instead of
        // waiting for the value to be committed on blur.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual(1, component.FindAll(".bit-tfl-cbt").Count);

        component.Find(".bit-tfl-inp").Input(string.Empty);

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);
    }

    [TestMethod]
    public void BitTextFieldClearButtonFollowsTheTrimmedValueOnChange()
    {
        // The change event is the one that commits the value, and a trimmed value of nothing but spaces ends
        // up empty, so the button must not stay behind on it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.ShowClearButton, true);
        });

        component.Find(".bit-tfl-inp").Change("   ");

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);
        Assert.AreEqual("0", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldCountIsMarkedWhenItGoesAboveTheLimit()
    {
        // The keyboard cannot get there, since MaxLength renders the maxlength attribute, but a value
        // assigned from the code can.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 3);
            parameters.Add(p => p.DefaultValue, "abcdef");
        });

        var count = component.Find(".bit-tfl-cnt");

        Assert.AreEqual("6/3", count.TextContent.Trim());
        Assert.IsTrue(count.ClassList.Contains("bit-tfl-cno"));
    }

    [TestMethod,
        DataRow(3),
        DataRow(-1),
    ]
    public void BitTextFieldCountIsNotMarkedWithinTheLimit(int maxLength)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, maxLength);
            parameters.Add(p => p.DefaultValue, "abc");
        });

        Assert.IsFalse(component.Find(".bit-tfl-cnt").ClassList.Contains("bit-tfl-cno"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldInvalidMarksTheFieldWithoutAnEditContext(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldIsNotMarkedInvalidByDefault()
    {
        var component = RenderComponent<BitTextField>();

        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldInvalidIsResetWhenItChanges()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Invalid, false);
        });

        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldInvalidIsRenderedOnlyOnceOnAFieldTheEditContextRejectedToo()
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.Invalid, true);
        });

        component.Find("form").Submit();

        var classes = component.Find(".bit-tfl").ClassList;

        Assert.AreEqual(1, classes.Count(c => c == "bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldLoadingMarksTheInputAsBusy(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Loading, true);
        });

        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitTextFieldRendersNoAriaBusyAttributeByDefault()
    {
        var component = RenderComponent<BitTextField>();

        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitTextFieldDescribedByKeepsTheOneOfTheConsumer()
    {
        // The explicit attribute of the input wins over the splatted ones, so a describedby of the app would
        // be lost the moment the component has anything of its own to reference.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Description, "a description");
            parameters.Add(p => p.AriaDescription, "a hidden description");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-describedby", "external-id" } });
        });

        var describedBy = component.Find(".bit-tfl-inp").GetAttribute("aria-describedby");

        Assert.IsNotNull(describedBy);
        Assert.AreEqual("external-id", describedBy!.Split(' ').First());
        Assert.AreEqual(3, describedBy.Split(' ').Length);
    }

    [TestMethod]
    public void BitTextFieldDescribedByOfTheConsumerSurvivesOnItsOwn()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-describedby", "external-id" } });
        });

        Assert.AreEqual("external-id", component.Find(".bit-tfl-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTextFieldAriaInvalidOfTheConsumerIsNotOverwritten()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-invalid", "true" } });
        });

        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldGhostTextIsPushedAgainWhileASuggestionIsShown()
    {
        // The browser side drops the suggestion on every keystroke, and a field that only commits its value
        // on blur changes neither the GhostText nor the Value while it is typed into, so nothing else would
        // ever put it back.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.GhostText, "suggestion");
        });

        var pushes = Context.JSInterop.Invocations["BitBlazorUI.TextField.setGhostText"];

        Assert.AreEqual(1, pushes.Count);

        component.Render();

        Assert.AreEqual(2, pushes.Count);
        Assert.AreEqual("suggestion", pushes.Last().Arguments[1]);
    }

    [TestMethod]
    public void BitTextFieldGhostTextIsNotPushedAgainOnceItIsGone()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.GhostText, "suggestion");
        });

        component.Render(parameters =>
        {
            parameters.Add(p => p.GhostText, null);
        });

        var pushes = Context.JSInterop.Invocations["BitBlazorUI.TextField.setGhostText"];
        var countAfterTheSuggestionIsGone = pushes.Count;

        component.Render();

        Assert.AreEqual(countAfterTheSuggestionIsGone, pushes.Count);
        Assert.AreEqual(string.Empty, pushes.Last().Arguments[1]);
    }

    [TestMethod]
    public void BitTextFieldMultilinePinsItsIconAndButtonsToTheFirstRow()
    {
        // The field group stretches its children in the multiline mode, so the trailing icon has to be
        // rendered where the stylesheet can pin it next to the first line of the text.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.IconName, "Calendar");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual(1, component.FindAll(".bit-tfl-mlf .bit-tfl-ico").Count);
        Assert.AreEqual(1, component.FindAll(".bit-tfl-mlf .bit-tfl-cbt").Count);
    }

    [TestMethod]
    public void BitTextFieldCountCarriesNoExtraClassWithinTheLimit()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
        });

        var classes = component.Find(".bit-tfl-cnt").ClassList;

        Assert.AreEqual(1, classes.Length);
        Assert.IsTrue(classes.Contains("bit-tfl-cnt"));
    }

    [TestMethod]
    public void BitTextFieldCountCustomClassIsAppliedAlongsideTheExceededOne()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 2);
            parameters.Add(p => p.DefaultValue, "abcd");
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles { Count = "custom-count" });
        });

        var classes = component.Find(".bit-tfl-cnt").ClassList;

        Assert.IsTrue(classes.Contains("bit-tfl-cno"));
        Assert.IsTrue(classes.Contains("custom-count"));
    }

    [TestMethod]
    public void BitTextFieldCountStrategyDecidesWhatTheCounterShows()
    {
        // The default count is the one the browser holds the value against, in UTF-16 code units, which
        // makes a single emoji count as two. A strategy of its own counts what a reader sees instead.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
            parameters.Add(p => p.DefaultValue, "😀ab");
        });

        Assert.AreEqual("4/10", component.Find(".bit-tfl-cnt").TextContent.Trim());

        component.Render(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 10);
            parameters.Add(p => p.DefaultValue, "😀ab");
            parameters.Add(p => p.CountStrategy, (Func<string?, int>)(v => new StringInfo(v ?? string.Empty).LengthInTextElements));
        });

        Assert.AreEqual("3/10", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldCountStrategyFollowsTheKeystrokes()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.CountStrategy, (Func<string?, int>)(v => v?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length ?? 0));
        });

        Assert.AreEqual("0", component.Find(".bit-tfl-cnt").TextContent.Trim());

        component.Find(".bit-tfl-inp").Input("one two three");

        Assert.AreEqual("3", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldCountStrategyIsPassedToTheCountTemplate()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.DefaultValue, "😀");
            parameters.Add(p => p.CountStrategy, (Func<string?, int>)(v => new StringInfo(v ?? string.Empty).LengthInTextElements));
            parameters.Add(p => p.CountTemplate, (RenderFragment<int>)(count => builder => builder.AddContent(0, $"[{count}]")));
        });

        Assert.AreEqual("[1]", component.Find(".bit-tfl-cnt").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldClearButtonIgnoresACountStrategyThatReportsZero()
    {
        // The clear button asks whether there is anything to clear rather than reading the counter: a
        // strategy counting something other than characters is free to report a zero for a value that is
        // not empty, and the field would otherwise lose its clear button.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.CountStrategy, (Func<string?, int>)(_ => 0));
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);

        component.Find(".bit-tfl-inp").Input("hello");

        Assert.AreEqual(1, component.FindAll(".bit-tfl-cbt").Count);
    }

    [TestMethod]
    public void BitTextFieldCountIsMarkedWhenTheStrategyGoesAboveTheLimit()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 2);
            parameters.Add(p => p.DefaultValue, "one two three");
            parameters.Add(p => p.CountStrategy, (Func<string?, int>)(v => v?.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length ?? 0));
        });

        Assert.IsTrue(component.Find(".bit-tfl-cnt").ClassList.Contains("bit-tfl-cno"));
    }

    [TestMethod,
        DataRow("off"),
        DataRow("hard"),
        DataRow("soft"),
    ]
    public void BitTextFieldWrapTest(string wrap)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.Wrap, wrap);
        });

        Assert.AreEqual(wrap, component.Find(".bit-tfl-inp").GetAttribute("wrap"));
    }

    [TestMethod]
    public void BitTextFieldRendersNoWrapAttributeByDefault()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
        });

        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("wrap"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldAriaLabelTakesTheLabelledbyAway(bool multiline)
    {
        // aria-labelledby wins over aria-label, so pointing at the visible label while a name of its own
        // was given would quietly throw that name away.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Label, "Card number");
            parameters.Add(p => p.AriaLabel, "Card number, sixteen digits, no spaces");
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.IsFalse(input.HasAttribute("aria-labelledby"));
        Assert.AreEqual("Card number, sixteen digits, no spaces", input.GetAttribute("aria-label"));

        // The visible label keeps naming the field for the eye and for the click that focuses it.
        Assert.AreEqual(input.Id, component.Find(".bit-tfl-lbl").GetAttribute("for"));
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldErrorMessageIsRendered(bool multiline)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ErrorMessage, "That user name is already taken.");
        });

        Assert.AreEqual("That user name is already taken.", component.Find(".bit-tfl-erm span").TextContent.Trim());
    }

    [TestMethod]
    public void BitTextFieldErrorMessageIsNotRenderedByDefault()
    {
        var component = RenderComponent<BitTextField>();

        Assert.AreEqual(0, component.FindAll(".bit-tfl-erm").Count);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldErrorMessageMarksTheFieldInvalidOnItsOwn(bool multiline)
    {
        // A message saying what is wrong with the value is a rejection of it, so it must not need the
        // Invalid parameter next to it to draw the field as rejected.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.ErrorMessage, "rejected");
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldErrorMessageTemplateMarksTheFieldInvalidToo()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-error");
                builder.AddContent(2, "rejected");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual("rejected", component.Find(".bit-tfl-erm .custom-error").TextContent);
        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldErrorMessageTemplateWinsOverTheText()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "span");
                builder.AddAttribute(1, "class", "custom-error");
                builder.AddContent(2, "the template");
                builder.CloseElement();
            }));
        });

        Assert.AreEqual("the template", component.Find(".bit-tfl-erm").TextContent.Trim());

        // The plain text is not on screen, so it is not what the live region announces either.
        Assert.AreEqual("Invalid input", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldErrorMessageTemplateIsAnnouncedAsARejection()
    {
        // A template is free to render anything at all, so the region says the value was rejected rather than
        // staying silent and leaving the field sounding accepted.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder => builder.AddContent(0, "!")));
        });

        Assert.AreEqual("Invalid input", component.Find("[role=status]").TextContent);
        Assert.AreEqual(component.Find(".bit-tfl-erm").Id, component.Find(".bit-tfl-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTextFieldErrorMessageAriaLabelSpeaksForTheTemplate()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, "نام کاربری تکراری است");
            parameters.Add(p => p.ErrorMessage, "the plain text");
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder =>
            {
                builder.OpenElement(0, "i");
                builder.AddAttribute(1, "class", "warning-icon");
                builder.CloseElement();
            }));
        });

        var label = component.Find($"#{component.Find(".bit-tfl-inp").GetAttribute("aria-describedby")}");

        Assert.AreEqual("نام کاربری تکراری است", component.Find("[role=status]").TextContent);
        Assert.AreEqual("نام کاربری تکراری است", label.TextContent);
        Assert.IsTrue(label.ClassList.Contains("bit-tfl-dsc"));

        // Once the template goes, the plain text is on screen, and it is its own accessible text.
        component.Render(parameters => parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment?)null));

        Assert.AreEqual("the plain text", component.Find("[role=status]").TextContent);
        Assert.AreEqual(component.Find(".bit-tfl-erm").Id, component.Find(".bit-tfl-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod, DataRow(""), DataRow("  ")]
    public void BitTextFieldBlankErrorMessageAriaLabelFallsBackToTheDefault(string label)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessageAriaLabel, label);
            parameters.Add(p => p.ErrorMessageTemplate, (RenderFragment)(builder => builder.AddContent(0, "!")));
        });

        Assert.AreEqual("Invalid input", component.Find("[role=status]").TextContent);
        Assert.AreEqual(0, component.FindAll("[id$=\"-error-label\"]").Count);
    }

    [TestMethod]
    public void BitTextFieldInvalidIsOnlyAnnouncedWithAnErrorMessageAriaLabel()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Invalid, true);
        });

        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);
        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-describedby"));

        component.Render(parameters => parameters.Add(p => p.ErrorMessageAriaLabel, "مقدار نامعتبر"));

        Assert.AreEqual("مقدار نامعتبر", component.Find("[role=status]").TextContent);
        Assert.AreEqual("مقدار نامعتبر", component.Find($"#{component.Find(".bit-tfl-inp").GetAttribute("aria-describedby")}").TextContent);
    }

    [TestMethod]
    public void BitTextFieldErrorMessageIsResetWhenItGoesAway()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "rejected");
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, (string?)null);
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-erm").Count);
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void BitTextFieldErrorMessageIsRenderedOnlyOnceOnAFieldTheEditContextRejectedToo()
    {
        var component = RenderComponent<BitTextFieldValidationTest>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "rejected by the server");
        });

        component.Find("form").Submit();

        Assert.AreEqual(1, component.Find(".bit-tfl").ClassList.Count(c => c == "bit-inv"));
    }

    [TestMethod]
    public void BitTextFieldDescribedByPointsAtTheErrorMessageFirst()
    {
        // What is wrong with the value comes before the hint about what to type into it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.MaxLength, 20);
            parameters.Add(p => p.Description, "a description");
            parameters.Add(p => p.ErrorMessage, "rejected");
        });

        var ids = component.Find(".bit-tfl-inp").GetAttribute("aria-describedby")!.Split(' ');

        Assert.AreEqual(3, ids.Length);
        Assert.AreEqual(component.Find(".bit-tfl-erm").Id, ids[0]);
        Assert.AreEqual(component.Find(".bit-tfl-des").Id, ids[1]);
        Assert.AreEqual(component.Find(".bit-tfl-cnt").Id, ids[2]);
    }

    [TestMethod]
    public void BitTextFieldErrorMessageIsAnnouncedThroughTheLiveRegion()
    {
        var component = RenderComponent<BitTextField>();

        var liveRegion = component.Find("[role=status]");

        Assert.AreEqual(string.Empty, liveRegion.TextContent);

        component.Render(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "rejected");
        });

        Assert.AreEqual("rejected", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldErrorMessageWinsOverTheBusyStateInTheLiveRegion()
    {
        // What is wrong with the value outranks what the field is busy doing with it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.GhostText, "a suggestion");
            parameters.Add(p => p.ErrorMessage, "rejected");
        });

        Assert.AreEqual("rejected", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldErrorMessageCustomClassesAndStylesAreApplied()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "rejected");
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles
            {
                ErrorMessageContainer = "custom-error-container",
                ErrorMessage = "custom-error"
            });
            parameters.Add(p => p.Styles, new BitTextFieldClassStyles
            {
                ErrorMessageContainer = "padding: 1rem;",
                ErrorMessage = "font-weight: 900;"
            });
        });

        var container = component.Find(".bit-tfl-erm");

        Assert.IsTrue(container.ClassList.Contains("custom-error-container"));
        Assert.AreEqual("padding: 1rem;", container.GetAttribute("style"));

        var message = component.Find(".bit-tfl-erm span");

        Assert.IsTrue(message.ClassList.Contains("custom-error"));
        Assert.AreEqual("font-weight: 900;", message.GetAttribute("style"));
    }

    [TestMethod]
    public void BitTextFieldErrorMessageIsRenderedAboveTheFooter()
    {
        // The reason the value was refused is the first thing to read under the field, ahead of the hint
        // and the counter that share the footer.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowCount, true);
            parameters.Add(p => p.Description, "a description");
            parameters.Add(p => p.ErrorMessage, "rejected");
        });

        var children = component.Find(".bit-tfl").Children.ToList();

        var errorIndex = children.FindIndex(c => c.ClassList.Contains("bit-tfl-erm"));
        var footerIndex = children.FindIndex(c => c.ClassList.Contains("bit-tfl-ftr"));

        Assert.AreNotEqual(-1, errorIndex);
        Assert.AreNotEqual(-1, footerIndex);
        Assert.IsTrue(errorIndex < footerIndex);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldOnInputIsRaisedForEveryKeystrokeWithoutImmediate(bool multiline)
    {
        // The callback watches the text as it is typed without committing it, which is the whole point of
        // having it next to the value binding rather than on top of it.
        var values = new List<string?>();

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.OnInput, (ChangeEventArgs e) => values.Add(e.Value?.ToString()));
        });

        var input = component.Find(".bit-tfl-inp");

        input.Input("h");
        input.Input("he");

        CollectionAssert.AreEqual(new[] { "h", "he" }, values);
        Assert.IsNull(component.Instance.Value);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true),
    ]
    public void BitTextFieldRendersTheTypedTextUntilTheValueHoldsIt(bool multiline)
    {
        // Whatever renders the field in between - the page drawing itself again, a clock ticking - writes the value
        // attribute into the element, so it has to carry the text typed into it rather than the older value, or the
        // keys typed since would be thrown away.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.Value, "a");
            parameters.Add(p => p.ValueChanged, (string? _) => { });
        });

        component.Find(".bit-tfl-inp").Input("abc");
        component.Render();

        Assert.AreEqual("a", component.Instance.Value);
        Assert.AreEqual("abc", component.Find(".bit-tfl-inp").GetAttribute("value"));

        component.Find(".bit-tfl-inp").Change("abc");

        Assert.AreEqual("abc", component.Instance.Value);
        Assert.AreEqual("abc", component.Find(".bit-tfl-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTextFieldShowsAValueThePageSetsOverTheTypedText()
    {
        // The page emptying the field after a send, say: what it set is what the field shows, whatever was typed.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "a");
            parameters.Add(p => p.ValueChanged, (string? _) => { });
        });

        component.Find(".bit-tfl-inp").Input("abc");
        component.Render(parameters => parameters.Add(p => p.Value, "zzz"));

        Assert.AreEqual("zzz", component.Find(".bit-tfl-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTextFieldRendersTheTypedTextWhileADebounceHoldsItBack()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 10_000);
        });

        component.Find(".bit-tfl-inp").Input("ab");

        Assert.IsNull(component.Instance.Value);
        Assert.AreEqual("ab", component.Find(".bit-tfl-inp").GetAttribute("value"));
    }

    [TestMethod]
    public void BitTextFieldOnInputIsNotRaisedWhenTheFieldCannotBeEdited()
    {
        var count = 0;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.OnInput, () => count++);
        });

        component.Find(".bit-tfl-inp").Input("h");

        component.Render(parameters =>
        {
            parameters.Add(p => p.ReadOnly, false);
            parameters.Add(p => p.Disabled, true);
        });

        component.Find(".bit-tfl-inp").Input("h");

        Assert.AreEqual(0, count);
    }

    [TestMethod]
    public void BitTextFieldOnInputSetsUpTheCompositionGuard()
    {
        // The callback reports every keystroke, so the half-composed text of an input method editor has to
        // be kept away from it exactly as it is kept away from an Immediate binding.
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.OnInput, () => { });
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
    }

    [TestMethod]
    public void BitTextFieldRowsChangeIsRemeasuredWhileAutoHeightIsOn()
    {
        // The rows attribute is the floor the auto growing never falls below, and moving it changes the
        // height of a field whose content did not change at all.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.Rows, 2);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Rows, 6);
        });

        Assert.AreEqual(2, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);
    }

    [TestMethod]
    public void BitTextFieldSizeChangeIsRemeasuredWhileAutoHeightIsOn()
    {
        // Every size of the field comes with a line height of its own, so the same text takes a different
        // number of pixels once the size moves.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.Size, BitSize.Small);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Size, BitSize.Large);
        });

        Assert.AreEqual(2, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);
    }

    [TestMethod]
    public void BitTextFieldIsNotRemeasuredWhenNothingItDependsOnMoved()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.Rows, 2);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Label, "a label");
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count);
    }

    [TestMethod]
    public void BitTextFieldParamsShouldHaveCorrectParamName()
    {
        var paramName = BitTextFieldParams.ParamName;
        var expectedName = $"{nameof(BitParams)}.{nameof(BitTextField)}";

        Assert.AreEqual(expectedName, paramName);
    }

    [TestMethod]
    public void BitTextFieldParamsShouldImplementIBitComponentParams()
    {
        var @params = new BitTextFieldParams();

        Assert.IsInstanceOfType<IBitComponentParams>(@params);
        Assert.AreEqual(BitTextFieldParams.ParamName, @params.Name);
    }

    [TestMethod]
    public void BitTextFieldShouldApplyCascadingParametersFromBitParams()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitTextFieldParams
            {
                Size = BitSize.Large,
                Underlined = true,
                FullWidth = true,
                Accent = BitColor.Success,
                Background = BitColorKind.Tertiary,
                Label = "Cascaded label",
                Placeholder = "Cascaded placeholder",
                MaxLength = 12,
                Title = "Cascaded title"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitTextField>(0);
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-tfl");

        Assert.IsTrue(root.ClassList.Contains("bit-tfl-lg"));
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-und"));
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-fwd"));
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-suc"));
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-btr"));

        Assert.AreEqual("Cascaded label", component.Find(".bit-tfl-lbl").TextContent.Trim());

        var input = component.Find(".bit-tfl-inp");
        Assert.AreEqual("Cascaded placeholder", input.GetAttribute("placeholder"));
        Assert.AreEqual("12", input.GetAttribute("maxlength"));

        Assert.AreEqual("Cascaded title", component.Find(".bit-tfl-fgp").GetAttribute("title"));
    }

    [TestMethod]
    public void BitTextFieldDirectParametersShouldOverrideCascadingParameters()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitTextFieldParams
            {
                Size = BitSize.Large,
                Underlined = true,
                Placeholder = "Cascaded placeholder",
                Label = "Cascaded label"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitTextField>(0);
                builder.AddAttribute(1, nameof(BitTextField.Size), BitSize.Small);
                builder.AddAttribute(2, nameof(BitTextField.Label), "Own label");
                builder.CloseComponent();
            });
        });

        var root = component.Find(".bit-tfl");

        Assert.IsTrue(root.ClassList.Contains("bit-tfl-sm"));
        Assert.IsFalse(root.ClassList.Contains("bit-tfl-lg"));
        Assert.AreEqual("Own label", component.Find(".bit-tfl-lbl").TextContent.Trim());

        // What the field did not write for itself still comes from the cascade.
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-und"));
        Assert.AreEqual("Cascaded placeholder", component.Find(".bit-tfl-inp").GetAttribute("placeholder"));
    }

    [TestMethod]
    public void BitTextFieldShouldApplyCascadedParametersOfTheInputBaseClasses()
    {
        // ReadOnly, Required and Immediate are declared by the input base classes rather than by the component,
        // so they are tracked in sets of their own, apart from the parameters the component declares itself.
        var paramsList = new List<IBitComponentParams>
        {
            new BitTextFieldParams
            {
                ReadOnly = true,
                Required = true,
                AutoComplete = "off"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitTextField>(0);
                builder.CloseComponent();
            });
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.IsTrue(input.HasAttribute("readonly"));
        Assert.IsTrue(input.HasAttribute("required"));
        Assert.AreEqual("off", input.GetAttribute("autocomplete"));
        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-tfl-rdl"));
    }

    [TestMethod]
    public void BitTextFieldOwnInputBaseParametersShouldWinOverTheCascadedOnes()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitTextFieldParams
            {
                ReadOnly = true,
                Required = true
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitTextField>(0);
                builder.AddAttribute(1, nameof(BitTextField.ReadOnly), false);
                builder.CloseComponent();
            });
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.IsFalse(input.HasAttribute("readonly"));
        Assert.IsTrue(input.HasAttribute("required"));
    }

    [TestMethod]
    public void BitTextFieldCascadedTypeShouldReachTheRenderedInput()
    {
        // The rendered element type is resolved from a handler the parameter setter calls, so a Type that
        // arrives through the cascade rather than through the markup has to run it too.
        var paramsList = new List<IBitComponentParams>
        {
            new BitTextFieldParams
            {
                Type = BitInputType.Password,
                CanRevealPassword = true,
                InputMode = BitInputMode.Numeric
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitTextField>(0);
                builder.CloseComponent();
            });
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual("password", input.GetAttribute("type"));
        Assert.AreEqual("numeric", input.GetAttribute("inputmode"));
        Assert.IsNotNull(component.Find(".bit-tfl-rpb"));
    }

    [TestMethod]
    public void BitTextFieldParamsShouldApplyClassesAndStyles()
    {
        var paramsList = new List<IBitComponentParams>
        {
            new BitTextFieldParams
            {
                Classes = new() { Root = "cascaded-root", Input = "cascaded-input" },
                Styles = new() { Root = "color: red;", Label = "color: blue;" },
                Label = "Styled"
            }
        };

        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters, paramsList);
            parameters.AddChildContent(builder =>
            {
                builder.OpenComponent<BitTextField>(0);
                builder.CloseComponent();
            });
        });

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("cascaded-root"));
        Assert.IsTrue(component.Find(".bit-tfl-inp").ClassList.Contains("cascaded-input"));
        Assert.IsTrue(component.Find(".bit-tfl").GetAttribute("style")!.Contains("color: red"));
        Assert.IsTrue(component.Find(".bit-tfl-lbl").GetAttribute("style")!.Contains("color: blue"));
    }

    [TestMethod]
    [DataRow("prefix")]
    [DataRow("suffix")]
    [DataRow("icon")]
    [DataRow("loading")]
    public void BitTextFieldChromeShouldPutTheCaretInTheInput(string chrome)
    {
        // The frame shows a text cursor across its whole width, so the chrome inside it hands the focus to
        // the input rather than swallowing the press - in the browser, without a round trip to .NET.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            if (chrome == "prefix") parameters.Add(p => p.Prefix, "https://");
            if (chrome == "suffix") parameters.Add(p => p.Suffix, ".com");
            if (chrome == "icon") parameters.Add(p => p.IconName, "Calendar");
            if (chrome == "loading") parameters.Add(p => p.Loading, true);
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.TextField.setupChromeFocus");

        // The press is handled there, so the chrome carries no .NET handler of its own.
        var selector = chrome switch
        {
            "prefix" => ".bit-tfl-pre",
            "suffix" => ".bit-tfl-suf",
            "icon" => ".bit-tfl-ico",
            _ => ".bit-tfl-lod"
        };

        Assert.ThrowsExactly<MissingEventHandlerException>(() => component.Find(selector).Click());
    }

    [TestMethod]
    public void BitTextFieldWithoutChromeDoesNotSetUpTheChromeFocus()
    {
        // An icon with an action is a button of its own, which keeps its press; with nothing else in the frame
        // there is nothing to listen for.
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => { });
        });

        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.TextField.setupChromeFocus");
    }

    [TestMethod]
    public void BitTextFieldChromeFocusIsTakenAwayWithTheLastChrome()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Loading, true);
        });

        Context.JSInterop.VerifyInvoke("BitBlazorUI.TextField.setupChromeFocus");

        component.Render(parameters => parameters.Add(p => p.Loading, false));

        var dispose = Context.JSInterop.Invocations["BitBlazorUI.TextField.disposeFeature"];

        Assert.IsTrue(dispose.Any(i => (string?)i.Arguments[1] == "chromeFocus"));
    }

    [TestMethod]
    public void BitTextFieldIconShouldRenderAtTheTrailingEndByDefault()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Calendar");
        });

        var (iconIndex, inputWrapperIndex) = IndexOfIconAndInput(component);

        Assert.IsTrue(iconIndex > inputWrapperIndex);
    }

    [TestMethod,
     DataRow(BitPlacement.Start, true),
     DataRow(BitPlacement.End, false)]
    public void BitTextFieldIconPositionShouldDecideWhichEndTheIconSitsAt(BitPlacement position, bool beforeTheInput)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Calendar");
            parameters.Add(p => p.IconPlacement, position);
        });

        var (iconIndex, inputWrapperIndex) = IndexOfIconAndInput(component);

        Assert.AreEqual(beforeTheInput, iconIndex < inputWrapperIndex);
    }

    [TestMethod]
    public void BitTextFieldLeadingIconShouldKeepItsNameAndItsPressBehavior()
    {
        // The icon is one piece of markup placed at either end, so a leading one is named and answers a
        // press exactly like a trailing one does.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Lock");
            parameters.Add(p => p.IconAriaLabel, "Encrypted");
            parameters.Add(p => p.IconPlacement, BitPlacement.Start);
        });

        var icon = component.Find(".bit-tfl-ico");

        Assert.AreEqual("img", icon.GetAttribute("role"));
        Assert.AreEqual("Encrypted", icon.GetAttribute("aria-label"));
        Assert.IsNull(icon.GetAttribute("aria-hidden"));

        Context.JSInterop.VerifyInvoke("BitBlazorUI.TextField.setupChromeFocus");
    }

    [TestMethod]
    public void BitTextFieldShouldKeepAnAriaLabelOfTheConsumer()
    {
        // The explicit attribute of the input wins over the splatted ones, so an unset AriaLabel would
        // otherwise write a null over a name the consumer splatted and leave the input unnamed.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-label", "Splatted name" } });
        });

        Assert.AreEqual("Splatted name", component.Find(".bit-tfl-inp").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTextFieldAriaLabelShouldWinOverASplattedOne()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "The parameter");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-label", "Splatted name" } });
        });

        Assert.AreEqual("The parameter", component.Find(".bit-tfl-inp").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTextFieldShouldKeepAnAriaLabelledByOfTheConsumer()
    {
        // A field named by a heading or by a column header of the page around it points at that element,
        // which is an explicit naming and wins over the visible label of the field.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "The visible label");
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-labelledby", "outside-heading" } });
        });

        Assert.AreEqual("outside-heading", component.Find(".bit-tfl-inp").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitTextFieldLabelShouldNameTheInputWhenNothingElseDoes()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "The visible label");
        });

        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual(component.Find(".bit-tfl-lbl").Id, input.GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitTextFieldIconStaysAPlainGlyphWithoutAClickHandler()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Search");
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-icb").Count);
        Assert.AreEqual(1, component.FindAll("i.bit-tfl-ico").Count);
    }

    [TestMethod]
    public void BitTextFieldOnIconClickTurnsTheIconIntoANamedButton()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.IconTitle, "Search");
            parameters.Add(p => p.IconAriaLabel, "Search for what was typed");
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => { });
        });

        var button = component.Find(".bit-tfl-icb");

        Assert.AreEqual("button", button.GetAttribute("type"));
        Assert.AreEqual("Search", button.GetAttribute("title"));
        Assert.AreEqual("Search for what was typed", button.GetAttribute("aria-label"));

        // The glyph inside a named button is announced by the button, so it is hidden rather than read twice.
        var icon = component.Find(".bit-tfl-icb .bit-tfl-ico");
        Assert.AreEqual("true", icon.GetAttribute("aria-hidden"));
        Assert.IsNull(icon.GetAttribute("aria-label"));
    }

    [TestMethod]
    [DataRow(null, null, "Search", "Search")]
    [DataRow(null, "Run the search", "Search", null)]
    [DataRow("Search for it", "Run the search", "Search", "Search for it")]
    public void BitTextFieldIconButtonIsNeverLeftWithoutAName(string? ariaLabel, string? title, string iconName, string? expectedAriaLabel)
    {
        // A title names a button on its own, so the fallback only steps in when neither name was given.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, iconName);
            parameters.Add(p => p.IconTitle, title);
            parameters.Add(p => p.IconAriaLabel, ariaLabel);
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => { });
        });

        Assert.AreEqual(expectedAriaLabel, component.Find(".bit-tfl-icb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTextFieldIconButtonOfAnExternalIconFallsBackToAGenericName()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Icon, BitIconInfo.Css("my-icon"));
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => { });
        });

        Assert.AreEqual("Field action", component.Find(".bit-tfl-icb").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitTextFieldOnIconClickIsRaisedByTheIconButton()
    {
        var clicked = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => clicked++);
        });

        component.Find(".bit-tfl-icb").Click();

        Assert.AreEqual(1, clicked);
    }

    [TestMethod]
    public void BitTextFieldIconButtonKeepsWorkingOnAReadOnlyFieldAndStopsOnADisabledOne()
    {
        // An action the icon stands for - copying the value, opening what it points at - is not an edit,
        // so only the disabled state takes it away.
        var clicked = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => clicked++);
        });

        component.Find(".bit-tfl-icb").Click();
        Assert.AreEqual(1, clicked);
        Assert.IsFalse(component.Find(".bit-tfl-icb").HasAttribute("disabled"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
        });

        Assert.IsTrue(component.Find(".bit-tfl-icb").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitTextFieldLiveRegionIsPoliteAndAtomic()
    {
        var component = RenderComponent<BitTextField>();

        var liveRegion = component.Find("[role=status]");

        Assert.AreEqual("polite", liveRegion.GetAttribute("aria-live"));
        Assert.AreEqual("true", liveRegion.GetAttribute("aria-atomic"));
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitTextFieldClearingIsAnnouncedThroughTheLiveRegion(bool byTheButton)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.ShowClearButton, true);
        });

        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);

        if (byTheButton)
        {
            component.Find(".bit-tfl-cbt").Click();
        }
        else
        {
            component.Instance.ClearAsync().GetAwaiter().GetResult();
        }

        Assert.AreEqual("Cleared", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldClearedAnnouncementReplacesTheDefaultOne()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.ClearedAnnouncement, "The email address was cleared.");
        });

        component.Find(".bit-tfl-cbt").Click();

        Assert.AreEqual("The email address was cleared.", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldAnEmptyClearedAnnouncementKeepsTheClearingSilent()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.ClearedAnnouncement, string.Empty);
        });

        component.Find(".bit-tfl-cbt").Click();

        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldClearingIsAnnouncedOverAStateThatHasNotMoved()
    {
        // The rejection is still on the field after the clearing, so the state has nothing new to say;
        // what just happened is what the reader needs, and the state is not allowed to overwrite it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "admin");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.ErrorMessage, "That user name is already taken.");
        });

        Assert.AreEqual("That user name is already taken.", component.Find("[role=status]").TextContent);

        component.Find(".bit-tfl-cbt").Click();

        Assert.AreEqual("Cleared", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldTheStateIsAnnouncedAgainAfterAnActionTookTheRegionOver()
    {
        // The state is compared against what it last said rather than against what the region holds, so a
        // rejection that comes back after a clearing took the region over is announced again.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "admin");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.ErrorMessage, "That user name is already taken.");
        });

        component.Find(".bit-tfl-cbt").Click();

        Assert.AreEqual("Cleared", component.Find("[role=status]").TextContent);

        component.Render(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, null);
        });

        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);

        component.Render(parameters =>
        {
            parameters.Add(p => p.ErrorMessage, "That user name is already taken.");
        });

        Assert.AreEqual("That user name is already taken.", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldParamsShouldApplyTheIconTitleAndTheClearedAnnouncement()
    {
        var component = RenderComponent<BitParams>(parameters =>
        {
            parameters.Add(p => p.Parameters,
            [
                new BitTextFieldParams
                {
                    IconName = "Search",
                    IconTitle = "Cascaded title",
                    ClearedAnnouncement = "Cascaded announcement.",
                }
            ]);
            parameters.AddChildContent<BitTextField>(p =>
            {
                p.Add(x => x.DefaultValue, "hello");
                p.Add(x => x.ShowClearButton, true);
                p.Add(x => x.OnIconClick, (MouseEventArgs _) => { });
            });
        });

        Assert.AreEqual("Cascaded title", component.Find(".bit-tfl-icb").GetAttribute("title"));

        component.Find(".bit-tfl-cbt").Click();

        Assert.AreEqual("Cascaded announcement.", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldClearingWritesTheEmptyValueIntoTheElementItself()
    {
        // The text typed into a field without Immediate never reaches the value, so clearing produces no
        // difference for Blazor to patch and the old text would stay on screen under an empty field.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
        });

        component.Find(".bit-tfl-inp").Input("uncommitted");

        component.Find(".bit-tfl-cbt").Click();

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Last();

        Assert.AreEqual("value", invocation.Arguments[1]);
        Assert.AreEqual(string.Empty, invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitTextFieldClearingWritesBackWhatTheValueEndedUpBeing()
    {
        // A one-way bound field with no way to report a change keeps its value, so the element is put back
        // to that value rather than emptied behind a model that still holds it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "hello");
        });

        component.Instance.ClearAsync().GetAwaiter().GetResult();

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Last();

        Assert.AreEqual("hello", invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeEmptiesTheFieldAndFiresOnClear()
    {
        var clearCount = 0;
        var escapeCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.OnEscape, (KeyboardEventArgs _) => escapeCount++);
        });

        component.Find(".bit-tfl-inp").KeyDown(Key.Escape);

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
        Assert.AreEqual(1, clearCount);
        Assert.AreEqual(1, escapeCount);
        Assert.AreEqual("Cleared", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeNeedsNoClearButton()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "hello");
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-cbt").Count);

        component.Find(".bit-tfl-inp").KeyDown(Key.Escape);

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeLeavesAReadOnlyFieldAlone()
    {
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Find(".bit-tfl-inp").AssertDoesNotHear("onkeydown");

        Assert.AreEqual("hello", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
    }

    [TestMethod,
        DataRow(true, false, "hello", false, "claim"),
        DataRow(true, false, "hello", true, "claim"),
        DataRow(true, false, null, false, null),
        DataRow(true, true, "hello", false, null),
        DataRow(false, false, "hello", false, null)
    ]
    public void BitTextFieldClearOnEscapeClaimsTheKeyItClearsWith(bool clearOnEscape, bool readOnly, string? value, bool multiline, string? claim)
    {
        // The field carries data-bit-esc (Utils.claimEscape) for the press that clears it, so a dialog around it
        // stays open on that press, and only for that press: an empty field leaves the key to the dialog.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, clearOnEscape);
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.DefaultValue, value);
        });

        Assert.AreEqual(claim, component.Find(".bit-tfl-inp").GetAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeClaimsTheKeyForTextNotCommittedYet()
    {
        // A field that only commits on blur has no value while it is typed into, but the input has reported its
        // text, which is what the clear acts on - so the claim follows it there and back.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
        });

        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("data-bit-esc"));

        component.Find(".bit-tfl-inp").Input("h");

        Assert.IsNull(component.Instance.Value);
        Assert.AreEqual("claim", component.Find(".bit-tfl-inp").GetAttribute("data-bit-esc"));

        component.Find(".bit-tfl-inp").Input("");

        Assert.IsFalse(component.Find(".bit-tfl-inp").HasAttribute("data-bit-esc"));
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeLeavesTheKeyOfAOneWayBindingAlone()
    {
        var clearCount = 0;

        // A Value with neither a ValueChanged nor an OnChange refuses the empty value, so the Escape clears nothing
        // and is not claimed: it goes on to the dialog around the field instead of being taken for nothing.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.Value, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        var input = component.Find(".bit-tfl-inp");
        Assert.IsFalse(input.HasAttribute("data-bit-esc"));

        input.AssertDoesNotHear("onkeydown");

        Assert.AreEqual("hello", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
    }

    [TestMethod,
        DataRow(true, false, false, false),
        DataRow(false, true, false, false),
        DataRow(false, false, true, false),
        DataRow(false, false, false, true)
    ]
    public void BitTextFieldClearOnEscapeLeavesAModifiedEscapeAlone(bool shift, bool ctrl, bool alt, bool meta)
    {
        var clearCount = 0;

        // Utils.claimEscape never claims an Escape with a modifier, so the dialog around the field closes on it - and
        // the field must not clear on the same press.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        component.Find(".bit-tfl-inp").KeyDown(new KeyboardEventArgs { Key = "Escape", ShiftKey = shift, CtrlKey = ctrl, AltKey = alt, MetaKey = meta });

        Assert.AreEqual("hello", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeInAnEmptyFieldRaisesAndAnnouncesNothing()
    {
        var clearCount = 0;
        var escapeCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.OnClear, () => clearCount++);
            parameters.Add(p => p.OnEscape, (KeyboardEventArgs _) => escapeCount++);
        });

        component.Find(".bit-tfl-inp").KeyDown(Key.Escape);

        Assert.AreEqual(0, clearCount);
        Assert.AreEqual(1, escapeCount);
        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeClearsTextTheValueHasNotReceivedYet()
    {
        // Without Immediate the typed text only reaches the value on the change event, yet it is still
        // something the Escape throws away, so the clearing is announced and raised all the same.
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        var input = component.Find(".bit-tfl-inp");
        input.Input("typed");
        input.KeyDown(Key.Escape);

        Assert.AreEqual(1, clearCount);
        Assert.AreEqual("Cleared", component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    [DataRow(true)]
    [DataRow(false)]
    public void BitTextFieldClearingAValueItCouldNotClearRaisesAndAnnouncesNothing(bool byTheButton)
    {
        // A one-way bound field with no way to report a change keeps its value, so nothing was cleared.
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "hello");
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        if (byTheButton)
        {
            component.Find(".bit-tfl-cbt").Click();
        }
        else
        {
            component.Instance.ClearAsync().GetAwaiter().GetResult();
        }

        Assert.AreEqual("hello", component.Instance.Value);
        Assert.AreEqual(0, clearCount);
        Assert.AreEqual(string.Empty, component.Find("[role=status]").TextContent);
    }

    [TestMethod]
    public async Task BitTextFieldClearingDropsAnInputStillWaitingOutItsDebounce()
    {
        // The pending input event carries the text being thrown away; landing after the clearing it would
        // put that text straight back.
        string? value = null;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 5);
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.ValueChanged, (string? v) => value = v);
        });

        // Both events are raised in one turn of the renderer's dispatcher, which is where the debounce resumes, so the
        // Escape always lands while the input event is still waiting it out. Raised one after the other from the test,
        // a test thread held up for longer than the 5 ms debounce would let the text land first, and the Escape would
        // only clear it the ordinary way.
        Task typing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            var input = component.Find(".bit-tfl-inp");
            typing = input.InputAsync(new ChangeEventArgs { Value = "abc" });
            input.KeyDown(Key.Escape);
        });

        // The input event is only done once its debounce is, so a debounce the Escape had not cancelled would have
        // landed by now.
        await typing;

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
        Assert.IsTrue(string.IsNullOrEmpty(value));
    }

    [TestMethod]
    public async Task BitTextFieldChangeDropsAnInputStillWaitingOutItsDebounce()
    {
        // The change event commits the trimmed text; the untrimmed one of a pending input event must not
        // land after it and put the spaces back.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 5);
        });

        // Both events are raised in one turn of the renderer's dispatcher, which is where the debounce resumes, so the
        // change always lands while the input event is still waiting it out (see the test above).
        Task typing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            var input = component.Find(".bit-tfl-inp");
            typing = input.InputAsync(new ChangeEventArgs { Value = " abc " });
            input.Change(" abc ");
        });

        // The input event is only done once its debounce is, so a debounce the change had not cancelled would have
        // landed by now.
        await typing;

        Assert.AreEqual("abc", component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldEscapeDoesNotClearWithoutTheParameter()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
        });

        component.Find(".bit-tfl-inp").AssertDoesNotHear("onkeydown");

        Assert.AreEqual("hello", component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeSetsUpTheCompositionGuard()
    {
        // Escape cancels the candidate of an input method editor, so a field that clears on Escape has to
        // hide a composition session from the handler just like one carrying an OnEscape of its own.
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ClearOnEscape, true);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.setupComposition"].Count);
    }

    [TestMethod]
    public void BitTextFieldTrimmingIsWrittenBackIntoTheElement()
    {
        // The committed value does not move when only the whitespace around it was typed, so Blazor has
        // nothing to patch and the untrimmed text would stay on screen next to a trimmed value.
        var value = "bit";
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tfl-inp").Change("  bit  ");

        Assert.AreEqual("bit", value);

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Last();

        Assert.AreEqual("value", invocation.Arguments[1]);
        Assert.AreEqual("bit", invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitTextFieldAValueThatCannotChangeIsPutBackIntoTheElement()
    {
        // A Value bound without a ValueChanged and without an OnChange cannot take the new text, so what
        // is on screen is put back to what the field actually holds.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "hello");
        });

        component.Find(".bit-tfl-inp").Change("typed over it");

        Assert.AreEqual("hello", component.Instance.Value);

        var invocation = Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Last();

        Assert.AreEqual("hello", invocation.Arguments[2]);
    }

    [TestMethod]
    public void BitTextFieldAnOrdinaryChangeWritesNothingIntoTheElement()
    {
        // The value moved with what was typed, so Blazor patches the attribute on its own and the element
        // is left alone rather than written to on every change of every field.
        var value = string.Empty;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        component.Find(".bit-tfl-inp").Change("typed");

        Assert.AreEqual("typed", value);
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.Utils.setProperty"].Count);
    }

    [TestMethod]
    public void BitTextFieldClearingAnAutoHeightFieldRemeasuresIt()
    {
        // Writing the value into the element raises no input event, so the auto growing would leave the
        // field at the height of text that is no longer in it.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.AutoHeight, true);
            parameters.Add(p => p.ShowClearButton, true);
        });

        component.Find(".bit-tfl-inp").Input("one two three");

        var before = Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count;

        component.Find(".bit-tfl-cbt").Click();

        Assert.IsTrue(Context.JSInterop.Invocations["BitBlazorUI.TextField.adjustHeight"].Count > before);
    }

    [TestMethod]
    public void BitTextFieldMultilineRendersOneRowByDefault()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
        });

        // A textarea with no rows attribute is two rows tall in every browser; the field starts at one.
        Assert.AreEqual("1", component.Find("textarea").GetAttribute("rows"));
    }

    [TestMethod]
    public void BitTextFieldShouldCarryTheBaseAttributes()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Id, "the-field");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Name, "email");
            parameters.Add(p => p.TabIndex, "3");
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { ["data-splat"] = "root" });
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["data-input"] = "input" });
        });

        var root = component.Find(".bit-tfl");
        var input = component.Find(".bit-tfl-inp");

        Assert.AreEqual("the-field", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        Assert.IsTrue(root.ClassList.Contains("bit-rtl"));
        Assert.AreEqual("rtl", root.GetAttribute("dir"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
        Assert.AreEqual("root", root.GetAttribute("data-splat"));

        Assert.AreEqual("email", input.GetAttribute("name"));
        Assert.AreEqual("3", input.GetAttribute("tabindex"));
        Assert.AreEqual("input", input.GetAttribute("data-input"));
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, null),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitTextFieldVisibilityTest(BitVisibility visibility, string? expectedStyle)
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = component.Find(".bit-tfl").GetAttribute("style") ?? string.Empty;

        if (expectedStyle is null)
        {
            Assert.IsFalse(style.Contains("visibility") || style.Contains("display"));
        }
        else
        {
            StringAssert.Contains(style, expectedStyle);
        }
    }

    [TestMethod]
    public void BitTextFieldShouldKeepTheAriaDisabledThePageSplattedWhileEnabled()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-disabled"] = "false" });
        });

        // The input writes its own aria-disabled after the splat, so a null written there would take the page's
        // value away rather than leave it alone; a disabled field says "true" over it.
        Assert.AreEqual("false", component.Find(".bit-tfl-inp").GetAttribute("aria-disabled"));

        component.Render(parameters => parameters.Add(p => p.Disabled, true));

        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitTextFieldIconButtonShouldPairDisabledWithAriaDisabled()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => { });
        });

        var button = component.Find(".bit-tfl-icb");

        Assert.IsTrue(button.HasAttribute("disabled"));
        Assert.AreEqual("true", button.GetAttribute("aria-disabled"));
    }

    [TestMethod]
    public void BitTextFieldAriaBusyOfTheConsumerIsKeptWhileNotLoading()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { ["aria-busy"] = "true" });
        });

        Assert.AreEqual("true", component.Find(".bit-tfl-inp").GetAttribute("aria-busy"));
    }

    [TestMethod]
    public void BitTextFieldPrefixAndSuffixTemplatesWinOverTheText()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Prefix, "https://");
            parameters.Add(p => p.Suffix, ".com");
            parameters.Add(p => p.PrefixTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"custom-prefix\">P</b>")));
            parameters.Add(p => p.SuffixTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b class=\"custom-suffix\">S</b>")));
        });

        Assert.AreEqual(0, component.FindAll(".bit-tfl-pre").Count);
        Assert.AreEqual(0, component.FindAll(".bit-tfl-suf").Count);
        Assert.IsNotNull(component.Find(".bit-tfl-fgp > .custom-prefix"));
        Assert.IsNotNull(component.Find(".bit-tfl-fgp > .custom-suffix"));

        // A template is the consumer's own markup, which may answer a press itself, so no chrome focus is wired for it.
        Context.JSInterop.VerifyNotInvoke("BitBlazorUI.TextField.setupChromeFocus");
    }

    [TestMethod]
    public void BitTextFieldMarksTheEndsItsTemplatesHold()
    {
        // A template may leave nothing but text at its end of the frame, which no selector can see, so the root is what
        // tells the stylesheet that the parts beside it are not at that end of the frame - plain text affixes are parts
        // of the field, which say so themselves.
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Prefix, "https://");
            parameters.Add(p => p.Suffix, ".com");
        });

        var root = component.Find(".bit-tfl");
        Assert.IsFalse(root.ClassList.Contains("bit-tfl-ptm"));
        Assert.IsFalse(root.ClassList.Contains("bit-tfl-stm"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.PrefixTemplate, (RenderFragment)(builder => builder.AddContent(0, "https://")));
        });

        root = component.Find(".bit-tfl");
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-ptm"));
        Assert.IsFalse(root.ClassList.Contains("bit-tfl-stm"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.PrefixTemplate, (RenderFragment?)null);
            parameters.Add(p => p.SuffixTemplate, (RenderFragment)(builder => builder.AddContent(0, ".com")));
        });

        root = component.Find(".bit-tfl");
        Assert.IsFalse(root.ClassList.Contains("bit-tfl-ptm"));
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-stm"));
    }

    [TestMethod]
    public void BitTextFieldDescriptionTemplateWinsOverTheText()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Description, "plain");
            parameters.Add(p => p.DescriptionTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<p class=\"custom-description\">block</p>")));
        });

        var description = component.Find(".bit-tfl-des");

        Assert.AreEqual("block", description.QuerySelector(".custom-description")!.TextContent);
        Assert.AreEqual(0, description.QuerySelectorAll("span").Length);
        Assert.AreEqual(description.Id, component.Find(".bit-tfl-inp").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitTextFieldLabelTemplateShouldPointAtTheInput()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "plain");
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<em class=\"custom-label\">templated</em>")));
        });

        var label = component.Find(".bit-tfl-lbl");

        Assert.AreEqual("templated", label.QuerySelector(".custom-label")!.TextContent);
        Assert.AreEqual(0, label.QuerySelectorAll(".bit-tfl-ltx").Length);
        Assert.AreEqual(component.Find(".bit-tfl-inp").Id, label.GetAttribute("for"));
        Assert.AreEqual(label.Id, component.Find(".bit-tfl-inp").GetAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitTextFieldStylesAndClassesTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "A label");
            parameters.Add(p => p.Prefix, "pre");
            parameters.Add(p => p.Suffix, "suf");
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.Description, "a description");
            parameters.Add(p => p.Styles, new BitTextFieldClassStyles
            {
                Root = "color: red;",
                InputWrapper = "color: green;",
                Label = "color: blue;",
                FieldGroup = "color: yellow;",
                PrefixContainer = "color: purple;",
                Prefix = "color: orange;",
                Input = "color: teal;",
                RevealPassword = "color: olive;",
                RevealPasswordIconContainer = "color: pink;",
                RevealPasswordIcon = "color: brown;",
                ClearButton = "color: gray;",
                ClearButtonIcon = "color: black;",
                Icon = "color: white;",
                SuffixContainer = "color: cyan;",
                Suffix = "color: magenta;",
                DescriptionContainer = "color: lime;",
                Description = "color: navy;",
            });
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles
            {
                Root = "root-class",
                InputWrapper = "wrapper-class",
                Label = "label-class",
                FieldGroup = "group-class",
                PrefixContainer = "prefix-container-class",
                Prefix = "prefix-class",
                Input = "input-class",
                RevealPassword = "reveal-class",
                RevealPasswordIconContainer = "reveal-container-class",
                RevealPasswordIcon = "reveal-icon-class",
                ClearButton = "clear-class",
                ClearButtonIcon = "clear-icon-class",
                Icon = "icon-class",
                SuffixContainer = "suffix-container-class",
                Suffix = "suffix-class",
                DescriptionContainer = "description-container-class",
                Description = "description-class",
            });
        });

        void AssertPart(string selector, string cssClass, string style)
        {
            var element = component.Find(selector);

            Assert.IsTrue(element.ClassList.Contains(cssClass), $"{selector} lacks {cssClass}");
            StringAssert.Contains(element.GetAttribute("style"), style, $"{selector} lacks {style}");
        }

        AssertPart(".bit-tfl", "root-class", "color: red;");
        AssertPart(".bit-tfl-wrp", "wrapper-class", "color: green;");
        AssertPart(".bit-tfl-lbl", "label-class", "color: blue;");
        AssertPart(".bit-tfl-fgp", "group-class", "color: yellow;");
        AssertPart(".bit-tfl-pre", "prefix-container-class", "color: purple;");
        AssertPart(".bit-tfl-pre > span", "prefix-class", "color: orange;");
        AssertPart(".bit-tfl-inp", "input-class", "color: teal;");
        AssertPart(".bit-tfl-rpb", "reveal-class", "color: olive;");
        AssertPart(".bit-tfl-rpc", "reveal-container-class", "color: pink;");
        AssertPart(".bit-tfl-rpi", "reveal-icon-class", "color: brown;");
        AssertPart(".bit-tfl-cbt", "clear-class", "color: gray;");
        AssertPart(".bit-tfl-cbt > i", "clear-icon-class", "color: black;");
        AssertPart(".bit-tfl-ico", "icon-class", "color: white;");
        AssertPart(".bit-tfl-suf", "suffix-container-class", "color: cyan;");
        AssertPart(".bit-tfl-suf > span", "suffix-class", "color: magenta;");
        AssertPart(".bit-tfl-des", "description-container-class", "color: lime;");
        AssertPart(".bit-tfl-des > span", "description-class", "color: navy;");
    }

    [TestMethod]
    public void BitTextFieldIconButtonStylesAndClassesTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.IconName, "Search");
            parameters.Add(p => p.OnIconClick, (MouseEventArgs _) => { });
            parameters.Add(p => p.Styles, new BitTextFieldClassStyles { IconButton = "color: red;", Icon = "color: blue;" });
            parameters.Add(p => p.Classes, new BitTextFieldClassStyles { IconButton = "button-class", Icon = "icon-class" });
        });

        var button = component.Find(".bit-tfl-icb");

        Assert.IsTrue(button.ClassList.Contains("button-class"));
        Assert.AreEqual("color: red;", button.GetAttribute("style"));
        Assert.IsTrue(component.Find(".bit-tfl-icb .bit-tfl-ico").ClassList.Contains("icon-class"));
        Assert.AreEqual("color: blue;", component.Find(".bit-tfl-icb .bit-tfl-ico").GetAttribute("style"));
    }

    [TestMethod]
    public void BitTextFieldClearButtonIconsTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ShowClearButton, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.ClearButtonIconName, "ChromeClose");
        });

        Assert.IsTrue(component.Find(".bit-tfl-cbt > i").ClassList.Contains("bit-icon--ChromeClose"));

        // An external icon takes precedence over the built-in name.
        component.Render(parameters => parameters.Add(p => p.ClearButtonIcon, BitIconInfo.Css("my-clear")));

        var icon = component.Find(".bit-tfl-cbt > i");

        Assert.IsTrue(icon.ClassList.Contains("my-clear"));
        Assert.IsFalse(icon.ClassList.Contains("bit-icon--ChromeClose"));
    }

    [TestMethod]
    public void BitTextFieldRevealPasswordIconsTest()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Type, BitInputType.Password);
            parameters.Add(p => p.CanRevealPassword, true);
            parameters.Add(p => p.RevealPasswordIconName, "RedEye");
            parameters.Add(p => p.HidePasswordIconName, "Hide");
        });

        Assert.IsTrue(component.Find(".bit-tfl-rpi").ClassList.Contains("bit-icon--RedEye"));

        component.Find(".bit-tfl-rpb").Click();

        Assert.IsTrue(component.Find(".bit-tfl-rpi").ClassList.Contains("bit-icon--Hide"));

        // The external icons win over the names in either state.
        component.Render(parameters =>
        {
            parameters.Add(p => p.RevealPasswordIcon, BitIconInfo.Css("my-reveal"));
            parameters.Add(p => p.HidePasswordIcon, BitIconInfo.Css("my-hide"));
        });

        Assert.IsTrue(component.Find(".bit-tfl-rpi").ClassList.Contains("my-hide"));

        component.Find(".bit-tfl-rpb").Click();

        Assert.IsTrue(component.Find(".bit-tfl-rpi").ClassList.Contains("my-reveal"));
    }

    [TestMethod]
    public void BitTextFieldRendersNoSpellCheckOrAutoCorrectAttributeByDefault()
    {
        var component = RenderComponent<BitTextField>();

        var input = component.Find(".bit-tfl-inp");

        // Both are left to the browser unless the field says otherwise.
        Assert.IsFalse(input.HasAttribute("spellcheck"));
        Assert.IsFalse(input.HasAttribute("autocorrect"));
        Assert.IsFalse(input.HasAttribute("autocapitalize"));
        Assert.IsFalse(input.HasAttribute("enterkeyhint"));
        Assert.IsFalse(input.HasAttribute("pattern"));
    }

    [TestMethod]
    public async Task BitTextFieldThrottleCommitsTheFirstKeystrokeAtOnce()
    {
        var values = new List<string?>();

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.ThrottleTime, 60_000);
            parameters.Add(p => p.ValueChanged, (string? v) => values.Add(v));
        });

        var input = component.Find(".bit-tfl-inp");

        // The first value of a burst is handled from within the keystroke that delivered it; the ones inside the
        // interval wait for the input to go quiet, which this test never does (the dispose drops the wait).
        await input.InputAsync(new ChangeEventArgs { Value = "a" });
        _ = input.InputAsync(new ChangeEventArgs { Value = "ab" });

        CollectionAssert.AreEqual(new[] { "a" }, values);
        Assert.AreEqual("a", component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldOnKeyDownIsRaisedBeforeOnEnterAndOnEscape()
    {
        var log = new List<string>();

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.OnKeyDown, (KeyboardEventArgs e) => log.Add($"down:{e.Key}"));
            parameters.Add(p => p.OnEnter, (KeyboardEventArgs _) => log.Add("enter"));
            parameters.Add(p => p.OnEscape, (KeyboardEventArgs _) => log.Add("escape"));
        });

        var input = component.Find(".bit-tfl-inp");
        input.KeyDown("Enter");
        input.KeyDown("Escape");
        input.KeyDown("a");

        CollectionAssert.AreEqual(new[] { "down:Enter", "enter", "down:Escape", "escape", "down:a" }, log);
    }

    [TestMethod,
        DataRow(false),
        DataRow(true)
    ]
    public async Task BitTextFieldOnEnterIsRaisedAfterTheTypedTextIsCommitted(bool multiline)
    {
        var log = new List<string>();
        string? text = null;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, multiline);
            parameters.Add(p => p.PreventEnter, multiline);
            parameters.Bind(p => p.Value, text, v => text = v);
            parameters.Add(p => p.OnChange, (string? v) => log.Add($"change:{v}"));
            parameters.Add(p => p.OnEnter, (KeyboardEventArgs _) => log.Add($"enter:{text}"));
        });

        component.Find(".bit-tfl-inp").Input("hello");
        Assert.IsNull(text);

        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);
        CollectionAssert.AreEqual(new[] { "change:hello", "enter:hello" }, log);

        // The change event the browser raises for that same edit once the key is handled reports nothing again, and
        // neither does an Enter with nothing typed since.
        component.Find(".bit-tfl-inp").Change("hello");
        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);
        CollectionAssert.AreEqual(new[] { "change:hello", "enter:hello", "enter:hello" }, log);

        // The next edit is committed by its change event as ever.
        component.Find(".bit-tfl-inp").Input("hello!");
        component.Find(".bit-tfl-inp").Change("hello!");
        Assert.AreEqual("hello!", text);
        Assert.AreEqual("change:hello!", log[^1]);
    }

    [TestMethod]
    public async Task BitTextFieldOnEnterCommitsTheTextADebounceHoldsBack()
    {
        string? text = null;
        string? atEnter = null;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 60_000);
            parameters.Bind(p => p.Value, text, v => text = v);
            parameters.Add(p => p.OnEnter, (KeyboardEventArgs _) => atEnter = text);
        });

        _ = component.Find(".bit-tfl-inp").InputAsync(new ChangeEventArgs { Value = "hello" });
        Assert.IsNull(text);

        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);

        Assert.AreEqual("hello", atEnter);
    }

    [TestMethod]
    public async Task BitTextFieldTextClearedInOnEnterIsNotPutBackByTheChangeEventOfTheSameEdit()
    {
        string? sent = null;

        var component = RenderComponent<BitTextFieldSendOnEnterTest>(parameters =>
        {
            parameters.Add(p => p.OnSend, (string? v) => sent = v);
        });

        component.Find(".bit-tfl-inp").Input("hello");
        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);

        Assert.AreEqual("hello", sent);
        Assert.IsTrue(string.IsNullOrEmpty(component.Find(".bit-tfl-inp").GetAttribute("value")));
        Assert.AreEqual("0", component.Find(".bit-tfl-ftr span").TextContent.Trim());

        // On a server circuit this event was raised before the clearing reached the browser.
        component.Find(".bit-tfl-inp").Change("hello");

        Assert.IsTrue(string.IsNullOrEmpty(component.FindComponent<BitTextField>().Instance.Value));
        Assert.IsTrue(string.IsNullOrEmpty(component.Find(".bit-tfl-inp").GetAttribute("value")));
    }

    [TestMethod]
    public async Task BitTextFieldOnEnterCommitsTheTrimmedText()
    {
        var changes = new List<string?>();
        string? atEnter = null;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Trim, true);
            parameters.Add(p => p.OnChange, (string? v) => changes.Add(v));
        });
        component.Render(parameters => parameters.Add(p => p.OnEnter, () => atEnter = component.Instance.Value));

        component.Find(".bit-tfl-inp").Input("  hello ");
        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);
        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);
        Assert.AreEqual("hello", atEnter);

        component.Find(".bit-tfl-inp").Change("  hello ");

        CollectionAssert.AreEqual(new[] { "hello" }, changes);
        Assert.AreEqual("hello", component.Find(".bit-tfl-inp").GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitTextFieldOnEnterCommitsTheTextOfAMaskedFieldLaidOut()
    {
        var changes = new List<string?>();
        string? atEnter = null;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Mask, "##/##");
            parameters.Add(p => p.OnChange, (string? v) => changes.Add(v));
        });
        component.Render(parameters => parameters.Add(p => p.OnEnter, () => atEnter = component.Instance.Value));

        component.Find(".bit-tfl-inp").Input("1234");
        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);
        component.Find(".bit-tfl-inp").Change("12/34");

        Assert.AreEqual("12/34", atEnter);
        CollectionAssert.AreEqual(new[] { "12/34" }, changes);
    }

    [TestMethod]
    public async Task BitTextFieldOnEnterCommitsNothingInAReadOnlyField()
    {
        var changes = 0;
        var enters = 0;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, "kept");
            parameters.Add(p => p.OnChange, (string? _) => changes++);
            parameters.Add(p => p.OnEnter, () => enters++);
        });

        component.Find(".bit-tfl-inp").Input("typed");
        await component.Find(".bit-tfl-inp").KeyDownAsync(Key.Enter);

        Assert.AreEqual(1, enters);
        Assert.AreEqual(0, changes);
        Assert.AreEqual("kept", component.Instance.Value);
    }

    [TestMethod]
    public void BitTextFieldClearOnEscapeClearsAMultilineFieldToo()
    {
        var clearCount = 0;
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.ClearOnEscape, true);
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnClear, () => clearCount++);
        });

        Assert.AreEqual("claim", component.Find("textarea").GetAttribute("data-bit-esc"));

        component.Find("textarea").KeyDown(Key.Escape);

        Assert.IsTrue(string.IsNullOrEmpty(component.Instance.Value));
        Assert.AreEqual(1, clearCount);
    }

    [TestMethod,
        DataRow(true, false, true),
        DataRow(true, true, false),
        DataRow(false, false, false)
    ]
    public void BitTextFieldAutoFocusShouldFocusTheInputOnTheFirstRenderUnlessDisabled(bool autoFocus, bool disabled, bool focused)
    {
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.AutoFocus, autoFocus);
            parameters.Add(p => p.Disabled, disabled);
        });

        // The autofocus attribute is only honored for an element of the initial document, which an interactively
        // rendered input is not, so the focus is moved from the first render instead - never onto a disabled field.
        Assert.AreEqual(focused, Context.JSInterop.Invocations.Any(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
    }

    [TestMethod]
    public async Task BitTextFieldShouldTearDownItsScriptOnDisposeOnlyWhenItSetOneUp()
    {
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Multiline, true);
            parameters.Add(p => p.Immediate, true);
        });

        await Context.DisposeComponentsAsync();

        // Every feature of the field owns listeners on the element, which are taken away with the field.
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.TextField.dispose"].Count);
    }

    [TestMethod]
    public async Task BitTextFieldWithoutAScriptShouldNotCallTheScriptOnDispose()
    {
        RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "a label");
        });

        await Context.DisposeComponentsAsync();

        // A plain field set nothing up, so it has nothing to tear down and pays no round trip for it.
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.TextField.dispose"].Count);
    }

    [TestMethod]
    public async Task BitTextFieldDisposeShouldKeepItsDotNetReferenceUntilTheScriptLetsGoOfTheField()
    {
        // The script answers later, the way it does in a browser: until it lets go of the field accepting the ghost
        // text still calls back through the reference the ghost text was set up with.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.TextField.dispose", _ => true);

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.GhostText, "suggestion");
        });

        var setup = Context.JSInterop.Invocations["BitBlazorUI.TextField.setupGhostText"].Single();
        var reference = (DotNetObjectReference<BitTextField>)setup.Arguments[2]!;
        var textField = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, dispose.Invocations);
        Assert.AreSame(textField, reference.Value);

        dispose.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitTextFieldShouldIgnoreAGhostTextAcceptedWhileItIsBeingDisposed()
    {
        // A Tab that accepts the ghost text in the round trip of the disposal arrives through the reference that is
        // alive until the script lets go of the field - for a field that is going away.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.TextField.dispose", _ => true);
        var accepted = 0;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.GhostText, "suggestion");
            parameters.Add(p => p.OnGhostTextAccepted, (string? _) => accepted++);
        });

        var textField = component.Instance;

        var disposal = Context.DisposeComponentsAsync();

        await component.InvokeAsync(() => textField._NotifyGhostTextAccepted("suggestion"));

        dispose.SetVoidResult();
        await disposal;

        Assert.AreEqual(0, accepted);
    }

    [TestMethod]
    public async Task BitTextFieldDisposeShouldDropAnInputStillWaitingOutItsDebounce()
    {
        var changes = 0;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Immediate, true);
            parameters.Add(p => p.DebounceTime, 5);
            parameters.Add(p => p.ValueChanged, (string? _) => changes++);
        });

        // The input event and the disposal are made in one turn of the renderer's dispatcher, which is where the
        // debounce resumes, so the field is always gone while the debounce is still waiting. Made one after the other
        // from the test, a test thread held up for longer than the 5 ms debounce would let the value land before the
        // disposal, and the test would fail.
        Task typing = Task.CompletedTask;
        await component.InvokeAsync(() =>
        {
            typing = component.Find(".bit-tfl-inp").InputAsync(new ChangeEventArgs { Value = "abc" });

            return Context.DisposeComponentsAsync();
        });

        // The input event is only done once its debounce is, so a debounce the disposal had not cancelled would have
        // landed by now.
        await typing;

        // A debounce that ran against a field that is no longer there would hand the binding a value it never typed.
        Assert.AreEqual(0, changes);
    }

    // Which end the icon sits at is a question about the order of the children of the frame, so the two
    // are located by their classes rather than by comparing element references.
    private static (int Icon, int InputWrapper) IndexOfIconAndInput(IRenderedComponent<BitTextField> component)
    {
        var classes = component.Find(".bit-tfl-fgp").Children.Select(c => c.ClassName ?? string.Empty).ToList();

        return (classes.FindIndex(c => c.Contains("bit-tfl-ico")), classes.FindIndex(c => c.Contains("bit-tfl-ghw")));
    }
}
