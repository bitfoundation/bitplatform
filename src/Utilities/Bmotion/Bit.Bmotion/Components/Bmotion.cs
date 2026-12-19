using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace Bit.Bmotion;
/// <summary>
/// The primary animation component. It renders no element of its own: the consumer authors the
/// animated element inside <see cref="ChildContent"/> and Bmotion automatically injects the
/// engine wiring (element id, the initial pre-first-paint inline style, and <c>pathLength</c>
/// for path drawing) into the first root HTML element by rewriting the child content's
/// render-tree frames - no attribute splatting required.
/// Animation math runs in the C# <see cref="BmotionAnimationEngine"/>; JS is used only
/// for DOM style mutation, pointer/focus events, viewport observation and FLIP.
/// </summary>
public sealed partial class Bmotion : ComponentBase, IAsyncDisposable
{
    // ── Injected services ──────────────────────────────────────────────────────
    // Taken from BitBmotion.GetBmotionServices rather than injected one by one, so the element also animates in a
    // WebAssembly app that lazy loads Bit.Bmotion and so never called AddBitBmotionServices. Taken as the services are
    // injected, so a missing registration still fails when the component is created, as an injected service does.
    [Inject]
    private IServiceProvider Services
    {
        set
        {
            var services = BitBmotion.GetBmotionServices(value);
            Engine = services.GetRequiredService<BmotionAnimationEngine>();
            Interop = services.GetRequiredService<IBmotionInterop>();
            LayoutRegistry = services.GetRequiredService<BmotionLayoutRegistry>();
            Options = services.GetRequiredService<BmotionOptions>();
            PrerenderState = services.GetRequiredService<BmotionPrerenderState>();
        }
    }
    private BmotionAnimationEngine Engine { get; set; } = null!;
    private IBmotionInterop Interop { get; set; } = null!;
    private BmotionLayoutRegistry LayoutRegistry { get; set; } = null!;
    private BmotionOptions Options { get; set; } = null!;
    private BmotionPrerenderState PrerenderState { get; set; } = null!;
    [Inject] private ILogger<Bmotion>? Logger { get; set; }

    // ── Cascaded contexts ──────────────────────────────────────────────────────
    [CascadingParameter] private BmotionPresenceContext? PresenceCtx { get; set; }
    [CascadingParameter] private BmotionVariantContext? InheritedVariantCtx { get; set; }

    /// <summary>
    /// The ancestor variant context this element actually participates in - <c>null</c> when
    /// <see cref="Inherit"/> is <c>false</c>, which is the single place the opt-out is enforced:
    /// every consumer of the cascade (initial style, enter animation, variant re-resolution,
    /// stagger registration and named-variant lookup) reads it through here.
    /// </summary>
    private BmotionVariantContext? VariantCtx => Inherit ? InheritedVariantCtx : null;
    [CascadingParameter] private BmotionConfigContext? ConfigCtx { get; set; }
    [CascadingParameter] private BmotionLayoutGroupContext? LayoutGroupCtx { get; set; }

    // ── Core rendering parameters ────────────────────────────────────────────
    /// <summary>
    /// Optional stable id for the animated element (otherwise a unique one is generated, or an
    /// <c>id</c> authored on the element itself is adopted) so external CSS/JS and programmatic
    /// APIs can target it by selector. The id is the element's engine identity, so changing it
    /// after first render is unsupported.
    /// </summary>
    [Parameter] public string? Id { get; set; }

    /// <summary>
    /// The child content that authors the animated element. The first root HTML element receives
    /// the engine wiring automatically (id, initial style - merged before any <c>style</c> you
    /// author, so yours wins conflicts - and <c>pathLength</c>); additional root nodes render
    /// unchanged. The root being animated must be a plain element, not a component.
    /// </summary>
    [Parameter] public RenderFragment? ChildContent { get; set; }

    // ── Animation targets ──────────────────────────────────────────────────────
    [Parameter] public BmotionTarget? Initial { get; set; }
    [Parameter] public BmotionTarget? Animate { get; set; }
    [Parameter] public BmotionTarget? Exit { get; set; }

    // ── Gesture states ─────────────────────────────────────────────────────────
    [Parameter] public BmotionTarget? WhileHover { get; set; }
    [Parameter] public BmotionTarget? WhileTap { get; set; }
    [Parameter] public BmotionTarget? WhileFocus { get; set; }
    [Parameter] public BmotionTarget? WhileDrag { get; set; }
    [Parameter] public BmotionTarget? WhileInView { get; set; }

    /// <summary>
    /// If <c>true</c>, <see cref="WhileInView"/> fires only once and never deactivates.
    /// Shorthand for <c>Viewport = new BmotionViewport { Once = true }</c>.
    /// </summary>
    [Parameter] public bool Once { get; set; }

    /// <summary>
    /// Advanced viewport options for <see cref="WhileInView"/> (margin, amount, once).
    /// When set, <see cref="Once"/> is ignored in favour of <c>Viewport.Once</c>.
    /// </summary>
    [Parameter] public BmotionViewport? Viewport { get; set; }

    // ── Transition ─────────────────────────────────────────────────────────────
    [Parameter] public BmotionTransition? Transition { get; set; }

    /// <summary>
    /// A ready-made animation (see <see cref="BmotionPresets"/>) supplying the targets, viewport options and transition
    /// this element doesn't set itself - anything set on the component wins over the preset's:
    /// <code>
    /// &lt;Bmotion Preset="BmotionPresets.Slide(BmotionEdge.Bottom)" Transition="Bm.Spring(bounce: 0.3)"&gt;...&lt;/Bmotion&gt;
    /// </code>
    /// </summary>
    [Parameter] public BmotionPreset? Preset { get; set; }

    /// <summary>
    /// What this element does when motion is reduced (see <see cref="BmotionOptions.ReducedMotion"/> and
    /// <see cref="BmotionConfig"/>): <see cref="BmotionReducedMotionBehavior.Reduce"/> - the default - lands movement,
    /// scaling, rotation and size changes at once and keeps fades, colours and filters;
    /// <see cref="BmotionReducedMotionBehavior.Instant"/> lands everything at once, fades too (decorative motion, a large
    /// crossfade); <see cref="BmotionReducedMotionBehavior.Full"/> keeps the whole animation (motion that carries
    /// information: a progress bar filling, an element following a drag). Unset, the <see cref="Preset"/>'s applies.
    /// It decides <em>how</em> motion is reduced here, never <em>whether</em> it is - that stays the user's and the app's.
    /// </summary>
    [Parameter] public BmotionReducedMotionBehavior? ReducedMotion { get; set; }

    /// <summary>
    /// Drives <see cref="Animate"/> from <b>scroll position instead of time</b>, on the browser's
    /// native <c>ScrollTimeline</c>/<c>ViewTimeline</c> where available - so the animation runs off
    /// the main thread with no scroll handler and no per-frame interop:
    /// <code>
    /// &lt;Bmotion Timeline="BmotionScrollTimeline.Page()" Animate="Bm.To(scaleX: [0, 1])"&gt;
    ///     &lt;div class="progress-bar" /&gt;
    /// &lt;/Bmotion&gt;
    /// </code>
    /// Only transform components and <c>opacity</c> can be scroll-driven (they are what the browser
    /// can interpolate for us); a target touching anything else falls back to the ordinary
    /// time-based path. <see cref="Transition"/> is not used while a timeline is attached - scroll
    /// position <em>is</em> the progress. See <see cref="BmotionScrollTimeline"/>.
    /// </summary>
    [Parameter] public BmotionScrollTimeline? Timeline { get; set; }

    /// <summary>
    /// What this element renders while the page is prerendered or statically rendered on the server,
    /// overriding <see cref="BmotionOptions.Prerender"/> (<c>null</c>, the default, follows it):
    /// <c>Initial</c>, at rest (<see cref="BmotionPrerenderMode.Final"/>), or playing its enter animation
    /// in CSS (<see cref="BmotionPrerenderMode.Animate"/>).
    /// <para>
    /// An element prerendered at rest is also taken over at rest by the interactive runtime, so its
    /// enter animation isn't replayed - and <see cref="OnAnimationStart"/>/<see cref="OnAnimationComplete"/>
    /// don't fire for it. An enter animation that repeats forever is the exception: it has no resting
    /// state, so the runtime restarts it. Read when the element mounts.
    /// </para>
    /// </summary>
    [Parameter] public BmotionPrerenderMode? Prerender { get; set; }

    // ── Variants ─────────────────────────────────────────────────────────────
    [Parameter] public BmotionVariants? Variants { get; set; }

    /// <summary>
    /// Active variant name - the razor-literal-friendly way to drive variants:
    /// <c>State="@(_open ? "open" : "closed")"</c>. Equivalent to a variant-name
    /// <see cref="Animate"/> target (<see cref="Animate"/> wins when both are set) and
    /// propagates to descendant Bmotion components like any variant label.
    /// </summary>
    [Parameter] public string? State { get; set; }

    /// <summary>
    /// Initial variant name (razor-literal friendly). <see cref="Initial"/> wins when both are set.
    /// </summary>
    [Parameter] public string? InitialState { get; set; }

    /// <summary>
    /// Per-component data passed to dynamic variants (entries added via
    /// <see cref="BmotionVariants.Add(string, Func{object?, BmotionProps})"/>).
    /// </summary>
    [Parameter] public object? Custom { get; set; }

    /// <summary>
    /// Whether this element takes part in an ancestor's variant tree - motion.dev's <c>inherit</c>.
    /// Default <c>true</c>: an active variant label cascading from above selects this element's
    /// matching variant and its stagger slot. Set <c>false</c> to cut the element out of the
    /// cascade, so it only ever animates what its own <c>Animate</c>/<c>State</c> says - useful for
    /// a subtree that must keep its own timing while sitting inside an orchestrating parent.
    /// <para>
    /// Cutting the link is one-directional: descendants of this element still inherit from the
    /// variants <em>it</em> defines.
    /// </para>
    /// </summary>
    [Parameter] public bool Inherit { get; set; } = true;

    // ── Motion-value bindings ──────────────────────────────────────────────────
    /// <summary>
    /// Binds motion values to engine properties ("x", "opacity", "rotate", …) - the equivalent of
    /// motion.dev's <c>style={{ x }}</c>. Every value change is flushed straight to the element
    /// on the next frame without re-rendering the component:
    /// <code>
    /// &lt;Bmotion Values='new() { ["x"] = _x, ["opacity"] = _fade }'&gt;
    ///     &lt;div class="box" /&gt;
    /// &lt;/Bmotion&gt;
    /// </code>
    /// </summary>
    [Parameter] public Dictionary<string, BmotionValue<double>>? Values { get; set; }

    /// <summary>
    /// Binds string motion values - typically <see cref="Bm.Template"/> composites - to CSS
    /// properties ("filter", "clipPath", "boxShadow", …), the equivalent of motion.dev's
    /// <c>useMotionTemplate</c>. Every change is flushed straight to the element on the next
    /// frame without re-rendering the component:
    /// <code>
    /// &lt;Bmotion StringValues='new() { ["filter"] = _filter }'&gt;
    ///     &lt;div class="box" /&gt;
    /// &lt;/Bmotion&gt;
    /// </code>
    /// </summary>
    [Parameter] public Dictionary<string, BmotionValue<string>>? StringValues { get; set; }

    /// <summary>
    /// Rewrites the CSS <c>transform</c> string this element's animation composes - motion.dev's
    /// <c>transformTemplate</c>. Use it to reorder the components or to keep a transform of your own
    /// in front of the animated ones:
    /// <code>
    /// &lt;Bmotion TransformTemplate="(_, generated) =&gt; $&quot;translate(-50%, -50%) {generated}&quot;"&gt;
    /// </code>
    /// Applied on every path that writes the transform (per-frame loop, initial inline style,
    /// instant <c>Set</c>, and the keyframes handed to the compositor). See
    /// <see cref="BmotionTransformTemplate"/>.
    /// </summary>
    [Parameter] public BmotionTransformTemplate? TransformTemplate { get; set; }

    // ── Drag ─────────────────────────────────────────────────────────────────
    /// <summary>Enable dragging: <c>Drag="true"</c> (both axes), <c>Drag="BmotionDrag.X"</c> or <c>Drag="BmotionDrag.Y"</c>.</summary>
    [Parameter] public BmotionDrag Drag { get; set; }

    /// <summary>Constraint bounds in px relative to the element's resting position.</summary>
    [Parameter] public BmotionDragConstraints? DragConstraints { get; set; }

    /// <summary>
    /// Elasticity when the drag exceeds constraints (0 = rigid, 1 = fully elastic).
    /// Accepts a uniform value (<c>DragElastic="0.5"</c>) or per-edge values via
    /// <c>BmotionDragElastic.Edges(right: 0.8, bottom: 0.8)</c>. Default: 0.35 on every edge.
    /// </summary>
    [Parameter] public BmotionDragElastic DragElastic { get; set; } = 0.35;

    /// <summary>
    /// CSS selector for a drag handle inside the element: the drag only starts when the
    /// pointer goes down on (or inside) a matching descendant, e.g. <c>DragHandle=".grip"</c>.
    /// </summary>
    [Parameter] public string? DragHandle { get; set; }

    /// <summary>
    /// Starts this element's drag from another element's pointer event - motion.dev's
    /// <c>useDragControls</c>. Pair with <see cref="DragListener"/> = false to make the
    /// controls the only trigger.
    /// </summary>
    [Parameter] public BmotionDragControls? DragControls { get; set; }

    /// <summary>
    /// Whether pressing the element itself starts the drag. Default: true. Set to false when
    /// the drag should only start via <see cref="DragControls"/>.
    /// </summary>
    [Parameter] public bool DragListener { get; set; } = true;

    /// <summary>Whether to apply momentum / inertia after release. Default: true.</summary>
    [Parameter] public bool DragMomentum { get; set; } = true;

