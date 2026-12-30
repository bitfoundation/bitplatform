namespace BitBlazorUI {
    export namespace Callouts {
        // Matches the attributes that Blazor's CSS isolation generates (e.g. `b-abc1234567`).
        export const CSS_SCOPE_REGEX = /^b-[a-z0-9]+$/i;
        // Matches the data-* attributes a page scopes a theme or a color scheme with (data-theme, data-bs-theme,
        // data-color-scheme, data-mode, ...), which are the only data-* attributes the chain a relocated callout
        // is moved into copies (see isMirroredAttribute).
        export const THEME_DATA_ATTRIBUTE_REGEX = /^data-(?:[a-z0-9]+-)*(?:theme|scheme|mode)$/i;
        // The attribute a component renders on its root while the style of a passing state of that root - the
        // Styles.Focused of an input, the Styles.Toggled of a split button - is applied, holding the style the
        // root has without it. A link copying that root reads its style from there rather than from the style
        // attribute, so a popup never takes on the look of a state that comes and goes as the focus moves
        // between the field and the popup itself (see mirrorPopupStyle).
        export const POPUP_STYLE_ATTRIBUTE = 'data-bit-popup-style';
        // The elements a link of that chain is created as when it stands for one of them, so that a selector
        // naming the tag of an ancestor (aside, nav, section, li, td, ...) still matches the copy. Everything
        // else - a form, a label, a button, a custom element, an element display: contents would hide, anything
        // whose copy would act rather than only look like it - is copied as a div. So is an element HTML allows no
        // role="none" on (main, dt, dd, caption): a copy takes that role to drop out of the accessibility tree (see
        // syncChainLink), and a <main role="none"> is a role the element does not permit, while a main left a
        // landmark would be a second main of the page. That is a trade made on purpose: a selector naming one of
        // those tags as an ancestor (`main .menu`, `dd > .x`, `caption ...`) no longer reaches a popup moved to the
        // body, which a class on that ancestor (copied with it) still does.
        export const MIRRORED_TAGS = [
            'div', 'span', 'section', 'article', 'aside', 'nav', 'header', 'footer', 'search', 'hgroup',
            'p', 'blockquote', 'address', 'figure', 'figcaption', 'ul', 'ol', 'li', 'menu', 'dl',
            'table', 'thead', 'tbody', 'tfoot', 'tr', 'td', 'th'
        ];
        // How close to a corner of the callout the arrow may be placed, so that it never lands on the
        // rounded corner itself, where half of it would be cut away by the radius.
        export const ARROW_CORNER_INSET = 16;
        export const _calloutOriginalParents: Map<string, {
            callout: HTMLElement,
            parent: Element | null,
            nextSibling: Node | null,
            overlay: HTMLElement | null,
            overlayParent: Element | null,
            overlayNextSibling: Node | null,
            arrow: HTMLElement | null,
            arrowParent: Element | null,
            arrowNextSibling: Node | null,
            wrapper: HTMLElement | null,
            holder: HTMLElement | null,
            observer: MutationObserver | null
        }> = new Map();
        // The closing responsive panels that are left in the chain they were relocated into until their exit
        // transition has run (see restoreAfterTransition), by callout id, with the timer that puts them back.
        export const _pendingRestores: Map<string, number> = new Map();
        // The one detached element every style string of the chain is parsed through (see parseStyle).
        export let _scratch: HTMLElement | null = null;

        export function toggle(
            dotnetObj: DotNetObject,
            componentId: string,
            component: HTMLElement | null,
            calloutId: string,
            callout: HTMLElement | null,
            // The id of the overlay that covers the page while the callout is open and takes the clicks
            // that dismiss it, or '' for a callout that renders none and leaves the page its own clicks -
            // which is what hands the dismissal to the page-level handler at the foot of this script.
            overlayId: string,
            isCalloutOpen: boolean,
            responsiveMode: BitResponsiveMode,
            dropDirection: BitDropDirection,
            // true or false for a component whose Dir names a direction, or null when its Dir leaves the direction
            // to the page (unset) or to its content (Auto): the component is then asked for the direction it is
            // actually laid out in, every time the callout is placed, so a page or content that changed direction
            // since it opened is followed too.
            isRtl: boolean | null,
            scrollContainerId: string,
            // The height in pixels of everything the callout renders around its scroll container, which comes
            // off the room that container is given. A NEGATIVE value has the callout measure it itself, which
            // is what a consumer whose chrome is sized with overridable custom properties passes.
            scrollOffset: number,
            headerId: string,
            footerId: string,
            setCalloutWidth: boolean,
            fixedCalloutWidth: boolean,
            maxWindowWidth: number,
            // An optional cap on the scrollable content of the callout, in pixels. It is applied on top
            // of the space the viewport leaves, so it can only ever make the list shorter. Zero (the
            // default for the components that do not offer it) means the viewport alone decides.
            maxHeight: number = 0,
            // The id of the arrow (beak) element that points at the component, or '' for the callouts
            // that do not show one - which is what every component that does not offer an arrow passes.
            arrowId: string = '',
            // Extra distance in pixels between the component and the callout, on top of the 1px the
            // placement always leaves. Zero (the default) keeps the callout tucked against the component.
            gap: number = 0,
            // Keeps the page moving under the callout from dismissing it: a scroll or a resize re-anchors
            // it to its component instead. Another callout opening still takes over from it.
            noDismiss: boolean = false,
            // The side of the component the callout is preferably placed on ('top', 'bottom', 'start' or
            // 'end'), or '' to leave the placement entirely to the drop direction, which is what every
            // component that does not offer the choice passes. Any other name - the physical 'left' and
            // 'right' a placement can also cross under - leaves it to the drop direction just the same.
            preferredSide: string = '',
            // How the callout is lined up with the component across the side it is placed on ('center', 'end',
            // or a physical 'left', 'right', 'top' or 'bottom'), or '' for the start-edge alignment every
            // component without the choice gets.
            alignment: string = '',
            // Keeps the callout on the preferred side even when it does not fit there, instead of flipping
            // it to the opposite one. It has nothing to hold in place without a preferred side.
            noFlip: boolean = false,
            // The distance in pixels the callout keeps from the edges of the screen, taken off the room
            // every side is measured against; zero lets the callout go right up to them.
            collisionPadding: number = 0,
            // The distance in pixels the callout is slid along the axis it is aligned on, inwards from the
            // edge of the component the alignment lined it up with; zero keeps it on that edge, and a
            // centered callout has no edge for it to run from.
            alignmentOffset: number = 0,
            // The distance in pixels the arrow is kept away from the corners of the callout, so that it
            // never lands on a rounded one; zero takes the default the placement keeps on its own.
            arrowPadding: number = 0,
            // Keeps a scroll or a resize of the page from dismissing the callout without taking away what
            // noDismiss does as well: a click outside of it still closes it. It follows its component instead.
            noScrollDismiss: boolean = false,
            // Keeps Tab and Shift+Tab cycling inside the callout for as long as it is open, which is what a
            // callout that reports itself a modal dialog has to do (see Utils.setupFocusTrap). It is registered
            // with every open and taken back with every close, so a component that only floats its popup some
            // of the time is never left holding a trap it no longer needs.
            trapFocus: boolean = false,
            // Dismisses the callout once the focus has moved on from both its component and itself - see
            // setupFocusLeave.
            dismissOnFocusLeave: boolean = false,
            // The id of the trigger the callout is put into the tab order right after while it is open (see
            // Utils.setupTabOut), or '' for none. It is registered with the open and taken back with the close or
            // the dismissal, in the same calls, so a component that asks for it here spends no round trip of its
            // own on it and never holds it a moment longer than the callout is open.
            tabOutTriggerId: string = '',
            // The id of the root of the component, when it is not an ancestor of the callout - which it is not
            // for any component whose popup is rendered beside its root. What the consumer declared on it for the
            // popup too (the custom properties of Style and Styles.Root, ForceAnimation's bit-fam; see mirrorRoot)
            // is carried into the callout while it is relocated; '' carries nothing, which is what a callout
            // opened from inside another one passes, as it already inherits all of that through the one it was
            // opened from.
            rootId: string = '',
            // Whether the component's .NET keydown handlers on its root and on the callout act on Escape, and so
            // have to be told the Escapes a surface nested in either of them answers apart from their own (see
            // Utils.watchNestedEscape) - which also has the surfaces around them leave a press they answer alone.
            // It is watched from the open to the close, in the same calls, so it costs no round trip of its own.
            nestedEscape: boolean = false,
        ) {
            callout ??= document.getElementById(calloutId);
            if (callout == null) return false;

            const arrow = arrowId ? document.getElementById(arrowId) : null;

            // A close has no use for the component, so it is only looked up for an open: an anchor the page has
            // removed since the callout opened (a BitCallout's AnchorId) must not keep it on the screen, in its
            // chain and on the stack.
            if (!isCalloutOpen) {
                const windowWidth = window.innerWidth;
                const slidesOut = windowWidth < Utils.MAX_MOBILE_WIDTH && responsiveMode;
                if (slidesOut) {
                    callout.style.opacity = '0';
                    callout.style.transform = '';
                } else {
                    callout.style.display = 'none';
                }
                if (arrow) {
                    arrow.style.display = 'none';
                }
                if (slidesOut) {
                    // The panel slides and fades out from here, so it stays in the chain that hands it what its
                    // root and ancestors declare until that transition is over - and stays visible until then too.
                    Callouts.restoreAfterTransition(calloutId, callout);
                } else {
                    Callouts.restoreCalloutToOriginalParent(calloutId, callout);
                }
                // The component is closing this callout itself, so it is not told about it again; anything
                // that was opened from inside it goes with it, since its anchor is about to be hidden.
                Callouts.remove(calloutId, false);
                return false;
            }

            component ??= document.getElementById(componentId);
            if (component == null) return false;

            Callouts._clickDismissed.delete(calloutId);

            Callouts.settleAnchor(component);

            // WebKit brings the element a focus() lands on into view at its next rendering update rather than at once,
            // so a callout that a key opens right after that focus would be laid out against a component still out
            // of view - and hidden as detached from it, where nothing inside can take the focus. The scroll the
            // browser is about to make is made here first, the way the other engines have already made it; one it
            // still makes after it is followed rather than dismissing the callout (see focusScrollDue).
            const focusScrollPending = Callouts.isFocusOutOfView(componentId);
            if (focusScrollPending) {
                document.activeElement?.scrollIntoView({ block: 'center', inline: 'nearest' });
            }

            Callouts.makeOverlayTappable(overlayId ? document.getElementById(overlayId) : null);

            Callouts.moveCalloutToBody(calloutId, callout, overlayId, arrowId, rootId);

            Callouts.replaceCurrent({
                dotnetObj, componentId, calloutId, overlayId, arrowId, responsiveMode, scrollContainerId, noDismiss,
                noScrollDismiss: noDismiss || noScrollDismiss, trapFocus, tabOut: !!tabOutTriggerId, nestedEscape,
                openedMidScroll: performance.now() - Callouts._lastScroll < Callouts.SCROLL_PAUSE,
                focusScrollDue: focusScrollPending ? performance.now() + Callouts.FOCUS_SCROLL_WAIT : 0
            });

            if (nestedEscape) {
                Utils.watchNestedEscape(calloutId, rootId ? [rootId, calloutId] : [calloutId], dotnetObj);
            }

            if (trapFocus) {
                Utils.setupFocusTrap(calloutId);
            }

            if (tabOutTriggerId) {
                Utils.setupTabOut(calloutId, tabOutTriggerId, dotnetObj);
            }

            if (dismissOnFocusLeave) {
                Callouts.setupFocusLeave(calloutId, component, callout);
            } else {
                Callouts.disposeFocusLeave(calloutId);
            }

            // Remember the inputs used to position this callout so it can be repositioned later
            // when the visual viewport changes (e.g. the iOS keyboard shows/hides).
            Callouts._params.set(calloutId, {
                componentId, calloutId, overlayId, responsiveMode, dropDirection, isRtl,
                scrollContainerId, scrollOffset, headerId, footerId,
                setCalloutWidth, fixedCalloutWidth, maxWindowWidth, maxHeight, arrowId, gap, preferredSide, alignment, noFlip, collisionPadding,
                alignmentOffset, arrowPadding, rootId, component
            });

            // The callout follows a component that changes size or is moved by the layout around it while it is
            // open - a button whose label arrives with the data, a field that grows as it is typed in, a menu in a
            // header that wraps - which neither a scroll nor a resize of the page reports.
            Callouts.observeComponent(component);
            Callouts.followComponents();

            const result = Callouts.position(component, callout, responsiveMode, dropDirection, isRtl,
                scrollContainerId, scrollOffset, headerId, footerId,
                setCalloutWidth, fixedCalloutWidth, maxWindowWidth, true, maxHeight, arrowId, gap, preferredSide, alignment, noFlip, collisionPadding,
                alignmentOffset, arrowPadding, rootId);

            Callouts.recordAnchor(calloutId, component);

            return result;
        }

        // Positions an already-open (and reparented) callout relative to its component.
        //
        // The hard part is the on-screen keyboard. getBoundingClientRect() and position:fixed do
        // NOT share the same coordinate origin once the visible viewport is offset, and the
        // relationship differs per engine: iOS reports getBoundingClientRect() in visual-viewport
        // space while fixed is laid out in layout-viewport space (they differ by offsetTop), but
        // Android Chrome keeps both in the same space (no difference). Rather than special-case
        // engines, we MEASURE the relationship at runtime with a hidden fixed probe stretched to
        // the layout viewport: its getBoundingClientRect() gives the layout viewport's edges in
        // getBoundingClientRect space (`probe.top/left/bottom`). We then compute every target in
        // getBoundingClientRect space and convert to style values:
        //   - style.top  = targetTopInRectSpace - probe.top
        //   - style.bottom = probe.bottom - targetBottomInRectSpace
        // The visible (visual viewport) band in that same space is [visibleTop, visibleBottom].
        // `top` anchors the "below" placement; `bottom` anchors the "above" placement so the browser
        // keeps the callout glued to the component and grows it upward natively when the content
        // (e.g. an autocomplete list) changes - no reposition required.
        export function position(
            component: HTMLElement,
            callout: HTMLElement,
            responsiveMode: BitResponsiveMode,
            dropDirection: BitDropDirection,
            givenRtl: boolean | null,
            scrollContainerId: string,
            scrollOffset: number,
            headerId: string,
            footerId: string,
            setCalloutWidth: boolean,
            fixedCalloutWidth: boolean,
            maxWindowWidth: number,
            isEntering: boolean,
            maxHeight: number = 0,
            arrowId: string = '',
            gap: number = 0,
            preferredSide: string = '',
            alignment: string = '',
            noFlip: boolean = false,
            // The distance in pixels the callout keeps from the edges of the screen, taken off the room
            // every side is measured against; zero lets the callout go right up to them.
            collisionPadding: number = 0,
            // The distance in pixels the callout is slid along the axis it is aligned on, inwards from the
            // edge of the component the alignment lined it up with; zero keeps it on that edge.
            alignmentOffset: number = 0,
            // The distance in pixels the arrow is kept away from the corners of the callout; zero takes
            // the default below.
            arrowPadding: number = 0,
            // The id of the root of the component (see toggle), or '' when there is none to read apart from
            // the element the callout is placed against.
            rootId: string = '',
        ) {
            const windowWidth = window.innerWidth;

            // The direction the component is laid out in, when its Dir did not name one (see toggle). It is read
            // off its root, which is what that Dir is set on, rather than off the element the callout is placed
            // against: an anchor elsewhere on the page (a BitCallout's AnchorId) can read the other way.
            const directionSource = (rootId ? document.getElementById(rootId) : null) ?? component;
            const isRtl = givenRtl ?? Utils.isRtl(directionSource);

            // The consumer's own cap on the scrollable content, applied on top of the space the
            // viewport leaves so that it can only ever shorten the list, never push it off the screen.
            const cap = (height: number) => maxHeight > 0 ? Math.min(height, maxHeight) : height;

            // The distance the callout is pushed away from the component: the 1px the placement has
            // always left, plus whatever the consumer asked for on top of it.
            const offset = 1 + Math.max(0, gap);

            const arrow = arrowId ? document.getElementById(arrowId) : null;

            // Visible (visual) viewport size and how far it is offset within the layout viewport
            // (non-zero mainly when the on-screen keyboard is shown).
            const viewport = Utils.getViewport();
            const visualWidth = viewport.width;
            const visualHeight = viewport.height;
            const offsetTop = viewport.offsetTop;
            const offsetLeft = viewport.offsetLeft;

            // Measure the layout viewport's edges in getBoundingClientRect space (see method doc).
            const fixedRect = Callouts.measureFixedViewport();
            // Visible band, expressed in getBoundingClientRect space. The raw edges are what tells whether
            // the component is still on screen at all; the band the placement works in is inset by the
            // padding the consumer asked to keep clear of those edges, so the same distance decides which
            // side has the room for the callout and how far back onto the screen it is slid.
            const pad = Math.max(0, collisionPadding);
            const rawTop = fixedRect.top + offsetTop;
            const rawLeft = fixedRect.left + offsetLeft;
            const rawBottom = rawTop + visualHeight;
            const rawRight = rawLeft + visualWidth;
            // Halved rather than dropped for a padding wider than the screen leaves room for, so the band
            // never turns inside out.
            const padX = Math.min(pad, Math.max(0, (visualWidth - 1) / 2));
            const padY = Math.min(pad, Math.max(0, (visualHeight - 1) / 2));
            const visibleTop = rawTop + padY;
            const visibleLeft = rawLeft + padX;
            const visibleBottom = rawBottom - padY;
            const visibleRight = rawRight - padX;

            const scrollContainer = (scrollContainerId
                ? document.getElementById(scrollContainerId)
                : { style: {} as any, getBoundingClientRect: () => ({ y: 0 }) })!;

            const header = (headerId
                ? document.getElementById(headerId)
                : { getBoundingClientRect: () => ({ height: 0 }) })!;

            const footer = (footerId
                ? document.getElementById(footerId)
                : { getBoundingClientRect: () => ({ height: 0 }) })!;

            callout.style.display = 'block';

            // Measured without its caps an open callout is as tall as its content, with nothing left to scroll, so the
            // browser takes it back to its first row; where the user had scrolled it to is put back once it is capped
            // again. One that is only opening starts from wherever it is.
            const restoreScroll = Callouts.keepScroll(isEntering ? []
                : scrollContainerId ? [callout, scrollContainer as HTMLElement] : [callout]);

            //clear last style
            callout.style.top = '';
            callout.style.left = '';
            callout.style.right = '';
            callout.style.bottom = '';
            callout.style.width = '';
            callout.style.height = '';
            callout.style.maxHeight = '';
            callout.style.aspectRatio = '';
            scrollContainer.style.height = '';
            scrollContainer.style.maxHeight = '';

            // The widths are read off getBoundingClientRect rather than off offsetWidth, which rounds the layout width
            // to the nearest whole pixel: a callout whose widest item lands just above one (97.09px read as 97) would
            // be set that rounded width below and come out a fraction narrower than its content, cutting that item
            // off with an ellipsis - and a component of a fractional width would be handed a callout a fraction
            // narrower or wider than itself. The exact width is what gets written (style.width takes fractional
            // pixels) and what the placement below works with, so nothing is rounded anywhere. The transform a
            // callout opens with (see playEntryAnimation) is only ever a translation, which leaves the size of
            // the box alone.
            const componentRect = component.getBoundingClientRect();
            const componentWidth = componentRect.width;
            const componentHeight = component.offsetHeight;
            const { x: componentX, y: componentY } = componentRect;

            const calloutRect = callout.getBoundingClientRect();
            let calloutWidth = calloutRect.width;
            // The consumer's cap shortens the scrollable list (and only it), so the callout the placement
            // below decides for can be shorter than the one measured here: whatever the cap takes off that
            // list comes off this height too, or a list that fits under the component only because of the
            // cap would still be pushed above it.
            const calloutHeight = callout.offsetHeight - (maxHeight > 0 && scrollContainerId
                                                            ? Math.max(0, (scrollContainer as HTMLElement).offsetHeight - maxHeight)
                                                            : 0);
            const calloutLeft = calloutRect.x;

            // What scrolls the content once it is capped, and the room its scroll bar takes before it is.
            const scroller = scrollContainerId ? scrollContainer as HTMLElement : callout;
            const contentWidth = calloutWidth;
            const barAtRest = Callouts.scrollBarWidth(scroller);

            // Distances from the component to each edge of the visible band (getBoundingClientRect space),
            // less the room the requested gap takes out of each of them.
            const distanceToBottom = visibleBottom - (componentY + componentHeight) - (offset - 1);
            const distanceToTop = componentY - visibleTop - (offset - 1);
            const distanceToRight = visibleRight - (componentX + componentWidth) - (offset - 1);
            const distanceToLeft = componentX - visibleLeft - (offset - 1);

            const { height: headerHeight } = header.getBoundingClientRect();
            const { height: footerHeight } = footer.getBoundingClientRect();

            if (setCalloutWidth) {
                let width = Math.max(componentWidth, calloutWidth);
                if (responsiveMode == BitResponsiveMode.Panel &&
                    width < Utils.MIN_MOBILE_WIDTH &&
                    windowWidth < Utils.MAX_MOBILE_WIDTH) {
                    width = windowWidth > Utils.MIN_MOBILE_WIDTH
                        ? Utils.MIN_MOBILE_WIDTH
                        : windowWidth;
                }
                callout.style.width = width + 'px';
                calloutWidth = width;
            }
            if (fixedCalloutWidth) {
                let width = Math.min(componentWidth, calloutWidth);
                callout.style.width = width + 'px';
                calloutWidth = width;
            }

            // A negative offset asks the callout to MEASURE the space its scrollable content cannot use
            // instead of being told it in pixels: everything it renders around that content, less the header
            // and the footer that are measured separately just above. A consumer whose chrome is sized with
            // publicly overridable custom properties - BitDropdown's search box and select all row - has no
            // number it could pass, since the one it hard-coded would only be the default of a height the
            // author of a theme or of an instance is free to change.
            if (scrollOffset < 0) {
                scrollOffset = scrollContainerId
                    ? Math.max(0, callout.offsetHeight - (scrollContainer as HTMLElement).offsetHeight - headerHeight - footerHeight)
                    : 0;
            }

            if (windowWidth < Utils.MAX_MOBILE_WIDTH && responsiveMode) {
                // The safe area at the bottom of the screen - the room a phone's home indicator (or an app shell's bottom
                // bar) takes, which would cover what a panel shows there. Only a panel of a component that lays its
                // content out itself names it (responsive-panel-safe-area, functions.scss), in a length that is not
                // inherited, so any other callout reads none, whatever its consumer pads it with. While the on-screen
                // keyboard is up the bottom of the visible band is the top of the keyboard rather than the bottom edge
                // of the screen, and nothing of the safe area is left showing above it. The keyboard is told by the
                // focus, for the reason the placement below is - though not by a field that cannot be typed into, such as
                // the read-only input a picker is opened from, which still holds the focus while its panel is placed.
                const bottomSafeArea = () => {
                    const active = document.activeElement as HTMLInputElement | null;
                    const keyboardUp = Utils.hasOnScreenKeyboard() && Utils.isEditableElementFocused() && active?.readOnly !== true;
                    return keyboardUp ? 0 : (parseFloat(getComputedStyle(callout).getPropertyValue('--bit-callout-sa-bottom')) || 0);
                };

                // A side panel that scrolls its own content (a BitDropMenu or a BitCallout with no scroll container named)
                // is sized as a whole below, like one with no list at all: the gap a list inside a panel ends short of
                // the bottom of the screen by would end the panel itself short of it, with the page showing under it.
                if (responsiveMode == BitResponsiveMode.Panel && scrollContainer === callout) {
                    scrollContainerId = '';
                }

                callout.style.opacity = '1';
                callout.style.transform = 'translate(0,0)';
                // A panel with no list of its own for the cap below - one coming down from the top edge, whose container
                // scrolls whatever does not fit in it - is capped itself, so content that grows it down to the bottom of
                // the screen ends above the safe area there rather than under it.
                callout.style.maxHeight = (scrollContainerId ? visualHeight : Math.max(0, visualHeight - bottomSafeArea())) + 'px';
                // A panel is sized against the screen rather than placed against the component, so it is
                // never the detached one the placement below can hide - including when the screen only
                // just became narrow enough for the panel, with the callout already hidden as detached.
                // Inherited rather than left to the stylesheet, which hides a closed panel (see concealPanel): this
                // is what tells the open one apart from it. Inherited rather than visible, so an open panel still
                // hides with the part of the page it was opened from, as every other callout does.
                callout.style.visibility = 'inherit';

                restoreScroll();

                // A callout shown as a panel is sized against the screen rather than placed against the
                // component, so there is nothing left for an arrow to point at.
                if (arrow) {
                    arrow.style.display = 'none';
                }

                const capList = () => {
                    if (!scrollContainerId) return;

                    // The panel is still sliding in when this runs, and the slide carries the scroll container along
                    // with it - from below the screen for a bottom panel, where measured as it is it would be left no
                    // room at all and collapse the panel to nothing. Its top is read where the panel comes to rest
                    // instead: the slide taken back off its box, and for a panel growing upwards from the bottom edge
                    // no lower than its place in a panel as tall as the screen.
                    const box = scrollContainer.getBoundingClientRect().y;
                    const calloutStyle = getComputedStyle(callout);
                    const transform = calloutStyle.transform;
                    const slide = transform && transform !== 'none' ? new DOMMatrixReadOnly(transform).m42 : 0;
                    const top = Math.min(box - slide, rawTop + (box - callout.getBoundingClientRect().y));
                    // The list stops short of the bottom of the screen by the gap it has always kept, or by the safe area
                    // at the bottom of the screen where that is the larger, which would cover its last items. Read here
                    // rather than with the cap of the panel above: a panel that focuses its search box once it opens
                    // has only raised the keyboard by now.
                    const bottomGap = Math.max(10, bottomSafeArea());
                    scrollContainer.style.maxHeight = cap(Math.max(0, rawBottom - top - footerHeight - bottomGap)) + 'px';

                    // A list inside the panel only has its cap, and so something to scroll, from here on.
                    restoreScroll();
                };

                // A panel that is only opening is capped once the task opening it is over. One that is laid out again is
                // capped at once: left uncapped until a later task, its list would be painted at its full height and
                // scrolled to its top for a frame, and a callout opened from inside it would be placed against a component
                // that is about to move back.
                if (isEntering) {
                    setTimeout(capList);
                } else {
                    capList();
                }

                return true;
            }

            // Whether the visible band being short is the on-screen keyboard's doing rather than the page
            // having moved under the callout. The keyboard is raised by the focus, so the focus is what says
            // so. Nothing is measured for it, because the platforms disagree on which viewport the keyboard
            // shrinks: iOS leaves the layout viewport alone and shrinks the visual one, while Android Chrome
            // shrinks both - which leaves the difference between them, the only thing a measurement could
            // read, at zero on exactly the platform that needs this. The focus reads the same on both.
            // It is asked of the whole stack rather than of this callout alone: a callout opened from inside
            // another one is relocated to the body and is no longer a descendant of the outer one, which
            // would otherwise leave that outer callout hidden underneath the inner one whose own keyboard
            // shrank the band for both of them.
            const active = document.activeElement;
            // A touch-screen laptop is not asked: its short band is a window made shorter, and a callout
            // pinned to the bottom of it, away from its anchor, would be the wrong answer to that.
            const focusOwnsTheKeyboard = Utils.hasOnScreenKeyboard()
                                      && Utils.isEditableElementFocused()
                                      && active != null
                                      && (Callouts.calloutContains(active) || Callouts.componentContains(active));

            // A callout whose component has been scrolled out of the visible area has nothing left to
            // point at, and the clamping below would leave it stuck against an edge of the screen next to
            // whatever happens to be there. It is hidden rather than dismissed, so it comes back with its
            // component: a callout is normally dismissed by the page moving under it, and the ones that
            // asked not to be are the ones that reach this. One whose component the layout of the page pushed
            // off the screen, with no scroll, is not laid out for it and stays where it was (see followComponents).
            // Strictly outside on one of the axes: a zero-height component (which is what a callout with
            // no anchor of its own is positioned against) sitting exactly on an edge of the band is still
            // on screen, not past it.
            // Measured against the screen itself rather than against the padded band: a component that is
            // merely within the padding of an edge is still on screen, and hiding the callout it belongs
            // to would take it away while the user can still see what it points at.
            const aboveBand = (componentY + componentHeight) < rawTop;
            const belowBand = componentY > rawBottom;
            const besideBand = (componentX + componentWidth) < rawLeft || componentX > rawRight;

            // The component is under the keyboard that this stack's own focus raised. A keyboard only ever
            // takes room off the BOTTOM of the band, so a component below the band is the one case it can
            // account for - one that went off the top, or off either side, was put there by the page and is
            // hidden as it always was. The callout itself is still in the band, which is where the user is
            // looking, so it is laid out inside that band rather than taken away with its anchor.
            const underKeyboard = belowBand && besideBand === false && focusOwnsTheKeyboard;

            const detached = (aboveBand || belowBand || besideBand) && underKeyboard === false;

            // How the callout lines up with the component across the side it is placed on. 'start' - the
            // default every component that does not offer the choice gets - keeps the edge the component
            // starts at, which is its right edge in a right-to-left layout on the horizontal axis; the
            // vertical one reads top to bottom in both. A physical name only means something on its own
            // axis - 'left' and 'right' above or below the component, 'top' and 'bottom' beside it - and
            // falls back to the start off it, since which axis that is is only known once a side is picked.
            // The offset runs inwards from whichever edge the alignment picked, so the same value moves a
            // start-aligned callout and an end-aligned one towards each other, and a centered callout has
            // no edge for it to run from.
            const alignAcross = (componentStart: number, componentSize: number, calloutSize: number, horizontal: boolean) => {
                if (alignment === 'center') return componentStart + (componentSize - calloutSize) / 2;
                const mirrored = horizontal && isRtl;
                const physicalEnd = horizontal
                    ? (alignment === 'right' ? true : alignment === 'left' ? false : null)
                    : (alignment === 'bottom' ? true : alignment === 'top' ? false : null);
                const atEnd = physicalEnd ?? (alignment === 'end' ? !mirrored : mirrored);
                return atEnd
                    ? (componentStart + componentSize - calloutSize - alignmentOffset)
                    : (componentStart + alignmentOffset);
            };

            // How far the callout is slid to stay on the screen horizontally: the padding on either side, or
            // the 3px always left on the right where that is more. A callout the screen has the room for, but
            // not along with the padding, gives up as much of it as it takes to stay whole (see givenUpPadding).
            // Worked out on every call, since the callout can still be widened below by the scroll bar it gets.
            const bandAcross = () => {
                const givenUpX = Callouts.givenUpPadding(calloutWidth, visualWidth, padX);
                return { minLeft: visibleLeft - givenUpX, maxRight: visibleRight + givenUpX };
            };
            const keepAcross = (left: number) => {
                const { minLeft, maxRight } = bandAcross();
                const maxLeft = Math.min(maxRight, rawRight - 3) - calloutWidth;
                return Math.max(minLeft, left + calloutWidth > maxRight ? maxLeft : left);
            };

            // Whether a side of the component has the room for the callout: along with the padding, or - onScreen -
            // without the padding at the edge of the screen on that side, up to the 2px (3px on the right, none on
            // the left) the clamping keeps there. A callout only the padding is too much for gives it up at that
            // edge rather than being slid over the component to keep it.
            const fits = (side: BitCalloutPlacement, onScreen: boolean = false) => {
                if (side === 'below') return calloutHeight <= distanceToBottom + (onScreen ? padY - 3 : 0);
                if (side === 'above') return calloutHeight <= distanceToTop + (onScreen ? padY - 3 : 0);
                if (side === 'left') return calloutWidth <= distanceToLeft + (onScreen ? padX - 1 : 0);
                return calloutWidth <= distanceToRight + (onScreen ? padX - 4 : 0);
            };

            // The left edge of a callout placed beside the component.
            const placeBeside = (side: 'left' | 'right') => {
                const sideLeft = side === 'left' ? (componentX - calloutWidth - offset) : (componentX + componentWidth + offset);
                if (fits(side, true) === false) return keepAcross(sideLeft);
                const { minLeft, maxRight } = bandAcross();
                return side === 'left'
                    ? Math.max(rawLeft, Math.min(sideLeft, maxRight - calloutWidth))
                    : Math.min(rawRight - 3 - calloutWidth, Math.max(sideLeft, minLeft));
            };

            // The left edge of a callout placed below or above the component.
            const placeAlong = () => {
                const left = alignAcross(componentX, componentWidth, calloutWidth, true);
                return (maxWindowWidth && windowWidth < maxWindowWidth) ? Math.max(bandAcross().minLeft, left) : keepAcross(left);
            };

            // Horizontal placement is computed in getBoundingClientRect space then converted to a
            // style.left value via the measured offset.
            callout.style.left = (placeAlong() - fixedRect.left) + 'px';

            // Which side of the component the callout ended up on, so the entry animation can slide it
            // out of the component instead of always dropping it down from above, and so the arrow knows
            // which edge of the callout to sit on.
            let placement: BitCalloutPlacement = 'below';

            // The side the consumer asked for, when it has the room. It is a preference rather than a
            // demand: the opposite side is the first fallback, the way a flip works, and when neither of
            // the two fits the automatic placement below decides as it always has. Only the callout
            // component offers this, so for everything else `preferredSide` is empty and none of it runs.
            const placedOnPreferredSide = preferredSide
                ? Callouts.placeOnPreferredSide(preferredSide, isRtl, callout, scrollContainer, cap,
                    fixedRect, offset, componentY, componentHeight, calloutHeight, distanceToTop, distanceToBottom,
                    visibleTop, visibleBottom, scrollOffset, headerHeight, footerHeight,
                    alignAcross, fits, placeBeside, noFlip, underKeyboard)
                : null;

            if (placedOnPreferredSide) {
                placement = placedOnPreferredSide;
            } else if (underKeyboard) {
                // The component is under the keyboard, below the band, so there is no room on either side of
                // it to measure: the whole band is what the callout gets, and it keeps the bottom edge of it -
                // the edge the component fell out of - so it stays on the side the anchor was last seen on.
                // It is still anchored by its bottom edge rather than by its top one, so the browser goes on
                // growing it upwards on its own as its content changes, exactly as a callout placed above a
                // component does.
                placement = 'above';
                const available = Math.max(0, visibleBottom - visibleTop - 4);
                callout.style.bottom = (fixedRect.bottom - (visibleBottom - 2)) + 'px';
                scrollContainer.style.maxHeight = cap(Math.max(0, available - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
            } else if (dropDirection == BitDropDirection.TopAndBottom) {
                // A callout measuring nothing is one whose content has not arrived yet - a list still
                // being fetched - and "nothing fits below" is true however little room there is down
                // there, which would pin it to a side that cannot show it once it fills. With no height
                // to go on, the side with more room is the one to take.
                const fitsBelow = calloutHeight > 0 && calloutHeight <= distanceToBottom;

                if (fitsBelow || distanceToBottom >= distanceToTop) {
                    callout.style.top = (componentY + componentHeight + offset - fixedRect.top) + 'px';
                    scrollContainer.style.maxHeight = cap(Math.max(0, distanceToBottom - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
                } else {
                    placement = 'above';
                    callout.style.bottom = (fixedRect.bottom - (componentY - offset)) + 'px';
                    scrollContainer.style.maxHeight = cap(Math.max(0, distanceToTop - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
                }
            } else {
                const beside = isRtl ? 'left' : 'right';
                const sides: BitCalloutPlacement[] = ['below', 'above', beside];
                const side = sides.find(s => fits(s)) ?? sides.find(s => fits(s, true));

                if (side === 'below') {
                    callout.style.top = (componentY + componentHeight + offset - fixedRect.top) + 'px';
                    scrollContainer.style.maxHeight = cap(Math.max(0, distanceToBottom - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
                } else if (side === 'above') {
                    placement = 'above';
                    callout.style.bottom = (fixedRect.bottom - (componentY - offset)) + 'px';
                    scrollContainer.style.maxHeight = cap(Math.max(0, distanceToTop - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
                } else {
                    // With no side that has enough space, fall back to the opposite horizontal one, clamped so
                    // the callout never lands at a negative/off-viewport left offset.
                    placement = side ? beside : (isRtl ? 'right' : 'left');
                    callout.style.left = (placeBeside(placement) - fixedRect.left) + 'px';
                }

                // A callout placed beside the component is aligned with the top of it, the way a submenu
                // is, and only slides along the screen when it would otherwise hang off it. Pinning it to
                // the bottom of the viewport instead - which is what it used to do - left it floating far
                // away from the component it belongs to whenever the component sat near the top.
                if (placement === 'left' || placement === 'right') {
                    const available = Math.max(0, visibleBottom - visibleTop - 4);
                    const height = Math.min(calloutHeight, available);
                    let top = alignAcross(componentY, componentHeight, height, false);
                    if (top + height > visibleBottom - 2) top = visibleBottom - 2 - height;
                    if (top < visibleTop + 2) top = visibleTop + 2;
                    callout.style.top = (top - fixedRect.top) + 'px';
                    scrollContainer.style.maxHeight = cap(Math.max(0, available - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
                }
            }

            if (detached === false) {
                Callouts.keepInBand(callout, scrollContainer, placement, fixedRect, visibleTop, visibleBottom, padY);
            }

            // The width written above is that of the content before it was capped, so a scroll bar the cap brings would
            // take its room out of that content and cut its widest row off. The callout is widened by it instead - as far
            // as its own max-width lets it - and placed again across the screen at the width it ends up with.
            if (setCalloutWidth && !fixedCalloutWidth) {
                const bar = Callouts.scrollBarWidth(scroller) - barAtRest;
                if (bar > 0 && contentWidth + bar > calloutWidth) {
                    callout.style.width = (contentWidth + bar) + 'px';
                    calloutWidth = callout.getBoundingClientRect().width;
                    const left = placement === 'left' || placement === 'right' ? placeBeside(placement) : placeAlong();
                    callout.style.left = (left - fixedRect.left) + 'px';
                }
            }

            restoreScroll();

            // Decided along with the band above, because the placement has to know whether the component
            // fell out of it only because the keyboard shrank it.
            callout.style.visibility = detached ? 'hidden' : '';

            // Where the callout ended up, for the stylesheets to read back: the entry animation slides it
            // out of the side it was placed on, and a consumer can style it by placement and alignment the
            // way the arrow already is. They are (re)written on every layout pass, so a callout that flips
            // while it is open never keeps the side it started on.
            callout.setAttribute('data-bit-cal-pos', placement);
            callout.setAttribute('data-bit-cal-align', alignment || 'start');

            if (arrow) {
                // A callout laid out against the band rather than against its component has nothing left
                // on screen for an arrow to point at either, so the arrow goes with the anchor.
                arrow.style.visibility = (detached || underKeyboard) ? 'hidden' : '';

                Callouts.positionArrow(arrow, callout, placement, fixedRect,
                    componentX, componentY, componentWidth, componentHeight,
                    visibleTop, visibleLeft, visibleBottom, visibleRight, arrowPadding);
            }

            if (isEntering) {
                Callouts.playEntryAnimation(callout);
            }

            return (calloutWidth + calloutLeft) > document.body.offsetWidth;
        }

        // Reads how far each of the elements is scrolled, and returns what scrolls them back there. It can be called again
        // as more of the layout is settled: an element scrolled since the last call - by the user, or by the browser
        // bringing the focused field into view - is left where it is. The scroll is an instant one whatever the
        // scroll-behavior of the element, since it only takes back a jump nobody asked for.
        export function keepScroll(elements: HTMLElement[]) {
            const scrolled = elements
                .map(element => ({ element, top: element.scrollTop, last: null as number | null }))
                .filter(entry => entry.top > 0);

            return () => {
                for (const entry of scrolled) {
                    if (entry.last !== null && entry.element.scrollTop !== entry.last) continue;

                    if (entry.element.scrollTop !== entry.top) {
                        entry.element.scrollTo({ top: entry.top, behavior: 'instant' });
                    }
                    entry.last = entry.element.scrollTop;
                }
            };
        }

        // The width the vertical scroll bar of the element takes out of its content: none for one that does not scroll, and
        // for the overlay scroll bars of a phone or of macOS, which are drawn over the content.
        export function scrollBarWidth(element: HTMLElement) {
            const style = getComputedStyle(element);
            const borders = (parseFloat(style.borderLeftWidth) || 0) + (parseFloat(style.borderRightWidth) || 0);
            return Math.max(0, Math.round(element.offsetWidth - element.clientWidth - borders));
        }

        // How much of the padding a callout gives up on each of the two sides it is kept away from: nothing while
        // it fits between them, and otherwise what it takes to have the whole of it on the screen - a calendar as
        // wide as a small phone, a clock dial as tall as one on its side - rather than pushed off the far edge by
        // the room kept clear at the near one. One the screen has no room for at all gives up the whole of it, so
        // that as much of it as possible shows.
        export function givenUpPadding(calloutSize: number, screenSize: number, pad: number) {
            return Math.min(pad, Math.max(0, pad - (screenSize - calloutSize) / 2));
        }

        // The last word on where the callout ends up vertically: whatever the placement decided, the callout is
        // kept inside the visible band. The room the placement hands the scrollable content is worked out from
        // what it can measure ahead of time - the header, the footer and the scroll offset the component names -
        // and a content that puts more than that around its scrollable part (a padding of its own, a part nobody
        // named) still runs past the edge by the difference; a callout with nothing to scroll and no side with
        // the room for it (a clock dial between a field and the edges of a short screen) runs past it whole.
        // So the callout is measured where it has been put, and brought back into the band by what costs the least
        // first: it is slid away from its component (a menu opened at a point right at the edge of the screen), then
        // what still hangs off the band is taken off the scrollable content, then the padding is given up where that
        // is all it takes, and only then - for whatever none of it can take back - the callout is slid over its
        // component, the way a side the consumer forced it onto already is. One taller than the whole band keeps its
        // top edge on the screen, where it starts.
        // It is measured off the placement just written rather than off the box the callout reports, which
        // carries the offset of the entry animation (see positionArrow); the height is the layout height, which
        // no transform touches.
        export function keepInBand(
            callout: HTMLElement,
            scrollContainer: { style: any },
            placement: BitCalloutPlacement,
            fixedRect: { top: number, left: number, bottom: number },
            visibleTop: number,
            visibleBottom: number,
            // What the band is inset from the edges of the screen by.
            padY: number,
        ) {
            // The same 2px the clamping everywhere else keeps from the edges of the band.
            let minTop = visibleTop + 2;
            let maxBottom = visibleBottom - 2;

            // A callout placed below or beside the component is anchored by its top edge, one placed above it by
            // its bottom edge, which is the one the browser then grows it upwards from.
            const anchoredByTop = callout.style.top !== '';
            if (anchoredByTop === false && callout.style.bottom === '') return;

            let height = callout.offsetHeight;
            let top = anchoredByTop
                ? fixedRect.top + parseFloat(callout.style.top)
                : fixedRect.bottom - parseFloat(callout.style.bottom) - height;
            if (top >= minTop && top + height <= maxBottom) return;

            // Away from the component: down from one it is below, up from one it is above, and either way beside it.
            if (placement !== 'below') top = Math.min(top, maxBottom - height);
            if (placement !== 'above') top = Math.max(top, minTop);

            const overflow = Math.max(0, minTop - top) + Math.max(0, top + height - maxBottom);
            if (overflow > 0 && scrollContainer instanceof HTMLElement && scrollContainer.offsetHeight > 0) {
                scrollContainer.style.maxHeight = Math.max(0, scrollContainer.offsetHeight - overflow) + 'px';
                const shortened = height - callout.offsetHeight;
                height -= shortened;
                // The edge facing the component is the one that stays where it is.
                if (placement === 'above') top += shortened;
            }

            // At both edges for a callout too tall for the band, and otherwise at the one it was placed towards, as
            // long as that is enough to keep it off its component. The 2px go with the padding for a callout only they
            // are too much for; one taller than the screen keeps them, since giving them up would not make it fit.
            const screenHeight = maxBottom - minTop + 2 * (padY + 2);
            const givenUp = height > screenHeight ? padY : Callouts.givenUpPadding(height, screenHeight, padY + 2);
            minTop -= givenUp;
            maxBottom += givenUp;
            if (givenUp === 0) {
                if (placement === 'below' && top + height <= maxBottom + padY) maxBottom = Math.max(maxBottom, top + height);
                if (placement === 'above' && top >= minTop - padY) minTop = Math.min(minTop, top);
            }

            if (top + height > maxBottom) top = maxBottom - height;
            if (top < minTop) top = minTop;

            if (anchoredByTop) {
                callout.style.top = (top - fixedRect.top) + 'px';
            } else {
                callout.style.bottom = (fixedRect.bottom - (top + height)) + 'px';
            }
        }

        // Places the callout on the side of the component the consumer asked for, or on the opposite one
        // when that side has no room for it, and reports which of the two it used. Returns null when
        // neither fits, which leaves the placement to the automatic one that weighs every allowed side.
        // Nothing is written to the callout until a side is settled on, so a null return leaves it exactly
        // as the automatic placement finds it.
        export function placeOnPreferredSide(
            preferredSide: string,
            isRtl: boolean,
            callout: HTMLElement,
            scrollContainer: { style: any },
            cap: (height: number) => number,
            fixedRect: { top: number, left: number, bottom: number },
            offset: number,
            componentY: number,
            componentHeight: number,
            calloutHeight: number,
            distanceToTop: number,
            distanceToBottom: number,
            visibleTop: number,
            visibleBottom: number,
            scrollOffset: number,
            headerHeight: number,
            footerHeight: number,
            alignAcross: (componentStart: number, componentSize: number, calloutSize: number, horizontal: boolean) => number,
            // Whether a side has the room for the callout, along with the padding or only without it (see position).
            fits: (side: BitCalloutPlacement, onScreen?: boolean) => boolean,
            // The left edge of the callout on a side beside the component, slid back to where it stays on the screen.
            placeBeside: (side: 'left' | 'right') => number,
            noFlip: boolean,
            // The component is not in the visible band at all - it is under the on-screen keyboard - so
            // neither side of it has any room to be measured against: the callout is laid out against the
            // whole band and clamped into it, which is exactly what a side the consumer forced it onto does.
            underKeyboard: boolean,
        ): BitCalloutPlacement | null {
            // The logical sides are resolved against the direction the callout is laid out in; the
            // physical ones the placement works in are what comes out, and what the physical pair already
            // names in both directions.
            const side: BitCalloutPlacement | '' =
                  preferredSide === 'start' ? (isRtl ? 'right' : 'left')
                : preferredSide === 'end' ? (isRtl ? 'left' : 'right')
                : preferredSide === 'left' ? 'left'
                : preferredSide === 'right' ? 'right'
                : preferredSide === 'top' ? 'above'
                : preferredSide === 'bottom' ? 'below'
                : '';
            if (!side) return null;

            const opposite: Record<BitCalloutPlacement, BitCalloutPlacement> = {
                above: 'below', below: 'above', left: 'right', right: 'left'
            };

            // A side the consumer holds the callout to is used whether or not it fits: the clamping below
            // keeps the callout on the screen, so a forced side ends up overlapping the component rather
            // than running off the edge of the page.
            const placement = noFlip ? side
                            : fits(side) ? side
                            : fits(opposite[side]) ? opposite[side]
                            : fits(side, true) ? side
                            : fits(opposite[side], true) ? opposite[side]
                            : null;
            if (placement == null) return null;

            // A side that was held onto without the room for it. The callout is still kept on the screen
            // there, so it ends up overlapping the component rather than running off the edge of the page,
            // and it is measured against the whole visible band rather than against the sliver the side it
            // was forced onto leaves - which would otherwise collapse it to nothing.
            const forced = underKeyboard || !(fits(placement) || fits(placement, true));
            const availableAcross = Math.max(0, visibleBottom - visibleTop - 4);

            if (placement === 'below') {
                if (forced) {
                    const height = Math.min(calloutHeight, availableAcross);
                    let top = componentY + componentHeight + offset;
                    if (top + height > visibleBottom - 2) top = visibleBottom - 2 - height;
                    if (top < visibleTop + 2) top = visibleTop + 2;
                    callout.style.top = (top - fixedRect.top) + 'px';
                } else {
                    callout.style.top = (componentY + componentHeight + offset - fixedRect.top) + 'px';
                }
                const room = forced ? availableAcross : distanceToBottom;
                scrollContainer.style.maxHeight = cap(Math.max(0, room - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
            } else if (placement === 'above') {
                // A callout above the component is anchored by its bottom edge, so that the browser grows
                // it upwards on its own as its content changes; the clamping works on that edge too.
                if (forced) {
                    const height = Math.min(calloutHeight, availableAcross);
                    let bottomEdge = componentY - offset;
                    if (bottomEdge - height < visibleTop + 2) bottomEdge = visibleTop + 2 + height;
                    if (bottomEdge > visibleBottom - 2) bottomEdge = visibleBottom - 2;
                    callout.style.bottom = (fixedRect.bottom - bottomEdge) + 'px';
                } else {
                    callout.style.bottom = (fixedRect.bottom - (componentY - offset)) + 'px';
                }
                const room = forced ? availableAcross : distanceToTop;
                scrollContainer.style.maxHeight = cap(Math.max(0, room - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
            } else {
                // The horizontal placement above aligned the callout with the component; a callout beside
                // it is placed against the edge it sits next to instead, and aligned with the top of the
                // component the way a submenu is, sliding along the screen only when it would hang off it.
                callout.style.left = (placeBeside(placement) - fixedRect.left) + 'px';

                const height = Math.min(calloutHeight, availableAcross);
                let top = alignAcross(componentY, componentHeight, height, false);
                if (top + height > visibleBottom - 2) top = visibleBottom - 2 - height;
                if (top < visibleTop + 2) top = visibleTop + 2;
                callout.style.top = (top - fixedRect.top) + 'px';
                scrollContainer.style.maxHeight = cap(Math.max(0, availableAcross - scrollOffset - headerHeight - footerHeight - 10)) + 'px';
            }

            return placement;
        }

        // Places the arrow (beak) on the edge of the callout that faces the component, centred on the
        // component and kept away from the rounded corners of the callout. The arrow is a fixed-position
        // sibling of the callout rather than a child of it, so that a callout which scrolls its own
        // content never clips the half of the arrow that sticks out of it. The stylesheet draws it as a
        // square rotated onto its corner and centred on the point set here, which puts one half inside
        // the callout - where the callout, painted after it, covers it - and leaves the other half
        // showing as the beak.
        export function positionArrow(
            arrow: HTMLElement,
            callout: HTMLElement,
            placement: BitCalloutPlacement,
            fixedRect: { top: number, left: number, bottom: number },
            componentX: number,
            componentY: number,
            componentWidth: number,
            componentHeight: number,
            visibleTop: number,
            visibleLeft: number,
            visibleBottom: number,
            visibleRight: number,
            // The distance the arrow is kept away from the corners of the callout; zero takes the default.
            arrowPadding: number = 0,
        ) {
            arrow.style.display = 'block';
            arrow.setAttribute('data-bit-cal-pos', placement);

            // Where the callout comes to rest, which is what the arrow is placed against rather than the
            // inputs the placement was computed from (which do not account for clamping). It is taken from
            // the placement just written rather than from the box the callout reports, because until the
            // render that opens it lands the callout is still held at the offset its entry animation
            // slides in from - and that offset cannot simply be taken off for the measurement either:
            // assigning the transform inline starts a transition of its own, and a running transition
            // outranks an inline style, so the box would come back carrying the offset all the same.
            // Leaving the arrow on the offset box is what pushes the beak clear of the edge it is meant to
            // be half buried in, showing the corners of the square it is cut out of instead of a beak.
            // Only the edges have to come from the placement: an entry offset is a translation, which
            // leaves the size of the box alone. `top` anchors a callout placed below the component and
            // `bottom` one placed above it, so whichever of the two was written is the one to measure from.
            const box = callout.getBoundingClientRect();
            const styleTop = parseFloat(callout.style.top);
            const styleBottom = parseFloat(callout.style.bottom);
            const left = fixedRect.left + (parseFloat(callout.style.left) || 0);
            const top = Number.isNaN(styleTop)
                ? (Number.isNaN(styleBottom) ? box.top : fixedRect.bottom - styleBottom - box.height)
                : fixedRect.top + styleTop;
            const rect = { top, left, bottom: top + box.height, right: left + box.width };
            // Half of the arrow always has to clear the rounded corner it is kept away from, so an arrow
            // sized past the default inset widens it to its own size rather than being cut by the radius.
            const inset = Math.max(arrowPadding > 0 ? arrowPadding : Callouts.ARROW_CORNER_INSET, arrow.offsetWidth);

            const clamp = (value: number, min: number, max: number) => max < min ? (min + max) / 2 : Math.min(Math.max(value, min), max);

            if (placement === 'below' || placement === 'above') {
                const centerX = clamp(componentX + componentWidth / 2,
                                      Math.max(rect.left + inset, visibleLeft),
                                      Math.min(rect.right - inset, visibleRight));
                const edgeY = placement === 'below' ? rect.top : rect.bottom;
                arrow.style.left = (centerX - fixedRect.left) + 'px';
                arrow.style.top = (edgeY - fixedRect.top) + 'px';
            } else {
                const centerY = clamp(componentY + componentHeight / 2,
                                      Math.max(rect.top + inset, visibleTop),
                                      Math.min(rect.bottom - inset, visibleBottom));
                const edgeX = placement === 'right' ? rect.left : rect.right;
                arrow.style.left = (edgeX - fixedRect.left) + 'px';
                arrow.style.top = (centerY - fixedRect.top) + 'px';
            }
        }

        // Which side the callout lands on is only known after the measuring above, and by then the
        // browser has already resolved the callout to its open state. So the entry is (re)started
        // from here: the from-state class is applied with transitions suppressed, forced into effect
        // with a reflow, and then dropped, which transitions the callout to its open state - sliding
        // down out of the component when it sits below it, and up when it sits above it. The placement it
        // reads is already on the callout as `data-bit-cal-pos`, written by the layout pass above.
        // Components opt in by styling `.bit--entry`; for the ones that don't this is a no-op.
        export function playEntryAnimation(callout: HTMLElement) {
            callout.classList.add('bit--entry');
            void callout.offsetHeight;
            callout.classList.remove('bit--entry');
        }

        // Measures the layout viewport's edges in getBoundingClientRect() space by stretching a
        // hidden position:fixed probe across it. Lets positioning convert between getBoundingClientRect
        // coordinates and style.top/left/bottom values regardless of how the engine relates fixed
        // positioning to getBoundingClientRect when the visible viewport is offset (iOS keyboard).
        export function measureFixedViewport(): { top: number, left: number, bottom: number } {
            try {
                const probe = document.createElement('div');
                probe.style.cssText = 'position:fixed;top:0;left:0;right:0;bottom:0;margin:0;border:0;padding:0;visibility:hidden;pointer-events:none;';
                document.body.appendChild(probe);
                const rect = probe.getBoundingClientRect();
                document.body.removeChild(probe);
                return { top: rect.top, left: rect.left, bottom: rect.bottom };
            } catch (e) {
                console.error('BitBlazorUI.Callouts.measureFixedViewport:', e);
                return { top: 0, left: 0, bottom: window.innerHeight };
            }
        }

        // Re-runs positioning for every open callout. Used when the visual viewport changes (iOS keyboard
        // show/hide, pinch-zoom) so a callout doesn't stay anchored to the previous viewport geometry.
        // The outermost one goes first, since a callout opened from inside another is measured against a
        // component that has just been moved with it.
        export function reposition() {
            for (const entry of Callouts._stack.slice()) {
                const params = Callouts._params.get(entry.calloutId);
                if (params == null) continue;

                Callouts.repositionOne(params);
            }
        }

        // Lays one open callout out again against its component, wherever that is now.
        export function repositionOne(params: BitCalloutParams) {
            const component = Callouts.componentOf(params);
            const callout = document.getElementById(params.calloutId);
            if (component == null || callout == null) return;

            params.resized = false;

            Callouts.settleAnchor(component);

            // Not an entry: replaying the open animation on every viewport change would be a flicker.
            Callouts.position(component, callout, params.responsiveMode, params.dropDirection, params.isRtl,
                params.scrollContainerId, params.scrollOffset, params.headerId, params.footerId,
                params.setCalloutWidth, params.fixedCalloutWidth, params.maxWindowWidth, false, params.maxHeight,
                params.arrowId, params.gap, params.preferredSide, params.alignment, params.noFlip, params.collisionPadding,
                params.alignmentOffset, params.arrowPadding, params.rootId);

            Callouts.recordAnchor(params.calloutId, component);
        }

        // The element an open callout is placed against: the one it was opened with, which a BitCallout's AnchorEl hands over
        // itself and no id names (componentId is then the callout's own root), or the one with that id once a render
        // has replaced it.
        export function componentOf(params: BitCalloutParams): HTMLElement | null {
            return params.component?.isConnected ? params.component : document.getElementById(params.componentId);
        }

        // Has whatever holds the component where the user moved it (Draggables) put it back there before it is measured. A
        // render that sets its style attribute again takes that position away until the end of the task, and on WebAssembly
        // a callout is opened from the very task that rendered. It is an event rather than a call, so that neither script
        // brings the other into a trimmed bundle, and it bubbles, since what was moved may be around the component.
        export function settleAnchor(component: HTMLElement) {
            component.dispatchEvent(new Event('bit-settle', { bubbles: true }));
        }

        // Lays an open callout out again with the placement its component asks for now, which is otherwise only
        // handed over when it is toggled: a parameter that changes while the callout is open would leave it where the
        // old value put it. It does nothing to a callout that is not open, whose next open brings its own.
        export function updatePlacement(
            calloutId: string,
            dropDirection: BitDropDirection,
            isRtl: boolean | null,
            maxWindowWidth: number,
            gap: number,
            preferredSide: string,
            alignment: string,
            noFlip: boolean,
            collisionPadding: number,
            alignmentOffset: number,
            arrowPadding: number,
        ) {
            const params = Callouts._params.get(calloutId);
            if (params == null) return;

            Object.assign(params, {
                dropDirection, isRtl, maxWindowWidth, gap, preferredSide, alignment, noFlip, collisionPadding, alignmentOffset, arrowPadding
            });

            Callouts.reposition();
        }

        // Where the component of a callout was on the screen when the callout was last placed against it, which
        // is what anchorsStayed tells a scroll that moved it from one that did not by. The center is what is kept,
        // since a component easing back from a press (a button scaled down while it is held) is still where it was.
        export function recordAnchor(calloutId: string, component: HTMLElement) {
            const params = Callouts._params.get(calloutId);
            if (params == null) return;

            const rect = component.getBoundingClientRect();
            params.anchorX = rect.left + rect.width / 2;
            params.anchorY = rect.top + rect.height / 2;
        }

        // Whether a scroll of the given target left every callout it would dismiss still pointing at its component.
        // A scroll of a container a component sits in does not always move the component: one in a sticky header
        // of a scrolled container, or in a fixed bar, stays where it is - and a focus() bringing it into view still
        // scrolls that container, which a click on it is enough to cause. A callout whose component has not moved
        // is as much in place as it was before the scroll, so the scroll is no reason to dismiss it. The scroll of
        // anything that is not around the components is not answered here and dismisses them as it always has.
        export function anchorsStayed(target: EventTarget | null): boolean {
            if (target instanceof Node === false) return false;

            let stayed = false;
            // Innermost first, down to the callout that is not dismissed by a scroll anyway, which is how far the
            // dismissal this stands in the way of reaches (see replaceCurrent).
            for (let i = Callouts._stack.length - 1; i >= 0 && Callouts._stack[i].noScrollDismiss !== true; i--) {
                const params = Callouts._params.get(Callouts._stack[i].calloutId);
                const component = params ? Callouts.componentOf(params) : null;
                if (params?.anchorX == null || params.anchorY == null || component == null) return false;
                if (target.contains(component) === false) return false;

                // A scroll made in an animation frame is reported in the next one, after its callout has followed it.
                if (params.followed || Callouts.anchorMoved(params, component)) return false;

                stayed = true;
            }

            return stayed;
        }

        // Whether the component is somewhere else on the screen than where its callout was last placed against it. The
        // answer is no for a callout that has not been placed yet.
        export function anchorMoved(params: BitCalloutParams, component: HTMLElement): boolean {
            if (params.anchorX == null || params.anchorY == null) return false;

            const rect = component.getBoundingClientRect();
            return Math.abs(rect.left + rect.width / 2 - params.anchorX) > 1
                || Math.abs(rect.top + rect.height / 2 - params.anchorY) > 1;
        }

        // Takes the components for where they are now, for a scroll that moved them and is to leave their callouts in place.
        export function recordAnchors() {
            for (const entry of Callouts._stack) {
                const params = Callouts._params.get(entry.calloutId);
                const component = params ? Callouts.componentOf(params) : null;
                if (component) {
                    Callouts.recordAnchor(entry.calloutId, component);
                }
            }
        }

        // Re-applies the space the scrollable content of an open callout cannot use. The parts that sit
        // above that content can come and go while the callout stays open (a dropdown's select all row
        // disappears as soon as a search matches nothing), and the callout is otherwise only laid out
        // when it is toggled, which would leave the list measured against a header that is no longer there.
        export function updateScrollOffset(calloutId: string, scrollOffset: number) {
            const params = Callouts._params.get(calloutId);
            if (params == null) return;
            // A negative offset is not a value to compare but a request to measure again (see position), and
            // the caller only asks when what it renders around the scrollable content has actually changed.
            if (scrollOffset >= 0 && params.scrollOffset === scrollOffset) return;

            params.scrollOffset = scrollOffset;

            Callouts.reposition();
        }

        export function reset() {
            Callouts._stack = [];
            Callouts._params.clear();
            Callouts._resizeObserver?.disconnect();
        }

        // A callout is placed against a component that can change size while it stays open - a button whose
        // label arrives with the data, a field that grows as it is typed in, a toolbar that wraps onto a
        // second row - and neither a scroll nor a resize of the page reports that. The observer watches the
        // components of the open callouts for it; it is shared by all of them and leaves the layout to the next
        // frame (see followComponents), since a resize arrives as a burst.
        // Only the components are observed, never what is around them: a resize that a page's own observer makes further up
        // than the element it watches cannot be delivered in the same frame, and the browser raises an error for it.
        export let _resizeObserver: ResizeObserver | null = null;
        export const _observedSizes: WeakMap<Element, { width: number, height: number }> = new WeakMap();

        export function observeComponent(component: HTMLElement) {
            if (typeof ResizeObserver === 'undefined') return;

            Callouts._resizeObserver ??= new ResizeObserver(entries => {
                // A ResizeObserver reports the size of an element as soon as it is observed, and that first
                // report is the size the callout has just been placed against. Following it would lay the
                // callout out again a frame into its entry animation, where the arrow is measured against a
                // box the animation has moved - and left where that put it. Only a size that has actually
                // changed since the callout was placed is one worth following.
                for (const entry of entries) {
                    const target = entry.target as HTMLElement;
                    const size = { width: target.offsetWidth, height: target.offsetHeight };
                    const last = Callouts._observedSizes.get(target);

                    Callouts._observedSizes.set(target, size);

                    if (last != null && last.width === size.width && last.height === size.height) continue;

                    for (const params of Callouts._params.values()) {
                        if (Callouts.componentOf(params) === target) {
                            params.resized = true;
                        }
                    }
                }
            });

            // Recorded before the observation, so the report it opens with is the size already accounted
            // for. Observing the same element again is a no-op, so a callout that is laid out repeatedly
            // while it stays open never stacks up registrations of its own component.
            Callouts._observedSizes.set(component, { width: component.offsetWidth, height: component.offsetHeight });

            Callouts._resizeObserver.observe(component);
        }

        export function unobserveComponent(component: HTMLElement | null) {
            if (Callouts._resizeObserver == null) return;

            // Nothing is open any more, so there is nothing left to watch, whether or not the component is still there.
            if (Callouts._params.size === 0) {
                Callouts._resizeObserver.disconnect();
                return;
            }

            if (component == null) return;

            // Only when no other open callout is still placed against it: two callouts can share an
            // anchor, and the one that closes first must not take the tracking away from the other.
            for (const params of Callouts._params.values()) {
                if (Callouts.componentOf(params) === component) return;
            }

            Callouts._resizeObserver.unobserve(component);
        }

        export let _followFrame: number | null = null;
        // Whether every open callout is to be laid out again at the next frame, whatever its component did: a scroll that is
        // followed rather than dismissing them asks for it.
        export let _repositionDue = false;

        // Keeps the open callouts with their components, from the first one that opens to the last one that closes. A
        // component is moved without changing size by what is around it - a button that shows up beside it and wraps the
        // header the two are in, a banner above it - and nothing reports a move, so each frame looks where it is.
        // It costs a frame one measurement per open callout, and a layout only where the component has moved or was resized.
        export function followComponents() {
            if (Callouts._followFrame != null) return;

            const follow = () => {
                Callouts._followFrame = null;

                const all = Callouts._repositionDue;
                Callouts._repositionDue = false;

                if (Callouts._stack.length === 0) return;

                // Asked for ahead of the work, so a layout that fails does not end it.
                Callouts._followFrame = requestAnimationFrame(follow);

                if (all) {
                    Callouts.reposition();
                    return;
                }

                // Outermost first, as in reposition: a callout opened from inside another is moved along with it.
                for (const entry of Callouts._stack.slice()) {
                    const params = Callouts._params.get(entry.calloutId);
                    if (params != null) {
                        Callouts.follow(params);
                    }
                }
            };

            Callouts._followFrame = requestAnimationFrame(follow);
        }

        // Lays an open callout out again if its component was resized or is no longer where the callout was placed against it.
        export function follow(params: BitCalloutParams) {
            const component = Callouts.componentOf(params);
            if (component == null) return;

            // A panel is sized against the screen, so where its component is says nothing about it.
            const isPanel = !!params.responsiveMode && window.innerWidth < Utils.MAX_MOBILE_WIDTH;

            params.followed = !isPanel && Callouts.anchorMoved(params, component);

            if (!params.followed && !params.resized) return;

            // A component the page pushed off the screen, or hid, leaves its callout where it is: the user did not scroll away
            // from it, and laying it out would hide it (see position) along with the focus inside it. It is laid out
            // again once the component is back.
            if (!Callouts.isOnScreen(component)) {
                params.resized = false;
                Callouts.recordAnchor(params.calloutId, component);
                return;
            }

            Callouts.repositionOne(params);
        }

        // Whether any of the component is in the part of the page the screen shows, by the same measure position hides the
        // callout of one that is not.
        export function isOnScreen(component: HTMLElement): boolean {
            if (component.getClientRects().length === 0) return false;

            const rect = component.getBoundingClientRect();
            const viewport = Utils.getViewport();
            const fixedRect = Callouts.measureFixedViewport();
            const top = fixedRect.top + viewport.offsetTop;
            const left = fixedRect.left + viewport.offsetLeft;

            return rect.bottom >= top && rect.top <= top + viewport.height
                && rect.right >= left && rect.left <= left + viewport.width;
        }

        // Dismisses the open callouts that render no overlay of their own, when the user interacts with the
        // page somewhere outside of them. Every other callout is dismissed by the click landing on the
        // overlay that covers the page for it; one that was asked to leave the page its own clicks has
        // nothing between it and the page to hear them, so the page tells it instead.
        export function dismissOnOutsideInteraction(target: Node | null, openAtTheTime?: ReadonlySet<string>) {
            // Innermost first, since a callout without an overlay can still have been opened from inside
            // one that has one, and only down to the first callout that speaks for itself: an overlay of
            // its own takes the interaction before the page ever sees it, and a callout that asked not to
            // be dismissed from outside covers everything it is nested in as well. An interaction judged
            // after the fact (a right-click, see below) is about the callouts open when it happened, so it
            // stops at one opened since - by whatever came after it - and leaves it, and what it is nested
            // in, alone.
            while (Callouts._stack.length > 0) {
                const top = Callouts.current;

                if (openAtTheTime && openAtTheTime.has(top.calloutId) === false) return;

                if (top.overlayId || top.noDismiss) return;

                if (Callouts.entryContains(top, target)) return;

                Callouts.closeTop();
            }
        }

        // Dismisses the callouts a click on the overlay of the innermost one lands outside of, along with that
        // one. The overlay of a callout opened from inside another covers the whole page, the outer callout
        // included, so the click that dismisses it reaches neither the page nor the outer callout: left to the
        // overlay alone, a click outside every open callout would only ever take the innermost one away, and a
        // stack of them would have to be clicked away one level at a time. A click over the callout right
        // under the innermost one is the user going back to it, which keeps it open, and so does one over any
        // callout further down for that one and everything under it. A callout that is not dismissed from
        // outside (noDismiss) keeps itself and everything it is nested in open, as it does for the page.
        // Reports whether it took the click, in which case the overlay's own handler must not see it: the
        // innermost callout has already been dismissed here, along with the rest.
        export function dismissOnOverlayClick(target: EventTarget | null, x: number, y: number): boolean {
            if (Callouts._stack.length < 2) return false;

            const top = Callouts.current;
            if (!top.overlayId || top.noDismiss) return false;
            if (!(target instanceof Element) || target.id !== top.overlayId) return false;

            let keep = Callouts._stack.length - 2;
            while (keep >= 0) {
                const entry = Callouts._stack[keep];
                if (entry.noDismiss) break;

                const rect = document.getElementById(entry.calloutId)?.getBoundingClientRect();
                if (rect && x >= rect.left && x <= rect.right && y >= rect.top && y <= rect.bottom) break;

                keep--;
            }

            // Only the innermost one goes, which its overlay does on its own.
            if (keep === Callouts._stack.length - 2) return false;

            Callouts._clickDismissed = new Set(Callouts._stack.slice(keep + 1).map(entry => entry.calloutId));

            while (Callouts._stack.length > keep + 1) {
                Callouts.closeTop();
            }

            return true;
        }

        // The callouts the last of these clicks dismissed, until their component asks or they open again.
        export let _clickDismissed = new Set<string>();

        // Whether the callout was dismissed by a click outside it rather than by a scroll, a resize or another callout,
        // which its CloseCallout callback does not say: a component that keeps what the user typed when they leave it (a
        // Dynamic BitDropdown) asks here. The answer is given once.
        export function takeClickDismissal(calloutId: string): boolean {
            return Callouts._clickDismissed.delete(calloutId);
        }

        export const _focusLeaves = new Map<string, AbortController>();

        // Dismisses an open callout once the focus has moved on from both the component it was opened from and
        // the callout itself - or anything opened from inside it - to somewhere else on the page. The callout is
        // relocated to the end of the body while it is open, so the tab order of the page does not run through
        // it: a Tab or a Shift+Tab on a field that keeps the focus while its popup is open goes straight on to
        // the controls around the field, and would leave the popup open behind an overlay that swallows every
        // click which could still dismiss it. Focus that leaves the callout itself for the page - a script
        // moving it, a click on something the overlay does not cover - leaves it behind the same way.
        // It is decided by where the focus lands rather than by the key that moved it, which is what keeps three
        // things out of it: a Tab onto another part of the component (the clear button of a field) is not the
        // focus leaving it; a Tab from a field that nothing follows lands in the callout at the end of the body,
        // which keeps it open rather than hiding it from under the focus; and an input that commits what was
        // typed into it once it loses the focus has done so - its change event comes before its blur - while the
        // callout is still open, so a callout that is a transaction rolls that back along with everything else.
        // A relatedTarget of null is left alone: that is the window itself losing the focus, or a press on
        // something that cannot hold it, not the person moving on, and the callout has to still be there when
        // they come back.
        // The dismissal waits for the focus to settle, so the callout is not taken out of the page in the middle
        // of the browser moving the focus out of it, and is called off if the focus has come back by then.
        export function setupFocusLeave(calloutId: string, component: HTMLElement, callout: HTMLElement) {
            Callouts.disposeFocusLeave(calloutId);

            const controller = new AbortController();
            const signal = controller.signal;

            // Whether the node is inside the callout, its component, or a callout opened from inside it.
            const holds = (node: Node | null) => {
                const index = Callouts._stack.findIndex(entry => entry.calloutId === calloutId);
                if (index < 0) return true;

                return Callouts._stack.slice(index).some(entry => Callouts.entryContains(entry, node));
            };

            const onFocusOut = (e: FocusEvent) => {
                const next = e.relatedTarget as Node | null;
                if (next === null || holds(next)) return;

                setTimeout(() => {
                    if (signal.aborted || holds(document.activeElement)) return;

                    Callouts.dismiss(calloutId);
                });
            };

            component.addEventListener('focusout', onFocusOut, { signal });
            callout.addEventListener('focusout', onFocusOut, { signal });

            Callouts._focusLeaves.set(calloutId, controller);
        }

        export function disposeFocusLeave(calloutId: string) {
            const controller = Callouts._focusLeaves.get(calloutId);
            if (!controller) return;

            controller.abort();
            Callouts._focusLeaves.delete(calloutId);
        }

        // Dismisses the given open callout, along with everything that was opened from inside it, and tells
        // their components about it.
        export function dismiss(calloutId: string) {
            const index = Callouts._stack.findIndex(entry => entry.calloutId === calloutId);
            if (index < 0) return;

            while (Callouts._stack.length > index) {
                Callouts.closeTop();
            }
        }

        // True when the node lives inside the given open callout or inside the component it was opened
        // from. The component is where the anchor is: a click on it is the trigger toggling the callout,
        // which it does itself, and dismissing it here would fight that.
        export function entryContains(entry: BitCallout, node: Node | null): boolean {
            if (node == null) return false;

            if (document.getElementById(entry.calloutId)?.contains(node)) return true;

            return entry.componentId
                ? (document.getElementById(entry.componentId)?.contains(node) ?? false)
                : false;
        }

        // WebKit on iOS dispatches no click for a tap on an element it does not take for a clickable one - one with
        // neither a click listener of its own nor a pointer cursor - and Blazor listens on the document rather than
        // on the element, so a tap on the overlay of an open popup would close nothing there. A listener of the
        // overlay's own makes it clickable without changing its cursor on a desktop; it does nothing itself, the
        // component's handler and dismissOnOverlayClick still take the click as it bubbles. Adding the same function
        // again is a no-op, so an overlay opened over and over keeps the one listener. Every callout opened through
        // toggle gets it; a component that renders an overlay of its own outside of it (BitPivot's overflow menu)
        // calls it for that one.
        export function makeOverlayTappable(overlay: HTMLElement | null) {
            overlay?.addEventListener('click', Callouts.overlayClickTarget);
        }

        export function overlayClickTarget() { }

        // Relocating the callout to the body escapes the clipping, stacking contexts and transformed containing
        // blocks of its ancestors, but it also takes it out of everything it inherited from them: the custom
        // properties set on an ancestor or through a class (a component's public --bit-<Component>-* variables, a
        // BitThemeProvider's tokens, a scoped [bit-theme] preset), the inherited text styles, the Blazor CSS
        // isolation scopes that `::deep` rules match against, and the `bit-fam` class of ForceAnimation.
        //
        // So the callout is not moved on its own: it is moved into a copy of the chain of ancestors it is leaving.
        // Every ancestor up to the body becomes a `display: contents` element of the same tag carrying the
        // attributes a stylesheet styles it by (see mirrorAncestor), nested the same way, so what cascades and
        // inherits down the original chain cascades and inherits down this one too - and the declarations are
        // copied rather than their computed values, so a value that refers to a theme token keeps following it.
        // What identifies an element or makes it act - its id, role and aria-*, the state a pseudo-class such as
        // :hover or :focus-within matches - is not copied, so a selector that relies on it does not reach the
        // callout. Nor are the library's own component classes (see mirroredClasses), which no stylesheet of the
        // library reaches a popup through and which its scripts look elements up by with closest(). The
        // component's root is not an ancestor of its popup but a sibling of it, so what its consumer declared
        // on it is carried by one more link at the bottom of the chain (see mirrorRoot). The chain is kept in
        // step with the elements it copies for as long as the callout is open.
        //
        // The flip side of copying the classes of the ancestors is deliberate, as it is what lets a class declare
        // a variable for the popup, hand it inherited text styles, or reach into it from a `::deep` rule: the popup
        // matches the page's rules the way it would where it was rendered, not the way it did once it was moved
        // out of their reach. So a descendant selector of the page (`.card div`) matches the relocated parts again,
        // and wins over a component's own single-class rule wherever it is the more specific - the one thing such
        // a rule must never take away from them, the fixed positioning everything here places them with, is pinned
        // by the stylesheet (general.scss). And a `closest()` from inside the popup for a class the consumer wrote
        // finds the copy of that ancestor rather than nothing; the copy carries none of its id, data-* or
        // children, so a script that needs the element the popup was opened from looks it up through the
        // component, never through the DOM above the popup.
        export function moveCalloutToBody(calloutId: string, callout: HTMLElement, overlayId: string, arrowId: string = '', rootId: string = '') {
            // A panel reopened while it is still sliding out has never left its chain, which it keeps.
            Callouts.cancelPendingRestore(calloutId);

            if (Callouts._calloutOriginalParents.has(calloutId)) return;

            // A callout rendered straight into the body has no ancestor to copy, but it is still moved into a
            // chain of its own when its root - rendered beside it - has something to hand it.
            const root = rootId ? document.getElementById(rootId) : null;
            const carriesRoot = root != null && root.contains(callout) === false;
            if (callout.parentElement === document.body && carriesRoot === false) return;

            const overlay = overlayId ? document.getElementById(overlayId) : null;
            const arrow = arrowId ? document.getElementById(arrowId) : null;
            const parent = callout.parentElement;
            const nextSibling = parent ? callout.nextSibling : null;

            const wrapper = Callouts.createChainLink(null);
            wrapper.setAttribute('data-bit-callout-wrapper', calloutId);

            const ancestors: Element[] = [];
            for (let current = parent; current && current !== document.body && current !== document.documentElement; current = current.parentElement) {
                ancestors.push(current);
            }

            // Of the inline style of the root only the custom properties are copied (see linkStyle), and of a
            // part another callout relocated - the popup an inner callout is opened from - nothing at all: what
            // is written there is that callout's own placement and sizing, some of it written from the
            // parameters of its component (a Width, a MaxHeight) as the very variables an inner popup of the
            // same kind reads its own sizing from.
            const links: BitCalloutChainLink[] = [];
            let bottom = wrapper;
            for (let i = ancestors.length - 1; i >= 0; i--) {
                const link = Callouts.createChainLink(ancestors[i]);
                links.push({ source: ancestors[i], link, root: false, relocated: Callouts.isRelocatedPart(ancestors[i]) });
                bottom.appendChild(link);
                bottom = link;
            }

            if (root && carriesRoot) {
                const link = Callouts.createChainLink(root);
                links.push({ source: root, link, root: true, relocated: false });
                bottom.appendChild(link);
                bottom = link;
            }

            for (const link of links) {
                Callouts.syncChainLink(link);
            }

            // The parts themselves go into an element of their own rather than into the last link, which is
            // rewritten whenever the element it copies changes: this one carries the level of the callout in the
            // stack (see replaceCurrent), and nothing else ever writes to it. It is also what the stylesheet
            // pins the positioning of the parts by.
            const holder = Callouts.createChainLink(null);
            holder.setAttribute('data-bit-callout-holder', '');
            bottom.appendChild(holder);

            // Only the attributes are watched: a change in the structure of the original chain is a re-render
            // that either keeps the component where it was or removes it, and removing it closes the callout.
            // A record only counts when an attribute a link copies has really changed, since an ancestor can be
            // rewritten often for reasons of its own - the popup an inner callout is opened from is restyled on
            // every reposition - and a link is only written to where it differs from what it copies (see
            // syncChainLink), so nothing under it is restyled for a change that leaves the chain as it was. Each
            // element is only watched for the attributes a link can copy (see observedAttributes), so the ones a
            // page rewrites for reasons of its own - an aria-expanded, a data-state - never reach the callback.
            let observer: MutationObserver | null = null;
            if (links.length > 0) {
                observer = new MutationObserver(records => {
                    const changed: Node[] = [];
                    for (const record of records) {
                        const name = record.attributeName;
                        if (name == null || changed.indexOf(record.target) !== -1) continue;
                        if (Callouts.isWatchedAttribute(name) === false) continue;
                        if ((record.target as Element).getAttribute(name) === record.oldValue) continue;
                        changed.push(record.target);
                    }
                    for (const link of links) {
                        if (changed.indexOf(link.source) !== -1) {
                            Callouts.syncChainLink(link);
                        }
                    }
                });
                for (const link of links) {
                    observer.observe(link.source, {
                        attributes: true,
                        attributeOldValue: true,
                        attributeFilter: Callouts.observedAttributes(link.source)
                    });
                }
            }

            Callouts._calloutOriginalParents.set(calloutId, {
                callout: callout,
                parent: parent,
                nextSibling: nextSibling,
                overlay: overlay,
                overlayParent: overlay?.parentElement ?? null,
                overlayNextSibling: overlay?.nextSibling ?? null,
                arrow: arrow,
                arrowParent: arrow?.parentElement ?? null,
                arrowNextSibling: arrow?.nextSibling ?? null,
                wrapper: wrapper,
                holder: holder,
                observer: observer
            });

            if (overlay) {
                holder.appendChild(overlay);
            }
            // The arrow is appended before the callout so that the callout paints over the half of it
            // that lands inside the callout, leaving only the beak showing.
            if (arrow) {
                holder.appendChild(arrow);
            }
            holder.appendChild(callout);
            document.body.appendChild(wrapper);

            Callouts._relocationHooks.forEach(hook => hook(parent, holder));
        }

        // A link is created as the element it stands for when that is one of the plain structural elements, so a
        // selector naming the tag still matches it, and as a div otherwise.
        export function createChainLink(source: Element | null): HTMLElement {
            const tag = source && source.namespaceURI === 'http://www.w3.org/1999/xhtml' ? source.localName : 'div';
            const link = document.createElement(Callouts.MIRRORED_TAGS.indexOf(tag) === -1 ? 'div' : tag);
            link.style.setProperty('display', 'contents', 'important');
            return link;
        }

        // Brings a link of the chain in step with the element it stands for. Its display is forced back to
        // `contents`, whatever the copied style or a copied class says, so the chain never draws a box of its own;
        // the stylesheet also keeps it from generating the ::before and ::after of a copied class (general.scss).
        // A copy of a tag other than div drops out of the accessibility tree with role="none", or every open
        // callout would repeat the landmarks and lists of the page around it. Only what differs is written, as
        // every write restyles the whole of the callout under the link, and the style is only parsed again when
        // the one it is copied from has changed.
        export function syncChainLink(link: BitCalloutChainLink) {
            const wanted = link.root
                ? Callouts.mirrorRoot(link.source)
                : Callouts.mirrorAncestor(link.source);

            wanted.set('data-bit-callout-link', '');
            if (link.link.localName !== 'div') {
                wanted.set('role', 'none');
            }

            const sourceStyle = link.relocated ? '' : (wanted.get('style') ?? '');
            if (link.style == null || link.sourceStyle !== sourceStyle) {
                link.sourceStyle = sourceStyle;
                link.style = Callouts.linkStyle(sourceStyle, link.root);
            }
            wanted.set('style', link.style);

            const names = link.link.getAttributeNames();
            for (let i = 0; i < names.length; i++) {
                if (wanted.has(names[i]) === false) {
                    link.link.removeAttribute(names[i]);
                }
            }

            wanted.forEach((value, name) => {
                if (link.link.getAttribute(name) !== value) {
                    link.link.setAttribute(name, value);
                }
            });
        }

        // The style a link is written with: the one it copies, forced to `display: contents`. A link that copies
        // the variables alone - the root's (see moveCalloutToBody) - drops every other declaration, so the
        // inherited text styles and the sizing the root is given never reach the popup under it.
        export function linkStyle(style: string, variablesOnly: boolean) {
            const parsed = Callouts.parseStyle(style);

            if (variablesOnly) {
                for (let i = parsed.length - 1; i >= 0; i--) {
                    if (parsed[i].indexOf('--') !== 0) {
                        parsed.removeProperty(parsed[i]);
                    }
                }
            }

            parsed.setProperty('display', 'contents', 'important');

            return Callouts._scratch!.getAttribute('style') ?? '';
        }

        // Parses a style string through one detached element kept for the purpose rather than a new one per call,
        // and hands back its declarations to read or rewrite before taking the string back off it.
        export function parseStyle(style: string) {
            const scratch = Callouts._scratch ??= document.createElement('div');
            scratch.setAttribute('style', style);
            return scratch.style;
        }

        // An ancestor is copied with what a stylesheet styles it by and what an inherited value can depend on:
        // its classes (see mirroredClasses), its inline style, its direction and language, the scope attributes
        // of CSS isolation, its bit-* attributes (bit-theme scopes a preset) and the data-* attributes that scope
        // a theme. What would make the copy act, or be found in place of the original - an id, a role or aria-*,
        // tabindex, hidden, inert, event handlers, any other data-* attribute (a data-testid would be found
        // twice) - is left behind, as are the markers of the chain itself, which an ancestor carries when the
        // callout is opened from inside another one.
        export function mirrorAncestor(source: Element) {
            const wanted = new Map<string, string>();

            const attributes = source.attributes;
            for (let i = 0; i < attributes.length; i++) {
                const name = attributes[i].name;
                if (Callouts.isMirroredAttribute(name) === false) continue;
                if (name === 'class') {
                    const classes = Callouts.mirroredClasses(source, true);
                    if (classes) {
                        wanted.set(name, classes);
                    }
                    continue;
                }
                wanted.set(name, attributes[i].value);
            }

            Callouts.mirrorPopupStyle(source, wanted);

            return wanted;
        }

        // A root in a passing state names the style it has without it (see POPUP_STYLE_ATTRIBUTE), and that is
        // the style a link copies, whether it copies the root of the popup or an ancestor of it.
        export function mirrorPopupStyle(source: Element, wanted: Map<string, string>) {
            const style = source.getAttribute(Callouts.POPUP_STYLE_ATTRIBUTE);
            if (style == null) return;

            if (style) {
                wanted.set('style', style);
            } else {
                wanted.delete('style');
            }
        }

        // The classes a link carries. The library's own component classes are left behind: none of its
        // stylesheets reaches a popup through them, and its scripts tell their elements apart by them - a
        // closest('.bit-nav-ict') from inside the popup of a menu in a nav item would otherwise find the copy of
        // that item and take the menu's keys for the nav. What is kept are the classes the consumer wrote, when
        // they are taken at all, and the two kinds of library class that are meant to inherit: bit-fam, which
        // ForceAnimation opts a subtree out of the reduced-motion collapse with, and the bit-css-* utilities.
        export function mirroredClasses(source: Element, consumerClasses: boolean) {
            const classes: string[] = [];
            for (let i = 0; i < source.classList.length; i++) {
                const name = source.classList[i];
                const kept = name.indexOf('bit-') !== 0
                    ? consumerClasses
                    : name === 'bit-fam' || name.indexOf('bit-css-') === 0;
                if (kept) {
                    classes.push(name);
                }
            }
            return classes.join(' ');
        }

        // The attributes an element of the chain is watched for: every one it carries that a link copies, and
        // the ones a page adds later to switch a theme, a direction or a language under an open callout - the
        // overlay marker among them, which a BitThemeProvider writes once its theme starts re-valuing what a
        // family alias is built from.
        export function observedAttributes(source: Element) {
            const names = ['class', 'style', 'dir', 'lang', 'bit-theme', 'bit-theme-overlay', Callouts.POPUP_STYLE_ATTRIBUTE,
                'data-theme', 'data-bs-theme', 'data-color-scheme', 'data-scheme', 'data-mode'];
            const own = source.getAttributeNames();
            for (let i = 0; i < own.length; i++) {
                if (Callouts.isMirroredAttribute(own[i]) && names.indexOf(own[i]) === -1) {
                    names.push(own[i]);
                }
            }
            return names;
        }

        export function isMirroredAttribute(name: string) {
            if (name === 'class' || name === 'style' || name === 'dir' || name === 'lang') return true;
            if (Callouts.CSS_SCOPE_REGEX.test(name)) return true;
            if (name.indexOf('bit-') === 0) return true;
            return Callouts.THEME_DATA_ATTRIBUTE_REGEX.test(name);
        }

        // The attributes a change of which brings a link back in step: the ones it copies, and the one its style
        // is read from instead of the style attribute while its element is in a passing state.
        export function isWatchedAttribute(name: string) {
            return name === Callouts.POPUP_STYLE_ATTRIBUTE || Callouts.isMirroredAttribute(name);
        }

        export function isRelocatedPart(element: Element) {
            for (const original of Callouts._calloutOriginalParents.values()) {
                if (original.callout === element || original.overlay === element || original.arrow === element) {
                    return true;
                }
            }
            return false;
        }

        // The root is not an ancestor of its popup, which is rendered beside it, so it is copied for the one thing
        // its consumer means for the popup as much as for the field: the custom properties of its inline style
        // (Style and Styles.Root, and whatever a state such as Styles.Opened adds while the callout is open, but
        // not a passing state such as Styles.Focused; see linkStyle and mirrorPopupStyle), what scopes a theme on
        // it - a bit-theme preset, a data-*theme / -scheme / -mode attribute - the scope attributes of CSS
        // isolation, its direction and language, and bit-fam. Its classes are left behind -
        // the component's own, and the ones of Class and Classes.Root alike: a link carrying them would be a new
        // ancestor of the popup, so a rule the consumer wrote for the field's subtree (`.compact div`) would
        // start matching the popup's internals. Classes.Callout is the class that reaches the popup.
        export function mirrorRoot(source: Element) {
            const wanted = new Map<string, string>();

            const classes = Callouts.mirroredClasses(source, false);
            if (classes) {
                wanted.set('class', classes);
            }

            const attributes = source.attributes;
            for (let i = 0; i < attributes.length; i++) {
                const name = attributes[i].name;
                if (name === 'class' || Callouts.isMirroredAttribute(name) === false) continue;
                if (name.indexOf('bit-') === 0 && name.indexOf('bit-theme') !== 0) continue;
                wanted.set(name, attributes[i].value);
            }

            Callouts.mirrorPopupStyle(source, wanted);

            return wanted;
        }

        // A responsive panel fades and slides out once it is closed, so it is left in the chain that hands it
        // what its root and its ancestors declare until that transition has run, and only then put back beside
        // its root and concealed. Reopening it before then keeps it where it is (see moveCalloutToBody), and the
        // component going away takes it back at once (see clear). A panel that was never relocated is waited
        // for all the same, since it is still sliding out on the screen until then.
        export function restoreAfterTransition(calloutId: string, callout: HTMLElement) {
            Callouts.cancelPendingRestore(calloutId);

            const duration = Callouts.transitionTime(callout);
            if (duration <= 0) {
                Callouts.concealPanel(callout);
                Callouts.restoreCalloutToOriginalParent(calloutId, callout);
                return;
            }

            Callouts._pendingRestores.set(calloutId, window.setTimeout(() => Callouts.flushPendingRestore(calloutId), duration));
        }

        // A closed panel is never display:none - it is laid out off the screen, for the slide that brings it in -
        // so the stylesheet of each component declares its closed state, hidden with visibility as well as with
        // its opacity (the responsive-panel-closed mixin), which takes its content out of the accessibility tree
        // and its controls out of the tab order. What position wrote inline to show the open one - and the
        // opacity the close faded it out with - is taken back here once it has slid out of sight, all of it, so
        // that state is the one the panel is left in at every width: a panel closed on a narrow screen that then
        // widens goes back to the display:none of its plain popup instead of being held in the page by the
        // display of the open panel, and opens there as a popup that is not still faded out.
        export function concealPanel(callout: HTMLElement) {
            callout.style.display = '';
            callout.style.opacity = '';
            callout.style.visibility = '';
        }

        export function cancelPendingRestore(calloutId: string) {
            const timer = Callouts._pendingRestores.get(calloutId);
            if (timer == null) return false;

            Callouts._pendingRestores.delete(calloutId);
            clearTimeout(timer);
            return true;
        }

        // Puts back a panel whose exit transition was being waited for. It is looked up again rather than held
        // on to, since Blazor may have removed it from the page in the meantime, and only the wrapper is then
        // left to clear away.
        export function flushPendingRestore(calloutId: string) {
            if (Callouts.cancelPendingRestore(calloutId) === false) return;

            const callout = document.getElementById(calloutId);
            if (callout) {
                Callouts.concealPanel(callout);
            }

            Callouts.restoreCalloutToOriginalParent(calloutId, callout);
        }

        // How long the transitions of an element run, delays included: the longest of the durations it lists,
        // each paired with its delay the way the cascade pairs them (a shorter list repeats).
        export function transitionTime(element: HTMLElement) {
            const style = getComputedStyle(element);
            const durations = style.transitionDuration.split(',');
            const delays = style.transitionDelay.split(',');
            const toMs = (value: string) => {
                const time = parseFloat(value);
                if (Number.isNaN(time)) return 0;
                return value.trim().endsWith('ms') ? time : time * 1000;
            };

            let longest = 0;
            for (let i = 0; i < durations.length; i++) {
                longest = Math.max(longest, toMs(durations[i]) + toMs(delays[i % delays.length]));
            }
            return longest;
        }

        // Puts the relocated parts of a callout back where they came from and takes the wrapper they were
        // moved into out of the body. A null callout is one Blazor has already removed from the page - the
        // component was disposed while it was open - and there is then nothing left to put back, only the
        // wrapper to clear away so it does not outlive the callout it was made for. The overlay and the arrow
        // are held by reference rather than looked up, so the ones Blazor removed along with that component are
        // told apart by being out of the document: putting them back would return an open overlay - a fixed
        // layer over the whole viewport - to a page whose component is gone, taking every click of that page.
        // A panel still sliding out is left to the timer that waits for it (see restoreAfterTransition).
        export function restoreCalloutToOriginalParent(calloutId: string, callout: HTMLElement | null) {
            if (Callouts._pendingRestores.has(calloutId)) return;

            const original = Callouts._calloutOriginalParents.get(calloutId);
            if (!original) return;

            Callouts._calloutOriginalParents.delete(calloutId);

            original.observer?.disconnect();

            if (original.parent && callout) {
                if (original.nextSibling && original.nextSibling.parentNode === original.parent) {
                    original.parent.insertBefore(callout, original.nextSibling);
                } else {
                    original.parent.appendChild(callout);
                }
            }

            if (original.overlay && original.overlayParent && original.overlay.isConnected) {
                if (original.overlayNextSibling && original.overlayNextSibling.parentNode === original.overlayParent) {
                    original.overlayParent.insertBefore(original.overlay, original.overlayNextSibling);
                } else {
                    original.overlayParent.appendChild(original.overlay);
                }
            }

            if (original.arrow && original.arrowParent && original.arrow.isConnected) {
                if (original.arrowNextSibling && original.arrowNextSibling.parentNode === original.arrowParent) {
                    original.arrowParent.insertBefore(original.arrow, original.arrowNextSibling);
                } else {
                    original.arrowParent.appendChild(original.arrow);
                }
            }

            if (original.wrapper && original.wrapper.parentElement) {
                original.wrapper.parentElement.removeChild(original.wrapper);
            }
        }

        // Records a callout as open, closing whatever it takes over from. Called with nothing, it is the
        // page itself dismissing what is open - a scroll or a resize under the callouts.
        export function replaceCurrent(callout?: BitCallout) {
            if (!callout) {
                // Innermost first, and only down to a callout that asked not to be dismissed by the page
                // moving under it: that one, and everything it is nested in, follows its component instead.
                while (Callouts._stack.length > 0 && !Callouts.current.noScrollDismiss) {
                    Callouts.closeTop();
                }

                Callouts.reposition();
                return;
            }

            // The same callout being laid out again - a re-open, or a responsive mode switching under it -
            // is not a second entry of it: the new record takes the place of the one already there.
            const index = Callouts._stack.findIndex(entry => entry.calloutId === callout.calloutId);
            if (index >= 0) {
                // A trap the previous record registered goes with it unless the new one asks for it again.
                if (Callouts._stack[index].trapFocus && !callout.trapFocus) {
                    Utils.disposeFocusTrap(callout.calloutId);
                }

                // And so does a tab order it registered.
                if (Callouts._stack[index].tabOut && !callout.tabOut) {
                    Utils.disposeTabOut(callout.calloutId);
                }

                // And the watch on its Escapes.
                if (Callouts._stack[index].nestedEscape && !callout.nestedEscape) {
                    Utils.unwatchNestedEscape(callout.calloutId);
                }

                Callouts._stack[index] = callout;
                return;
            }

            // A callout whose component lives inside the open one is nested in it - a dropdown in a filter
            // panel, a menu on a card in a popover - so the outer one stays open underneath it. Anything
            // else takes over from what is open, which is what a second, unrelated callout is expected to do.
            while (Callouts._stack.length > 0 && !Callouts.isNestedInTop(callout)) {
                Callouts.closeTop();
            }

            Callouts._stack.push(callout);

            // How deep the callout is in the stack, for the stylesheet to lift it - and the overlay that
            // takes the clicks for it - above the callout it was opened from. An overlay left at the shared
            // level would sit under that callout, and a click on it would never reach the overlay meant to
            // dismiss the one on top. The holder is `display: contents`, so the level inherits into all
            // three of the parts inside it, and Blazor never re-renders it away. It is the innermost element
            // of the chain, so the level of an outer callout - copied into this chain along with the rest of
            // the chain that callout was moved into - never overrides it.
            const holder = Callouts._calloutOriginalParents.get(callout.calloutId)?.holder;
            if (holder) {
                holder.style.setProperty('--bit-clo-lvl', String(Callouts._stack.length - 1));
            }
        }

        export function clear(calloutId: string) {
            // A panel of the component that is still sliding out is not waited for: it goes with its component.
            Callouts.flushPendingRestore(calloutId);

            // The callout is going away with its component, so it is not told about it; anything opened
            // from inside it still is, since its anchor is going away too.
            Callouts.remove(calloutId, false);
        }

        // Hands the keyboard over to an opening BitCallout in one call rather than one per piece, since each
        // is a round trip of its own on a server-rendered page and all of them stand between the click and the
        // focus moving into the callout: the element the focus is on is remembered (to be handed back to on
        // close), Escape is listened for on the page, Tab and Shift+Tab are kept inside the callout, or the
        // callout is put into the tab order after its trigger. Each is asked for on its own, and the ones the
        // component has already set up are not asked for again. Reports whether a focus origin was remembered.
        // The callout is the scope of the origin (see Utils.storeFocus): a focus already inside it - a callout
        // moved from its anchor to a point from its own keyboard - is no origin.
        export function setupKeyboard(
            calloutId: string,
            dotnetObj: DotNetObject,
            storeFocusOrigin: boolean,
            escape: boolean,
            escapeTriggerId: string | null,
            focusTrap: boolean,
            tabOutTriggerId: string | null) {
            const stored = storeFocusOrigin && Utils.storeFocus(calloutId, calloutId);

            if (escape) {
                Utils.setupEscape(calloutId, dotnetObj, escapeTriggerId);
            }

            if (focusTrap) {
                Utils.setupFocusTrap(calloutId);
            }

            if (tabOutTriggerId) {
                Utils.setupTabOut(calloutId, tabOutTriggerId, dotnetObj);
            }

            return stored;
        }

        // The keyboard handling of an open BitDropMenu, brought to the mode asked for and the focus moved into the
        // callout, in one call rather than one per piece: on a server-rendered page each would be a round trip of
        // its own, all of them standing between the key and the focus moving in. The modes, of which exactly one is
        // registered while the callout is open:
        // - 'focusIn': a callout the pointer opened. Escape pressed anywhere outside it and the root counts as well
        //   (WCAG 1.4.13), and the focus going into it is watched for (see Utils.setupFocusIn), since that is the
        //   keyboard taking it over. It takes no part in the tab order.
        // - 'focusTrap': Tab and Shift+Tab are kept inside it.
        // - 'tabOut': it is put into the tab order right after its trigger.
        // Switching modes takes back what the previous one registered, so the component never has to ask for that
        // separately. A null mode leaves what is registered as it is, for the keyboard only asking for the focus.
        // The focus goes in last, once everything that answers the keys there is in place, and whatever happens to
        // the registrations: it is what the key pressed was for.
        export function setupMenuKeyboard(
            calloutId: string,
            dotnetObj: DotNetObject,
            mode: 'focusIn' | 'focusTrap' | 'tabOut' | null,
            triggerId: string,
            rootId: string,
            focusFirst: boolean) {
            try {
                if (!mode) return;

                // Registering it again replaces the registration before it, which is how the keyboard taking over a
                // callout the pointer opened narrows its Escape down to the one pressed inside the callout.
                Utils.setupEscape(calloutId, dotnetObj, mode === 'focusIn' ? rootId : null);

                if (mode !== 'focusIn') {
                    Utils.disposeFocusIn(calloutId);
                }

                if (mode !== 'focusTrap') {
                    Utils.disposeFocusTrap(calloutId);
                }

                if (mode !== 'tabOut') {
                    Utils.disposeTabOut(calloutId);
                }

                if (mode === 'focusIn') {
                    Utils.setupFocusIn(calloutId, dotnetObj);
                } else if (mode === 'focusTrap') {
                    Utils.setupFocusTrap(calloutId);
                } else {
                    Utils.setupTabOut(calloutId, triggerId, dotnetObj);
                }
            } finally {
                if (focusFirst) {
                    Utils.focusFirstElement(calloutId);
                }
            }
        }

        // Takes back everything setupKeyboard or setupMenuKeyboard may have set up for a closing callout, in one
        // call. Each of the disposals is a no-op for what was never set up. The remembered focus origin is only
        // forgotten when the component is not about to hand the focus back to it.
        export function disposeKeyboard(calloutId: string, forgetFocusOrigin: boolean) {
            Utils.disposeFocusTrap(calloutId);
            Utils.disposeTabOut(calloutId);
            Utils.disposeEscape(calloutId);
            Utils.disposeFocusIn(calloutId);

            if (forgetFocusOrigin) {
                Utils.forgetFocus(calloutId);
            }
        }

        // Whether the callout about to be opened belongs to a component that sits inside the innermost open
        // callout. The component is measured where it is: only the callout is ever relocated to the body.
        export function isNestedInTop(callout: BitCallout): boolean {
            const top = Callouts.current;
            if (!top.calloutId || !callout.componentId) return false;

            const component = document.getElementById(callout.componentId);
            const topCallout = document.getElementById(top.calloutId);
            if (component == null || topCallout == null) return false;

            return topCallout.contains(component);
        }

        // Dismisses the innermost open callout and tells its component about it.
        export function closeTop() {
            const entry = Callouts._stack.pop();
            if (entry) {
                Callouts.detach(entry, true, true);
            }
        }

        // Takes a callout out of the stack, along with everything that was opened from inside it, whose
        // anchors are about to go with it. The callout itself is left alone: its own component is the one
        // closing it, and it has already hidden it the way its responsive mode calls for.
        export function remove(calloutId: string, notify: boolean) {
            const index = Callouts._stack.findIndex(entry => entry.calloutId === calloutId);
            if (index < 0) return;

            while (Callouts._stack.length > index + 1) {
                Callouts.closeTop();
            }

            Callouts.detach(Callouts._stack.pop()!, notify, false);
        }

        export function detach(entry: BitCallout, notify: boolean, hide: boolean) {
            const params = Callouts._params.get(entry.calloutId);
            const component = params ? Callouts.componentOf(params) : null;

            Callouts._params.delete(entry.calloutId);

            // Only a trap the toggle registered is taken back here: a component that registers its own (see
            // setupKeyboard) takes it back itself.
            if (entry.trapFocus) {
                Utils.disposeFocusTrap(entry.calloutId);
            }

            // The same goes for the tab order around the trigger, and the watch on the Escapes.
            if (entry.tabOut) {
                Utils.disposeTabOut(entry.calloutId);
            }

            if (entry.nestedEscape) {
                Utils.unwatchNestedEscape(entry.calloutId);
            }

            Callouts.disposeFocusLeave(entry.calloutId);

            // Its params are gone by now, so the ones left are those of what is still open and still has to be tracked.
            Callouts.unobserveComponent(component);

            const callout = document.getElementById(entry.calloutId);
            if (callout && hide) {
                callout.style.display = 'none';
            }

            Callouts.restoreCalloutToOriginalParent(entry.calloutId, callout);

            if (hide) {
                const overlay = entry.overlayId && document.getElementById(entry.overlayId);
                overlay && (overlay.style.display = 'none');

                const arrow = entry.arrowId && document.getElementById(entry.arrowId);
                arrow && (arrow.style.display = 'none');
            }

            // A callout no longer in the page is one whose component Blazor has already taken away, so there is
            // nobody left to tell. Nor is there when the component is disposed while the call is on its way: a
            // navigation scrolls the page, and the scroll dismisses the callout here while the old page is still
            // in the DOM - but by the time the call reaches .NET, the render of the new page has disposed the
            // component and its reference with it, and the call fails there. Either way the callout is closed
            // for good, which is all the call was for, so its failure is not one to report.
            if (notify && callout) {
                entry.dotnetObj?.invokeMethodAsync('CloseCallout').catch(() => { });
            }
        }
    }

    // One element of the chain a relocated callout is moved into, and the element of the page it stands for.
    interface BitCalloutChainLink {
        source: Element;
        link: HTMLElement;
        // The root of the component, which is copied for what its consumer declared on it alone.
        root: boolean;
        // A part another callout relocated - the popup an inner callout is opened from - whose inline style is
        // not copied at all (see moveCalloutToBody).
        relocated: boolean;
        // The inline style of the source the link was last written from, and the style that came out of it,
        // so that it is only parsed again when it has changed (see syncChainLink).
        sourceStyle?: string;
        style?: string;
    }

    // Which side of the component the callout was placed on, as a physical side, so that the stylesheets
    // that read it back off `data-bit-cal-pos` can point an arrow or an entry animation at it directly.
    type BitCalloutPlacement = 'below' | 'above' | 'left' | 'right';

    export enum BitDropDirection {
        All,
        TopAndBottom
    }

    export enum BitResponsiveMode {
        None,
        Panel,
        Top,
        Bottom
    }
}

// bit-trim: on-demand
// The page-level listeners every open callout needs, added as this script loads - so an app none of whose components
// opens a callout is given none of them - in the order they have always been added in.

// Inside the namespace rather than at the top level of the file, where the two helpers below would be globals of the
// page in the bundle - and a script of its own declaring the same name would fail to load.
namespace BitBlazorUI {
    // Scroll events arrive faster than the page is laid out, and every reposition measures each open
    // callout, so the paths that follow a scroll instead of dismissing on it leave their work to the frame
    // that follows the components anyway.
    const repositionOnNextFrame = () => {
        BitBlazorUI.Callouts._repositionDue = true;
        BitBlazorUI.Callouts.followComponents();
    };

    BitBlazorUI.Callouts._closeTop = () => BitBlazorUI.Callouts.closeTop();

    window.addEventListener('scroll', (e: Event) => {
        const now = performance.now();
        const sinceLastScroll = now - BitBlazorUI.Callouts._lastScroll;
        BitBlazorUI.Callouts._lastScroll = now;

        if (BitBlazorUI.Callouts._stack.length === 0) return;

        const currentCallout = BitBlazorUI.Callouts.current;
        if (window.innerWidth < BitBlazorUI.Utils.MAX_MOBILE_WIDTH && currentCallout.responsiveMode) return;

        const target = e.target as HTMLElement;
        if (target?.id && target.id == currentCallout.scrollContainerId) return;

        // A scroll that started inside one of the open callouts is the user reading it, not the page moving
        // out from under it, so it must not dismiss it. The named scroll container above is the part a
        // component measures and caps; anything else the content scrolls - a callout capped with a max height,
        // a scrollable the consumer put in it - is covered here.
        if (BitBlazorUI.Callouts.calloutContains(target)) return;

        // Nor does one inside the component a callout was opened from, which stays where it is.
        if (BitBlazorUI.Callouts.isInnerPartOfComponent(target)) return;

        // A scroll of a container the components sit in that did not move them - a trigger in a sticky header of a
        // scrolled container, which a focus() on it scrolls back to where the header sits in the flow - leaves the
        // callouts pointing at what they were opened from, so there is nothing to dismiss them for.
        if (BitBlazorUI.Callouts.anchorsStayed(e.target)) return;

        // On touch devices (notably iOS) focusing an input shows the virtual keyboard, which fires a
        // scroll event as the browser brings the field into view. That should not dismiss an open
        // callout while an editable element tied to that callout is focused.
        const active = document.activeElement;
        if (BitBlazorUI.Utils.isTouchDevice() && BitBlazorUI.Utils.isEditableElementFocused() && active) {
            // The editable lives inside the callout (e.g. a dropdown's search box): the scroll is
            // internal, so keep the callout open and leave it where it is.
            if (BitBlazorUI.Callouts.calloutContains(active)) {
                BitBlazorUI.Callouts.recordAnchors();
                return;
            }

            // The editable is the callout's anchor (e.g. the SearchBox input): the page itself was
            // scrolled (commonly when the keyboard opens), moving the anchor. Keep the callout open
            // and re-anchor it to the anchor's new position instead of dismissing it.
            if (BitBlazorUI.Callouts.componentContains(active)) {
                repositionOnNextFrame();
                return;
            }
        }

        // A callout that asked not to be dismissed by the page moving under it is re-anchored to its
        // component instead, so that it follows what it points at rather than being left behind by it.
        if (currentCallout.noScrollDismiss) {
            repositionOnNextFrame();
            return;
        }

        // The scroll that brings the focused part of the component into view, which WebKit had not made yet when the
        // callout opened (see focusScrollDue), is the start of a scroll the callout follows like one it opened in the
        // middle of.
        if (now < (currentCallout.focusScrollDue ?? 0)) {
            currentCallout.focusScrollDue = 0;
            currentCallout.openedMidScroll = true;
            repositionOnNextFrame();
            return;
        }

        // A callout opened while the page was still scrolling - a focus() bringing its trigger into view smoothly,
        // which an Enter pressed right after the Tab beats - follows its component through the rest of that scroll
        // rather than closing a moment after it opened. A scroll started once that one has stopped dismisses it.
        if (currentCallout.openedMidScroll) {
            if (sinceLastScroll < BitBlazorUI.Callouts.SCROLL_PAUSE) {
                repositionOnNextFrame();
                return;
            }

            currentCallout.openedMidScroll = false;
        }

        BitBlazorUI.Callouts.replaceCurrent();
    }, true);

    window.addEventListener('resize', () => {
        // A resize caused by the virtual keyboard (touch devices, notably iOS) should not dismiss an
        // open callout whose focused editable belongs to the callout or is its anchor component;
        // reposition it instead. Any other resize dismisses the callout as before.
        // The screen is not measured for it, the way the scroll handler above has never measured it either:
        // a landscape phone, a tablet, an unfolded foldable and a convertible in its tablet posture all raise a
        // keyboard on a viewport far wider than a portrait phone's, and a width test there dismissed the callout
        // out from under the very keyboard the focus inside it had just asked for. The primary pointer is what
        // tells them from a touch-screen laptop, whose resizes are the window's own and still dismiss.
        const active = document.activeElement;
        if (BitBlazorUI.Utils.hasOnScreenKeyboard()
            && BitBlazorUI.Utils.isEditableElementFocused()
            && active
            && (BitBlazorUI.Callouts.calloutContains(active)
                || BitBlazorUI.Callouts.componentContains(active))) {
            BitBlazorUI.Callouts.reposition();
            return;
        }

        // See the scroll handler above: a callout that opted out of being dismissed by the page moving
        // under it follows its component instead.
        if (BitBlazorUI.Callouts.current.noScrollDismiss) {
            BitBlazorUI.Callouts.reposition();
            return;
        }

        BitBlazorUI.Callouts.replaceCurrent();
    }, true);

    // The callouts that render no overlay of their own leave the page its own clicks, so nothing lies between
    // them and the page to hear that the user has gone elsewhere - the page itself tells them. The capture
    // phase is what a stopPropagation inside the page cannot take away, and the primary button is what a
    // dismissal is: a right-click is the contextmenu handler's below, and the middle one is the browser's.
    document.addEventListener('pointerdown', (e: PointerEvent) => {
        if (e.button !== 0) return;

        BitBlazorUI.Callouts.dismissOnOutsideInteraction(e.target as Node);
    }, true);

    // A click on the overlay of a callout opened from inside another one, outside the callouts under it as well,
    // dismisses them all (see Callouts.dismissOnOverlayClick). On the window in the capture phase, ahead of Blazor's
    // own delegation, so that the overlay's handler does not dismiss the innermost callout a second time.
    window.addEventListener('click', (e: MouseEvent) => {
        if (e.button !== 0) return;

        if (BitBlazorUI.Callouts.dismissOnOverlayClick(e.target, e.clientX, e.clientY)) {
            e.stopImmediatePropagation();
            e.preventDefault();
        }
    }, true);

    // A right-click dismisses the same callouts, except where the page took the click for itself - a handler
    // that opens a context menu of its own calls preventDefault on it - since that is the page moving its own
    // menu to the new point rather than the user leaving it. Whether the click was taken is only known once
    // the event has been dispatched, which is what the deferral is for: the handlers that take it, Blazor's
    // among them, all run before the task queued here does. Only the callouts open as the click was made are
    // its to dismiss: the task can run late, after a right-click that came next opened a context menu, which
    // the earlier click had nothing to do with.
    document.addEventListener('contextmenu', (e: MouseEvent) => {
        if (BitBlazorUI.Callouts._stack.length === 0) return;

        const open = new Set(BitBlazorUI.Callouts._stack.map(entry => entry.calloutId));

        setTimeout(() => {
            if (e.defaultPrevented) return;

            BitBlazorUI.Callouts.dismissOnOutsideInteraction(e.target as Node, open);
        });
    }, true);

    // Keep an open callout aligned with the visible area when the visual viewport changes
    // (iOS keyboard show/hide, pinch-zoom). window 'resize' doesn't fire for these on iOS, so
    // listen to visualViewport directly. Reposition is a no-op when no callout is open.
    if (window.visualViewport) {
        // Track the viewport live while it changes, throttled on both edges: the keyboard animates the page
        // scroll/visual-viewport over a few hundred ms, and a throttle that dropped the last frame would leave the
        // callout anchored to a mid-scroll position of its component rather than to the final, settled geometry.
        const onVisualViewportChange = BitBlazorUI.Utils.throttle(() => BitBlazorUI.Callouts.reposition(), 16, { trailing: true });
        window.visualViewport.addEventListener('resize', onVisualViewportChange);
        window.visualViewport.addEventListener('scroll', onVisualViewportChange);
    }
}

// bit-lazy: teardown Callouts.clear Callouts.disposeKeyboard
