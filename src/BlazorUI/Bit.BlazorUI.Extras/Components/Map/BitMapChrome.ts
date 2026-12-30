namespace BitBlazorUI {

    type ChromeOptions = {
        /** BitBlazorUI.<jsObjectName> of the active provider, used to call back into invalidateSize. */
        jsObjectName: string;
        /** Keep the canvas sized to its container without the consumer calling InvalidateSize. */
        autoResize: boolean;
        /** Require ctrl/meta + wheel (desktop) and two fingers (touch) before the map may zoom/pan. */
        cooperativeGestures: boolean;
        /** Element id of the hint shown while a blocked gesture is attempted. */
        hintId: string | null;
        /** Element id of the hint's text node; the desktop/touch wording is swapped into it. */
        hintTextId: string | null;
        /** Wording shown when a bare wheel gesture is blocked. Already localized by .NET. */
        wheelHint: string | null;
        /** Wording shown when a one-finger drag is blocked. Already localized by .NET. */
        touchHint: string | null;
        /** Move focus out of the map canvas when Escape is pressed (WCAG 2.1.2). */
        escapeToExit: boolean;
        /** Pan with the arrow keys and zoom with plus/minus while the canvas has focus. */
        keyboardNavigation: boolean;
        /** Make a keyboard pan or zoom jump instead of animating under a reduced-motion preference. */
        respectReducedMotion: boolean;
        /** The direction the map's Dir names (true for right to left), or null to read the one the root is laid out in. */
        explicitRtl: boolean | null;
        /** Whether the map renders ChildContent, whose overlay is laid out around the provider's controls. */
        overlay: boolean;
    };

    type ChromeState = {
        options: ChromeOptions;
        root: HTMLElement;
        canvas: HTMLElement;
        dotnetObj: DotNetObject | null | undefined;
        resizeObserver: ResizeObserver | null;
        resizeFrame: number | null;
        lastWidth: number;
        lastHeight: number;
        hintTimer: any;
        listeners: { target: EventTarget, type: string, handler: any, capture: boolean }[];
        /** Watches the document for a theme or scheme switch, and the colors the map was last painted in. */
        themeObserver: MutationObserver | null;
        themeFrame: number | null;
        themeFingerprint: string;
        /** Element pinned to a geographic coordinate, and the frame loop keeping it there. */
        anchor: {
            elementId: string, element: HTMLElement | null, lat: number, lng: number, frame: number | null, deadline: number,
            autoPan: boolean, animate: boolean,
            /** The auto-pan's settling window: when it ends, the popup size last seen, and for how many frames in a row. */
            panDeadline: number | null, panWidth: number, panHeight: number, panStableFrames: number,
        } | null;
        /** Watches the provider's controls, whose room in the top corners the overlay is laid out around. */
        controls: {
            mutationObserver: MutationObserver | null, resizeObserver: ResizeObserver | null,
            /** The controls the resize observer watches, kept to the ones on the map at the last measure. */
            observed: Set<Element>, frame: number | null,
        } | null;
    };

    /**
     * The controls and attribution each provider draws in the corners of the map: Leaflet's, MapLibre's, Mapbox's and
     * OpenLayers' controls, the widgets in ArcGIS' corners and its attribution, Azure Maps' controls, attribution and
     * logo, and the bars and buttons Cesium puts around its globe.
     */
    const mapControls = '.leaflet-control, .maplibregl-ctrl, .mapboxgl-ctrl, .ol-control, .ol-scale-line, '
        + '.esri-ui-corner > *, .esri-attribution, .azure-maps-control-container, .map-copyright, .map-logo-control, '
        + '.cesium-viewer-toolbar, .cesium-viewer-bottom, .cesium-viewer-animationContainer, '
        + '.cesium-viewer-timelineContainer, .cesium-viewer-fullscreenContainer, .cesium-viewer-vrContainer';

    /** What each provider holds those in, where a control coming, going or changing shows as a mutation. */
    const mapControlScopes = '.leaflet-control-container, .maplibregl-control-container, .mapboxgl-control-container, '
        + '.ol-overlaycontainer-stopevent, .esri-ui, .esri-attribution, .atlas-control-container, .map-copyright, .cesium-viewer';

    /**
     * Visibility observers still waiting for their container to be scrolled to, keyed by the id of
     * the canvas they watch. Held so a map that is torn down before it ever became visible can
     * stop observing - otherwise the observer, its callback and the element it holds outlive the
     * component that asked the question.
     */
    const pendingVisibilityObservers: { [canvasId: string]: { observer: IntersectionObserver, resolve: () => void } } = {};

    /**
     * Provider-agnostic chrome that sits above whichever mapping library is active.
     *
     * Every backend BitMap supports (Leaflet, MapLibre, Mapbox, OpenLayers, ArcGIS,
     * Azure Maps, Cesium) has a different - and differently incomplete - story for
     * container resizing, scroll-jacking and keyboard escape. Implementing those once,
     * here, against the DOM the component itself renders means all seven behave the
     * same instead of inheriting each vendor's gaps.
     */
    export class BitMapChrome {
        private static _instances: { [id: string]: ChromeState } = {};

        /**
         * Whether the browser can give us a WebGL context of at least `requiredVersion` (1 or 2).
         * The GL-backed providers render a permanently blank canvas without one, so the component
         * checks this first and shows its unsupported state instead - and the version matters:
         * MapLibre 4 runs on WebGL 1 where Mapbox GL JS v3 refuses to start.
         */
        public static hasWebGl(requiredVersion: number): boolean {
            try {
                const required = requiredVersion >= 2 ? 2 : 1;
                const canvas = document.createElement('canvas');
                const gl2 = canvas.getContext('webgl2');
                const context = gl2 ?? (required === 2 ? null : canvas.getContext('webgl'));
                if (!context) return false;
                // Release the probe's context immediately. Browsers cap how many may be live at
                // once (roughly 8-16) and drop the least recently used one without warning, so a
                // probe that kept its context would eventually blank a real map to answer a
                // question about whether maps can be drawn at all.
                try { context.getExtension('WEBGL_lose_context')?.loseContext(); } catch { /* ignore */ }
                return true;
            } catch {
                return false;
            }
        }

        /** Whether the user asked for reduced motion, so camera moves can jump instead of fly. */
        public static prefersReducedMotion(): boolean {
            try {
                return globalThis.matchMedia?.('(prefers-reduced-motion: reduce)').matches === true;
            } catch {
                return false;
            }
        }

        /**
         * Resolves once the map container has entered (or is already near) the viewport.
         * Lets the component defer constructing a map - hundreds of KB of library plus a
         * burst of tile requests - until it can actually be seen.
         */
        public static waitForVisible(canvasId: string, element: HTMLElement | null | undefined, rootMargin: string): Promise<void> {
            const target = element ?? document.getElementById(canvasId);
            if (!target) return Promise.resolve();
            if (typeof IntersectionObserver !== 'function') return Promise.resolve();

            // A second wait for the same canvas supersedes the first - a re-render that re-entered
            // initialization must not leave the earlier observer running.
            BitMapChrome.cancelWaitForVisible(canvasId);

            return new Promise<void>(resolve => {
                let settled = false;
                const finish = () => {
                    if (settled) return;
                    settled = true;
                    observer.disconnect();
                    delete pendingVisibilityObservers[canvasId];
                    resolve();
                };
                const observer = new IntersectionObserver(entries => {
                    if (entries.some(e => e.isIntersecting)) finish();
                }, { rootMargin: rootMargin || '200px' });
                pendingVisibilityObservers[canvasId] = { observer, resolve: finish };
                observer.observe(target);
            });
        }

        /**
         * Stops a pending visibility wait and lets its promise settle, so a component disposed
         * while still below the fold does not leave an observer - and an awaiting .NET task -
         * alive for the life of the page.
         */
        public static cancelWaitForVisible(canvasId: string) {
            const pending = pendingVisibilityObservers[canvasId];
            if (!pending) return;
            delete pendingVisibilityObservers[canvasId];
            try { pending.observer.disconnect(); } catch { /* ignore */ }
            pending.resolve();
        }

        /**
         * Reads the browser's geolocation once. Returned to .NET so the component can pan
         * there; the browser's own permission prompt is the consent gate.
         */
        public static locate(enableHighAccuracy: boolean, timeoutMs: number, maximumAgeMs: number): Promise<{ lat: number, lng: number, accuracy: number }> {
            return new Promise((resolve, reject) => {
                if (!navigator.geolocation) {
                    reject(new Error('Geolocation is not available in this browser.'));
                    return;
                }
                navigator.geolocation.getCurrentPosition(
                    pos => resolve({ lat: pos.coords.latitude, lng: pos.coords.longitude, accuracy: pos.coords.accuracy }),
                    err => reject(new Error(err?.message || 'Geolocation request failed.')),
                    { enableHighAccuracy, timeout: timeoutMs, maximumAge: maximumAgeMs });
            });
        }

        /**
         * Takes the map's own container fullscreen - not the page - so the consumer's overlay
         * content and controls go with it.
         *
         * Must be reached from a real user gesture: browsers only honour the request inside the
         * transient activation window a click opens. A Blazor Server round-trip normally still
         * lands inside it, but a slow circuit can miss it, and the browser then simply refuses.
         */
        public static async requestFullscreen(id: string): Promise<boolean> {
            const s = BitMapChrome._instances[id];
            if (!s) return false;
            try {
                await s.root.requestFullscreen();
                return true;
            } catch {
                return false;
            }
        }

        public static async exitFullscreen(id: string): Promise<boolean> {
            const s = BitMapChrome._instances[id];
            if (!s || document.fullscreenElement !== s.root) return false;
            try {
                await document.exitFullscreen();
                return true;
            } catch {
                return false;
            }
        }

        public static isFullscreen(id: string): boolean {
            const s = BitMapChrome._instances[id];
            return !!s && document.fullscreenElement === s.root;
        }

        public static attach(id: string, canvasId: string, element: HTMLElement | null | undefined,
                             dotnetObj: DotNetObject | null | undefined, options: ChromeOptions) {
            BitMapChrome.detach(id);

            const canvas = element ?? document.getElementById(canvasId);
            if (!canvas) return;
            const root = (canvas.parentElement as HTMLElement) ?? canvas;

            const state: ChromeState = {
                options, root, canvas, dotnetObj,
                resizeObserver: null,
                resizeFrame: null,
                lastWidth: canvas.clientWidth,
                lastHeight: canvas.clientHeight,
                hintTimer: null,
                listeners: [],
                themeObserver: null,
                themeFrame: null,
                themeFingerprint: '',
                anchor: null,
                controls: null,
            };
            BitMapChrome._instances[id] = state;

            BitMapChrome._demoteProviderFocusTargets(state);
            BitMapChrome._applyAutoResize(id, state);
            BitMapChrome._applyCooperativeGestures(state);
            BitMapChrome._applyKeyboardNavigation(id, state);
            BitMapChrome._applyEscapeToExit(id, state);
            BitMapChrome._applyContextLossReporting(state);
            BitMapChrome._applyFullscreenReporting(id, state);
            BitMapChrome._applyThemeReporting(id, state);
            BitMapChrome._applyControlInsets(state);
        }

        /**
         * Pins an element to a geographic coordinate, following the map as it moves.
         *
         * This is what lets a popup's content stay Blazor-rendered. Handing that DOM to the
         * mapping library's own popup would move it out of the container Blazor patches by
         * position, and the next render of that region would corrupt or throw. So the element
         * stays exactly where Blazor put it and only its transform is driven from here - a
         * property Blazor never sets, and therefore never fights over.
         *
         * The position is recomputed per animation frame rather than per map event: a drag moves
         * the map continuously, and anything slower visibly lags behind the marker.
         */
        public static trackAnchor(id: string, elementId: string, lat: number, lng: number, autoPan: boolean = false, animate: boolean = false) {
            const s = BitMapChrome._instances[id];
            if (!s) return;

            // Re-anchoring the same popup (its marker moved) keeps a pan the open asked for and has not yet
            // made, but never arms a new one.
            const pendingPan = s.anchor?.elementId === elementId && s.anchor.autoPan === true;

            BitMapChrome.untrackAnchor(id);

            const anchor = {
                elementId,
                // Resolved inside the loop rather than here: .NET asks for the anchor as soon as
                // it has requested a re-render, and Blazor renders on its own schedule - so the
                // element usually does not exist yet at this point.
                element: null as HTMLElement | null,
                lat, lng,
                frame: null as number | null,
                deadline: Date.now() + 5_000,
                // Spent once, as the popup opens: panning on every frame would fight a user dragging it
                // away. Not on its first frame on screen, though - its content may not have laid out yet
                // (or grow once an image loads), so the size is watched until it settles, within a bound.
                autoPan: autoPan === true || pendingPan,
                animate: animate === true,
                panDeadline: null as number | null,
                panWidth: -1,
                panHeight: -1,
                panStableFrames: 0,
            };
            s.anchor = anchor;

            const provider = () => (globalThis as any).BitBlazorUI?.[s.options.jsObjectName];
            const step = () => {
                if (s.anchor !== anchor) return;

                if (!anchor.element) {
                    anchor.element = document.getElementById(elementId);
                    if (!anchor.element) {
                        // Give the render a bounded number of frames to land, then give up rather
                        // than spin forever over an element that is never coming.
                        if (Date.now() > anchor.deadline) { s.anchor = null; return; }
                        anchor.frame = requestAnimationFrame(step);
                        return;
                    }
                }

                let point: { x: number, y: number } | null = null;
                try { point = provider()?.project?.(id, anchor.lat, anchor.lng) ?? null; } catch { /* ignore */ }
                if (point) {
                    anchor.element.style.transform = `translate(${Math.round(point.x)}px, ${Math.round(point.y)}px)`;
                    anchor.element.style.visibility = '';
                    if (anchor.autoPan && BitMapChrome._popupSettled(anchor, anchor.element)) {
                        anchor.autoPan = false;
                        BitMapChrome._panIntoView(s, id, anchor.element, anchor.animate);
                    }
                } else {
                    // Off-screen, or behind the globe on a 3D provider. Hide rather than park it
                    // at a stale position, which would read as a popup for the wrong place.
                    anchor.element.style.visibility = 'hidden';
                }
                anchor.frame = requestAnimationFrame(step);
            };
            step();
        }

        /**
         * Applies a change of several markers to a provider in the one call it arrives in: the stale ones removed, the
         * others added or updated in place, each by the provider's own removeMarker / addMarker - so a provider an app
         * wrote takes part without a method of its own for it. One the provider throws on leaves the rest applied, and
         * is handed back as its id followed by the error's message.
         */
        public static async applyMarkers(jsObjectName: string, id: string, staleIds: string[], markerIds: string[], markers: any[]): Promise<string[]> {
            const provider = (globalThis as any).BitBlazorUI?.[jsObjectName];
            if (!provider) throw new Error(`BitBlazorUI.${jsObjectName} is not defined.`);

            const refused: string[] = [];
            const apply = async (markerId: string, change: () => any) => {
                try { await change(); }
                catch (e) { refused.push(markerId, String((e as any)?.message ?? e)); }
            };
            // Started together rather than one after the other's promise, so the whole set lands before the next paint.
            await Promise.all([
                ...staleIds.map(markerId => apply(markerId, () => provider.removeMarker(id, markerId))),
                ...markerIds.map((markerId, i) => apply(markerId, () => provider.addMarker(id, markerId, markers[i]))),
            ]);
            return refused;
        }

        public static untrackAnchor(id: string) {
            const s = BitMapChrome._instances[id];
            if (!s?.anchor) return;
            if (s.anchor.frame !== null) cancelAnimationFrame(s.anchor.frame);
            s.anchor = null;
        }

        public static detach(id: string) {
            const s = BitMapChrome._instances[id];
            if (!s) return;
            BitMapChrome.untrackAnchor(id);
            if (s.resizeObserver) { try { s.resizeObserver.disconnect(); } catch { /* ignore */ } }
            if (s.resizeFrame !== null) cancelAnimationFrame(s.resizeFrame);
            if (s.hintTimer) clearTimeout(s.hintTimer);
            if (s.themeObserver) { try { s.themeObserver.disconnect(); } catch { /* ignore */ } }
            if (s.themeFrame !== null) cancelAnimationFrame(s.themeFrame);
            BitMapChrome._releaseControlInsets(s);
            for (const l of s.listeners) {
                try { l.target.removeEventListener(l.type, l.handler, l.capture); } catch { /* ignore */ }
            }
            s.dotnetObj = null;
            delete BitMapChrome._instances[id];
        }

        // ---- helpers ----

        /**
         * Whether the anchored popup has stopped changing size: the same nonzero size for a few frames
         * in a row, or the settling window has run out - in which case the pan goes ahead with the size
         * last seen rather than waiting on content that keeps changing.
         */
        private static _popupSettled(anchor: NonNullable<ChromeState['anchor']>, anchorElement: HTMLElement) {
            const popup = (anchorElement.firstElementChild as HTMLElement | null) ?? anchorElement;
            const box = popup.getBoundingClientRect();
            const now = Date.now();
            anchor.panDeadline ??= now + 500;

            if (box.width === anchor.panWidth && box.height === anchor.panHeight && (box.width > 0 || box.height > 0)) {
                anchor.panStableFrames++;
            } else {
                anchor.panWidth = box.width;
                anchor.panHeight = box.height;
                anchor.panStableFrames = 0;
            }

            return anchor.panStableFrames >= 3 || now >= anchor.panDeadline;
        }

        /**
         * Pans the map just enough to bring a popup inside the container, with a small margin - what
         * Leaflet's autoPan does for its own popups, done here so the Blazor-rendered popup gets it on
         * every provider. When the popup is larger than the map its top-start corner wins, which is
         * where its title and close button are.
         */
        private static _panIntoView(s: ChromeState, id: string, anchorElement: HTMLElement, animate: boolean) {
            const popup = (anchorElement.firstElementChild as HTMLElement | null) ?? anchorElement;
            const box = popup.getBoundingClientRect();
            // The canvas fills the root's padding box, which is also what the anchor is placed in, so a border the
            // app gives the map is outside the frame rather than counted as room the popup can sit under.
            const frame = s.canvas.getBoundingClientRect();
            if (box.width === 0 && box.height === 0) return;

            const margin = 8;
            const rtl = s.options.explicitRtl ?? Utils.isRtl(s.root);
            const overLeft = frame.left + margin - box.left;
            const overRight = box.right - (frame.right - margin);
            const overTop = frame.top + margin - box.top;
            const overBottom = box.bottom - (frame.bottom - margin);

            // A positive offset moves the content left / up, so the view travels toward the overflow.
            let dx = 0;
            if (rtl) dx = overRight > 0 ? overRight : (overLeft > 0 ? -overLeft : 0);
            else dx = overLeft > 0 ? -overLeft : (overRight > 0 ? overRight : 0);
            const dy = overTop > 0 ? -overTop : (overBottom > 0 ? overBottom : 0);
            if (dx === 0 && dy === 0) return;

            try { (globalThis as any).BitBlazorUI?.[s.options.jsObjectName]?.panBy?.(id, Math.round(dx), Math.round(dy), animate); } catch { /* ignore */ }
        }

        private static _listen(s: ChromeState, target: EventTarget, type: string, handler: any, options?: AddEventListenerOptions) {
            target.addEventListener(type, handler, options);
            s.listeners.push({ target, type, handler, capture: options?.capture === true });
        }

        /**
         * A CSS-only container resize never fires `window.resize`, so a map in a flex/grid
         * panel silently keeps a stale canvas. ResizeObserver catches those, and it also
         * catches the classic 0x0 case: a map inside a hidden tab initializes at zero size
         * and stays grey until something tells it to re-measure.
         */
        private static _applyAutoResize(id: string, s: ChromeState) {
            if (!s.options.autoResize || typeof ResizeObserver !== 'function') return;

            const observer = new ResizeObserver(() => {
                // Coalesce into a frame: a drag-resize fires the observer continuously, and
                // each notification would otherwise trigger a full map re-layout.
                if (s.resizeFrame !== null) return;
                s.resizeFrame = requestAnimationFrame(() => {
                    s.resizeFrame = null;
                    const width = s.canvas.clientWidth;
                    const height = s.canvas.clientHeight;
                    if (width === s.lastWidth && height === s.lastHeight) return;
                    s.lastWidth = width;
                    s.lastHeight = height;
                    if (width <= 0 || height <= 0) return;
                    const provider = (globalThis as any).BitBlazorUI?.[s.options.jsObjectName];
                    try { provider?.invalidateSize?.(id); } catch { /* ignore */ }
                });
            });
            try { observer.observe(s.root); } catch { /* ignore */ }
            s.resizeObserver = observer;
        }

        /**
         * Cooperative gestures: an embedded map inside a scrolling page must not swallow
         * the page scroll. A bare wheel gesture is stopped before the mapping library sees
         * it (capture phase) and the page keeps scrolling; ctrl/meta + wheel is let through
         * so zooming is still one gesture away. Touch mirrors it: one finger scrolls the
         * page, two fingers pan the map.
         */
        private static _applyCooperativeGestures(s: ChromeState) {
            if (!s.options.cooperativeGestures) return;

            const wheel = (e: WheelEvent) => {
                if (e.ctrlKey || e.metaKey) {
                    BitMapChrome._hideHint(s);
                    return;
                }
                // stopPropagation only - NOT preventDefault - so the page still scrolls.
                e.stopPropagation();
                BitMapChrome._showHint(s, s.options.wheelHint);
            };
            // Listen on the PARENT, in the capture phase. Registering on the canvas itself would
            // not work: at the event target the capture flag is ignored and listeners run in
            // registration order, and the mapping library registered its own during init - before
            // this ran. Capturing one level up is what actually gets us there first.
            // `passive: false` is required because a wheel listener the browser assumes is passive
            // cannot reliably interfere with the gesture.
            BitMapChrome._listen(s, s.root, 'wheel', wheel, { capture: true, passive: false });

            const touchMove = (e: TouchEvent) => {
                if (e.touches.length > 1) {
                    BitMapChrome._hideHint(s);
                    return;
                }
                e.stopPropagation();
                BitMapChrome._showHint(s, s.options.touchHint);
            };
            BitMapChrome._listen(s, s.root, 'touchmove', touchMove, { capture: true, passive: false });

            const touchEnd = () => BitMapChrome._hideHint(s);
            BitMapChrome._listen(s, s.root, 'touchend', touchEnd, { capture: true });

            const leave = () => BitMapChrome._hideHint(s);
            BitMapChrome._listen(s, s.root, 'mouseleave', leave, { capture: true });
        }

        private static _showHint(s: ChromeState, text: string | null) {
            if (!s.options.hintId || !text) return;
            const hint = document.getElementById(s.options.hintId);
            if (!hint) return;
            const textNode = s.options.hintTextId ? document.getElementById(s.options.hintTextId) : null;
            if (textNode && textNode.textContent !== text) textNode.textContent = text;
            hint.classList.add('bit-map-gesture-hint-vis');
            clearTimeout(s.hintTimer);
            s.hintTimer = setTimeout(() => BitMapChrome._hideHint(s), 1500);
        }

        private static _hideHint(s: ChromeState) {
            if (!s.options.hintId) return;
            clearTimeout(s.hintTimer);
            s.hintTimer = null;
            document.getElementById(s.options.hintId)?.classList.remove('bit-map-gesture-hint-vis');
        }

        /**
         * The focusable surfaces some libraries put inside the container of their own: MapLibre's and
         * Mapbox's canvas (a second region called "Map"), ArcGIS' view surface (role="application"),
         * Azure Maps' canvas. Each is a second tab stop nested in the canvas, which is already the
         * labelled, focusable map - so they lose the tab stop and the duplicate semantics, and the
         * keyboard handler below does their job on the canvas instead. Without a tabindex a click no
         * longer focuses them either, so the focus always lands on the canvas, wherever it came from.
         */
        private static _demoteProviderFocusTargets(s: ChromeState) {
            const surfaces = s.canvas.querySelectorAll('.maplibregl-canvas, .mapboxgl-canvas, .esri-view-surface, .atlas-map-canvas');
            surfaces.forEach(el => {
                el.removeAttribute('tabindex');
                el.removeAttribute('role');
                el.removeAttribute('aria-label');
            });
        }

        /**
         * Arrow keys pan and plus/minus zoom while the canvas itself has the focus - on every backend.
         * Leaflet does it itself (handlesCanvasKeyboard). OpenLayers listens on the canvas too and marks
         * the keys it handles, so a key whose default is prevented is left alone - this is registered
         * after it, so on the same element it runs second - and the keys it does not handle (Shift and
         * an arrow, '=') still work. The others listen on an inner surface the focus never reaches (see
         * _demoteProviderFocusTargets) or, like Cesium, have no keyboard at all.
         */
        private static _applyKeyboardNavigation(id: string, s: ChromeState) {
            if (!s.options.keyboardNavigation) return;
            if ((globalThis as any).BitBlazorUI?.[s.options.jsObjectName]?.handlesCanvasKeyboard === true) return;
            const keydown = (e: KeyboardEvent) => {
                if (e.defaultPrevented || e.target !== s.canvas) return;
                if (e.altKey || e.ctrlKey || e.metaKey) return;

                // The same steps the libraries use: 100px a press, and Shift for three times as far. Zoom is a
                // level a press either way - on most layouts '+' (and '_') can only be typed with Shift held.
                const step = e.shiftKey ? 300 : 100;
                let dx = 0, dy = 0, zoom = 0;
                switch (e.key) {
                    case 'ArrowLeft': case 'Left': dx = -step; break;
                    case 'ArrowRight': case 'Right': dx = step; break;
                    case 'ArrowUp': case 'Up': dy = -step; break;
                    case 'ArrowDown': case 'Down': dy = step; break;
                    case '+': case '=': case 'Add': zoom = 1; break;
                    case '-': case '_': case 'Subtract': zoom = -1; break;
                    default: return;
                }
                // Keeps the page from scrolling, and tells anything listening after this that the key is spent.
                e.preventDefault();

                const animate = !(s.options.respectReducedMotion && BitMapChrome.prefersReducedMotion());
                const provider = (globalThis as any).BitBlazorUI?.[s.options.jsObjectName];
                try {
                    if (zoom !== 0) provider?.zoomBy?.(id, zoom, animate);
                    else provider?.panBy?.(id, dx, dy, animate);
                } catch { /* ignore */ }
            };
            BitMapChrome._listen(s, s.canvas, 'keydown', keydown);
        }

        /**
         * WCAG 2.1.2 (No Keyboard Trap): a focused map consumes the arrow keys, so there
         * has to be a documented way out that is not "keep pressing Tab past every marker".
         * Escape returns focus to the document flow.
         *
         * Escape dismisses the innermost thing first, though: while one of the provider's own marker
         * popups is open, the first press closes it and the second leaves the map. Only Leaflet does
         * that by itself, and the capture below would keep the key from it - so it is done here, for
         * every provider, and with or without EscapeToExit.
         */
        private static _applyEscapeToExit(id: string, s: ChromeState) {
            const keydown = (e: KeyboardEvent) => {
                if (e.key !== 'Escape') return;
                // Stopping propagation during the CAPTURE phase keeps the event from reaching the
                // target at all, so anything inside the map that handles Escape itself - the
                // marker popup dialog, whatever the consumer rendered into the overlay - would
                // never see it, and Blazor's delegated listener never fires. Those parts are not
                // the keyboard trap this exists for: focus there is already out of the canvas.
                const target = e.target;
                if (target instanceof Element && target.closest('.bit-map-popup, .bit-map-overlay')) return;

                let closed = false;
                try { closed = (globalThis as any).BitBlazorUI?.[s.options.jsObjectName]?.closeMarkerPopup?.(id) === true; } catch { /* ignore */ }
                if (closed) {
                    e.stopPropagation();
                    e.preventDefault();
                    // Focus inside the popup - its close button, a link - went with it, and would
                    // otherwise drop to the body. The canvas is where the popup was opened from.
                    if (!s.root.contains(document.activeElement)) {
                        try { s.canvas.focus({ preventScroll: true }); } catch { /* ignore */ }
                    }
                    return;
                }

                if (!s.options.escapeToExit) return;
                e.stopPropagation();
                try {
                    // Focus may be on any focusable descendant - a marker button, a provider's own
                    // control - not only the canvas, so blur whatever inside the map actually holds
                    // it. Otherwise Escape leaves the user exactly where the trap was.
                    const active = document.activeElement;
                    if (active instanceof HTMLElement && s.root.contains(active)) active.blur();
                    else s.canvas.blur();
                } catch { /* ignore */ }
            };
            // Same reasoning as the gesture listeners: capture on the parent, so a provider that
            // binds Escape for its own purposes cannot consume it first.
            BitMapChrome._listen(s, s.root, 'keydown', keydown, { capture: true });
        }

        /**
         * Reports entering and leaving fullscreen, including the routes that never go through our
         * own API - the Escape key, the browser's own control, or another element taking over.
         */
        private static _applyFullscreenReporting(id: string, s: ChromeState) {
            const onChange = () => {
                const isFullscreen = document.fullscreenElement === s.root;
                // The container just changed size by a large factor, and only ResizeObserver would
                // otherwise catch it - which AutoResize may have turned off.
                const provider = (globalThis as any).BitBlazorUI?.[s.options.jsObjectName];
                try { provider?.invalidateSize?.(id); } catch { /* ignore */ }
                s.dotnetObj?.invokeMethodAsync('OnFullscreenChanged', isFullscreen);
            };
            // fullscreenchange fires on the document, not on the element that went fullscreen.
            BitMapChrome._listen(s, document, 'fullscreenchange', onChange);
        }

        /**
         * Reports a theme or color-scheme switch that changed the colors the map paints its pins and shapes in.
         * Those are images and provider styles, resolved once as each is added, so no stylesheet repaints
         * them - .NET draws the ones that follow the theme again. A preset is switched on the root element
         * (an attribute, a class, an inline style) and a scheme can follow the system's, so those are what
         * is watched; the colors read off the probe are what decide whether anything actually changed.
         */
        private static _applyThemeReporting(id: string, s: ChromeState) {
            const fingerprint = () => {
                const probe = BitMapHelpers.probe(id);
                if (!probe) return '';
                try {
                    const style = getComputedStyle(probe);
                    return [style.fill, style.stroke, style.color, style.backgroundColor, style.borderTopColor,
                            document.documentElement.getAttribute('bit-theme') ?? ''].join('|');
                } catch {
                    return '';
                }
            };
            s.themeFingerprint = fingerprint();

            const check = () => {
                if (s.themeFrame !== null) return;
                // After the frame, when every mutation of one switch has landed and the styles have been
                // recomputed, so a switch is reported once.
                s.themeFrame = requestAnimationFrame(() => {
                    s.themeFrame = null;
                    const next = fingerprint();
                    if (!next || next === s.themeFingerprint) return;
                    s.themeFingerprint = next;
                    s.dotnetObj?.invokeMethodAsync('OnThemeChanged');
                });
            };

            try {
                s.themeObserver = new MutationObserver(check);
                s.themeObserver.observe(document.documentElement, { attributes: true });
                if (document.body) s.themeObserver.observe(document.body, { attributes: true });
            } catch { /* ignore */ }
            try {
                const scheme = globalThis.matchMedia?.('(prefers-color-scheme: dark)');
                if (scheme) BitMapChrome._listen(s, scheme, 'change', check);
            } catch { /* ignore */ }
        }

        /**
         * The overlay lays ChildContent out from its top-start corner, which is where most providers draw their zoom
         * buttons, and the provider's controls and attribution draw above the overlay - so a child left there would sit
         * under them. The room the controls take in each top corner is measured here and handed to the stylesheet
         * (--bit-map-ctl-tl / -tr, on the root), which starts the children below the controls of the corner on their
         * start side. Measured rather than known: which corner a control takes, and how much of it, differs by provider,
         * by its options and by the theme, and changes as a control is switched on or off or its attribution grows.
         */
        private static _applyControlInsets(s: ChromeState) {
            if (!s.options.overlay) return;

            const controls: NonNullable<ChromeState['controls']> = { mutationObserver: null, resizeObserver: null, observed: new Set(), frame: null };
            s.controls = controls;

            const schedule = () => {
                if (s.controls !== controls || controls.frame !== null) return;
                controls.frame = requestAnimationFrame(() => {
                    controls.frame = null;
                    if (s.controls === controls) BitMapChrome._measureControls(s, controls);
                });
            };

            // A control resizing in place (a font landing, an attribution growing) and the map itself resizing - which
            // moves its controls between halves - show as resizes.
            if (typeof ResizeObserver === 'function') {
                controls.resizeObserver = new ResizeObserver(schedule);
                try { controls.resizeObserver.observe(s.root); } catch { /* ignore */ }
            }

            // A control added or removed (a sync switching ZoomControl), or one changing state through its classes (an
            // attribution expanding), shows as a mutation inside the provider's controls - the rest of the canvas churns
            // with every tile and marker, and is let by. So does a render of Blazor's writing the root's style attribute
            // again, which drops the measures set on it.
            try {
                controls.mutationObserver = new MutationObserver(records => {
                    for (const r of records) {
                        if (r.target === s.root) { schedule(); return; }
                        const el = r.target instanceof Element ? r.target : r.target.parentElement;
                        if (el?.closest(mapControlScopes)) { schedule(); return; }
                    }
                });
                controls.mutationObserver.observe(s.canvas, { childList: true, subtree: true, characterData: true, attributes: true, attributeFilter: ['class'] });
                controls.mutationObserver.observe(s.root, { attributes: true, attributeFilter: ['style'] });
            } catch { /* ignore */ }

            BitMapChrome._measureControls(s, controls);
        }

        /**
         * The room the visible controls in the top half of the map take below its top edge, on either side of its middle,
         * written to the root as --bit-map-ctl-tl / -tr (and taken off it while there is none). A control spanning the
         * middle takes room on both sides.
         */
        private static _measureControls(s: ChromeState, controls: NonNullable<ChromeState['controls']>) {
            const frame = s.canvas.getBoundingClientRect();
            if (frame.width <= 0 || frame.height <= 0) return;

            const middle = frame.left + frame.width / 2;
            const found = new Set<Element>();
            let left = 0, right = 0;
            s.canvas.querySelectorAll(mapControls).forEach(el => {
                found.add(el);
                const box = el.getBoundingClientRect();
                if (box.width <= 0 || box.height <= 0 || box.top >= frame.top + frame.height / 2) return;
                // OpenLayers keeps its rotate button in place while the map is not rotated, only hidden.
                if (getComputedStyle(el).visibility === 'hidden') return;
                const room = box.bottom - frame.top;
                if (box.left < middle) left = Math.max(left, room);
                if (box.right > middle) right = Math.max(right, room);
            });

            // Each control is watched for a change of size from the first measure it is found in, and let go of once it
            // is gone; a control watched already is not observed again, which would report it again and measure forever.
            const resizes = controls.resizeObserver;
            if (resizes) {
                for (const el of controls.observed) {
                    if (found.has(el)) continue;
                    try { resizes.unobserve(el); } catch { /* ignore */ }
                    controls.observed.delete(el);
                }
                for (const el of found) {
                    if (controls.observed.has(el)) continue;
                    try { resizes.observe(el); } catch { /* ignore */ }
                    controls.observed.add(el);
                }
            }

            BitMapChrome._setControlInset(s.root, '--bit-map-ctl-tl', left);
            BitMapChrome._setControlInset(s.root, '--bit-map-ctl-tr', right);
        }

        /** Writes a measure only when it changed, since every write of the root's style is a mutation watched above. */
        private static _setControlInset(root: HTMLElement, name: string, room: number) {
            const value = room > 0 ? `${Math.ceil(room)}px` : '';
            if (root.style.getPropertyValue(name) === value) return;
            if (value) root.style.setProperty(name, value);
            else root.style.removeProperty(name);
        }

        private static _releaseControlInsets(s: ChromeState) {
            const controls = s.controls;
            if (!controls) return;
            s.controls = null;
            if (controls.mutationObserver) { try { controls.mutationObserver.disconnect(); } catch { /* ignore */ } }
            if (controls.resizeObserver) { try { controls.resizeObserver.disconnect(); } catch { /* ignore */ } }
            if (controls.frame !== null) cancelAnimationFrame(controls.frame);
            // The controls measured are the ones of the provider that is going: a new attach measures its own.
            s.root.style.removeProperty('--bit-map-ctl-tl');
            s.root.style.removeProperty('--bit-map-ctl-tr');
        }

        /**
         * Browsers cap the number of simultaneous WebGL contexts (roughly 8-16), and the
         * least-recently-used one is dropped silently when the cap is hit - a map simply
         * goes black with no error. Reporting the loss lets the component show its error
         * state, and the restore lets it recover instead of staying blank.
         */
        private static _applyContextLossReporting(s: ChromeState) {
            const lost = (e: Event) => {
                // Calling preventDefault is what makes a restore possible at all.
                e.preventDefault();
                s.dotnetObj?.invokeMethodAsync('OnRenderContextLost');
            };
            const restored = () => s.dotnetObj?.invokeMethodAsync('OnRenderContextRestored');
            // The GL canvas is created by the provider inside our container, so listen on
            // the container in the capture phase - the events do not bubble.
            BitMapChrome._listen(s, s.canvas, 'webglcontextlost', lost, { capture: true });
            BitMapChrome._listen(s, s.canvas, 'webglcontextrestored', restored, { capture: true });
        }
    }
}

// bit-lazy: teardown BitMapChrome.detach
