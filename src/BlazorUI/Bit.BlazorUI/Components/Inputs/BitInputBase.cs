using System.Reflection;
using System.Linq.Expressions;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Components.Forms;

namespace Bit.BlazorUI;

/// <summary>
/// A base class for bit BlazorUI input components. This base class automatically
/// integrates with an <see cref="Microsoft.AspNetCore.Components.Forms.EditContext"/>, which must be supplied
/// as a cascading parameter.
/// </summary>
public abstract class BitInputBase<TValue> : BitComponentBase
{
    protected bool ValueHasBeenSet;
    protected bool DefaultValueHasBeenSet;



    private TValue? value;
    private bool? valueInvalid;



    private bool _parsingFailed;
    private bool _isUnderlyingTypeNullable;
    private bool _hasInitializedParameters;
    private bool _previousParsingAttemptFailed;
    private string? _incomingValueBeforeParsing;
    private ValidationMessageStore? _parsingValidationMessages;
    // Whether the store above holds the message of a failed parse the form has to be told is gone once it is taken out.
    private bool _holdsParsingMessage;
    private bool _reportedUnreadableBinding;
    private readonly EventHandler<ValidationStateChangedEventArgs> _validationStateChangedHandler;

    // Whether InputHtmlAttributes is a copy of the app's dictionary that the aria-invalid of a failed validation was
    // added to, which is then the one aria-invalid taken off again once the field is valid.
    private bool _hasAddedAriaInvalid;

    // The classes the cascading EditContext gives the field (UpdateFieldCssClass), as last read.
    private string? _fieldCssClass;

    // The messages the cascading EditContext holds for the field (FieldValidationMessage), as last read.
    private string? _fieldValidationMessage;

    // Set where something the input draws from the validation state changes - whether it is invalid, its message, its
    // field classes, the aria-invalid it adds - so a change of the validation state renders only the inputs it reached
    // (OnValidateStateChanged).
    private bool _validationStateMoved;

    // What an input that arrives at its value on its own (PublishValueAsync) last wrote into the Value or was last
    // handed from outside, which is how a value the app pushed in is told apart from the one the binding hands back.
    private TValue? _knownValue;
    // What PublishValueAsync last arrived at, which is what a value bound one way - and so never written - moved from.
    private TValue? _publishedValue;
    // Counts the publications that moved the value, so one still awaiting the app's ValueChanged when a newer one went
    // out reports nothing more: its value is no longer the input's.
    private int _publishVersion;

    // Whether the text of the live region is held back until the region is on the page (HoldLiveText), and whether the
    // wait for it has started.
    private bool _liveTextHeld;
    private bool _liveTextReleasing;

    // How many commits are still waiting on the ValueChanged and OnChange of the app, and the value the last one of them
    // to finish reported: a value is only ever left unreported once every commit has settled on it, since the handlers
    // of an app can finish in another order than the commits started (see SetCurrentValueAsStringAsync).
    private int _runningCommits;
    private TValue? _settledValue;

    // The parameters of this class are taken out of the ParameterView below before it reaches
    // BitComponentBase, so the set that BitComponentBase tracks never sees them, and the one the source
    // generator writes only ever holds the parameters that the component itself declares. A cascade filling
    // in what a consumer left unset therefore has no way of telling the two apart without this third set,
    // and would overwrite a ReadOnly or a Required that was written on the component by hand.
    private BitInputBaseParameter _assignedInputParameters;

    private static BitInputBaseParameter AssignedInputParameterOf(string name) => name switch
    {
        nameof(DefaultValue) => BitInputBaseParameter.DefaultValue,
        nameof(DisplayName) => BitInputBaseParameter.DisplayName,
        nameof(InputHtmlAttributes) => BitInputBaseParameter.InputHtmlAttributes,
        nameof(Name) => BitInputBaseParameter.Name,
        nameof(NoValidate) => BitInputBaseParameter.NoValidate,
        nameof(OnChange) => BitInputBaseParameter.OnChange,
        nameof(ReadOnly) => BitInputBaseParameter.ReadOnly,
        nameof(Required) => BitInputBaseParameter.Required,
        nameof(Value) => BitInputBaseParameter.Value,
        nameof(ValueChanged) => BitInputBaseParameter.ValueChanged,
        nameof(ValueExpression) => BitInputBaseParameter.ValueExpression,
        _ => BitInputBaseParameter.None
    };



    protected event EventHandler OnValueChanged = default!;



    protected BitInputBase()
    {
        _validationStateChangedHandler = OnValidateStateChanged;
    }



    [CascadingParameter] private EditContext? CascadedEditContext { get; set; }

    // Where a binding the input cannot identify a field of is reported (BitDiagnostics.ReportMisuse).
    [Inject] private IServiceProvider? _inputBaseServices { get; set; }



    /// <summary>
    /// The default value of the input to be used in uncontrolled mode (i.e. when the Value is not bound),
    /// typically used alongside the <see cref="OnChange"/> callback.
    /// </summary>
    [Parameter] public TValue? DefaultValue { get; set; }

    /// <summary>
    /// Gets or sets the display name for this field.
    /// This value is used when generating error messages when the input value fails to parse correctly.
    /// </summary>
    [Parameter] public string? DisplayName { get; set; }

    /// <summary>
    /// Gets or sets a collection of additional attributes that will be applied to the created element.
    /// </summary>
    [Parameter] public Dictionary<string, object>? InputHtmlAttributes { get; set; }

