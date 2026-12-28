using System.Collections.Frozen;
using System.Diagnostics.CodeAnalysis;

namespace Bit.BlazorUI;

public abstract partial class BitComponentBase : ComponentBase, IHandleEvent, IAsyncDisposable
{
    private BitDir? _dir;
    // Created the first time it is read rather than with the component: a component that is never asked for an id of
    // its own, or is given one by the page, never makes one.
    private string? _uniqueId;
    // The parameters of this class the markup set on the current pass (See BitComponentBaseParameter).
    private BitComponentBaseParameter _assignedParameters;
    // Made with the first attribute, or the first read of HtmlAttributes: most instances are given none.
    private Dictionary<string, object>? _htmlAttributes;
    // The names of the ones among them the params object supplied rather than the markup.
    private List<string>? _cascadedHtmlAttributes;

    private static BitComponentBaseParameter AssignedParameterOf(string name) => name switch
    {
        nameof(CascadingDir) => BitComponentBaseParameter.CascadingDir,
        nameof(AriaLabel) => BitComponentBaseParameter.AriaLabel,
        nameof(AutoId) => BitComponentBaseParameter.AutoId,
        nameof(Class) => BitComponentBaseParameter.Class,
        nameof(Dir) => BitComponentBaseParameter.Dir,
        nameof(Disabled) => BitComponentBaseParameter.Disabled,
        nameof(ForceAnimation) => BitComponentBaseParameter.ForceAnimation,
        nameof(Id) => BitComponentBaseParameter.Id,
        nameof(Style) => BitComponentBaseParameter.Style,
        nameof(TabIndex) => BitComponentBaseParameter.TabIndex,
        nameof(Visibility) => BitComponentBaseParameter.Visibility,
        _ => BitComponentBaseParameter.None
    };

    // The dictionary last passed as the HtmlAttributes parameter, which every pass reads and none changes.
    private IEnumerable<KeyValuePair<string, object>>? _htmlAttributesParameter;



    protected bool IsRendered;
    protected bool IsDisposed;

    // Set the moment the disposal starts, ahead of whatever an override awaits before the base class sets IsDisposed.
    // The renderer starts disposing a component before the ones it rendered, and runs their disposal while the
    // component is still awaiting its own (a JS call), so this is what a child unregistering from it reads to tell
    // a component that is going away with it from one that stays, and leave its state and its callbacks alone.
    // A [JSInvokable] callback reads it too: its DotNetObjectReference stays alive until the override has awaited
    // its JS teardown (DisposeAfterAsync), so a call the script sent in that window would otherwise run on a
    // half-disposed component - which BitJsInvokableDisposalContractTests fails on.
    // IsDisposed stays what the DisposeAsync(bool) overrides guard their own entry with. Only the public
    // DisposeAsync() sets this one, since it is the only caller of DisposeAsync(bool).
    protected bool IsDisposing;



    /// <summary>
    /// The id the component's own parts and scripts know it by: the <see cref="Id"/> the page gave it, or else its
    /// <see cref="UniqueId"/>. Ids derived from it (a label's, an input's) and the keys of script registrations use it
    /// whether or not the root element renders it; see <see cref="_RootId"/> for that.
    /// </summary>
    internal string _Id => Id ?? UniqueId;

    /// <summary>
    /// The id the root element renders, or null to render none: the <see cref="Id"/> the page gave it; or else the
    /// <see cref="UniqueId"/>, where <see cref="AutoId"/> (or <see cref="DefaultAutoId"/>) asks for it or the component
    /// looks its own root up by id (<see cref="_NeedsRootId"/>). Every component renders it on its root, never
    /// <see cref="_Id"/>, so a component that never needs an id never makes one.
    /// </summary>
    internal string? _RootId => Id ?? ((AutoId ?? DefaultAutoId) || _NeedsRootId ? UniqueId : null);

    /// <summary>
    /// Whether the root element must carry its id for the component to work: true where the component's script looks it
    /// up by id (a callout positioned against it, a focus trap around it, a registration that finds it), or the markup
    /// of its parts points at it (an aria-controls, an aria-labelledby). A component overrides it with exactly the
    /// condition under which that happens, and reads it on the render the id is needed in.
    /// </summary>
    internal virtual bool _NeedsRootId => false;



    /// <summary>
    /// What <see cref="AutoId"/> is for every component that leaves it unset: <strong>false</strong> unless the app
    /// sets it, through <see cref="BitBlazorUIOptions.AutoId"/> or here. Process-wide, like the other options: every
    /// circuit of a Blazor Server app shares it, so set it once, at startup.
    /// </summary>
    public static bool DefaultAutoId { get; set; }

    /// <summary>
    /// The unique id of the component, created the first time it is read and the same for the life of the component.
    /// The root element renders it as its HTML id only where no <see cref="Id"/> is given and either
    /// <see cref="AutoId"/> asks for it or the component needs it.
    /// </summary>
    /// <remarks>
    /// Its first read can come off the renderer's dispatcher (a timer callback) while a render reads it too, so the id
    /// is published with a compare-exchange: both reads get the one that won, never one each.
    /// </remarks>
    public string UniqueId => LazyInitializer.EnsureInitialized(ref _uniqueId, BitShortId.NewId);

    /// <summary>
    /// Gets the reference to the root HTML element associated with this component.
    /// </summary>
    /// <remarks>
    /// This property is typically used to perform DOM operations or interop with JavaScript on the
    /// root element of the component.
    /// <br />
    /// The setter is intended for internal use and should not be called directly from
    /// application code.
    /// </remarks>
    public ElementReference RootElement { get; internal set; }


    /// <summary>
    /// Gets or sets the component direction to be cascaded from an ancestor component.
    /// </summary>
    /// <remarks>
    /// This property receives its value from a parent component via Blazor's cascading parameter
    /// mechanism.
    /// <br />
    /// If not set, the component may use a default direction or inherit from a higher-level ancestor.
    /// </remarks>
    [CascadingParameter] protected BitDir? CascadingDir { get; set; }



    /// <summary>
    /// Gets or sets the accessible label for the component, used by assistive technologies.
    /// </summary>
    /// <remarks>
    /// Set this property to provide a descriptive label for screen readers when the component does
    /// not have visible text content.
    /// <br />
    /// This value is rendered as the 'aria-label' attribute in the output markup.
    /// </remarks>
    [Parameter] public string? AriaLabel { get; set; }

