var BitButil = (window as any).BitButil = (window as any).BitButil || {};

(function (butil: any) {
    // Blazor sends an unset member as null, which the browser would share as the text "null" (or, for the
    // url, as a link ending in /null).
    function toShareData(data: any): ShareData {
        return butil.utils.pick(data, ['title', 'text', 'url']);
    }

    butil.navigator = {
        // Chromium-only; 0 stands for unknown, as undefined does not convert to a .NET number.
        deviceMemory() { return (window.navigator as any).deviceMemory ?? 0 },
        hardwareConcurrency() { return window.navigator.hardwareConcurrency },
        language() { return window.navigator.language },
        languages() { return window.navigator.languages },
        maxTouchPoints() { return window.navigator.maxTouchPoints },
        onLine() { return window.navigator.onLine },
        pdfViewerEnabled() { return window.navigator.pdfViewerEnabled },
        userAgent() { return window.navigator.userAgent },
        webdriver() { return window.navigator.webdriver },
        cookieEnabled() { return window.navigator.cookieEnabled },
        doNotTrack() {
            // Firefox reports an unset preference as 'unspecified'.
            const value = (window.navigator as any).doNotTrack;
            return value === 'unspecified' ? null : value ?? null;
        },
        // Sticky = the user has interacted at some point (unlocks autoplay, storage access);
        // transient = an interaction is still "fresh" enough to open a popup or read the clipboard.
        userActivation() {
            const ua = (window.navigator as any).userActivation;
            if (!ua) return null;
            return { hasBeenActive: !!ua.hasBeenActive, isActive: !!ua.isActive };
        },
        // navigator.scheduling is Chromium-only; where it is missing the honest answer is "no
        // pending input", which is also the answer that keeps a yield loop running rather than
        // stalling it. So this only ever lets a caller yield sooner - the caller still owes the
        // loop a deadline or a periodic yield of its own.
        isInputPending(includeContinuous: boolean) {
            const scheduling = (window.navigator as any).scheduling;
            if (!scheduling || typeof scheduling.isInputPending !== 'function') return false;
            return scheduling.isInputPending({ includeContinuous: !!includeContinuous });
        },
        canShare(data?: any) {
            // The browser answers false to a call without data, so the question "can this page share at all" is
            // asked with an empty text, which is the least that share() accepts.
            const shareData = data === undefined ? { text: '' } : toShareData(data);
            if (typeof window.navigator.canShare === 'function') return window.navigator.canShare(shareData);

            // Neither exists on desktop Firefox among others. A share() without a canShare(), e.g. from a
            // polyfill, takes anything that is not empty.
            return typeof window.navigator.share === 'function' && Object.keys(shareData).length > 0;
        },
        clearAppBadge() { return (window.navigator as any).clearAppBadge?.() },
        sendBeacon(url: string, data?: any) {
            // A C# object, dictionary or list arrives as a plain object or array, which the browser would send as
            // '[object Object]'. Bytes and references to a Blob or FormData arrive as themselves and pass through.
            const prototype = data !== null && typeof data === 'object' ? Object.getPrototypeOf(data) : undefined;
            const isJson = Array.isArray(data) || prototype === Object.prototype;
            return window.navigator.sendBeacon(url, isJson ? JSON.stringify(data) : data ?? undefined);
        },
        setAppBadge(contents?: number) { return (window.navigator as any).setAppBadge?.(contents ?? undefined) },
        share(data) { return window.navigator.share(toShareData(data)) },
        async shareFiles(title?: string, text?: string, url?: string, files?: any[]) {
            if (typeof window.navigator.share !== 'function' || !files?.length) return false;
            const fileObjects = files.map(f => new File([butil.utils.arrayToBuffer(f.data)], f.name, { type: f.mimeType || 'application/octet-stream' }));
            const data: any = { files: fileObjects };
            if (title) data.title = title;
            if (text) data.text = text;
            if (url) data.url = url;

            // canShare is a quick gate: rejected sets cause share() to throw on some browsers.
            if (typeof window.navigator.canShare === 'function' && !window.navigator.canShare(data)) return false;

            try {
                await window.navigator.share(data);
                return true;
            } catch {
                // AbortError when the user cancels, NotAllowedError if files were forbidden.
                return false;
            }
        },
        vibrate(pattern) {
            // Missing on Safari and desktop Firefox.
            if (typeof window.navigator.vibrate !== 'function') return false;
            return window.navigator.vibrate(pattern);
        },
        canRegisterProtocolHandler() { return typeof window.navigator.registerProtocolHandler === 'function' },
        registerProtocolHandler(scheme: string, url: string) {
            if (typeof window.navigator.registerProtocolHandler !== 'function') return false;
            try {
                window.navigator.registerProtocolHandler(scheme, url);
                return true;
            } catch {
                // A disallowed scheme, a url outside the origin, or a url with no %s placeholder.
                return false;
            }
        },
        unregisterProtocolHandler(scheme: string, url: string) {
            // Non-standard and Chromium-only; a browser without it simply leaves the handler in
            // place, which the user can still remove from site settings.
            const unregister = (window.navigator as any).unregisterProtocolHandler;
            if (typeof unregister !== 'function') return false;
            try {
                unregister.call(window.navigator, scheme, url);
                return true;
            } catch {
                return false;
            }
        },
        canGetInstalledRelatedApps() { return typeof (window.navigator as any).getInstalledRelatedApps === 'function' },
        async getInstalledRelatedApps() {
            const get = (window.navigator as any).getInstalledRelatedApps;
            if (typeof get !== 'function') return [];
            try {
                const apps = await get.call(window.navigator);
                return (apps ?? []).map((a: any) => ({
                    id: a.id ?? '',
                    platform: a.platform ?? '',
                    url: a.url ?? '',
                    version: a.version ?? ''
                }));
            } catch {
                // Not a secure context, or the manifest declares no related applications.
                return [];
            }
        }
    };
}(BitButil));