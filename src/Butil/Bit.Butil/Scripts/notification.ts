var BitButil = (window as any).BitButil = (window as any).BitButil || {};

(function (butil: any) {
    const _tracked: { [id: string]: Notification } = {};

    butil.notification = {
        isSupported,
        getPermission,
        requestPermission,
        show,
        showTracked,
        close,
        dispose,
        disposeAll
    };

    function isSupported() {
        return ('Notification' in window);
    }

    // Where the API is missing (e.g. an iOS page not installed to the home screen) the bare
    // `Notification` reference throws. Nothing can be shown there, which is what "denied" tells a caller.
    function getPermission() {
        return isSupported() ? Notification.permission : 'denied';
    }

    async function requestPermission() {
        return isSupported() ? await Notification.requestPermission() : 'denied';
    }

    function normalize(options?: NotificationOptions) {
        if (!options) return options;
        for (const key in options) {
            if (Object.prototype.hasOwnProperty.call(options, key) && (options as any)[key] === null) {
                (options as any)[key] = undefined;
            }
        }
        return options;
    }

    // Takes Butil's own `focusOnClick` off the options (it is not a browser option) and reports it;
    // it defaults to true, including when no options were passed.
    function takeFocusOnClick(options?: NotificationOptions) {
        if (!options) return true;
        const focus = (options as any).focusOnClick !== false;
        delete (options as any).focusOnClick;
        return focus;
    }

    // Desktop Chrome raises the window on a notification click but switches to the page's tab only when
    // the page calls window.focus() inside the click handler; a .NET callback runs after the handler
    // returns, too late for that. Firefox focuses the tab on its own.
    function focusPage() {
        try { window.focus(); } catch { /* focus is best-effort */ }
    }

    function show(title: string, options?: NotificationOptions) {
        normalize(options);
        const focusOnClick = takeFocusOnClick(options);
        try {
            const n = new Notification(title, options);
            // A notification with a click listener is kept alive while it is on screen, so this
            // fire-and-forget toast still gets its click.
            if (focusOnClick) n.onclick = focusPage;
        } catch (e) {
            navigator.serviceWorker?.getRegistration().then(reg => {
                reg?.showNotification(title, options);
            });
        }
    }

    function showTracked(id: string, title: string, options: NotificationOptions | undefined, dotNetRef: any) {
        normalize(options);
        const focusOnClick = takeFocusOnClick(options);
        try {
            const n = new Notification(title, options);
            _tracked[id] = n;
            n.onclick = () => {
                // Focus first: only inside this handler does the click's activation allow it.
                if (focusOnClick) focusPage();
                butil.utils.dispatch(dotNetRef, 'InvokeNotificationClick', id);
            };
            n.onshow = () => butil.utils.dispatch(dotNetRef, 'InvokeNotificationShow', id);
            n.onclose = () => {
                // `close` fires for both natural dismiss and programmatic close(id), so this is the
                // single cleanup point: notify .NET (which also drops the C# listener) then purge the
                // JS-side entry so neither side accumulates references for the service lifetime.
                butil.utils.dispatch(dotNetRef, 'InvokeNotificationClose', id);
                untrack(id);
            };
            n.onerror = () => butil.utils.dispatch(dotNetRef, 'InvokeNotificationError', id);
        } catch {
            // Service-worker fallback can't be tracked the same way (the toast is owned by the SW, and
            // its clicks reach the SW's `notificationclick`, not this page) - fire show + error so
            // callers can detect graceful degradation.
            navigator.serviceWorker?.getRegistration().then(reg => {
                reg?.showNotification(title, options);
                butil.utils.dispatch(dotNetRef, 'InvokeNotificationShow', id);
            }).catch(() => butil.utils.dispatch(dotNetRef, 'InvokeNotificationError', id));
        }
    }

    function close(id: string) {
        const n = _tracked[id];
        if (!n) return;
        // Triggers the `close` event, whose handler removes the entry from _tracked and drops the
        // C# listener - keeping Close() and natural dismiss on the same cleanup path.
        try { n.close(); } catch { /* already closed */ }
    }

    function untrack(id: string) {
        const n = _tracked[id];
        if (!n) return;
        delete _tracked[id];
        n.onclick = null; n.onshow = null; n.onclose = null; n.onerror = null;
    }

    function dispose(id: string) {
        const n = _tracked[id];
        if (!n) return;
        try { n.close(); } catch { /* already closed */ }
        untrack(id);
    }

    function disposeAll(ids: string[]) {
        (ids || []).forEach(dispose);
    }

}(BitButil));