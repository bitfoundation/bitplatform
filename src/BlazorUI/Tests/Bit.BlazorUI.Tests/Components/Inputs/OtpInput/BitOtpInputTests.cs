using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.JSInterop;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Bunit;

namespace Bit.BlazorUI.Tests.Components.Inputs.OtpInput;

[TestClass]
public class BitOtpInputTests : BunitTestContext
{
    // The inputs the component asked the browser to focus, in order: a horizontal arrow asks through the component's
    // own script, which drops a focus the user has since moved on from (see BitOtpInput.ts focusAfterArrow), and every
    // other move asks through Blazor's.
    private ElementReference[] FocusedInputs() => Context.JSInterop.Invocations
        .Where(i => i.Identifier is "Blazor._internal.domWrapper.focus" or "BitBlazorUI.OtpInput.focusAfterArrow" or "BitBlazorUI.OtpInput.focusAfterInput" or "BitBlazorUI.OtpInput.focusAfterCode")
        .Select(i => (ElementReference)i.Arguments[0]!)
        .ToArray();

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputTest(bool isEnabled)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Disabled, isEnabled is false);
        });

        var bitOtpInput = com.Find(".bit-otp");

        if (isEnabled)
        {
            Assert.IsFalse(bitOtpInput.ClassList.Contains("bit-dis"));
        }
        else
        {
            Assert.IsTrue(bitOtpInput.ClassList.Contains("bit-dis"));
        }
    }

    [TestMethod,
        DataRow(4),
        DataRow(6)
    ]
    public void BitOtpInputLengthTest(int length)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, length);
        });

        var bitOtpInput = com.Find(".bit-otp-iwr");

        Assert.AreEqual(length, bitOtpInput.Children.Length);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputReversedTest(bool reversed)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Reversed, reversed);
        });

        var bitOtpInput = com.Find(".bit-otp");

        if (reversed)
        {
            Assert.IsTrue(bitOtpInput.ClassList.Contains("bit-otp-rvs"));
        }
        else
        {
            Assert.IsFalse(bitOtpInput.ClassList.Contains("bit-otp-rvs"));
        }
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputVerticalTest(bool vertical)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Vertical, vertical);
        });

        var bitOtpInput = com.Find(".bit-otp");

        if (vertical)
        {
            Assert.IsTrue(bitOtpInput.ClassList.Contains("bit-otp-vrt"));
        }
        else
        {
            Assert.IsFalse(bitOtpInput.ClassList.Contains("bit-otp-vrt"));
        }
    }

    [TestMethod,
        DataRow(BitInputType.Text),
        DataRow(BitInputType.Number),
        DataRow(BitInputType.Password)
    ]
    public void BitInputTypeTest(BitInputType inputType)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 1);
            parameters.Add(p => p.Type, inputType);
        });

        // A number typed input is the wrong element for a single character box (it reports an empty value
        // for e/+/-/., it carries spin buttons and the wheel changes it), so the numeric type is rendered
        // as a text input whose numeric keyboard comes from the inputmode.
        string inputTypeAttribute = inputType switch
        {
            BitInputType.Text => "text",
            BitInputType.Number => "text",
            BitInputType.Password => "password",
            _ => string.Empty
        };

        string inputModeAttribute = inputType switch
        {
            BitInputType.Text => "text",
            BitInputType.Number => "numeric",
            BitInputType.Password => "text",
            _ => string.Empty
        };

        var bitOtpInput = com.Find(".bit-otp-inp");

        Assert.AreEqual(inputTypeAttribute, bitOtpInput.GetAttribute("type"));
        Assert.AreEqual(inputModeAttribute, bitOtpInput.GetAttribute("inputmode"));
    }

    [TestMethod,
        DataRow(BitInputType.Email, "email"),
        DataRow(BitInputType.Url, "url")
    ]
    public void BitOtpInputShouldNotRenderTheConstraintValidatedTypes(BitInputType inputType, string expectedInputMode)
    {
        // An email or a url typed input carries a constraint validation that a single character can never
        // satisfy, which would leave every box permanently invalid and keep a plain html form from ever
        // submitting. Only the keyboard the type was picked for survives, which is the inputmode.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, inputType);
        });

        var input = com.Find(".bit-otp-inp");

        Assert.AreEqual("text", input.GetAttribute("type"));
        Assert.AreEqual(expectedInputMode, input.GetAttribute("inputmode"));
    }

    [TestMethod]
    public void BitOtpInputShouldStillRenderATelTypedInput()
    {
        // Unlike the email and the url types, the tel one carries no constraint validation, so there is
        // nothing about it that a single character box cannot satisfy.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, BitInputType.Tel);
        });

        var input = com.Find(".bit-otp-inp");

        Assert.AreEqual("tel", input.GetAttribute("type"));
        Assert.AreEqual("tel", input.GetAttribute("inputmode"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderTheTabIndexOnEveryInput()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.TabIndex, "2");
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual("2", input.GetAttribute("tabindex"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldKeepTheInputsOutOfTheTabOrderOverTheTabIndex()
    {
        // An input that the SingleTabStop takes out of the tab order has no position left to be placed at,
        // so the TabIndex of the consumer only reaches the one input that is still reachable.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.TabIndex, "2");
            parameters.Add(p => p.SingleTabStop, true);
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.AreEqual("2", inputs[0].GetAttribute("tabindex"));
        Assert.AreEqual("-1", inputs[1].GetAttribute("tabindex"));
        Assert.AreEqual("-1", inputs[2].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitOtpInputShouldRespondToFocusEventsWithIndex()
    {
        int focusInIndex = -1;
        int focusOutIndex = -1;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnFocusIn, args => focusInIndex = args.Index);
            parameters.Add(p => p.OnFocusOut, args => focusOutIndex = args.Index);
        });

        var input = com.FindAll(".bit-otp-inp")[1];

        input.FocusIn();
        Assert.AreEqual(1, focusInIndex);

        com.FindAll(".bit-otp-inp")[1].FocusOut();
        Assert.AreEqual(1, focusOutIndex);
    }

    [TestMethod]
    public void BitOtpInputShouldToggleFocusedClassWithoutFocusCallbacks()
    {
        // The Focused class/style must be applied based purely on the input focus state,
        // independent of whether OnFocusIn/OnFocusOut delegates are attached.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles { Focused = "custom-focused" });
        });

        com.FindAll(".bit-otp-inp")[1].FocusIn();
        Assert.IsTrue(com.FindAll(".bit-otp-inp")[1].ClassList.Contains("custom-focused"));

        com.FindAll(".bit-otp-inp")[1].FocusOut();
        Assert.IsFalse(com.FindAll(".bit-otp-inp")[1].ClassList.Contains("custom-focused"));
    }

    [TestMethod]
    public void BitOtpInputShouldRespectDefaultValue()
    {
        var defaultValue = "1234";

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        Assert.AreEqual(defaultValue, com.Instance.Value);

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("1", inputs[0].GetAttribute("value"));
        Assert.AreEqual("2", inputs[1].GetAttribute("value"));
        Assert.AreEqual("3", inputs[2].GetAttribute("value"));
        Assert.AreEqual("4", inputs[3].GetAttribute("value"));
    }

    [TestMethod,
        DataRow(0),
        DataRow(-3)
    ]
    public void BitOtpInputShouldClampLengthToAtLeastOne(int length)
    {
        // A non-positive Length used to throw while building the input ids and the element references.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, length);
        });

        Assert.AreEqual(1, com.Find(".bit-otp-iwr").Children.Length);
    }

    [TestMethod]
    public void BitOtpInputShouldFollowTheLengthChanges()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "12");
        });

        com.Render(parameters => parameters.Add(p => p.Length, 6));

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual(6, inputs.Count);
        // The characters that were already typed stay in the inputs that survive the resize.
        Assert.AreEqual("1", inputs[0].GetAttribute("value"));
        Assert.AreEqual("2", inputs[1].GetAttribute("value"));

        com.Render(parameters => parameters.Add(p => p.Length, 2));

        Assert.AreEqual(2, com.FindAll(".bit-otp-inp").Count);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldRespectReadOnly(bool readOnly)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.ReadOnly, readOnly);
        });

        var bitOtpInput = com.Find(".bit-otp");
        var input = com.Find(".bit-otp-inp");

        Assert.AreEqual(readOnly, bitOtpInput.ClassList.Contains("bit-otp-rdl"));
        Assert.AreEqual(readOnly, input.HasAttribute("readonly"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotAcceptInputWhenReadOnly()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.ReadOnly, true);
        });

        await com.Find(".bit-otp-inp").InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.IsNull(com.Instance.Value);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldRespectRequired(bool required)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Required, required);
        });

        Assert.AreEqual(required, com.Find(".bit-otp").ClassList.Contains("bit-otp-req"));
        Assert.AreEqual(required, com.Find(".bit-otp-inp").HasAttribute("required"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderASingleHiddenFieldForTheName()
    {
        // The value of an OTP input is the whole code, so a form must receive it as one named field
        // instead of one entry per input.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Name, "otp");
            parameters.Add(p => p.DefaultValue, "1234");
        });

        var hiddenInputs = com.FindAll("input[type=hidden]");

        Assert.AreEqual(1, hiddenInputs.Count);
        Assert.AreEqual("otp", hiddenInputs[0].GetAttribute("name"));
        Assert.AreEqual("1234", hiddenInputs[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderTheInputHtmlAttributesOnEveryInput()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "data-test", "otp" } });
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual("otp", input.GetAttribute("data-test"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldSpreadAPlaceholderAsLongAsTheLength()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Placeholder, "abc");
        });

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("a", inputs[0].GetAttribute("placeholder"));
        Assert.AreEqual("b", inputs[1].GetAttribute("placeholder"));
        Assert.AreEqual("c", inputs[2].GetAttribute("placeholder"));
    }

    [TestMethod]
    public void BitOtpInputShouldRepeatAPlaceholderOfAnotherLength()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Placeholder, "-");
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual("-", input.GetAttribute("placeholder"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldRenderASeparatorBetweenTheInputs()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Separator, "-");
        });

        var separators = com.FindAll(".bit-otp-sep");

        Assert.AreEqual(3, separators.Count);
        Assert.AreEqual("-", separators[0].TextContent);
        Assert.AreEqual("true", separators[0].GetAttribute("aria-hidden"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderNoSeparatorByDefault()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        Assert.AreEqual(0, com.FindAll(".bit-otp-sep").Count);
    }

    [TestMethod,
        DataRow(BitVariant.Fill, "bit-otp-fil"),
        DataRow(BitVariant.Outline, "bit-otp-otl"),
        DataRow(BitVariant.Text, "bit-otp-txt"),
        DataRow(null, "bit-otp-otl")
    ]
    public void BitOtpInputShouldRespectVariant(BitVariant? variant, string variantClass)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Variant, variant);
        });

        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains(variantClass));
    }

    [TestMethod,
        DataRow(BitColor.Primary, "bit-otp-pri"),
        DataRow(BitColor.Success, "bit-otp-suc"),
        DataRow(BitColor.Error, "bit-otp-err")
    ]
    public void BitOtpInputShouldRespectAccent(BitColor? accent, string accentClass)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Accent, accent);
        });

        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains(accentClass));
    }

    [TestMethod,
        DataRow(BitSize.Small, "bit-otp-sm"),
        DataRow(BitSize.Medium, "bit-otp-md"),
        DataRow(BitSize.Large, "bit-otp-lg")
    ]
    public void BitOtpInputShouldRespectSize(BitSize? size, string sizeClass)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Size, size);
        });

        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains(sizeClass));
    }

    [TestMethod]
    public void BitOtpInputShouldPublishNoAccentOrSizeWhileTheyAreUnset()
    {
        var com = RenderComponent<BitOtpInput>();

        // An unset Accent or Size publishes nothing, so the public --bit-OtpInput-* variables restyle the default
        // while an explicit value - which does publish its class - wins over them.
        var root = com.Find(".bit-otp");
        var published = new[]
        {
            "bit-otp-pri", "bit-otp-sec", "bit-otp-ter", "bit-otp-inf", "bit-otp-suc", "bit-otp-wrn", "bit-otp-swr", "bit-otp-err",
            "bit-otp-pbg", "bit-otp-sbg", "bit-otp-tbg", "bit-otp-pfg", "bit-otp-sfg", "bit-otp-tfg", "bit-otp-pbr", "bit-otp-sbr", "bit-otp-tbr",
            "bit-otp-sm", "bit-otp-md", "bit-otp-lg",
        };

        foreach (var cssClass in published)
        {
            Assert.IsFalse(root.ClassList.Contains(cssClass), $"An unset parameter published {cssClass}.");
        }
    }

    [TestMethod]
    public void BitOtpInputShouldClearTheInputsWhenTheValueIsSetToNull()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Value, "1234");
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        Assert.AreEqual("1", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));

        com.Render(parameters => parameters.Add(p => p.Value, null));

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsTrue(string.IsNullOrEmpty(input.GetAttribute("value")));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldReportACutDownValueOnceWhenTheParentKeepsPassingIt()
    {
        const string cutDown = "12a456";
        var reports = new List<string?>();
        IRenderedComponent<BitOtpInput> com = default!;

        com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.Value, "123456");
            parameters.Add(p => p.ValueChanged, value =>
            {
                reports.Add(value);
                if (reports.Count < 10) com.Render(p => p.Add(c => c.Value, cutDown)); // As a parent that ignores the report does.
            });
        });

        com.Render(parameters => parameters.Add(p => p.Value, cutDown));

        CollectionAssert.AreEqual(new[] { "12456" }, reports);
        Assert.AreEqual("12456", string.Concat(com.FindAll(".bit-otp-inp").Select(input => input.GetAttribute("value"))));

        // The same value after another one is news again.
        com.Render(parameters => parameters.Add(p => p.Value, "123456"));
        com.Render(parameters => parameters.Add(p => p.Value, cutDown));

        CollectionAssert.AreEqual(new[] { "12456", "12456" }, reports);
    }

    [TestMethod]
    public async Task BitOtpInputClearShouldEmptyEveryInputAndTheValue()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance.Clear());

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsTrue(string.IsNullOrEmpty(input.GetAttribute("value")));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldExposeTheInputsAsAnAccessibleGroup()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Label, "OTP");
        });

        var wrapper = com.Find(".bit-otp-iwr");
        var label = com.Find(".bit-otp-lbl");

        Assert.AreEqual("group", wrapper.GetAttribute("role"));
        Assert.AreEqual(label.Id, wrapper.GetAttribute("aria-labelledby"));

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("1 of 3", inputs[0].GetAttribute("aria-label"));
        Assert.AreEqual("3 of 3", inputs[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitOtpInputShouldNameTheGroupWithTheAriaLabelWhenThereIsNoLabel()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.AriaLabel, "One time code");
        });

        var wrapper = com.Find(".bit-otp-iwr");

        Assert.AreEqual("One time code", wrapper.GetAttribute("aria-label"));
        Assert.IsFalse(wrapper.HasAttribute("aria-labelledby"));
    }

    [TestMethod]
    public void BitOtpInputShouldStyleTheLabelTemplateLikeTheLabel()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles { Label = "custom-label" });
            parameters.Add(p => p.LabelTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<span>OTP</span>")));
        });

        var label = com.Find("label");

        Assert.IsTrue(label.ClassList.Contains("bit-otp-lbl"));
        Assert.IsTrue(label.ClassList.Contains("custom-label"));
    }

    [TestMethod]
    public void BitOtpInputShouldMarkTheFilledInputs()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.DefaultValue, "12");
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles { Filled = "custom-filled" });
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.IsTrue(inputs[0].ClassList.Contains("bit-otp-fld"));
        Assert.IsTrue(inputs[0].ClassList.Contains("custom-filled"));
        Assert.IsTrue(inputs[1].ClassList.Contains("bit-otp-fld"));
        Assert.IsFalse(inputs[2].ClassList.Contains("bit-otp-fld"));
        Assert.IsFalse(inputs[2].ClassList.Contains("custom-filled"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldMoveTheValueToTheNextInputWhileTyping()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillOnlyOncePerCompletedValue()
    {
        var onFillCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.OnFill, _ => onFillCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        Assert.AreEqual(0, onFillCallCount);

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, onFillCallCount);

        // Retyping the same character over an already complete code must not raise the callback again,
        // otherwise the consumer would submit the very same code twice.
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, onFillCallCount);

        // A different complete code is a new fill though.
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "3" });
        Assert.AreEqual(2, onFillCallCount);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRejectNonDigitsWhenTypeIsNumber()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "a" });

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));
    }

    [TestMethod]
    public async Task BitOtpInputShouldAcceptANumericCodeLongerThanAnInt()
    {
        // The numeric check used to be an int.TryParse, which rejected any code with more digits than
        // int.MaxValue has.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 12);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("123456789012", 0));

        Assert.AreEqual("123456789012", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldDropTheNonDigitsOfAPastedNumericCode()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("123-456", 0));

        Assert.AreEqual("123456", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldPasteAShortCodeIntoTheInputThatReceivedIt()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 5);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 2));

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.IsTrue(string.IsNullOrEmpty(inputs[0].GetAttribute("value")));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[1].GetAttribute("value")));
        Assert.AreEqual("1", inputs[2].GetAttribute("value"));
        Assert.AreEqual("2", inputs[3].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldPasteAFullCodeFromTheFirstInput()
    {
        // A code that fills the whole component would lose its leading characters if it were inserted
        // where the paste happened, so it always starts at the first input.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("1234", 2));

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotAcceptAPastedValueWhenReadOnly()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.ReadOnly, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("1234", 0));

        Assert.IsNull(com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldShiftTheValuesOnBackspaceWhenAutoShiftIsEnabled()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.AutoShift, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        // The browser clears the input itself on Backspace, which is what the input event stands for
        // here; the component has to shift the remaining characters and commit the result.
        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "" });

        Assert.AreEqual("134", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldShiftTheValuesOnDeleteWhenAutoShiftIsEnabled()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.AutoShift, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.FindAll(".bit-otp-inp")[0].KeyDownAsync(new KeyboardEventArgs { Code = "Delete", Key = "Delete" });

        Assert.AreEqual("234", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheShiftedCodeWhenTheInputEventOfADeleteArrivesLate()
    {
        // The browser does not promise to raise the input event of a Delete within the millisecond that the
        // keydown handler waits, and the handler owning the clear had already written the shifted code by
        // then, so a late event used to take one of its characters back out.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.AutoShift, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        // The keydown is awaited to the end, so the shift is already applied when the input event of the
        // deleted selection reaches the component.
        await com.FindAll(".bit-otp-inp")[0].KeyDownAsync(new KeyboardEventArgs { Code = "Delete", Key = "Delete" });
        Assert.AreEqual("234", com.Instance.Value);

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "" });

        Assert.AreEqual("234", com.Instance.Value);
        Assert.AreEqual("2", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldRejectACharacterThatDoesNotMatchThePattern()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Pattern, "^[A-F0-9]$");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "z" });
        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "A" });
        Assert.AreEqual("A", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldDropThePastedCharactersThatDoNotMatchThePattern()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Pattern, "^[A-F0-9]$");
        });

        await com.InvokeAsync(() => com.Instance._SetValue("1z2y3x4w", 0));

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldIgnoreAPatternThatDoesNotCompile()
    {
        // An unusable expression must not turn the component into a field that accepts nothing.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Pattern, "[unclosed");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual("1", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldRespectTheInputAriaLabelFormat()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.InputAriaLabelFormat, "رقم {0} از {1}");
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.AreEqual("رقم 1 از 3", inputs[0].GetAttribute("aria-label"));
        Assert.AreEqual("رقم 3 از 3", inputs[2].GetAttribute("aria-label"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldDropTheWhitespaceOfAPastedCode()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
        });

        await com.InvokeAsync(() => com.Instance._SetValue(" 123\n456 ", 0));

        Assert.AreEqual("123456", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldDropTheInvisibleCharactersOfAPastedCode()
    {
        // A code copied out of a right-to-left message carries the bidi marks it is written with, and a few
        // clipboards prepend a byte order mark. They are invisible, so they used to fill the boxes with
        // characters the user could not see and hand the server a code it never issued.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
        });

        // A byte order mark, the left-to-right and the right-to-left marks, a zero width space, a zero
        // width joiner and the Arabic letter mark, spread through a plain six digit code.
        var code = "\uFEFF\u200E1\u200F2\u200B3\u200D4\u061C56";

        await com.InvokeAsync(() => com.Instance._SetValue(code, 0));

        Assert.AreEqual("123456", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRejectAnInvisibleCharacterThatArrivesOnItsOwn()
    {
        // Neither an input type nor a pattern is consulted about a character a code is never made of, so
        // it is refused whichever way it reaches the component.
        (string Value, int Index)? invalidArgs = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnInvalid, args => invalidArgs = args);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "\u200E" });

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));
        Assert.IsNotNull(invalidArgs);
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheFocusedInputOnBackspaceWhenItHoldsACharacter()
    {
        // Backspace used to move the focus back even when it had a character to delete right where it
        // was, which sent the character the user retyped into the input before it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.FindAll(".bit-otp-inp")[3].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });

        // The browser clears the input itself, which is what the input event stands for here. Only that
        // one input is cleared, the character before it is untouched.
        await com.FindAll(".bit-otp-inp")[3].InputAsync(new ChangeEventArgs { Value = "" });

        Assert.AreEqual("123", com.Instance.Value);

        // And retyping lands back in the very same input.
        await com.FindAll(".bit-otp-inp")[3].InputAsync(new ChangeEventArgs { Value = "9" });

        Assert.AreEqual("1239", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldDeleteThePreviousCharacterOnBackspaceInAnEmptyInput()
    {
        // An empty input gives Backspace nothing to delete, so it deletes the character before it, the
        // way the same key behaves in a single input holding the whole code.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "12");
        });

        await com.FindAll(".bit-otp-inp")[2].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });

        Assert.AreEqual("1", com.Instance.Value);
        Assert.IsTrue(string.IsNullOrEmpty(com.FindAll(".bit-otp-inp")[1].GetAttribute("value")));
    }

    [TestMethod]
    public async Task BitOtpInputShouldDoNothingOnBackspaceInTheFirstEmptyInput()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        await com.FindAll(".bit-otp-inp")[0].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotDeleteThePreviousCharacterOnBackspaceWhenReadOnly()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, "12");
        });

        await com.FindAll(".bit-otp-inp")[2].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldRenderTheMaskInsteadOfTheCharacters()
    {
        // The mask only changes what the inputs show: the value stays the code that was typed.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Mask, "•");
            parameters.Add(p => p.DefaultValue, "12");
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.AreEqual("•", inputs[0].GetAttribute("value"));
        Assert.AreEqual("•", inputs[1].GetAttribute("value"));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[2].GetAttribute("value")));
        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRecordTheTypedCharacterBehindTheMask()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Mask, "•");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "5" });

        Assert.AreEqual("5", com.Instance.Value);
        Assert.AreEqual("•", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotMistakeTheMaskForAPastedChunk()
    {
        // Typing with the caret behind the masking character sends both of them in the input event; the
        // masking character has to be subtracted instead of being treated as a pasted code. A box selects its
        // character as it takes the focus, so a caret behind it is the one of a key typed before the focus
        // moved on, and what was typed lands in the next box.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Mask, "•");
            parameters.Add(p => p.DefaultValue, "1");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "•2" });

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputBoxesShouldBeBoundToTheBrowsersText()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        com.AssertBoundToTheBrowsersText(Renderer, "bit-otp-inp");
    }

    [TestMethod]
    public async Task BitOtpInputShouldMoveTheKeysTypedBeforeTheFocusMovedOnToTheNextInputs()
    {
        // On Blazor Server the focus a key moves on gets to the next input a round trip later, and the keys typed in
        // the meantime land in the input that already holds a character, behind it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "12" });

        Assert.AreEqual("12", com.Instance.Value);
        Assert.AreEqual("1", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
        Assert.AreEqual("2", com.FindAll(".bit-otp-inp")[1].GetAttribute("value"));
        Assert.AreEqual(com.Instance.InputElements[2].Id, FocusedInputs()[^1].Id);

        // A third key typed before the focus got anywhere: the input holds the two keys behind its character.
        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "123" });

        Assert.AreEqual("123", com.Instance.Value);
        Assert.AreEqual("1", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
        Assert.AreEqual("3", com.FindAll(".bit-otp-inp")[2].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldReportARefusedKeyTypedAheadWithTheInputThatReceivedIt()
    {
        (string Value, int Index)? invalid = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Pattern, "^[0-9]$");
            parameters.Add(p => p.OnInvalid, a => invalid = a);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1x" });

        Assert.AreEqual(("x", 0), invalid);
        Assert.AreEqual("1", com.Instance.Value);
        Assert.AreEqual("1", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod,
        DataRow("1|x|2|3|4|45", "12345", null),
        DataRow("1|x|y|2|3|34|345", "12345", null),
        DataRow("1|x|2", "12765", "98765"),
        DataRow("1|x|2|y|3", "123", null)
    ]
    public async Task BitOtpInputShouldPutTheKeysTypedBeforeARefusalIsAnsweredWhereTheyBelong(string texts, string expected, string? defaultValue)
    {
        // The script has moved the focus on past the refused key, and says of every answer that later keys overtook it.
        Context.JSInterop.Setup<bool?>("BitBlazorUI.OtpInput.focusAfterInput", _ => true).SetResult(true);

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 5);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        var index = 0;
        foreach (var text in texts.Split('|'))
        {
            await com.FindAll(".bit-otp-inp")[Math.Min(index++, 4)].InputAsync(new ChangeEventArgs { Value = text });
        }

        Assert.AreEqual(expected, com.Instance.Value);
        CollectionAssert.AreEqual(expected.PadRight(5).Select(c => c.ToString().Trim()).ToArray(),
                                  com.FindAll(".bit-otp-inp").Select(i => i.GetAttribute("value") ?? "").ToArray());
    }

    [TestMethod]
    public async Task BitOtpInputShouldLeaveAKeyTypedAfterARefusalIsAnsweredInItsOwnInput()
    {
        Context.JSInterop.Setup<bool?>("BitBlazorUI.OtpInput.focusAfterInput", _ => true).SetResult(false);

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 5);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.DefaultValue, "98765");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "x" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual("91765", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldPutAKeyTypedAfterAFailedAnswerToARefusalWhereItBelongs()
    {
        // The focus stays where the script had moved it on to: nothing has put it back for the refused key.
        Context.JSInterop.Setup<bool?>("BitBlazorUI.OtpInput.focusAfterInput", _ => true).SetException(new JSException("failed"));

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 5);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.DefaultValue, "98765");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "x" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual("18765", com.Instance.Value);
    }

    [TestMethod,
        DataRow(false, "98765", "91765"),
        DataRow(true, "98765", "91765"),
        DataRow(false, null, "1"),
        DataRow(true, null, "1")
    ]
    public async Task BitOtpInputShouldLeaveAKeyTypedAfterAClickInTheClickedInput(bool sequential, string? defaultValue, string expected)
    {
        Context.JSInterop.Setup<bool?>("BitBlazorUI.OtpInput.focusAfterInput", _ => true).SetResult(true);

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 5);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.Sequential, sequential);
            parameters.Add(p => p.DefaultValue, defaultValue);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "x" });
        await com.InvokeAsync(() => com.Instance._ClickInput(1, 1));
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual(expected, com.Instance.Value);

        // A Sequential code still being filled is typed from its first empty input on, whichever one is clicked.
        var index = defaultValue is null && sequential ? 0 : 1;
        Assert.AreEqual("1", com.FindAll(".bit-otp-inp")[index].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheCharacterWhenAnInputEventChangesNothing()
    {
        // An input event that reports exactly what the input was already showing (a step of an IME, or a
        // keystroke the browser took back on its own) leaves nothing to write, and writing the nothing it
        // left used to delete the character that the input still shows.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Mask, "••");
            parameters.Add(p => p.DefaultValue, "1");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "••" });

        Assert.AreEqual("1", com.Instance.Value);
        Assert.AreEqual("••", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotWriteASingleCharacterMaskIntoTheCode()
    {
        // The very same event as above with a Mask of one character, which is what a mask usually is: the
        // masking glyph is the whole value the input reports, so the single character shortcut of the diff
        // used to take it for a typed character and write it into the code.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Mask, "●");
            parameters.Add(p => p.DefaultValue, "1");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "●" });

        Assert.AreEqual("1", com.Instance.Value);
        Assert.AreEqual("●", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldStillReplaceACharacterTypedOverAMaskedInput()
    {
        // The guard above must not swallow the keystroke that replaces a masked character: focusing an input
        // selects what it holds, so what the browser reports is the new character on its own.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Mask, "●");
            parameters.Add(p => p.DefaultValue, "12");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "9" });

        Assert.AreEqual("92", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldTakeACharacterTypedOverTheSameCharacter()
    {
        // Focusing an input selects the character it holds, so typing that very same character over it is
        // reported as a value equal to the one the input was already showing. With no Mask set that is a
        // keystroke like any other: it has to be written and the focus has to move on. The guard answering
        // an unchanged masked value must not reach it, or a code re-typed over a code that starts with the
        // same digit would lose that digit and shift the rest of itself one input to the left.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.DefaultValue, "19");
        });

        var focusCount = FocusedInputs().Length;

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual("19", com.Instance.Value);
        Assert.AreEqual(focusCount + 1, FocusedInputs().Length);
    }

    [TestMethod]
    public async Task BitOtpInputShouldWalkThroughACodeTypedOverTheSameCode()
    {
        // The whole of what a swallowed keystroke costs: the focus is what carries the next character to the
        // next input, so a code typed over the very same code has to advance once per input but the last -
        // otherwise the character after the swallowed one lands in the input that kept the focus, and the
        // rest of the code shifts one input to the left.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        var focusCount = FocusedInputs().Length;

        var code = "1234";
        for (var index = 0; index < code.Length; index++)
        {
            await com.FindAll(".bit-otp-inp")[index].InputAsync(new ChangeEventArgs { Value = code[index].ToString() });
        }

        Assert.AreEqual("1234", com.Instance.Value);
        Assert.AreEqual(focusCount + 3, FocusedInputs().Length);
    }

    [TestMethod]
    public void BitOtpInputShouldGroupTheSeparatorsBySeparatorInterval()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Separator, "-");
            parameters.Add(p => p.SeparatorInterval, 3);
        });

        var wrapper = com.Find(".bit-otp-iwr");

        Assert.AreEqual(1, com.FindAll(".bit-otp-sep").Count);
        Assert.AreEqual(7, wrapper.Children.Length);
        // The single separator sits right after the third input, which is what makes the code read 123-456.
        Assert.IsTrue(wrapper.Children[3].ClassList.Contains("bit-otp-sep"));
    }

    [TestMethod,
        DataRow(0),
        DataRow(-2)
    ]
    public void BitOtpInputShouldTreatANonPositiveSeparatorIntervalAsOne(int separatorInterval)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Separator, "-");
            parameters.Add(p => p.SeparatorInterval, separatorInterval);
        });

        Assert.AreEqual(3, com.FindAll(".bit-otp-sep").Count);
    }

    [TestMethod,
        DataRow(true, "off"),
        DataRow(false, "one-time-code")
    ]
    public void BitOtpInputShouldRespectNoSmsAutoFill(bool noSmsAutoFill, string autoComplete)
    {
        // Turning the SMS auto fill off has to turn the one-time-code autofill of the browser off too,
        // otherwise the code would still be filled in by the platform on its own.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.NoSmsAutoFill, noSmsAutoFill);
        });

        Assert.AreEqual(autoComplete, com.Find(".bit-otp-inp").GetAttribute("autocomplete"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldUppercaseTheTypedCharacters()
    {
        // The conversion happens before the pattern is applied, so a pattern restricted to upper case
        // letters accepts a lower case keystroke instead of rejecting it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Uppercase, true);
            parameters.Add(p => p.Pattern, "^[A-Z]$");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "a" });

        Assert.AreEqual("A", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldUppercaseAPastedCode()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Uppercase, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("ab3d", 0));

        Assert.AreEqual("AB3D", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheCaseOfTheTypedCharactersByDefault()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "a" });

        Assert.AreEqual("a", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldTruncateAValueLongerThanTheLength()
    {
        // Reporting a value that the inputs are not showing would leave the two out of sync for good.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "123456");
        });

        Assert.AreEqual("1234", com.Instance.Value);

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual(4, inputs.Count);
        Assert.AreEqual("4", inputs[3].GetAttribute("value"));
    }

    [TestMethod]
    public void BitOtpInputShouldTruncateTheValueWhenTheLengthShrinksBelowIt()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        com.Render(parameters => parameters.Add(p => p.Length, 2));

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldBlurTheInputsOnFillWhenBlurOnFillIsEnabled()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.BlurOnFill, true);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.blur"].Count);

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.blur"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotBlurTheInputsOnFillByDefault()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 1);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.blur"].Count);
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(false, true)
    ]
    public void BitOtpInputShouldNotAskForTheSmsCodeWhenReadOnly(bool readOnly, bool smsAutoFill)
    {
        // A read-only component is showing a code rather than waiting for one, so the WebOTP request of
        // the browser has no reason to be made for it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.ReadOnly, readOnly);
        });

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"];

        Assert.AreEqual(1, invocations.Count);
        Assert.AreEqual(smsAutoFill, invocations[0].Arguments[3]);
    }

    [TestMethod,
        DataRow(BitInputMode.Numeric, "numeric"),
        DataRow(BitInputMode.Tel, "tel"),
        DataRow(BitInputMode.Text, "text")
    ]
    public void BitOtpInputShouldRespectTheInputMode(BitInputMode inputMode, string expected)
    {
        // The inputmode is what decides the virtual keyboard of a phone, and it is asked for on its own so
        // that a keyboard the Type does not imply (the telephone keypad for a code of digits) can be used.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, BitInputType.Text);
            parameters.Add(p => p.InputMode, inputMode);
        });

        Assert.AreEqual(expected, com.Find(".bit-otp-inp").GetAttribute("inputmode"));
    }

    [TestMethod]
    public void BitOtpInputShouldFallBackToTheInputModeOfTheType()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        Assert.AreEqual("numeric", com.Find(".bit-otp-inp").GetAttribute("inputmode"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderTheSeparatorTemplateInsteadOfTheSeparator()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Separator, "-");
            parameters.Add(p => p.SeparatorInterval, 2);
            parameters.Add(p => p.SeparatorTemplate, (RenderFragment<int>)(index => builder => builder.AddMarkupContent(0, $"<i>{index}</i>")));
        });

        var separators = com.FindAll(".bit-otp-sep");

        Assert.AreEqual(1, separators.Count);
        // The context of the template is the index of the input the separator is rendered before.
        Assert.AreEqual("<i>2</i>", separators[0].InnerHtml);
    }

    [TestMethod]
    public void BitOtpInputShouldRenderTheSeparatorTemplateWithoutASeparatorText()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.SeparatorTemplate, (RenderFragment<int>)(_ => builder => builder.AddMarkupContent(0, "<i>x</i>")));
        });

        Assert.AreEqual(2, com.FindAll(".bit-otp-sep").Count);
    }

    [TestMethod]
    public void BitOtpInputShouldKeepEveryInputInTheTabOrderByDefault()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsFalse(input.HasAttribute("tabindex"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldBecomeASingleTabStop()
    {
        // Only the input holding the first character of the code stays reachable with the Tab key, so a
        // keyboard user tabs past the whole code in one press instead of one per character.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.SingleTabStop, true);
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.IsFalse(inputs[0].HasAttribute("tabindex"));
        Assert.AreEqual("-1", inputs[1].GetAttribute("tabindex"));
        Assert.AreEqual("-1", inputs[2].GetAttribute("tabindex"));
    }

    [TestMethod]
    public void BitOtpInputShouldUppercaseTheValueThatIsAssignedToIt()
    {
        // Showing the upper case form of a code while reporting the value that was assigned would leave
        // the inputs and the value out of sync for good.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Uppercase, true);
            parameters.Add(p => p.DefaultValue, "ab1c");
        });

        Assert.AreEqual("AB1C", com.Instance.Value);
        Assert.AreEqual("A", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitOtpInputShouldDropTheCharactersOfAnAssignedValueThatThePatternRejects()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Pattern, "^[0-9]$");
            parameters.Add(p => p.DefaultValue, "1z2y");
        });

        Assert.AreEqual("12", com.Instance.Value);

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("1", inputs[0].GetAttribute("value"));
        Assert.AreEqual("2", inputs[1].GetAttribute("value"));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[2].GetAttribute("value")));
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainAfterTheLengthHasChanged()
    {
        // A code of another length is another code, so the completed one that the callback was raised for
        // last must not keep it from firing for the code that fills the resized component.
        var onFillCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnFill, _ => onFillCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        await com.FindAll(".bit-otp-inp")[2].InputAsync(new ChangeEventArgs { Value = "3" });
        Assert.AreEqual(1, onFillCallCount);

        com.Render(parameters => parameters.Add(p => p.Length, 2));
        com.Render(parameters => parameters.Add(p => p.Length, 3));

        await com.FindAll(".bit-otp-inp")[2].InputAsync(new ChangeEventArgs { Value = "3" });

        Assert.AreEqual("123", com.Instance.Value);
        Assert.AreEqual(2, onFillCallCount);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainForTheSameCodeAfterTheValueIsCleared()
    {
        // The consumer clearing the bound value (a PIN entered twice to confirm it, a code retried after a
        // rejection) asks for the code anew, so typing the very same code again is a new fill.
        string? value = null;
        var filledValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, v => filledValues.Add(v));
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        CollectionAssert.AreEqual(new[] { "12" }, filledValues);

        com.Render(parameters => parameters.Add(p => p.Value, null));

        // Typed a character at a time, the code goes through an incomplete value on its way, which reopens
        // the guard on its own. A code that arrives whole (an SMS or a browser auto fill, a paste) does not,
        // so it is the clearing that has to.
        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "12" });

        Assert.AreEqual("12", value);
        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);

        com.Render(parameters => parameters.Add(p => p.Value, null));

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));

        CollectionAssert.AreEqual(new[] { "12", "12", "12" }, filledValues);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotCallOnFillAgainWhenARestrictionChangeKeepsTheCompletedCode()
    {
        // A change of the restrictions re-applies the code to the inputs, and one that leaves the completed
        // code as it was is no clearing, so it must not reopen the guard that keeps the very same code from
        // being submitted twice.
        string? value = null;
        var onFillCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, _ => onFillCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, onFillCallCount);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Uppercase, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));

        Assert.AreEqual("12", value);
        Assert.AreEqual(1, onFillCallCount);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotCallOnFillAgainWhenTheBoundValueLagsBehindTheCompletedCode()
    {
        // A parent re-rendered in the middle of an async ValueChanged hands the component the value it had
        // before the code was completed, and then the completed code again. The inputs end up showing the
        // code that was already reported, so the very same code arriving again must not be submitted twice.
        string? value = null;
        var onFillCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, _ => onFillCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, onFillCallCount);

        com.Render(parameters => parameters.Add(p => p.Value, "1"));
        com.Render(parameters => parameters.Add(p => p.Value, "12"));

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });

        Assert.AreEqual(1, onFillCallCount);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainForTheSameCodeAfterTheValueIsCutShort()
    {
        // A partial code put into the inputs by the consumer (a roll back to what was typed so far) takes
        // the completed code out of them just like a clearing does.
        string? value = null;
        var filledValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, v => filledValues.Add(v));
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        CollectionAssert.AreEqual(new[] { "12" }, filledValues);

        com.Render(parameters => parameters.Add(p => p.Value, "1"));

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));

        Assert.AreEqual("12", value);
        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainForTheSameCodeAfterItWasReplacedByAnotherCompleteCode()
    {
        // Another complete code put into the inputs by the consumer (a prefilled or suggested code) takes
        // the one that was reported out of them, so entering that one again whole is a new fill.
        string? value = null;
        var filledValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, v => filledValues.Add(v));
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        CollectionAssert.AreEqual(new[] { "12" }, filledValues);

        com.Render(parameters => parameters.Add(p => p.Value, "34"));

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));

        Assert.AreEqual("12", value);
        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainForTheSameCodeAfterARestrictionChangeDroppedPartOfIt()
    {
        // A narrowed Pattern that drops characters of the completed code takes it out of the inputs, so the
        // very same code arriving whole once the Pattern allows it again is a new fill.
        string? value = null;
        var filledValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, v => filledValues.Add(v));
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        CollectionAssert.AreEqual(new[] { "12" }, filledValues);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Pattern, "^[1]$");
        });
        Assert.AreEqual("1", value);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Pattern, (string?)null);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));

        Assert.AreEqual("12", value);
        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainForTheSameCodeAfterItWasRejected()
    {
        // A rejection that leaves the code in the inputs for the user to retry must not swallow the retry.
        string? value = null;
        var filledValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, v => filledValues.Add(v));
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        CollectionAssert.AreEqual(new[] { "12" }, filledValues);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Invalid, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);

        // A second keystroke over the code that was just retried is guarded again.
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);
    }

    [TestMethod]
    public async Task BitOtpInputShouldCallOnFillAgainForTheSameCodeAfterTheLoadingIsTurnedOff()
    {
        // The busy state turned off is the answer to the submitted code (a network error, say), and the code
        // left in the inputs is the one to retry.
        string? value = null;
        var filledValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
            parameters.Add(p => p.OnFill, v => filledValues.Add(v));
        });

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));
        CollectionAssert.AreEqual(new[] { "12" }, filledValues);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Value, value);
            parameters.Add(p => p.Loading, true);
        });

        com.Render(parameters => parameters.Add(p => p.Loading, false));

        await com.InvokeAsync(() => com.Instance._SetValue("12", 0));

        CollectionAssert.AreEqual(new[] { "12", "12" }, filledValues);
    }

    [TestMethod]
    public async Task BitOtpInputClearShouldDoNothingWhenReadOnly()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance.Clear());

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldBindTheLabelToTheFirstInput()
    {
        // Clicking the label has to move the focus into the code, which is what the for attribute does.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Label, "OTP");
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.AreEqual(inputs[0].Id, com.Find(".bit-otp-lbl").GetAttribute("for"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheFirstCharactersOfAPastedCodeThatIsTooLong()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("123456", 0));

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldIgnoreAPastedValueThatIsEntirelyRejected()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.DefaultValue, "12");
        });

        await com.InvokeAsync(() => com.Instance._SetValue("   abc   ", 0));

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldForwardTheIndexOfTheInputThatRaisedTheKeyDown()
    {
        var keyDownIndex = -1;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnKeyDown, args => keyDownIndex = args.Index);
        });

        await com.FindAll(".bit-otp-inp")[2].KeyDownAsync(new KeyboardEventArgs { Code = "ArrowLeft", Key = "ArrowLeft" });

        Assert.AreEqual(2, keyDownIndex);
    }

    // The horizontal arrows walk the row the way it is laid out: a Dir that names no direction leaves that to the page
    // (unset) or to the content (Auto), which is read off the input for those keys alone.
    [TestMethod,
        DataRow(null, true, 2),
        DataRow(BitDir.Auto, true, 2),
        DataRow(BitDir.Rtl, false, 2),
        DataRow(BitDir.Ltr, false, 0)
    ]
    public async Task BitOtpInputArrowLeftShouldFollowTheDirectionTheRowIsLaidOutIn(BitDir? dir, bool asked, int expected)
    {
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true).SetResult(true);
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Dir, dir);
            parameters.Add(p => p.Length, 3);
        });

        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = "ArrowLeft", Key = "ArrowLeft" });

        Assert.AreEqual(asked, Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.isRtl"));
        var focused = FocusedInputs()[^1];
        Assert.AreEqual(com.Instance.InputElements[expected].Id, focused.Id);
    }

    [TestMethod]
    public async Task BitOtpInputShouldLetALaterInputEventOfTheSameInputDecide()
    {
        // An input event is decided as it arrives, before anything is awaited, so a later event of the same input
        // never overtakes an earlier one: the earlier one refuses its character and reports it, and the character
        // of the later one is what the input keeps, rather than the value the earlier one saw before it.
        var invalids = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Pattern, "^[A-Z]$");
            parameters.Add(p => p.OnInvalid, args => invalids.Add(args.Value));
        });

        // Both events are raised in one turn of the renderer's dispatcher, which is where the wait of each resumes: the
        // first one cannot resume before the second one is raised, however long the render between the two takes on a
        // slow machine. Raised one after the other from the test, the first one's wait could run out in between.
        Task rejected = Task.CompletedTask;
        Task accepted = Task.CompletedTask;
        await com.InvokeAsync(() =>
        {
            rejected = com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "a" });
            accepted = com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "A" });
        });

        await Task.WhenAll(rejected, accepted);

        Assert.AreEqual("A", com.Instance.Value);
        Assert.AreEqual("A", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
        CollectionAssert.AreEqual(new[] { "a" }, invalids);
    }

    [TestMethod]
    public async Task BitOtpInputArrowOvertakenByATabShouldMoveNoFocusButStillBeReported()
    {
        // The browser refuses the direction of an arrow whose focus a Tab took elsewhere while it was being asked for
        // (BitComponentBase.IsRtlArrowAsync): the input does not pull the focus back, and the consumer still hears of
        // the keystroke.
        Context.JSInterop.Setup<bool>("BitBlazorUI.Utils.isRtl", _ => true)
                         .SetException(new JSException("Error: BitBlazorUI: the arrow key was overtaken"));

        var keys = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnKeyDown, args => keys.Add(args.Event.Key));
        });

        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = "ArrowLeft", Key = "ArrowLeft" });

        Assert.IsTrue(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.isRtl"));
        Assert.AreEqual(0, FocusedInputs().Length);
        CollectionAssert.AreEqual(new[] { "ArrowLeft" }, keys);
    }

    [TestMethod]
    public async Task BitOtpInputShouldClearASingleInputOnDeleteWithoutAutoShift()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = "Delete", Key = "Delete" });

        Assert.AreEqual("134", com.Instance.Value);
        Assert.AreEqual("3", com.FindAll(".bit-otp-inp")[2].GetAttribute("value"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldRespectInvalid(bool invalid)
    {
        // A code that the server has rejected is only known to be wrong once it has been submitted, so
        // there is nothing for a validator to see and the error state has to be set from the outside.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Invalid, invalid);
        });

        Assert.AreEqual(invalid, com.Find(".bit-otp").ClassList.Contains("bit-inv"));

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual(invalid ? "true" : null, input.GetAttribute("aria-invalid"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldFollowTheInvalidChanges()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Invalid, true);
        });

        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains("bit-inv"));

        com.Render(parameters => parameters.Add(p => p.Invalid, false));

        Assert.IsFalse(com.Find(".bit-otp").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void BitOtpInputShouldKeepTheAriaInvalidOfTheInputHtmlAttributes()
    {
        // The aria-invalid of a failing validation travels in the InputHtmlAttributes, which are splatted
        // before the attribute of the Invalid parameter is rendered, so it must not be dropped by it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-invalid", "true" } });
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        }
    }

    [TestMethod]
    public async Task BitOtpInputShouldRaiseOnInvalidForARejectedCharacter()
    {
        (string Value, int Index)? invalidArgs = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.OnInvalid, args => invalidArgs = args);
        });

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "a" });

        Assert.IsNotNull(invalidArgs);
        Assert.AreEqual("a", invalidArgs.Value.Value);
        Assert.AreEqual(1, invalidArgs.Value.Index);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotRaiseOnInvalidForAnAcceptedCharacter()
    {
        var invalidCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.OnInvalid, _ => invalidCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual(0, invalidCallCount);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRaiseOnInvalidForAPastedCodeThatIsRejectedInFull()
    {
        (string Value, int Index)? invalidArgs = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.OnInvalid, args => invalidArgs = args);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("abcd", 2));

        Assert.IsNotNull(invalidArgs);
        Assert.AreEqual("abcd", invalidArgs.Value.Value);
        Assert.AreEqual(2, invalidArgs.Value.Index);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotRaiseOnInvalidWhenAPasteOnlyLosesSomeCharacters()
    {
        // A code copied with the dashes in it still fills the inputs, so it is not a rejection.
        var invalidCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.OnInvalid, _ => invalidCallCount++);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("123-456", 0));

        Assert.AreEqual("123456", com.Instance.Value);
        Assert.AreEqual(0, invalidCallCount);
    }

    [TestMethod]
    public void BitOtpInputShouldApplyAnUppercaseThatIsTurnedOnAtRuntime()
    {
        // Narrowing the set of characters the code may hold has to reach the characters that are already
        // in the inputs, otherwise the component would keep showing a code it would now reject.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "ab1c");
        });

        Assert.AreEqual("ab1c", com.Instance.Value);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Uppercase, true);
        });

        Assert.AreEqual("AB1C", com.Instance.Value);
        Assert.AreEqual("A", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public void BitOtpInputShouldApplyAPatternThatChangesAtRuntime()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1a2b");
        });

        Assert.AreEqual("1a2b", com.Instance.Value);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Pattern, "^[0-9]$");
        });

        Assert.AreEqual("12", com.Instance.Value);

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("1", inputs[0].GetAttribute("value"));
        Assert.AreEqual("2", inputs[1].GetAttribute("value"));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[2].GetAttribute("value")));
    }

    [TestMethod]
    public void BitOtpInputShouldApplyATypeThatChangesAtRuntime()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1a2b");
        });

        com.Render(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldForwardAKeyDownItCannotNavigateWith()
    {
        // A keystroke that identifies itself with neither a key nor a code is nothing the navigation can
        // act on, but it is still a keystroke the consumer asked to be told about.
        var keyDownCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.OnKeyDown, _ => keyDownCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[0].KeyDownAsync(new KeyboardEventArgs());

        Assert.AreEqual(1, keyDownCallCount);
    }

    [TestMethod]
    public void BitOtpInputShouldDisableTheHiddenFieldAlongWithTheComponent()
    {
        // A disabled component contributes nothing to the form it sits in.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Name, "otp");
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.DefaultValue, "12");
        });

        Assert.IsTrue(com.Find("input[type=hidden]").HasAttribute("disabled"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderNoHiddenFieldWithoutAName()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        Assert.AreEqual(0, com.FindAll("input[type=hidden]").Count);
    }

    [TestMethod]
    public async Task BitOtpInputClearShouldDoNothingWhenDisabled()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance.Clear());

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldReportTheValueOnEveryKeystrokeThroughOnChange()
    {
        var onChangeValues = new List<string?>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnChange, v => onChangeValues.Add(v));
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });

        CollectionAssert.AreEqual(new[] { "1", "12" }, onChangeValues);
    }

    [TestMethod,
        DataRow("۱۲۳۴۵۶"), // Persian
        DataRow("١٢٣٤٥٦"), // Arabic-Indic
        DataRow("１２３４５６") // full width
    ]
    public async Task BitOtpInputShouldNormalizeThePastedDigitsOfTheOtherNumberingSystems(string code)
    {
        // A code that arrives in a message written in the language of the user has to reach the server in
        // the ASCII form that it expects.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.NormalizeDigits, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue(code, 0));

        Assert.AreEqual("123456", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNormalizeATypedDigitOfAnotherNumberingSystem()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.NormalizeDigits, true);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "۵" });

        Assert.AreEqual("5", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRejectTheDigitsOfTheOtherNumberingSystemsByDefault()
    {
        // The conversion is opt-in, so a component that did not ask for it keeps rejecting them the way
        // it rejects any other character that is not an ASCII digit.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Type, BitInputType.Number);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "۵" });

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheNonDigitsWhileNormalizingTheDigits()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.NormalizeDigits, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("a۲b۴", 0));

        Assert.AreEqual("a2b4", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotCallOnFillWhileReadOnly()
    {
        // A read-only component is showing a code rather than waiting for one, so an input event that
        // reaches it must not submit the code it is merely showing.
        var onFillCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, "12");
            parameters.Add(p => p.OnFill, _ => onFillCallCount++);
        });

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "9" });

        Assert.AreEqual("12", com.Instance.Value);
        Assert.AreEqual(0, onFillCallCount);
    }

    [TestMethod]
    public async Task BitOtpInputShouldStillForwardOnInputWhileReadOnly()
    {
        var inputIndex = -1;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.OnInput, args => inputIndex = args.Index);
        });

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "9" });

        Assert.AreEqual(1, inputIndex);
    }

    [TestMethod]
    public void BitOtpInputShouldNotAskForTheSmsCodeWhenDisabled()
    {
        // A component that is turned off while the request of the browser is pending has to drop it
        // rather than leaving its permission prompt up over a component that would refuse the code.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"];

        Assert.AreEqual(1, invocations.Count);
        Assert.AreEqual(true, invocations[0].Arguments[3]);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.AreEqual(2, invocations.Count);
        Assert.AreEqual(false, invocations[1].Arguments[3]);
    }

    [TestMethod]
    public void BitOtpInputShouldDescribeTheGroupWithTheDescription()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Label, "OTP");
            parameters.Add(p => p.Description, "We sent a code to your phone.");
        });

        var wrapper = com.Find(".bit-otp-iwr");
        var description = com.Find(".bit-otp-dsc");

        Assert.AreEqual("We sent a code to your phone.", description.TextContent);
        Assert.AreEqual(description.Id, wrapper.GetAttribute("aria-describedby"));

        // The hint belongs to the code as a whole, so repeating it on every single input would make a
        // screen reader read it again at every character.
        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsFalse(input.HasAttribute("aria-describedby"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldRenderNoDescriptionByDefault()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        Assert.AreEqual(0, com.FindAll(".bit-otp-dsc").Count);
        Assert.IsFalse(com.Find(".bit-otp-iwr").HasAttribute("aria-describedby"));
    }

    [TestMethod]
    public void BitOtpInputShouldPreferTheDescriptionTemplateOverTheDescription()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Description, "plain");
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles { Description = "custom-description" });
            parameters.Add(p => p.DescriptionTemplate, (RenderFragment)(builder => builder.AddMarkupContent(0, "<b>templated</b>")));
        });

        var description = com.Find(".bit-otp-dsc");

        Assert.AreEqual("<b>templated</b>", description.InnerHtml);
        Assert.IsTrue(description.ClassList.Contains("custom-description"));
        Assert.AreEqual(description.Id, com.Find(".bit-otp-iwr").GetAttribute("aria-describedby"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldLowercaseTheTypedCharacters()
    {
        // The conversion happens before the pattern is applied, so a pattern restricted to lower case
        // letters accepts an upper case keystroke instead of rejecting it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Lowercase, true);
            parameters.Add(p => p.Pattern, "^[a-z]$");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "A" });

        Assert.AreEqual("a", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldLowercaseAPastedCode()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Lowercase, true);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("AB3D", 0));

        Assert.AreEqual("ab3d", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldPreferTheUppercaseWhenBothCasesAreAskedFor()
    {
        // Asking for both at once is a contradiction rather than an order to apply, so one of them is
        // picked instead of the two undoing each other.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Uppercase, true);
            parameters.Add(p => p.Lowercase, true);
            parameters.Add(p => p.DefaultValue, "aBcD");
        });

        Assert.AreEqual("ABCD", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldApplyALowercaseThatIsTurnedOnAtRuntime()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "AB1C");
        });

        com.Render(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Lowercase, true);
        });

        Assert.AreEqual("ab1c", com.Instance.Value);
        Assert.AreEqual("a", com.FindAll(".bit-otp-inp")[0].GetAttribute("value"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldPullTheFocusBackToTheFirstEmptyInputWhenSequential()
    {
        // A character typed into the middle of an empty row would be reported as if it were the first one
        // of the code, since an empty input contributes nothing to the joined value.
        var focusInIndexes = new List<int>();

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Sequential, true);
            parameters.Add(p => p.DefaultValue, "1");
            parameters.Add(p => p.OnFocusIn, args => focusInIndexes.Add(args.Index));
        });

        await com.FindAll(".bit-otp-inp")[3].FocusInAsync(new FocusEventArgs());

        // The consumer is told about the input the user actually reached, and the focus is then corrected
        // onto the first input left to fill.
        CollectionAssert.AreEqual(new[] { 3 }, focusInIndexes);
        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotPullTheFocusBackOnACompleteCodeWhenSequential()
    {
        // Every character of a complete code stays clickable, otherwise the last one could never be
        // corrected without clearing the whole code first.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Sequential, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.FindAll(".bit-otp-inp")[3].FocusInAsync(new FocusEventArgs());

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotPullTheFocusBackWhenReadOnlyOrNotSequential()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1");
        });

        com.FindAll(".bit-otp-inp")[3].AssertDoesNotHear("onfocusin", "onfocusout");

        // A read-only component is showing a code rather than waiting for one, so clicking a character of
        // it is a way of reading it rather than of typing it.
        com.Render(parameters =>
        {
            parameters.Add(p => p.Sequential, true);
            parameters.Add(p => p.ReadOnly, true);
        });

        com.FindAll(".bit-otp-inp")[3].AssertDoesNotHear("onfocusin", "onfocusout");
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotLetAPastedChunkPunchAHoleWhenSequential()
    {
        // A component asked to keep the code free of holes cannot let a paste land past the first input
        // left to fill either.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 5);
            parameters.Add(p => p.Sequential, true);
            parameters.Add(p => p.DefaultValue, "1");
        });

        await com.InvokeAsync(() => com.Instance._SetValue("23", 4));

        Assert.AreEqual("123", com.Instance.Value);

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("2", inputs[1].GetAttribute("value"));
        Assert.AreEqual("3", inputs[2].GetAttribute("value"));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[4].GetAttribute("value")));
    }

    [TestMethod]
    public async Task BitOtpInputShouldPasteAChunkWhereItArrivedOnACompleteCodeWhenSequential()
    {
        // A complete code has no input left to fill, so the chunk simply overwrites where it arrived.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Sequential, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance._SetValue("9", 2));

        Assert.AreEqual("1294", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldKeepTheCharactersAfterAPartiallyPastedChunk()
    {
        // A chunk that arrives at one input only replaces as many characters as it brings, so pasting a
        // single character into the middle of a code must not take the rest of it down with it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.DefaultValue, "123456");
        });

        await com.InvokeAsync(() => com.Instance._SetValue("99", 1));

        Assert.AreEqual("199456", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldStillReplaceTheWholeCodeWhenTheValueIsAssigned()
    {
        // A value assigned to the component is the whole code, so everything it leaves over has to go.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Value, "123456");
            parameters.Add(p => p.ValueChanged, _ => { });
        });

        com.Render(parameters => parameters.Add(p => p.Value, "99"));

        Assert.AreEqual("99", com.Instance.Value);

        var inputs = com.FindAll(".bit-otp-inp");
        Assert.AreEqual("9", inputs[0].GetAttribute("value"));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[2].GetAttribute("value")));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[5].GetAttribute("value")));
    }

    [TestMethod]
    public async Task BitOtpInputShouldPullTheCodeOutOfAPastedTextWithThePasteTransformer()
    {
        // The per character filtering cannot do this on its own for a code of letters, since the letters of
        // the words around it match just as well as the ones of the code.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Uppercase, true);
            parameters.Add(p => p.PasteTransformer, v => Regex.Match(v, "[A-Za-z0-9]{6}").Value);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("your code is A1B2C3, do not share it", 0));

        Assert.AreEqual("A1B2C3", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldApplyThePasteTransformerToAMultiCharacterInputEvent()
    {
        // An auto fill that writes the whole code into one input has to go through the very same steps as a
        // paste, so that the two can never disagree.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.PasteTransformer, v => v.Replace("code:", string.Empty));
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "code:1234" });

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod,
        DataRow("000000", 0, "012345"),
        DataRow("000000", 0, "000001"),
        DataRow("987654", 0, "123459"),
        DataRow("123456", 5, "654321"),
        DataRow("123456", 5, "612345"),
        DataRow("123456", 2, "334455")]
    public async Task BitOtpInputShouldTakeAWholeCodeWrittenOverTheCharacterOfAnInputAsTheCode(string code, int index, string newCode)
    {
        // A whole code written into an input of a complete one (an auto fill, or the code that comes after a rejected
        // one) replaces the code, so a new code that starts or ends with the character that input held keeps it.
        string? filledValue = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.DefaultValue, code);
            parameters.Add(p => p.OnFill, v => filledValue = v);
        });

        await com.FindAll(".bit-otp-inp")[index].InputAsync(new ChangeEventArgs { Value = newCode });

        Assert.AreEqual(newCode, com.Instance.Value);
        Assert.AreEqual(newCode, filledValue);
    }

    [TestMethod,
        DataRow("12", 1, "21"),
        DataRow("12", 0, "31"),
        DataRow("12", 1, "22"),
        DataRow("12", 1, "23")]
    public async Task BitOtpInputShouldTakeAWholeCodeOfTwoCharactersWrittenOverTheCharacterOfAnInputAsTheCode(string code, int index, string newCode)
    {
        // A code of two characters written over the character of an input is only one character longer than it, which is
        // what a single key typed next to it looks like as well: with no keydown before it, it is the whole code.
        string? filledValue = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.DefaultValue, code);
            parameters.Add(p => p.OnFill, v => filledValue = v);
        });

        await com.FindAll(".bit-otp-inp")[index].InputAsync(new ChangeEventArgs { Value = newCode });

        Assert.AreEqual(newCode, com.Instance.Value);
        Assert.AreEqual(newCode, filledValue);
    }

    [TestMethod]
    public async Task BitOtpInputShouldTakeAKeyTypedOnPastTheEndOfACodeOfTwoCharactersAsAKey()
    {
        // The last input keeps the focus after its key, so the next key lands behind its character: with its keydown
        // first, the value one character longer is that key rather than a whole code of two characters.
        string? filledValue = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.DefaultValue, "12");
            parameters.Add(p => p.OnFill, v => filledValue = v);
        });

        var input = com.FindAll(".bit-otp-inp")[1];
        await input.KeyDownAsync(Key.Get('3'));
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "23" });

        Assert.AreEqual("13", com.Instance.Value);
        Assert.AreEqual("13", filledValue);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotTakeTheKeysTypedBeforeTheFocusMovedOnForAWholeCode()
    {
        // The keys typed behind the character of an input before the focus caught up with them (on Blazor Server) grow
        // one at a time, and they stay keys once there are as many of them as the code is long.
        string? filledValue = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.OnFill, v => filledValue = v);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "23" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "234" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2345" });

        Assert.AreEqual("1234", com.Instance.Value);
        Assert.AreEqual("1234", filledValue);
    }

    [TestMethod,
        DataRow(0, "123-456"),
        DataRow(0, "123 456"),
        DataRow(5, "654 321"),
        DataRow(3, "G-123456")]
    public async Task BitOtpInputShouldTakeAWholeCodeWithSeparatorsWrittenOverTheCharacterOfAnInputAsTheCode(int index, string newCode)
    {
        // A whole code longer than the code by the separators or spaces it is written with is still the whole code.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.DefaultValue, "123456");
        });

        await com.FindAll(".bit-otp-inp")[index].InputAsync(new ChangeEventArgs { Value = newCode });

        Assert.AreEqual(new string([.. newCode.Where(char.IsAsciiDigit)]), com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldStartAWholeCodeTheSanitizingShortensAtTheFirstInput()
    {
        // A whole code losing a character the Type does not allow is still the code, written from the first input and
        // in place of the old one, so nothing of the old code is mixed into it.
        string? filledValue = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Type, BitInputType.Number);
            parameters.Add(p => p.DefaultValue, "987654");
            parameters.Add(p => p.OnFill, v => filledValue = v);
        });

        await com.FindAll(".bit-otp-inp")[5].InputAsync(new ChangeEventArgs { Value = "12a456" });

        Assert.AreEqual("12456", com.Instance.Value);
        Assert.AreEqual("", com.FindAll(".bit-otp-inp")[5].GetAttribute("value") ?? "");
        Assert.IsNull(filledValue);
    }

    [TestMethod,
        DataRow(0, "*12345"),
        DataRow(5, "12345*")]
    public async Task BitOtpInputShouldTakeAWholeCodeWrittenOverAMaskedInputAsTheCode(int index, string newCode)
    {
        // Diffed against the masking text, a code that starts or ends with the very same text would lose it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Mask, "*");
            parameters.Add(p => p.DefaultValue, "987654");
        });

        await com.FindAll(".bit-otp-inp")[index].InputAsync(new ChangeEventArgs { Value = newCode });

        Assert.AreEqual(newCode, com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRaiseOnInvalidWhenThePasteTransformerRejectsTheChunk()
    {
        (string Value, int Index)? invalidArgs = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.OnInvalid, args => invalidArgs = args);
            parameters.Add(p => p.PasteTransformer, _ => string.Empty);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("1234", 0));

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));
        Assert.IsNotNull(invalidArgs);
        // The text is reported the way it arrived, not the way the transformer left it.
        Assert.AreEqual("1234", invalidArgs.Value.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldIgnoreAPasteTransformerThatThrows()
    {
        // The transformer runs in the middle of a paste, so an exception thrown out of it must not take the
        // whole component down with it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.PasteTransformer, _ => throw new InvalidOperationException());
        });

        await com.InvokeAsync(() => com.Instance._SetValue("1234", 0));

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotApplyThePasteTransformerToASingleTypedCharacter()
    {
        var transformerCallCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.PasteTransformer, v => { transformerCallCount++; return v; });
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual("1", com.Instance.Value);
        Assert.AreEqual(0, transformerCallCount);
    }

    [TestMethod]
    public void BitOtpInputShouldNotSetTheJsSideUpAgainForALengthChange()
    {
        // The javascript listeners are delegated to the root element and resolve the input from the event
        // target, so repeating the setup for a Length that changed would only tear the pending WebOTP
        // request down and ask for it again, putting the permission prompt of the browser back up.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"].Count);

        com.Render(parameters => parameters.Add(p => p.Length, 6));

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"].Count);
    }

    [TestMethod]
    public void BitOtpInputShouldBindTheInheritedInputElementToTheFirstInput()
    {
        // The base class carries a single InputElement along with the FocusAsync overloads that address
        // it, which used to run against an element reference that was never bound.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
        });

        Assert.IsFalse(string.IsNullOrEmpty(com.Instance.InputElement.Id));
        Assert.AreEqual(com.Instance.InputElements[0].Id, com.Instance.InputElement.Id);
    }

    [TestMethod]
    public async Task BitOtpInputBlurAsyncShouldBlurTheFocusedInput()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        await com.InvokeAsync(() => com.Instance.BlurAsync());

        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.blur"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputFocusAsyncShouldDoNothingBeforeTheFirstRender()
    {
        // The element references are bound once the inputs have been rendered, so every one of the four
        // overloads has to be refused until then - including the two inherited ones, which is what an
        // argument list of none and one of a single bool are resolved to.
        var otpInput = new BitOtpInput();

        await otpInput.FocusAsync();
        await otpInput.FocusAsync(true);
        await otpInput.FocusAsync(0);
        await otpInput.FocusAsync(3);

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputFocusAsyncShouldLandOnTheFirstInputWhateverOverloadIsCalled()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
        });

        await com.InvokeAsync(() => com.Instance.FocusAsync());
        await com.InvokeAsync(() => com.Instance.FocusAsync(true));

        // The inherited InputElement stands for the input holding the first character of the code, so the
        // two overloads of the base class address the very same element that FocusAsync(0) does.
        Assert.AreEqual(com.Instance.InputElements[0], com.Instance.InputElement);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldRespectMerged(bool merged)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Merged, merged);
        });

        Assert.AreEqual(merged, com.Find(".bit-otp").ClassList.Contains("bit-otp-mrg"));

        var inputs = com.FindAll(".bit-otp-inp");

        // Without a separator the whole row is a single group, so only its two ends are marked.
        Assert.AreEqual(merged, inputs[0].ClassList.Contains("bit-otp-gst"));
        Assert.IsFalse(inputs[0].ClassList.Contains("bit-otp-gnd"));
        Assert.IsFalse(inputs[1].ClassList.Contains("bit-otp-gst"));
        Assert.IsFalse(inputs[1].ClassList.Contains("bit-otp-gnd"));
        Assert.AreEqual(merged, inputs[2].ClassList.Contains("bit-otp-gnd"));
    }

    [TestMethod]
    public void BitOtpInputShouldMarkTheEndsOfEveryGroupWhenMerged()
    {
        // The groups of the merged layout are the ones the separators cut the row into, so a six character
        // code with a separator every three inputs is glued into two boxes of three.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 6);
            parameters.Add(p => p.Merged, true);
            parameters.Add(p => p.Separator, "-");
            parameters.Add(p => p.SeparatorInterval, 3);
        });

        var inputs = com.FindAll(".bit-otp-inp");

        var starts = new List<int>();
        var ends = new List<int>();
        for (var i = 0; i < inputs.Count; i++)
        {
            if (inputs[i].ClassList.Contains("bit-otp-gst")) starts.Add(i);
            if (inputs[i].ClassList.Contains("bit-otp-gnd")) ends.Add(i);
        }

        CollectionAssert.AreEqual(new[] { 0, 3 }, starts);
        CollectionAssert.AreEqual(new[] { 2, 5 }, ends);
    }

    [TestMethod]
    public void BitOtpInputShouldMarkASingleInputGroupAsBothEndsWhenMerged()
    {
        // A group of a single input opens and closes at once, which is what keeps all of its corners
        // rounded instead of leaving it with two flat sides.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Merged, true);
            parameters.Add(p => p.Separator, "-");
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsTrue(input.ClassList.Contains("bit-otp-gst"));
            Assert.IsTrue(input.ClassList.Contains("bit-otp-gnd"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldKeepTheCustomClassesOfAMergedInput()
    {
        // The merged layout builds the class list of every input, so the slots of the consumer have to
        // survive that path as well as the fast one.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Merged, true);
            parameters.Add(p => p.DefaultValue, "1");
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles { Input = "custom-input", Filled = "custom-filled" });
        });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.IsTrue(inputs[0].ClassList.Contains("custom-input"));
        Assert.IsTrue(inputs[0].ClassList.Contains("custom-filled"));
        Assert.IsTrue(inputs[0].ClassList.Contains("bit-otp-fld"));
        Assert.IsTrue(inputs[1].ClassList.Contains("custom-input"));
        Assert.IsFalse(inputs[1].ClassList.Contains("custom-filled"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldRespectLoading(bool isLoading)
    {
        // The code has been submitted and is being checked, which is the step between the fill and the
        // answer that either lets the user through or paints the error state.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Loading, isLoading);
        });

        var root = com.Find(".bit-otp");

        Assert.AreEqual(isLoading, root.ClassList.Contains("bit-otp-ldg"));
        Assert.AreEqual(isLoading ? 1 : 0, com.FindAll(".bit-otp-ldr").Count);
        Assert.AreEqual(isLoading ? "true" : null, com.Find(".bit-otp-iwr").GetAttribute("aria-busy"));

        // A code whose answer is already on its way must not be edited any more than a read-only one.
        Assert.AreEqual(isLoading, com.Find(".bit-otp-inp").HasAttribute("readonly"));
        Assert.AreEqual(isLoading, root.ClassList.Contains("bit-otp-rdl"));
    }

    [TestMethod]
    public void BitOtpInputShouldFollowTheLoadingAndMergedChanges()
    {
        // Both of them repaint the component, so the class list has to be rebuilt when either is switched
        // at runtime, which is exactly what the busy state of a code being checked does.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
        });

        var root = com.Find(".bit-otp");

        Assert.IsFalse(root.ClassList.Contains("bit-otp-ldg"));
        Assert.IsFalse(root.ClassList.Contains("bit-otp-mrg"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Merged, true);
        });

        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains("bit-otp-ldg"));
        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains("bit-otp-mrg"));
        Assert.AreEqual(1, com.FindAll(".bit-otp-ldr").Count);
        Assert.IsTrue(com.FindAll(".bit-otp-inp")[0].ClassList.Contains("bit-otp-gst"));

        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, false);
            parameters.Add(p => p.Merged, false);
        });

        Assert.IsFalse(com.Find(".bit-otp").ClassList.Contains("bit-otp-ldg"));
        Assert.IsFalse(com.Find(".bit-otp").ClassList.Contains("bit-otp-mrg"));
        Assert.AreEqual(0, com.FindAll(".bit-otp-ldr").Count);
        Assert.IsFalse(com.FindAll(".bit-otp-inp")[0].ClassList.Contains("bit-otp-gst"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotAcceptInputWhileLoading()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.DefaultValue, "12");
        });

        await com.FindAll(".bit-otp-inp")[2].InputAsync(new ChangeEventArgs { Value = "3" });
        Assert.AreEqual("12", com.Instance.Value);

        // The keys that take the code apart are refused the very same way.
        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "" });
        Assert.AreEqual("12", com.Instance.Value);

        await com.InvokeAsync(() => com.Instance._SetValue("999", 0));
        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldNotAskForTheSmsCodeWhileLoading()
    {
        // A code that is already being checked is not a code the component is still waiting for.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.Loading, true);
        });

        var invocations = Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"];

        Assert.AreEqual(1, invocations.Count);
        Assert.AreEqual(false, invocations[0].Arguments[3]);
    }

    [TestMethod]
    public async Task BitOtpInputShouldStillClearProgrammaticallyWhileLoading()
    {
        // The busy state belongs to the consumer, so its own Clear must not be refused by the very state
        // it has just switched on, unlike the cut of a user.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance.Clear());

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));
    }

    [TestMethod]
    public async Task BitOtpInputCutShouldClearTheWholeCode()
    {
        // The javascript side has put the whole code on the clipboard by the time this is called, so all
        // that is left of a cut is the clearing.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance._ClearValue());

        Assert.IsTrue(string.IsNullOrEmpty(com.Instance.Value));

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsTrue(string.IsNullOrEmpty(input.GetAttribute("value")));
        }

        // The typing carries on at the start of the emptied code rather than wherever the caret happened
        // to be when the code was cut out of the inputs.
        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldSurviveALengthThatShrinksWhileAnInputEventIsPending()
    {
        // The input handler waits for the browser to apply its own default behavior before writing a new
        // value, and the Length is a plain parameter, so the component can be resized in the middle of
        // that wait: everything after it used to run past the end of the arrays the resize replaced.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.DefaultValue, "12");
        });

        // The event and the resize are made in one turn of the renderer's dispatcher, which is where the wait of the
        // event resumes, so the resize always lands inside that wait. Made one after the other from the test, the wait
        // could run out first on a slow machine, and the test would pass without ever resuming into a shrunk component.
        Task pendingInput = Task.CompletedTask;
        await com.InvokeAsync(() =>
        {
            pendingInput = com.FindAll(".bit-otp-inp")[3].InputAsync(new ChangeEventArgs { Value = "9" });

            com.Render(parameters => parameters.Add(p => p.Length, 2));
        });

        await pendingInput;

        Assert.AreEqual(2, com.FindAll(".bit-otp-inp").Count);
        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod,
        DataRow(true, false),
        DataRow(false, true)
    ]
    public async Task BitOtpInputCutShouldBeRefusedLikeAKeystroke(bool readOnly, bool isLoading)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.ReadOnly, readOnly);
            parameters.Add(p => p.Loading, isLoading);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        await com.InvokeAsync(() => com.Instance._ClearValue());

        Assert.AreEqual("1234", com.Instance.Value);
    }

    [TestMethod,
        DataRow(null, null, null),
        DataRow("●", null, "true"),
        DataRow(null, BitInputType.Password, "true")
    ]
    public void BitOtpInputShouldKeepAHiddenCodeOffTheClipboard(string? mask, BitInputType? type, string? expected)
    {
        // The boxes of a masked code are holding a masking character rather than the code, and a password
        // input refuses to be copied for the very same reason, so the javascript side is told to leave the
        // copy alone instead of handing the code it cannot see over to the clipboard.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Mask, mask);
            parameters.Add(p => p.Type, type);
        });

        Assert.AreEqual(expected, com.Find(".bit-otp").GetAttribute("data-bit-otp-nocopy"));
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldKeepThePasswordManagersOutOfTheCodeWithNoSmsAutoFill(bool noSmsAutoFill)
    {
        // An autocomplete of "off" is a request the extensions deliberately ignore, so the attributes each
        // of them reads instead are rendered along with it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.NoSmsAutoFill, noSmsAutoFill);
        });

        var input = com.Find(".bit-otp-inp");

        Assert.AreEqual(noSmsAutoFill ? "true" : null, input.GetAttribute("data-1p-ignore"));
        Assert.AreEqual(noSmsAutoFill ? "true" : null, input.GetAttribute("data-lpignore"));
        Assert.AreEqual(noSmsAutoFill ? "true" : null, input.GetAttribute("data-bwignore"));
        Assert.AreEqual(noSmsAutoFill ? "other" : null, input.GetAttribute("data-form-type"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldRejectACharacterOutsideOfTheBasicPlane()
    {
        // Every input holds a single char, so an emoji (a pair of them) would be split into two halves of
        // a character that no font can draw and no server can read back.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        await com.InvokeAsync(() => com.Instance._SetValue("1🔒2", 0));

        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotApplyTheMaskToThePlaceholderOfAnEmptyInput()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Mask, "●");
            parameters.Add(p => p.Placeholder, "0");
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "7" });

        var inputs = com.FindAll(".bit-otp-inp");

        Assert.AreEqual("●", inputs[0].GetAttribute("value"));
        Assert.IsTrue(string.IsNullOrEmpty(inputs[1].GetAttribute("value")));
        Assert.AreEqual("0", inputs[1].GetAttribute("placeholder"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldRejectWhitespaceInsteadOfClearingTheInput()
    {
        // The focused input is selected, so a pressed space bar replaces the character that was in it. No
        // code is made of whitespace, so it must be refused rather than allowed to delete that character.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.DefaultValue, "12");
        });

        (string Value, int Index)? invalidArgs = null;
        com.Render(parameters =>
        {
            parameters.Add(p => p.OnInvalid, args => invalidArgs = args);
        });

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = " " });

        Assert.AreEqual("12", com.Instance.Value);
        Assert.AreEqual("2", com.FindAll(".bit-otp-inp")[1].GetAttribute("value"));
        Assert.AreEqual(" ", invalidArgs?.Value);
        Assert.AreEqual(1, invalidArgs?.Index);
    }

    [TestMethod]
    public async Task BitOtpInputShouldStillClearAnInputOnAnEmptyInputEvent()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.DefaultValue, "123");
        });

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "" });

        Assert.AreEqual("13", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldNotRenderAnAriaLabelOnItsGenericRootElement()
    {
        // aria-label is prohibited on a generic element and dropped by assistive technologies, so the name
        // of the code belongs on the group of the inputs instead of being rendered in both places.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.AriaLabel, "One time code");
        });

        Assert.IsFalse(com.Find(".bit-otp").HasAttribute("aria-label"));
        Assert.AreEqual("One time code", com.Find(".bit-otp-iwr").GetAttribute("aria-label"));
    }

    [TestMethod]
    public void BitOtpInputShouldAnnounceTheDescriptionAsTheInvalidStateTurnsOn()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Description, "That code is not correct.");
        });

        var status = com.Find(".bit-otp-sts");

        // The region is rendered from the start and left empty, since one added with its text already in
        // it is not announced by most screen readers.
        Assert.AreEqual("status", status.GetAttribute("role"));
        Assert.AreEqual("polite", status.GetAttribute("aria-live"));
        Assert.AreEqual(string.Empty, status.TextContent);

        com.Render(parameters => parameters.Add(p => p.Invalid, true));

        Assert.AreEqual("That code is not correct.", com.Find(".bit-otp-sts").TextContent);

        com.Render(parameters => parameters.Add(p => p.Invalid, false));

        Assert.AreEqual(string.Empty, com.Find(".bit-otp-sts").TextContent);
    }

    [TestMethod]
    public void BitOtpInputShouldAnnounceTheDescriptionWhileTheCodeIsBeingChecked()
    {
        // aria-busy asks a screen reader to hold off on the changes inside the group, it never announces
        // the wait itself, so the sentence that says the code is being checked has to reach the live region
        // the very same way the sentence of a rejected code does.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Description, "Enter the code we sent you.");
        });

        Assert.AreEqual(string.Empty, com.Find(".bit-otp-sts").TextContent);

        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.Description, "Checking the code…");
        });

        Assert.AreEqual("Checking the code…", com.Find(".bit-otp-sts").TextContent);

        // The answer came back rejected: the busy state goes and the error state arrives, so the region
        // keeps announcing and moves on to the sentence of the rejection.
        com.Render(parameters =>
        {
            parameters.Add(p => p.Loading, false);
            parameters.Add(p => p.Invalid, true);
            parameters.Add(p => p.Description, "That code is not correct.");
        });

        Assert.AreEqual("That code is not correct.", com.Find(".bit-otp-sts").TextContent);

        // Neither state is on any more, so the region goes quiet and the next rejection is announced again
        // even when it comes back with the very same sentence.
        com.Render(parameters =>
        {
            parameters.Add(p => p.Invalid, false);
        });

        Assert.AreEqual(string.Empty, com.Find(".bit-otp-sts").TextContent);
    }

    [TestMethod]
    public void BitOtpInputShouldLeaveTheAnnouncementOfADescriptionTemplateToItsOwnMarkup()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Description, "That code is not correct.");
            parameters.Add(p => p.DescriptionTemplate, (RenderFragment)(builder => builder.AddContent(0, "Resend in 30s")));
            parameters.Add(p => p.Invalid, true);
        });

        Assert.AreEqual(string.Empty, com.Find(".bit-otp-sts").TextContent);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputFullWidthTest(bool fullWidth)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.FullWidth, fullWidth);
        });

        var bitOtpInput = com.Find(".bit-otp");

        Assert.AreEqual(fullWidth, bitOtpInput.ClassList.Contains("bit-otp-fwi"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldSubmitTheFormOnFillWhenAutoSubmitIsEnabled()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.AutoSubmit, true);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });
        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.submit"].Count);

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.submit"].Count);

        // Retyping a character of the complete code keeps the very same code, which is not submitted twice.
        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.submit"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldSubmitAfterTheOnFillCallback()
    {
        var submitsSeenByOnFill = -1;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 1);
            parameters.Add(p => p.AutoSubmit, true);
            parameters.Add(p => p.OnFill, (string? _) => submitsSeenByOnFill = Context.JSInterop.Invocations["BitBlazorUI.OtpInput.submit"].Count);
        });

        await com.Find(".bit-otp-inp").InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual(0, submitsSeenByOnFill);
        Assert.AreEqual(1, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.submit"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldNotSubmitOnFillWithoutAutoSubmit()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 1);
        });

        await com.Find(".bit-otp-inp").InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual(0, Context.JSInterop.Invocations["BitBlazorUI.OtpInput.submit"].Count);
    }
    [TestMethod]
    public void BitOtpInputShouldAutoFocusTheFirstEmptyInput()
    {
        // A component seeded with a partial code puts the caret where the typing is meant to carry on.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.DefaultValue, "12");
        });

        var focuses = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(1, focuses.Count);
        Assert.AreEqual(com.Instance.InputElements[2].Id, ((ElementReference)focuses[0].Arguments[0]!).Id);

        // The auto focus is a first-render thing: a later render must not pull the focus back into the code.
        com.Render();

        Assert.AreEqual(1, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitOtpInputShouldAutoFocusTheFirstInputOfACompleteCode()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.DefaultValue, "1234");
        });

        var focuses = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(1, focuses.Count);
        Assert.AreEqual(com.Instance.InputElements[0].Id, ((ElementReference)focuses[0].Arguments[0]!).Id);
    }

    [TestMethod]
    public void BitOtpInputShouldNotAutoFocusByDefault()
    {
        RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
        });

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public void BitOtpInputShouldAutoFocusOnTheFirstRenderThatFindsItEnabled()
    {
        // A disabled input cannot take the focus, so a component that starts out disabled is focused once it is
        // enabled rather than losing the auto focus altogether.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.AutoFocus, true);
            parameters.Add(p => p.Disabled, true);
        });

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);

        com.Render(parameters => parameters.Add(p => p.Disabled, false));

        var focuses = Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"];

        Assert.AreEqual(1, focuses.Count);
        Assert.AreEqual(com.Instance.InputElements[0].Id, ((ElementReference)focuses[0].Arguments[0]!).Id);
    }

    [TestMethod,
        DataRow(true),
        DataRow(false)
    ]
    public void BitOtpInputShouldPairTheDisabledAttributesOfEveryInput(bool disabled)
    {
        // A native control rendered disabled writes disabled and aria-disabled both, so :disabled and
        // [aria-disabled="true"] each find it - and an enabled one writes neither.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Disabled, disabled);
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual(disabled, input.HasAttribute("disabled"));
            Assert.AreEqual(disabled ? "true" : null, input.GetAttribute("aria-disabled"));
        }
    }

    [TestMethod]
    public void BitOtpInputShouldKeepThePagesAriaDisabledOnTheInputsWhileEnabled()
    {
        // The inputs write their own aria-disabled after the splat of the InputHtmlAttributes, so the value the page
        // wrote there has to be carried over rather than being overwritten with the parameter's null.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.InputHtmlAttributes, new Dictionary<string, object> { { "aria-disabled", "true" } });
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsFalse(input.HasAttribute("disabled"));
            Assert.AreEqual("true", input.GetAttribute("aria-disabled"));
        }
    }

    [TestMethod]
    public async Task BitOtpInputShouldIgnoreTheEventsOfItsInputsWhileDisabled()
    {
        var focusInCount = 0;
        var keyDownCount = 0;
        var pasteCount = 0;
        var inputCount = 0;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Disabled, true);
            parameters.Add(p => p.DefaultValue, "12");
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles { Focused = "custom-focused" });
            parameters.Add(p => p.OnFocusIn, _ => focusInCount++);
            parameters.Add(p => p.OnKeyDown, _ => keyDownCount++);
            parameters.Add(p => p.OnPaste, _ => pasteCount++);
            parameters.Add(p => p.OnInput, _ => inputCount++);
        });

        await com.FindAll(".bit-otp-inp")[2].FocusInAsync(new FocusEventArgs());
        await com.FindAll(".bit-otp-inp")[2].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });
        await com.FindAll(".bit-otp-inp")[2].TriggerEventAsync("onpaste", new ClipboardEventArgs());
        await com.FindAll(".bit-otp-inp")[2].InputAsync(new ChangeEventArgs { Value = "3" });

        Assert.AreEqual(0, focusInCount);
        Assert.AreEqual(0, keyDownCount);
        Assert.AreEqual(0, pasteCount);
        // Unlike a read-only one (BitOtpInputShouldStillForwardOnInputWhileReadOnly), a disabled component reports
        // no input event either: nothing the page listens for runs while it is unavailable.
        Assert.AreEqual(0, inputCount);
        Assert.AreEqual("12", com.Instance.Value);
        Assert.IsFalse(com.FindAll(".bit-otp-inp")[2].ClassList.Contains("custom-focused"));
        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldForwardTheIndexOfTheInputThatRaisedThePaste()
    {
        (ClipboardEventArgs Event, int Index)? pasteArgs = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.OnPaste, args => pasteArgs = args);
        });

        await com.FindAll(".bit-otp-inp")[1].TriggerEventAsync("onpaste", new ClipboardEventArgs());

        Assert.IsNotNull(pasteArgs);
        Assert.AreEqual(1, pasteArgs.Value.Index);
    }

    [TestMethod,
        DataRow(true, 0),
        DataRow(false, 1)
    ]
    public void BitOtpInputShouldDropTheSplattedActivationHandlersWhileDisabled(bool disabled, int expected)
    {
        // A screen reader activates what it announces by dispatching a click, which pointer-events: none does not
        // stop, so a disabled component drops the page's handlers of the activating events (see
        // BitComponentBase.DisabledAwareHtmlAttributes) rather than running them for a state it announces as unavailable.
        var clicks = 0;

        var com = Context.Render(builder =>
        {
            builder.OpenComponent<BitOtpInput>(0);
            builder.AddAttribute(1, nameof(BitOtpInput.Disabled), disabled);
            builder.AddAttribute(2, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => clicks++));
            builder.CloseComponent();
        });

        try
        {
            com.Find(".bit-otp").Click();
        }
        catch (MissingEventHandlerException) { }

        Assert.AreEqual(expected, clicks);
    }

    // The navigation keys walk the row the way it is laid out: the horizontal arrows along a row, the vertical ones
    // along a column, each pair turned around by Reversed, while Home and End address the code rather than the layout.
    [TestMethod,
        DataRow("ArrowRight", false, false, 2),
        DataRow("ArrowLeft", false, false, 0),
        DataRow("Home", false, false, 0),
        DataRow("End", false, false, 3),
        DataRow("ArrowRight", false, true, 0),
        DataRow("ArrowLeft", false, true, 2),
        DataRow("ArrowDown", true, false, 2),
        DataRow("ArrowUp", true, false, 0),
        DataRow("ArrowDown", true, true, 0),
        DataRow("ArrowUp", true, true, 2),
        DataRow("Home", true, true, 0),
        DataRow("End", true, true, 3)
    ]
    public async Task BitOtpInputShouldMoveTheFocusWithTheNavigationKeys(string key, bool vertical, bool reversed, int expected)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Ltr);
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Vertical, vertical);
            parameters.Add(p => p.Reversed, reversed);
        });

        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = key, Key = key });

        var focuses = FocusedInputs();

        Assert.AreEqual(1, focuses.Length);
        Assert.AreEqual(com.Instance.InputElements[expected].Id, focuses[0].Id);
    }

    [TestMethod,
        DataRow(false, 0),
        DataRow(true, 2)
    ]
    public async Task BitOtpInputArrowRightShouldWalkTheOtherWayInRtl(bool reversed, int expected)
    {
        // A row laid out right to left puts the next character on the left, and Reversed turns that around again.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Rtl);
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Reversed, reversed);
        });

        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = "ArrowRight", Key = "ArrowRight" });

        var focused = FocusedInputs()[^1];

        Assert.AreEqual(com.Instance.InputElements[expected].Id, focused.Id);
    }

    [TestMethod,
        DataRow("ArrowUp", false),
        DataRow("ArrowDown", false),
        DataRow("ArrowLeft", true),
        DataRow("ArrowRight", true)
    ]
    public async Task BitOtpInputShouldLeaveTheFocusWhereItIsForTheArrowsOfTheOtherAxis(string key, bool vertical)
    {
        // Asking the browser to focus the input that already has the focus changes nothing, so the round trip is
        // skipped - and a column never asks for the direction it is laid out in, which only the row's arrows need.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 4);
            parameters.Add(p => p.Vertical, vertical);
        });

        await com.FindAll(".bit-otp-inp")[1].KeyDownAsync(new KeyboardEventArgs { Code = key, Key = key });

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);

        if (vertical)
        {
            Assert.IsFalse(Context.JSInterop.Invocations.Any(i => i.Identifier == "BitBlazorUI.Utils.isRtl"));
        }
    }

    [TestMethod,
        DataRow("ArrowRight", 3),
        DataRow("ArrowLeft", 0),
        DataRow("End", 3),
        DataRow("Home", 0)
    ]
    public async Task BitOtpInputShouldNotAskForTheFocusAtTheEndsOfTheRow(string key, int index)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Ltr);
            parameters.Add(p => p.Length, 4);
        });

        await com.FindAll(".bit-otp-inp")[index].KeyDownAsync(new KeyboardEventArgs { Code = key, Key = key });

        Assert.AreEqual(0, Context.JSInterop.Invocations["Blazor._internal.domWrapper.focus"].Count);
    }

    [TestMethod]
    public async Task BitOtpInputShouldStillNavigateWithTheArrowsWhileReadOnly()
    {
        // Arrow navigation changes nothing but the focus, so a component that is only showing a code keeps it.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Dir, BitDir.Ltr);
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.ReadOnly, true);
            parameters.Add(p => p.DefaultValue, "123");
        });

        await com.FindAll(".bit-otp-inp")[0].KeyDownAsync(new KeyboardEventArgs { Code = "ArrowRight", Key = "ArrowRight" });

        var focused = FocusedInputs()[^1];

        Assert.AreEqual(com.Instance.InputElements[1].Id, focused.Id);
        Assert.AreEqual("123", com.Instance.Value);
    }

    [TestMethod]
    public void BitOtpInputShouldApplyTheStylesAndClassesOfEveryPart()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Label, "OTP");
            parameters.Add(p => p.Separator, "-");
            parameters.Add(p => p.Loading, true);
            parameters.Add(p => p.DefaultValue, "1");
            parameters.Add(p => p.Description, "We sent a code to your phone.");
            parameters.Add(p => p.Classes, new BitOtpInputClassStyles
            {
                Root = "custom-root",
                Label = "custom-label",
                Description = "custom-description",
                InputsWrapper = "custom-wrapper",
                Input = "custom-input",
                Filled = "custom-filled",
                Focused = "custom-focused",
                Separator = "custom-separator",
                Loader = "custom-loader"
            });
            parameters.Add(p => p.Styles, new BitOtpInputClassStyles
            {
                Root = "color: red;",
                Label = "color: blue;",
                Description = "color: green;",
                InputsWrapper = "gap: 1px;",
                Input = "color: black",
                Filled = "font-weight: bold;",
                Focused = "outline: none",
                Separator = "color: gray;",
                Loader = "height: 2px;"
            });
        });

        var root = com.Find(".bit-otp");
        Assert.IsTrue(root.ClassList.Contains("custom-root"));
        StringAssert.Contains(root.GetAttribute("style"), "color: red;");

        var label = com.Find(".bit-otp-lbl");
        Assert.IsTrue(label.ClassList.Contains("custom-label"));
        Assert.AreEqual("color: blue;", label.GetAttribute("style"));

        var description = com.Find(".bit-otp-dsc");
        Assert.IsTrue(description.ClassList.Contains("custom-description"));
        Assert.AreEqual("color: green;", description.GetAttribute("style"));

        var wrapper = com.Find(".bit-otp-iwr");
        Assert.IsTrue(wrapper.ClassList.Contains("custom-wrapper"));
        Assert.AreEqual("gap: 1px;", wrapper.GetAttribute("style"));

        var separator = com.Find(".bit-otp-sep");
        Assert.IsTrue(separator.ClassList.Contains("custom-separator"));
        Assert.AreEqual("color: gray;", separator.GetAttribute("style"));

        var loader = com.Find(".bit-otp-ldr");
        Assert.IsTrue(loader.ClassList.Contains("custom-loader"));
        Assert.AreEqual("height: 2px;", loader.GetAttribute("style"));

        var inputs = com.FindAll(".bit-otp-inp");

        // The segments of an input's style are joined with a semicolon, so a slot that omits its trailing one does not
        // swallow the declaration appended after it.
        Assert.IsTrue(inputs[0].ClassList.Contains("custom-input"));
        Assert.IsTrue(inputs[0].ClassList.Contains("custom-filled"));
        Assert.AreEqual("color: black;font-weight: bold;", inputs[0].GetAttribute("style"));

        Assert.IsTrue(inputs[1].ClassList.Contains("custom-input"));
        Assert.IsFalse(inputs[1].ClassList.Contains("custom-filled"));
        Assert.AreEqual("color: black", inputs[1].GetAttribute("style"));

        com.FindAll(".bit-otp-inp")[0].FocusIn();

        Assert.IsTrue(com.FindAll(".bit-otp-inp")[0].ClassList.Contains("custom-focused"));
        Assert.AreEqual("color: black;font-weight: bold;outline: none", com.FindAll(".bit-otp-inp")[0].GetAttribute("style"));
    }

    [TestMethod]
    public void BitOtpInputShouldRenderNoStyleOnTheInputsWithoutStyles()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Add(p => p.DefaultValue, "1");
        });

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsFalse(input.HasAttribute("style"));
        }
    }

    [TestMethod,
        DataRow(BitVisibility.Visible, ""),
        DataRow(BitVisibility.Hidden, "visibility:hidden"),
        DataRow(BitVisibility.Collapsed, "display:none")
    ]
    public void BitOtpInputShouldRespectVisibility(BitVisibility visibility, string expectedStyle)
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Visibility, visibility);
        });

        var style = com.Find(".bit-otp").GetAttribute("style") ?? string.Empty;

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
    public void BitOtpInputShouldRenderTheBaseParametersOnItsRoot()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Id, "otp-id");
            parameters.Add(p => p.Class, "custom-class");
            parameters.Add(p => p.Style, "margin: 1px;");
            parameters.Add(p => p.HtmlAttributes, new Dictionary<string, object> { { "data-test", "otp" } });
        });

        var root = com.Find(".bit-otp");

        Assert.AreEqual("otp-id", root.Id);
        Assert.IsTrue(root.ClassList.Contains("custom-class"));
        StringAssert.Contains(root.GetAttribute("style"), "margin: 1px;");
        Assert.AreEqual("otp", root.GetAttribute("data-test"));
    }

    [TestMethod]
    public async Task BitOtpInputShouldWriteTheTypedCodeBackToTheBinding()
    {
        string? value = null;

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
            parameters.Bind(p => p.Value, value, v => value = v);
        });

        await com.FindAll(".bit-otp-inp")[0].InputAsync(new ChangeEventArgs { Value = "1" });

        Assert.AreEqual("1", value);

        await com.FindAll(".bit-otp-inp")[1].InputAsync(new ChangeEventArgs { Value = "2" });

        Assert.AreEqual("12", value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldRefuseEveryEditOfAOneWayBoundValue()
    {
        // A Value with neither a ValueChanged nor an OnChange is the app's to control, so a keystroke, a paste and a
        // deletion all leave it alone.
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 3);
            parameters.Add(p => p.Value, "12");
        });

        await com.FindAll(".bit-otp-inp")[2].InputAsync(new ChangeEventArgs { Value = "3" });
        Assert.AreEqual("12", com.Instance.Value);
        Assert.IsTrue(string.IsNullOrEmpty(com.FindAll(".bit-otp-inp")[2].GetAttribute("value")));

        await com.InvokeAsync(() => com.Instance._SetValue("999", 0));
        Assert.AreEqual("12", com.Instance.Value);

        await com.FindAll(".bit-otp-inp")[2].KeyDownAsync(new KeyboardEventArgs { Code = "Backspace", Key = "Backspace" });
        Assert.AreEqual("12", com.Instance.Value);

        await com.InvokeAsync(() => com.Instance.Clear());
        Assert.AreEqual("12", com.Instance.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldTearDownTheJsSideOnDispose()
    {
        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        var setup = Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"][0];

        await com.Instance.DisposeAsync();

        var disposals = Context.JSInterop.Invocations["BitBlazorUI.OtpInput.dispose"];

        // The listeners were registered under the id of the component, which is what takes them off again.
        Assert.AreEqual(1, disposals.Count);
        Assert.AreEqual(setup.Arguments[0], disposals[0].Arguments[0]);
    }

    [TestMethod]
    public async Task BitOtpInputDisposeShouldKeepItsDotNetReferenceUntilTheListenersAreOff()
    {
        // The script answers later, the way it does in a browser: until its listeners are off a paste still calls back
        // through the reference the inputs were set up with.
        var dispose = Context.JSInterop.SetupVoid("BitBlazorUI.OtpInput.dispose", _ => true);

        var com = RenderComponent<BitOtpInput>(parameters =>
        {
            parameters.Add(p => p.Length, 2);
        });

        var reference = (DotNetObjectReference<BitOtpInput>)Context.JSInterop.Invocations["BitBlazorUI.OtpInput.setup"][0].Arguments[1]!;
        var otpInput = com.Instance;

        var disposal = Context.DisposeComponentsAsync();

        Assert.HasCount(1, dispose.Invocations);
        Assert.AreSame(otpInput, reference.Value);

        dispose.SetVoidResult();
        await disposal;

        Assert.ThrowsExactly<ObjectDisposedException>(() => _ = reference.Value);
    }

    [TestMethod]
    public async Task BitOtpInputShouldReportAnIncompleteCodeToTheEditContext()
    {
        var com = RenderComponent<BitOtpInputValidationTest>();

        com.Find("form").Submit();

        Assert.AreEqual(1, com.Instance.InvalidCount);
        Assert.AreEqual(0, com.Instance.ValidCount);
        Assert.IsTrue(com.Find(".bit-otp").ClassList.Contains("bit-inv"));

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.AreEqual("true", input.GetAttribute("aria-invalid"));
        }

        // Every keystroke is reported to the EditContext, so the error clears as soon as the code is complete rather
        // than waiting for the next submit.
        var code = "1234";
        for (var index = 0; index < code.Length; index++)
        {
            await com.FindAll(".bit-otp-inp")[index].InputAsync(new ChangeEventArgs { Value = code[index].ToString() });
        }

        Assert.AreEqual("1234", com.Instance.TestModel.Code);
        Assert.IsFalse(com.Find(".bit-otp").ClassList.Contains("bit-inv"));

        foreach (var input in com.FindAll(".bit-otp-inp"))
        {
            Assert.IsFalse(input.HasAttribute("aria-invalid"));
        }

        com.Find("form").Submit();

        Assert.AreEqual(1, com.Instance.ValidCount);
        Assert.AreEqual(1, com.Instance.InvalidCount);
    }
}
