namespace BitBlazorUI {
    type BreakpointKey = 'xs' | 'sm' | 'md' | 'lg' | 'xl' | 'xxl';

    type MediaQueryListener = {
        ac: AbortController;
        // The resolved media-query expression the listener was created with, so a repeated setup call
        // can reuse the existing listener when the expression is unchanged and replace it when the
        // theme breakpoints have changed the resolved query for the same ScreenQuery name.
        resolvedQuery: string;
        elementId: string | null;
        query: string | null;
        screenQuery: string | null;
        breakpoints: { [key: string]: string } | null;
        dotnetObj: DotNetObject;
        // The state last reported to .NET, carried over when the listener is rebuilt for a new
        // expression, so a rebuild that leaves the answer as it was does not report it again.
        matches?: boolean;
    };

    export class MediaQuery {
        private static _listeners: { [key: string]: MediaQueryListener } = {};

        // Watches what can re-value the --bit-bp-* breakpoints of the whole document without any
        // component rendering again: BitThemeManager applying a theme (an inline style on the body or
        // the root), a switch between named themes (the bit-theme attribute, any other attribute a theme
        // can be selected by - data-theme, a class - and the event the theme runtime dispatches), and a
        // stylesheet added to or removed from the head, or loaded (a page's HeadContent under enhanced
        // navigation). Only alive while a ScreenQuery listener exists to re-resolve.
        private static _themeObserver: MutationObserver | null = null;
        // Watches the bit-theme attribute of every element below the root: a scope of another theme switched in place moves the
        // breakpoints of the queries inside it, which .NET no longer sets up again on every render to pick up (J3.1). One
        // attribute across the document, so the records are only those of a theme switched.
        private static _scopeObserver: MutationObserver | null = null;
        // The body the observer watches, attached once there is one: a listener can be set up before it exists.
        private static _observedBody: HTMLElement | null = null;
        private static _themeFrame = 0;

        // Fallback breakpoints (px), used only when the corresponding --bit-bp-* CSS variable is
        // not resolvable. Kept in sync with the defaults published by media-queries.scss.
        private static _defaultBreakpoints: Record<BreakpointKey, string> = {
            xs: '0',
            sm: '600px',
            md: '960px',
            lg: '1280px',
            xl: '1920px',
            xxl: '2560px',
        };

        // The distance the exclusive upper bound of a range is kept below the next breakpoint. A
        // whole pixel would leave a gap no side of the scale matches: a viewport is not always a
        // whole number of CSS pixels (a zoomed page, a fractional device pixel ratio, a scrollbar
        // taking a fraction of the width), and a width of 959.5px is neither "max-width: 959px" nor
        // "min-width: 960px". A hundredth of a pixel closes that gap while still keeping the two
        // sides from ever matching at once; two hundredths rather than one because Safari rounds a
        // fractional media-query bound and one is not always enough to stay below the edge.
        private static _rangeEpsilon = 0.02;

        // The --bit-bp-* tokens each element resolves, read once per task rather than once per query: a render pass
        // builds the queries of every media query it sets up (and the ones matchNow answers before it) in one task, and
        // each read of the computed style there forces the style of the page to be recalculated. Emptied as the task
        // ends, so a theme applied afterwards is read anew; a theme re-valuing the tokens later in the same task is
        // caught by the theme observer, whose refresh runs once the cache has been emptied.
        private static _tokenReads: Map<Element, Partial<Record<BreakpointKey, string>>> | null = null;

        // The tokens of the document itself (the body, or the root before there is one), which every media query without
        // an element of its own is built from - most of them, NoWrapper and content-less ones alike, and they set up again
        // on every render. Kept apart for each of the two, since a theme applied to the body is not the root's, and shared
        // across the tasks of a short window (_documentTokensMaxAge) while the theme observer is watching: a read in every
        // task would force the style of a page still being built to be recalculated once per instance and render batch
        // (a Server app's batches arrive as tasks of their own). The observer empties them as soon as a change it can see
        // may have re-valued them; the window bounds what it cannot see (a rule re-valuing them under a selector nothing it
        // watches changes), so a query built after that reads the new value. With no observer alive (no screen query
        // listening) nothing would tell, so they are kept for the task alone, like an element's.
        private static _documentTokens: Map<Element, Partial<Record<BreakpointKey, string>>> | null = null;
        private static _documentTokensAt = 0;
        private static _documentTokensMaxAge = 50;

