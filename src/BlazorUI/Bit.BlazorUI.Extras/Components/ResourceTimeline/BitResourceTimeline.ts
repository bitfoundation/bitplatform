namespace BitBlazorUI {
    // The interop surface of the BitResourceTimeline: one engine per component, kept by the component's id. The engine
    // (BitResourceTimelineEngine.ts) holds all the behavior of the timeline and paints through the renderer its options
    // name; this file wires the two together, feeds the engine the theme in force on the component, and is the one script
    // the component calls into, which is what keeps the engine and the renderers in an app that uses the component.
    export class ResourceTimeline {
        private static _instances = new Map<string, ResourceTimelineInstance>();

        public static setup(id: string, viewport: HTMLElement, dotnetObj: DotNetObject, options: any, strings: any, disabled: boolean) {
            ResourceTimeline.dispose(id);

            if (!viewport) return null;

            const instance = new ResourceTimelineInstance(viewport, dotnetObj, options, strings, disabled);
            ResourceTimeline._instances.set(id, instance);

            return instance.engine.getLayout();
        }

        public static setOptions(id: string, options: any, strings: any, disabled: boolean) {
            const instance = ResourceTimeline._instances.get(id);
            if (!instance) return null;

            instance.setOptions(options, strings, disabled);

            return instance.engine.getLayout();
        }

        public static enableResourceTemplate(id: string, overlayInner: HTMLElement) {
            ResourceTimeline._instances.get(id)?.engine.enableResourceTemplate(overlayInner);
        }

        public static disableResourceTemplate(id: string) {
            ResourceTimeline._instances.get(id)?.engine.disableResourceTemplate();
        }

        public static setViewReports(id: string, enabled: boolean) {
            ResourceTimeline._instances.get(id)?.engine.setViewReports(enabled);
        }

        public static enableTooltipTemplate(id: string) {
            ResourceTimeline._instances.get(id)?.engine.enableTooltipTemplate();
        }

        public static disableTooltipTemplate(id: string) {
            ResourceTimeline._instances.get(id)?.engine.disableTooltipTemplate();
        }

        // Places the overlay of the TooltipTemplate, rendered at the pointer, the way the built-in tooltip places itself
        // (ResourceTimelineTooltip.place): beside the pointer, flipped to its other side where it would overflow the
        // viewport, and kept within it. The gap from the pointer is the translate of its stylesheet (.bit-rtm-tov), or
        // whatever an app's style puts there instead, so it is read rather than assumed; and the box is measured as it
        // is laid out, so a containing block other than the viewport (a transformed ancestor) is accounted for as well.
        public static placeTooltipOverlay(id: string, overlay: HTMLElement, clientX: number, clientY: number) {
            if (!ResourceTimeline._instances.has(id) || !overlay || !overlay.isConnected) return;

            const style = overlay.style;
            style.left = clientX + 'px';
            style.top = clientY + 'px';

            let gapX = 0;
            let gapY = 0;
            try {
                const transform = getComputedStyle(overlay).transform;
                if (transform && transform !== 'none') {
                    const matrix = new DOMMatrixReadOnly(transform);
                    gapX = matrix.m41;
                    gapY = matrix.m42;
                }
            } catch { /* an unparsable transform: placed without a gap */ }

            // How far from where its left and top ask for it the overlay is drawn: the translate, plus the offset of its
            // containing block.
            const rect = overlay.getBoundingClientRect();
            const shiftX = rect.left - clientX;
            const shiftY = rect.top - clientY;

            const { left, top } = ResourceTimelineTooltip.place(rect.width, rect.height, clientX, clientY, gapX, gapY);
            style.left = (left - shiftX) + 'px';
            style.top = (top - shiftY) + 'px';
        }

        public static setData(id: string, resources: any[], start: number, end: number, allocations: any[]) {
            ResourceTimeline._instances.get(id)?.engine.setData(resources, start, end, allocations);
        }

        public static clearData(id: string) {
            ResourceTimeline._instances.get(id)?.engine.clearData();
        }

        public static beginData(id: string, resources: any[], start: number, end: number, expectedCount: number) {
            ResourceTimeline._instances.get(id)?.engine.beginData(resources, start, end, expectedCount);
        }

        public static appendAllocations(id: string, allocations: any[]) {
            ResourceTimeline._instances.get(id)?.engine.appendAllocations(allocations);
        }

        public static endData(id: string) {
            ResourceTimeline._instances.get(id)?.engine.endData();
        }

        public static beginWindowed(id: string, resources: any[], start: number, end: number, session: number) {
            ResourceTimeline._instances.get(id)?.engine.beginWindowed(resources, start, end, session);
        }

        public static getVisibleWindow(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.getVisibleWindow() : null;
        }

        public static applyAllocationWindow(id: string, requestId: number, allocations: any[], start: number, end: number, session: number) {
            ResourceTimeline._instances.get(id)?.engine.applyAllocationWindow(requestId, allocations, start, end, session);
        }

        // Resolves once the engine has painted the frame of what it was last given, so the loading overlay of the
        // component goes away with the bars on screen.
        public static whenRendered(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.whenRendered() : Promise.resolve();
        }

        public static upsertAllocations(id: string, allocations: any[]) {
            ResourceTimeline._instances.get(id)?.engine.upsertAllocations(allocations);
        }

        public static removeAllocations(id: string, ids: string[]) {
            ResourceTimeline._instances.get(id)?.engine.removeAllocations(ids);
        }

        public static clearSelection(id: string) {
            ResourceTimeline._instances.get(id)?.engine.clearSelection();
        }

        public static selectBars(id: string, ids: string[], additive: boolean) {
            ResourceTimeline._instances.get(id)?.engine.selectBars(ids, additive);
        }

        public static scrollToAllocation(id: string, allocationId: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? !!instance.engine.scrollToAllocation(allocationId) : false;
        }

        public static scrollToResource(id: string, resourceId: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? !!instance.engine.scrollToResource(resourceId) : false;
        }

        public static getSelectedBarIds(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.getSelectedBarIds() : [];
        }

        public static goToNow(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? !!instance.engine.goToNow() : false;
        }

        public static scrollToTime(id: string, time: number) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? !!instance.engine.scrollToTime(time) : false;
        }

        public static panByDays(id: string, days: number, panToDayStart: boolean | null) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? !!instance.engine.panByDays(days, panToDayStart) : false;
        }

        public static zoomIn(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.zoomIn() : 0;
        }

        public static zoomOut(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.zoomOut() : 0;
        }

        public static zoomToDays(id: string, days: number) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.zoomToDays(days) : 0;
        }

        public static setPixelsPerHour(id: string, pixelsPerHour: number | null) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.setPixelsPerHour(pixelsPerHour) : 0;
        }

        public static resetZoom(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.resetZoom() : 0;
        }

        public static getPixelsPerHour(id: string) {
            const instance = ResourceTimeline._instances.get(id);

            return instance ? instance.engine.getPixelsPerHour() : 0;
        }

        public static toggleGroup(id: string, resourceId: string) {
            ResourceTimeline._instances.get(id)?.engine.toggleGroup(resourceId);
        }

        public static dispose(id: string) {
            const instance = ResourceTimeline._instances.get(id);
            if (!instance) return;

            ResourceTimeline._instances.delete(id);
            instance.dispose();
        }
    }

    // The theme colors the engine reads, by the key of its colors option, and the private variable of the stylesheet
    // (BitResourceTimeline.scss) each one is resolved from - the public --bit-ResourceTimeline-* variable, or the theme
    // token it falls back to.
    const THEME_COLORS: [string, string][] = [
        ['contentBg', '--bit-rtm-thm-content-bg'],
        ['axisBg', '--bit-rtm-thm-axis-bg'],
        ['axisBorder', '--bit-rtm-thm-axis-border'],
        ['tick', '--bit-rtm-thm-tick'],
        ['label', '--bit-rtm-thm-label'],
        ['localHourLabel', '--bit-rtm-thm-local-hour-label'],
        ['utcHourLabel', '--bit-rtm-thm-utc-hour-label'],
        ['dateLabel', '--bit-rtm-thm-date-label'],
        ['grid', '--bit-rtm-thm-grid'],
        ['bar', '--bit-rtm-thm-bar'],
        ['barSelected', '--bit-rtm-thm-bar-selected'],
        ['barSelectedBorder', '--bit-rtm-thm-bar-selected-border'],
        ['barLabel', '--bit-rtm-thm-bar-label'],
        ['now', '--bit-rtm-thm-now'],
        ['selectionFill', '--bit-rtm-thm-selection-fill'],
        ['selectionBorder', '--bit-rtm-thm-selection-border'],
        ['focus', '--bit-rtm-thm-focus'],
        ['tooltipBg', '--bit-rtm-thm-tooltip-bg'],
        ['tooltipText', '--bit-rtm-thm-tooltip-text'],
        ['nonWorking', '--bit-rtm-thm-non-working'],
    ];

    // The fallbacks a theme color is probed with (see ResourceTimelineInstance.resolveColor), written the way the browser
    // computes them, so a variable that resolves to none is recognized by its value coming back as one of them.
    const UNRESOLVED_COLORS = ['rgb(1, 2, 3)', 'rgb(3, 2, 1)'];

    // The strings of the component that only its markup uses (BitResourceTimelineStrings), left out of the ones handed
    // to the engine, which warns about a string it does not know.
    const MARKUP_STRINGS = ['ariaLabel', 'roleDescription', 'loading', 'expandGroupFormat', 'collapseGroupFormat'];

    // The attributes of the root and its ancestors a theme is switched through: a class or an inline style carrying
    // variables, the bit-theme scope (and the bit-theme-overlay of an inline theme), the theme-scoping data-*theme /
    // -scheme / -mode ones. Any other attribute (an aria-expanded, a data-state) changes no color, so its mutations are
    // not worth a read of the theme.
    const THEME_ATTRIBUTE = /^(class|style|bit-theme|bit-theme-overlay|data-.*(theme|scheme|mode))$/;

    class ResourceTimelineInstance {
        public engine: ResourceTimelineEngine;

        private _root: HTMLElement;
        private _probe: HTMLElement | null = null;
        private _themeFingerprint = '';
        private _themeFrame: number | null = null;
        private _themeObserver: MutationObserver | null = null;
        private _themeChain: Element[] = [];
        private _styleObserver: MutationObserver | null = null;
        private _schemeQuery: MediaQueryList | null = null;
        private _onThemeChange: () => void;
        private _onStyleLoad: (e: Event) => void;

        constructor(viewport: HTMLElement, dotnetObj: DotNetObject, options: any, strings: any, disabled: boolean) {
            this._root = viewport.parentElement || viewport;

            const registry: ResourceTimelineRendererRegistry = {
                canvas: ResourceTimelineCanvasRenderer,
                svg: ResourceTimelineSvgRenderer,
                html: ResourceTimelineHtmlRenderer
            };

            this.engine = new ResourceTimelineEngine(viewport, dotnetObj, ResourceTimelineInstance.engineOptions(options, strings, disabled), registry);

            this.engine.fontResolver = font => this.resolveFont(font);

            this._onThemeChange = () => this.scheduleThemeCheck();
            this._onStyleLoad = (e: Event) => {
                if (ResourceTimelineInstance.isStyleNode(e.target as Node | null)) this.scheduleThemeCheck();
            };

            // Read before the first frame (no data has arrived yet), so the timeline never paints in the built-in colors
            // first and in the theme's a frame later.
            this.applyTheme(true);
            this.watchTheme();
        }

        public setOptions(options: any, strings: any, disabled: boolean) {
            this.engine.setOptions(ResourceTimelineInstance.engineOptions(options, strings, disabled));

            // A root taken out of the page and put back in a later task was not seen arriving (see watchTheme): the
            // ancestors it has now are watched from here on.
            if (this.themeChainChanged()) this.observeThemeChain();

            // The colors are read again with the options, which covers what no observer sees (a rule inserted through the
            // CSSOM, an adopted stylesheet).
            this.applyTheme(false);
        }

        public dispose() {
            if (this._themeFrame !== null) {
                cancelAnimationFrame(this._themeFrame);
                this._themeFrame = null;
            }

            this._themeObserver?.disconnect();
            this._themeObserver = null;
            this._themeChain = [];

            this._styleObserver?.disconnect();
            this._styleObserver = null;
            document.removeEventListener('load', this._onStyleLoad, true);
            window.removeEventListener('resize', this._onThemeChange);

            if (this._schemeQuery) {
                try {
                    this._schemeQuery.removeEventListener('change', this._onThemeChange);
                } catch { /* an engine without the EventTarget form of MediaQueryList */ }
                this._schemeQuery = null;
            }

            this._probe?.remove();
            this._probe = null;

            this.engine.dispose();
        }

        // The options as the engine takes them: the Options of the component, its strings (less the ones its markup
        // uses) and its disabled state, in one object.
        private static engineOptions(options: any, strings: any, disabled: boolean) {
            const result: any = { ...(options || {}) };

            if (strings) {
                const engineStrings: any = {};
                for (const key of Object.keys(strings)) {
                    if (MARKUP_STRINGS.indexOf(key) < 0) {
                        engineStrings[key] = strings[key];
                    }
                }
                result.strings = engineStrings;
            }

            result.disabled = !!disabled;

            return result;
        }

        private applyTheme(force: boolean) {
            const theme = this.readTheme();
            if (!theme) return;

            // The fonts of the options are resolved in the page as the theme is, and may hold variables of it.
            const fingerprint = ResourceTimelineInstance.fingerprint(theme) + '|' + this.engine.resolvedFonts();
            if (!force && fingerprint === this._themeFingerprint) return;

            this._themeFingerprint = fingerprint;
            this.engine.setTheme(theme);
        }

        // The theme colors and font family in force on the root of the component, resolved by the browser the way the
        // page itself resolves them.
        private readTheme(): ResourceTimelineTheme | null {
            const probe = this.ensureProbe();
            if (!probe) return null;

            const colors: { [key: string]: string } = {};

            try {
                for (const [key, variable] of THEME_COLORS) {
                    const value = ResourceTimelineInstance.resolveColor(probe, variable);

                    if (value) {
                        colors[key] = value;
                    }
                }

                const fontFamily = getComputedStyle(this._root).fontFamily || null;

                return { colors, fontFamily };
            } catch {
                return null;
            }
        }

        // The color a variable resolves to on the probe, or null when it resolves to none (its stylesheet is not loaded,
        // or the theme token it falls back to is not defined). That is told apart from a color an app set on purpose -
        // transparent included - by the fallback of the var(), which only an unresolved variable takes: a second one is
        // tried only when the first comes back, in case the variable is set to the very color of the first.
        private static resolveColor(probe: HTMLElement, variable: string): string | null {
            for (const sentinel of UNRESOLVED_COLORS) {
                probe.style.backgroundColor = `var(${variable}, ${sentinel})`;

                const value = getComputedStyle(probe).backgroundColor;

                if (!value) return null;

                if (value !== sentinel) return value;
            }

            return null;
        }

        // A font of the options as the browser computes it on the root of the component (a var() replaced, an em or a %
        // in px), or null when it is no font the browser takes. What it computes to is put together from its parts where
        // the shorthand itself is not reported.
        private resolveFont(font: string): string | null {
            const probe = this.ensureProbe();
            if (!probe) return null;

            try {
                probe.style.font = font;
                if (!probe.style.length || !probe.style.font && !font.includes('var(')) return null;

                const style = getComputedStyle(probe);

                return style.font || `${style.fontStyle} ${style.fontWeight} ${style.fontSize} ${style.fontFamily}`;
            } catch {
                return null;
            } finally {
                probe.style.font = '';
            }
        }

        private ensureProbe() {
            if (this._probe && this._probe.isConnected) return this._probe;

            if (!this._root.isConnected) return null;

            const probe = document.createElement('span');
            probe.className = 'bit-rtm-prb';
            probe.setAttribute('aria-hidden', 'true');
            this._root.appendChild(probe);
            this._probe = probe;

            return probe;
        }

        private static fingerprint(theme: ResourceTimelineTheme) {
            return THEME_COLORS.map(([key]) => theme.colors[key] || '').join('|') + '|' + (theme.fontFamily || '');
        }

        // A theme is switched on the document (a bit-theme attribute, a class or a style of the html or the body element),
        // on a region of the page around the timeline (a [bit-theme] scope, a BitThemeProvider's inline variables, a
        // class of an ancestor), on the root itself (its Class or Style), or by the color scheme of the system. Nothing
        // reports a change of a variable, so the theme attributes (THEME_ATTRIBUTE) of the root and of every ancestor up
        // to the html element are watched, and the colors read again after the frame every mutation of one switch has
        // landed in: the fingerprint of what was read decides whether anything actually changed. The root moved to
        // another place in the page (a portal, a drag and drop) has other ancestors, and the move takes a node of the
        // watched chain out of its parent, which is watched too: the children of the ancestors are observed (not the
        // root's, whose own parts come and go), and a change of them that leaves the root with another chain re-enrolls
        // the observer on the new one and reads the colors there. A stylesheet swapped in or out mutates none of those
        // attributes, so the <link> and <style> elements of the head are watched as well (one added, removed or edited),
        // and a stylesheet loading anywhere in the page (a new <link>, or one whose href was replaced, which applies only
        // once it has loaded) is heard through the load event, captured on the document since it does not bubble. A
        // breakpoint of a stylesheet is crossed by a resize of the window, which is listened to as well. What
        // none of these sees (a rule inserted through the CSSOM, a root put back in a later task than the one that took
        // it out) is read again with the next options.
        private watchTheme() {
            try {
                this._themeObserver = new MutationObserver(records => {
                    let check = false;
                    let children = false;

                    for (const record of records) {
                        if (record.type === 'childList') {
                            children = true;
                        } else if (record.attributeName && THEME_ATTRIBUTE.test(record.attributeName)) {
                            check = true;
                        }
                    }

                    if (children && this.themeChainChanged()) {
                        this.observeThemeChain();
                        check = true;
                    }

                    if (check) this.scheduleThemeCheck();
                });
                this.observeThemeChain();
            } catch { /* no observer: the theme is still read on every change of the options */ }

            try {
                const head = document.head;
                if (head) {
                    this._styleObserver = new MutationObserver(records => {
                        for (const record of records) {
                            if (ResourceTimelineInstance.touchesStyles(record)) {
                                this.scheduleThemeCheck();
                                return;
                            }
                        }
                    });
                    this._styleObserver.observe(head, {
                        childList: true,
                        subtree: true,
                        characterData: true,
                        attributes: true,
                        attributeFilter: ['href', 'rel', 'media', 'disabled']
                    });
                }
            } catch { /* no observer: the theme is still read on every change of the options */ }

            document.addEventListener('load', this._onStyleLoad, true);

            // A media query of the page's stylesheets (a breakpoint) may switch the variables as the viewport is resized;
            // the check runs once per frame at most, and changes nothing unless the colors read differently.
            window.addEventListener('resize', this._onThemeChange);

            try {
                const scheme = globalThis.matchMedia?.('(prefers-color-scheme: dark)');
                if (scheme) {
                    scheme.addEventListener('change', this._onThemeChange);
                    this._schemeQuery = scheme;
                }
            } catch { /* an engine without the EventTarget form of MediaQueryList */ }
        }

        // Enrolls the theme observer on the root and the ancestors it has now, in place of the ones it had: the theme
        // attributes of each, and the children of every ancestor, whose removal of a node of the chain is a move of the
        // root.
        private observeThemeChain() {
            const observer = this._themeObserver;
            if (!observer) return;

            observer.disconnect();

            const chain: Element[] = [];
            for (let el: Element | null = this._root; el; el = el.parentElement) {
                observer.observe(el, { attributes: true, childList: el !== this._root });
                chain.push(el);
            }

            this._themeChain = chain;
        }

        // Whether the root has other ancestors than the ones the theme observer was enrolled on.
        private themeChainChanged() {
            if (!this._themeObserver) return false;

            const chain = this._themeChain;
            let i = 0;
            for (let el: Element | null = this._root; el; el = el.parentElement, i++) {
                if (chain[i] !== el) return true;
            }

            return i !== chain.length;
        }

        // A <link> or a <style> element: what a stylesheet of the page comes from.
        private static isStyleNode(node: Node | null) {
            const name = node ? node.nodeName : '';
            return name === 'LINK' || name === 'STYLE';
        }

        // Whether a mutation of the head adds, removes or edits a stylesheet: a <link> or <style> element added or
        // removed, an attribute of one changed, or the text of a <style> rewritten.
        private static touchesStyles(record: MutationRecord) {
            if (record.type === 'childList') {
                if (ResourceTimelineInstance.isStyleNode(record.target)) return true;
                for (let i = 0; i < record.addedNodes.length; i++) {
                    if (ResourceTimelineInstance.isStyleNode(record.addedNodes[i])) return true;
                }
                for (let i = 0; i < record.removedNodes.length; i++) {
                    if (ResourceTimelineInstance.isStyleNode(record.removedNodes[i])) return true;
                }
                return false;
            }

            if (record.type === 'characterData') {
                return ResourceTimelineInstance.isStyleNode(record.target.parentNode);
            }

            return ResourceTimelineInstance.isStyleNode(record.target);
        }

        private scheduleThemeCheck() {
            if (this._themeFrame !== null) return;

            this._themeFrame = requestAnimationFrame(() => {
                this._themeFrame = null;
                this.applyTheme(false);
            });
        }
    }
}

// bit-lazy: teardown ResourceTimeline.dispose
