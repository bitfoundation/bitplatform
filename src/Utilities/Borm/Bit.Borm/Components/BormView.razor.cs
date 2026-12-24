using Microsoft.AspNetCore.Components;

namespace Bit.Borm;

public partial class BormView
{
    /// <summary>The schema to render. Required unless <see cref="State"/> is supplied.</summary>
    [Parameter] public BormDefinition? Definition { get; set; }

    /// <summary>Optional typed model to bind to. When omitted, a dictionary store is used.</summary>
    [Parameter] public object? Model { get; set; }

    /// <summary>Optional dictionary backing store (used when <see cref="Model"/> is null).</summary>
    [Parameter] public IDictionary<string, object?>? Data { get; set; }

    /// <summary>Provide a pre-configured state (e.g. with FluentValidation wired up).</summary>
    [Parameter] public BormState? State { get; set; }

    /// <summary>
    /// Runs against the state this view builds from <see cref="Definition"/>, before it is rendered —
    /// the place to set <see cref="BormState.ValidationTrigger"/>, call
    /// <c>UseFluentValidation()</c> or subscribe to <see cref="BormState.OptionsLoadFailed"/>.
    /// </summary>
    /// <remarks>
    /// Wanting one line of configuration otherwise meant giving up the <see cref="Definition"/> +
    /// <see cref="Model"/> shorthand entirely and constructing, holding and disposing a
    /// <see cref="BormState"/> by hand — which is a lot of ceremony to say "validate on blur".
    /// Ignored when <see cref="State"/> is supplied, because that state is already the caller's to
    /// configure. Called once per state, not once per render.
    /// </remarks>
    [Parameter] public Action<BormState>? ConfigureState { get; set; }

    /// <summary>Raised with the state after a successful (valid) submit.</summary>
    [Parameter] public EventCallback<BormState> OnValidSubmit { get; set; }

    /// <summary>Raised after a submit that failed validation.</summary>
    [Parameter] public EventCallback<BormState> OnInvalidSubmit { get; set; }

    /// <summary>
    /// Raised with the exception when <see cref="OnValidSubmit"/> throws. While it is set, the failure
    /// is handled here instead of escaping into the renderer — where, on Blazor Server, an unhandled
    /// exception ends the circuit and takes everything the user typed with it. Either way the state
    /// records it: <see cref="BormState.SubmitOutcome"/> is <see cref="BormSubmitOutcome.Failed"/> and
    /// <see cref="BormState.SubmitError"/> holds the exception, so a "could not save" message can bind
    /// to it.
    /// </summary>
    [Parameter] public EventCallback<Exception> OnSubmitError { get; set; }

    /// <summary>Raised with the path of a field whose value changed.</summary>
    [Parameter] public EventCallback<string> OnFieldChanged { get; set; }

    /// <summary>
    /// Renders every field read-only — a review or "view record" mode that needs no second schema.
    /// The submit and reset buttons are hidden while it is set. Leave it unset (null) to let a
    /// caller-supplied state manage its own <see cref="BormState.ReadOnly"/> flag.
    /// </summary>
    [Parameter] public bool? ReadOnly { get; set; }

    /// <summary>
    /// Disables every control and every button — while a save is in flight, or while the record is
    /// locked. Unlike <see cref="ReadOnly"/> the fields cannot be tabbed through or read out, so reach
    /// for it only when the form is genuinely inoperable. Leave it unset (null) to let a
    /// caller-supplied state manage its own <see cref="BormState.Disabled"/> flag.
    /// </summary>
    [Parameter] public bool? Disabled { get; set; }

    [Parameter] public bool ShowSubmitButton { get; set; } = true;

    /// <summary>
    /// The heading level of the form's title, 1-6 (default 2). A form is rendered inside a page whose
    /// outline the library cannot know, so where the title sits in it has to be the caller's choice —
    /// a form under an <c>&lt;h3&gt;</c> whose title insisted on being an <c>&lt;h2&gt;</c> makes the
    /// page's structure wrong for everyone navigating it by headings.
    /// </summary>
    [Parameter] public int TitleLevel { get; set; } = 2;

    /// <summary>
    /// Button labels. Leave them unset and the text comes from the registered
    /// <see cref="IBormMessageProvider"/>, so a localised app does not have to pass four strings
    /// to every form it renders.
    /// </summary>
    [Parameter] public string? SubmitText { get; set; }

