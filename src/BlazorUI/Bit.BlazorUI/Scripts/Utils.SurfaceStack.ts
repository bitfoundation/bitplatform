namespace BitBlazorUI {
    export namespace Utils {

        // What takes part in the stack: the panels, modals and dialogs, and what marks itself with data-bit-surface - a
        // component that covers the page for a while without being one of them (a full-screen editor, a navigation drawer).
        // One marked data-bit-surface="idle" is open without covering the page right now - a drawer that is a column on the
        // screen of the moment - and only keeps its place among the ones opened before and after it (takesLayer).
        export const SURFACES = '.bit-pnl, .bit-mdl, .bit-dlg, [data-bit-surface]';

        // The layers a surface and its popups read, from the bottom up.
        export const SURFACE_LAYERS = ['--bit-zin-modal', '--bit-zin-overlay', '--bit-zin-callout'];

        // How many layers a surface lowered under another one is given: its own three, and the ones above them that the
        // popups opened from its popups take (--bit-clo-lvl).
        export const SURFACE_ROOM = 9;

        // The open surfaces by their root, in the order they were opened. One that is closed stays until its exit is over.
        export const _surfaceStack: HTMLElement[] = [];

        // The ones of the stack that are closed: open again, they have been opened last.
        export const _closedSurfaces = new WeakSet<HTMLElement>();

        // The closed ones whose exit is being waited for.
        export const _leavingSurfaces = new WeakSet<HTMLElement>();

        // The values of SURFACE_LAYERS written on each surface that is lowered under the ones opened over it.
        export const _loweredSurfaces = new Map<HTMLElement, string[]>();

        // The holders of the open popups that were given the layers of the page (see liftPopup).
        export const _liftedPopups = new Set<HTMLElement>();

        // Watches the page for the surfaces that open, close and leave it, and each surface of the stack for what changes
        // its layers. The page is what tells the order: the calls of the components come a round trip later on a circuit,
        // and not always in the order the surfaces were rendered in.
        export let _surfacesObserver: MutationObserver | null = null;
        export let _surfaceStylesObserver: MutationObserver | null = null;

        export function watchSurfaces() {
            Utils._surfacesObserver?.disconnect();
            Utils._surfacesObserver = new MutationObserver(records => Utils.collectSurfaces(records));
            Utils._surfacesObserver.observe(document.documentElement, {
                subtree: true,
                childList: true,
                attributes: true,
                attributeOldValue: true,
                attributeFilter: ['inert', 'data-bit-surface']
            });
        }

        // Puts a surface that has just opened over the ones already open, whatever layer each kind has of its own (a panel
        // is above a dialog) and wherever each is declared. The watch above does that on its own; this is the call of a
        // component opening one, which must find it done, and which is what loads this script where scripts load lazily.
        export function stackSurface() {
            Utils.collectSurfaces(Utils._surfacesObserver?.takeRecords() ?? [], true);
        }

        // Brings the stack in step with the page, given what has changed in it.
        export function collectSurfaces(records: MutationRecord[], force = false) {
            const stack = Utils._surfaceStack;

            let changed = stack.some(s => !s.isConnected || !s.matches(Utils.SURFACES));
            let appeared = force;
            // Every node added to any page comes by here, so whether there is a surface in it at all is asked once, before
            // looking through each of them.
            const present = document.querySelector(Utils.SURFACES) !== null;

            for (const record of records) {
                if (record.type === 'childList') {
                    appeared ||= present && Array.from(record.addedNodes).some(n => n instanceof Element
                        && (n.matches(Utils.SURFACES) || n.querySelector(Utils.SURFACES) !== null));
                    continue;
                }

                const target = record.target as HTMLElement;
                if (!target.matches(Utils.SURFACES)) continue;

                appeared = true;
                // Closed at some point since the last look, even if it is open again by now.
                if (record.attributeName === 'inert' && record.oldValue !== null && stack.includes(target)) {
                    Utils._closedSurfaces.add(target);
                }
                // Covers the page from now on, or no longer.
                if (record.attributeName === 'data-bit-surface' && stack.includes(target)) {
                    changed = true;
                }
            }

            if (!appeared && !changed) return;

            for (const surface of stack) {
                if (surface.hasAttribute('inert') && !Utils._closedSurfaces.has(surface)) {
                    Utils._closedSurfaces.add(surface);
                    changed = true;
                }
            }

            const opened = Array.from(document.querySelectorAll<HTMLElement>(Utils.SURFACES))
                .filter(s => !s.hasAttribute('inert') && (!stack.includes(s) || Utils._closedSurfaces.has(s)));

            if (opened.length > 0) {
                changed = true;

                // Of the ones that opened together, the kind with the higher layer is on top, and then the later one in
                // the page, as they are layered on their own.
                const tops = new Map(opened.map(s => [s, Utils.surfaceLayers(s).top]));
                opened.sort((a, b) => tops.get(a)! - tops.get(b)!);

                for (const surface of opened) {
                    Utils._closedSurfaces.delete(surface);
                    const index = stack.indexOf(surface);
                    if (index >= 0) {
                        stack.splice(index, 1);
                    }
                    stack.push(surface);
                }

                // A popup given the layers of the page is not over what opens after it.
                Utils._liftedPopups.forEach(h => Utils.SURFACE_LAYERS.forEach(name => h.style.removeProperty(name)));
                Utils._liftedPopups.clear();
            }

            if (changed) {
                Utils.restackSurfaces();
            }
        }

        // The surface opened last keeps the layer it has, and each one under it that would cover a later one is lowered
        // below it. Lowering what is underneath, rather than lifting what is on top, is what keeps everything opened
        // from the top one - a callout, an overlay, a snack bar - over it, in the layers the library gives them.
        // A surface is lowered through the layer tokens, written on its root: a layer the app gave it (a ZIndex, a
        // --bit-Panel-z-index) reads none of them and stays, and a popup opened from inside it follows it.
        // The layers of two surfaces only compare within one stacking context of the page: one declared inside a box
        // that is a context of its own (a pinned header, a transform) is layered by that box, which nothing here changes.
        export function restackSurfaces() {
            const stack = Utils._surfaceStack;

            Utils._surfaceStylesObserver?.disconnect();

            stack.splice(0, stack.length, ...stack.filter(s => s.isConnected && s.matches(Utils.SURFACES)));

            Array.from(Utils._loweredSurfaces.keys()).forEach(Utils.raiseSurface);

            const shown = stack.filter(Utils.takesLayer);

            // A surface is as recent as the last one opened inside its content, which cannot be on top without it, and
            // comes after the ones it contains.
            const recency = new Map(shown.map(s => [s, Math.max(...shown.map((o, i) => s.contains(o) ? i : 0))]));
            const open = [...shown].sort((a, b) => recency.get(a)! - recency.get(b)! || (a.contains(b) ? 1 : -1));

            // A surface opened inside the content of another one is stacked inside it, against the others in there only.
            const hosts = open.map(s => open.filter(o => o !== s && o.contains(s)).find((o, _, all) => all.every(a => a.contains(o))));
            const layers = open.map(Utils.surfaceLayers);

            for (let i = open.length - 1; i >= 0; i--) {
                const surface = open[i];

                // Read again: the layers of the surface it is inside of, which are settled by now, are its own too.
                layers[i] = Utils.surfaceLayers(surface);

                // One the app put so low that there is no room left under it above the page - its pinned chrome, and the
                // panels laid out inside a box of it right over that - is left alone. (A base that is no plain number, a
                // calc() of the app's, reads as none.)
                const base = parseInt(getComputedStyle(surface).getPropertyValue('--bit-zin-base')) || 0;

                // The popups of a surface are moved to the end of the body, so they are over what covers it, on the same
                // layer too, unless it is lowered.
                const popups = hosts[i] ? -Infinity : layers[i].popups;

                const covered = layers.filter((l, j) => j > i && hosts[j] === hosts[i] && l.bottom - Utils.SURFACE_ROOM > base + 1 && (
                    popups >= l.bottom ||
                    layers[i].top > l.bottom ||
                    (layers[i].top === l.bottom && !!(open[j].compareDocumentPosition(surface) & Node.DOCUMENT_POSITION_FOLLOWING))));
                if (covered.length === 0) continue;

                const ceiling = Math.min(...covered.map(l => l.bottom));
                Utils.lowerSurface(surface, ceiling);
                layers[i] = Utils.surfaceLayers(surface);

                if (layers[i].top >= ceiling) {
                    Utils.raiseSurface(surface);
                    layers[i] = Utils.surfaceLayers(surface);
                }
            }

            // A render that changes the style of a surface writes the whole attribute, and what was added to it here is
            // lost with it; and either of the two can give it another layer, or take it off the screen.
            Utils._surfaceStylesObserver ??= new MutationObserver(() => Utils.restackSurfaces());
            for (const surface of stack) {
                Utils._surfaceStylesObserver.observe(surface, { attributes: true, attributeFilter: ['style', 'class'] });

                if (surface.hasAttribute('inert') && !Utils._leavingSurfaces.has(surface)) {
                    Utils.unstackSurface(surface);
                }
            }
        }

        // Takes a closed surface off the stack once it has finished leaving the screen: before that, the ones it covered
        // would jump over it while it is still fading or sliding out.
        export async function unstackSurface(surface: HTMLElement) {
            Utils._leavingSurfaces.add(surface);
            await Utils.waitForAnimations(surface);
            Utils._leavingSurfaces.delete(surface);

            const index = Utils._surfaceStack.indexOf(surface);
            if (index < 0 || !surface.hasAttribute('inert')) return;

            Utils._surfaceStack.splice(index, 1);
            Utils.restackSurfaces();
        }

        // Whether a surface of the stack has a layer of the page to be compared by. One laid out inside a box of the page
        // is stacked by that box, and one that is not on the screen - gone with the closed surface it is inside of, or
        // hidden by its Visibility - covers nothing until it is back.
        export function takesLayer(root: HTMLElement) {
            if (root.getAttribute('data-bit-surface') === 'idle') return false;
            if (root.parentElement?.closest('.bit-pnl[inert], .bit-mdl[inert], .bit-dlg[inert], [data-bit-surface][inert]')) return false;

            const style = getComputedStyle(root);
            if (style.position === 'absolute' || style.visibility === 'hidden') return false;

            // An element with no box of its own reports itself as not visible.
            return style.display === 'contents' || typeof root.checkVisibility !== 'function' || root.checkVisibility();
        }

        // The lowest and the highest layer a surface takes on the page - the root's own where it has one, else (the root of
        // a panel is not positioned, so its z-index only counts as an item of a flex or grid box) its parts' - and the one
        // of its popups.
        export function surfaceLayers(root: HTMLElement) {
            // A z-index on its way (a transition of all properties) still reads as the one it is leaving.
            for (const element of [root, ...Array.from(root.children)]) {
                if (typeof element.getAnimations !== 'function') break;
                for (const animation of element.getAnimations()) {
                    if ((animation as CSSTransition).transitionProperty === 'z-index') {
                        animation.finish();
                    }
                }
            }

            const style = getComputedStyle(root);

            // The box it is an item of: an element with display: contents (a BitThemeProvider's) has none.
            let box = root.parentElement;
            while (box && getComputedStyle(box).display === 'contents') {
                box = box.parentElement;
            }

            const layered = style.position !== 'static' || (!!box && /flex|grid/.test(getComputedStyle(box).display));
            const own = layered ? parseInt(style.zIndex) : NaN;
            const layers = isNaN(own)
                ? Array.from(root.children).map(c => parseInt(getComputedStyle(c).zIndex)).filter(z => isNaN(z) === false)
                : [own];

            return {
                bottom: Math.min(...layers),
                top: Math.max(...layers),
                popups: parseInt(style.getPropertyValue('--bit-zin-callout')) || 0
            };
        }

        // Moves the layers a surface and its popups read right below the given one, in the order they have on the page. The
        // lowest is never raised by it: a dialog under a panel is under the ceiling already.
        export function lowerSurface(root: HTMLElement, ceiling: number) {
            // Tokens the app wrote on the surface itself are its own to keep.
            if (Utils.SURFACE_LAYERS.some(name => root.style.getPropertyValue(name))) return;

            const floor = ceiling - Utils.SURFACE_ROOM;
            const token = parseInt(getComputedStyle(root).getPropertyValue(Utils.SURFACE_LAYERS[0]));
            const lowest = Math.min(floor, isNaN(token) ? Utils.surfaceLayers(root).bottom : token);

            const values = Utils.SURFACE_LAYERS.map((_, i) => String(i === 0 ? lowest : floor + i));
            Utils.SURFACE_LAYERS.forEach((name, i) => root.style.setProperty(name, values[i]));
            Utils._loweredSurfaces.set(root, values);
        }

        export function raiseSurface(root: HTMLElement) {
            const values = Utils._loweredSurfaces.get(root);
            if (values === undefined) return;

            Utils._loweredSurfaces.delete(root);
            Utils.SURFACE_LAYERS.forEach((name, i) => {
                if (root.style.getPropertyValue(name) === values[i]) {
                    root.style.removeProperty(name);
                }
            });
        }

        // Gives a popup opened from a lowered surface the layers of the page: the user is in that surface, beside the
        // modeless one that covers it, so the popup is over both, as what is opened last. `parent` is where the popup was
        // rendered, and `holder` the element of its chain in the body that its layers are inherited from.
        export function liftPopup(parent: Element | null, holder: HTMLElement) {
            if (!Array.from(Utils._loweredSurfaces.keys()).some(s => s.contains(parent))) return;

            Utils._liftedPopups.forEach(h => { if (!h.isConnected) Utils._liftedPopups.delete(h); });
            Utils._liftedPopups.add(holder);

            const page = getComputedStyle(document.body);
            Utils.SURFACE_LAYERS.forEach(name => holder.style.setProperty(name, page.getPropertyValue(name)));
        }
    }

    // bit-trim: on-demand
    // Kept by what opens a surface (Utils.openSurface). A surface is stacked in the order it appears in the page, so the
    // page is watched from the start.
    Utils.watchSurfaces();
    Callouts.onRelocated(Utils.liftPopup);
}