    /// <summary>
    /// Gets or sets whether the root element renders the <see cref="UniqueId"/> as its HTML id when no
    /// <see cref="Id"/> is given. Left unset, <see cref="DefaultAutoId"/> decides, which is <strong>false</strong>
    /// unless the app turns it on.
    /// </summary>
    /// <remarks>
    /// Off, a component renders an id of its own only where it needs one - where its script or the markup of its parts
    /// looks the root element up by id - and every other component renders none, so it neither makes an id nor adds
    /// one to the page. Turn it on where something outside the component looks the root element up by the
    /// <see cref="UniqueId"/>; giving the component an <see cref="Id"/> does the same for that one component.
    /// <br />
    /// It only ever adds the id: a component that needs one renders it whatever this says.
    /// </remarks>
    [Parameter] public bool? AutoId { get; set; }

    /// <summary>
    /// Gets or sets the CSS class name(s) to apply to the rendered element.
    /// </summary>
    /// <remarks>
    /// Multiple class names can be specified by separating them with spaces.
    /// <br />
    /// If the value is null or empty, no additional CSS classes are applied.
    /// </remarks>
    [Parameter] public string? Class { get; set; }

    /// <summary>
    /// Gets or sets the text directionality for the component's content.
    /// </summary>
    /// <remarks>
    /// If not set, the component inherits the directionality from its parent context.
    /// <br />
    /// Use this property to explicitly specify left-to-right or right-to-left text layout when the default inheritance is not desired.
    /// </remarks>
    [Parameter]
    public BitDir? Dir
    {
        get => _dir ?? CascadingDir;
        set => _dir = value;
    }

    /// <summary>
    /// Gets or sets a value indicating whether the component is disabled and cannot respond to user interaction.
    /// </summary>
    [Parameter] public bool Disabled { get; set; }

    /// <summary>
    /// Gets or sets a value indicating whether the component's animations play at their full duration
    /// even when reduced motion is requested.
    /// <br />
    /// The default value is <strong>false</strong>.
    /// </summary>
    /// <remarks>
    /// By default every animation driven by the motion theme variables collapses to a near-zero duration
    /// when the operating system or the browser reports 'prefers-reduced-motion: reduce', which makes the
    /// component appear to change state instantly.
    /// <br />
    /// Setting this to true restores the full durations for this component and its content. Since reduced
    /// motion is an accessibility preference, only opt out of it where the animation carries meaning that
    /// is lost without it.
    /// </remarks>
    [Parameter] public bool ForceAnimation { get; set; }

    /// <summary>
    /// Captures additional HTML attributes to be applied to the rendered element, in addition to the component's parameters.
    /// </summary>
    /// <remarks>
    /// Each entry in the dictionary represents an attribute name and its corresponding value. This
    /// allows customization of the rendered element with other HTML attributes such as alt, title, data-* attributes, and
    /// more.
    /// <br />
    /// Every HTML attribute written on the component lands here. A dictionary passed to this parameter adds its entries
    /// to those, and an attribute written on the component wins over an entry of the same name, however either of them
    /// cases it. The dictionary passed is only read, never changed: its entries are copied in on every render, and so
    /// are those of one assigned to this property from code.
    /// <br />
    /// This dictionary will be used as the value of the <strong>"@attributes"</strong> blazor directive when rendering the root element of the component.
    /// <br />
    /// If an attribute in the dictionary matches a property already set by the component, the value in the
    /// dictionary may override the default.
    /// </remarks>
    [Parameter]
    public Dictionary<string, object> HtmlAttributes
    {
        get => _htmlAttributes ??= [];
        set
        {
            // The component's own dictionary is cleared on every pass, so one handed to it is copied, never taken as it.
            if (ReferenceEquals(value, _htmlAttributes)) return;

            _htmlAttributes?.Clear();

            if (value is null || value.Count == 0) return;

            _htmlAttributes ??= new(value.Count);

            foreach (var attribute in value)
            {
                _htmlAttributes[attribute.Key] = attribute.Value;
            }
        }
    }

    /// <summary>
    /// <see cref="HtmlAttributes"/> as a component's markup splats them: null while there are none, so an instance given
    /// no attribute neither makes a dictionary for them nor walks an empty one on every render.
    /// </summary>
    internal Dictionary<string, object>? SplattedHtmlAttributes => _htmlAttributes is { Count: > 0 } ? _htmlAttributes : null;

    /// <summary>
    /// Gets or sets the unique identifier for the component's root element.
    /// </summary>
    /// <remarks>
    /// Use this property to assign a distinct HTML id attribute to the rendered element. This can be
    /// useful for targeting the element in client-side scripts or for accessibility purposes.
    /// <br />
    /// If the value is null, the root element renders no id unless <see cref="AutoId"/> asks for the
    /// <see cref="UniqueId"/> or the component needs an id of its own to work, in which case it renders the
    /// <see cref="UniqueId"/>.
    /// </remarks>
    [Parameter] public string? Id { get; set; }

    /// <summary>
    /// Gets or sets the CSS style string to apply to the rendered element.
    /// </summary>
    /// <remarks>
    /// Use this property to specify inline CSS styles for the component. The value should be a valid
    /// CSS style declaration, such as "color: red; font-size: 14px;".
    /// <br />
    /// If not set, no additional inline styles are applied.
    /// </remarks>
    [Parameter] public string? Style { get; set; }

    /// <summary>
    /// Gets or sets the tab order index for the component when navigating with the keyboard.
    /// </summary>
    /// <remarks>
    /// Set this property to specify the component's position in the tab sequence.
    /// <br />
    /// If not set, the default tab order is determined by the browser.
    /// </remarks>
    [Parameter] public string? TabIndex { get; set; }

    /// <summary>
    /// Gets or sets the visibility state (visible, hidden, or collapsed) of the component.
    /// </summary>
    /// <remarks>
    /// Use this property to control whether the component is displayed or hidden or completely removed from the DOM.
    /// <br />
    /// The value is determined by the <see cref="BitVisibility"/> enumeration, which specifies the available visibility options.
    /// </remarks>
    [Parameter] public BitVisibility Visibility { get; set; }



    /// <summary>
    /// The parameters of the current pass that the classes above have not taken, handed down to the next base through
    /// <see cref="TakeParametersDictionary"/>. A class sets it right before it calls the base, never while anything
    /// of its own pass can still await, so a pass that overlaps another one never reads the other one's leftovers.
    /// </summary>
    protected internal Dictionary<string, object?>? ParametersCache { get; set; }

