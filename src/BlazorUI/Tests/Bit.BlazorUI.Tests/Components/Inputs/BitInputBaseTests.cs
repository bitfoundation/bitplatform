using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Bit.BlazorUI.Tests.Components.Inputs.DatePicker;
using Bit.BlazorUI.Tests.Components.Inputs.NumberField;
using Bit.BlazorUI.Tests.Components.Inputs.TextField;
using Bit.BlazorUI.Tests.Components.Inputs.TimePicker;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Components.Inputs;

/// <summary>
/// Pins the members every input inherits from BitInputBase, through the two inputs that exercise them: BitTextField
/// (a string, which never fails to parse) and BitTimePicker (a time typed as text, which does). The value and the
/// default value, the binding that refuses a change, the change callbacks and their order, the EditContext the input
/// reports to and the one it moves to, the message a failed parse adds, and what the input leaves behind on
/// dispose.
/// </summary>
[TestClass]
public class BitInputBaseTests : BunitTestContext
{
    private IRenderedComponent<CascadingValue<EditContext>> RenderInContext(EditContext editContext, Action<Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder> content)
    {
        return RenderComponent<CascadingValue<EditContext>>(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => content(builder)));
        });
    }

    private void AddBoundTextField(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, BitTextFieldTestModel model, bool noValidate = false)
    {
        builder.OpenComponent<BitTextField>(0);
        builder.AddAttribute(1, nameof(BitTextField.Value), model.Value);
        builder.AddAttribute(2, nameof(BitTextField.ValueChanged), EventCallback.Factory.Create<string?>(this, v => model.Value = v));
        builder.AddAttribute(3, nameof(BitTextField.ValueExpression), (Expression<Func<string?>>)(() => model.Value));
        builder.AddAttribute(4, nameof(BitTextField.NoValidate), noValidate);
        builder.CloseComponent();
    }

    private void AddBoundTimePicker(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, BitTimePickerTestModel model, string? displayName = null, bool noValidate = false)
    {
        builder.OpenComponent<BitTimePicker>(0);
        builder.AddAttribute(1, nameof(BitTimePicker.Value), model.Time);
        builder.AddAttribute(2, nameof(BitTimePicker.ValueChanged), EventCallback.Factory.Create<TimeSpan?>(this, v => model.Time = v));
        builder.AddAttribute(3, nameof(BitTimePicker.ValueExpression), (Expression<Func<TimeSpan?>>)(() => model.Time));
        builder.AddAttribute(4, nameof(BitTimePicker.AllowTextInput), true);
        builder.AddAttribute(5, nameof(BitTimePicker.Culture), CultureInfo.InvariantCulture);
        builder.AddAttribute(6, nameof(BitTimePicker.DisplayName), displayName);
        builder.AddAttribute(7, nameof(BitTimePicker.NoValidate), noValidate);
        builder.CloseComponent();
    }

    [TestMethod]
    public void TheValueShouldWinOverTheDefaultValue()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "bound");
            parameters.Add(p => p.DefaultValue, "default");
        });

        // The default is for the uncontrolled mode alone: a Value, even one passed one way, is the app's.
        Assert.AreEqual("bound", component.Instance.Value);
        Assert.AreEqual("bound", component.Find("input").GetAttribute("value"));
    }

    [TestMethod]
    public void TheDefaultValueShouldOnlySeedAnUnboundInput()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "default");
        });

        Assert.AreEqual("default", component.Instance.Value);

        // Once seeded the input holds its own value; a changed default is not a new value.
        component.Render(parameters => parameters.Add(p => p.DefaultValue, "another"));

        Assert.AreEqual("default", component.Instance.Value);
    }

    [TestMethod]
    public void AnEmptyStringShouldBecomeNullForANullableValue()
    {
        string? changed = "unset";

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "hello");
            parameters.Add(p => p.OnChange, (string? v) => changed = v);
        });

        component.Find("input").Change(string.Empty);

        // A nullable type reads an emptied input as its default rather than as an empty string.
        Assert.IsNull(component.Instance.Value);
        Assert.IsNull(changed);
    }

    [TestMethod]
    public void ValueChangedShouldBeRaisedBeforeOnChange()
    {
        var log = new List<string>();

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.ValueChanged, (string? v) => log.Add($"bound:{v}"));
            parameters.Add(p => p.OnChange, (string? v) => log.Add($"change:{v}"));
        });

        component.Find("input").Change("typed");

        // The binding is written first, so an OnChange handler reads a model that already holds the value.
        CollectionAssert.AreEqual(new[] { "bound:typed", "change:typed" }, log);
        Assert.AreEqual("typed", component.Instance.Value);
    }

    [TestMethod]
    public void AValueWithOnChangeAloneShouldAcceptTheChange()
    {
        string? changed = null;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Value, "a");
            parameters.Add(p => p.OnChange, (string? v) => changed = v);
        });

        component.Find("input").Change("b");

        // OnChange is as good a way to report a change as ValueChanged, so the Value beside it is writable.
        Assert.AreEqual("b", changed);
        Assert.AreEqual("b", component.Instance.Value);
    }

    [TestMethod]
    public void AChangeEventCarryingTheSameTextShouldStillBeReported()
    {
        var changes = 0;

        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.DefaultValue, "same");
            parameters.Add(p => p.OnChange, (string? _) => changes++);
        });

        // The string path reports what the change event committed, whether or not it moved the value: the event is
        // the browser's word that the user finished an edit, and only the CurrentValue path compares before it reports
        // - and the change event of an Immediate input, whose input events reported the edit already as it was typed.
        component.Find("input").Change("same");

        Assert.AreEqual(1, changes);
    }

    [TestMethod]
    public void TheCurrentValuePathShouldNotReportTheSameValueAgain()
    {
        var changes = 0;
        var selections = 0;

        var component = RenderComponent<BitTimePicker>(parameters =>
        {
            // Open, since a closed picker leaves its callout's parts out of the markup (R3.5).
            parameters.Add(p => p.IsOpen, true);
            parameters.Add(p => p.TimeFormat, BitTimeFormat.TwelveHours);
            parameters.Add(p => p.DefaultValue, new TimeSpan(13, 30, 0));
            parameters.Add(p => p.OnChange, (TimeSpan? _) => changes++);
            parameters.Add(p => p.OnSelectTime, (TimeSpan? _) => selections++);
        });

        // Clicking the half of the day the time is already in computes the very same value, which the CurrentValue
        // setter drops before the binding and OnChange hear of it; the picker's own OnSelectTime still reports the pick.
        component.Find(".bit-tpc-bpm").Click();

        Assert.AreEqual(0, changes);
        Assert.AreEqual(1, selections);
        Assert.AreEqual(new TimeSpan(13, 30, 0), component.Instance.Value);
    }

    [TestMethod]
    public void ABoundInputShouldTellTheEditContextOfItsChange()
    {
        var model = new BitTextFieldTestModel();
        var editContext = new EditContext(model);
        editContext.EnableDataAnnotationsValidation(Context.Services);

        var component = RenderInContext(editContext, builder => AddBoundTextField(builder, model));

        component.Find("input").Change("not an email");

        // The field is validated and marked modified by the change itself, no submit needed.
        Assert.IsTrue(editContext.IsModified(editContext.Field(nameof(BitTextFieldTestModel.Value))));
        Assert.IsTrue(editContext.GetValidationMessages().Any());
        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));

        component.Find("input").Change("ada@bit.com");

        Assert.IsFalse(editContext.GetValidationMessages().Any());
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public async Task NoValidateShouldKeepTheInputOutOfTheEditContext()
    {
        var model = new BitTextFieldTestModel();
        var editContext = new EditContext(model);
        editContext.EnableDataAnnotationsValidation(Context.Services);

        var component = RenderInContext(editContext, builder => AddBoundTextField(builder, model, noValidate: true));

        component.Find("input").Change("not an email");

        // The value is still bound; only the EditContext hears nothing of it, and a validation of the whole form
        // leaves the input unmarked as well.
        Assert.AreEqual("not an email", model.Value);
        Assert.IsFalse(editContext.IsModified());

        // Awaited, so that what the validation throws fails the test rather than being dropped with the task, and so
        // that the assertions never run ahead of a validation the dispatcher had to queue.
        await component.InvokeAsync(() => editContext.Validate());

        Assert.IsTrue(editContext.GetValidationMessages().Any());
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void ChangingTheEditContextShouldMoveTheInputToTheNewOne()
    {
        var model = new BitTimePickerTestModel();
        var first = new EditContext(model);
        var second = new EditContext(model);

        var component = RenderInContext(first, builder => AddBoundTimePicker(builder, model));

        component.Find(".bit-tpc-inp").Input("nonsense");

        Assert.IsTrue(first.GetValidationMessages().Any());

        // An input moved under another form takes its validation along to that form's EditContext, the way an input
        // element moved to another form submits with that one, rather than throw: the message of its failed parse is
        // taken out of the form it left...
        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, second);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundTimePicker(builder, model)));
        });

        Assert.IsFalse(first.GetValidationMessages().Any());

        // ...and the next failed parse is reported to the form it is in now.
        component.Find(".bit-tpc-inp").Input("still nonsense");

        Assert.IsFalse(first.GetValidationMessages().Any());
        CollectionAssert.AreEqual(new[] { "The Time field is not valid." }, second.GetValidationMessages().ToArray());
    }

    [TestMethod]
    public async Task ChangingTheEditContextAndItsModelShouldValidateTheNewModel()
    {
        var firstModel = new BitTextFieldTestModel();
        var first = new EditContext(firstModel);
        first.EnableDataAnnotationsValidation(Context.Services);

        var component = RenderInContext(first, builder => AddBoundTextField(builder, firstModel));

        var secondModel = new BitTextFieldTestModel();
        var second = new EditContext(secondModel);
        second.EnableDataAnnotationsValidation(Context.Services);

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, second);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundTextField(builder, secondModel)));
        });

        // The field is the new model's, so what the new form says of that model is what the input shows...
        await component.InvokeAsync(() => second.Validate());

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));

        // ...and a change is reported on the new model's field, never the old one's.
        component.Find("input").Change("ada@bit.com");

        Assert.AreEqual("ada@bit.com", secondModel.Value);
        Assert.IsTrue(second.IsModified(second.Field(nameof(BitTextFieldTestModel.Value))));
        Assert.IsFalse(second.IsModified(new FieldIdentifier(firstModel, nameof(BitTextFieldTestModel.Value))));
        Assert.IsFalse(second.GetValidationMessages().Any());
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void LeavingTheEditContextShouldTakeItsVerdictOff()
    {
        var model = new BitTextFieldTestModel();
        var editContext = new EditContext(model);
        editContext.EnableDataAnnotationsValidation(Context.Services);

        var component = RenderInContext(editContext, builder => AddBoundTextField(builder, model));

        component.Find("input").Change("not an email");

        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsTrue(component.Find(".bit-tfl").ClassList.Contains("invalid"));
        Assert.AreEqual("true", component.Find("input").GetAttribute("aria-invalid"));

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, (EditContext?)null);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundTextField(builder, model)));
        });

        // Out of every form nothing validates the input, so what the form it left said of it is taken off with it.
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find(".bit-tfl").ClassList.Contains("invalid"));
        Assert.IsFalse(component.Find("input").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void AFailedParseShouldKeepTheTypedTextAndAddAMessageToTheField()
    {
        var model = new BitTimePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundTimePicker(builder, model));

        component.Find(".bit-tpc-inp").Input("nonsense");

        // The rejected text stays on the input rather than being replaced by the value that did not come of it,
        // the field is marked modified and the message names the field after the model.
        Assert.IsNull(model.Time);
        Assert.AreEqual("nonsense", component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.IsTrue(editContext.IsModified(editContext.Field(nameof(BitTimePickerTestModel.Time))));
        CollectionAssert.AreEqual(new[] { "The Time field is not valid." }, editContext.GetValidationMessages().ToArray());
        Assert.IsTrue(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
        Assert.AreEqual("true", component.Find(".bit-tpc-inp").GetAttribute("aria-invalid"));

        // A parse that succeeds takes the message away again.
        component.Find(".bit-tpc-inp").Input("10:30");

        Assert.AreEqual(new TimeSpan(10, 30, 0), model.Time);
        Assert.IsFalse(editContext.GetValidationMessages().Any());
        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void TheDisplayNameShouldNameTheFieldInTheParsingMessage()
    {
        var model = new BitTimePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundTimePicker(builder, model, displayName: "Start"));

        component.Find(".bit-tpc-inp").Input("nonsense");

        CollectionAssert.AreEqual(new[] { "The Start field is not valid." }, editContext.GetValidationMessages().ToArray());
    }

    [TestMethod]
    public void NoValidateShouldDropTheParsingMessage()
    {
        var model = new BitTimePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundTimePicker(builder, model, noValidate: true));

        component.Find(".bit-tpc-inp").Input("nonsense");

        // Nothing is parsed into the value, and nothing is said about it either.
        Assert.IsNull(model.Time);
        Assert.IsFalse(editContext.GetValidationMessages().Any());
        Assert.IsFalse(editContext.IsModified());
        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));
        Assert.IsFalse(component.Find(".bit-tpc-inp").HasAttribute("aria-invalid"));
    }

    [TestMethod]
    public void AFailedParseOfAnInputBoundToNothingShouldReportNothingToTheForm()
    {
        var model = new BitTimePickerTestModel();
        var editContext = new EditContext(model);
        TimeSpan? changed = null;

        var component = RenderInContext(editContext, builder =>
        {
            builder.OpenComponent<BitTimePicker>(0);
            builder.AddAttribute(1, nameof(BitTimePicker.AllowTextInput), true);
            builder.AddAttribute(2, nameof(BitTimePicker.Culture), CultureInfo.InvariantCulture);
            builder.AddAttribute(3, nameof(BitTimePicker.OnChange), EventCallback.Factory.Create<TimeSpan?>(this, v => changed = v));
            builder.CloseComponent();
        });

        // An input bound to nothing has no field the message could be held under, so the form is told nothing
        // rather than handed a field it cannot even look up; the text is still kept on the input.
        component.Find(".bit-tpc-inp").Input("nonsense");

        Assert.AreEqual("nonsense", component.Find(".bit-tpc-inp").GetAttribute("value"));
        Assert.IsFalse(editContext.GetValidationMessages().Any());
        Assert.IsFalse(editContext.IsModified());
        Assert.IsFalse(component.Find(".bit-tpc").ClassList.Contains("bit-inv"));

        // ... and a value that does parse is still taken and reported.
        component.Find(".bit-tpc-inp").Input("10:30");

        Assert.AreEqual(new TimeSpan(10, 30, 0), changed);
    }

    [TestMethod]
    public void AModelSwappedForACopyShouldKeepTheRejectedTextAndItsMessage()
    {
        var model = new BitNumberFieldTestModel { Value = 7 };
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundNumberField(builder, model));

        component.Find("input").Change(new ChangeEventArgs { Value = "12a" });

        Assert.AreEqual("12a", component.Find("input").GetAttribute("value"));
        Assert.IsTrue(editContext.GetValidationMessages().Any());

        // The app replaces its model with a copy holding the same value (a record copied with `with`, a DTO fetched
        // again): it is still the field the user is typing into, so the rejected text stays and the form goes on
        // refusing it - now for the field of the new model.
        var copy = new BitNumberFieldTestModel { Value = model.Value };

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundNumberField(builder, copy)));
        });

        Assert.AreEqual("12a", component.Find("input").GetAttribute("value"));
        Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(copy, nameof(BitNumberFieldTestModel.Value))).Any());
        Assert.IsFalse(editContext.GetValidationMessages(new FieldIdentifier(model, nameof(BitNumberFieldTestModel.Value))).Any());
        Assert.IsTrue(component.Find(".bit-nfl").ClassList.Contains("bit-inv"));

        // A model the app moved to another value takes the field back, as a value set from outside does.
        var other = new BitNumberFieldTestModel { Value = 9 };

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundNumberField(builder, other)));
        });

        Assert.AreEqual("9", component.Find("input").GetAttribute("value"));
        Assert.IsFalse(editContext.GetValidationMessages().Any());
    }

    [TestMethod]
    public void ADatePickerWhoseModelIsSwappedForACopyShouldKeepItsParsingMessage()
    {
        var model = new BitDatePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundDatePicker(builder, model));

        component.Find(".bit-dtp-inp").Input("not a date");

        Assert.IsTrue(editContext.GetValidationMessages().Any());

        var copy = new BitDatePickerTestModel { Value = model.Value };

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundDatePicker(builder, copy)));
        });

        // The form still refuses the text the picker shows, rather than validate the old date behind it.
        Assert.AreEqual("not a date", component.Find(".bit-dtp-inp").GetAttribute("value"));
        Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(copy, nameof(BitDatePickerTestModel.Value))).Any());
        Assert.IsTrue(component.Find(".bit-dtp").ClassList.Contains("bit-inv"));
    }

    [TestMethod]
    public void AValueExpressionWhoseOwnerBecomesNullShouldNotThrow()
    {
        var log = TestMisuseLog.AddTo(Services);
        var holder = new ModelHolder { Current = new BitTextFieldTestModel { Value = "a@b.com" } };
        var editContext = new EditContext(holder);

        void AddField(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            builder.OpenComponent<BitTextField>(0);
            builder.AddAttribute(1, nameof(BitTextField.Value), holder.Current?.Value);
            builder.AddAttribute(2, nameof(BitTextField.ValueChanged), EventCallback.Factory.Create<string?>(this, v => { if (holder.Current is not null) holder.Current.Value = v; }));
            builder.AddAttribute(3, nameof(BitTextField.ValueExpression), (Expression<Func<string?>>)(() => holder.Current!.Value));
            builder.CloseComponent();
        }

        var component = RenderInContext(editContext, AddField);

        holder.Current = null;

        // The owner of the bound member is null on this pass, so the field cannot be identified: the input goes on with
        // the one it had and says so once, rather than throw out of its parameters pass.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddField(builder)));
        });
        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddField(builder)));
        });

        Assert.IsNotNull(component.Find(".bit-tfl"));
        Assert.AreEqual(1, log.Warnings.Count(w => w.Contains("cannot be identified", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task AnInputTakenAwayShouldTakeItsParsingMessageOutOfTheForm()
    {
        var model = new BitTimePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundTimePicker(builder, model));

        component.Find(".bit-tpc-inp").Input("nonsense");

        Assert.IsFalse(await component.InvokeAsync(() => editContext.Validate()));

        // The input is no longer rendered: the form must not go on refusing a text nothing shows any more.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(_ => { }));
        });

        Assert.IsFalse(editContext.GetValidationMessages().Any());
        Assert.IsTrue(await component.InvokeAsync(() => editContext.Validate()));
    }

    [TestMethod]
    public void TurningNoValidateOnShouldTakeTheParsingMessageOutOfTheForm()
    {
        var model = new BitTimePickerTestModel();
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddBoundTimePicker(builder, model));

        component.Find(".bit-tpc-inp").Input("nonsense");

        Assert.IsTrue(editContext.GetValidationMessages().Any());

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundTimePicker(builder, model, noValidate: true)));
        });

        Assert.IsFalse(editContext.GetValidationMessages().Any());
    }

    [TestMethod]
    public void NullValuesOfTheInputParametersShouldReadAsTheirDefaults()
    {
        // A DynamicComponent hands a null on as it is, which an unboxing cast of a bool or of a value type TValue
        // would throw on.
        var component = RenderComponent<DynamicComponent>(parameters =>
        {
            parameters.Add(p => p.Type, typeof(BitNumberField<int>));
            parameters.Add(p => p.Parameters, new Dictionary<string, object?>
            {
                [nameof(BitNumberField<int>.Value)] = null,
                [nameof(BitNumberField<int>.DefaultValue)] = null,
                [nameof(BitNumberField<int>.NoValidate)] = null,
                [nameof(BitNumberField<int>.ReadOnly)] = null,
                [nameof(BitNumberField<int>.Required)] = null,
                [nameof(BitNumberField<int>.OnChange)] = null,
                [nameof(BitNumberField<int>.ValueChanged)] = null,
            });
        });

        var field = component.FindComponent<BitNumberField<int>>().Instance;

        Assert.AreEqual(0, field.Value);
        Assert.IsFalse(field.ReadOnly);
        Assert.IsFalse(field.Required);
        Assert.IsFalse(field.NoValidate);
    }

    [TestMethod]
    public void AFieldBoundThroughANestedOrIndexedPathShouldBeIdentifiedOnItsOwner()
    {
        var holder = new NestedModelHolder { Inner = new NestedModel { Line = new BitNumberFieldTestModel { Value = 1 } } };
        var lines = new List<BitNumberFieldTestModel> { new() { Value = 2 } };
        var array = new[] { new BitNumberFieldTestModel { Value = 3 } };
        var index = 0;
        var editContext = new EditContext(holder);

        void Content(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
        {
            AddNumberFieldBoundTo(builder, () => holder.Inner.Line.Value);
            AddNumberFieldBoundTo(builder, () => lines[index].Value);
            AddNumberFieldBoundTo(builder, () => array[index].Value);
        }

        var component = RenderInContext(editContext, Content);

        for (var i = 0; i < 3; i++)
        {
            component.FindAll("input")[i].Change(new ChangeEventArgs { Value = "12a" });
        }

        // The owner of each member is read off the binding - a property of a property, a list's indexer, an array's
        // element - so each message is held under the model the input actually edits.
        Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(holder.Inner.Line, nameof(BitNumberFieldTestModel.Value))).Any());
        Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(lines[0], nameof(BitNumberFieldTestModel.Value))).Any());
        Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(array[0], nameof(BitNumberFieldTestModel.Value))).Any());

        // ... and read again on the next pass: a nested model the app replaced with a copy takes the message along.
        var previous = holder.Inner.Line;
        holder.Inner.Line = new BitNumberFieldTestModel { Value = previous.Value };

        component.Render(parameters =>
        {
            parameters.Add(p => p.Value, editContext);
            parameters.Add(p => p.ChildContent, (RenderFragment)(builder => Content(builder)));
        });

        Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(holder.Inner.Line, nameof(BitNumberFieldTestModel.Value))).Any());
        Assert.IsFalse(editContext.GetValidationMessages(new FieldIdentifier(previous, nameof(BitNumberFieldTestModel.Value))).Any());
    }

    [TestMethod]
    public void TurningNoValidateOnAndOffShouldNotKeepTheRejectedTextWithoutItsMessage()
    {
        var model = new BitNumberFieldTestModel { Value = 5 };
        var editContext = new EditContext(model);

        var component = RenderInContext(editContext, builder => AddNumberFieldBoundTo(builder, () => model.Value));

        component.Find("input").Change(new ChangeEventArgs { Value = "12a" });

        Assert.AreEqual("12a", component.Find("input").GetAttribute("value"));

        foreach (var noValidate in new[] { true, false })
        {
            component.Render(parameters =>
            {
                parameters.Add(p => p.Value, editContext);
                parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddNumberFieldBoundTo(builder, () => model.Value, noValidate)));
            });
        }

        // The rejected text went with its message while nothing was validated: the input shows the value the form
        // would submit, rather than text the form no longer refuses.
        Assert.AreEqual("5", component.Find("input").GetAttribute("value"));
        Assert.IsFalse(editContext.GetValidationMessages().Any());
    }

    [TestMethod]
    public void MovingTheParsingMessageToACopyOfTheModelShouldNotNotifyTheForm()
    {
        var model = new BitNumberFieldTestModel { Value = 7 };
        var editContext = new EditContext(model);
        var notifications = 0;

        var component = RenderInContext(editContext, builder => AddBoundNumberField(builder, model));

        component.Find("input").Change(new ChangeEventArgs { Value = "12a" });

        editContext.OnValidationStateChanged += (_, _) => notifications++;

        // A page that builds its model on every render and re-renders whenever the validation state changes would
        // never stop rendering if each move of the message were announced: the form holds the same message, so the
        // move is not.
        for (var i = 0; i < 3; i++)
        {
            var copy = new BitNumberFieldTestModel { Value = model.Value };

            component.Render(parameters =>
            {
                parameters.Add(p => p.Value, editContext);
                parameters.Add(p => p.ChildContent, (RenderFragment)(builder => AddBoundNumberField(builder, copy)));
            });

            Assert.IsTrue(editContext.GetValidationMessages(new FieldIdentifier(copy, nameof(BitNumberFieldTestModel.Value))).Any());
        }

        Assert.AreEqual(0, notifications);
        Assert.AreEqual(1, editContext.GetValidationMessages().Count());
        Assert.AreEqual("12a", component.Find("input").GetAttribute("value"));
    }

    private void AddNumberFieldBoundTo(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, Expression<Func<int?>> valueExpression, bool noValidate = false)
    {
        builder.OpenComponent<BitNumberField<int?>>(0);
        builder.AddAttribute(1, nameof(BitNumberField<int?>.Value), valueExpression.Compile()());
        builder.AddAttribute(2, nameof(BitNumberField<int?>.ValueChanged), EventCallback.Factory.Create<int?>(this, _ => { }));
        builder.AddAttribute(3, nameof(BitNumberField<int?>.ValueExpression), valueExpression);
        builder.AddAttribute(4, nameof(BitNumberField<int?>.NoValidate), noValidate);
        builder.CloseComponent();
    }

    private sealed class NestedModelHolder
    {
        public NestedModel Inner { get; set; } = new();
    }

    private sealed class NestedModel
    {
        public BitNumberFieldTestModel Line { get; set; } = new();
    }

    private sealed class ModelHolder
    {
        public BitTextFieldTestModel? Current { get; set; }
    }

    private void AddBoundNumberField(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, BitNumberFieldTestModel model)
    {
        builder.OpenComponent<BitNumberField<int?>>(0);
        builder.AddAttribute(1, nameof(BitNumberField<int?>.Value), model.Value);
        builder.AddAttribute(2, nameof(BitNumberField<int?>.ValueChanged), EventCallback.Factory.Create<int?>(this, v => model.Value = v));
        builder.AddAttribute(3, nameof(BitNumberField<int?>.ValueExpression), (Expression<Func<int?>>)(() => model.Value));
        builder.CloseComponent();
    }

    private void AddBoundDatePicker(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder, BitDatePickerTestModel model)
    {
        builder.OpenComponent<BitDatePicker>(0);
        builder.AddAttribute(1, nameof(BitDatePicker.Value), model.Value);
        builder.AddAttribute(2, nameof(BitDatePicker.ValueChanged), EventCallback.Factory.Create<DateTimeOffset?>(this, v => model.Value = v));
        builder.AddAttribute(3, nameof(BitDatePicker.ValueExpression), (Expression<Func<DateTimeOffset?>>)(() => model.Value));
        builder.AddAttribute(4, nameof(BitDatePicker.AllowTextInput), true);
        builder.AddAttribute(5, nameof(BitDatePicker.Culture), CultureInfo.GetCultureInfo("en-US"));
        builder.CloseComponent();
    }

    [TestMethod]
    public void RequiredAndReadOnlyChangesShouldRebuildTheClasses()
    {
        var component = RenderComponent<BitTextField>(parameters =>
        {
            parameters.Add(p => p.Label, "A label");
        });

        var root = component.Find(".bit-tfl");

        Assert.IsFalse(root.ClassList.Contains("bit-tfl-req"));
        Assert.IsFalse(root.ClassList.Contains("bit-tfl-rdl"));

        // Both are taken out of the parameters before the component's own set sees them, so the base class is the
        // one resetting the classes they decide when they move.
        component.Render(parameters =>
        {
            parameters.Add(p => p.Required, true);
            parameters.Add(p => p.ReadOnly, true);
        });

        root = component.Find(".bit-tfl");

        Assert.IsTrue(root.ClassList.Contains("bit-tfl-req"));
        Assert.IsTrue(root.ClassList.Contains("bit-tfl-rdl"));
        Assert.IsTrue(component.Find("input").HasAttribute("required"));
        Assert.IsTrue(component.Find("input").HasAttribute("readonly"));
    }

    [TestMethod]
    public async Task FocusAsyncShouldFocusTheInputElement()
    {
        var component = RenderComponent<BitTextField>();

        await component.InvokeAsync(() => component.Instance.FocusAsync().AsTask());
        await component.InvokeAsync(() => component.Instance.FocusAsync(true).AsTask());

        Assert.AreEqual(2, Context.JSInterop.Invocations.Count(i => i.Identifier == "Blazor._internal.domWrapper.focus"));
    }

    [TestMethod]
    public async Task DisposeShouldUnsubscribeFromTheEditContext()
    {
        var model = new BitTextFieldTestModel();
        var editContext = new EditContext(model);
        var messages = new ValidationMessageStore(editContext);

        RenderInContext(editContext, builder => AddBoundTextField(builder, model));

        await Context.DisposeComponentsAsync();

        // A disposed input no longer listens, so a validation of the form it sat in reaches no dead component.
        messages.Add(editContext.Field(nameof(BitTextFieldTestModel.Value)), "Invalid");
        editContext.NotifyValidationStateChanged();
    }
}