        /**
         * Whether a query matches right now, answered synchronously - for a component that has to decide what to
         * render before it has rendered anything, ahead of the first report of setup. Built exactly the way setup
         * builds it, off the body (no element of the component exists yet). Answers null whenever it cannot tell: no
         * matchMedia, nothing to build, or a query the browser cannot parse.
         */
        public static matchNow(query: string | null, screenQuery: string | null, breakpoints: { [key: string]: string } | null): boolean | null {
            try {
                if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return null;

                const resolvedQuery = query || (screenQuery ? MediaQuery.buildScreenQuery(screenQuery, null, breakpoints) : '');
                if (!resolvedQuery) return null;

                const queryList = window.matchMedia(resolvedQuery);
                if (queryList.media === 'not all' && resolvedQuery.trim() !== 'not all') return null;

                return queryList.matches;
            } catch {
                return null;
            }
        }

        /**
         * @param key          The listener key. The component's own unique id rather than the id of
         *                     an element, so two components sharing an explicit Id cannot collide.
         * @param elementId    The id of the element whose themed scope the --bit-bp-* breakpoints
         *                     are read from, or null when the component renders no element of its
         *                     own (the body is read instead).
         * @param query        A custom, verbatim media query (takes precedence when provided).
         * @param screenQuery  One of the predefined BitScreenQuery names (e.g. "Md", "LtLg", "GtSm").
         *                     When set (and no custom query), the query is built from the live
         *                     theme breakpoints so a customized theme is honored.
         * @param breakpoints  The breakpoints of an enclosing BitThemeProvider, resolved on the .NET
         *                     side from the cascading theme. They win over the CSS variables, which
         *                     is what makes a scoped theme reachable with no element to read from.
         */
        public static async setup(key: string,
                                  elementId: string | null,
                                  query: string | null,
                                  screenQuery: string | null,
                                  breakpoints: { [key: string]: string } | null,
                                  dotnetObj: DotNetObject) {
            if (!dotnetObj) return;

            // Everything below is the browser's own matchMedia; an environment without it (a
            // non-browser host, a stripped down webview) has no media state to report at all, so
            // the component simply keeps whatever DefaultMatched asked for.
            if (typeof window === 'undefined' || typeof window.matchMedia !== 'function') return;

            await MediaQuery.listen(key, elementId, query, screenQuery, breakpoints, dotnetObj);
        }

        public static dispose(key: string) {
            const listener = MediaQuery._listeners[key];
            if (!listener) return;

            listener.ac.abort();

            delete MediaQuery._listeners[key];

            MediaQuery.syncThemeObserver();
        }