    /// <summary>
    /// Takes the parameters of the current pass: the ones a derived class handed down through
    /// <see cref="ParametersCache"/>, or else a dictionary of the given view's own. The cache is cleared as it is
    /// taken, so a pass that throws before reaching this class leaves nothing behind for the next one to apply.
    /// </summary>
    private protected Dictionary<string, object?> TakeParametersDictionary(ParameterView parameters)
    {
        var parametersDictionary = ParametersCache;
        ParametersCache = null;

        if (parametersDictionary is not null) return parametersDictionary;

        // The dictionary the last pass on this thread was done with, filled again rather than one allocated for each pass,
        // or kept by each instance for the rest of its life: a pass of every component of a page comes through here. While
        // a pass holds it the thread has none to hand out, so one that starts meanwhile takes a new one, and a pass that
        // starts while another one of the same component is still running - the earlier one awaiting a setup hook of a
        // derived class - gets one of its own, so no two passes ever share one.
        if (_passParameters is null)
        {
            parametersDictionary = _passParameters = _spareParameters ?? [];
            _spareParameters = null;
        }
        else
        {
            parametersDictionary = [];
        }

        // A host that no longer reaches the component is absent from the view rather than passed as null.
        CascadingParamsHost = null;

        // Filled from the view itself rather than cast from ToDictionary, whose concrete type is no part of its contract.
        // The host of a BitParams is taken here and kept out of the dictionary: every component under a BitParams gets
        // it, and one entry more would grow the dictionary each component keeps to its next size for many of them.
        foreach (var parameter in parameters)
        {
            if (parameter.Name is nameof(CascadingParamsHost))
            {
                CascadingParamsHost = (BitParamsHost?)parameter.Value;
                continue;
            }

            parametersDictionary[parameter.Name] = parameter.Value;
        }

        return parametersDictionary;
    }

    /// <summary>
    /// Gives the thread's dictionary back once a pass is done with it (see <see cref="TakeParametersDictionary"/>),
    /// emptied, so it holds on to none of the pass's values. A dictionary of a pass's own, or one an app's own class
    /// handed down, is simply left behind.
    /// </summary>
    private protected void ReleaseParametersDictionary(Dictionary<string, object?> parametersDictionary)
    {
        if (ReferenceEquals(parametersDictionary, _passParameters) is false) return;

        _passParameters = null;
        parametersDictionary.Clear();
        _spareParameters = parametersDictionary;
    }

    /// <summary>
    /// The number of the latest parameter pass, one counter for every class of the hierarchy. A pass that awaits a setup
    /// hook (a [CallOnSetAsync]) stops once it resumes to find a newer pass started, whichever class that newer pass is
    /// still in: a counter of each class's own would only see it once it reached that class, and let the older pass
    /// apply its stale values to the bases below in the meantime.
    /// </summary>
    /// <remarks>
    /// A ushort rather than an int: two bytes fit in the padding every component already has, where four take each
    /// instance past its next eight bytes. It wraps, and so misses a newer pass only when a multiple of 65,536 of them
    /// started while one pass awaited - and the newest of those still applies its values over the stale ones after it.
    /// </remarks>
    private protected ushort SetParametersPass { get; set; }

    // The dictionary the running pass took from the thread, null between the passes.
    private Dictionary<string, object?>? _passParameters;

    // The one dictionary a thread keeps for the passes run on it, null while one of them holds it.
    [ThreadStatic] private static Dictionary<string, object?>? _spareParameters;

