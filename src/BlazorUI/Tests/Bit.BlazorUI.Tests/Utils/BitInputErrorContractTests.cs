using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Reflection;
using AngleSharp.Dom;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Bit.BlazorUI.Tests.Utils;

/// <summary>
/// Every input says what is wrong with its value the same way: ErrorMessage is the app's own reason, Invalid the state
/// without one, and ShowValidationMessage the messages of the form in the same place. Whichever it is, the input is marked
/// invalid and described by the text on screen, and only the app's own message is announced as it appears.
/// </summary>
[TestClass]
public class BitInputErrorContractTests : BunitTestContext
{
    private const string Message = "This was refused.";

    // How long to wait for a text that follows its region, on a machine busy with the rest of the suite.
    private static readonly TimeSpan _liveTextTimeout = TimeSpan.FromSeconds(10);

    public static IEnumerable<object[]> InputTypes => BitInputNameContractTests.InputTypes;

    // The ones whose message can be markup of the app's own, which then needs a text for a screen reader.
    public static IEnumerable<object[]> TemplatedInputTypes
        => InputTypes.Where(row => ((Type)row[0]).GetProperty("ErrorMessageAriaLabel") is not null);

    // The ones a BitParams ancestor can hand a message. An ErrorMessage is the reason of one field, so not every Params has it.
    public static IEnumerable<object[]> CascadedInputTypes
        => InputTypes.Where(row => ParamsTypeOf((Type)row[0])?.GetProperty("ErrorMessage") is not null);

    // The error line of the inputs, and the variable its color follows.
    public static IEnumerable<object[]> ErrorLines =>
    [
        ["Bit.BlazorUI/Components/Inputs/Calendar/BitCalendar.scss", ".bit-cal-erm", "--bit-Calendar-invalid-color"],
        ["Bit.BlazorUI/Components/Inputs/CircularTimePicker/BitCircularTimePicker.scss", ".bit-ctp-erm", "--bit-CircularTimePicker-invalid-color"],
        ["Bit.BlazorUI/Components/Inputs/FileUpload/BitFileUpload.scss", ".bit-upl-erm", "--bit-FileUpload-invalid-color"],
        ["Bit.BlazorUI/Components/Inputs/OtpInput/BitOtpInput.scss", ".bit-otp-erm", "--bit-OtpInput-invalid-color"],
        ["Bit.BlazorUI/Components/Inputs/TagsInput/BitTagsInput.scss", ".bit-tgi-erm", "--bit-TagsInput-invalid-color"],
        ["Bit.BlazorUI.Extras.Editors/Components/BlockEditor/BitBlockEditor.scss", ".bit-bke-erm", "--bit-BlockEditor-invalid-color"],
        ["Bit.BlazorUI.Extras/Components/CodeEditor/BitCodeEditor.scss", ".bit-cde-erm", "--bit-CodeEditor-invalid-color"]
    ];