        private static async listen(key: string,
                                    elementId: string | null,
                                    query: string | null,
                                    screenQuery: string | null,
                                    breakpoints: { [key: string]: string } | null,
                                    dotnetObj: DotNetObject) {
            const resolvedQuery = query || (screenQuery ? MediaQuery.buildScreenQuery(screenQuery, elementId, breakpoints) : '');
            if (!resolvedQuery) {
                // Nothing resolves to listen for any more, so a listener a previous call left behind
                // would keep reporting a query this component is no longer asking about.
                MediaQuery.dispose(key);
                return;
            }

            // The .NET side re-invokes setup for screen queries on every render (the expression
            // depends on the live breakpoints); keep the existing listener when the resolved
            // expression is unchanged and only rebuild it when it actually differs. What the
            // listener re-resolves with later is refreshed either way: the id or the scoped
            // breakpoints can change without changing the expression they resolve to today.
            const existing = MediaQuery._listeners[key];
            if (existing && existing.resolvedQuery === resolvedQuery) {
                existing.elementId = elementId;
                existing.query = query;
                existing.screenQuery = screenQuery;
                existing.breakpoints = breakpoints;
                existing.dotnetObj = dotnetObj;
                MediaQuery.syncThemeObserver();
                return;
            }

            MediaQuery.dispose(key);

            const ac = new AbortController();
            const listener: MediaQueryListener = { ac, resolvedQuery, elementId, query, screenQuery, breakpoints, dotnetObj, matches: existing?.matches };
            MediaQuery._listeners[key] = listener;

            MediaQuery.syncThemeObserver();

            const queryList = window.matchMedia(resolvedQuery);

            // matchMedia never throws; a query it cannot parse silently becomes "not all", which
            // simply never matches. Surface that as a warning so a typo in a custom query is
            // diagnosable instead of just rendering the NotMatchedTemplate content forever.
            if (queryList.media === 'not all' && resolvedQuery.trim() !== 'not all') {
                console.warn(`BitMediaQuery: the provided query '${resolvedQuery}' is not a valid media query.`);
            }

            queryList.addEventListener('change', async e => {
                await handleMatchChange(e.matches);
            }, { signal: ac.signal });

            await handleMatchChange(queryList.matches);

            async function handleMatchChange(matches: boolean) {
                if (listener.matches === matches) return;
                listener.matches = matches;

                // A flip swaps the content the component renders, and the element the focus is on
                // can go with it - most often while the page is zoomed, which is what crosses a
                // breakpoint for a keyboard user. The focus is watched across the swap, so it lands
                // in the content that replaced it rather than falling back to the top of the page.
                const stopKeepingFocus = MediaQuery.keepFocus(listener.elementId);

                try {
                    await listener.dotnetObj.invokeMethodAsync("OnMatchChange", matches);
                } catch {
                    stopKeepingFocus();

                    // The .NET side is gone (the component or its circuit was disposed while the
                    // notification was in flight); stop listening instead of failing on every change.
                    // Only this listener though: a notification still in flight from the call before
                    // a rebuild would otherwise take the listener that replaced it down with it.
                    if (MediaQuery._listeners[key] === listener) {
                        MediaQuery.dispose(key);
                    }
                }
            }
        }

        // Starts or stops watching the document for re-valued breakpoints, by whether any listener
        // is built from them; a custom query is verbatim and has nothing to re-resolve.
        private static syncThemeObserver() {
            const needed = Object.keys(MediaQuery._listeners).some(k => !!MediaQuery._listeners[k].screenQuery);

            if (needed && !MediaQuery._themeObserver) {
                if (typeof MutationObserver !== 'function' || typeof document === 'undefined') return;

                // Every attribute rather than a list of them: a theme can be selected by any (data-theme, a class), and
                // a refresh only rebuilds the listeners whose breakpoints actually moved.
                const observer = new MutationObserver(MediaQuery.scheduleThemeRefresh);
                observer.observe(document.documentElement, { attributes: true });
                if (document.head) {
                    observer.observe(document.head, { childList: true });
                }
                document.addEventListener('bit-theme-change', MediaQuery.scheduleThemeRefresh);
                // A stylesheet re-values the tokens once it has loaded, not when it is added; load does not bubble, so it
                // is heard on its way down.
                document.addEventListener('load', MediaQuery.handleStylesheetLoad, true);

                const scopes = new MutationObserver(MediaQuery.scheduleThemeRefresh);
                scopes.observe(document.documentElement, { attributes: true, subtree: true, attributeFilter: ['bit-theme'] });
                MediaQuery._scopeObserver = scopes;

                MediaQuery._themeObserver = observer;
                MediaQuery._observedBody = null;
            } else if (!needed && MediaQuery._themeObserver) {
                MediaQuery._themeObserver.disconnect();
                MediaQuery._themeObserver = null;
                MediaQuery._scopeObserver?.disconnect();
                MediaQuery._scopeObserver = null;
                MediaQuery._observedBody = null;
                // Nothing watches the theme any more, so nothing would tell the shared tokens are out of date.
                MediaQuery._documentTokens = null;
                document.removeEventListener('bit-theme-change', MediaQuery.scheduleThemeRefresh);
                document.removeEventListener('load', MediaQuery.handleStylesheetLoad, true);
            }

            MediaQuery.observeBody();
        }

