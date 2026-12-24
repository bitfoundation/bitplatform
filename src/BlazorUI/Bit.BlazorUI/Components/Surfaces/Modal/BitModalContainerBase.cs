using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Routing;
using Microsoft.Extensions.Logging;

namespace Bit.BlazorUI;

/// <summary>
/// The shared base for a container component that renders the modals shown through a modal service.
/// </summary>
/// <typeparam name="TReference">The concrete modal reference type managed by the matching service.</typeparam>
/// <typeparam name="TParameters">The parameters type used to customize the rendered modals.</typeparam>
public abstract class BitModalContainerBase<TReference, TParameters> : ComponentBase, IDisposable
    where TReference : BitModalReferenceBase<TReference, TParameters>
    where TParameters : class, new()
{
    private bool _disposed;
    private readonly List<TReference> _modalRefs = [];

    // The service this container attached to - when it initialized, or the first one it was handed after that - which is
    // the one it detaches from on dispose whatever ModalService answers by then.
    private BitModalServiceBase<TReference, TParameters>? _service;

    private TParameters? _lastModalParameters;
    private readonly Dictionary<TReference, TParameters?> _mergedParametersCache = [];

    // How many times the modals were refreshed - all of them, and each one on its own. A modal renders only when
    // something of its own changed (BitModalContainerEntry), and a refresh is a change even where the merge hands
    // back the very object it had before: the parameters of a modal shown with no container-level ones, changed in
    // place.
    private int _refreshes;
    private readonly Dictionary<TReference, int> _modalRefreshes = [];

    // What each rendered modal is handed to report its exit animation played, and the modals the service has
    // closed that are still in the page for that animation to play.
    private readonly Dictionary<TReference, BitModalExit> _exits = [];
    private readonly HashSet<TReference> _leaving = [];

    // How long a closed modal is kept in the page at most, should it never start closing - a modal whose content
    // threw, or one that is not going to render again. A modal that has started (BitModalExit.Closing) is the one
    // that says when it is out of the way instead: its close sequence makes several round trips to the browser
    // before the animation even starts, which a deadline counted from here would cut short on a slow circuit.
    private static readonly TimeSpan _exitTimeout = TimeSpan.FromSeconds(1.5);

    // The path the app was on when this container last looked. A modal belongs to the page it was opened from,
    // so a change of this - and only of this, not of a query string or a fragment - closes the modals that
    // didn't ask to outlive it.
    private string? _currentPath;

    // Whether the container has told the developer that its service was changed after it initialized, which it
    // reports once rather than on every render that still hands it the other one.
    private bool _hasReportedServiceChange;



    // Resolved through the provider rather than injected, for the same reason the snack bar does it: a
    // container has to keep working in a host that has no router at all - a MAUI window, a test bed - where
    // injecting a NavigationManager would take the whole container down over a feature it never uses.
    [Inject] private IServiceProvider _serviceProvider { get; set; } = default!;

    private NavigationManager? _navigationManager;

    // Resolved the same optional way as the navigation manager above: a host that registered no logging is
    // still a host this container works in.
    private ILogger? _logger;



    /// <summary>
    /// The defaults of every modal this container renders - the house style: a maximum width, a close button, a
    /// position. The parameters of one showing win over them.
    /// </summary>
    [Parameter] public TParameters ModalParameters { get; set; } = new();



    /// <summary>
    /// The modal service this container renders modals for, or null when there is none: a container without a
    /// service renders nothing, and reports the misuse through the app's logging instead of throwing.
    /// </summary>
    protected abstract BitModalServiceBase<TReference, TParameters>? ModalService { get; }

    /// <summary>
    /// Merges the per-modal parameters (taking precedence) with the container-level <see cref="ModalParameters"/>.
    /// </summary>
    protected abstract TParameters? MergeParameters(TParameters? modalParameters, TParameters? containerParameters);

    /// <summary>
    /// Whether the given modal asked to be closed when the app navigates somewhere else, or <c>null</c> where it
    /// said nothing - in which case it is closed, which is what a modal belonging to the page it was opened from
    /// wants. The base type has no opinion on what a set of parameters looks like, so a concrete container reads
    /// this from the parameters its modals are shown with.
    /// </summary>
    protected virtual bool? GetCloseOnNavigation(TReference modalRef) => null;

    /// <summary>
    /// The modals this container renders, in the order they were opened - a closed one still playing its exit
    /// animation included, which is the only time a container holds a closed one.
    /// </summary>
    protected IReadOnlyList<TReference> ModalReferences => _modalRefs;



    /// <summary>
    /// Returns the merged parameters for the given modal reference, caching the result so that the
    /// cascading value keeps a stable identity across renders and doesn't force the whole modal
    /// subtree to re-render. The cache is invalidated when the container's <see cref="ModalParameters"/>
    /// reference changes.
    /// </summary>
    protected TParameters? GetMergedParameters(TReference modalRef)
    {
        if (!ReferenceEquals(_lastModalParameters, ModalParameters))
        {
            _lastModalParameters = ModalParameters;
            _mergedParametersCache.Clear();
            _refreshes++;
        }

        if (_mergedParametersCache.TryGetValue(modalRef, out var merged)) return merged;

        merged = MergeParameters(modalRef.Parameters, ModalParameters);
        _mergedParametersCache[modalRef] = merged;
        return merged;
    }

    /// <summary>
    /// Invalidates the memoized merged parameters for all open modals and re-renders them.
    /// Call this after mutating <see cref="ModalParameters"/> (or a modal reference's parameters) in place,
    /// since such mutations don't change the object reference and therefore aren't detected automatically.
    /// </summary>
    public Task Refresh()
    {
        if (_disposed) return Task.CompletedTask;

        return InvokeAsync(() =>
        {
            _mergedParametersCache.Clear();
            _refreshes++;
            StateHasChanged();
        });
    }

    /// <summary>
    /// Invalidates the memoized merged parameters for a specific modal reference and re-renders the modals.
    /// Call this after mutating the parameters of a single modal in place.
    /// </summary>
    public Task Refresh(TReference modalRef)
    {
        if (_disposed) return Task.CompletedTask;

        return InvokeAsync(() =>
        {
            _mergedParametersCache.Remove(modalRef);

            // Only for a modal this container holds: a count kept for any other would outlive it until the
            // container goes.
            if (_modalRefs.Contains(modalRef))
            {
                _modalRefreshes[modalRef] = _modalRefreshes.GetValueOrDefault(modalRef) + 1;
            }

            StateHasChanged();
        });
    }



    /// <summary>
    /// The modals this container currently renders, in the order they were opened.
    /// </summary>
    internal IReadOnlyList<TReference> GetOpenModals()
    {
        // A closed modal still playing its exit animation is in the page, but it is not open.
        return _leaving.Count == 0 ? _modalRefs : _modalRefs.Where(m => _leaving.Contains(m) is false).ToList();
    }

    /// <summary>
    /// What the modal rendered for the given reference reports its exit animation played through; see
    /// <see cref="BitModalExit"/>.
    /// </summary>
    private BitModalExit GetExit(TReference modalRef)
    {
        if (_exits.TryGetValue(modalRef, out var exit)) return exit;

        exit = new BitModalExit(() => _ = InvokeAsync(() =>
        {
            if (_leaving.Contains(modalRef)) Remove(modalRef);
        }));

        _exits[modalRef] = exit;

        return exit;
    }

    /// <summary>
    /// Renders every modal this container holds, in the order they were opened, each with everything it expects from
    /// its container: the reference, the merged parameters, and the hold on its exit that lets it play its exit
    /// animation before the container takes it out of the page.
    /// </summary>
    /// <remarks>
    /// Each modal is keyed by its id, so a modal keeps its state while the ones around it come and go, and renders
    /// only when something of its own changed - its parameters, a refresh, its closing - rather than with every
    /// render of the container.
    /// <br/>
    /// A container that cascades the reference and the parameters by hand instead still renders its modals, but it
    /// has no way of hearing one out: a modal it renders is taken out of the page the moment it is closed, with no
    /// exit animation.
    /// </remarks>
    protected RenderFragment RenderModals() => builder =>
    {
        foreach (var modalRef in _modalRefs)
        {
            BuildModal(builder, modalRef, key: true);
        }
    };

    /// <summary>
    /// Renders every modal this container holds the way <see cref="RenderModals()"/> does, each inside markup of the
    /// container's own: the template is rendered once per modal, and renders the modal itself through
    /// <see cref="BitModalContainerItem{TReference}.Modal"/>.
    /// <code>
    /// @(RenderModals(item =&gt; @&lt;div class="modal-frame"&gt;@item.Modal&lt;/div&gt;))
    /// </code>
    /// </summary>
    /// <remarks>
    /// The markup of each modal is keyed by the modal's id here, so the template needs no key of its own. It renders
    /// with every render of the container, while the modal inside it renders only when something of its own changed.
    /// </remarks>
    protected RenderFragment RenderModals(RenderFragment<BitModalContainerItem<TReference>> template)
    {
        // A container that has no template to frame its modals in renders them as they are, rather than throw out of
        // its render (a component never throws).
        if (template is null) return RenderModals();

        return builder =>
        {
            foreach (var modalRef in _modalRefs)
            {
                var item = new BitModalContainerItem<TReference>(modalRef, modalBuilder => BuildModal(modalBuilder, modalRef, key: false));

                builder.OpenComponent<BitModalContainerSlot>(0);
                builder.SetKey(modalRef.Id);
                builder.AddComponentParameter(1, BitModalContainerSlot.ChildContentName, template(item));
                builder.CloseComponent();
            }
        };
    }

    private void BuildModal(RenderTreeBuilder builder, TReference modalRef, bool key)
    {
        // A fragment kept from an earlier render can still render a modal the container has let go of since, and the
        // exit and the parameters looked up for it here would then be kept until the container goes.
        if (_modalRefs.Contains(modalRef) is false) return;

        builder.OpenComponent<BitModalContainerEntry<TReference, TParameters>>(0);
        if (key)
        {
            builder.SetKey(modalRef.Id);
        }
        builder.AddComponentParameter(1, BitModalContainerEntry<TReference, TParameters>.ReferenceName, modalRef);
        builder.AddComponentParameter(2, BitModalContainerEntry<TReference, TParameters>.ParametersName, GetMergedParameters(modalRef));
        builder.AddComponentParameter(3, BitModalContainerEntry<TReference, TParameters>.ExitName, GetExit(modalRef));
        builder.AddComponentParameter(4, BitModalContainerEntry<TReference, TParameters>.VersionName, _refreshes + _modalRefreshes.GetValueOrDefault(modalRef));
        builder.CloseComponent();
    }

    /// <summary>
    /// The parameters the given modal effectively carries: its own merged with the container-level ones. This
    /// is what the service reads for the options it acts on itself, so that a container-level default reaches
    /// them the same way it reaches the ones the modal renders with.
    /// </summary>
    internal TParameters? GetEffectiveParameters(TReference modalRef)
    {
        return GetMergedParameters(modalRef);
    }

    internal void InjectPersistentModals(IReadOnlyList<TReference> modals)
    {
        foreach (var modalRef in modals)
        {
            if (modalRef.IsClosed) continue;

            if (_modalRefs.Contains(modalRef)) continue;

            _modalRefs.Add(modalRef);
        }
    }



    protected override void OnInitialized()
    {
        base.OnInitialized();

        if (ModalService is not { } service)
        {
            // No service to render the modals of: the container renders nothing, the way an empty element does, and
            // tells the developer what is missing instead of throwing (a component never throws). A Service handed to
            // it later is taken up then (OnParametersSet).
            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                "The container has no service to render the modals of - none is registered and none is handed to it - so it " +
                "renders nothing: call AddBitBlazorUIServices, or hand the container a Service of its own.");

            return;
        }

        AttachService(service);
    }

    // Starts rendering the modals of the service: once, with the first service the container is given.
    private void AttachService(BitModalServiceBase<TReference, TParameters> service)
    {
        _service = service;

        _service.InitContainer(this);

        _service.OnAddModal += OnModalAdd;
        _service.OnCloseModal += OnCloseModal;

        _logger = (_serviceProvider?.GetService(typeof(ILoggerFactory)) as ILoggerFactory)?.CreateLogger(GetType());

        _navigationManager = _serviceProvider?.GetService(typeof(NavigationManager)) as NavigationManager;

        if (_navigationManager is not null)
        {
            _currentPath = GetPath(_navigationManager.Uri);
            _navigationManager.LocationChanged += OnLocationChanged;
        }
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        // A container that had no service when it initialized (a Service the page creates after an await) takes up the
        // first one it is handed, rather than drop every modal shown through it.
        if (_service is null && _disposed is false && ModalService is { } service)
        {
            AttachService(service);
            return;
        }

        // The modals rendered here belong to the service they were shown through, and moving them to another one
        // halfway through their lives is not something either service could make sense of. So the container stays
        // with the service it initialized with, and tells the developer once, rather than throw.
        if (_service is not null && _hasReportedServiceChange is false && ReferenceEquals(_service, ModalService) is false)
        {
            _hasReportedServiceChange = true;

            BitDiagnostics.ReportMisuse(_serviceProvider, GetType(),
                "The modal service of a modal container cannot change after the container has initialized, so it keeps " +
                "rendering the modals of the one it started with. Give the container a @key of the service to mount a new one for it instead.");
        }
    }

    protected override void OnAfterRender(bool firstRender)
    {
        base.OnAfterRender(firstRender);

        // Everything in the list is on the screen by the time this runs, which is what a caller waiting to
        // reach the content of a modal it has just shown is waiting for. Reporting it more than once costs
        // nothing: only the first render of a modal is the one that completes its task.
        foreach (var modalRef in _modalRefs)
        {
            modalRef.MarkRendered();
        }
    }



    private Task OnModalAdd(TReference modalRef)
    {
        // Only the container the service is currently rendering through takes new modals. Mounting more than
        // one container is not supported, and without this every one of them would render the same modal.
        if (_disposed || _service?.IsActiveContainer(this) is not true) return Task.CompletedTask;

        return InvokeAsync(() =>
        {
            if (_modalRefs.Contains(modalRef)) return;

            _modalRefs.Add(modalRef);
            StateHasChanged();
        });
    }

    private Task OnCloseModal(TReference modalRef)
    {
        if (_disposed) return Task.CompletedTask;

        return InvokeAsync(() =>
        {
            // A modal that is on the screen leaves it the way it came in: it is kept in the page, closed, until it
            // reports that its exit animation played. The service is done with it either way - its result is in and
            // it is no longer one of the open modals. A modal that never made it onto the screen, or one that has
            // already played its way out (the user dismissed it, and it took itself off before the service heard of
            // it), has nothing left to play and goes at once - and so does one rendered by a container that never
            // handed it a BitModalExit (one that cascades by hand rather than through RenderModals), which has no
            // way of hearing that it played its way out.
            if (_modalRefs.Contains(modalRef) &&
                modalRef.Rendered.IsCompletedSuccessfully && modalRef.Rendered.Result &&
                _exits.TryGetValue(modalRef, out var exit) && exit.HasLeft is false)
            {
                if (_leaving.Add(modalRef) is false) return;

                StateHasChanged();

                _ = RemoveAfterTimeout(modalRef);

                return;
            }

            Remove(modalRef);
        });
    }

    private void Remove(TReference modalRef)
    {
        _modalRefs.Remove(modalRef);
        _mergedParametersCache.Remove(modalRef);
        _modalRefreshes.Remove(modalRef);
        _exits.Remove(modalRef);
        _leaving.Remove(modalRef);

        StateHasChanged();
    }

    private async Task RemoveAfterTimeout(TReference modalRef)
    {
        await Task.Delay(_exitTimeout);

        if (_disposed) return;

        await InvokeAsync(() =>
        {
            if (_leaving.Contains(modalRef) is false) return;

            if (_exits.TryGetValue(modalRef, out var exit) && exit.IsClosing) return;

            Remove(modalRef);
        });
    }

    // A modal belongs to the page it was opened from: leaving that page leaves the modal saying nothing about
    // the page it is now lying over, so it is closed with the rest of what is being left behind. Only a change
    // of path counts - a query string or a fragment changed on the same page is still the same page - and a
    // modal that asked to outlive the route change is left alone.
    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (_disposed) return;

        var newPath = GetPath(e.Location);

        if (string.Equals(_currentPath, newPath, StringComparison.OrdinalIgnoreCase)) return;

        _currentPath = newPath;

        foreach (var modalRef in _modalRefs.ToArray())
        {
            if (modalRef.IsClosed) continue;

            var closeOnNavigation = GetCloseOnNavigation(modalRef);

            if (closeOnNavigation is false) continue;

            // A persistent modal is the one thing that outlives the container it happens to be rendering in,
            // and closing it here would end it for good rather than move it: a closed modal stops being
            // tracked, so no later container takes it back on. It goes only where it asked to, which is the
            // same exemption the teardown below makes.
            if (closeOnNavigation is null && modalRef.Persistent) continue;

            CloseInBackground(modalRef);
        }
    }

    // Closing is asynchronous and both callers - the navigation handler and the teardown - are not, so the
    // task is awaited here rather than dropped: an unobserved failure of a consumer's close handler would
    // otherwise resurface much later, on the finalizer thread, with nothing left to say where it came from.
    private async void CloseInBackground(TReference modalRef)
    {
        try
        {
            await _service!.Close(modalRef);
        }
        catch (ObjectDisposedException) { } // the scope went away with the modal; nothing left to close
        catch (Exception ex)
        {
            // Not Debug.WriteLine: that call is compiled out of a release build, and this is the only report
            // a consumer's failing close handler gets. The service goes to the trouble of collecting those
            // failures and rethrowing them together, and they would otherwise end here in silence.
            _logger?.LogError(ex, "A close handler threw while closing a modal the container left behind.");
        }
    }

    private string? GetPath(string uri)
    {
        return _navigationManager?.ToAbsoluteUri(uri).AbsolutePath.TrimEnd('/');
    }



    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed || disposing is false) return;

        _disposed = true;

        if (_service is not null)
        {
            _service.OnAddModal -= OnModalAdd;
            _service.OnCloseModal -= OnCloseModal;
            _service.RemoveContainer(this);
        }

        if (_navigationManager is not null)
        {
            _navigationManager.LocationChanged -= OnLocationChanged;
            _navigationManager = null;
        }

        // The modals this container was rendering are off the screen the moment it is gone. A persistent one
        // is meant to survive that and is re-injected into the next container that mounts, but every other one
        // is over - and left unclosed it would leave whoever is awaiting its Result waiting forever. The
        // handlers are already detached above, so closing them here doesn't reach back into this container.
        foreach (var modalRef in _modalRefs.ToArray())
        {
            if (modalRef.Persistent || modalRef.IsClosed) continue;

            CloseInBackground(modalRef);
        }

        _modalRefs.Clear();
        _mergedParametersCache.Clear();
        _modalRefreshes.Clear();
        _exits.Clear();
        _leaving.Clear();
    }
}