    [TestInitialize]
    public void SetupServices()
    {
        Context.JSInterop.Mode = JSRuntimeMode.Loose;
        Context.Services.AddBitBlazorUIExtrasServices();
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void AnInputShouldTakeWhatIsWrongWithItsValue(Type type)
    {
        foreach (var (name, parameterType) in new[] { ("ErrorMessage", typeof(string)), ("Invalid", typeof(bool)), ("ShowValidationMessage", typeof(bool)) })
        {
            var property = type.GetProperty(name);

            Assert.IsNotNull(property?.GetCustomAttribute<ParameterAttribute>(), $"{type.Name} takes no {name}.");
            Assert.AreEqual(parameterType, property!.PropertyType, $"The {name} of {type.Name} is of another type.");
        }

        // A message can be restyled on its own, under the one name every input gives it.
        Assert.IsNotNull(type.GetProperty("Classes")!.PropertyType.GetProperty("ErrorMessage"), $"{type.Name} has no ErrorMessage class-style part.");
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void AnErrorMessageShouldMarkDescribeAndBeAnnounced(Type type)
    {
        string? message = null;
        var component = RenderInput(type, builder => builder.AddComponentParameter(10, "ErrorMessage", message));

        // Wired for a message, the region is on the page before there is one to announce.
        Assert.IsEmpty(Announced(component));
        AssertAccepted(component, type);
        var regions = component.FindAll("[role=status], [aria-live]").Count;

        message = Message;
        component.Render();

        AssertRefused(component, type);
        AssertDescribedBy(component, type, Message);
        Assert.HasCount(1, Announced(component), $"{type.Name} does not announce its ErrorMessage once.");
        Assert.AreEqual(regions, component.FindAll("[role=status], [aria-live]").Count, $"{type.Name} adds the region together with the text to announce.");

        message = null;
        component.Render();

        AssertAccepted(component, type);
        Assert.IsFalse(component.Markup.Contains(Message), $"{type.Name} keeps a message that was taken back.");
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void InvalidShouldMarkWithoutSayingWhy(Type type)
    {
        var invalid = true;
        var component = RenderInput(type, builder => builder.AddComponentParameter(10, "Invalid", invalid));

        AssertRefused(component, type);

        invalid = false;
        component.Render();

        AssertAccepted(component, type);
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void ShowValidationMessageShouldShowTheMessagesOfTheForm(Type type)
    {
        string? message = null;
        var (component, _) = RenderBound(type, builder =>
        {
            builder.AddComponentParameter(10, "ShowValidationMessage", true);
            builder.AddComponentParameter(11, "ErrorMessage", message);
        });

        AssertRefused(component, type);
        AssertDescribedBy(component, type, Message);

        // A submit validates every field at once, so none of them reads its message out over the others.
        Assert.IsEmpty(Announced(component), $"{type.Name} announces a message of the form.");

        // The app's own reason takes the place, and gives it back.
        message = "The server says no.";
        component.Render();

        AssertDescribedBy(component, type, message);
        Assert.IsFalse(component.Markup.Contains(Message), $"{type.Name} shows the message of the form beside the app's own.");

        message = null;
        component.Render();

        AssertDescribedBy(component, type, Message);
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void TheMessagesOfTheFormShouldOnlyBeShownWhenAskedFor(Type type)
    {
        var (component, _) = RenderBound(type, _ => { });

        AssertRefused(component, type);
        Assert.IsFalse(component.Markup.Contains(Message), $"{type.Name} shows the message of the form without being asked to.");
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void AnInputThatValidatesNothingShouldShowNoMessageOfTheForm(Type type)
    {
        var (component, _) = RenderBound(type, builder =>
        {
            builder.AddComponentParameter(10, "NoValidate", true);
            builder.AddComponentParameter(11, "ShowValidationMessage", true);
        });

        AssertAccepted(component, type);
        Assert.IsFalse(component.Markup.Contains(Message), $"{type.Name} shows a message with NoValidate set.");
    }

    [TestMethod]
    [DynamicData(nameof(TemplatedInputTypes))]
    public void ATemplateShouldBeAnnouncedThroughItsAriaLabel(Type type)
    {
        string? label = null;
        RenderFragment? template = builder => builder.AddMarkupContent(0, "<i class=\"refused-icon\"></i>");
        var component = RenderInput(type, builder =>
        {
            builder.AddComponentParameter(10, "ErrorMessage", "the plain text");
            builder.AddComponentParameter(11, "ErrorMessageTemplate", template);
            builder.AddComponentParameter(12, "ErrorMessageAriaLabel", label);
        });

        Assert.HasCount(1, component.FindAll(".refused-icon"));
        Assert.IsFalse(component.Markup.Contains("the plain text"), $"{type.Name} shows the plain message beside the template.");
        AssertRefused(component, type);

        // The region cannot read markup, so it says that much rather than nothing. A blank label is no label.
        foreach (var blank in new[] { null, "  " })
        {
            label = blank;
            component.Render();
            Assert.HasCount(1, Announced(component, "Invalid input"), $"{type.Name} stays silent about a template.");
        }

        label = Message;
        component.Render();

        Assert.HasCount(1, Announced(component), $"{type.Name} does not announce the label of a template.");
        AssertDescribedBy(component, type, Message);

        // A plain message is its own text again once the template goes.
        template = null;
        component.Render();

        Assert.HasCount(1, Announced(component, "the plain text"));
        AssertDescribedBy(component, type, "the plain text");
        Assert.IsFalse(component.Markup.Contains(Message), $"{type.Name} keeps the label of a template that is gone.");
    }

    [TestMethod]
    [DynamicData(nameof(TemplatedInputTypes))]
    public void InvalidShouldOnlyBeAnnouncedWithAnAriaLabel(Type type)
    {
        string? label = null;
        var component = RenderInput(type, builder =>
        {
            builder.AddComponentParameter(10, "Invalid", true);
            builder.AddComponentParameter(11, "ErrorMessageAriaLabel", label);
        });

        Assert.IsEmpty(Announced(component, "Invalid input"));

        label = Message;
        component.Render();

        Assert.HasCount(1, Announced(component), $"{type.Name} does not announce the label of its Invalid state.");
        AssertDescribedBy(component, type, Message);
    }

    [TestMethod]
    [DynamicData(nameof(InputTypes))]
    public void TheErrorMessageShouldTakeItsClassStyles(Type type)
    {
        var classesType = type.GetProperty("Classes")!.PropertyType;
        var stylesType = type.GetProperty("Styles")!.PropertyType;
        // The ErrorMessage part of a file input is the message of one file.
        var parts = new[] { "ErrorMessage", "ErrorMessageContainer" }
            .Where(p => classesType.GetProperty(p) is not null && (type != typeof(BitFileInput) || p is "ErrorMessageContainer"))
            .ToArray();

        var classes = Activator.CreateInstance(classesType)!;
        var styles = Activator.CreateInstance(stylesType)!;
        foreach (var part in parts)
        {
            classesType.GetProperty(part)!.SetValue(classes, $"my-{part}");
            stylesType.GetProperty(part)!.SetValue(styles, $"--my: {part}");
        }

        var component = RenderInput(type, builder =>
        {
            builder.AddComponentParameter(10, "ErrorMessage", Message);
            builder.AddComponentParameter(11, "Classes", classes);
            builder.AddComponentParameter(12, "Styles", styles);
        });

        foreach (var part in parts)
        {
            var element = component.FindAll($".my-{part}").Single();

            Assert.AreEqual(Message, element.TextContent.Trim());
            StringAssert.Contains(element.GetAttribute("style"), $"--my: {part}");
        }
    }

    [TestMethod]
    [DynamicData(nameof(CascadedInputTypes))]
    public void ACascadedMessageShouldMarkDescribeAndBeAnnounced(Type type)
    {
        var component = RenderCascaded(type, [("ErrorMessage", Message)], _ => { });

        AssertRefused(component, type);
        AssertDescribedBy(component, type, Message);
        component.WaitForAssertion(() => Assert.HasCount(1, Announced(component), $"{type.Name} does not announce a cascaded ErrorMessage once."), _liveTextTimeout);

        // What the input says for itself wins.
        component = RenderCascaded(type, [("ErrorMessage", "the cascaded one")], builder => builder.AddComponentParameter(10, "ErrorMessage", Message));

        AssertDescribedBy(component, type, Message);
        Assert.IsFalse(component.Markup.Contains("the cascaded one"), $"{type.Name} takes a cascaded ErrorMessage over its own.");
    }

    [TestMethod]
    [DynamicData(nameof(CascadedInputTypes))]
    public void ACascadedMessageShouldHaveItsRegionBeforeItIsAnnounced(Type type)
    {
        // Nothing written by the markup says that a message may come: the params hold a null for now, or nothing at all.
        foreach (var cascaded in new List<(string Name, object? Value)>[] { [("ErrorMessage", null)], [] })
        {
            var component = RenderCascaded(type, cascaded, _ => { });
            var regions = CountRegions(component);

            Assert.AreEqual(CountRegions(RenderInput(type, _ => { })), regions, $"A plain {type.Name} carries an empty region under a BitParams.");

            // What every render leaves on the page, which is what a screen reader gets to see of it.
            var renders = new List<(int Regions, int Announced)>();
            component.OnMarkupUpdated += (_, _) => renders.Add((CountRegions(component), Announced(component).Length));

            cascaded.Clear();
            cascaded.Add(("ErrorMessage", Message));
            component.Render();

            component.WaitForAssertion(() => Assert.HasCount(1, Announced(component), $"{type.Name} does not announce a cascaded ErrorMessage."), _liveTextTimeout);

            var arrival = renders.FindIndex(r => r.Announced > 0);
            Assert.AreEqual(arrival > 0 ? renders[arrival - 1].Regions : regions, renders[arrival].Regions, $"{type.Name} adds the region together with the text to announce.");

            // Once there the region stays, so the next message is said at once.
            regions = CountRegions(component);
            cascaded[0] = ("ErrorMessage", null);
            component.Render();
            Assert.IsEmpty(Announced(component));
            Assert.AreEqual(regions, CountRegions(component));

            cascaded[0] = ("ErrorMessage", Message);
            component.Render();
            Assert.HasCount(1, Announced(component));
            Assert.AreEqual(regions, CountRegions(component));
        }
    }

    [TestMethod]
    [DynamicData(nameof(CascadedInputTypes))]
    public void ACascadedAriaLabelShouldHaveItsRegionBeforeItIsAnnounced(Type type)
    {
        if (type.GetProperty("ErrorMessageAriaLabel") is null) return;

        var invalid = false;
        var component = RenderCascaded(type, [("ErrorMessageAriaLabel", Message)], builder => builder.AddComponentParameter(10, "Invalid", invalid));

        Assert.IsEmpty(Announced(component));
        var regions = component.FindAll("[role=status], [aria-live]").Count;

        invalid = true;
        component.Render();

        Assert.HasCount(1, Announced(component), $"{type.Name} does not announce a cascaded ErrorMessageAriaLabel.");
        Assert.AreEqual(regions, component.FindAll("[role=status], [aria-live]").Count, $"{type.Name} adds the region together with the text to announce.");
    }

    [TestMethod]
    [DynamicData(nameof(ErrorLines))]
    public void TheErrorLineShouldFollowTheInvalidColorAsText(string path, string selector, string variable)
    {
        var stylesheet = SourceFiles.ReadStylesheet(path.Split('/'));

        // The one variable of the invalid look, and with it unset the error color made for a text on the page.
        StringAssert.Contains(SourceFiles.GetScssDeclarations(stylesheet, $"\n{selector} {{"), $"color: var({variable}, #{{$clr-err-fg}});");
    }

    private static int CountRegions(IRenderedComponent<IComponent> component) => component.FindAll("[role=status], [aria-live]").Count;

    private static void AssertRefused(IRenderedComponent<IComponent> component, Type type)
    {
        Assert.IsNotEmpty(component.FindAll(".bit-inv"), $"{type.Name} is not drawn invalid.");
        Assert.IsNotEmpty(component.FindAll("[aria-invalid=true]"), $"{type.Name} is not marked aria-invalid.");
    }

    private static void AssertAccepted(IRenderedComponent<IComponent> component, Type type)
    {
        Assert.IsEmpty(component.FindAll(".bit-inv"), $"{type.Name} is drawn invalid with nothing wrong.");
        Assert.IsEmpty(component.FindAll("[aria-invalid=true]"), $"{type.Name} is marked aria-invalid with nothing wrong.");
    }

    // Some element of the input names, through aria-describedby, one holding the text. Every id it names is on the page.
    private static void AssertDescribedBy(IRenderedComponent<IComponent> component, Type type, string text)
    {
        var descriptions = component.FindAll("[aria-describedby]")
                                    .SelectMany(e => e.GetAttribute("aria-describedby")!.Split(' ', StringSplitOptions.RemoveEmptyEntries))
                                    .Distinct()
                                    .Select(id => (Id: id, Elements: component.FindAll($"[id='{id}']")))
                                    .ToArray();

        foreach (var (id, elements) in descriptions) Assert.HasCount(1, elements, $"{type.Name} is described by {id}, which is not on the page once.");

        Assert.IsTrue(descriptions.Any(d => d.Elements[0].TextContent.Trim() == text), $"{type.Name} is not described by \"{text}\".");
    }

    // Some regions end a text in a character nobody hears, so the same one said twice is a change.
    private static IElement[] Announced(IRenderedComponent<IComponent> component, string text = Message)
        => [.. component.FindAll("[role=status], [role=alert], [aria-live]").Where(e => e.TextContent.Trim('\u200B', '\u00A0', ' ', '\r', '\n') == text)];

    private IRenderedComponent<IComponent> RenderInput(Type type, Action<RenderTreeBuilder> parameters)
        => RenderHost(type, null, parameters);

    // The input bound to a field the form holds a message about.
    private (IRenderedComponent<IComponent> Component, EditContext EditContext) RenderBound(Type type, Action<RenderTreeBuilder> parameters)
    {
        var valueType = type.GetProperty("Value")!.PropertyType;
        var model = Activator.CreateInstance(typeof(Model<>).MakeGenericType(valueType))!;
        var expression = Expression.Lambda(Expression.Property(Expression.Constant(model), "Value"));
        var editContext = new EditContext(model);
        var store = new ValidationMessageStore(editContext);

        var component = RenderHost(type, editContext, builder =>
        {
            builder.AddComponentParameter(20, "ValueExpression", expression);
            parameters(builder);
        });

        component.InvokeAsync(() =>
        {
            store.Add(new FieldIdentifier(model, "Value"), Message);
            editContext.NotifyValidationStateChanged();
        }).GetAwaiter().GetResult();

        return (component, editContext);
    }

    private static Type? ParamsTypeOf(Type type)
    {
        var name = type.Name.Split('`')[0] + "Params";

        // A generic input may have one of its type and a general one for every type, which the former then carries on from.
        var found = type.Assembly.GetExportedTypes().Where(t => t.Name.Split('`')[0] == name).MaxBy(t => t.GetGenericArguments().Length);

        return found?.IsGenericTypeDefinition is true ? found.MakeGenericType(type.GetGenericArguments()[..found.GetGenericArguments().Length]) : found;
    }

    private IRenderedComponent<IComponent> RenderCascaded(Type type, IReadOnlyList<(string Name, object? Value)> cascaded, Action<RenderTreeBuilder> parameters)
    {
        var paramsType = ParamsTypeOf(type)!;

        return RenderComponent<Host>(p => p.Add(h => h.Content, builder =>
        {
            // Made again on every render, as a page writing them in its markup does.
            var values = (IBitComponentParams)Activator.CreateInstance(paramsType)!;
            foreach (var (name, value) in cascaded) paramsType.GetProperty(name)!.SetValue(values, value);

            builder.OpenComponent<BitParams>(0);
            builder.AddComponentParameter(1, nameof(BitParams.Parameters), new List<IBitComponentParams> { values });
            builder.AddComponentParameter(2, nameof(BitParams.ChildContent), (RenderFragment)(content =>
            {
                content.OpenComponent(0, type);
                foreach (var (name, value) in BitInputNameContractTests.ParametersOf(type)) content.AddComponentParameter(1, name, value);
                parameters(content);
                content.CloseComponent();
            }));
            builder.CloseComponent();
        }));
    }

    private IRenderedComponent<IComponent> RenderHost(Type type, EditContext? editContext, Action<RenderTreeBuilder> parameters)
    {
        return RenderComponent<Host>(p => p.Add(h => h.EditContext, editContext).Add(h => h.Content, builder =>
        {
            builder.OpenComponent(0, type);
            foreach (var (name, value) in BitInputNameContractTests.ParametersOf(type)) builder.AddComponentParameter(1, name, value);
            parameters(builder);
            builder.CloseComponent();
        }));
    }

    // Renders the content again on every Render() of its own, so a test changes a captured value to change a parameter.
    private sealed class Host : ComponentBase
    {
        [Parameter] public EditContext? EditContext { get; set; }

        [Parameter] public RenderFragment? Content { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<CascadingValue<EditContext?>>(0);
            builder.AddComponentParameter(1, nameof(CascadingValue<EditContext?>.Value), EditContext);
            builder.AddComponentParameter(2, nameof(CascadingValue<EditContext?>.ChildContent), Content);
            builder.CloseComponent();
        }
    }

    private sealed class Model<T>
    {
        public T? Value { get; set; }
    }
}