        // Attaches the theme observer to the body once there is one (and to a body that replaced it).
        private static observeBody() {
            const observer = MediaQuery._themeObserver;
            const body = typeof document !== 'undefined' ? document.body : null;
            if (!observer || !body || MediaQuery._observedBody === body) return;

            observer.observe(body, { attributes: true });
            MediaQuery._observedBody = body;
            // What was read before the body was watched may already be out of date.
            MediaQuery._documentTokens = null;
        }

        private static handleStylesheetLoad(e: Event) {
            const target = e.target;
            if (target instanceof HTMLLinkElement && /\bstylesheet\b/i.test(target.rel)) {
                MediaQuery.scheduleThemeRefresh();
            }
        }

        // Coalesces a burst of mutations (a theme applies dozens of properties one by one) into one
        // pass, taken once the style has settled.
        private static scheduleThemeRefresh() {
            MediaQuery._tokenReads = null;
            MediaQuery._documentTokens = null;

            if (MediaQuery._themeFrame) return;

            MediaQuery._themeFrame = requestAnimationFrame(() => {
                MediaQuery._themeFrame = 0;

                Object.keys(MediaQuery._listeners).forEach(key => {
                    const l = MediaQuery._listeners[key];
                    if (!l || !l.screenQuery) return;

                    // Unchanged expressions keep their listener: listen() only rebuilds (and reports)
                    // the ones the new breakpoints actually moved.
                    MediaQuery.listen(key, l.elementId, l.query, l.screenQuery, l.breakpoints, l.dotnetObj);
                });
            });
        }

        // Watches the updates of the component's element for the one that removes the focused
        // element, and hands the focus to the content that replaced it: an element with the same
        // id when there is one (the same control, rendered for the other side of the query), else
        // the first focusable one, else the element itself. Other updates can come first (the
        // content re-rendering on its own while the notification is on its way), so it is not the
        // first update that ends the watch but the focus leaving the element, or a timeout.
        // Returns what stops watching.
        private static keepFocus(elementId: string | null): () => void {
            const none = () => { };

            if (!elementId || typeof MutationObserver !== 'function') return none;

            const element = document.getElementById(elementId);
            const focused = document.activeElement as HTMLElement | null;
            if (!element || !focused || focused === element || !element.contains(focused)) return none;

            const focusedId = focused.id;

            let timer = 0;
            const observer = new MutationObserver(() => {
                // Still in place: either the update this waits for has not come yet, or it is one
                // that keeps the focused element (a Template, whose content is updated rather than
                // replaced). Only once the focus has moved on is there nothing left to keep.
                if (focused.isConnected) {
                    if (document.activeElement !== focused) stop();
                    return;
                }

                stop();

                // Something else already took the focus on (the new content focusing itself).
                const active = document.activeElement;
                if (active && active !== document.body && active !== document.documentElement) return;
                if (!element.isConnected) return;

                const candidates = Utils.getFocusables(element);
                const target = (focusedId && candidates.find(c => c.id === focusedId)) || candidates[0];

                if (target) {
                    MediaQuery.focusInView(target);
                    return;
                }

                // Nothing inside can take the focus; the element holds it for the time being, so
                // the next Tab carries on from where the content was rather than from the top.
                if (element.hasAttribute('tabindex')) {
                    MediaQuery.focusInView(element);
                    return;
                }

                element.setAttribute('tabindex', '-1');
                element.addEventListener('blur', () => {
                    if (element.getAttribute('tabindex') === '-1') element.removeAttribute('tabindex');
                }, { once: true });
                MediaQuery.focusInView(element);
            });

            // The update this waits for is the render the notification causes; one that never comes
            // (an IsMatched frozen by a one-way binding, a state that did not change) is not waited on.
            function stop() {
                observer.disconnect();
                clearTimeout(timer);
            }

            observer.observe(element, { childList: true, subtree: true });
            timer = setTimeout(stop, 5000) as unknown as number;

            return stop;
        }

        // Focuses an element the new layout may well have put out of sight - the content that
        // replaced it can be laid out anywhere - and brings it into view only then, by the least
        // scroll that does: a focus the user cannot see is no better than a lost one (WCAG 2.4.11),
        // while scrolling to an element already on screen would move the page under the reader.
        private static focusInView(el: HTMLElement) {
            el.focus({ preventScroll: true });

            const rect = el.getBoundingClientRect();
            const inView = rect.top >= 0 && rect.left >= 0
                && rect.bottom <= (window.innerHeight || document.documentElement.clientHeight)
                && rect.right <= (window.innerWidth || document.documentElement.clientWidth);

            if (!inView && typeof el.scrollIntoView === 'function') {
                el.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            }
        }