    /// <summary>
    /// Gets or sets the name of the element.
    /// Allows access by name from the associated form.
    /// </summary>
    [Parameter] public string? Name { get; set; }

    /// <summary>
    /// Disables the validation of the input.
    /// </summary>
    [Parameter] public bool NoValidate { get; set; }

    /// <summary>
    /// Callback for when the input value changes.
    /// </summary>
    [Parameter] public EventCallback<TValue?> OnChange { get; set; }

    /// <summary>
    /// Makes the input read-only.
    /// </summary>
    [Parameter] public bool ReadOnly { get; set; }

    /// <summary>
    /// Makes the input required.
    /// </summary>
    [Parameter] public bool Required { get; set; }

    /// <summary>
    /// Gets or sets the value of the input. This should be used with two-way binding.
    /// </summary>
    /// <example>
    /// @bind-Value="model.PropertyName"
    /// </example>
    [Parameter]
    public TValue? Value
    {
        get => value;
        set
        {
            if (EqualityComparer<TValue>.Default.Equals(value, Value)) return;

            this.value = value;

            OnValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    /// <summary>
    /// Gets or sets a callback that updates the bound value.
    /// </summary>
    [Parameter] public EventCallback<TValue> ValueChanged { get; set; }

    /// <summary>
    /// Gets or sets an expression that identifies the bound value.
    /// </summary>
    [Parameter] public Expression<Func<TValue>>? ValueExpression { get; set; }



    /// <summary>
    /// The ElementReference of the input element.
    /// </summary>
    public ElementReference InputElement { get; internal set; }

    /// <summary>
    /// Gives focus to the input element.
    /// </summary>
    /// <remarks>
    /// Virtual so that an input whose value travels through an element the user never sees - a hidden field
    /// standing in for a widget that is operated somewhere else entirely - can point the focus at the part
    /// that is actually on the screen.
    /// </remarks>
    public virtual ValueTask FocusAsync() => InputElement.FocusAsync();

    /// <summary>
    /// Gives focus to the input element.
    /// </summary>
    /// <param name="preventScroll">A Boolean value indicating whether or not the browser should scroll
    /// the document to bring the newly-focused element into view. A value of false for preventScroll (the default)
    /// means that the browser will scroll the element into view after focusing it.
    /// If preventScroll is set to true, no scrolling will occur.</param>
    /// <inheritdoc cref="FocusAsync()" path="/remarks"/>
    public virtual ValueTask FocusAsync(bool preventScroll) => InputElement.FocusAsync(preventScroll);

    private protected override bool IsSetByMarkup(string name)
        => (_assignedInputParameters & AssignedInputParameterOf(name)) != BitInputBaseParameter.None || base.IsSetByMarkup(name);



    public override Task SetParametersAsync(ParameterView parameters)
    {
        ValueHasBeenSet = false;
        DefaultValueHasBeenSet = false;

        _assignedInputParameters = BitInputBaseParameter.None;

        // What the input held before this pass, which tells a model swapped for a copy of itself (FollowTheBoundField)
        // apart from one the app moved to another value.
        var valueBeforeThePass = Value;

        var parametersDictionary = TakeParametersDictionary(parameters);

        try
        {
            foreach (var parameter in parametersDictionary)
            {
                switch (parameter.Key)
                {
                    case nameof(NoValidate):
                        _assignedInputParameters |= BitInputBaseParameter.NoValidate;
                        NoValidate = parameter.Value is true;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(DefaultValue):
                        _assignedInputParameters |= BitInputBaseParameter.DefaultValue;
                        DefaultValueHasBeenSet = true;
                        DefaultValue = parameter.Value is TValue defaultValue ? defaultValue : default;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(CascadedEditContext):
                        CascadedEditContext = (EditContext?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(DisplayName):
                        _assignedInputParameters |= BitInputBaseParameter.DisplayName;
                        DisplayName = (string?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(InputHtmlAttributes):
                        _assignedInputParameters |= BitInputBaseParameter.InputHtmlAttributes;
                        InputHtmlAttributes = (Dictionary<string, object>?)parameter.Value;
                        _hasAddedAriaInvalid = false;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Name):
                        _assignedInputParameters |= BitInputBaseParameter.Name;
                        Name = (string?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(OnChange):
                        _assignedInputParameters |= BitInputBaseParameter.OnChange;
                        OnChange = parameter.Value is EventCallback<TValue?> onChange ? onChange : default;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(ReadOnly):
                        _assignedInputParameters |= BitInputBaseParameter.ReadOnly;
                        var readOnly = parameter.Value is true;
                        if (ReadOnly != readOnly) ClassBuilder.Reset();
                        ReadOnly = readOnly;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Required):
                        _assignedInputParameters |= BitInputBaseParameter.Required;
                        var required = parameter.Value is true;
                        if (Required != required) ClassBuilder.Reset();
                        Required = required;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Value):
                        _assignedInputParameters |= BitInputBaseParameter.Value;
                        ValueHasBeenSet = true;
                        Value = parameter.Value is TValue incomingValue ? incomingValue : default;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(ValueChanged):
                        _assignedInputParameters |= BitInputBaseParameter.ValueChanged;
                        ValueChanged = parameter.Value is EventCallback<TValue> valueChanged ? valueChanged : default;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(ValueExpression):
                        _assignedInputParameters |= BitInputBaseParameter.ValueExpression;
                        ValueExpression = (Expression<Func<TValue>>?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;
                }
            }

            if (NoValidate is false)
            {
                if (_hasInitializedParameters is false)
                {
                    // This is the first run
                    // Could put this logic in OnInitialized, but its nice to avoid forcing people who override OnInitialized to call base.OnInitialized()

                    CreateFieldIdentifier();

                    _hasInitializedParameters = true;
                }
                else if (CascadedEditContext != EditContext)
                {
                    // Not the first run: the input was moved under another EditForm, out of one or into one. It takes
                    // its validation along to the EditContext it is under now, the way an input element moved to another
                    // form submits with that one, rather than throw (a component never throws).
                    SwitchEditContext();
                }
                else
                {
                    // The binding may name another model than it did (a host that replaced its EditContext and its model
                    // together hands the input the new context first, on its old parameters, and the new expression on
                    // the pass after), so the field follows the binding as it is now.
                    FollowTheBoundField(EqualityComparer<TValue>.Default.Equals(valueBeforeThePass, Value));
                }

                UpdateValidationAttributes();
            }
            else
            {
                // Takes off the field classes and the messages an input read while it still validated, and the message
                // of a failed parse it put into the form, which would otherwise keep the form from ever submitting.
                UpdateFieldCssClass();
                FieldValidationMessage = null;
                ClearParsingMessages();

                // The rejected text goes with its message: an input that validates nothing never holds one (a failed
                // parse leaves it showing its value), and one that kept it would show text the model does not hold
                // once validation is back, with no message left to stop the form from submitting the old value.
                _parsingFailed = false;
                _previousParsingAttemptFailed = false;
            }
        }
        catch
        {
            // A pass that throws before handing the dictionary on gives it back, emptied, rather than keep its values
            // for the rest of the component's life.
            ReleaseParametersDictionary(parametersDictionary);
            throw;
        }

        // For derived components, retain the usual lifecycle with OnInit/OnParametersSet/etc. What is left reaches the
        // base through ParametersCache, handed over right before the call and taken by the base as it starts, so a pass
        // that throws on the way leaves none behind; a view built from it would only be an allocation nobody reads.
        ParametersCache = parametersDictionary;
        return base.SetParametersAsync(ParameterView.Empty);
    }

    protected override void OnInitialized()
    {
        ClassBuilder.Register(BuildInputCssClasses);

        base.OnInitialized();
    }

    private bool _isFocusElsewhere;
    private bool _takesOverPrerendered;

    /// <summary>
    /// What a text input renders as the data-bit-prerendered of its element: an empty mark while the element is one the
    /// first interactive render replaces, so the browser keeps what is typed into it until then (see
    /// <see cref="TakeOverPrerenderedText"/>), and null - no attribute - on a static page and once interactive.
    /// </summary>
    private protected string? PrerenderedMark { get; private set; }

    /// <summary>
    /// Finds out, as a text input initializes, whether it is prerendered or replaces what a prerender rendered.
    /// </summary>
    private protected void InitializePrerenderedText(IJSRuntime js)
    {
        if (_inputBaseServices is null) return;

        var isStatic = IsStaticRender(js);

        // A static page (no render mode assigned) keeps its elements, so there is nothing to hand over.
        if (isStatic && AssignedRenderMode is null) return;

        var isHandOver = BitPrerender.IsHandOver(_inputBaseServices, isStatic);

        PrerenderedMark = isStatic ? string.Empty : null;
        _takesOverPrerendered = isHandOver && isStatic is false;
    }

    /// <summary>
    /// Has the first interactive render of a text input take over what was typed into its prerendered element, which it
    /// has just replaced: the browser raises it on the new element as if it was typed there, caret and focus included.
    /// Only the first call asks the browser, and the ones after it answer what it did.
    /// </summary>
    /// <returns>Whether the user has moved on to another prerendered input, which an auto focus must not take the focus from.</returns>
    private protected async Task<bool> TakeOverPrerenderedText(IJSRuntime js)
    {
        if (_takesOverPrerendered is false) return _isFocusElsewhere;

        _takesOverPrerendered = false;

        try
        {
            _isFocusElsewhere = await js.BitUtilsTakeOverPrerendered(RootElement);
        }
        catch (JSDisconnectedException) { } // the circuit is gone
        catch (JSException) { } // what was typed is lost, the input still works
        catch (OperationCanceledException) { } // the interop call timed out or was cancelled

        return _isFocusElsewhere;
    }

    private void BuildInputCssClasses(BitCssParts parts)
    {
        // One class for both kinds of rejection, so an input the app marks invalid never carries it twice.
        parts.Add(IsInvalid, "bit-inv");
        parts.Add(_fieldCssClass);
    }

    /// <summary>
    /// Reads the field classes again before every render but the first, which the parameters pass ahead of it has
    /// read them for, so the root carries the state the field is in as it is drawn, as a framework input's does.
    /// </summary>
    /// <remarks>
    /// The one hook a render passes through that a derived component's markup does not replace: the classes are
    /// cached in the <see cref="BitComponentBase.ClassBuilder"/> until it is reset, and a change of the field that
    /// raises no event (<see cref="Microsoft.AspNetCore.Components.Forms.EditContext.MarkAsUnmodified()"/>) would
    /// otherwise wait for the next parameters pass, missing a render the input does on its own.
    /// </remarks>
    protected override bool ShouldRender()
    {
        UpdateFieldCssClass();

        return base.ShouldRender();
    }



    protected bool? ValueInvalid
    {
        get => valueInvalid;
        private set
        {
            if (valueInvalid == value) return;

            valueInvalid = value;
            _validationStateMoved = true;

            ClassBuilder.Reset();
        }
    }

    /// <summary>
    /// Whether the app itself has rejected the value - by an <c>Invalid</c> flag or an error message of the
    /// input - as opposed to the cascading EditContext, whose verdict is <see cref="ValueInvalid"/>.
    /// </summary>
    /// <remarks>
    /// The parameters that raise it stay on the inputs that can show an error, so this is the one place
    /// they are turned into the invalid look and the invalid attribute every input shares.
    /// </remarks>
    protected virtual bool HasError => false;

    /// <summary>
    /// Whether the input reports itself as invalid, from the app (<see cref="HasError"/>) or from the
    /// cascading EditContext (<see cref="ValueInvalid"/>).
    /// </summary>
    protected bool IsInvalid => ValueInvalid is true || HasError;

    /// <summary>
    /// Holds a text back from the live region that is about to be added for it, and tells whether there is one.
    /// </summary>
    /// <remarks>
    /// A live region is only read out for what changes in it once it is on the page, so one added along with its text is
    /// missed. An input whose markup writes an error parameter renders its region from the start, but nothing tells ahead
    /// of time that a <see cref="BitParams"/> is going to hand a message down, and an empty region in every plain input
    /// under one is not worth it. So the region is added empty, and the text follows it (<see cref="ShownLiveText"/>).
    /// </remarks>
    private protected bool HoldLiveText(string? text)
    {
        if (text is null) return false;

        _liveTextHeld = true;

        return true;
    }

    /// <summary>
    /// What the live region renders of its text: nothing while <see cref="HoldLiveText"/> holds it back.
    /// </summary>
    private protected string? ShownLiveText(string? text) => _liveTextHeld ? null : text;

    /// <summary>
    /// The messages the cascading EditContext holds for the field of the input, one after another, or null while it
    /// holds none: the text an input that shows them in its error slot puts there.
    /// </summary>
    /// <remarks>
    /// Read again wherever the validation state is - on every parameters pass and every change of the validation
    /// state - so a message that changes while the field stays invalid is followed too. An input that validates nothing
    /// (<see cref="NoValidate"/>) or has no field to report holds none. A change of it rebuilds the classes of the
    /// input, so a class that follows whether the error slot has anything to show follows the message as well.
    /// </remarks>
    protected string? FieldValidationMessage
    {
        get => _fieldValidationMessage;
        private set
        {
            if (string.Equals(_fieldValidationMessage, value, StringComparison.Ordinal)) return;

            _fieldValidationMessage = value;
            _validationStateMoved = true;

            ClassBuilder.Reset();
        }
    }

    protected EditContext EditContext { get; set; } = default!;

    protected internal FieldIdentifier FieldIdentifier { get; set; }

    protected TValue? CurrentValue
    {
        get => Value;
        set
        {
            if (Disabled) return;

            if (EqualityComparer<TValue>.Default.Equals(value, Value)) return;

            _parsingFailed = false;

            _ = SetCurrentValueAsync(value);
        }
    }

    protected string? CurrentValueAsString
    {
        // BitInputBase-derived components can hold invalid states (e.g., an BitNumberField being blank even when bound
        // to an int value). So, if parsing fails, we keep the rejected string in the UI even though it doesn't
        // match what's on the .NET model. This avoids interfering with typing, but still notifies the EditContext
        // about the validation error message.
        get => _parsingFailed ? _incomingValueBeforeParsing : FormatValueAsString(CurrentValue);
        set => _ = SetCurrentValueAsStringAsync(value);
    }



    /// <summary>
    /// Identifies the field the input edits, from the binding as it is now. Called on every parameters pass of an input
    /// that validates, so the field follows a model the app replaced: an override only identifies the field (through
    /// <see cref="CreateFieldIdentifier{TField}(Expression{Func{TField}}?, Type)"/>) and does nothing it must not
    /// repeat, such as subscribing to an event.
    /// </summary>
    protected virtual void CreateFieldIdentifier()
    {
        CreateFieldIdentifier(ValueExpression, typeof(TValue));
    }

    protected void CreateFieldIdentifier<TField>(Expression<Func<TField>>? valueExpression, Type valueType)
    {
        if (valueExpression is not null)
        {
            // An expression whose owner cannot be read (null on this pass, or a getter that fails) identifies nothing:
            // the field identified before is kept - none on the first pass - rather than throw out of the parameters pass.
            if (TryReadFieldIdentifier(valueExpression, out var fieldIdentifier) ||
                TryCreateFieldIdentifier(valueExpression, out fieldIdentifier))
            {
                FieldIdentifier = fieldIdentifier;
            }
        }
        else if (ValueChanged.HasDelegate)
        {
            FieldIdentifier = FieldIdentifier.Create(() => Value);
        }

        // Listened to once: the field is identified again on every parameters pass, the EditContext only changes on a switch.
        if (CascadedEditContext is not null && ReferenceEquals(EditContext, CascadedEditContext) is false)
        {
            EditContext = CascadedEditContext;
            EditContext.OnValidationStateChanged += _validationStateChangedHandler;
        }

        _isUnderlyingTypeNullable = Nullable.GetUnderlyingType(valueType) is not null || default(TValue) is null;
    }

    private bool TryCreateFieldIdentifier<TField>(Expression<Func<TField>> accessor, out FieldIdentifier fieldIdentifier)
    {
        try
        {
            fieldIdentifier = FieldIdentifier.Create(accessor);

            return true;
        }
        catch (Exception exception)
        {
            fieldIdentifier = default;

            if (_reportedUnreadableBinding is false)
            {
                _reportedUnreadableBinding = true;

                BitDiagnostics.ReportMisuse(_inputBaseServices, GetType(),
                    $"The field the binding names ({accessor}) cannot be identified: {exception.Message} The input goes on " +
                    "validating the field it identified before, if any. Bind an expression whose owner is never null.");
            }

            return false;
        }
    }

    /// <summary>
    /// Identifies the field an accessor names the way <see cref="FieldIdentifier.Create{TField}"/> does, but reads the
    /// model off the expression tree instead of compiling it. The framework caches only an owner that is a member of a
    /// constant, and compiles every other one (<c>Model.Address.City</c>, <c>Lines[i].Qty</c>) each time - tens of
    /// microseconds, paid by every bound input on every parameters pass, since the field follows the binding. Fields,
    /// properties, indexers and array elements are read here; any other node is left to the framework (false).
    /// </summary>
    private static bool TryReadFieldIdentifier<TField>(Expression<Func<TField>> accessor, out FieldIdentifier fieldIdentifier)
    {
        fieldIdentifier = default;

        var body = accessor.Body;

        // A cast to object is unwrapped, as the framework unwraps it.
        if (body is UnaryExpression { NodeType: ExpressionType.Convert } unary && unary.Type == typeof(object))
        {
            body = unary.Operand;
        }

        if (body is not MemberExpression { Expression: { } ownerExpression } member) return false;

        // A model that cannot be read, is null or is a value type is left to the framework, which reports it as it does.
        if (TryReadValue(ownerExpression, out var model) is false || model is null || model.GetType().IsValueType) return false;

        fieldIdentifier = new FieldIdentifier(model, member.Member.Name);

        return true;

        static bool TryReadValue(Expression? expression, out object? value)
        {
            value = null;

            try
            {
                switch (expression)
                {
                    case ConstantExpression constant:
                        value = constant.Value;
                        return true;

                    case MemberExpression { Member: FieldInfo field } fieldAccess:
                        {
                            if (TryReadOwner(fieldAccess.Expression, out var owner) is false) return false;

                            value = field.GetValue(owner);
                            return true;
                        }

                    case MemberExpression { Member: PropertyInfo property } propertyAccess:
                        {
                            if (TryReadOwner(propertyAccess.Expression, out var owner) is false) return false;

                            value = property.GetValue(owner);
                            return true;
                        }

                    case MethodCallExpression { Method: { IsSpecialName: true, Name: "get_Item" } method } indexer:
                        {
                            if (TryReadOwner(indexer.Object, out var indexed) is false) return false;

                            var arguments = new object?[indexer.Arguments.Count];
                            for (var i = 0; i < arguments.Length; i++)
                            {
                                if (TryReadValue(indexer.Arguments[i], out arguments[i]) is false) return false;
                            }

                            value = method.Invoke(indexed, arguments);
                            return true;
                        }

                    case BinaryExpression { NodeType: ExpressionType.ArrayIndex } arrayIndex:
                        {
                            if (TryReadValue(arrayIndex.Left, out var array) is false || array is not Array elements) return false;
                            if (TryReadValue(arrayIndex.Right, out var index) is false) return false;

                            value = index switch
                            {
                                int i => elements.GetValue(i),
                                long l => elements.GetValue(l),
                                _ => null
                            };
                            return index is int or long;
                        }

                    default:
                        return false;
                }
            }
            catch
            {
                // A getter that throws is left to the framework, which throws it as itself and so reports it as it is.
                value = null;
                return false;
            }
        }

        // A static member has no owner; an instance member needs one that is not null.
        static bool TryReadOwner(Expression? expression, out object? owner)
        {
            owner = null;

            if (expression is null) return true;

            return TryReadValue(expression, out owner) && owner is not null;
        }
    }

    /// <summary>
    /// Leaves the EditContext the input validated against for the one it is under now (or none): the handler and the
    /// parsing message it put into the old one are taken out of it, the new one is listened to from here on, and the
    /// field is identified again from the current binding.
    /// </summary>
    private void SwitchEditContext()
    {
        if (EditContext is not null)
        {
            EditContext.OnValidationStateChanged -= _validationStateChangedHandler;

            // The message store belongs to the EditContext it was made for, so a parsing error the old form still
            // shows is cleared there and a new store is made for the new one the next time a parse fails.
            if (_parsingValidationMessages is not null)
            {
                _parsingValidationMessages.Clear();
                EditContext.NotifyValidationStateChanged();
            }
        }

        _parsingValidationMessages = null;
        _holdsParsingMessage = false;

        // The rejected text went with the message the old form held for it: the input shows its value again, and the
        // new form hears about a parse failure the next time one happens.
        _parsingFailed = false;
        _previousParsingAttemptFailed = false;

        // The new EditContext is in place before the field is created again - through the override of a derived input
        // that binds another expression - so that override never sees the input between two forms.
        EditContext = CascadedEditContext!;

        if (EditContext is not null)
        {
            EditContext.OnValidationStateChanged += _validationStateChangedHandler;
        }

        CreateFieldIdentifier();

        // Out of every form, nothing validates the input any more: what the old form said about it is taken off.
        if (EditContext is null)
        {
            ClearValidationState();
        }
    }

    /// <summary>
    /// Identifies the field again from the binding as it is now, in the EditContext the input already validates against:
    /// when it names another model or member, the parsing message the old field holds is taken out with the rejected
    /// text, so nothing is left behind on a field the input no longer edits - unless it is only the same member of a
    /// model the app replaced with a copy of itself.
    /// </summary>
    /// <param name="valueKept">Whether the parameters pass left the Value as it was.</param>
    private void FollowTheBoundField(bool valueKept)
    {
        var previous = FieldIdentifier;

        CreateFieldIdentifier();

        if (previous.Equals(FieldIdentifier)) return;

        // The same member of a model the app swapped for a copy holding the value the input already had - a record
        // copied with `with`, a DTO fetched again - is still the field the user is typing into: the rejected text stays
        // on the input and its message moves over to the new field, so the form goes on refusing it.
        if (valueKept && _parsingFailed && IsSameMemberOfAnotherModel(previous, FieldIdentifier))
        {
            // The form is told nothing: it holds the same messages as before, only under the new field, and whatever
            // shows that field is re-rendered by the same parent render that handed the input its new model. Telling it
            // would also never end for a page that re-renders on a change of the validation state and builds a new
            // model on every render - each render would move the message again and tell the form again.
            if (_holdsParsingMessage && _parsingValidationMessages is not null)
            {
                var messages = _parsingValidationMessages[previous].ToArray();

                _parsingValidationMessages.Clear(previous);
                _parsingValidationMessages.Add(FieldIdentifier, messages);
            }

            return;
        }

        _parsingFailed = false;
        _previousParsingAttemptFailed = false;

        if (_parsingValidationMessages is null || _holdsParsingMessage is false) return;

        _parsingValidationMessages.Clear(previous);
        _holdsParsingMessage = false;
        EditContext?.NotifyValidationStateChanged();

        static bool IsSameMemberOfAnotherModel(FieldIdentifier previous, FieldIdentifier current)
            => previous.Model is not null && current.Model is not null &&
               previous.Model.GetType() == current.Model.GetType() &&
               string.Equals(previous.FieldName, current.FieldName, StringComparison.Ordinal);
    }

    /// <summary>
    /// Takes the message of a failed parse out of the EditContext it was put into, and tells the form, which would
    /// otherwise go on holding it for a field no input reports on any more and never submit.
    /// </summary>
    private void ClearParsingMessages()
    {
        if (_holdsParsingMessage is false || _parsingValidationMessages is null) return;

        _parsingValidationMessages.Clear();
        _holdsParsingMessage = false;
        _previousParsingAttemptFailed = false;

        EditContext?.NotifyValidationStateChanged();
    }

    protected virtual string? FormatValueAsString(TValue? value) => value?.ToString();

    protected abstract bool TryParseValueFromString(string? value, [MaybeNullWhen(false)] out TValue result, [NotNullWhen(false)] out string? parsingErrorMessage);

    /// <summary>
    /// The aria-disabled of a native control the <see cref="InputHtmlAttributes"/> are splatted onto: "true" while it
    /// is disabled, beside its disabled attribute, and otherwise whatever the page wrote there itself.
    /// </summary>
    internal string? GetInputAriaDisabled(bool disabled) => disabled ? "true" : GetSplattedInputAttribute("aria-disabled");

    /// <summary>
    /// The value of an attribute the page splatted onto the input through <see cref="InputHtmlAttributes"/>, as the
    /// renderer would have written it there: a boolean as an attribute with no value while it is true and as no
    /// attribute at all while it is false, anything else as its text.
    /// </summary>
    /// <remarks>
    /// The input writes its own attributes after the splat, and a null written over a splatted attribute does not leave
    /// that attribute alone - it removes it. So every name the component also writes is resolved against what the page
    /// wrote instead of being overwritten with the parameter's null. HTML attribute names are case insensitive, and so
    /// is the deduplication the render tree does, which is why a differently cased spelling is found here too.
    /// </remarks>
    private protected string? GetSplattedInputAttribute(string name)
        => TryFindAttribute(InputHtmlAttributes, name, out var value) ? StringifyAttributeValue(value) : null;

    /// <summary>
    /// Initializes the value of the input from the <see cref="DefaultValue"/> parameter when the
    /// <see cref="Value"/> is not bound (uncontrolled mode).
    /// </summary>
    protected void SetDefaultValue()
    {
        if (ValueHasBeenSet || DefaultValueHasBeenSet is false) return;

        Value = DefaultValue;
    }


    protected Task SetCurrentValueAsStringAsync(string? value, bool bypass = false) => SetCurrentValueAsStringAsync(value, bypass, reportSettledValue: true);

    /// <param name="value">The text to commit.</param>
    /// <param name="bypass">Whether the parsed value is only written into the Value, with nobody told.</param>
    /// <param name="reportSettledValue">
    /// Whether text that parses to a value every commit has already settled on is still reported. A change event is the
    /// browser's word that the user finished an edit, so it is reported whatever it carries - unless the input events of
    /// an Immediate input reported that edit already as it was typed, and the change event raised on blur only carries
    /// the same text again. A value the handlers of the app have not all finished with yet, or that the last of them to
    /// finish was told something else about, is reported either way, so the app always ends on the value the input holds.
    /// </param>
    protected async Task SetCurrentValueAsStringAsync(string? value, bool bypass, bool reportSettledValue)
    {
        if (Disabled) return;

        _incomingValueBeforeParsing = value;
        _parsingValidationMessages?.Clear();
        _holdsParsingMessage = false;

        if (_isUnderlyingTypeNullable && value.HasNoValue())
        {
            // Assume if it's a nullable type, null/empty inputs should correspond to default(T)
            // Then all subclasses get nullable support almost automatically (they just have to
            // not reject Nullable<T> based on the type itself).
            _parsingFailed = false;

            // Awaited rather than handed to CurrentValue, which cannot wait on the commit: what the app's ValueChanged
            // or OnChange throws reaches the caller as it does for any other value, and the caller goes on once they ran.
            if (EqualityComparer<TValue>.Default.Equals(default, Value) is false)
            {
                await SetCurrentValueAsync(default);
            }
        }
        else if (TryParseValueFromString(value, out var parsedValue, out var parsingErrorMessage))
        {
            _parsingFailed = false;

            if (bypass)
            {
                Value = parsedValue;
            }
            else if (reportSettledValue || IsSettledOn(parsedValue) is false)
            {
                await SetCurrentValueAsync(parsedValue);
            }
        }
        else if (NoValidate is false)
        {
            _parsingFailed = true;

            // EditContext may be null if the input is not a child component of EditForm, and an input bound to nothing
            // has no field to hold the message.
            if (EditContext is not null && FieldIdentifier.Model is not null)
            {
                _parsingValidationMessages ??= new ValidationMessageStore(EditContext);
                _parsingValidationMessages.Add(FieldIdentifier, parsingErrorMessage);
                _holdsParsingMessage = true;

                // Since we're not writing to CurrentValue, we'll need to notify about modification from here
                NotifyFieldChanged();
            }
        }
        else
        {
            _parsingFailed = false;
        }

        // We can skip the validation notification if we were previously valid and still are
        if (_parsingFailed || _previousParsingAttemptFailed)
        {
            EditContext?.NotifyValidationStateChanged();
            _previousParsingAttemptFailed = _parsingFailed;
        }
    }

    protected async Task SetCurrentValueAsync(TValue? value)
    {
        if (InvalidValueBinding()) return;

        Value = value;

        _runningCommits++;
        try
        {
            await ValueChanged.InvokeAsync(value);

            NotifyFieldChanged();

            await OnChange.InvokeAsync(value);

            _settledValue = value;
        }
        finally
        {
            _runningCommits--;
        }
    }

    // Whether every commit has settled on the value: none of them is still running, and the value held and the one the
    // last of them to finish reported are both this one - equal and reading the same, since 1.5m and 1.50m are equal
    // and yet a binding keeps the scale it is handed.
    private bool IsSettledOn(TValue? value)
    {
        return _runningCommits == 0 && IsSameValue(value, Value) && IsSameValue(value, _settledValue);

        static bool IsSameValue(TValue? x, TValue? y)
            => EqualityComparer<TValue>.Default.Equals(x, y) && string.Equals(x?.ToString(), y?.ToString(), StringComparison.Ordinal);
    }

    protected bool InvalidValueBinding()
    {
        return (ValueHasBeenSet &&
                ValueChanged.HasDelegate is false &&
                OnChange.HasDelegate is false);
    }

    /// <summary>
    /// Tells the cascading EditContext that the value of the field changed, which validates the field and marks it
    /// modified - unless the input validates nothing or has no field to report. An input bound to nothing has a
    /// FieldIdentifier with no model, which the EditContext cannot even look up and a validator would throw on.
    /// </summary>
    protected void NotifyFieldChanged()
    {
        if (EditContext is null || NoValidate || FieldIdentifier.Model is null) return;

        EditContext.NotifyFieldChanged(FieldIdentifier);

        // The field is modified now, which a form validating nothing raises no event for.
        UpdateFieldCssClass();
    }

    /// <summary>
    /// Whether the parameters pass that is running brought in a Value the app pushed from outside, as opposed to the
    /// one <see cref="PublishValueAsync"/> wrote and the binding handed back. Each pushed value is reported once.
    /// </summary>
    private protected bool TakePushedValue()
    {
        if (ValueHasBeenSet is false || EqualityComparer<TValue>.Default.Equals(Value, _knownValue)) return false;

        _knownValue = Value;

        return true;
    }

    /// <summary>
    /// Publishes a value the input arrived at on its own rather than one typed into it - the names of a file
    /// selection, say: written into the Value and handed to the binding whenever it differs from it, unless the Value
    /// is bound one way and so has nowhere to be written back to.
    /// </summary>
    /// <param name="value">The value the input arrived at.</param>
    /// <param name="notifyField">
    /// Whether the EditContext is told, which validates the field and marks it modified. That is for a change the
    /// user made; a value only brought in step with something the app did (a reset, the data it preloaded) marks
    /// nothing, as a value the app pushes in marks nothing.
    /// </param>
    /// <param name="notifyChange">Whether <see cref="OnChange"/> hears of it, once the value actually moved.</param>
    private protected async Task PublishValueAsync(TValue? value, bool notifyField, bool notifyChange)
    {
        var comparer = EqualityComparer<TValue>.Default;

        // A Value bound one way with no ValueChanged beside it is the app's: it is never written, and what the value
        // moved from is then the one last published rather than the one the app keeps pushing in.
        var writable = (ValueHasBeenSet && ValueChanged.HasDelegate is false) is false;
        var moved = comparer.Equals(value, writable ? Value : _publishedValue) is false;

        _publishedValue = value;

        if (moved is false) return;

        var version = ++_publishVersion;

        if (writable)
        {
            // Recorded before the binding is told, since the app re-renders from inside the callback and the value it
            // hands back must read as this one rather than as one pushed in from outside.
            _knownValue = value;
            Value = value;

            await ValueChanged.InvokeAsync(value);

            if (version != _publishVersion) return;

            if (notifyField)
            {
                NotifyFieldChanged();
            }
        }

        if (notifyChange)
        {
            await OnChange.InvokeAsync(value);
        }
    }



    // A change of the validation state of the form reaches every input of it: a field change validates the whole model
    // with DataAnnotationsValidator, so a form of 30 inputs heard it 30 times a keystroke and rendered all of them. Each
    // renders only when what it draws from the state moved for its own field (_validationStateMoved).
    private void OnValidateStateChanged(object? sender, ValidationStateChangedEventArgs eventArgs)
    {
        _validationStateMoved = false;

        UpdateValidationAttributes();

        if (_validationStateMoved is false) return;

        StateHasChanged();
    }

    private void UpdateValidationAttributes()
    {
        // An input bound to nothing has no field to hold a message, and its FieldIdentifier cannot even be looked up:
        // the lookup would throw out of the validation of every other field of the form.
        if (EditContext is null || NoValidate || FieldIdentifier.Model is null) return;

        UpdateFieldCssClass();

        // Every message, in the order the validators added them, as the framework's ValidationMessage lists them all:
        // each one is a sentence of its own, so they read on from one another. Read in one pass, which also says whether
        // there is any message at all (an empty one included).
        var hasMessages = false;
        string? message = null;
        foreach (var each in EditContext.GetValidationMessages(FieldIdentifier))
        {
            hasMessages = true;
            if (each.HasNoValue()) continue;

            message = message is null ? each : string.Concat(message, " ", each);
        }

        // The dictionary is the app's own, possibly shared by several inputs, so the attribute is added to and taken off
        // a copy of it, never the dictionary itself.
        if (hasMessages)
        {
            ValueInvalid = true;
            FieldValidationMessage = message;

            if (_hasAddedAriaInvalid) return;

            // Do not overwrite the attribute value the app wrote itself, however it cased its name.
            if (TryFindAttribute(InputHtmlAttributes, "aria-invalid", out _)) return;

            // To make the `Input` components accessible by default
            // we will automatically render the `aria-invalid` attribute when the validation fails
            // value must be "true" see https://www.w3.org/TR/wai-aria-1.1/#aria-invalid
            InputHtmlAttributes = new(InputHtmlAttributes ?? []) { ["aria-invalid"] = "true" };
            _hasAddedAriaInvalid = true;
            _validationStateMoved = true;
        }
        else
        {
            ClearValidationState();
        }
    }

    /// <summary>
    /// Takes the verdict of a form off the input: no invalid state, no message, and no <c>aria-invalid</c> - only the one
    /// added here, never one the app wrote itself.
    /// </summary>
    private void ClearValidationState()
    {
        ValueInvalid = false;
        FieldValidationMessage = null;

        UpdateFieldCssClass();

        // Need to remove `aria-invalid` if it was rendered already, and only the one added here.
        if (_hasAddedAriaInvalid is false) return;

        var inputHtmlAttributes = new Dictionary<string, object>(InputHtmlAttributes!);
        inputHtmlAttributes.Remove("aria-invalid");

        InputHtmlAttributes = inputHtmlAttributes.Count == 0 ? null : inputHtmlAttributes;
        _hasAddedAriaInvalid = false;
        _validationStateMoved = true;
    }

    /// <summary>
    /// Reads the classes the cascading EditContext gives the field onto the root, as every input of the framework
    /// carries them: <c>valid</c> or <c>invalid</c>, with <c>modified</c> once the field has changed - or whatever the
    /// app's <see cref="FieldCssClassProvider"/> (<see cref="EditContextFieldClassExtensions.SetFieldCssClassProvider"/>)
    /// names instead - so a stylesheet written for the framework's inputs styles these too.
    /// </summary>
    /// <remarks>
    /// Read on every parameters pass, every change of the validation state, every change the input reports and every
    /// render (<see cref="ShouldRender"/>), so an
    /// <see cref="Microsoft.AspNetCore.Components.Forms.EditContext.MarkAsUnmodified()"/>, which raises no event,
    /// shows on the input's next render, as it shows on a framework input's. An input that validates nothing or has no
    /// field to report carries none - nor the classes it read before <see cref="NoValidate"/> was turned on.
    /// </remarks>
    private void UpdateFieldCssClass()
    {
        var fieldCssClass = EditContext is null || NoValidate || FieldIdentifier.Model is null
            ? null
            : EditContext.FieldCssClass(FieldIdentifier);

        if (string.Equals(_fieldCssClass, fieldCssClass, StringComparison.Ordinal)) return;

        _fieldCssClass = fieldCssClass;
        _validationStateMoved = true;

        ClassBuilder.Reset();
    }



    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);

        if (_liveTextHeld is false || _liveTextReleasing) return;

        _liveTextReleasing = true;

        _ = ReleaseLiveText();
    }

    private async Task ReleaseLiveText()
    {
        // In WebAssembly a render right after this one lands in the same task of the browser, which then sees the region
        // and its text arrive together.
        await Task.Delay(100);

        if (IsDisposing) return;

        _liveTextHeld = false;

        await InvokeAsync(StateHasChanged);
    }

    protected override async ValueTask DisposeAsync(bool disposing) 
    {
        if (IsDisposed || disposing is false) return;

        await base.DisposeAsync(disposing);

        // When initialization in the SetParametersAsync method fails, the EditContext property can remain equal to null
        if (EditContext is not null)
        {
            EditContext.OnValidationStateChanged -= _validationStateChangedHandler;

            // The message of a failed parse goes with the input, as a framework input's does: a form that went on
            // holding it for a field nothing shows any more would never submit.
            ClearParsingMessages();
        }
    }
}