    /// <summary>Spring back to the origin when released.</summary>
    [Parameter] public bool DragSnapToOrigin { get; set; }

    /// <summary>Lock the drag to the dominant movement axis once detected.</summary>
    [Parameter] public bool DragDirectionLock { get; set; }

    /// <summary>
    /// Scroll the nearest scrollable container - or the page - while the pointer is near its edge during a drag,
    /// faster the closer it gets, and carry the element along: a drag down a list longer than its scroller. A drag
    /// stays under the pointer through any scroll, this one or another. Default: false
    /// (<see cref="BmotionReorderGroup{TItem}"/> turns it on for its items).
    /// </summary>
    [Parameter] public bool DragAutoScroll { get; set; }

    /// <summary>
    /// Whether this element's pointer gestures (tap and pan) also reach gesture-enabled ancestors -
    /// the tap/pan counterpart of <see cref="DragPropagation"/>, and motion.dev's <c>propagate</c>.
    /// Default <c>true</c> (the platform's bubbling behaviour, and motion.dev's default for these
    /// gestures). Set <c>false</c> so pressing a tappable child doesn't also press its tappable
    /// parent - the button-inside-a-card case.
    /// <para>
    /// Hover is unaffected: <c>pointerenter</c>/<c>pointerleave</c> don't bubble in the first place.
    /// </para>
    /// </summary>
    [Parameter] public bool GesturePropagation { get; set; } = true;

    /// <summary>
    /// Whether a drag on this element also propagates to draggable ancestors. Default <c>false</c>
    /// (motion.dev's default): the drag stops propagation so a nested draggable doesn't also drag its
    /// draggable parent. Set <c>true</c> to let both move together.
    /// </summary>
    [Parameter] public bool DragPropagation { get; set; }

    /// <summary>Transition used for constraint snap-back / snap-to-origin. Defaults to a spring.</summary>
    [Parameter] public BmotionTransition? DragTransition { get; set; }

    // ── Layout ─────────────────────────────────────────────────────────────────
    /// <summary>
    /// Automatic FLIP layout animation: <c>Layout="true"</c> (position + size, with direct children
    /// counter-scaled and border-radius corrected so nothing distorts) or
    /// <c>Layout="BmotionLayout.Position"</c> (position only, the cheapest option).
    /// </summary>
    [Parameter] public BmotionLayout Layout { get; set; }

    /// <summary>
    /// Shared-element transitions: when this element mounts and another element with the same
    /// LayoutId was recently on screen, it animates (FLIP) from that element's bounding box -
    /// the tab-underline / card-to-detail idiom. Namespace ids with <see cref="BmotionLayoutGroup"/>.
    /// </summary>
    [Parameter] public string? LayoutId { get; set; }

    /// <summary>
    /// When this element takes over a <see cref="LayoutId"/> from one that is still on screen on its way out (an
    /// exit under <see cref="BmotionAnimatePresence"/>), the two crossfade as the layout animation plays - this one
    /// fades in as it grows out of the other's box, the other travels onto this one's box as it fades out -
    /// motion.dev's <c>layoutCrossfade</c>. The fade multiplies with the elements' own opacity (it is a
    /// <c>filter: opacity()</c>), so an enter or exit fade of their own plays on underneath. Default: <c>true</c>.
    /// </summary>
    [Parameter] public bool LayoutCrossfade { get; set; } = true;

    /// <summary>
    /// Re-measures for a layout animation only when this value changes - motion.dev's
    /// <c>layoutDependency</c>. By default (<c>null</c>) a <see cref="Layout"/>-enabled element
    /// measures itself on every re-render, which costs a forced reflow each time; point this at the
    /// state the layout actually depends on and unrelated re-renders stop measuring.
    /// <para>
    /// Compared with <see cref="object.Equals(object, object)"/>, so records, value types and
    /// strings all work. A layout change that this value doesn't capture won't animate.
    /// </para>
    /// </summary>
    [Parameter] public object? LayoutDependency { get; set; }

    /// <summary>
    /// The point of the element a layout animation is projected from - motion.dev's
    /// <c>layoutAnchor</c>. Defaults to <see cref="BmotionLayoutAnchor.TopLeft"/>; use
    /// <see cref="BmotionLayoutAnchor.Center"/> to make a resizing box grow evenly around its middle.
    /// </summary>
    [Parameter] public BmotionLayoutAnchor LayoutAnchor { get; set; } = BmotionLayoutAnchor.TopLeft;

    /// <summary>
    /// Set on an element inside a <b>scrolling container</b> so its layout measurements fold in that
    /// container's scroll offset - motion.dev's <c>layoutScroll</c>. Without it, scrolling the
    /// container between the two measurements reads as the element having moved, and the element
    /// visibly jumps. Page scroll is always accounted for; this is for the container case.
    /// </summary>
    [Parameter] public bool LayoutScroll { get; set; }

    /// <summary>
    /// Set on a <c>position: fixed</c> element - motion.dev's <c>layoutRoot</c>. Fixed elements stay
    /// put while the page scrolls, so they are measured in viewport coordinates; without this they
    /// would be measured in document coordinates and every page scroll would look like a move.
    /// </summary>
    [Parameter] public bool LayoutRoot { get; set; }

    // ── Events ─────────────────────────────────────────────────────────────────
    [Parameter] public EventCallback OnHoverStart { get; set; }
    [Parameter] public EventCallback OnHoverEnd { get; set; }
    [Parameter] public EventCallback OnTapStart { get; set; }
    [Parameter] public EventCallback OnTap { get; set; }
    [Parameter] public EventCallback OnTapCancel { get; set; }
    [Parameter] public EventCallback OnFocusStart { get; set; }
    [Parameter] public EventCallback OnFocusEnd { get; set; }
    [Parameter] public EventCallback OnPanStart { get; set; }
    [Parameter] public EventCallback<BmotionPanInfo> OnPan { get; set; }
    [Parameter] public EventCallback OnPanEnd { get; set; }
    [Parameter] public EventCallback OnDragStart { get; set; }
    [Parameter] public EventCallback OnDrag { get; set; }
    [Parameter] public EventCallback OnDragEnd { get; set; }

    /// <summary>
    /// Fires once per drag when <see cref="DragDirectionLock"/> resolves the dominant axis -
    /// motion.dev's <c>onDirectionLock</c>. Receives <see cref="BmotionDragAxis.X"/> or
    /// <see cref="BmotionDragAxis.Y"/>.
    /// </summary>
    [Parameter] public EventCallback<BmotionDragAxis> OnDirectionLock { get; set; }
    /// <summary>
    /// Fires when a layout (FLIP) animation starts - motion.dev's <c>onLayoutAnimationStart</c>.
    /// Only fires when the element actually moved or resized enough to animate.
    /// </summary>
    [Parameter] public EventCallback OnLayoutAnimationStart { get; set; }

    /// <summary>
    /// Fires when a layout (FLIP) animation ends - motion.dev's <c>onLayoutAnimationComplete</c>.
    /// Also fires when a newer layout change supersedes it, so every start is matched by exactly
    /// one completion.
    /// </summary>
    [Parameter] public EventCallback OnLayoutAnimationComplete { get; set; }

    /// <summary>Fires when an Animate/State-driven animation starts; receives the resolved target props.</summary>
    [Parameter] public EventCallback<BmotionProps?> OnAnimationStart { get; set; }

    /// <summary>Fires when an Animate/State-driven animation completes naturally; receives the resolved target props.</summary>
    [Parameter] public EventCallback<BmotionProps?> OnAnimationComplete { get; set; }

    /// <summary>
    /// Called on every animation frame with the CSS declarations flushed to the element this
    /// frame. A plain delegate (not an <see cref="EventCallback"/>) by design: it runs inside
    /// the render loop and must not trigger a re-render per frame.
    /// </summary>
    [Parameter] public Action<IReadOnlyDictionary<string, string>>? OnUpdate { get; set; }
    [Parameter] public EventCallback OnViewportEnter { get; set; }
    [Parameter] public EventCallback OnViewportLeave { get; set; }

    // ── Internal state ─────────────────────────────────────────────────────────
    private string _id = $"bm-{Guid.NewGuid():N}";
    private DotNetObjectReference<Bmotion>? _dotnet;
    private bool _initialized;
    private bool _idChangeWarned;
    private bool _isExiting;
    private BmotionTarget? _prevAnimate;
    private BmotionVariantContext? _ownVariantCtx;
    private string? _prevInheritedVariant;
    private int _variantChildIndex = -1;
    private Task<BmotionBoundingRect?>? _layoutSnapshot;
    // The style string most recently injected into the render tree, and the one we've reconciled
    // with the engine. When these diverge after init (the consumer authored a dynamic style that
    // changed), Blazor has rewritten the element's inline style, so we re-flush the engine's live
    // values on top to avoid resetting animated props.
    private string _pendingStyle = string.Empty;
    private string _committedStyle = string.Empty;
    // Signatures of the gesture-event flags and viewport options currently wired up in JS. Compared
    // each update so listeners/observers are re-attached only when the effective configuration
    // changes (gestures are otherwise wired once and would ignore later parameter changes).
    private string _eventFlagsSig = string.Empty;
    private string? _viewportSig;
    // Tracks whether WhileInView was set on the previous reconcile, so its removal can clear the
    // active in-view gesture layer even when the (option-only) viewport signature is unchanged.
    private bool _whileInViewSet;
    // Prerendering, decided at mount (see PlanPrerender). _isStaticRender: this render has no browser
    // attached. _restsAtMount: the element may render at rest, pending CompileRestPlan. _restPlan: the
    // resting state it renders instead of Initial - statically, or when the runtime replaces
    // prerendered markup (_takenOverAtRest), where the enter animation is skipped.
    // _prerenderSignature/_prerenderOrdinal: the entry the prerendering pass persists for the element.
    // _prerenderedId: the id of the prerendered markup the runtime took the element over from.
    private BmotionPrerenderMode _prerenderMode;
    private bool _isStaticRender;
    private bool _restsAtMount;
    private BmotionPrerenderPlan? _restPlan;
    private bool _takenOverAtRest;
    private string? _prerenderSignature;
    private int? _prerenderOrdinal;
    private string? _prerenderedId;

    // ════════════════════════════════════════════════════════════════════════════
    // Rendering
    // ════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// The animate target: an explicit <see cref="Animate"/> wins over <see cref="State"/>, which wins over the
    /// <see cref="Preset"/>'s.
    /// </summary>
    private BmotionTarget? EffectiveAnimate => Animate ?? (BmotionTarget?)State ?? Preset?.Animate;

    /// <summary>The initial target: an explicit <see cref="Initial"/> wins over <see cref="InitialState"/>, then the preset's.</summary>
    private BmotionTarget? EffectiveInitial => Initial ?? (BmotionTarget?)InitialState ?? Preset?.Initial;

    // Every other target and option the preset can supply: the component's own parameter wins.
    private BmotionTarget? EffectiveExit => Exit ?? Preset?.Exit;
    private BmotionTarget? EffectiveWhileHover => WhileHover ?? Preset?.WhileHover;
    private BmotionTarget? EffectiveWhileTap => WhileTap ?? Preset?.WhileTap;
    private BmotionTarget? EffectiveWhileFocus => WhileFocus ?? Preset?.WhileFocus;
    private BmotionTarget? EffectiveWhileInView => WhileInView ?? Preset?.WhileInView;
    private BmotionTransition? EffectiveTransition => Transition ?? Preset?.Transition;
    private BmotionViewport? EffectiveViewport => Viewport ?? Preset?.Viewport;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // The component renders no element of its own; the consumer's child content authors the
        // element, and the rewriter injects the engine attributes (id + initial style +
        // pathLength) into its first root element while replaying the content's frames.
        var childContent = ChildContent
            ?? throw new InvalidOperationException(
                "<Bmotion> requires child content containing the HTML element to animate, e.g. " +
                "<Bmotion Animate=\"...\"><div class=\"box\" /></Bmotion>.");
        RenderFragment content = b =>
        {
            if (!BmotionChildContentRewriter.Render(b, childContent, PlanInjection))
                throw new InvalidOperationException(
                    "<Bmotion> child content has no root HTML element to animate. The first root " +
                    "node must be a plain element (not a component); wrap the content in one, " +
                    "e.g. <div>...</div>.");
        };