        // Builds the media query for a predefined BitScreenQuery from the resolved theme breakpoints.
        // Range bounds are half-open (min inclusive, max exclusive), so the upper edge sits just
        // below the next breakpoint - the shape of the packaged media-queries.scss mixins, whose
        // "screen and" media-type prefix is kept too so the query does not also match print. Only the
        // distance to that edge differs: a stylesheet compiled ahead of time is written in whole
        // pixels, while the bound built here is the finer one below, which no width can fall into.
        private static buildScreenQuery(screenQuery: string, elementId: string | null, breakpoints: { [key: string]: string } | null): string {
            const bp = MediaQuery.resolveBreakpoints(elementId, breakpoints);
            const min = (v: string) => `(min-width: ${v})`;
            const max = (v: string) => `(max-width: ${MediaQuery.below(v)})`;
            // A range that starts at the bottom of the scale needs no lower bound: every width is
            // at or above zero, so the bound would only be noise in the query the browser reports.
            const from = (v: string) => MediaQuery.isZero(v) ? '' : `${min(v)} and `;

            const build = () => {
                switch (screenQuery) {
                    case 'Xs': return `${from(bp.xs)}${max(bp.sm)}`;
                    case 'Sm': return `${min(bp.sm)} and ${max(bp.md)}`;
                    case 'Md': return `${min(bp.md)} and ${max(bp.lg)}`;
                    case 'Lg': return `${min(bp.lg)} and ${max(bp.xl)}`;
                    case 'Xl': return `${min(bp.xl)} and ${max(bp.xxl)}`;
                    case 'Xxl': return min(bp.xxl);

                    case 'LtSm': return max(bp.sm);
                    case 'LtMd': return max(bp.md);
                    case 'LtLg': return max(bp.lg);
                    case 'LtXl': return max(bp.xl);
                    case 'LtXxl': return max(bp.xxl);

                    case 'GtXs': return min(bp.sm);
                    case 'GtSm': return min(bp.md);
                    case 'GtMd': return min(bp.lg);
                    case 'GtLg': return min(bp.xl);
                    case 'GtXl': return min(bp.xxl);

                    case 'SmToMd': return `${min(bp.sm)} and ${max(bp.lg)}`;
                    case 'SmToLg': return `${min(bp.sm)} and ${max(bp.xl)}`;
                    case 'SmToXl': return `${min(bp.sm)} and ${max(bp.xxl)}`;
                    case 'MdToLg': return `${min(bp.md)} and ${max(bp.xl)}`;
                    case 'MdToXl': return `${min(bp.md)} and ${max(bp.xxl)}`;
                    case 'LgToXl': return `${min(bp.lg)} and ${max(bp.xxl)}`;

                    default: return '';
                }
            };

            const query = build();
            return query ? `screen and ${query}` : '';
        }

        // Resolves the breakpoints of the scale the query is built on, most specific first: the
        // breakpoints of an enclosing BitThemeProvider, which the .NET side reads off the cascading
        // theme and which is the only source that stays reachable when the component renders no
        // element of its own; then the --bit-bp-* tokens of the queried element's themed scope,
        // which is how a theme applied to the document (or to any ancestor) is picked up - custom
        // properties inherit, so a document-root definition still resolves through the element;
        // then the built-in defaults, for a token that is set nowhere. The body is what is read when
        // there is no element - in no-wrapper mode, and when nothing is rendered at all (an
        // OnChange-only usage with no content) - rather than the root: it inherits everything the
        // root declares, and it is where BitThemeManager applies a theme unless told otherwise.
        // Each breakpoint is resolved as the query asks for it, so the computed style is only read for a token the
        // given breakpoints leave out - and only once per task for every query built off the same element, or once
        // per short window for every query built off the document while the theme is watched (see _documentTokens).
        private static resolveBreakpoints(elementId: string | null, breakpoints: { [key: string]: string } | null): Record<BreakpointKey, string> {
            const element = (elementId ? document.getElementById(elementId) : null) ?? document.body ?? document.documentElement;

            const read = (key: BreakpointKey) => {
                const themed = breakpoints?.[key]?.trim();
                if (themed) return themed;

                return MediaQuery.readToken(element, key) || MediaQuery._defaultBreakpoints[key];
            };

            const resolved = {} as Record<BreakpointKey, string>;
            (Object.keys(MediaQuery._defaultBreakpoints) as BreakpointKey[]).forEach(key => {
                Object.defineProperty(resolved, key, { get: () => read(key), enumerable: true });
            });

            return resolved;
        }

