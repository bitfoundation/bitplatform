namespace BitBlazorUI {
    export namespace Callouts {
        export const DEFAULT_CALLOUT: BitCallout = { calloutId: '' };

        // The callouts that are open, outermost first. It is a stack rather than a single entry because a
        // callout can be opened from inside another one - a dropdown in a filter panel, a menu on a card in
        // a popover - and the outer one has to stay open underneath it instead of being taken over.
        export let _stack: BitCallout[] = [];
        // The inputs each open callout was positioned with, so that it can be laid out again without its
        // component having to hand them over a second time.
        export const _params: Map<string, BitCalloutParams> = new Map();
        // When the page last scrolled (performance.now()), which tells a callout opened while a scroll was still
        // running - a focus() bringing its trigger into view smoothly - from one the page is then scrolled under.
        export let _lastScroll = -Infinity;
        // How long in milliseconds the page goes without a scroll event before a scroll counts as stopped. A running
        // scroll raises one every frame; a smooth one in a busy page can skip a few.
        export const SCROLL_PAUSE = 100;
        // How long in milliseconds a callout opened ahead of the scroll a focus() made follows the scroll raised for it
        // (see BitCallout.focusScrollDue): WebKit raises it at its next rendering update, a frame after the focus on an
        // idle page and several frames later on a busy one.
        export const FOCUS_SCROLL_WAIT = 500;

        // The innermost open callout, which is the one the page-level handlers speak for. It reads as the
        // single open callout it used to be for everything that never nests. A getter, defined on the namespace
        // below, since a namespace declares none of its own.
        export declare const current: BitCallout;

        // What is told of a callout moved to the body as it opens (Callouts.moveCalloutToBody): the element it was rendered
        // in, and the holder its parts are in now, whose custom properties they inherit. A script that has something to
        // hand an open callout registers here as it loads, so a page without that script never needs it.
        export const _relocationHooks: ((parent: Element | null, holder: HTMLElement) => void)[] = [];

        export function onRelocated(hook: (parent: Element | null, holder: HTMLElement) => void) {
            Callouts._relocationHooks.push(hook);
        }

        // Dismisses the innermost open callout (Callouts.closeTop), for a script that has to without bringing the whole of
        // Callouts.ts along. Set by that script as it loads: with none there is no callout open either.
        export let _closeTop: (() => void) | null = null;

        // True when the node lives inside the anchor component of one of the open callouts (e.g. the
        // SearchBox input that owns the suggestion callout). Used so that a scroll/resize while that input
        // is focused - typically caused by the on-screen keyboard moving the page - re-anchors the callout
        // to the component's new position instead of dismissing it.
        // `scope` narrows it to the components inside that element, for a surface that asks whether a popup
        // of its own content owns the key rather than one of a component the surface itself sits inside.
        export function componentContains(node: Node | null, scope?: Node | null): boolean {
            if (node == null) return false;

            return Callouts._stack.some(entry => {
                const componentId = Callouts._params.get(entry.calloutId)?.componentId;
                const component = componentId ? document.getElementById(componentId) : null;
                if (component == null || (scope != null && scope.contains(component) === false)) return false;

                return component.contains(node);
            });
        }

        // True when the element is a part inside the anchor component of an open callout and none of these components is
        // inside it: scrolling it - the text of a field, as it is typed in - moves nothing a callout is placed against.
        export function isInnerPartOfComponent(node: Node | null): boolean {
            return Callouts.componentContains(node) && Callouts.isOpenedFrom(node as Element) === false;
        }

        // True when one of the open callouts was opened from a component inside the given element - a dropdown
        // or a menu inside a modal, whose popup is relocated to the body and so is no longer inside it itself.
        export function isOpenedFrom(root: Element | null): boolean {
            if (root == null) return false;

            return Callouts._stack.some(entry => {
                const componentId = Callouts._params.get(entry.calloutId)?.componentId ?? entry.componentId;
                const component = componentId ? document.getElementById(componentId) : null;
                return component != null && root.contains(component);
            });
        }

        // True when the focus is on an element of the given component that is not in the viewport yet - one a
        // focus() has just landed on and WebKit has still to scroll into view (see BitCallout.focusScrollDue).
        export function isFocusOutOfView(componentId: string | undefined): boolean {
            const component = componentId ? document.getElementById(componentId) : null;
            const active = document.activeElement;
            if (component == null || active == null || component.contains(active) === false) return false;

            const rect = active.getBoundingClientRect();
            return rect.bottom <= 0 || rect.top >= window.innerHeight || rect.right <= 0 || rect.left >= window.innerWidth;
        }

        // True when the node lives inside one of the open callouts. A scroll that started in there is the
        // user reading the callout rather than the page moving out from under it.
        export function calloutContains(node: Node | null): boolean {
            if (node == null) return false;

            return Callouts._stack.some(entry => document.getElementById(entry.calloutId)?.contains(node) ?? false);
        }
    }

    // bit-trim: on-demand
    // Configurable, so the bundle evaluated a second time (a page that links it twice) defines it again rather than
    // throwing, the way a class declared again simply replaces the first.
    Object.defineProperty(Callouts, 'current', {
        configurable: true,
        enumerable: true,
        get: (): BitCallout => Callouts._stack.length > 0
            ? Callouts._stack[Callouts._stack.length - 1]
            : Callouts.DEFAULT_CALLOUT,
    });

    export interface BitCallout {
        calloutId: string;
        componentId?: string;
        overlayId?: string;
        arrowId?: string;
        noDismiss?: boolean;
        // Whether a scroll or a resize of the page leaves the callout open, following its component. A
        // callout that is not dismissed from outside at all is not dismissed by these either.
        noScrollDismiss?: boolean;
        // Whether the page was still scrolling when the callout opened (see _lastScroll). The rest of that scroll
        // re-anchors the callout instead of dismissing it, and only a scroll started after it has stopped dismisses it.
        openedMidScroll?: boolean;
        // Until when (performance.now()) the scroll a focus() inside the component made is still being raised, for a
        // callout opened before WebKit got to it: it brings the element a focus() lands on into view at its next
        // rendering update rather than at once, and a key pressed right after the focus can open the callout in
        // between. The toggle makes that scroll itself (see toggle); a first scroll raised by then is that one, or
        // WebKit's own after it, and is followed like the rest of one the callout opened in the middle of (see
        // openedMidScroll). 0 when no such scroll was to come.
        focusScrollDue?: number;
        dotnetObj?: DotNetObject;
        scrollContainerId?: string;
        responsiveMode?: BitResponsiveMode;
        // Whether the toggle registered the focus trap of the callout, which is then its to take back.
        trapFocus?: boolean;
        // Whether the toggle put the callout into the tab order after its trigger, which is then its to take back.
        tabOut?: boolean;
        // Whether the toggle watches the Escapes of the component's root and callout (Utils.watchNestedEscape),
        // which is then its to take back.
        nestedEscape?: boolean;
    }

    export interface BitCalloutParams {
        componentId: string;
        calloutId: string;
        overlayId: string;
        responsiveMode: BitResponsiveMode;
        dropDirection: BitDropDirection;
        isRtl: boolean | null;
        scrollContainerId: string;
        scrollOffset: number;
        headerId: string;
        footerId: string;
        setCalloutWidth: boolean;
        fixedCalloutWidth: boolean;
        maxWindowWidth: number;
        maxHeight: number;
        arrowId: string;
        gap: number;
        preferredSide: string;
        alignment: string;
        noFlip: boolean;
        collisionPadding: number;
        alignmentOffset: number;
        arrowPadding: number;
        rootId: string;
        // The element the callout was opened against (see componentOf).
        component?: HTMLElement;
        // Whether the component changed size since the callout was last placed against it (see observeComponent).
        resized?: boolean;
        // Whether the component was found moved at the last frame (see follow).
        followed?: boolean;
        // The center of the component on the screen when the callout was last placed against it (see recordAnchor).
        anchorX?: number;
        anchorY?: number;
    }
}