        if (Variants != null)
        {
            // Fall back to an inherited active variant from an ancestor so nested variant trees
            // propagate the active label when this component doesn't set its own State/Animate variant.
            var animateTarget = EffectiveAnimate;
            var active = animateTarget?.IsVariant == true ? animateTarget.Variant : VariantCtx?.ActiveVariant;
            // Mirror the ActiveVariant fallback: descendants inherit the initial variant label from
            // an ancestor when this node defines Variants without its own local Initial variant.
            var initialTarget = EffectiveInitial;
            var initial = initialTarget?.IsVariant == true ? initialTarget.Variant : VariantCtx?.InitialVariant;
            var transition = EffectiveTransition;
            var stagger = transition?.StaggerChildren ?? 0;
            var childStagger = transition?.ChildStagger;
            var delayChildren = transition?.DelayChildren ?? 0;
            // when: beforeChildren - hold the children back until this element's own animation has
            // played. Expressed as extra child delay so the whole cascade (including the stagger)
            // shifts together, and derived from the transition so it stays correct when the
            // container's duration changes.
            if (transition is { When: BmotionWhen.BeforeChildren })
                delayChildren += transition.ToConfig().EstimatedDurationSeconds();

            // A cascaded context whose fields are mutated in place does NOT reliably notify
            // descendants (CascadingValue change-detection is reference-based). So when any cascaded
            // value actually changes, publish a NEW context instance - the changed reference forces
            // CascadingValue to re-notify children. The child-index counter is carried over so any
            // child registering after the swap still gets a stable stagger position.
            if (_ownVariantCtx is null ||
                _ownVariantCtx.ActiveVariant != active ||
                _ownVariantCtx.InitialVariant != initial ||
                !ReferenceEquals(_ownVariantCtx.Variants, Variants) ||
                _ownVariantCtx.StaggerChildren != stagger ||
                _ownVariantCtx.DelayChildren != delayChildren ||
                !BmotionStagger.AreEquivalent(_ownVariantCtx.ChildStagger, childStagger))
            {
                var previous = _ownVariantCtx;
                _ownVariantCtx = new BmotionVariantContext
                {
                    ActiveVariant = active,
                    InitialVariant = initial,
                    Variants = Variants,
                    StaggerChildren = stagger,
                    ChildStagger = childStagger,
                    DelayChildren = delayChildren,
                };
                // Carry the registered children over: they claimed their slots against the previous
                // instance and never re-register, so a fresh context would otherwise think it had none.
                if (previous != null) _ownVariantCtx.SeedFrom(previous);
            }

            builder.OpenComponent<CascadingValue<BmotionVariantContext>>(0);
            builder.AddComponentParameter(1, "Value", _ownVariantCtx);
            builder.AddComponentParameter(2, "ChildContent", content);
            builder.CloseComponent();
        }
        else
        {
            builder.AddContent(3, content);
        }
    }

    /// <summary>
    /// Decides what the rewriter injects into the animated element, given what the consumer
    /// authored on it. Runs on every render (the consumer's style may be dynamic).
    /// </summary>
    private BmotionInjection PlanInjection(string tagName, string? authorId, string? authorStyle)
    {
        // Honor an id authored on the element (the Id parameter wins) so external CSS/JS can
        // target it. Adopted once, before interop init: the id is the element's engine identity,
        // so changing it after first render is unsupported.
        if (!_initialized && string.IsNullOrWhiteSpace(Id) && !string.IsNullOrWhiteSpace(authorId))
            _id = authorId!;

        // The rewriter merges the consumer's declarations after the motion style so they win
        // conflicts (CSS last-declaration-wins). Track the merge here to detect a consumer-driven
        // style rewrite on later renders (see OnAfterRenderAsync).
        var motionStyle = BuildInitialStyle();
        // A changed consumer style makes Blazor rewrite the whole attribute. The continued CSS
        // animation the runtime took over (BuildPrerenderAnimation) must not go with it: its delay
        // was computed for the first render, so writing it again would replay it from back there.
        if (_restingStyleCache != null && _injected && authorStyle != _lastAuthorStyle)
        {
            motionStyle = _initialStyleCache = _restingStyleCache;
            _restingStyleCache = null;
        }
        _injected = true;
        _lastAuthorStyle = authorStyle;
        _pendingStyle = string.IsNullOrEmpty(authorStyle) ? motionStyle : motionStyle + authorStyle;

        // Auto-inject pathLength="1" (unless authored) so normalized [0,1] dasharray coordinates
        // work correctly on SVG shapes with path drawing.
        var addPathLength = _pathDrawableTags.Contains(tagName) && NeedsPathLength();
        return new BmotionInjection(_id, motionStyle, addPathLength);
    }

    private string BuildInitialStyle()
    {
        // The initial inline style exists only to avoid a flash of unstyled content before interop
        // initialises; it never changes after the first paint (the engine owns live styles from
        // then on), so compute it once and reuse the cached string on subsequent renders.
        if (_initialStyleCache != null) return _initialStyleCache;
        CompileRestPlan();
        CompileSkippedEnterPlan();
        string style;
        if (_restPlan is { } plan)
        {
            style = plan.SettledStyle;
            var animation = _skippedEnter ? string.Empty : BuildPrerenderAnimation(plan);
            if (_takenOverAtRest && animation.Length > 0) _restingStyleCache = style;
            style += animation;
        }
        else
        {
            style = ResolveInitialProps()?.ToCssStyleString(TransformTemplate) ?? string.Empty;
        }
        if (_isStaticRender && _prerenderMode != BmotionPrerenderMode.Initial && EffectiveWhileInView != null) style += BuildNoScriptInView();
        if (!_initialized && WillCrossfadeIn())
        {
            style = style.Length == 0 || style.TrimEnd().EndsWith(';') ? style + CrossfadeHiddenStyle : $"{style};{CrossfadeHiddenStyle}";
            _hiddenForCrossfade = true;
        }
        return _initialStyleCache = style;
    }
    private string? _initialStyleCache;
    // The taken-over element's style without the continued CSS animation, the consumer's style last
    // injected, and whether anything has been injected yet (see PlanInjection).
    private string? _restingStyleCache;
    private string? _lastAuthorStyle;
    private bool _injected;

    /// <summary>
    /// <c>Initial="false"</c> (motion.dev's <c>initial={false}</c>): the element mounts already at its
    /// animate target and never plays an enter animation. A scroll timeline starts from its own first
    /// frame instead, so it is left out.
    /// </summary>
    private bool SkipsEnter => EffectiveInitial?.IsDisabled == true && Timeline == null;

    // Whether _restPlan holds the resting state Initial="false" mounts at (see CompileSkippedEnterPlan).
    private bool _skippedEnter;

    /// <summary>
    /// Compiles the state an <see cref="SkipsEnter"/> element mounts at - its enter target applied
    /// instantly, with each keyframe sequence at its last frame - into <see cref="_restPlan"/>, the
    /// same resting-state path an element prerendered at rest is taken over through. Every pass
    /// compiles it, so the prerendered markup and the runtime agree without any handshake.
    /// </summary>
    private void CompileSkippedEnterPlan()
    {
        if (_restPlan != null || !SkipsEnter || ResolveEnterProps() is not { } props) return;
        var instant = InstantTransition();
        // Null for an SVG `d` morph, which only the bridge can write: that element enters as before.
        _restPlan = BmotionPrerenderCss.Compile(null, props.ToJsDictionary(), instant, instant, TransformTemplate);
        _skippedEnter = _restPlan != null;
    }

    /// <summary>The target the enter animation plays to: the animate target, or the inherited variant.</summary>
    private BmotionProps? ResolveEnterProps()
    {
        if (EffectiveAnimate != null) return ResolveProps(EffectiveAnimate);
        if (VariantCtx?.ActiveVariant is string name && (Variants != null || VariantCtx.Variants != null))
            return ResolveVariant(name);
        return null;
    }

    private BmotionProps? ResolveInitialProps()
    {
        var props = ResolveProps(EffectiveInitial);
        if (props == null && EffectiveAnimate == null && VariantCtx?.InitialVariant is string initVariant)
            props = ResolveVariant(initVariant);
        return props;
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Prerendering
    // ════════════════════════════════════════════════════════════════════════════

    /// <summary>
    /// Decides, at mount, whether the element may render something other than its Initial state.
    /// Two passes call for it: the prerendering pass itself (no browser - the engine can't run), and
    /// the runtime's first render, which replaces prerendered markup and must not jump an element
    /// prerendered at rest back to Initial. Both compile the same plan from the same parameters, so
    /// they agree on what that is.
    /// </summary>
    private void PlanPrerender()
    {
        _prerenderMode = Prerender ?? Options.Prerender;
        _isStaticRender = DetectStaticRender();
        // Every element mounting in the runtime takes part, whatever its mode: the first one to
        // mount marks the render that replaces the prerendered markup.
        if (!_isStaticRender) PrerenderState.NoteMount();

        // Initial="false" renders at rest on every pass already (see CompileSkippedEnterPlan).
        if (_prerenderMode == BmotionPrerenderMode.Initial || SkipsEnter) return;
        if (!_isStaticRender && !PrerenderState.IsHydrating) return;

        // A scroll timeline drives the target from scroll position, and its starting point is Initial.
        if (Timeline != null || PresenceCtx is { IsExiting: true }) return;
        _restsAtMount = true;
    }

    /// <summary>
    /// Compiles the resting state for an element <see cref="PlanPrerender"/> picked. Runs during the
    /// first render rather than at mount: a stagger delay radiating from the last or centre child
    /// needs every sibling to have claimed its slot, and siblings mount one after another.
    /// </summary>
    private void CompileRestPlan()
    {
        if (!_restsAtMount) return;
        _restsAtMount = false;
        if (ResolvePrerenderEnter() is not { } enter) return;

        var plan = BmotionPrerenderCss.Compile(
            ResolveInitialProps()?.ToJsDictionary(), enter.Props.ToJsDictionary(), enter.Full, enter.Reduced, TransformTemplate);
        if (plan is null) return;

        // An animation that repeats forever never comes to rest, so there is nothing to take over
        // at: the runtime restarts it as if nothing had been prerendered.
        var signature = BmotionPrerenderState.Signature(_prerenderMode, plan.SettledStyle);
        if (_isStaticRender)
        {
            _restPlan = plan;
            if (!plan.IsInfinite && MayBecomeInteractive())
            {
                _prerenderSignature = signature;
                _prerenderOrdinal = PrerenderState.MarkPrerendered(signature, PersistPrerenderEntryAsync);
            }
        }
        else if (!plan.IsInfinite && PrerenderState.Claim(signature) is { } prerenderedId)
        {
            // Only an element the prerendering pass actually rendered at rest is taken over at rest;
            // content that exists only once interactive finds no entry and enters normally.
            _restPlan = plan;
            _takenOverAtRest = true;
            _prerenderedId = prerenderedId;
        }
    }

    // A method of the component rather than a lambda: Blazor infers which interactive runtime the
    // persisted state is for from the component that registered the callback. _id is read here, at
    // persist time, because the id the markup carries is settled only once the element has rendered.
    private Task PersistPrerenderEntryAsync()
        => _prerenderOrdinal is int ordinal
            ? PrerenderState.PersistEntry(_prerenderSignature!, ordinal, _id)
            : Task.CompletedTask;

    /// <summary>
    /// Whether the prerendered element will be rendered again by an interactive runtime - false for
    /// static SSR content outside any interactive island, which nothing takes over.
    /// </summary>
    private bool MayBecomeInteractive()
    {
        try
        {
            return AssignedRenderMode is not null;
        }
        catch
        {
            // A renderer that reports no render mode (a test renderer, say): assume it might.
        }
        return true;
    }

    private bool DetectStaticRender()
    {
        try
        {
            return !RendererInfo.IsInteractive;
        }
        catch
        {
            // A renderer that reports no renderer info (a test renderer, say): ask the JS runtime.
        }
        return Interop.IsPrerendering;
    }

    /// <summary>
    /// The enter animation InitialiseAsync would play - target and transition - in the form the CSS
    /// compiler takes: the transition as played, and its reduced-motion variant.
    /// </summary>
    private (BmotionProps Props, BmotionTransitionConfig? Full, BmotionTransitionConfig? Reduced)? ResolvePrerenderEnter()
    {
        if (EffectiveAnimate != null)
        {
            if (ResolveProps(EffectiveAnimate) is not { } props) return null;
            // An afterChildren wait is measured off children that haven't mounted when this renders,
            // so CSS can't time it: the element just renders at rest.
            if (EffectiveTransition is { When: BmotionWhen.AfterChildren } && Variants != null)
                return (props, InstantTransition(), InstantTransition());
            var normal = BuildNormalTransition(props);
            return (props, normal, ReducedVariant(normal));
        }

        if (VariantCtx?.ActiveVariant is string name && (Variants != null || VariantCtx.Variants != null))
        {
            var props = ResolveVariant(name);
            if (props is null) return null;
            // Reduced motion drops the stagger delay, exactly as BuildEffectiveTransitionWithDelay does.
            // The reduced transition animates its retained properties with the normal one itself,
            // so the delay goes on a copy.
            var normal = BuildNormalTransition(props);
            var full = normal?.Clone() ?? new BmotionTransitionConfig();
            double delay = VariantCtx.GetChildDelay(_variantChildIndex);
            if (delay > 0) full.Delay += delay;
            // Motion that is kept in full keeps its stagger too.
            var reduced = ReducedMotionBehavior == BmotionReducedMotionBehavior.Full ? full : ReducedVariant(normal);
            return (props, full, reduced);
        }
        return null;
    }

    /// <summary>
    /// The declarations that play the prerendered CSS animation: from the start in the prerendering
    /// pass, or from wherever the prerendered markup's animation has got to when the runtime takes
    /// over (WebAssembly can read that synchronously; elsewhere the element just lands at rest).
    /// </summary>
    private string BuildPrerenderAnimation(BmotionPrerenderPlan plan)
    {
        if (_prerenderMode != BmotionPrerenderMode.Animate) return string.Empty;

        double elapsedMs = 0;
        if (_takenOverAtRest)
        {
            double? elapsed;
            try { elapsed = Interop.GetPrerenderedAnimationElapsedMs(_prerenderedId!); }
            catch { elapsed = null; }
            if (elapsed is not double known) return string.Empty;
            elapsedMs = known;
        }
        var declarations = plan.BuildAnimationDeclarations(PrerenderMotionPolicy(), elapsedMs);
        // Closed with ';' because the consumer's own style is appended straight after.
        return declarations.Length == 0 ? declarations : declarations + ";";
    }

    /// <summary>
    /// Without scripting, nothing will ever bring a WhileInView element into view. These
    /// declarations - read by the stylesheet only under <c>@media (scripting: none)</c> - show it
    /// as it would look in view.
    /// </summary>
    private string BuildNoScriptInView()
    {
        if (ResolveProps(EffectiveWhileInView) is not { } inView) return string.Empty;
        var rest = _restPlan?.Settled
            ?? BmotionPrerenderCss.FirstFrames(ResolveInitialProps()?.ToJsDictionary() ?? new());
        var declarations = BmotionPrerenderCss.BuildNoScriptDeclarations(rest, inView.ToJsDictionary(), TransformTemplate);
        return declarations.Length == 0 ? declarations : declarations + ";";
    }

    /// <summary>
    /// <see cref="ShouldReduceMotion"/> for a pass that can't ask the browser: the same precedence,
    /// with the OS preference left to a media query.
    /// </summary>
    private BmotionPrerenderMotionPolicy PrerenderMotionPolicy()
    {
        if (ReducedMotionBehavior == BmotionReducedMotionBehavior.Full) return BmotionPrerenderMotionPolicy.Full;
        if (ConfigCtx?.ReduceMotion is bool configReduce)
            return configReduce ? BmotionPrerenderMotionPolicy.Reduced : BmotionPrerenderMotionPolicy.Full;

        return Options.ReducedMotion switch
        {
            BmotionReducedMotionMode.Always => BmotionPrerenderMotionPolicy.Reduced,
            BmotionReducedMotionMode.Never => BmotionPrerenderMotionPolicy.Full,
            BmotionReducedMotionMode.User => BmotionPrerenderMotionPolicy.FollowOs,
            _ => ConfigCtx is not null ? BmotionPrerenderMotionPolicy.FollowOs : BmotionPrerenderMotionPolicy.Full,
        };
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Lifecycle
    // ════════════════════════════════════════════════════════════════════════════

    protected override void OnInitialized()
    {
        // Honor a user-supplied id so external CSS/JS (and programmatic APIs addressing elements
        // by selector) can target the element. Read once: the id is the element's engine identity,
        // so changing it after first render is unsupported.
        if (!string.IsNullOrWhiteSpace(Id)) _id = Id;

        // Claim this element's stagger slot here - during the render pass - rather than after the
        // first render. Every component's OnInitialized runs before any OnAfterRenderAsync, so by
        // the time a delay is computed the context knows how many children there really are. That
        // is what a stagger radiating from the last/centre element needs, and what lets an
        // afterChildren parent wait for the actual cascade instead of an empty one.
        // Only cascade participants register: an element driving its own Animate isn't one, so it
        // must not consume a slot and shift its siblings' delays.
        if (VariantCtx != null && EffectiveAnimate == null && (Variants != null || VariantCtx.Variants != null))
            _variantChildIndex = VariantCtx.RegisterChild(EstimateOwnAnimationSeconds);

        PlanPrerender();
    }

    /// <summary>
    /// How long this element's variant animation takes, for an <see cref="BmotionWhen.AfterChildren"/>
    /// parent's wait. Evaluated lazily (the parent calls it when it is about to animate), so it
    /// reflects the variant that actually resolved rather than whatever was configured at
    /// registration time.
    /// </summary>
    private double EstimateOwnAnimationSeconds()
    {
        var props = VariantCtx?.ActiveVariant is string name
            ? LookupVariant(name)
            : null;
        var transition = props?.Transition ?? EffectiveTransition ?? ConfigCtx?.DefaultTransition;
        // No transition anywhere means the engine's default tween, whose length is BmotionTween's default.
        if (transition is null) return new BmotionTween().Duration;
        var config = transition.ToConfig();
        // An endlessly repeating child would make the parent wait forever; count only one play.
        return config.EstimatedDurationSeconds() + Math.Max(config.Delay, 0);
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // The render that replaced any prerendered markup is done: whatever mounts from now on
            // is new content, not something the prerendered page already showed.
            PrerenderState.EndHydration();
            _dotnet = DotNetObjectReference.Create(this);
            await InitialiseAsync();
            if (_disposed) return;
            _initialized = true;
            // Mounted into presence content that had already started leaving (or left while this
            // was initialising): OnParametersSetAsync deferred the exit to now, and without it the
            // presence would wait for this child forever.
            if (_isExiting) await PlayExitAsync();
            // The initial injected style is what the engine seeded the DOM with; mark it reconciled.
            _committedStyle = _pendingStyle;
        }
        else if (_initialized)
        {
            // FLIP: measure where this render put the element first. The update below starts the
            // element's own animations and raises OnAnimationStart; whatever moves the element after
            // that (a consumer reacting by re-rendering something above it, say) is no layout change
            // of this render's, and measured afterwards it would play as one.
            var snapshot = _layoutSnapshot;
            _layoutSnapshot = null;
            var measured = snapshot is null ? null : Interop.GetBoundingRectAsync(_id, MeasureOptions).AsTask();

            await HandleParameterUpdateAsync();

            // FLIP: play layout animation after DOM settles
            if (snapshot is not null && measured is not null)
            {
                bool held = _layoutHeld;
                _layoutHeld = false;
                if (!await PlayFlipAsync(snapshot, measured) && held)
                    try { await Interop.ReleaseLayoutHoldAsync(_id); } catch { /* the element is going */ }
            }

            // If a re-render rewrote the inline style attribute (the consumer authored a dynamic
            // style on the animated element), Blazor will have wiped the engine's live
            // transform/opacity/etc. The rewriter records the exact style it injects each render,
            // so divergence detection catches this; re-flush the current engine values on top so
            // animated state isn't visibly reset.
            if (_pendingStyle != _committedStyle)
            {
                _committedStyle = _pendingStyle;
                var live = Engine.GetCurrentStyles(_id);
                if (live is { Count: > 0 })
                    await Interop.ApplyStylesAsync(_id, live);
            }

            // Keep the shared-element registry current with this element's layout position.
            await RecordLayoutRectAsync();
        }
    }

    protected override async Task OnParametersSetAsync()
    {
        if (PresenceCtx is { IsExiting: true } && !_isExiting)
        {
            _isExiting = true;
            if (_initialized) await PlayExitAsync();
        }
        else if (_isExiting && PresenceCtx is not { IsExiting: true })
        {
            // The presence re-entered before/after this element finished exiting. Clear the
            // exiting flag (otherwise the component stays frozen forever) and force the enter
            // animation to replay by invalidating the cached previous target.
            _isExiting = false;
            // What the gestures that changed during the exit set the properties it kept from them is where those go
            // now: over the enter target, which may name them too (PlayHeldByGestures plays it, after the enter).
            if (Engine.EndExit(_id) is { } heldBack)
            {
                _heldByGestures ??= new Dictionary<string, object?>(StringComparer.Ordinal);
                foreach (var (key, value) in heldBack) _heldByGestures[key] = value;
            }
            _exitGeneration++;
            _prevAnimate = null;
            _prevInheritedVariant = null;
            PresenceCtx?.Register(this); // re-register in case the context was reset
            // A popLayout exit pinned the element with position:absolute; put it back in the
            // layout flow now that the exit is cancelled (no-op when it was never popped).
            if (_initialized)
            {
                // Back, so no longer fading onto the element that took its LayoutId over.
                await CancelCrossfadeOutAsync();
                try { await Interop.UnpopLayoutAsync(_id); } catch { /* cosmetic restore only */ }
                if (Options.InertWhileExiting)
                    try { await Interop.SetInertAsync(_id, false); } catch { /* the element is being removed */ }
            }
        }

        // FLIP: snapshot BEFORE re-render. Measuring forces a reflow, so LayoutDependency lets a
        // consumer restrict it to the renders where the layout can actually have changed.
        // Evaluated unconditionally so the first render establishes the baseline: otherwise the
        // first render that could measure would always see "no previous value" and measure anyway.
        // Not awaited, so the snapshot is in hand for this very render's after-render pass: awaiting
        // it would defer the FLIP to the extra render ComponentBase makes once it resolves, after
        // this render's update has already run (see OnAfterRenderAsync). One still pending from an
        // earlier render this one follows holds the older layout, so it is kept.
        bool dependencyChanged = LayoutDependencyChanged();
        if (_initialized && Layout.Enabled && !_isExiting && dependencyChanged)
            _layoutSnapshot ??= MeasureBeforeRenderAsync().AsTask();
    }

    // The snapshot before a re-render. Without synchronous interop (Blazor Server) the FLIP comes a round trip after
    // the render, so the bridge also holds the element where it is through the render until then (and the FLIP, or
    // a FLIP that doesn't play, lets go of it).
    private ValueTask<BmotionBoundingRect?> MeasureBeforeRenderAsync()
    {
        if (Interop.IsInProcess) return Interop.GetBoundingRectAsync(_id, MeasureOptions);
        _layoutHeld = true;
        var anchor = LayoutAnchor.Sanitized();
        return Interop.MeasureAndHoldLayoutAsync(_id, MeasureOptions,
            translate: Layout.Mode != BmotionLayoutMode.Size, scale: Layout.Mode != BmotionLayoutMode.Position, anchor.X, anchor.Y);
    }

    private bool _layoutHeld;

    // Null (the default) means "no dependency declared": measure on every render, as before.
    private object? _prevLayoutDependency;
    private bool _hasLayoutDependency;

    private bool LayoutDependencyChanged()
    {
        if (LayoutDependency is null) return true;
        bool changed = !_hasLayoutDependency || !Equals(_prevLayoutDependency, LayoutDependency);
        _prevLayoutDependency = LayoutDependency;
        _hasLayoutDependency = true;
        return changed;
    }

    /// <summary>The coordinate space this element's layout measurements are taken in.</summary>
    private BmotionMeasureOptions MeasureOptions => new(LayoutScroll, LayoutRoot);

    private async Task InitialiseAsync()
    {
        // Probe the OS preference only when it can actually change IsMotionReduced()'s result: an
        // element that keeps its full animation (ReducedMotion="Full") ignores reduced motion, a local
        // <BmotionConfig ReduceMotion> wins outright, and Always/Never ignore the OS - so detection
        // there is a wasted interop round-trip (see OsPreferenceMatters).
        if (ReducedMotionBehavior != BmotionReducedMotionBehavior.Full
            && OsPreferenceMatters(Options.ReducedMotion, ConfigCtx?.ReduceMotion, ConfigCtx is not null))
            await Engine.EnsureReducedMotionDetectedAsync();
        // Every await below can resume after the component was disposed - an element unmounted
        // while it was still initialising (a presence list, a filter, a page left at once). Carrying
        // on would register it in the engine again after DisposeAsync took it out (a leak), fail to
        // find its element, or hand the bridge the disposed DotNetObjectReference.
        if (_disposed) return;

        // Register with C# engine (applies initial values synchronously). An element taken over at
        // rest starts from its resting values - the ones the prerendered markup already showed.
        // Otherwise it starts from exactly what BuildInitialStyle rendered, an initial variant
        // inherited from an ancestor included: seeding less would start its first animation from
        // identity values the element never showed (visible, at x 0, through a stagger delay).
        var initValues = _takenOverAtRest || _skippedEnter ? _restPlan!.Settled : ResolveInitialProps()?.ToJsDictionary();
        Engine.RegisterElement(_id, initValues);
        Engine.SetOnFrame(_id, OnUpdate);
        Engine.SetTransformTemplate(_id, TransformTemplate);
        ReconcileValueBindings();

        // Mark element in the DOM for JS bridge. The rewriter guarantees the id was rendered, so
        // not finding it means something outside Blazor removed or re-identified the element
        // (or another element claimed the same id) - fail loudly instead of animating nothing.
        bool found = await Interop.RegisterElementAsync(_id);
        if (_disposed) return;
        if (!found)
            throw new InvalidOperationException(
                $"Bmotion could not find its animated element (id '{_id}') in the DOM. " +
                "Check for duplicate ids or external scripts mutating the element.");

        PresenceCtx?.Register(this);

        // Attach gesture listeners + viewport observation through the same reconciliation path used
        // on later updates, so enabling/disabling a gesture after first render is handled uniformly.
        ReconcileDragControls();
        await ReconcileEventListenersAsync();
        if (_disposed) return;
        await ReconcileViewportAsync();
        if (_disposed) return;

        // Shared-element transition: FLIP from wherever the previous LayoutId holder was.
        await HandleSharedLayoutMountAsync();
        if (_disposed) return;

        // A scroll timeline drives the animate target from scroll position instead of time, so
        // when it takes ownership the time-based enter animation below must stand down.
        bool timelineOwns = await ReconcileScrollTimelineAsync();
        if (_disposed) return;

        // Start enter animation
        if (_takenOverAtRest || _skippedEnter)
        {
            // Prerendered at rest, or Initial="false": the enter animation already played (in CSS) or
            // was never meant to. Record the target as the gesture base, as playing it with setAsBase
            // would have.
            TakeOverAtRest();
        }
        else if (!timelineOwns && EffectiveAnimate != null)
        {
            var animateProps = ResolveProps(EffectiveAnimate);
            if (animateProps != null)
            {
                // Serialized as it was checked, before the event: what plays is what CSS safe mode let through,
                // whatever changes the target while the handler runs.
                var values = animateProps.ToJsDictionary();
                await OnAnimationStart.InvokeAsync(animateProps);
                var transition = BuildEffectiveTransition(animateProps);
                await Engine.AnimateToAsync(_id, values,
                    ApplyAfterChildren(transition?.Clone()),
                    () => RaiseAnimationCompleteAsync(animateProps), setAsBase: true, baseTransition: transition ?? new());
            }
        }
        else if (!timelineOwns && VariantCtx != null && (Variants != null || VariantCtx.Variants != null))
        {
            // The stagger slot was already claimed in OnInitialized (during the render pass, so the
            // child count is complete by now); nothing to do here but use it.
            if (VariantCtx.ActiveVariant is string inheritedVariant)
            {
                _prevInheritedVariant = inheritedVariant;
                var props = ResolveVariant(inheritedVariant);
                if (props != null)
                {
                    // A child animated by the cascade reports its animation like one with its own
                    // Animate target does (motion.dev raises both for variant-driven children too).
                    // Serialized before the event, as checked (see the Animate branch above).
                    var values = props.ToJsDictionary();
                    await OnAnimationStart.InvokeAsync(props);
                    await Engine.AnimateToAsync(_id, values,
                        BuildEffectiveTransitionWithDelay(VariantCtx.GetChildDelay(_variantChildIndex), props),
                        () => RaiseAnimationCompleteAsync(props),
                        setAsBase: true, baseTransition: BuildEffectiveTransition(props) ?? new());
                }
            }
        }

        // While a timeline owns the target, remember "nothing has been played over time" - so
        // dropping the Timeline parameter later reads as a change and replays it, rather than as
        // "the target is already current".
        _prevAnimate = timelineOwns ? null : EffectiveAnimate;
    }

    private void TakeOverAtRest()
    {
        if (EffectiveAnimate != null)
        {
            if (ResolveProps(EffectiveAnimate) is { } props)
                Engine.SetBaseAnimation(_id, props.ToJsDictionary(), BuildEffectiveTransition(props));
        }
        else if (VariantCtx?.ActiveVariant is string variant)
        {
            _prevInheritedVariant = variant;
            if (ResolveVariant(variant) is { } props)
                Engine.SetBaseAnimation(_id, props.ToJsDictionary(), BuildEffectiveTransition(props));
        }
    }

    private async Task HandleParameterUpdateAsync()
    {
        if (_isExiting) return;

        // The id is the element's engine identity, adopted once at first render; changing the Id
        // parameter afterwards is unsupported and silently misbehaves. Warn once so it's diagnosable.
        if (!_idChangeWarned && !string.IsNullOrWhiteSpace(Id) && Id != _id)
        {
            _idChangeWarned = true;
            Logger?.LogWarning(
                "Bit.Bmotion: the Id parameter changed from '{OldId}' to '{NewId}' after first render. " +
                "The id is the element's immutable engine identity; the change is ignored.", _id, Id);
        }

        // Recovery: if the engine evicted this element after a driver fault (see
        // BmotionAnimationEngine.ComputeFrame), it silently stopped animating. Re-register and
        // re-seed it here so a subsequent parameter change brings it back to life.
        if (!Engine.IsRegistered(_id))
        {
            var seed = ResolveInitialProps();
            Engine.RegisterElement(_id, seed?.ToJsDictionary());
            _prevAnimate = null;            // force the animate below to replay
            _prevInheritedVariant = null;   // and the variant path too
        }

        // Keep the per-frame callback and motion-value bindings current with the latest parameters.
        Engine.SetOnFrame(_id, OnUpdate);
        Engine.SetTransformTemplate(_id, TransformTemplate);
        ReconcileValueBindings();

        // Gesture listeners and viewport observation are wired once at init; re-wire them when the
        // set of needed events / viewport options changes so gestures enabled (or disabled) after
        // the first render actually take effect.
        ReconcileDragControls();
        await ReconcileEventListenersAsync();
        await ReconcileViewportAsync();

        // Re-bind (or release) the scroll timeline before the animate diff below: while one is
        // attached the browser drives the target from scroll position, so the time-based path
        // must not also animate it.
        bool timelineOwns = await ReconcileScrollTimelineAsync();
        if (timelineOwns)
        {
            // Forget the last time-based target so that dropping the Timeline parameter later
            // replays the animate target instead of reading as "nothing changed".
            _prevAnimate = null;
            return;
        }

        await RestorePreExitAsync();

        if (!BmotionTarget.AreEquivalent(_prevAnimate, EffectiveAnimate))
        {
            var animateProps = ResolveProps(EffectiveAnimate);
            if (animateProps != null)
            {
                // Serialized before the event, as checked (see InitialiseAsync).
                var values = animateProps.ToJsDictionary();
                await OnAnimationStart.InvokeAsync(animateProps);
                var transition = BuildEffectiveTransition(animateProps);
                await Engine.AnimateToAsync(_id, values,
                    ApplyAfterChildren(transition?.Clone()),
                    () => RaiseAnimationCompleteAsync(animateProps), setAsBase: true, baseTransition: transition ?? new());
            }
            _prevAnimate = EffectiveAnimate;
        }
        // Not an "else": when the animate target transitions to null the block above still runs
        // (the targets differ) but applies nothing, so the inherited-variant fallback must be free
        // to run in the same update cycle rather than being deferred to a later rerender.
        if (EffectiveAnimate == null && (Variants != null || VariantCtx?.Variants != null))
        {
            var newVariant = VariantCtx?.ActiveVariant;
            if (newVariant != _prevInheritedVariant)
            {
                _prevInheritedVariant = newVariant;
                if (newVariant != null)
                {
                    var props = ResolveVariant(newVariant);
                    if (props != null)
                    {
                        // An element that rendered with a non-null Animate never claimed a slot in
                        // OnInitialized (it wasn't a cascade participant then). Now that its Animate
                        // is gone it is one, so claim a slot rather than let GetChildDelay collapse
                        // to zero. It registers late, so it lands at the end of the cascade.
                        if (_variantChildIndex < 0)
                            _variantChildIndex = VariantCtx!.RegisterChild(EstimateOwnAnimationSeconds);
                        double delay = VariantCtx!.GetChildDelay(_variantChildIndex);
                        // Serialized before the event, as checked (see InitialiseAsync).
                        var values = props.ToJsDictionary();
                        await OnAnimationStart.InvokeAsync(props);
                        await Engine.AnimateToAsync(_id, values,
                            BuildEffectiveTransitionWithDelay(delay, props),
                            () => RaiseAnimationCompleteAsync(props), setAsBase: true,
                            baseTransition: BuildEffectiveTransition(props) ?? new());
                    }
                }
            }
        }

        await PlayHeldByGesturesAsync();
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Exit & FLIP
    // ════════════════════════════════════════════════════════════════════════════

    // Bumped by every re-entry: an exit only reports completion if no re-entry happened since it
    // started - a cancelled exit still in flight when a newer one starts must not complete that one.
    private int _exitGeneration;

    internal async Task PlayExitAsync()
    {
        int generation = _exitGeneration;
        var exitProps = ResolveProps(EffectiveExit);
        // Serialized once, as checked: the exit awaits the layout pop before it plays.
        var exitValues = exitProps?.ToJsDictionary();
        // From here the exit has priority over the gestures for the properties it animates: one that changes while it
        // plays - the pointer leaving an element made inert, focus moving out of it - leaves those alone (a re-entry
        // plays what it set them to) and moves the rest as it would at any other time.
        Engine.BeginExit(_id, exitValues?.Keys ?? Enumerable.Empty<string>());
        if (exitProps != null && exitValues != null)
        {
            // On its way out: nothing in it can be focused, pressed again or read out any more, and pointer events
            // reach what is behind it. Set by the bridge rather than rendered, so static child content (one markup
            // frame) isn't re-created mid-exit; not awaited, so on Blazor Server the exit doesn't start a round
            // trip late (interop calls reach the browser in order).
            if (Options.InertWhileExiting) _ = MakeInertAsync();
            // What the properties the exit takes over showed before it, for a re-entry to return
            // the ones its enter target doesn't mention (an exit-only x, say) - see RestorePreExit.
            // Kept from the first exit until a re-entry restores it: a second exit starting before
            // that restore ran (presence toggled twice in one render) would otherwise capture the
            // values the first exit had reached part-way.
            _preExitValues ??= Engine.CaptureValues(_id, exitValues.Keys);
            // popLayout: pin the element at its current spot with position:absolute so siblings
            // reflow immediately, then play the exit on the popped element.
            if (PresenceCtx is { PopLayout: true })
            {
                // Read, not taken over: the exit below interrupts what it overlaps, and nothing else may stop.
                var (x, y) = Engine.PeekCurrentXY(_id);
                try { await Interop.PopLayoutAsync(_id, x, y); }
                catch { /* popping is cosmetic; the exit animation must still play */ }
            }
            // A preset's exit can carry the preset's own timing (Pop, Modal, Toast leave faster than they came): a
            // Transition set on the component wins over it, as everything set on the component wins over the preset.
            var exitTransition = Exit is null && Transition is not null ? Transition : null;
            await Engine.AnimateToAwaitAsync(_id, exitValues, BuildEffectiveTransition(exitProps, exitTransition));
        }
        // Re-entered while the exit played (OnParametersSetAsync cleared the flag and bumped the
        // generation): this exit was cancelled, and reporting it would count it towards the next one.
        if (_isExiting && generation == _exitGeneration) PresenceCtx?.NotifyExitComplete(this);
    }

    private async Task MakeInertAsync()
    {
        try { await Interop.SetInertAsync(_id, true); }
        catch { /* the circuit is going or the element is gone: the exit plays regardless */ }
    }

    // The values captured as an exit started (PlayExitAsync), until the element re-enters or leaves.
    private Dictionary<string, object?>? _preExitValues;

    /// <summary>
    /// After a re-entry cancelled an exit part-way: the enter replays the animate target, and the
    /// properties only the exit touched animate back to what they were before it (motion.dev
    /// semantics), instead of staying wherever the cancelled exit left them.
    /// </summary>
    private async Task RestorePreExitAsync()
    {
        if (_preExitValues is not { } restore || _isExiting) return;
        _preExitValues = null;
        if (ResolveEnterProps()?.ToJsDictionary() is { } enter)
            foreach (var key in enter.Keys) restore.Remove(key);
        // What a gesture holds goes where the gesture puts it, after the enter target (PlayHeldByGesturesAsync).
        if (_heldByGestures is { } held)
            foreach (var key in held.Keys) restore.Remove(key);
        if (restore.Count > 0)
            await Engine.AnimateToAsync(_id, restore, BuildEffectiveTransition());
    }

    // What the gestures that changed during a cancelled exit set the properties it kept from them (EndExit), kept apart
    // from the values captured as the exit started until the re-entry plays it.
    private Dictionary<string, object?>? _heldByGestures;

    /// <summary>
    /// After a re-entry: the properties the exit kept from the gestures go where those put them, over the enter target
    /// just played - even one the enter target names too, which would otherwise undo a hover still on.
    /// </summary>
    private async Task PlayHeldByGesturesAsync()
    {
        if (_heldByGestures is not { } held || _isExiting) return;
        _heldByGestures = null;
        if (held.Count > 0)
            await Engine.AnimateToAsync(_id, held, BuildEffectiveTransition());
    }

    // Whether a FLIP played.
    private async Task<bool> PlayFlipAsync(Task<BmotionBoundingRect?> snapshot, Task<BmotionBoundingRect?> measured)
    {
        var snap = await snapshot;
        var cur = await measured;
        if (snap == null || cur == null) return false;
        return (await PlayFlipFromAsync(snap, cur)).Played;
    }

    /// <summary>
    /// FLIPs from <paramref name="snap"/> to <paramref name="cur"/>, crossfading with <paramref name="crossfadeWith"/>
    /// when given (a LayoutId holder on its way out). Returns whether the FLIP and the crossfade played.
    /// </summary>
    private async Task<(bool Played, bool Crossfaded)> PlayFlipFromAsync(BmotionBoundingRect snap, BmotionBoundingRect cur, Bmotion? crossfadeWith = null)
    {
        // Position mode animates translation only, avoiding scale distortion on text/aspect-
        // ratio-sensitive content (motion.dev's layout="position"); Size mode is the mirror image -
        // the element snaps to its new position and only the box scales (motion.dev's
        // layout="size"), for boxes that grow or shrink in place.
        bool translateToo = Layout.Mode != BmotionLayoutMode.Size;
        bool scaleToo = Layout.Mode != BmotionLayoutMode.Position;
        // The projection anchor is the point that appears to stay still. Measuring the delta from
        // that same point - rather than always from the top-left corner - is what makes a centre
        // anchor grow the box evenly instead of pushing it down and right.
        var anchor = LayoutAnchor.Sanitized();
        double snapAnchorX = snap.Left + anchor.X * snap.Width;
        double snapAnchorY = snap.Top + anchor.Y * snap.Height;
        double curAnchorX = cur.Left + anchor.X * cur.Width;
        double curAnchorY = cur.Top + anchor.Y * cur.Height;
        double dx = translateToo ? snapAnchorX - curAnchorX : 0;
        double dy = translateToo ? snapAnchorY - curAnchorY : 0;
        double sx = scaleToo && cur.Width > 0 ? snap.Width / cur.Width : 1;
        double sy = scaleToo && cur.Height > 0 ? snap.Height / cur.Height : 1;

        bool moves = !(Math.Abs(dx) < 0.5 && Math.Abs(dy) < 0.5 && Math.Abs(sx - 1) < 0.005 && Math.Abs(sy - 1) < 0.005);
        if (!moves && crossfadeWith is null) return (false, false);

        var t = BuildEffectiveTransition();
        double dur = t?.Type == BmotionTransitionType.Spring ? 600 : (t?.Duration ?? 0.5) * 1000;
        string easing = t?.Type == BmotionTransitionType.Spring
            ? "cubic-bezier(0.14,1,0.34,1)"
            : BmotionEaseFunctions.ToCssString(t);
        var flip = new BmotionFlip { Dx = dx, Dy = dy, Sx = sx, Sy = sy, DurationMs = dur, Easing = easing, OriginX = anchor.X, OriginY = anchor.Y };
        if (moves)
        {
            // The transform the element shows when the FLIP ends, compositor animations advanced by its length.
            string? finalT = Engine.GetTransformStringAfter(_id, dur);

            // Pause the engine's per-frame transform writes for the duration of the FLIP so the rAF
            // loop and the WAAPI layout animation don't both write `transform` and tear each other.
            Engine.SuspendTransformWrites(_id, dur);
            // Rects measured while the FLIP transform is in flight would be skewed; pause registry
            // recording until it settles.
            _flipUntilMs = Environment.TickCount64 + (long)dur + 50;

            await OnLayoutAnimationStart.InvokeAsync();
            // The ref is only handed over when someone is listening, so the common case costs no
            // JS→.NET callback at the end of every layout animation.
            await Interop.PlayWaapiFlipAsync(_id, flip, finalT, OnLayoutAnimationComplete.HasDelegate ? _dotnet : null);
        }

        if (crossfadeWith is not { _disposed: false }) return (moves, false);
        // The one leaving travels the other way, from its box onto this one's, over the same time and curve.
        crossfadeWith._crossfadingOut = true;
        await Interop.PlayLayoutCrossfadeAsync(_id, crossfadeWith._id,
            flip with { Dx = -dx, Dy = -dy, Sx = sx > 0 ? 1 / sx : 1, Sy = sy > 0 ? 1 / sy : 1 });
        return (moves, true);
    }

    /// <summary>Invoked by JS when a FLIP animation finishes or is superseded. Not for direct use.</summary>
    [JSInvokable]
    public async Task OnLayoutAnimationCompleted() => await OnLayoutAnimationComplete.InvokeAsync();

    // Raised by the engine once the animation settles, outside any event the renderer dispatched: a handler that fails
    // reaches the renderer (an ErrorBoundary, the circuit) as a failing event handler's exception does, not dropped
    // with the engine's fire-and-forget continuation.
    private async Task RaiseAnimationCompleteAsync(BmotionProps? props)
    {
        try { await OnAnimationComplete.InvokeAsync(props); }
        catch (Exception ex) when (!_disposed) { await DispatchExceptionAsync(ex); }
    }

    // ── Shared-element transitions (LayoutId) ──────────────────────────────────

    // While a FLIP is in flight, getBoundingClientRect includes its transform; recording then
    // would poison the registry with mid-animation rects.
    private long _flipUntilMs;

    private string? EffectiveLayoutId
        => LayoutId is null ? null
         : LayoutGroupCtx?.Name is { Length: > 0 } group ? $"{group}:{LayoutId}" : LayoutId;

    /// <summary>
    /// On mount: if another element with the same LayoutId was recently on screen, FLIP from its
    /// recorded rect to this element's natural position. Always records the natural rect first -
    /// it is this element's true layout position, measured before any FLIP transform applies.
    /// </summary>
    private async Task HandleSharedLayoutMountAsync()
    {
        var layoutId = EffectiveLayoutId;
        if (layoutId is null) return;
        var cur = await Interop.GetBoundingRectAsync(_id, MeasureOptions);
        if (cur == null)
        {
            await RevealIfHiddenForCrossfadeAsync();
            return;
        }
        // The element that held the id until now, still here on its way out: this one grows out of where it is
        // now - not where it was last recorded - and the two crossfade.
        var leaving = WillCrossfadeIn() ? LayoutRegistry.HolderOf(layoutId) : null;
        var prev = leaving is null ? null : await Interop.GetBoundingRectAsync(leaving._id, leaving.MeasureOptions);
        if (prev is null || leaving is { _disposed: true }) leaving = null;
        prev ??= LayoutRegistry.Get(layoutId);
        LayoutRegistry.Record(layoutId, cur);
        LayoutRegistry.Hold(layoutId, this);
        bool crossfaded = prev != null && (await PlayFlipFromAsync(prev, cur, leaving)).Crossfaded;
        // The crossfade, when it played, took the hidden start over; otherwise it is shown now.
        if (crossfaded) ForgetCrossfadeHiddenStyle();
        else await RevealIfHiddenForCrossfadeAsync();
    }

    // Whether this element, mounting, takes its LayoutId over from one that is still on screen on its way out - and so
    // crossfades in.
    private bool WillCrossfadeIn()
        => LayoutCrossfade && EffectiveLayoutId is { } layoutId
           && LayoutRegistry.HolderOf(layoutId) is { _isExiting: true, _disposed: false } holder
           && !ReferenceEquals(holder, this);

    // An element that will crossfade in renders hidden: on Blazor Server its crossfade starts a few round trips after
    // the first paint, and it would show at its new place, at full strength, until then. The bridge's crossfade (or
    // its cancellation) clears it; the first render's cached style forgets it, so no later render brings it back.
    private const string CrossfadeHiddenStyle = "filter:opacity(0);";
    private bool _hiddenForCrossfade;

    private void ForgetCrossfadeHiddenStyle()
    {
        if (!_hiddenForCrossfade) return;
        _hiddenForCrossfade = false;
        _initialStyleCache = _initialStyleCache?.Replace(CrossfadeHiddenStyle, string.Empty);
    }

    private async Task RevealIfHiddenForCrossfadeAsync()
    {
        if (!_hiddenForCrossfade) return;
        ForgetCrossfadeHiddenStyle();
        try { await Interop.CancelLayoutCrossfadeAsync(_id); } catch { /* the element is going */ }
    }

    // Set while this element, on its way out, crossfades onto the element that took its LayoutId over: a re-entry
    // takes it back.
    private bool _crossfadingOut;

    private async Task CancelCrossfadeOutAsync()
    {
        if (!_crossfadingOut) return;
        _crossfadingOut = false;
        try { await Interop.CancelLayoutCrossfadeAsync(_id); } catch { /* the element is going */ }
    }

    private async Task RecordLayoutRectAsync()
    {
        var layoutId = EffectiveLayoutId;
        if (layoutId is null) return;
        if (Environment.TickCount64 < _flipUntilMs) return;
        // Another element has taken the id over (this one is on its way out): where this one is no longer counts.
        if (LayoutRegistry.HolderOf(layoutId) is { } holder && !ReferenceEquals(holder, this)) return;
        var cur = await Interop.GetBoundingRectAsync(_id, MeasureOptions);
        if (cur != null) LayoutRegistry.Record(layoutId, cur);
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Programmatic API
    // ════════════════════════════════════════════════════════════════════════════

    public async ValueTask AnimateAsync(BmotionProps props, BmotionTransition? transition = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(props);
        if (cancellationToken.IsCancellationRequested) return;
        // Apply CSS safe mode to the imperative API too, matching the declarative ResolveProps path.
        props = GuardCss(props)!;
        var values = props.ToJsDictionary();
        // Route the explicit transition through the same pipeline as the declarative path so it
        // inherits the global color space AND respects reduced motion / TransitionSpeed - a raw
        // transition.ToConfig() would bypass ShouldReduceMotion() and animate when it shouldn't.
        var config = BuildEffectiveTransition(props, transition);
        // Cancellation stops just the properties this call animates (Stop with null keys would
        // clobber unrelated animations on the same element). The registration lives as long as the
        // animation does - AnimateToAsync returns once it has started, so disposing it then made a
        // token cancelled mid-flight do nothing - and is released when the animation settles, so
        // repeated calls with a long-lived token don't accumulate callbacks. The engine is single-threaded: a token
        // cancelled from another thread (CancelAfter's timer) stops it on the renderer's context, where it was started.
        // That stop is queued, and may run after this animation lost some of its properties to a newer one (or all of
        // them, before the release runs): it stops only the properties this animation still plays.
        var owner = cancellationToken.CanBeCanceled ? new object() : null;
        var registration = owner is not null
            ? cancellationToken.RegisterOnCallerContext(() => Engine.StopOwned(_id, values.Keys, owner))
            : null;
        try
        {
            await Engine.AnimateToAsync(_id, values, config, onSettled: registration is null ? null : registration.Dispose, owner: owner);
        }
        catch
        {
            registration?.Dispose();
            throw;
        }
    }

    public void Set(BmotionProps props)
    {
        ArgumentNullException.ThrowIfNull(props);
        Engine.SetInstant(_id, GuardCss(props)!.ToJsDictionary());
    }

    public async ValueTask SetAsync(BmotionProps props, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(props);
        if (cancellationToken.IsCancellationRequested) return;
        props = GuardCss(props)!;
        Engine.SetInstant(_id, props.ToJsDictionary());
        // Flush synchronous style update to DOM as individual declarations (never via cssText,
        // which would replace the element's entire inline style).
        var styles = props.ToCssStyleDictionary(TransformTemplate);
        if (styles.Count > 0)
            await Interop.ApplyStylesAsync(_id, styles);
    }

    public void Stop(params string[] properties) => Engine.Stop(_id, properties.Length > 0 ? properties : null);

    /// <summary>Pauses this element's animations in place.</summary>
    public void Pause() => Engine.SetPlaybackRate(_id, 0);

    /// <summary>Resumes this element's animations at normal speed.</summary>
    public void Resume() => Engine.SetPlaybackRate(_id, 1);

    /// <summary>Sets this element's playback rate: 1 = realtime, 0 = paused, 2 = twice as fast.</summary>
    public void SetPlaybackRate(double rate) => Engine.SetPlaybackRate(_id, rate);

    // ════════════════════════════════════════════════════════════════════════════
    // JS → C# callbacks (called from slim JS bridge)
    // ════════════════════════════════════════════════════════════════════════════

    // ── Hover ──────────────────────────────────────────────────────────────────
    [JSInvokable]
    public async Task OnPointerEnter()
    {
        var props = ResolveProps(EffectiveWhileHover);
        if (props != null)
            await Engine.ActivateGestureLayerAsync(_id, "hover", props.ToJsDictionary(), BuildEffectiveTransition(props));
        await OnHoverStart.InvokeAsync();
    }

    [JSInvokable]
    public async Task OnPointerLeave()
    {
        // Deactivate unconditionally: if WhileHover was cleared while the hover layer was still
        // active, a null guard here would strand the layer's styles. DeactivateGestureLayerAsync
        // is a no-op when no matching layer is active.
        await Engine.DeactivateGestureLayerAsync(_id, "hover");
        await OnHoverEnd.InvokeAsync();
    }

    // ── Tap ──────────────────────────────────────────────────────────────────
    [JSInvokable]
    public async Task OnPointerDown()
    {
        var props = ResolveProps(EffectiveWhileTap);
        if (props != null)
            await Engine.ActivateGestureLayerAsync(_id, "tap", props.ToJsDictionary(), BuildEffectiveTransition(props));
        await OnTapStart.InvokeAsync();
    }

    [JSInvokable]
    public async Task OnPointerUp(bool isInsideElement)
    {
        await Engine.DeactivateGestureLayerAsync(_id, "tap");
        if (isInsideElement) await OnTap.InvokeAsync();
        else await OnTapCancel.InvokeAsync(); // released outside the element ⇒ tap cancelled
    }

    [JSInvokable]
    public async Task OnPointerCancel()
    {
        await Engine.DeactivateGestureLayerAsync(_id, "tap");
        await OnTapCancel.InvokeAsync();
    }

    // ── Focus ──────────────────────────────────────────────────────────────────
    [JSInvokable]
    public async Task OnFocusIn()
    {
        var props = ResolveProps(EffectiveWhileFocus);
        if (props != null)
            await Engine.ActivateGestureLayerAsync(_id, "focus", props.ToJsDictionary(), BuildEffectiveTransition(props));
        await OnFocusStart.InvokeAsync();
    }

    [JSInvokable]
    public async Task OnFocusOut()
    {
        await Engine.DeactivateGestureLayerAsync(_id, "focus");
        await OnFocusEnd.InvokeAsync();
    }

    // ── Drag ──────────────────────────────────────────────────────────────────
    [JSInvokable]
    public async Task OnPointerDown_Drag()
    {
        // Before the overlay: it must not take the transform over from the drag (see BeginDrag).
        Engine.BeginDrag(_id);
        var props = ResolveProps(WhileDrag);
        if (props != null)
            await Engine.ActivateGestureLayerAsync(_id, "drag", props.ToJsDictionary(), BuildEffectiveTransition(props));
        await OnDragStart.InvokeAsync();
    }

    /// <summary>
    /// Shows or hides the <see cref="WhileDrag"/> overlay without a pointer drag - an item a keyboard user has picked
    /// up in a <see cref="BmotionReorderGroup{TItem}"/> lifts exactly as a dragged one does.
    /// </summary>
    internal async Task ShowDragOverlayAsync(bool show)
    {
        if (!show)
        {
            await Engine.DeactivateGestureLayerAsync(_id, "drag");
            return;
        }
        var props = ResolveProps(WhileDrag);
        if (props != null)
            await Engine.ActivateGestureLayerAsync(_id, "drag", props.ToJsDictionary(), BuildEffectiveTransition(props));
    }

    /// <summary>
    /// Called from JS with each drag position: synchronously per pointer move on WebAssembly, and
    /// asynchronously at most once per animation frame on Blazor Server.
    /// </summary>
    [JSInvokable] public void SetDragPosition(double x, double y) => Engine.SetDragPosition(_id, x, y);

    /// <summary>
    /// Called from JS at drag start for the element's current x/y: synchronously on WebAssembly; on
    /// Blazor Server (which reads the position off the element instead) only so that compositor
    /// animations the drag interrupts are folded back into the engine's state.
    /// </summary>
    [JSInvokable]
    public BmotionXY GetCurrentXY()
    {
        var (x, y) = Engine.GetCurrentXY(_id);
        return new BmotionXY(x, y);
    }

    /// <summary>
    /// The element's current x/y, read without taking any animation over (see
    /// <see cref="BmotionAnimationEngine.PeekCurrentXY(string)"/>) - for a reorder group measuring its items.
    /// </summary>
    internal BmotionXY PeekCurrentXY()
    {
        var (x, y) = Engine.PeekCurrentXY(_id);
        return new BmotionXY(x, y);
    }

    [JSInvokable] public async Task OnDragMove() => await OnDrag.InvokeAsync();

    /// <summary>Invoked by JS the moment direction lock resolves the drag's axis. Not for direct use.</summary>
    [JSInvokable]
    public async Task OnDirectionLocked(string axis)
        => await OnDirectionLock.InvokeAsync(
            string.Equals(axis, "y", StringComparison.OrdinalIgnoreCase) ? BmotionDragAxis.Y : BmotionDragAxis.X);

    [JSInvokable]
    public async Task OnPointerUp_Drag(double velX, double velY,
        double? boundLeft = null, double? boundRight = null, double? boundTop = null, double? boundBottom = null)
    {
        await Engine.DeactivateGestureLayerAsync(_id, "drag");

        if (DragSnapToOrigin)
        {
            // End the drag first (momentum off, no constraints) so the engine clears its dragging
            // state - the same cleanup the non-snap path below gets - before animating back.
            await Engine.EndDragAsync(_id, velX, velY, momentum: false, constraints: null, axis: null, snapTransition: null);
            // Snapping back to the origin is a spring, not a coast: a DragTransition authored as an
            // inertia describes the momentum (which is off here), so fall back to the default spring
            // rather than handing the return trip an inertia config it can't express.
            var dragT = DragTransition?.ToConfig();
            var snapT = dragT is { Type: not BmotionTransitionType.Inertia } ? dragT : new BmotionTransitionConfig
                { Type = BmotionTransitionType.Spring, Stiffness = 400, Damping = 35 };
            // A movement like any other: under reduced motion it lands (or does what ReducedMotion says).
            await Engine.AnimateToAsync(_id,
                new Dictionary<string, object?> { ["x"] = 0.0, ["y"] = 0.0 }, AsPlayedHere(snapT));
        }
        else
        {
            // JS reports the pixel bounds it actually constrained this drag with. Element-bounds
            // configs (Parent/Within) only exist in resolved form there, so prefer the reported
            // bounds; fall back to the static parameter when none arrived (e.g. no constraints).
            var constraints = boundLeft.HasValue || boundRight.HasValue || boundTop.HasValue || boundBottom.HasValue
                ? new BmotionDragConstraints { Left = boundLeft, Right = boundRight, Top = boundTop, Bottom = boundBottom }
                : DragConstraints;
            await Engine.EndDragAsync(
                _id, velX, velY, DragMomentum, constraints,
                Drag.Axis == BmotionDragAxis.Both ? null : Drag.Axis.ToString().ToLowerInvariant(),
                DragTransition?.ToConfig(),
                reducedMotion: IsMotionReduced());
        }

        await OnDragEnd.InvokeAsync();
    }

    // ── Pan (pointer moves without moving the element) ──────────────────────────
    [JSInvokable]
    public async Task OnPanStart_() => await OnPanStart.InvokeAsync();

    [JSInvokable]
    public async Task OnPanMove(double pointX, double pointY,
        double deltaX, double deltaY, double offsetX, double offsetY,
        double velocityX, double velocityY)
    {
        if (OnPan.HasDelegate)
        {
            await OnPan.InvokeAsync(new BmotionPanInfo
            {
                Point    = new BmotionPoint { X = pointX,    Y = pointY },
                Delta    = new BmotionPoint { X = deltaX,    Y = deltaY },
                Offset   = new BmotionPoint { X = offsetX,   Y = offsetY },
                Velocity = new BmotionPoint { X = velocityX, Y = velocityY },
            });
        }
    }

    [JSInvokable]
    public async Task OnPanEnd_() => await OnPanEnd.InvokeAsync();

    // ── Viewport ──────────────────────────────────────────────────────────────
    [JSInvokable]
    public async Task OnIntersect(bool isIntersecting)
    {
        if (isIntersecting)
        {
            var props = ResolveProps(EffectiveWhileInView);
            if (props != null)
                await Engine.ActivateGestureLayerAsync(_id, "inview", props.ToJsDictionary(), BuildEffectiveTransition(props));
            await OnViewportEnter.InvokeAsync();
        }
        else
        {
            if (!(EffectiveViewport?.Once ?? Once))
                await Engine.DeactivateGestureLayerAsync(_id, "inview");
            await OnViewportLeave.InvokeAsync();
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Helpers
    // ════════════════════════════════════════════════════════════════════════════

    private static readonly HashSet<string> _pathDrawableTags = new(StringComparer.OrdinalIgnoreCase)
    {
        "path", "circle", "ellipse", "line", "polyline", "polygon", "rect",
    };

    private bool NeedsPathLength() =>
        HasPathLength(EffectiveInitial) || HasPathLength(EffectiveAnimate) || HasPathLength(EffectiveExit) ||
        HasPathLength(EffectiveWhileHover) || HasPathLength(EffectiveWhileTap) || HasPathLength(EffectiveWhileFocus) ||
        HasPathLength(EffectiveWhileInView) || HasPathLength(WhileDrag);

    // Resolve the effective props (direct or variant-referenced) so pathLength is detected
    // whether the target carries Props directly or points at a variant label.
    private bool HasPathLength(BmotionTarget? t) =>
        ResolveProps(t)?.PathLength != null;

    private BmotionProps? ResolveProps(BmotionTarget? target)
    {
        if (target == null || target.IsDisabled) return null;
        if (target.HasProps) return GuardCss(target.Props);
        if (target.IsVariant)
        {
            var name = target.Variant!;
            return ResolveVariant(name);
        }
        return null;
    }

    // The variant called `name`: this element's own, else the one it inherits. Unchecked - for reading it, not playing it.
    private BmotionProps? LookupVariant(string name) => Variants?.Get(name, Custom) ?? VariantCtx?.Variants?.Get(name, Custom);

    // The variant called `name`, checked (GuardCss) as every target the element plays is: ResolveProps for its own
    // targets, this for the variants it plays by name, and the imperative API for the rest.
    private BmotionProps? ResolveVariant(string name) => GuardCss(LookupVariant(name));

    // The rejections Warn mode has reported for this element: a target is resolved several times a render, and each
    // rejected declaration is worth one warning, not one per resolve.
    private BmotionCssWarnings? _cssWarned;

    /// <summary>
    /// Opt-in CSS-injection safe mode (<see cref="BmotionOptions.CssSafeMode"/>): validates every
    /// string-valued CSS declaration a target carries - name and value - warning (once per declaration)
    /// or throwing on a rejected one. A no-op (returns immediately) when the mode is Off, so the default
    /// path pays nothing. A caller that awaits before writing the props serializes them first, so what is
    /// written is what was checked.
    /// </summary>
    private BmotionProps? GuardCss(BmotionProps? props)
    {
        if (props is null || Options.CssSafeMode == BmotionCssSafeMode.Off) return props;
        BmotionCssValidator.Enforce(props, Options.CssSafeMode, Logger, _id, _cssWarned ??= new());
        return props;
    }

    /// <summary>
    /// Resolves whether motion should be reduced for this element.
    /// <para>
    /// Reduced motion is <b>opt-in</b>: an element only reduces motion when it is inside a
    /// <see cref="BmotionConfig"/>. Within one, an explicit
    /// <see cref="BmotionConfigContext.ReduceMotion"/> value (true/false) always wins; when it is
    /// <c>null</c> the OS <c>prefers-reduced-motion</c> preference is respected. Elements with no
    /// surrounding config always animate, so the OS preference never silently disables animations
    /// an app didn't opt into.
    /// </para>
    /// </summary>
    private bool ShouldReduceMotion()
    {
        // A local <BmotionConfig ReduceMotion="true|false"> is always an explicit override.
        return IsMotionReduced(Options.ReducedMotion, Engine.OsPrefersReducedMotion, ConfigCtx?.ReduceMotion, ConfigCtx is not null);
    }

    /// <summary>
    /// Whether motion is reduced, by <paramref name="mode"/> (<see cref="BmotionOptions.ReducedMotion"/>): the one
    /// rule every path that animates follows - this element, a drag's release, a reorder group's siblings and
    /// <see cref="BmotionAnimateService"/>. A local <see cref="BmotionConfig"/>'s <paramref name="configReduce"/> is
    /// always an explicit override; under the default <see cref="BmotionReducedMotionMode.IgnoreUnlessConfigured"/> the OS
    /// preference counts only <paramref name="insideConfig"/>.
    /// </summary>
    internal static bool IsMotionReduced(
        BmotionReducedMotionMode mode, bool osPrefersReducedMotion, bool? configReduce = null, bool insideConfig = false)
    {
        if (configReduce is bool reduce) return reduce;
        if (mode == BmotionReducedMotionMode.Always) return true;
        return OsPreferenceMatters(mode, configReduce, insideConfig) && osPrefersReducedMotion;
    }

    /// <summary>
    /// Whether the OS preference can change <see cref="IsMotionReduced(BmotionReducedMotionMode, bool, bool?, bool)"/>'s
    /// answer - the only case it is worth an interop round trip to read it from the browser. Not under a local
    /// <see cref="BmotionConfig"/>'s <paramref name="configReduce"/> (an explicit override), nor under
    /// <see cref="BmotionReducedMotionMode.Always"/>/<see cref="BmotionReducedMotionMode.Never"/>; under the default
    /// <see cref="BmotionReducedMotionMode.IgnoreUnlessConfigured"/> only <paramref name="insideConfig"/>.
    /// </summary>
    internal static bool OsPreferenceMatters(BmotionReducedMotionMode mode, bool? configReduce = null, bool insideConfig = false)
        => configReduce is null && mode switch
        {
            BmotionReducedMotionMode.User => true,
            BmotionReducedMotionMode.Always or BmotionReducedMotionMode.Never => false,
            // IgnoreUnlessConfigured (back-compat): OS preference matters only inside a config.
            _ => insideConfig,
        };

    // Under reduced motion we keep opacity, colour, filters and shadows animating (Motion's "user" semantics: they
    // change how something looks, not where it is or how big) while transform/layout/dimension changes snap
    // instantly. These are the properties that survive.
    private static readonly string[] _reducedRetainedProps =
        ["opacity", "backgroundColor", "color", "borderColor", "outlineColor", "fill", "stroke",
         "filter", "backdropFilter", "boxShadow", "textShadow"];

    /// <summary>An instant (zero-duration) transition used when motion is reduced.</summary>
    internal static BmotionTransitionConfig InstantTransition()
        => new() { Type = BmotionTransitionType.Tween, Duration = 0, Delay = 0 };

    /// <summary>
    /// Builds the reduced-motion transition: an instant base (so transforms/layout/dimensions snap)
    /// with per-property overrides that let opacity and color keep animating with their normal
    /// transition. This is softer and more correct than collapsing every property to instant.
    /// </summary>
    internal static BmotionTransitionConfig BuildReducedTransition(BmotionTransitionConfig? normal)
    {
        // A default-constructed config matches the engine's null-transition fallback (see
        // BmotionElementAnimationState.AnimateTo), so retained props animate with normal timing.
        var retained = normal ?? new BmotionTransitionConfig();
        var reduced = InstantTransition();
        reduced.Properties = new Dictionary<string, BmotionTransitionConfig>(StringComparer.Ordinal);
        // Each keeps the transition it plays with normally: its own override when the normal transition has one (what
        // plays it reads one level of overrides only, so a nested one would be lost), else the normal transition.
        foreach (var key in _reducedRetainedProps)
            reduced.Properties[key] = normal?.Properties?.GetValueOrDefault(key) ?? retained;
        return reduced;
    }

    private BmotionTransitionConfig? BuildEffectiveTransition(BmotionProps? props = null, BmotionTransition? explicitTransition = null)
    {
        var normal = BuildNormalTransition(props, explicitTransition);
        // Reduced motion: snap transforms/layout but keep opacity/color animating (or what ReducedMotion says).
        return IsMotionReduced() ? ReducedVariant(normal) : normal;
    }

    /// <summary>How this element reduces its motion: its own <see cref="ReducedMotion"/>, else its preset's.</summary>
    private BmotionReducedMotionBehavior ReducedMotionBehavior
        => ReducedMotion ?? Preset?.ReducedMotion ?? BmotionReducedMotionBehavior.Reduce;

    /// <summary>Whether motion is reduced here, and this element gives any of it up (it isn't kept in full).</summary>
    private bool IsMotionReduced() => ReducedMotionBehavior != BmotionReducedMotionBehavior.Full && ShouldReduceMotion();

    /// <summary>
    /// <paramref name="normal"/> as this element plays it: reduced when motion is reduced here. For what animates the
    /// element from outside it - a <see cref="BmotionReorderGroup{TItem}"/> moving its siblings out of the way.
    /// </summary>
    internal BmotionTransitionConfig? AsPlayedHere(BmotionTransitionConfig? normal) => IsMotionReduced() ? ReducedVariant(normal) : normal;

    /// <summary>The transition <paramref name="normal"/> becomes when motion is reduced, by <see cref="ReducedMotionBehavior"/>.</summary>
    private BmotionTransitionConfig? ReducedVariant(BmotionTransitionConfig? normal) => ReducedMotionBehavior switch
    {
        BmotionReducedMotionBehavior.Full => normal,
        BmotionReducedMotionBehavior.Instant => InstantTransition(),
        _ => BuildReducedTransition(normal),
    };

    /// <summary>
    /// Applies <see cref="BmotionWhen.AfterChildren"/> to this container's own animation by delaying it
    /// until the child cascade below it has finished. Only meaningful on an element that publishes
    /// a variant context, and skipped under reduced motion (where the cascade is instant anyway, so
    /// waiting for it would just be dead time before the container appears).
    /// </summary>
    private BmotionTransitionConfig? ApplyAfterChildren(BmotionTransitionConfig? config)
    {
        if (EffectiveTransition is not { When: BmotionWhen.AfterChildren }) return config;
        if (_ownVariantCtx is null || IsMotionReduced()) return config;
        double wait = _ownVariantCtx.MaxChildFinishSeconds();
        if (wait <= 0) return config;
        // BuildNormalTransition already returned a fresh instance, so mutating is safe; a null one
        // means "engine defaults", which still needs a real config to carry the delay.
        var result = config ?? new BmotionTransitionConfig();
        result.Delay += wait;
        return result;
    }

    private BmotionTransitionConfig? BuildNormalTransition(BmotionProps? props, BmotionTransition? explicitTransition = null)
    {
        // Resolution order: an explicit transition (programmatic AnimateAsync) wins, then the one
        // embedded in the target, then the component's Transition, then the <BmotionConfig> default.
        var t = explicitTransition ?? props?.Transition ?? EffectiveTransition ?? ConfigCtx?.DefaultTransition;
        if (t == null) return null;
        // ToConfig returns a fresh instance (safe to mutate below) and inherits the global
        // <BmotionConfig> color space wherever this transition - or any per-property override -
        // didn't set its own, so a per-property color override doesn't silently fall back to sRGB
        // under a global OKLab config (the engine uses the per-key config verbatim, see
        // BmotionElementAnimationState.AnimateTo).
        var config = t.ToConfig(ConfigCtx?.ColorSpace);
        if (ConfigCtx?.TransitionSpeed is double speed && speed != 1.0)
        {
            // TransitionSpeed is a rate: 2 = twice as fast, 0.5 = half speed, <= 0 = instant.
            // Scale every time-based field so the whole animation is consistently sped up /
            // slowed down - not just the tween duration (which left delays and duration-based
            // springs out of sync with the requested speed).
            if (speed <= 0)
            {
                config.Duration = 0;
                config.Delay = 0;
                config.RepeatDelay = 0;
                if (config.VisualDuration.HasValue) config.VisualDuration = 0;
            }
            else
            {
                config.Duration /= speed;
                config.Delay /= speed;
                config.RepeatDelay /= speed;
                if (config.VisualDuration.HasValue) config.VisualDuration /= speed;
            }
        }
        return config;
    }

    private BmotionTransitionConfig BuildEffectiveTransitionWithDelay(double extraDelay, BmotionProps? props = null)
    {
        // Reduced motion: keep opacity/color animating but skip the stagger delay (accessibility).
        if (IsMotionReduced()) return ReducedVariant(BuildNormalTransition(props)) ?? new BmotionTransitionConfig();

        // BuildNormalTransition returns a fresh instance (or none existed), so mutating is safe.
        var t = BuildNormalTransition(props) ?? new BmotionTransitionConfig();
        if (extraDelay > 0) t.Delay += extraDelay;
        return t;
    }

    private Dictionary<string, object?> BuildEventFlags()
    {
        var d = new Dictionary<string, object?>();
        if (EffectiveWhileHover != null || OnHoverStart.HasDelegate || OnHoverEnd.HasDelegate) d["hover"] = true;
        if (EffectiveWhileTap != null || OnTapStart.HasDelegate || OnTap.HasDelegate || OnTapCancel.HasDelegate) d["tap"] = true;
        // A tap that does something is reached from the keyboard too: the bridge makes an element that can't take focus
        // (and wraps no control that can) focusable. One that only animates (WhileTap) adds no tab stop.
        if (OnTapStart.HasDelegate || OnTap.HasDelegate) d["tapFocusable"] = true;
        if (EffectiveWhileFocus != null || OnFocusStart.HasDelegate || OnFocusEnd.HasDelegate) d["focus"] = true;
        if (OnPanStart.HasDelegate || OnPan.HasDelegate || OnPanEnd.HasDelegate) d["pan"] = true;
        // Only emitted when opting out, so the default flags dictionary (and its signature) is
        // unchanged for the overwhelmingly common propagating case.
        if (!GesturePropagation) d["gesturePropagation"] = false;
        if (Drag.Enabled)
        {
            d["drag"] = true;
            if (Drag.Axis != BmotionDragAxis.Both) d["dragAxis"] = Drag.Axis.ToString().ToLowerInvariant();
            // ToJsObject sanitises each edge (finite, clamped to [0, 1]) so the JS elasticity
            // math never receives NaN/±Infinity.
            d["dragElastic"] = DragElastic.ToJsObject();
            if (DragConstraints != null) d["dragConstraints"] = DragConstraints.ToJsObject();
            if (DragDirectionLock) d["dragDirectionLock"] = true;
            if (DragPropagation) d["dragPropagation"] = true;
            if (DragAutoScroll) d["dragAutoScroll"] = true;
            if (!string.IsNullOrWhiteSpace(DragHandle)) d["dragHandle"] = DragHandle;
            if (!DragListener) d["dragListener"] = false;
            // Without synchronous interop (Blazor Server) the bridge reports drag positions through
            // async calls, one per animation frame, instead of reading and writing them inline.
            if (!Interop.IsInProcess) d["dragAsync"] = true;
            // OnDrag is raised per move from the bridge: with no handler it would be a call for nothing - a SignalR
            // message per frame of every drag on Blazor Server.
            if (!OnDrag.HasDelegate) d["dragMoveEvents"] = false;
        }
        return d;
    }

    // ── Drag controls ──────────────────────────────────────────────────────────

    private BmotionDragControls? _attachedDragControls;

    /// <summary>Keeps the (single) attached <see cref="BmotionDragControls"/> current with the parameter.</summary>
    private void ReconcileDragControls()
    {
        if (ReferenceEquals(_attachedDragControls, DragControls)) return;
        _attachedDragControls?.Detach(this);
        _attachedDragControls = DragControls;
        _attachedDragControls?.Attach(this);
    }

    /// <summary>Starts this element's drag from an external pointer event (see <see cref="BmotionDragControls"/>).</summary>
    internal ValueTask StartDragAsync(PointerEventArgs e)
        => _initialized
            ? Interop.StartDragAsync(_id, e.PointerId, e.ClientX, e.ClientY)
            : ValueTask.CompletedTask;

    /// <summary>
    /// Re-wires the JS gesture listeners when the effective event set changes. Attaching always
    /// runs the JS-side cleanup first, so passing an empty set also safely detaches everything.
    /// </summary>
    private async Task ReconcileEventListenersAsync()
    {
        var events = BuildEventFlags();
        var sig = SignatureOf(events);
        if (sig == _eventFlagsSig) return;
        _eventFlagsSig = sig;
        await Interop.AttachEventListenersAsync(_id, events, _dotnet!);
    }

    /// <summary>Re-observes (or stops observing) the viewport when the effective options change.</summary>
    private async Task ReconcileViewportAsync()
    {
        // The viewport signature intentionally ignores WhileInView (it only tracks observation
        // options). So if WhileInView is cleared while other viewport callbacks keep observation
        // alive, the signature is unchanged and the early-return below would skip reconciliation,
        // stranding an already-active in-view layer. Detect that transition explicitly and clear it.
        bool whileInViewSet = EffectiveWhileInView != null;
        if (_whileInViewSet && !whileInViewSet)
            await Engine.DeactivateGestureLayerAsync(_id, "inview");
        else if (!_whileInViewSet && whileInViewSet)
            // WhileInView was just enabled. If observation is already active for other viewport
            // callbacks the (option-only) signature is unchanged, so the early-return below would
            // skip activating the in-view layer for an element that may already be visible. Drop
            // the cached signature to force re-observation, which makes JS re-report the current
            // intersection state (and activates the layer only when actually in view).
            _viewportSig = null;
        _whileInViewSet = whileInViewSet;

        var sig = BuildViewportSignature();
        if (sig == _viewportSig) return;
        _viewportSig = sig;
        if (sig == null)
        {
            await Interop.UnobserveViewportAsync(_id);
            // Unobserving stops future intersect callbacks but doesn't undo an already-active
            // in-view layer, so clear it here to avoid leaving inview styles stuck on the element.
            await Engine.DeactivateGestureLayerAsync(_id, "inview");
            return;
        }
        if (EffectiveViewport is { } viewport)
            await Interop.ObserveViewportWithOptionsAsync(_id, _dotnet!, viewport);
        else
            await Interop.ObserveViewportAsync(_id, _dotnet!, Once);
    }

    private string? BuildViewportSignature()
    {
        bool needed = EffectiveWhileInView != null || OnViewportEnter.HasDelegate || OnViewportLeave.HasDelegate;
        if (!needed) return null;
        return EffectiveViewport is { } viewport
            ? $"opt|{viewport.Once}|{viewport.Margin}|{viewport.Amount}|{viewport.Root}"
            : $"once|{Once}";
    }

    // ── Scroll-driven timeline ─────────────────────────────────────────────────

    private BmotionScrollTimeline? _attachedTimeline;
    private BmotionTarget? _timelineTarget;
    private int _timelineToken;

    /// <summary>
    /// Keeps the scroll-driven animation current with <see cref="Timeline"/> and the animate
    /// target, and reports whether one is live. When it is, the browser owns those properties and
    /// the time-based paths must leave them alone.
    /// <para>
    /// A target the browser can't interpolate for us (anything beyond transforms and opacity)
    /// leaves the token at 0 and returns <c>false</c>, so the caller runs the ordinary time-based
    /// animation instead. That state is remembered, so the failed attach isn't retried on every
    /// subsequent render.
    /// </para>
    /// </summary>
    private async Task<bool> ReconcileScrollTimelineAsync()
    {
        // An element that lands everything at once under reduced motion (ReducedMotion="Instant") gives up its
        // scroll-driven animation too, transforms and opacity alike: the time-based path then lands the target.
        // Compared like the timeline itself, so a change of ReducedMotion detaches or re-attaches it.
        var timeline = ReducedMotionBehavior == BmotionReducedMotionBehavior.Instant && IsMotionReduced() ? null : Timeline;
        var target = timeline is null ? null : EffectiveAnimate;

        if (BmotionScrollTimeline.AreEquivalent(_attachedTimeline, timeline) &&
            BmotionTarget.AreEquivalent(_timelineTarget, target))
            return _timelineToken != 0;

        if (_timelineToken != 0)
        {
            await Engine.DetachScrollTimelineAsync(_id, _timelineToken);
            _timelineToken = 0;
        }
        _attachedTimeline = timeline;
        _timelineTarget = target;

        if (timeline is null || target is null) return false;

        var props = ResolveProps(target);
        if (props is null) return false;

        _timelineToken = await Engine.AttachScrollTimelineAsync(_id, props.ToJsDictionary(), timeline);
        if (_timelineToken == 0)
        {
            Logger?.LogWarning(
                "Bit.Bmotion: element '{Id}' has a Timeline but its Animate target isn't scroll-drivable "
                + "(only transform components and opacity are). Falling back to the time-based animation.", _id);
            return false;
        }
        return true;
    }

    // ── Motion-value bindings ──────────────────────────────────────────────────

    private readonly List<IDisposable> _valueSubscriptions = new();
    private Dictionary<string, BmotionValue<double>>? _boundValues;
    private Dictionary<string, BmotionValue<string>>? _boundStringValues;

    /// <summary>
    /// (Re)subscribes to the bound motion values when the <see cref="Values"/> or
    /// <see cref="StringValues"/> dictionary instance changes. Each change writes straight into
    /// the engine (no component re-render); the engine's dirty-flag batching flushes it on the
    /// next frame.
    /// </summary>
    private void ReconcileValueBindings()
    {
        if (ReferenceEquals(_boundValues, Values) && ReferenceEquals(_boundStringValues, StringValues))
            return;

        foreach (var subscription in _valueSubscriptions) subscription.Dispose();
        _valueSubscriptions.Clear();
        _boundValues = Values;
        _boundStringValues = StringValues;

        if (Values != null)
            foreach (var (key, value) in Values)
            {
                var propertyKey = key;
                _valueSubscriptions.Add(value.Subscribe(v =>
                    Engine.SetInstant(_id, new Dictionary<string, object?> { [propertyKey] = v })));
                // Seed the current value so the element reflects it before the first change.
                Engine.SetInstant(_id, new Dictionary<string, object?> { [propertyKey] = value.Value });
            }

        if (StringValues != null)
            foreach (var (key, value) in StringValues)
            {
                var propertyKey = key;
                _valueSubscriptions.Add(value.Subscribe(v =>
                    Engine.SetInstant(_id, new Dictionary<string, object?> { [propertyKey] = v })));
                Engine.SetInstant(_id, new Dictionary<string, object?> { [propertyKey] = value.Value });
            }
    }

    /// <summary>Builds a stable, order-independent string signature for an event-flags dictionary.</summary>
    private static string SignatureOf(Dictionary<string, object?> d)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var key in d.Keys.OrderBy(k => k, StringComparer.Ordinal))
        {
            sb.Append(key).Append('=');
            AppendValue(sb, d[key]);
            sb.Append(';');
        }
        return sb.ToString();
    }

    private static void AppendValue(System.Text.StringBuilder sb, object? value)
    {
        switch (value)
        {
            case null:
                sb.Append("null");
                break;
            case double dbl:
                sb.Append(BmotionCssFormat.Num(dbl));
                break;
            case bool b:
                sb.Append(b ? "1" : "0");
                break;
            case IDictionary<string, object?> nested:
                sb.Append('{');
                foreach (var key in nested.Keys.OrderBy(k => k, StringComparer.Ordinal))
                {
                    sb.Append(key).Append(':');
                    AppendValue(sb, nested[key]);
                    sb.Append(',');
                }
                sb.Append('}');
                break;
            default:
                sb.Append(Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture));
                break;
        }
    }

    // ════════════════════════════════════════════════════════════════════════════
    // Dispose
    // ════════════════════════════════════════════════════════════════════════════

    // Set first thing in DisposeAsync; checked after every await of InitialiseAsync.
    private bool _disposed;

    public async ValueTask DisposeAsync()
    {
        _disposed = true;
        foreach (var subscription in _valueSubscriptions) subscription.Dispose();
        _valueSubscriptions.Clear();
        _attachedDragControls?.Detach(this);
        PresenceCtx?.Unregister(this);
        if (EffectiveLayoutId is { } layoutId) LayoutRegistry.Release(layoutId, this);
        if (_variantChildIndex >= 0) VariantCtx?.UnregisterChild(_variantChildIndex);
        if (_timelineToken != 0)
        {
            await Engine.DetachScrollTimelineAsync(_id, _timelineToken);
            _timelineToken = 0;
        }
        Engine.UnregisterElement(_id);
        try { await Interop.UnregisterElementAsync(_id); } catch { /* ignore during teardown */ }
        try { await Interop.UnobserveViewportAsync(_id); } catch { /* ignore during teardown */ }
        _dotnet?.Dispose();
    }
}