    // The arguments of the events Bit.BlazorUI.Events registers are filled in by System.Text.Json, through setters
    // nothing else calls, so a trimmed app would otherwise lose them and hand every handler empty fields. They are
    // kept from here since every app that uses the library renders at least one of its components.
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitAnimationEventArgs))]
    [DynamicDependency(DynamicallyAccessedMemberTypes.PublicProperties | DynamicallyAccessedMemberTypes.PublicParameterlessConstructor, typeof(BitTransitionEventArgs))]
    public override Task SetParametersAsync(ParameterView parameters)
    {
        _assignedParameters = BitComponentBaseParameter.None;
        _htmlAttributes?.Clear();
        _cascadedHtmlAttributes?.Clear();
        // The dictionary is this pass's own, and removing an entry does not invalidate the enumerator of a dictionary.
        var parametersDictionary = TakeParametersDictionary(parameters);
        try
        {
            foreach (var parameter in parametersDictionary)
            {
                switch (parameter.Key)
                {
                    case nameof(CascadingDir):
                        _assignedParameters |= BitComponentBaseParameter.CascadingDir;
                        var cascadingDir = (BitDir?)parameter.Value;
                        if (CascadingDir != cascadingDir) ClassBuilder.Reset();
                        CascadingDir = cascadingDir;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(AriaLabel):
                        _assignedParameters |= BitComponentBaseParameter.AriaLabel;
                        AriaLabel = (string?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(AutoId):
                        _assignedParameters |= BitComponentBaseParameter.AutoId;
                        AutoId = (bool?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Class):
                        _assignedParameters |= BitComponentBaseParameter.Class;
                        var @class = (string?)parameter.Value;
                        if (Class != @class) ClassBuilder.Reset();
                        Class = @class;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Dir):
                        _assignedParameters |= BitComponentBaseParameter.Dir;
                        var dir = (BitDir?)parameter.Value;
                        if (Dir != dir) ClassBuilder.Reset();
                        Dir = dir;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Disabled):
                        _assignedParameters |= BitComponentBaseParameter.Disabled;
                        var disabled = parameter.Value is true;
                        if (Disabled != disabled) ClassBuilder.Reset();
                        Disabled = disabled;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(ForceAnimation):
                        _assignedParameters |= BitComponentBaseParameter.ForceAnimation;
                        var forceAnimation = parameter.Value is true;
                        if (ForceAnimation != forceAnimation) ClassBuilder.Reset();
                        ForceAnimation = forceAnimation;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    // Merged into the splatted attributes once every other one is in, never taken as the dictionary
                    // itself: HtmlAttributes is cleared on every pass, which would empty the caller's own dictionary. Any
                    // other value under that name - a wrapper splatting one it captured - is an attribute like the rest.
                    case nameof(HtmlAttributes) when parameter.Value is null or IEnumerable<KeyValuePair<string, object>>:
                        _htmlAttributesParameter = (IEnumerable<KeyValuePair<string, object>>?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Id):
                        _assignedParameters |= BitComponentBaseParameter.Id;
                        Id = (string?)parameter.Value;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Style):
                        _assignedParameters |= BitComponentBaseParameter.Style;
                        var style = (string?)parameter.Value;
                        if (Style != style) StyleBuilder.Reset();
                        Style = style;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(TabIndex):
                        _assignedParameters |= BitComponentBaseParameter.TabIndex;
                        var tabindex = (string?)parameter.Value;
                        TabIndex = tabindex;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    case nameof(Visibility):
                        _assignedParameters |= BitComponentBaseParameter.Visibility;
                        var visibility = parameter.Value is BitVisibility visibilityValue ? visibilityValue : default;
                        if (Visibility != visibility) StyleBuilder.Reset();
                        Visibility = visibility;
                        parametersDictionary.Remove(parameter.Key);
                        break;

                    default:
                        HtmlAttributes.Add(parameter.Key, parameter.Value);
                        break;
                }
            }
        }
        finally
        {
            // Every entry is taken by now, a parameter or an attribute; a pass that throws on the way gives the dictionary
            // back as well, emptied, rather than keep its values for the rest of the component's life.
            ReleaseParametersDictionary(parametersDictionary);
        }

        // A pass that leaves the parameter out keeps the dictionary passed before, as it keeps every other parameter.
        AddMissingHtmlAttributes(_htmlAttributesParameter);

        TakeParamsFromScope();

        var restore = RestoreDroppedCascadeParameters();

        return restore.IsCompletedSuccessfully ? RunLifecycleAsync() : SetParametersAfterAsync(restore);
    }

    private async Task SetParametersAfterAsync(Task restore)
    {
        await restore;

        await RunLifecycleAsync();
    }



    // The lifecycle ComponentBase.SetParametersAsync runs once it has assigned the parameters, run here rather than
    // through it: every parameter is assigned by the time this runs, while ComponentBase.SetParametersAsync, handed an
    // empty view, still builds a setter of every [Parameter] property of the type through reflection the first time
    // a type renders - tens of milliseconds per component type on the WebAssembly interpreter of a phone, for setters
    // it never calls. What follows is a copy of ComponentBase's own code (the same in .NET 10 and 11), which
    // BitComponentBaseLifecycleTests holds to the lifecycle of a ComponentBase.
    private bool _isInitialized;

    private Task RunLifecycleAsync()
    {
        if (_isInitialized) return CallOnParametersSetAsync();

        _isInitialized = true;

        return RunInitAndSetParametersAsync();
    }

    private async Task RunInitAndSetParametersAsync()
    {
        OnInitialized();
        var task = OnInitializedAsync();

        if (task.Status != TaskStatus.RanToCompletion && task.Status != TaskStatus.Canceled)
        {
            // Renders once the synchronous part of OnInitializedAsync has run, and only when it has async work left. A
            // task that has already failed renders nothing first, here and in CallOnParametersSetAsync, as ComponentBase
            // does in .NET 10 and 11 alike (the "FailAtOnce" cases of BitComponentBaseLifecycleTests pin it).
            if (task.Status != TaskStatus.Faulted)
            {
                StateHasChanged();
            }

            try
            {
                await task;
            }
            catch
            {
                // A canceled initialization goes on to OnParametersSet as ComponentBase does.
                if (task.IsCanceled is false) throw;
            }
        }

        await CallOnParametersSetAsync();
    }

    private Task CallOnParametersSetAsync()
    {
        OnParametersSet();
        var task = OnParametersSetAsync();

        var shouldAwaitTask = task.Status != TaskStatus.RanToCompletion && task.Status != TaskStatus.Canceled;

        if (task.Status != TaskStatus.Faulted)
        {
            StateHasChanged();
        }

        return shouldAwaitTask ? CallStateHasChangedOnAsyncCompletion(task) : Task.CompletedTask;
    }

    private async Task CallStateHasChangedOnAsyncCompletion(Task task)
    {
        try
        {
            await task;
        }
        catch
        {
            if (task.IsCanceled) return;

            throw;
        }

        StateHasChanged();
    }



    // The event handling ComponentBase.HandleEventAsync does - a render after the handler's synchronous part, and another
    // once a handler that is still running completes - copied here so a handler can say its event changed nothing the
    // component renders (SkipEventRender) and a component that renders where it needs to can turn the renders off
    // (RendersAfterEvents). With neither, it is ComponentBase's own code (the same in .NET 10 and 11), which
    // BitComponentBaseEventTests holds to what a ComponentBase does.
    private bool _skipEventRender;

    /// <summary>
    /// Tells the event being handled that what this part of its handler did changes nothing the component renders, so the
    /// render that follows it is skipped. The render after the synchronous part of a handler (up to its first await) and
    /// the one after its completion are skipped apart: call it before the first await to skip the first, after the last
    /// await to skip the second, and both times to skip both. A handler that finishes without awaiting has the first
    /// only. Call it only when nothing the handler changed is read by the markup - not the component's, not its
    /// <c>ChildContent</c>'s - or the change stays off the screen until the next render.
    /// </summary>
    private protected void SkipEventRender() => _skipEventRender = true;

    /// <summary>
    /// Whether the component renders after each event a handler of it handles, as a ComponentBase does (<see langword="true"/>,
    /// the default). A component that calls <see cref="ComponentBase.StateHasChanged"/> wherever an event changes what it
    /// renders overrides it with <see langword="false"/>, and then no event renders it on its own.
    /// </summary>
    private protected virtual bool RendersAfterEvents => true;

    Task IHandleEvent.HandleEventAsync(EventCallbackWorkItem callback, object? arg)
    {
        // A skip asked for outside a handler (or left by one whose completion another event overtook) is no skip of this
        // event's: the flag only says something about the part of a handler that ran since it was cleared.
        _skipEventRender = false;

        var task = callback.InvokeAsync(arg);
        var shouldAwaitTask = task.Status != TaskStatus.RanToCompletion && task.Status != TaskStatus.Canceled;

        if (TakeEventRender())
        {
            StateHasChanged();
        }

        return shouldAwaitTask ? RenderOnEventCompletion(task) : Task.CompletedTask;
    }

    private async Task RenderOnEventCompletion(Task task)
    {
        try
        {
            await task;
        }
        catch
        {
            if (task.IsCanceled) return;

            throw;
        }

        if (TakeEventRender())
        {
            StateHasChanged();
        }
    }

    // Whether the part of a handler that has just run renders the component, clearing the skip it asked for.
    private bool TakeEventRender()
    {
        var render = RendersAfterEvents && _skipEventRender is false;
        _skipEventRender = false;
        return render;
    }

    /// <summary>
    /// Adds every attribute of the given set the component does not hold yet - the HtmlAttributes parameter - to its splatted attributes, which win over an entry of the same name however either of
    /// them cases it: the render tree treats differently cased names as one attribute, so both would otherwise reach it
    /// and the last one would win.
    /// </summary>
    internal void AddMissingHtmlAttributes(IEnumerable<KeyValuePair<string, object>>? attributes)
    {
        if (attributes is null) return;

        // What an app passes is a dictionary nearly always, walked as one: through the interface every pass allocated an
        // enumerator for it.
        if (attributes is Dictionary<string, object> dictionary)
        {
            foreach (var attribute in dictionary) AddMissingHtmlAttribute(attribute);

            return;
        }

        foreach (var attribute in attributes) AddMissingHtmlAttribute(attribute);
    }

    /// <summary>
    /// <see cref="AddMissingHtmlAttributes"/> for the set a params object cascades, remembering the ones it added so that
    /// they can be let go of outside a pass of the parameters.
    /// </summary>
    internal void AddCascadedHtmlAttributes(Dictionary<string, object>? attributes)
    {
        if (attributes is null) return;

        foreach (var attribute in attributes)
        {
            if (AddMissingHtmlAttribute(attribute)) (_cascadedHtmlAttributes ??= []).Add(attribute.Key);
        }
    }

    private void RemoveCascadedHtmlAttributes()
    {
        if (_cascadedHtmlAttributes is null) return;

        foreach (var name in _cascadedHtmlAttributes) _htmlAttributes?.Remove(name);

        _cascadedHtmlAttributes.Clear();
    }

    private bool AddMissingHtmlAttribute(KeyValuePair<string, object> attribute)
    {
        if (TryFindAttribute(_htmlAttributes, attribute.Key, out _)) return false;

        (_htmlAttributes ??= [])[attribute.Key] = attribute.Value;

        return true;
    }

    /// <summary>
    /// The attributes a component splats on one of its parts: its own, plus every cascaded one it holds under no casing
    /// of the name. The own dictionary is handed back as it is when nothing is added and copied otherwise, so neither
    /// of the two is ever changed.
    /// </summary>
    private protected static Dictionary<string, object>? MergeAttributes(Dictionary<string, object>? own,
                                                                        IEnumerable<KeyValuePair<string, object>>? cascaded)
    {
        if (cascaded is null) return own;

        Dictionary<string, object>? merged = null;

        foreach (var attribute in cascaded)
        {
            if (TryFindAttribute(own, attribute.Key, out _)) continue;

            merged ??= own is null ? [] : new(own);
            merged[attribute.Key] = attribute.Value;
        }

        return merged ?? own;
    }

    /// <summary>
    /// Looks an attribute up by its name the way the render tree matches names, case insensitively, taking the last of
    /// several differently cased spellings as the render tree does - an exact match included. The one definition of
    /// what makes two attribute names the same name, for every set of attributes a component splats.
    /// </summary>
    private protected static bool TryFindAttribute(IEnumerable<KeyValuePair<string, object>>? attributes, string name, out object? value)
    {
        value = null;

        if (attributes is null) return false;

        var found = false;

        // A component's own attributes are a dictionary, mostly an empty one, and a render reads them once for every
        // attribute it resolves against them: walked through the interface, each read allocated an enumerator.
        if (attributes is Dictionary<string, object> dictionary)
        {
            if (dictionary.Count == 0) return false;

            foreach (var attribute in dictionary)
            {
                if (string.Equals(attribute.Key, name, StringComparison.OrdinalIgnoreCase) is false) continue;

                value = attribute.Value;
                found = true;
            }

            return found;
        }

        foreach (var attribute in attributes)
        {
            if (string.Equals(attribute.Key, name, StringComparison.OrdinalIgnoreCase) is false) continue;

            value = attribute.Value;
            found = true;
        }

        return found;
    }



    protected override void OnInitialized()
    {
        RegisterCssStyles();

        // The parts every component shares are asked of the component itself, at this place among the registrars: two
        // delegates every instance of every component allocated.
        StyleBuilder.RegisterShared(this);

        RegisterCssClasses();

        ClassBuilder.RegisterShared(this);

        base.OnInitialized();
    }

    internal void BuildSharedStyle(BitCssParts parts)
    {
        parts.Add(Style);
        parts.Add(Visibility switch
        {
            BitVisibility.Hidden => "visibility:hidden",
            BitVisibility.Collapsed => "display:none",
            _ => null
        });
    }

    internal void BuildSharedClasses(BitCssParts parts)
    {
        parts.Add(RootElementClass);
        parts.Add(Disabled, "bit-dis");
        parts.Add(Dir == BitDir.Rtl, "bit-rtl");
        parts.Add(ForceAnimation, "bit-fam");
        parts.Add(Class);
    }

    protected override void OnAfterRender(bool firstRender)
    {
        IsRendered = true;
        base.OnAfterRender(firstRender);
    }



    /// <summary>
    /// Gets the CSS class name to apply to the root element of the component.
    /// </summary>
    /// <remarks>
    /// Derived classes should override this property to specify the appropriate CSS class for the
    /// root element.
    /// <br />
    /// This value is typically used to control the styling of the component's outermost HTML element.
    /// </remarks>
    protected abstract string RootElementClass { get; }

    /// <summary>
    /// Gets the builder used to construct CSS class attribute values for the element.
    /// </summary>
    /// <remarks>
    /// This property is intended for use by derived classes to manage and compose CSS classes dynamically. 
    /// It is not accessible outside the class hierarchy.
    /// </remarks>
    public ElementClassBuilder ClassBuilder { get; private set; } = new();

    /// <summary>
    /// Gets the builder used to configure inline CSS styles for the element.
    /// </summary>
    /// <remarks>
    /// Use this property to programmatically construct or modify the element's style attributes before rendering.
    /// Changes made through the builder affect the element's appearance in the rendered output.
    /// </remarks>
    public ElementStyleBuilder StyleBuilder { get; private set; } = new();

    /// <summary>
    /// Registers the CSS styles required for the component.
    /// </summary>
    /// <remarks>
    /// Override this method in a derived class to add custom CSS styles during the component's setup or rendering process.
    /// This method is typically called as part of the component's initialization sequence.
    /// </remarks>
    protected virtual void RegisterCssStyles() { }

    /// <summary>
    /// Registers CSS classes for the control. Called during the component's initialization to allow derived classes to
    /// add or modify CSS class assignments.
    /// </summary>
    /// <remarks>
    /// Override this method in a derived class to customize the set of CSS classes applied to the component.
    /// This method is typically invoked as part of the control's setup process and should not be called directly.
    /// </remarks>
    protected virtual void RegisterCssClasses() { }

    /// <summary>
    /// Splices two style parts into the single declaration list a style attribute holds.
    /// </summary>
    /// <remarks>
    /// Two parts landing in the same style attribute are only two declarations while a semicolon stands
    /// between them: a part that was written without a trailing one would otherwise swallow the declaration
    /// that follows it, and the CSS parser drops both.
    /// </remarks>
    internal static string? JoinStyles(string? style, string? extraStyle)
    {
        if (style.HasNoValue()) return extraStyle;

        if (extraStyle.HasNoValue()) return style;

        return style!.TrimEnd().EndsWith(';') ? $"{style} {extraStyle}" : $"{style};{extraStyle}";
    }

    /// <summary>
    /// The style the root has without the style of a passing state of it (Styles.Focused, Styles.Toggled) while
    /// that state is applied, and null otherwise: the steady part of the root's style, followed by Style.
    /// </summary>
    /// <remarks>
    /// A component with a popup renders it as the data-bit-popup-style of its root, which Callouts.ts copies onto
    /// the chain the popup is relocated into in place of the style attribute, so the popup never takes on a look
    /// that comes and goes as the focus moves between the field and the popup itself. An empty string, rather than
    /// null, is what says the root has no steady style to hand the popup at all.
    /// </remarks>
    private protected string? GetPopupStyle(bool inPassingState, string? passingStyle, string? steadyStyle)
    {
        if (inPassingState is false || passingStyle.HasNoValue()) return null;

        return JoinStyles(steadyStyle, Style) ?? string.Empty;
    }

    /// <summary>
    /// Splices two class lists into the single list a class attribute holds.
    /// </summary>
    /// <remarks>
    /// Two lists landing in the same class attribute are only two lists while a space stands between them.
    /// </remarks>
    internal static string? JoinClasses(string? @class, string? extraClass)
    {
        if (@class.HasNoValue()) return extraClass;

        if (extraClass.HasNoValue()) return @class;

        return $"{@class} {extraClass}";
    }

    /// <summary>
    /// Splices space-separated lists of tokens - the ids of an aria-describedby or an aria-owns, the keys of an
    /// aria-keyshortcuts - into the single list the attribute holds, in the order given and leaving out the parts with
    /// nothing in them, and null where none has anything in it.
    /// </summary>
    /// <remarks>
    /// Most inputs and every button read one on each render, so it allocates nothing but the list
    /// (<see cref="BitStringJoin"/>).
    /// </remarks>
    private protected static string? JoinTokenLists(params ReadOnlySpan<string?> lists) => BitStringJoin.Join(' ', lists);

    /// <summary>
    /// The value of an attribute the page wrote as a plain HTML attribute rather than as a parameter of the component.
    /// </summary>
    /// <remarks>
    /// HTML attribute names are case insensitive, and so is the deduplication the render tree does between a splatted
    /// attribute and one the component writes itself, so a differently cased spelling has to be found here too. This is
    /// what lets a component resolve its own value against the splatted one instead of writing a null over it - a null
    /// written over a splatted attribute does not leave that attribute alone, it removes it.
    /// </remarks>
    private protected string? GetSplattedAttribute(string name)
        => TryGetSplattedAttribute(name, out var value) ? value : null;

    /// <summary>
    /// Determines whether the page wrote an attribute as a plain HTML attribute, however it cased its name and whatever
    /// value it gave it - a null or a false included, which is how a page takes an attribute off the element.
    /// </summary>
    private protected bool HasSplattedAttribute(string name) => TryGetSplattedAttribute(name, out _);

    /// <summary>
    /// Looks up an attribute the page wrote as a plain HTML attribute, matching its name case insensitively the way the
    /// render tree does. True whenever the attribute was written, even with a null or a false value, which the value
    /// comes out as null for.
    /// </summary>
    private protected bool TryGetSplattedAttribute(string name, out string? value)
    {
        value = null;

        if (TryFindAttribute(_htmlAttributes, name, out var selected) is false) return false;

        value = StringifyAttributeValue(selected);
        return true;
    }

    /// <summary>
    /// The aria-label the root is named with: the AriaLabel parameter, or else the aria-label the page splatted on.
    /// </summary>
    /// <remarks>
    /// The root's aria-label is written after the splatted attributes, and a null written over a splatted attribute
    /// removes it, so the parameter is resolved against what the page wrote by hand rather than written over it.
    /// </remarks>
    private protected string? ResolveAriaLabel() => AriaLabelOverAttribute ?? GetSplattedAttribute("aria-label");

    /// <summary>
    /// The AriaLabel where it outranks an aria-label the page wrote on the component as a plain attribute, and null
    /// where that attribute names the component instead: the AriaLabel came from a <see cref="BitParams"/>, which
    /// carries a default and never an override.
    /// </summary>
    /// <remarks>
    /// The attribute does not count as setting the parameter, so the cascade supplies the AriaLabel beside it. It is
    /// only for a name that lands on the root, where the attribute is: a component that names a part inside the root
    /// with its AriaLabel reads the parameter itself, since the attribute never reaches that part.
    /// </remarks>
    private protected string? AriaLabelOverAttribute
        => AriaLabel is not null && HasNotBeenSet(nameof(AriaLabel)) && HasOwnAriaLabelAttribute() ? null : AriaLabel;

    // An aria-label among the HtmlAttributes of the params object is as much a default as its AriaLabel is, so it
    // takes nothing from it.
    private bool HasOwnAriaLabelAttribute()
        => GetSplattedAttribute("aria-label").HasValue()
           && _cascadedHtmlAttributes?.Contains("aria-label", StringComparer.OrdinalIgnoreCase) is not true;

    /// <summary>
    /// The direction given to the component itself (on its markup or through a <see cref="BitParams"/>), without the one
    /// cascaded to it that <see cref="Dir"/> falls back to, which is the direction of the page around it.
    /// </summary>
    internal BitDir? OwnDir => _dir;

    /// <summary>
    /// The direction the component knows it is laid out in: true for <see cref="BitDir.Rtl"/>, false for
    /// <see cref="BitDir.Ltr"/>, and null when <see cref="Dir"/> leaves the direction to the page (unset) or to the
    /// content (<see cref="BitDir.Auto"/>), which only the browser knows. A component that knows more than Dir says
    /// (a culture that writes right to left) overrides it, through <see cref="BitCssClasses.ExplicitRtl"/>.
    /// </summary>
    /// <remarks>
    /// The stylesheets follow the direction the component is actually laid out in (<c>:dir(rtl)</c>), so anything
    /// computed from the direction has to as well: a null is never read as left to right. It is handed to a script as
    /// it is, which resolves it off the element when it needs it, or resolved in .NET through
    /// <see cref="IsRtlAsync(IJSRuntime, ElementReference?)"/>.
    /// </remarks>
    internal virtual bool? ExplicitRtl => Dir switch
    {
        BitDir.Rtl => true,
        BitDir.Ltr => false,
        _ => null
    };

    /// <summary>
    /// Whether the component is laid out right to left, read at the moment it matters: the direction
    /// <see cref="ExplicitRtl"/> knows, or else the one the browser resolved for the element (the root unless another
    /// is given), so a page or content that changed direction since the last render is never answered with a stale
    /// value.
    /// </summary>
    /// <remarks>
    /// It costs a round trip whenever the direction is not known, so it is asked only on the path that acts on the
    /// direction (a pointer on a mirrored axis, a measurement), never on every key - a key handler asks through
    /// <see cref="IsRtlArrowAsync"/>. Before the element is rendered, or without a browser, it answers left to right.
    /// </remarks>
    internal async ValueTask<bool> IsRtlAsync(IJSRuntime js, ElementReference? element = null)
    {
        if (ExplicitRtl is { } rtl) return rtl;

        var target = element ?? RootElement;
        if (target.Id is null) return false;

        try
        {
            return await js.BitUtilsIsRtl(target);
        }
        catch (JSException) { }
        catch (JSDisconnectedException) { }
        catch (TaskCanceledException) { }

        return false;
    }

    /// <summary>
    /// Whether the key is a left or right arrow pressed in a right-to-left layout, so that it moves the other way
    /// along the inline axis: false for every other key, without asking, since only those two act on the direction
    /// and <see cref="IsRtlAsync"/> costs a round trip when the direction is not known.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A key handler acts on the answer, and moving the focus is most of what it does with it. While the round trip is
    /// out the user can take the focus elsewhere - a Tab pressed right after the arrow, a click - which the browser
    /// does at once, and the handler would then steal the focus back to the item the arrow was going to: Left at the
    /// first item of a toolbar followed by Tab would land back on the toolbar. So the script answers a horizontal
    /// arrow it has seen overtaken that way (a Tab or a pointer press since it, with the focus no longer where it was
    /// pressed) with a refusal instead of a direction, and this throws an <see cref="OperationCanceledException"/>
    /// for it: the handler stops where it awaited, and Blazor drops an event handler that ends canceled without
    /// reporting it, the way it drops any other cancellation. A handler that has more to do after the key than act on
    /// it - raise a consumer's callback - catches it around the part the key drives.
    /// </para>
    /// <para>
    /// A direction <see cref="ExplicitRtl"/> knows takes no round trip and so is never overtaken; the key is acted on
    /// as it arrives.
    /// </para>
    /// </remarks>
    internal async ValueTask<bool> IsRtlArrowAsync(IJSRuntime js, string? key, ElementReference? element = null)
    {
        if (key is not ("ArrowLeft" or "ArrowRight")) return false;

        if (ExplicitRtl is { } rtl) return rtl;

        var target = element ?? RootElement;
        if (target.Id is null) return false;

        try
        {
            return await js.BitUtilsIsRtlArrow(target);
        }
        catch (JSException ex) when (ex.Message.Contains(UtilsJsRuntimeExtensions.ArrowKeyOvertaken, StringComparison.Ordinal))
        {
            throw new OperationCanceledException("The arrow key was overtaken by the focus moving elsewhere before its direction was known.");
        }
        catch (JSException) { }
        catch (JSDisconnectedException) { }
        catch (TaskCanceledException) { }

        return false;
    }

    /// <summary>
    /// Whether the component is rendered statically - prerendered, or on a page rendered by static SSR - rather than
    /// interactively, as its renderer says (<see cref="ComponentBase.RendererInfo"/>), which is the same for the whole
    /// life of the component.
    /// </summary>
    /// <remarks>
    /// A renderer that does not say - the base renderer throws for it, and so does bUnit's until it is given one, each
    /// with an exception of its own - is answered by the JS runtime instead, which cannot be called during a static
    /// render (<see cref="IJSRuntimeExtensions.IsRuntimeInvalid(IJSRuntime)"/>), rather than failing the component.
    /// </remarks>
    internal bool IsStaticRender(IJSRuntime js)
    {
        try
        {
            return RendererInfo.IsInteractive is false;
        }
        catch (Exception)
        {
            return js.IsRuntimeInvalid();
        }
    }

    /// <summary>
    /// The events an element is activated through: by the pointer, by touch, by the keyboard, and by the click an
    /// assistive technology dispatches. The ones that only follow the pointer or the focus around (a hover, a focus)
    /// are not among them.
    /// </summary>
    /// <remarks>
    /// Matched without regard to case, the way the renderer matches an attribute name, and frozen so the list every
    /// disabled component filters by cannot be changed under it.
    /// </remarks>
    private protected static readonly FrozenSet<string> ActivationEvents = new[]
    {
        "onclick", "ondblclick", "onauxclick", "oncontextmenu",
        "onmousedown", "onmouseup", "onpointerdown", "onpointerup",
        "ontouchstart", "ontouchend",
        "onkeydown", "onkeyup", "onkeypress"
    }.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The attributes the page splatted on the component, less the handlers of the <see cref="ActivationEvents"/>
    /// while the component is <see cref="Disabled"/>. A component whose disabled state makes it unavailable splats its
    /// root with this rather than with <see cref="HtmlAttributes"/>. One whose disabled state also follows another
    /// component's (a tab of a disabled pivot) says so through <see cref="IsActivationDisabled"/>.
    /// </summary>
    /// <remarks>
    /// The pointer-events a disabled class turns off are only one of the ways an event reaches an element: a screen
    /// reader activates what it announces by dispatching a click on it, and an event of an enabled control inside a
    /// disabled container - a click, a key, a press - bubbles up to it. A form element the browser disables is out of
    /// reach of the pointer and the keyboard both, so a disabled component drops the page's handlers of the events
    /// that activate an element rather than run them for a state it announces as unavailable. A component whose
    /// disabled state only switches one of its behaviours off while the content it hosts stays live (a badge on a
    /// button, a tooltip on its anchor, a pane) keeps splatting <see cref="HtmlAttributes"/>, since what bubbles up
    /// to it there is an enabled control's own event.
    /// </remarks>
    private protected Dictionary<string, object>? DisabledAwareHtmlAttributes
    {
        get
        {
            if (SplattedHtmlAttributes is not { } attributes) return null;
            if (IsActivationDisabled is false) return attributes;

            // Read again on every render rather than cached: a component may replace a value of its own HtmlAttributes
            // in place between two renders (BitSlider's aria-label, a BitParams ancestor's attributes), which leaves
            // the dictionary and its count unchanged, and a copy kept from before would render the stale value.
            return LeaveActivationHandlersOut(attributes);
        }
    }

    /// <summary>
    /// Whether the component is unavailable to the page's activation handlers (see <see cref="DisabledAwareHtmlAttributes"/>).
    /// It is <see cref="Disabled"/> unless the component's disabled state also follows another one's.
    /// </summary>
    private protected virtual bool IsActivationDisabled => Disabled;

    // The dictionary itself while it holds no handler of an activation event, so the common case allocates nothing.
    private static Dictionary<string, object> LeaveActivationHandlersOut(Dictionary<string, object> htmlAttributes)
    {
        var hasActivationEvent = false;
        foreach (var name in htmlAttributes.Keys)
        {
            if (ActivationEvents.Contains(name) is false) continue;

            hasActivationEvent = true;
            break;
        }

        if (hasActivationEvent is false) return htmlAttributes;

        Dictionary<string, object> attributes = new(htmlAttributes.Count);
        foreach (var attribute in htmlAttributes)
        {
            if (ActivationEvents.Contains(attribute.Key)) continue;

            attributes.Add(attribute.Key, attribute.Value);
        }

        return attributes;
    }

    // A boolean is the one attribute value the renderer does not write as its text: an attribute is written with no
    // value at all while it is true and left out altogether while it is false, which is what an attribute splatted
    // onto a plain element does. So the two are resolved into the same thing here rather than into the "True" and
    // "False" that ToString would give an attribute the component writes itself.
    private protected static string? StringifyAttributeValue(object? value)
    {
        if (value is bool boolean) return boolean ? string.Empty : null;

        return value?.ToString();
    }

    /// <summary>
    /// Determines whether a tag name is one the renderer builds an element of.
    /// </summary>
    /// <remarks>
    /// A tag name is only a tag name while both the markup it is written into reads it as one and the browser builds
    /// an element of it. The HTML parser only begins a tag at all when a letter follows the "&lt;", and it ends the name
    /// at the first whitespace and the tag at the first "&gt;", so a name carrying either of them would write markup of
    /// its own rather than name an element. What the browser accepts is the narrower of the two and the engines do not
    /// agree on it: the DOM standard now takes any name that begins with a letter and carries no whitespace, "/" or
    /// "&gt;", while the rule it replaced - which WebKit still enforces - is the XML name, and a name refused by
    /// document.createElement throws where the renderer builds the element, taking the whole render batch with it.
    /// So the name is read as what a name is made of rather than as what it must not contain: the ASCII letters and
    /// digits, the four characters that join them in every markup language that has tag names, and the letters and
    /// digits of the other alphabets, which is all a custom element may be named in.
    /// </remarks>
    private protected static bool IsValidElement(string element)
    {
        if (element.Length == 0) return false;

        if (char.IsAsciiLetter(element[0]) is false) return false;

        foreach (var @char in element)
        {
            if (char.IsAsciiLetterOrDigit(@char)) continue;

            if (@char is '-' or '_' or '.' or ':') continue;

            // Everything outside ASCII that is a letter or a digit is a name of some alphabet; the rest of it - the
            // separators, the punctuation, the C1 controls - is refused along with the ASCII symbols and whitespace.
            if (char.IsAscii(@char) is false && char.IsLetterOrDigit(@char)) continue;

            return false;
        }

        return true;
    }

    /// <summary>
    /// Determines whether a tag name is one of the HTML void elements, which are defined to hold no content.
    /// </summary>
    /// <remarks>
    /// A void element is defined to have no content at all, so a closing tag and any child content are invalid markup
    /// in it. The static HTML renderer writes it self-closed and silently drops whatever follows, so a component that
    /// renders a tag the page names asks this before it writes any content into it.
    /// </remarks>
    private protected static bool IsVoidElement(string element)
    {
        return _VoidElements.Contains(element);
    }

    /// <summary>
    /// Resolves the tag a page names for the root of a component that writes content into it.
    /// </summary>
    /// <remarks>
    /// The name is used as written, less its surrounding whitespace, while it is a name a tag can have and one that can
    /// hold content; anything else - a void element included - falls back to the given default.
    /// </remarks>
    private protected static string ResolveContentElement(string? element, string fallback)
    {
        element = element?.Trim();

        return element.HasValue() && IsValidElement(element!) && IsVoidElement(element!) is false ? element! : fallback;
    }

    // The obsolete four (basefont, bgsound, frame and keygen) are in the list the HTML parser itself treats as void,
    // so a browser drops their content just the same and they belong here with the rest.
    private static readonly HashSet<string> _VoidElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "area", "base", "basefont", "bgsound", "br", "col", "embed", "frame", "hr",
        "img", "input", "keygen", "link", "meta", "param", "source", "track", "wbr"
    };



    /// <summary>
    /// Determines whether the specified parameter has not been assigned a value by the markup on this render.
    /// </summary>
    /// <remarks>
    /// The answer covers every parameter of the component, whichever class in its hierarchy declares it: the shared
    /// parameters of <see cref="BitComponentBase"/>, those of an intermediate base such as
    /// <see cref="BitInputBase{TValue}"/>, and the ones the component declares itself. So it is the same whatever
    /// the static type of the reference it is called through.
    /// </remarks>
    /// <param name="name">
    /// The name of the parameter to check. Cannot be null.
    /// </param>
    /// <returns>
    /// true if the parameter has not been set; otherwise, false.
    /// </returns>
    public virtual bool HasNotBeenSet(string name)
    {
        return IsSetByMarkup(name) is false;
    }



    /// <summary>
    /// Asynchronously releases the unmanaged resources used by the object and optionally releases the managed resources.
    /// </summary>
    /// <remarks>
    /// Call this method when you are finished using the object to ensure that all resources are released promptly.
    /// After calling DisposeAsync, the object should not be used further.
    /// </remarks>
    /// <returns>
    /// A ValueTask that represents the asynchronous dispose operation.
    /// </returns>
    public async ValueTask DisposeAsync()
    {
        IsDisposing = true;

        // The host of a BitParams the component took its params object from tells it of no change from now on.
        _paramsHostReader?.Leave();

        try
        {
            await DisposeAsync(true);
        }
        // A circuit on its way down cancels the interop calls that are still in flight rather than refusing them
        // with a JSDisconnectedException, so a component unregistering its listeners is answered with a
        // cancellation - which the renderer then logs as an unhandled disposal error. Every DisposeAsync
        // override would otherwise have to catch it beside the JSDisconnectedException it already catches, and
        // there is nothing a disposal could do about it in any case: the component is going, and so is the page.
        catch (OperationCanceledException) { }
        finally
        {
            GC.SuppressFinalize(this);
        }
    }

    /// <summary>
    /// Releases the unmanaged resources used by the object and optionally releases the managed resources asynchronously.
    /// </summary>
    /// <remarks>
    /// Override this method to provide custom asynchronous resource cleanup logic.
    /// This method is called by DisposeAsync().
    /// </remarks>
    /// <param name="disposing">
    /// true to release both managed and unmanaged resources; false to release only unmanaged resources.
    /// </param>
    /// <returns>
    /// A ValueTask that represents the asynchronous dispose operation.
    /// </returns>
    protected virtual ValueTask DisposeAsync(bool disposing)
    {
        IsDisposed = true;
        return ValueTask.CompletedTask;
    }
}