        // The --bit-bp-* token an element resolves, or an empty string when it is set nowhere (see _tokenReads and
        // _documentTokens).
        private static readToken(element: Element, key: BreakpointKey): string {
            if (!MediaQuery._tokenReads) {
                // The first read of a task. A mutation the observer has not been called back for yet (a theme applied
                // earlier in this task) is taken here, ahead of its callback, so the tokens it re-valued are not answered
                // from before it; the callback is scheduleThemeRefresh whatever the records say, so taking them loses
                // nothing. Once per task, like every other read: a theme applied later in the task is the callback's.
                MediaQuery.observeBody();
                if (MediaQuery._themeObserver && MediaQuery._themeObserver.takeRecords().length > 0) {
                    MediaQuery.scheduleThemeRefresh();
                }

                const reads = new Map<Element, Partial<Record<BreakpointKey, string>>>();
                MediaQuery._tokenReads = reads;
                queueMicrotask(() => {
                    if (MediaQuery._tokenReads === reads) MediaQuery._tokenReads = null;
                });
            }

            let tokens: Partial<Record<BreakpointKey, string>> | undefined;
            if (MediaQuery._themeObserver && (element === document.body || element === document.documentElement)) {
                const now = typeof performance !== 'undefined' ? performance.now() : Date.now();
                if (!MediaQuery._documentTokens || now - MediaQuery._documentTokensAt > MediaQuery._documentTokensMaxAge) {
                    MediaQuery._documentTokens = new Map();
                    MediaQuery._documentTokensAt = now;
                }

                tokens = MediaQuery._documentTokens.get(element);
                if (!tokens) {
                    tokens = {};
                    MediaQuery._documentTokens.set(element, tokens);
                }
            } else {
                tokens = MediaQuery._tokenReads.get(element);
                if (!tokens) {
                    tokens = {};
                    MediaQuery._tokenReads.set(element, tokens);
                }
            }

            let value = tokens[key];
            if (value === undefined) {
                value = typeof getComputedStyle === 'function'
                    ? (getComputedStyle(element).getPropertyValue(`--bit-bp-${key}`) ?? '').trim()
                    : '';
                tokens[key] = value;
            }

            return value;
        }

        // Returns the value just below `value`, for exclusive max-width bounds. A unitless or px
        // value is decremented numerically ("960px" -> "959.98px"); any other unit (em/rem/…) is
        // deferred to the browser via calc() so custom-unit breakpoints still work.
        private static below(value: string): string {
            const trimmed = value.trim();
            const match = /^(-?\d*\.?\d+)px$/i.exec(trimmed) ?? /^(-?\d*\.?\d+)$/.exec(trimmed);
            if (match) {
                // Rounded back to the hundredth the subtraction is written in, since binary
                // floating point turns 600 - 0.02 into 599.9800000000001 on its own.
                return `${Math.round((parseFloat(match[1]) - MediaQuery._rangeEpsilon) * 100) / 100}px`;
            }

            return `calc(${trimmed} - ${MediaQuery._rangeEpsilon}px)`;
        }

        // Whether a breakpoint sits at the bottom of the scale. Zero is the one length that may be
        // written without a unit, so every spelling of it - "0", "0px", "0.0rem" - is the same edge.
        private static isZero(value: string): boolean {
            const match = /^(-?\d*\.?\d+)(px|r?em|%|v[wh])?$/i.exec(value.trim());

            return match ? parseFloat(match[1]) === 0 : false;
        }
    }
}

// bit-lazy: teardown MediaQuery.dispose