    /// <summary>
    /// What the submit button says while validation or the submit handler is running. Leave it unset
    /// and the text comes from the registered <see cref="IBormMessageProvider"/>.
    /// </summary>
    [Parameter] public string? SubmittingText { get; set; }

    /// <summary>Renders a button that restores the form to the values it started with.</summary>
    [Parameter] public bool ShowResetButton { get; set; }

    /// <summary>
    /// Renders Undo and Redo buttons, and has the state keep the history they need
    /// (<see cref="BormState.HistoryLimit"/>: 100 changes, unless it keeps some already).
    /// </summary>
    [Parameter] public bool ShowUndo { get; set; }

    /// <inheritdoc cref="SubmitText" />
    [Parameter] public string? ResetText { get; set; }

    /// <inheritdoc cref="SubmitText" />
    [Parameter] public string? BackText { get; set; }

    /// <inheritdoc cref="SubmitText" />
    [Parameter] public string? NextText { get; set; }

    /// <summary>Renders a list of every error above the form, each linking to its field.</summary>
    [Parameter] public bool ShowErrorSummary { get; set; }

    /// <summary>
    /// Moves focus to the first field with an error after a failed submit, so a keyboard or
    /// screen-reader user is taken to the problem instead of having to hunt for it. Suppressed while
    /// <see cref="ShowErrorSummary"/> is on, because the summary takes focus itself and two components
    /// competing for it would leave the user wherever the race happened to land.
    /// </summary>
    [Parameter] public bool FocusFirstError { get; set; } = true;

    /// <summary>Lets the user click back to an already-completed wizard step.</summary>
    [Parameter] public bool AllowStepNavigation { get; set; } = true;

    /// <summary>Content rendered above the fields (below the title).</summary>
    [Parameter] public RenderFragment? Header { get; set; }

    /// <summary>Content rendered below everything else, inside the form element.</summary>
    [Parameter] public RenderFragment? Footer { get; set; }

    /// <summary>Replaces the built-in button row entirely.</summary>
    [Parameter] public RenderFragment<BormState>? Actions { get; set; }

    [Parameter] public RenderFragment? ChildContent { get; set; }

    /// <summary>Extra CSS classes for the form element.</summary>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// What every DOM id in this form starts with (<c>borm_</c> by default). Ids are derived from field
    /// paths, so two forms on one page that share field names — or render the same schema twice — also
    /// share ids, and a label, an <c>aria-describedby</c> or an error-summary link in one of them then
    /// points into the other. Give each form its own prefix. Leave it unset (null) to keep whatever the
    /// state already has, so a caller-supplied state can own it.
    /// </summary>
    [Parameter] public string? IdPrefix { get; set; }

    /// <summary>
    /// Cascades a Blazor <see cref="Microsoft.AspNetCore.Components.Forms.EditContext"/> that mirrors the
    /// form's validation (see <see cref="BormEditContextAdapter"/>), so a custom renderer can use an
    /// <c>InputBase&lt;T&gt;</c>-derived control or a component library's input and have it show the
    /// field's errors, and a <c>ValidationSummary</c> placed in the form lists them. Off by default.
    /// </summary>
    [Parameter] public bool ProvideEditContext { get; set; }

    /// <summary>
    /// Names the form so it can also be posted. Rendered statically - a page with no interactive render mode, a
    /// browser with no script - it posts to the server like any HTML form, each control under the name the page's
    /// <c>[SupplyParameterFromForm]</c> model binds (see <see cref="PostedModelName"/>), and this view validates and
    /// submits it there. Interactive, it is a Blazor form as before. Two forms on one page need two names.
    /// </summary>
    [Parameter] public string? FormName { get; set; }

    /// <summary>
    /// The name of the page's <c>[SupplyParameterFromForm]</c> property the posted values bind to - <c>Model</c>,
    /// the default, posts <c>Model.Lines[0].Product</c>. Empty posts the bare paths.
    /// </summary>
    [Parameter] public string PostedModelName { get; set; } = "Model";

    [CascadingParameter] private Microsoft.AspNetCore.Components.Forms.FormMappingContext? MappingContext { get; set; }

    [Parameter(CaptureUnmatchedValues = true)] public IDictionary<string, object>? AdditionalAttributes { get; set; }

    /// <summary>Accessible name of the stepper landmark. Defaults to the message provider's text.</summary>
    [Parameter] public string? StepperLabel { get; set; }
}
