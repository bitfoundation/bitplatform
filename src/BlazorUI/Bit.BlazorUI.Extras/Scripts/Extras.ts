namespace BitBlazorUI {
    export class Extras {
        public static applyRootClasses(cssClasses: string[], cssVariables: any) {
            cssClasses?.forEach(c => document.documentElement.classList.add(c));
            Object.keys(cssVariables).forEach(key => document.documentElement.style.setProperty(key, cssVariables[key]));
        }

        // A behavior handed in from C# overrides the scroll-behavior of the element, so the stylesheet
        // rule that takes the animation off under the reduced motion preference is not consulted at all
        // for these moves - the preference has to be read here instead, the same way every animated
        // component of the library reads it. Left undefined, the element (and therefore the stylesheet)
        // still decides, which is why only an asked-for animation is downgraded.
        private static behave(element: HTMLElement, behavior: ScrollBehavior | undefined): ScrollBehavior | undefined {
            if (behavior !== 'smooth') return behavior ?? undefined;

            return Extras.animates(element) ? 'smooth' : 'instant';
        }

        private static animates(element: HTMLElement): boolean {
            try {
                // The class opts a whole SUBTREE out of the preference, so an ancestor carrying it counts
                // for the element inside it - which is what the ForceAnimation of a container around it
                // is asking for.
                if (element.closest('.bit-fam')) return true;

                return matchMedia('(prefers-reduced-motion: reduce)').matches === false;
            } catch {
                return true;
            }
        }

        public static goToTop(element: HTMLElement, behavior: ScrollBehavior | undefined) {
            if (!element) return;

            element.scrollTo({ top: 0, behavior: Extras.behave(element, behavior) });
        }

        // scrollHeight is the FULL height of the content, so handing it over as the target lets the
        // browser clamp it to wherever the last scrollable pixel actually is - which is the same answer
        // as scrollHeight - clientHeight without this side having to read a second property for it.
        public static goToBottom(element: HTMLElement, behavior: ScrollBehavior | undefined) {
            if (!element) return;

            element.scrollTo({ top: element.scrollHeight, behavior: Extras.behave(element, behavior) });
        }

        // A null axis is left where it stands rather than being sent to 0, which is what makes one call
        // able to serve "scroll to this row", "scroll to this column" and "scroll to both" alike.
        public static scrollTo(element: HTMLElement, left: number | null, top: number | null, behavior: ScrollBehavior | undefined) {
            if (!element) return;

            element.scrollTo({
                left: left ?? element.scrollLeft,
                top: top ?? element.scrollTop,
                behavior: Extras.behave(element, behavior)
            });
        }

        public static scrollBy(element: HTMLElement, x: number, y: number, behavior?: ScrollBehavior | undefined) {
            if (!element) return;

            element.scrollBy({ left: x, top: y, behavior: Extras.behave(element, behavior) });
        }

        // Attaches (or updates) a deterministic keydown listener that calls preventDefault
        // for the provided keys. Unlike Blazor's `@onkeydown:preventDefault` binding -- whose
        // value is evaluated at render time and therefore only applies to the *next* key event
        // -- this evaluates the actual key of the *current* event, so stale state can never
        // block typing, Space, or Tab.
        //
        // The two optional selectors narrow the listener to the elements the keys really belong to,
        // for a container that also holds content of its own: targetSelector is what the key must
        // have been pressed on, and scopeSelector the container that element must belong to - so a
        // list of panels can suppress the page scroll of its own headers without touching the same
        // keys pressed inside a panel, or on the headers of another list nested in one.
        public static setPreventKeys(element: HTMLElement, keys: string[], targetSelector?: string, scopeSelector?: string) {
            if (!element) return;

            const el = element as any;
            el.bitPreventKeys = keys ?? [];
            el.bitPreventKeysTarget = targetSelector;
            el.bitPreventKeysScope = scopeSelector;

            if (!el.bitPreventKeysHandler) {
                el.bitPreventKeysHandler = (e: KeyboardEvent) => {
                    // A key pressed with a modifier is a different gesture (Ctrl+Home jumps to the
                    // start of a text, Shift+ArrowDown extends a selection), so a bare key in the list
                    // suppresses only the bare key. A modified key the component acts on as well (the
                    // Alt+ArrowUp that closes a combobox's list, whose default scrolls the page) is
                    // listed with its modifiers, in the order Control, Alt, Shift, Meta:
                    // "Alt+ArrowUp".
                    const modifiers = (e.ctrlKey ? 'Control+' : '') + (e.altKey ? 'Alt+' : '')
                                    + (e.shiftKey ? 'Shift+' : '') + (e.metaKey ? 'Meta+' : '');

                    // "Character" stands for every key that types one character (Shift allowed, Space
                    // excepted): a control that applies what is typed itself - a letter on a combobox
                    // that opens its list and puts the letter in the list's search box - keeps the
                    // browser from typing it a second time into the box the focus has moved to by then.
                    const ks: string[] = el.bitPreventKeys ?? [];
                    const character = ks.indexOf('Character') !== -1 && e.key.length === 1 && e.key !== ' '
                                   && !e.ctrlKey && !e.altKey && !e.metaKey && !Utils.isComposingKey(e);
                    if (!character && ks.indexOf(modifiers + e.key) === -1) return;

                    const target: string | undefined = el.bitPreventKeysTarget;
                    if (target) {
                        const node = e.target as Element;
                        if (!node || typeof node.matches !== 'function' || !node.matches(target)) return;

                        const scope: string | undefined = el.bitPreventKeysScope;
                        if (scope && node.closest(scope) !== element) return;
                    }

                    e.preventDefault();
                };
                element.addEventListener('keydown', el.bitPreventKeysHandler);
            }
        }

        public static disposePreventKeys(element: HTMLElement) {
            if (!element) return;

            const el = element as any;
            if (el.bitPreventKeysHandler) {
                element.removeEventListener('keydown', el.bitPreventKeysHandler);
                delete el.bitPreventKeysHandler;
            }
            delete el.bitPreventKeys;
            delete el.bitPreventKeysTarget;
            delete el.bitPreventKeysScope;
        }

        // Brings the element into view with the least movement that puts it there ('nearest'), so a panel
        // that opens below the fold is shown without the page jumping under a reader who could already see
        // it. The smooth scroll is a courtesy rather than a requirement, so it is dropped for a reader who
        // has asked for less motion.
        // A panel that has just been opened is still as small as it was when this runs - its transition starts
        // with the render that opened it - so a header already in view is all there is to bring into view yet,
        // and the panel would then grow off the screen. So the element is brought into view now (a panel opened
        // off screen shows its header at once) and again once the transitions of its own box have played out,
        // at its full size. The wait is not handed back to .NET, whose render would otherwise wait on it; a
        // reader who scrolls, presses a key or touches the page meanwhile has taken over, and is left alone.
        public static scrollIntoView(element: HTMLElement) {
            if (!element) return;

            Extras.scrollNearest(element);

            const events = ['wheel', 'touchstart', 'pointerdown', 'keydown'];
            let interrupted = false;
            const interrupt = () => { interrupted = true; };
            events.forEach(e => window.addEventListener(e, interrupt, { capture: true, passive: true }));

            Extras.transitionsSettled(element, 3000)
                .then(() => {
                    events.forEach(e => window.removeEventListener(e, interrupt, { capture: true }));

                    if (interrupted || !element.isConnected) return;

                    Extras.scrollNearest(element);
                });
        }

        // Resolves once the transitions of the element's own box - on the element and on its direct children, which
        // is where an opening panel grows - have played out. A transition is finite, unlike a spinner's animation
        // deeper in the content, and the timeout bounds the wait all the same.
        private static async transitionsSettled(element: HTMLElement, timeout: number) {
            if (typeof element.getAnimations !== 'function') return;

            const transitions = [element, ...Array.from(element.children)]
                .flatMap(e => e.getAnimations())
                .filter(a => typeof CSSTransition !== 'undefined' && a instanceof CSSTransition);

            if (transitions.length === 0) return;

            await Promise.race([
                Promise.all(transitions.map(a => a.finished.catch(() => { }))),
                new Promise(resolve => setTimeout(resolve, timeout)),
            ]);
        }

        private static scrollNearest(element: HTMLElement) {
            try {
                element.scrollIntoView({
                    behavior: Extras.animates(element) ? 'smooth' : 'auto',
                    block: 'nearest',
                    inline: 'nearest'
                });
            } catch (e) { console.error('BitBlazorUI.Extras.scrollIntoView:', e); }
        }

        // Holds the element where it sits in the viewport right now while the layout above it changes: a list of
        // accordions closing the panels above a find-in-page match it has just revealed, which the browser has
        // already scrolled to - the close arrives a render later and runs over a transition, and every pixel it
        // gives up would pull the match up by as much. Each frame scrolls the drift back out of the element's
        // scroller, until the element has held still for a while after moving, the reader scrolls on their own, or
        // the time runs out.
        public static keepInPlace(element: HTMLElement) {
            if (!element || !element.isConnected) return;

            const scroller = Extras.scrollParent(element);
            const top = element.getBoundingClientRect().top;
            const deadline = performance.now() + 3000;
            const events = ['wheel', 'touchstart', 'pointerdown', 'keydown'];

            let moved = false;
            let still = 0;
            let stopped = false;

            const stop = () => {
                stopped = true;
                events.forEach(e => window.removeEventListener(e, stop, true));
            };

            events.forEach(e => window.addEventListener(e, stop, { capture: true, passive: true }));

            const frame = () => {
                if (stopped) return;

                if (!element.isConnected || performance.now() > deadline || (moved && still > 15)) {
                    stop();
                    return;
                }

                const drift = element.getBoundingClientRect().top - top;

                if (Math.abs(drift) >= 0.5) {
                    scroller.scrollBy({ top: drift, behavior: 'instant' });
                    moved = true;
                    still = 0;
                } else {
                    still++;
                }

                requestAnimationFrame(frame);
            };

            requestAnimationFrame(frame);
        }

        // The nearest ancestor that scrolls vertically, or the document's own scroller when none does.
        private static scrollParent(element: HTMLElement): Element {
            let node = element.parentElement;

            while (node && node !== document.body && node !== document.documentElement) {
                const overflow = getComputedStyle(node).overflowY;

                if ((overflow === 'auto' || overflow === 'scroll' || overflow === 'overlay') && node.scrollHeight > node.clientHeight) {
                    return node;
                }

                node = node.parentElement;
            }

            return document.scrollingElement ?? document.documentElement;
        }

        // Answers with the indexes of the provided elements in the order they appear in the document, so a
        // component that cannot tell the order of the children it was given in markup - Blazor hands a child
        // its parameters again only when one of them has actually changed, so a child of nothing but
        // constants can sit a render out without reporting anything - can read it back from what was
        // rendered. An element that is not in the document is left out, which the caller reads as a miss.
        public static getElementsOrder(elements: HTMLElement[]): number[] {
            if (!elements) return [];

            const indexes = elements
                .map((el, i) => ({ el, i }))
                .filter(e => e.el && e.el.isConnected);

            indexes.sort((a, b) => {
                if (a.el === b.el) return 0;

                // DOCUMENT_POSITION_FOLLOWING (4) is set when b comes after a in the document.
                return (a.el.compareDocumentPosition(b.el) & Node.DOCUMENT_POSITION_FOLLOWING) ? -1 : 1;
            });

            return indexes.map(e => e.i);
        }

        // Writes a reformatted text back into an input without throwing the caret to the end of it.
        // A phone number laid out over a mask is rewritten on almost every keystroke, and assigning
        // `value` alone always parks the caret after the last character, which makes editing the
        // middle of a number impossible. The caret is therefore expressed as "the nth digit of the
        // text" before the write and put back on the same digit afterwards, so the separators the
        // mask inserts or removes around it never move it.
        // expected, when it is given, is the text the input has to still hold for the write to happen: what is written
        // back for an input event is the layout of the text that event carried, and an input typed into since holds a
        // newer text - written over, the keys typed since would be lost - whose own input event lays it out instead.
        public static setInputValue(element: HTMLInputElement, value: string, expected?: string | null) {
            if (!element) return;

            value ??= '';

            const typed = element.value ?? '';
            if (expected != null && typed !== expected) return;

            const focused = document.activeElement === element;
            const start = focused ? element.selectionStart : null;

            if (typed !== value) {
                element.value = value;
            }

            if (!focused || start === null) return;

            const digits = Extras.countPhoneDigits(typed, start);
            const total = Extras.countPhoneDigits(value, value.length);

            let caret = value.length;

            if (digits < total) {
                caret = 0;
                let seen = 0;
                for (let i = 0; i < value.length;) {
                    const glyph = String.fromCodePoint(value.codePointAt(i)!);
                    i += glyph.length;
                    if (!Extras.isPhoneDigit(glyph)) continue;
                    seen++;
                    if (seen === digits) {
                        caret = i;
                        break;
                    }
                }
            }

            try {
                element.setSelectionRange(caret, caret);
            } catch (e) { /* an input type that has no text selection to set */ }
        }

        // The characters a phone number is actually made of, which are the ones that survive the
        // reformatting: everything else is a separator the mask owns rather than the user. Any decimal
        // digit of Unicode counts, not only the ASCII ones: the component reads a Persian or Arabic digit
        // typed into the input as the ASCII digit it stands for, so the text typed holds that digit where
        // the text written back holds the ASCII one, and the caret has to be counted the same in both.
        private static isPhoneDigit(glyph: string) {
            return glyph === '+' || Extras.decimalDigit.test(glyph);
        }

        private static readonly decimalDigit = /^\p{Nd}$/u;

        // Counted by code point, so a digit written as a surrogate pair is one digit, as it is to the component.
        private static countPhoneDigits(text: string, end: number) {
            let count = 0;
            const last = Math.min(end, text.length);
            for (let i = 0; i < last;) {
                const glyph = String.fromCodePoint(text.codePointAt(i)!);
                i += glyph.length;
                if (Extras.isPhoneDigit(glyph)) count++;
            }
            return count;
        }

        // Types a text into an input the way keys pressed in it would: at the end of what it holds when the call
        // arrives, with the caret after it and the focus on it, raising the input event typing raises - so whatever
        // the input is bound to hears it as it hears the keys typed there. It is what a letter typed on the trigger of
        // an open list does to the list's search box: written by the component's render instead, a server circuit's
        // answer to that letter landed a round trip later on a box typed into since, and put back the shorter term
        // the letter was added to.
        public static typeInto(element: HTMLInputElement, text: string) {
            if (!element || !text) return;

            element.focus();

            element.value = (element.value ?? '') + text;

            try {
                element.setSelectionRange(element.value.length, element.value.length);
            } catch (e) { /* an input type that has no text selection to set */ }

            element.dispatchEvent(new Event('input', { bubbles: true }));
        }

        // Resolves once the browser has painted what is on the page now, or at once in a hidden tab, which paints nothing.
        // A list opened by typing on its field counts the pause that ends the typed term from then on. There is no time
        // limit, as the long paint of a slow device is the very thing waited for; nothing but that pause hangs on it.
        public static afterPaint(): Promise<void> {
            if (document.hidden) return Promise.resolve();

            return new Promise<void>(resolve => requestAnimationFrame(() => setTimeout(resolve, 0)));
        }

        // Scrolls the option element into the visible area of its scroll container using
        // 'nearest' so keyboard navigation keeps the active item on screen with minimal movement.
        public static scrollOptionIntoView(optionId: string) {
            if (!optionId) return;

            const element = document.getElementById(optionId);
            if (!element) return;

            try {
                element.scrollIntoView({ block: 'nearest', inline: 'nearest' });
            } catch (e) { console.error('BitBlazorUI.Extras.scrollOptionIntoView:', e); }
        }

        // The point a context menu opened from the keyboard is placed at: the middle of the element that has the focus
        // inside the area (a row, a cell, or the area itself), which is where Chromium places its own menu for
        // Shift+F10 too. Only the part of that element on the screen counts, so a focused area taller or wider than the
        // viewport still gets its menu in view.
        public static getContextMenuPoint(root: HTMLElement): number[] {
            const active = document.activeElement;
            const target = active instanceof Element && root.contains(active) ? active : root;
            const rect = target.getBoundingClientRect();

            const left = Math.max(rect.left, 0);
            const right = Math.max(left, Math.min(rect.right, window.innerWidth));
            const top = Math.max(rect.top, 0);
            const bottom = Math.max(top, Math.min(rect.bottom, window.innerHeight));

            return [Math.round((left + right) / 2), Math.round((top + bottom) / 2)];
        }

        // The IANA id of the time zone the browser runs in - the visitor's own, which on Blazor Server is
        // not the one TimeZoneInfo.Local reads (the server's). Engines built on CLDR may answer with an id
        // IANA has since renamed (Asia/Calcutta, Europe/Kiev), which the C# side resolves. Null where the
        // engine cannot tell.
        public static getTimeZone(): string | null {
            try {
                return Intl.DateTimeFormat().resolvedOptions().timeZone || null;
            } catch {
                return null;
            }
        }

        // Puts text on the clipboard, throwing when it could not be done so that the caller can tell.
        // The async Clipboard API is the only one that works without a user gesture heuristic, but it
        // is unavailable outside a secure context and in a few older browsers, so a hidden textarea and
        // the deprecated execCommand stand in for it there rather than leaving the copy silently undone - and
        // wherever the API refuses (a permission the page was not given), its refusal being what is thrown
        // when the stand-in fails too.
        public static async copyToClipboard(text: string) {
            text ??= '';

            let refusal: unknown;

            if (navigator.clipboard && window.isSecureContext) {
                try {
                    await navigator.clipboard.writeText(text);
                    return;
                } catch (e) {
                    refusal = e;
                }
            }

            const textarea = document.createElement('textarea');
            textarea.value = text;
            textarea.setAttribute('readonly', '');
            textarea.setAttribute('aria-hidden', 'true');
            // Pinned to the top-left of the viewport rather than left to flow: a textarea that is
            // selected while it sits below the fold scrolls the page away from whatever the copy button
            // belonged to. The size keeps it off the layout without making it unselectable.
            textarea.style.position = 'fixed';
            textarea.style.top = '0';
            textarea.style.left = '0';
            textarea.style.width = '1px';
            textarea.style.height = '1px';
            textarea.style.padding = '0';
            textarea.style.border = 'none';
            textarea.style.opacity = '0';
            textarea.style.pointerEvents = 'none';
            document.body.appendChild(textarea);

            // Selecting the textarea takes the focus off whatever the user was on, so it is put back.
            const previouslyFocused = document.activeElement as HTMLElement | null;

            try {
                let copied: boolean;
                try {
                    textarea.select();
                    copied = document.execCommand('copy');
                } catch (e) {
                    // A stand-in that throws rather than returning false (a SecurityError in some engines)
                    // still leaves the API's refusal as the reason the copy was not made.
                    throw refusal ?? e;
                }
                if (!copied) {
                    throw refusal ?? new Error('the copy command was rejected');
                }
            } finally {
                document.body.removeChild(textarea);
                try { previouslyFocused?.focus?.(); } catch { }
            }
        }

        // Both loaders cache per asset, not per list: two components asking for
        // overlapping-but-unequal lists have to await the very same load, instead of one of
        // them finding the other's still-loading tag in the document and taking it for ready.

        private static _initScriptsPromises: { [key: string]: Promise<unknown> } = {};
        public static async initScripts(scripts: string[], isModule: boolean) {
            return Promise.all(scripts.map(s => Extras.initScript(s, isModule)));
        }

        private static initScript(url: string, isModule: boolean) {
            const key = `${isModule ? 'module' : 'script'}|${url}`;
            if (Extras._initScriptsPromises[key] !== undefined) {
                return Extras._initScriptsPromises[key];
            }

            const allScripts = Array.from(document.scripts).map(s => s.src);
            if (allScripts.find(as => as.includes(url))) return Promise.resolve();

            const promise = new Promise((res, rej) => {
                const script = document.createElement('script');
                script.src = url;
                if (isModule) {
                    script.type = 'module';
                }
                script.onload = res;
                script.onerror = e => {
                    // The dead tag goes out with the forgotten promise, otherwise the scan
                    // above would find it and take a retry for an already loaded script.
                    script.remove();
                    rej(e);
                };
                document.body.appendChild(script);
            });

            // A rejected load is not remembered: caching it would make one CDN hiccup
            // permanent for the life of the document, so a later mount could never retry.
            Extras._initScriptsPromises[key] = promise.catch((e: any) => {
                delete Extras._initScriptsPromises[key];
                throw e;
            });
            return Extras._initScriptsPromises[key];
        }

        private static _initStylesheetsPromises: { [key: string]: Promise<unknown> } = {};
        public static async initStylesheets(stylesheets: string[]) {
            return Promise.all(stylesheets.map(s => Extras.initStylesheet(s)));
        }

        private static initStylesheet(url: string) {
            if (Extras._initStylesheetsPromises[url] !== undefined) {
                return Extras._initStylesheetsPromises[url];
            }

            // Queried, not read off document.links, which holds only <a> and <area> elements.
            const links = document.querySelectorAll<HTMLLinkElement>('link[rel="stylesheet"]');
            const allStylesheets = Array.from(links).map(l => l.href);
            if (allStylesheets.find(as => as.includes(url))) return Promise.resolve();

            const promise = new Promise((res, rej) => {
                const link = document.createElement('link');
                link.href = url;
                link.rel = 'stylesheet';
                link.onload = res;
                link.onerror = e => {
                    link.remove();
                    rej(e);
                };
                document.head.appendChild(link);
            });

            // A rejected load is not remembered: caching it would make one CDN hiccup
            // permanent for the life of the document, so a later mount could never retry.
            Extras._initStylesheetsPromises[url] = promise.catch((e: any) => {
                delete Extras._initStylesheetsPromises[url];
                throw e;
            });
            return Extras._initStylesheetsPromises[url];
        }


        public static invokeJs<T>(identifier: string, ...args: unknown[]): Promise<T> {
            identifier ??= '';
            identifier = identifier.trim();

            if (!identifier || identifier.length === 0) {
                throw new Error("Identifier must not be empty.");
            }

            const parts = identifier.split(".");

            let target = globalThis as unknown;

            const startIndex = parts[0] === "window" ? 1 : 0;

            for (let i = startIndex; i < parts.length - 1; i++) {
                const part = parts[i];
                if (target == null || typeof target !== "object") {
                    throw new Error(`Cannot read property '${part}' of ${target}`);
                }
                target = (target as Record<string, unknown>)[part];
            }

            const fnName = parts[parts.length - 1];
            const fn = (target as Record<string, unknown>)[fnName];

            if (typeof fn !== "function") {
                throw new Error(`'${identifier}' is not a function.`);
            }

            return Promise.resolve(fn.apply(target, args) as T);
        }
    }
}

// bit-lazy: teardown Extras.disposePreventKeys
