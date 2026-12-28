namespace BitBlazorUI {
    export namespace Utils {

        // What handles the page going back or forward while there are surfaces that close on it. Set by
        // Utils.BackButton.ts as the first of them opens.
        export let _backPopState: ((e: PopStateEvent) => void) | null = null;
    }
}

// bit-trim: markup bit-back-
// Kept for the surfaces that close when the user goes back (the id of a BitBackButtonWatch). A press that only closes one of
// them is kept from the router, whose own listener is on the window too, and Chromium calls the listeners of the window in
// the order they were added, capturing or not. So this one is added as the page loads, ahead of the router's, which comes
// with the runtime of the app; the rest of the script follows once a surface asks for it.
window.addEventListener('popstate', (e: PopStateEvent) => BitBlazorUI.Utils._backPopState?.(e), true);
