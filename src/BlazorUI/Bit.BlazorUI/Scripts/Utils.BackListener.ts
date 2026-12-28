namespace BitBlazorUI {
    export namespace Utils {

        // The property of history.state an entry is marked with, merged into what the router keeps there
        // (see Utils.BackButton.ts).
        export const BACK_STATE = '_bitBack';

        // What handles the page going back or forward while there are surfaces that close on it. Set by
        // Utils.BackButton.ts as the first of them opens.
        export let _backPopState: ((e: PopStateEvent) => void) | null = null;

        // The mark of the entry the page is at, for as long as no surface has opened: a page reloaded with one open comes
        // back on the entry of that surface, which is still in the history while the surface is not on the page.
        export let _backMark: { group: string, depth: number, scroll: ScrollRestoration } | undefined = history.state?.[BACK_STATE];

        export function passBackEntry(e: PopStateEvent) {
            const left = Utils._backMark;
            const mark = Utils._backMark = history.state?.[Utils.BACK_STATE];

            if (!left || !mark || left.group !== mark.group || left.depth === mark.depth) return;

            // From one entry of a page to another of the same page: nothing is open that would close, so the press goes on to
            // where it was meant to. The router is not told: to it nothing has moved, and undoing a move of nothing, as it does
            // to ask a navigation guard, is a history.go(0), which reloads the page.
            e.stopImmediatePropagation();

            // Not before the event is over (see Utils.landOnBackEntry).
            setTimeout(() => {
                history.scrollRestoration = mark.scroll;
                history.go(mark.depth < left.depth ? mark.depth - left.depth : 1);
            });
        }
    }

    // bit-trim: markup bit-back-
    // Kept for the surfaces that close when the user goes back (the id of a BitBackButtonWatch). A press that only closes one
    // of them is kept from the router, whose own listener is on the window too, and Chromium calls the listeners of the window
    // in the order they were added, capturing or not. So this one is added as the page loads, ahead of the router's, which
    // comes with the runtime of the app; the rest of the script follows once a surface asks for it. The listener of Blazor's
    // enhanced navigation is added by blazor.web.js itself, and acts where the app has no interactive router: there this
    // script has to be loaded first (see the CloseOnBack of BitModal).
    window.addEventListener('popstate', (e: PopStateEvent) => (Utils._backPopState ?? Utils.passBackEntry)(e), true);

    // A navigation of the app leaves the entry without a popstate.
    (window as any).navigation?.addEventListener?.('currententrychange', (e: any) => {
        if (e.navigationType === 'push' || e.navigationType === 'replace') Utils._backMark = history.state?.[Utils.BACK_STATE];
    });
}
