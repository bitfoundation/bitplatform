namespace BitBlazorUI {
    // The name constants below must stay aligned with BitAccentColorNames.cs and the inline script
    // in BitAccentColorSsr.cs - the three read and write the same attribute and stores.
    const ATTRIBUTE = 'bit-accent';
    const STORAGE_KEY = 'bit-accent-color';
    const COOKIE_NAME = 'bit-accent-color';
    const CSS_STORAGE_KEY = 'bit-accent-css';
    const STYLE_ELEMENT_ID = 'bit-accent-css';
    // ~400 days, the upper bound modern browsers clamp persistent cookies to. Matches what the
    // core library writes for its own theme-preference cookie.
    const COOKIE_MAX_AGE_SECONDS = 34560000;

    // The BitAccentColorPersistence flags, as the C# enum serializes them.
    const PERSIST_LOCAL_STORAGE = 1;
    const PERSIST_COOKIE = 2;

    export class AccentColor {
        // What apply or clear last left on the document: the bit-accent token (null for no attribute) and the pre-paint
        // CSS (null for no style element). Null until either has run.
        private static _document: { token: string | null, css: string | null } | null = null;

        // The CSP nonce the host page stamped on the style element, kept for when an enhanced navigation takes it away. The
        // first one read: the policy stays the one the document was loaded with, whatever the later responses carry.
        private static _nonce = '';

        private static _dotnetNotifier: DotNetObject | null = null;

        private static _navigationListenerAttached = false;

        /**
         * The persisted accent token, read from the stores the persistence flags enable -
         * localStorage first and the cookie second: when both are written they only diverge when
         * one of them is unavailable (localStorage throws in blocked-storage setups, and a visitor
         * can clear cookies alone), so either one on its own restores the accent.
         */
        public static getPersisted(persistence: number): string | null {
            if (persistence & PERSIST_LOCAL_STORAGE) {
                try {
                    const stored = localStorage.getItem(STORAGE_KEY);
                    if (stored) return stored;
                } catch { }
            }

            return (persistence & PERSIST_COOKIE) ? AccentColor.readCookie() : null;
        }

        /**
         * The value of an attribute of the root element: what the app names the design system of the
         * page in (BitAccentColorConfig.DesignSystemAttribute).
         */
        public static getRootAttribute(name: string): string | null {
            return document.documentElement.getAttribute(name);
        }

        /**
         * Hands over the receiver that applies the accent again after an enhanced navigation (see settleDocument).
         * It is never handed back: a call to one released with its service is let go of (Utils.notifyDotNet).
         */
        public static registerDotNetNotifier(dotnetRef: DotNetObject) {
            AccentColor._dotnetNotifier = dotnetRef;
            AccentColor.attachNavigationListener();
        }

        /**
         * Applies and persists an accent token. Each store the persistence flags enable is
         * (re)written - which also self-heals a divergence left by an unavailable store on an
         * earlier visit - and each disabled one is removed, so changing the persistence
         * configuration leaves no stale copy behind. With setAttribute (the StaticCss and StoredCss
         * strategies) the bit-accent attribute is set for the StaticCss stylesheet to key on;
         * without it (the None strategy) the attribute is removed instead. A css payload (the
         * StoredCss strategy) refreshes the localStorage snapshot (persistence permitting) and the
         * in-document style element; no payload (the other strategies) drops both - so switching
         * strategies leaves no stale attribute or snapshot behind either.
         */
        public static apply(token: string, css: string | null, version: string | null, setAttribute: boolean, persistence: number) {
            if (!token) return;

            if (persistence & PERSIST_LOCAL_STORAGE) {
                try { localStorage.setItem(STORAGE_KEY, token); } catch { }
            } else {
                try { localStorage.removeItem(STORAGE_KEY); } catch { }
            }

            if (persistence & PERSIST_COOKIE) {
                AccentColor.writeCookie(token);
            } else {
                AccentColor.deleteCookie();
            }

            if (css) {
                // The snapshot is a localStorage entry, so it honors the same flag as the token;
                // the in-document style element is not persistence, it just keeps this page's
                // pre-paint style current.
                if (persistence & PERSIST_LOCAL_STORAGE) {
                    try { localStorage.setItem(CSS_STORAGE_KEY, JSON.stringify({ v: version || '', a: token, css: css })); } catch { }
                } else {
                    try { localStorage.removeItem(CSS_STORAGE_KEY); } catch { }
                }
            } else {
                try { localStorage.removeItem(CSS_STORAGE_KEY); } catch { }
            }

            AccentColor.setDocument(setAttribute ? token : null, css || null);
        }

        /**
         * Reverts to the packaged palette: removes the attribute, both stores, the snapshot and any
         * accent style element. With nothing persisted, the next load simply paints the default.
         */
        public static clear() {
            try { localStorage.removeItem(STORAGE_KEY); } catch { }
            try { localStorage.removeItem(CSS_STORAGE_KEY); } catch { }

            AccentColor.deleteCookie();

            AccentColor.setDocument(null, null);
        }

        private static setDocument(token: string | null, css: string | null) {
            AccentColor._document = { token, css };
            AccentColor.writeDocument();
            AccentColor.attachNavigationListener();
        }

        private static writeDocument() {
            if (!AccentColor._document) return;

            const { token, css } = AccentColor._document;
            const root = document.documentElement;

            if (token === null) {
                root.removeAttribute(ATTRIBUTE);
            } else if (root.getAttribute(ATTRIBUTE) !== token) {
                root.setAttribute(ATTRIBUTE, token);
            }

            if (css === null) {
                AccentColor.removeStyleElements();
                return;
            }

            const elements = AccentColor.getStyleElements();
            if (elements.length > 0 && !AccentColor._nonce) {
                // Browsers hide the nonce content attribute, hence the IDL property first.
                AccentColor._nonce = (elements[0] as HTMLElement).nonce || elements[0].getAttribute('nonce') || '';
            }

            if (elements.length !== 1 || elements[0].textContent !== css) {
                AccentColor.upsertStyleElement(css);
            }
        }

        private static attachNavigationListener() {
            if (AccentColor._navigationListenerAttached) return;

            const blazor = (window as any).Blazor;
            if (typeof blazor?.addEventListener !== 'function') return;

            blazor.addEventListener('enhancedload', () => AccentColor.settleDocument());
            AccentColor._navigationListenerAttached = true;
        }

        // Blazor's DOM sync of an enhanced navigation drops what the server did not render: the bit-accent attribute, the
        // style element and the tokens written inline on the body. The first two are put back here, in the very task of
        // the sync, so the CSS strategies paint the next page in the accent from its first frame. The tokens
        // depend on the design system of that page, so .NET derives and writes them again - asked once every other
        // listener has run, since one of them may be the app's own that names the design system.
        private static settleDocument() {
            AccentColor.writeDocument();

            const notifier = AccentColor._dotnetNotifier;
            if (notifier) {
                queueMicrotask(() => Utils.notifyDotNet(notifier, 'NotifyEnhancedLoad'));
            }
        }

        private static writeCookie(value: string) {
            // Cookies are how the preference reaches the server, which needs it to prerender the page
            // the way the visitor left it - localStorage is unreachable from there. Lax + the 400-day
            // cap browsers clamp to, mirroring the core library's theme-preference cookie.
            try {
                const secure = location.protocol === 'https:' ? '; Secure' : '';
                document.cookie = `${COOKIE_NAME}=${encodeURIComponent(value)}; path=/; max-age=${COOKIE_MAX_AGE_SECONDS}; SameSite=Lax${secure}`;
            } catch { }
        }

        private static deleteCookie() {
            try {
                const secure = location.protocol === 'https:' ? '; Secure' : '';
                document.cookie = `${COOKIE_NAME}=; path=/; max-age=0; SameSite=Lax${secure}`;
            } catch { }
        }

        private static readCookie(): string | null {
            try {
                const prefix = `${COOKIE_NAME}=`;
                const match = document.cookie.split(';').map(c => c.trim()).find(c => c.startsWith(prefix));
                if (!match) return null;

                try {
                    return decodeURIComponent(match.substring(prefix.length));
                } catch {
                    return match.substring(prefix.length);
                }
            } catch {
                return null;
            }
        }

        private static upsertStyleElement(css: string) {
            // A single element owns the pre-paint palette, whether it was emitted by the server,
            // injected by the inline head script, or created here - so drop every existing one
            // (duplicates are possible when a server-emitted style and a script-injected snapshot
            // met in one document) and append one fresh element. textContent keeps the payload
            // inert - it is never parsed as markup.
            // The element being replaced carries the CSP nonce the host page stamped on it (see
            // BitAccentColorHead.Nonce), so carry it over - dropping it would get the replacement
            // blocked under a style-src 'nonce-...' policy on the first accent pick.
            AccentColor.removeStyleElements();

            const element = document.createElement('style');
            element.id = STYLE_ELEMENT_ID;
            if (AccentColor._nonce) element.setAttribute('nonce', AccentColor._nonce);
            element.textContent = css;
            document.head.appendChild(element);
        }

        private static getStyleElements() {
            return document.querySelectorAll(`style[id="${STYLE_ELEMENT_ID}"]`);
        }

        private static removeStyleElements() {
            AccentColor.getStyleElements().forEach(element => element.remove());
        }
    }
}
