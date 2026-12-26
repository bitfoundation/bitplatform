namespace BitBlazorUI {
    export namespace Utils {

        // The panels, modals and dialogs fixed to the screen that are open, in the order they were opened, by their root.
        export const _surfaceStack: HTMLElement[] = [];

        // The layer (--bit-zin-modal) written on each surface that was lowered under the ones opened over it.
        export const _loweredSurfaces = new Map<HTMLElement, string>();

        export let _loweredSurfacesObserver: MutationObserver | null = null;

        // Puts a surface that has just opened over the ones already open, whatever layer each kind has of its own (a
        // panel is above a dialog) and wherever each is declared. `contentId` names an element inside the root of the
        // surface. One laid out inside a box of the page is stacked by that box, so it takes no part.
        export function stackSurface(contentId: string) {
            const root = document.getElementById(contentId)?.closest<HTMLElement>('.bit-pnl, .bit-mdl, .bit-dlg');
            if (!root || getComputedStyle(root).position === 'absolute') return;

            const index = Utils._surfaceStack.indexOf(root);
            if (index >= 0) {
                Utils._surfaceStack.splice(index, 1);
            }
            Utils._surfaceStack.push(root);

            Utils.restackSurfaces();
        }

        // Gives the surfaces a closed one covered their layers back, once it has finished leaving the screen: before
        // that, the one underneath would jump over it while it is still fading or sliding out.
        export async function unstackSurface(contentId: string) {
            const root = document.getElementById(contentId)?.closest('.bit-pnl, .bit-mdl, .bit-dlg');
            if (root) {
                await Utils.waitForAnimations(root.id);
            }

            Utils.restackSurfaces();
        }

        // The surface opened last keeps the layer it has, and each one under it that would cover a later one is lowered
        // below it. Lowering what is underneath, rather than lifting what is on top, is what keeps everything opened
        // from the top one - a callout, an overlay, a snack bar - over it, in the layers the library gives them.
        // A surface is lowered through the layer tokens, written on its root: a layer the app gave it (a ZIndex, a
        // --bit-Panel-z-index) reads none of them and stays, and a popup opened from inside it follows it.
        export function restackSurfaces() {
            Utils._loweredSurfacesObserver?.disconnect();

            // A closed surface is inert, or gone from the page.
            const open = Utils._surfaceStack.filter(s => s.isConnected && s.hasAttribute('inert') === false);
            Utils._surfaceStack.splice(0, Utils._surfaceStack.length, ...open);

            Array.from(Utils._loweredSurfaces.keys())
                 .filter(s => s.isConnected === false)
                 .forEach(s => Utils._loweredSurfaces.delete(s));

            open.forEach(Utils.raiseSurface);

            // A surface opened inside the content of another one is stacked inside it, against the others in there only.
            const hosts = open.map(s => open.filter(o => o !== s && o.contains(s)).find((o, _, all) => all.every(a => a.contains(o))));
            const layers = open.map(Utils.surfaceLayers);

            for (let i = open.length - 2; i >= 0; i--) {
                const surface = open[i];
                const base = parseInt(getComputedStyle(surface).getPropertyValue('--bit-zin-base'));

                // One the app put so low that there is no room left under it above the page is left alone.
                const covered = layers.filter((l, j) => j > i && hosts[j] === hosts[i] && l.bottom - 3 > base && (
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
            // lost with it.
            Utils._loweredSurfacesObserver ??= new MutationObserver(() => {
                const lost = Utils._surfaceStack.some(s => Utils._loweredSurfaces.has(s)
                    && s.style.getPropertyValue('--bit-zin-modal') !== Utils._loweredSurfaces.get(s));
                if (lost) {
                    Utils.restackSurfaces();
                }
            });
            for (const surface of open) {
                if (Utils._loweredSurfaces.has(surface)) {
                    Utils._loweredSurfacesObserver.observe(surface, { attributes: true, attributeFilter: ['style'] });
                }
            }
        }

        // The lowest and the highest layer a surface takes on the page: the root's own where it has one, else - the root
        // of a panel is not positioned, so its z-index only counts as an item of a flex or grid box - its parts'.
        export function surfaceLayers(root: HTMLElement) {
            const style = getComputedStyle(root);
            const layered = style.position !== 'static'
                         || (!!root.parentElement && /flex|grid/.test(getComputedStyle(root.parentElement).display));

            const layers = (layered ? [style] : Array.from(root.children).map(c => getComputedStyle(c)))
                .map(s => parseInt(s.zIndex))
                .filter(z => isNaN(z) === false);

            return { bottom: Math.min(...layers), top: Math.max(...layers) };
        }

        // Moves the layers a surface and its popups read right below the given one, in the order they have on the page.
        export function lowerSurface(root: HTMLElement, ceiling: number) {
            // Tokens the app wrote on the surface itself are its own to keep.
            if (Utils.SURFACE_LAYERS.some(name => root.style.getPropertyValue(name))) return;

            Utils.SURFACE_LAYERS.forEach((name, i) => root.style.setProperty(name, String(ceiling - 3 + i)));
            Utils._loweredSurfaces.set(root, String(ceiling - 3));
        }

        export function raiseSurface(root: HTMLElement) {
            const lowered = Utils._loweredSurfaces.get(root);
            if (lowered === undefined) return;

            Utils._loweredSurfaces.delete(root);
            Utils.SURFACE_LAYERS.forEach((name, i) => {
                if (root.style.getPropertyValue(name) === String(Number(lowered) + i)) {
                    root.style.removeProperty(name);
                }
            });
        }

        // From the bottom up.
        export const SURFACE_LAYERS = ['--bit-zin-modal', '--bit-zin-overlay', '--bit-zin-callout'];
    }
}
