namespace BitBlazorUI {
    export namespace Utils {

        // The surfaces that close when the user goes back (CloseOnBack of BitModal, BitDialog and BitPanel).
        //
        // Each open one is given an entry of its own in the browser's history, at the url the page is already at, so going
        // back lands on the page itself rather than on the one before it. The entries of one page are a group: every one
        // carries the id of the group and its depth in it, the page's own entry being depth 0, and the script keeps the
        // depth the page is at equal to the number of open surfaces. A depth is all an entry stands for - never a
        // particular surface - so surfaces can close in any order.

        // The property of history.state an entry is marked with, merged into what the router keeps there.
        export const BACK_STATE = '_bitBack';

        // How long an entry outlives the surface it was added for. A surface that closes is often followed by another one
        // opening, which takes the entry over, or by a navigation, which a history.back() still under way would undo.
        export const BACK_DELAY = 100;

        // `state` of a layer: open; asking, while .NET is deciding on a press that has already taken its entry; held, the
        // same with the entry given back, for a guard that takes its time (a confirmation shown to the user).
        export const _back = {
            layers: [] as { id: string, dotnetObj: DotNetObject, state: 'open' | 'asking' | 'held' }[],
            // The group and depth of the entry the page is at, as last seen; no group when it is not one of ours.
            group: null as string | null,
            depth: 0,
            // How many entries of the group are known to be ahead: the ones going back has left.
            ahead: 0,
            // The url and the state of that entry, which tell a navigation that replaced it from one that left it.
            href: '',
            state: null as any,
            // The history.go of the script's own that has not landed yet.
            traversal: null as { to: number, from: number, length: number, timer: number, pushed: { state: any, url: string }[], recovering?: boolean } | null,
            timer: 0
        };

        // Gives an open surface its entry, and calls its OnBack once the user goes back over it. OnBack answers whether the
        // surface closed: one that did not is given its entry back, so the page is not left on the next press either.
        export function watchBackButton(id: string, dotnetObj: DotNetObject) {
            const back = Utils._back;
            const layer = { id, dotnetObj, state: 'open' as const };

            const index = back.layers.findIndex(l => l.id === id);
            if (index < 0) back.layers.push(layer); else back.layers[index] = layer;

            // From here on for good: the entries outlive the surfaces they were added for.
            if (!Utils._backPopState) {
                Utils._backPopState = Utils.handleBackPopState;
                (window as any).navigation?.addEventListener?.('currententrychange', Utils.handleBackEntryChange);
            }

            Utils.settleBackEntries();
        }

        // Takes the entry of a surface that closed some other way out of the history again.
        export function unwatchBackButton(id: string) {
            const back = Utils._back;
            const index = back.layers.findIndex(l => l.id === id);
            if (index < 0) return;

            back.layers.splice(index, 1);
            Utils.settleBackEntriesLater();
        }

        // The app navigated with a surface still open: the entry it had belongs to the page that was left, so it is given
        // one on top of the page the app is at now.
        export function syncBackButton() {
            Utils.settleBackEntries();
        }

        export function _heldBackLayers() {
            return Utils._back.layers.filter(l => l.state !== 'asking');
        }

        export function settleBackEntriesLater() {
            clearTimeout(Utils._back.timer);
            Utils._back.timer = window.setTimeout(() => Utils.settleBackEntries(), Utils.BACK_DELAY);
        }

        // Brings the entries in line with the surfaces that are open. `restore` takes a refused press back by going forward
        // to the entry it left rather than by adding one: a browser may skip an entry added without the user having
        // touched the page since, and the guard would then hold only the first press.
        export function settleBackEntries(restore?: boolean) {
            const back = Utils._back;

            // Where the traversal lands settles again.
            if (back.traversal) return;

            try {
                Utils.locateBackEntry();

                const wanted = Utils._heldBackLayers().length;

                if (back.group === null) {
                    if (wanted === 0) return;

                    const state = history.state;
                    // A state that is not an object has no room for the mark, so Back is left to the browser.
                    if (state !== null && typeof state !== 'object') return;

                    back.group = Date.now().toString(36) + Math.random().toString(36).slice(2, 8);
                    Utils.writeBackEntry({ group: back.group, depth: 0, scroll: history.scrollRestoration });
                }

                if (back.depth > wanted) {
                    Utils.traverseBackEntries(wanted - back.depth);
                } else if (back.depth < wanted) {
                    if (restore && back.ahead >= wanted - back.depth) {
                        Utils.traverseBackEntries(wanted - back.depth);
                    } else {
                        Utils.pushBackEntries(wanted);
                    }
                }
            } catch (e) { console.error("BitBlazorUI.Utils.settleBackEntries:", e); }
        }

        // Reads which entry the page is at, since a navigation of the app changes it without an event.
        export function locateBackEntry() {
            const back = Utils._back;
            const state = history.state;
            const mark = state?.[Utils.BACK_STATE];

            if (mark) {
                if (mark.group !== back.group) back.ahead = 0;
                back.group = mark.group;
                back.depth = mark.depth;
            } else if (back.group !== null && state !== null && typeof state === 'object' && (state._index ?? 0) === (back.state?._index ?? 0)) {
                // The router numbers the entries it pushes, so one of the same number is the entry the page was at with its
                // state and url replaced (a NavigateTo with replace, a filter kept in the query string), mark and all.
                Utils.writeBackEntry({ group: back.group, depth: back.depth, scroll: history.scrollRestoration });
            } else {
                back.group = null;
                back.depth = back.ahead = 0;
            }

            back.href = location.href;
            back.state = history.state;
        }

        export function writeBackEntry(mark: { group: string, depth: number, scroll: ScrollRestoration }, state?: any, url?: string) {
            history.replaceState(Object.assign({}, state ?? history.state, { [Utils.BACK_STATE]: mark }), '', url);
            Utils._back.state = history.state;
        }

        export function pushBackEntries(depth: number) {
            const back = Utils._back;

            while (back.depth < depth) {
                const state = history.state;
                const mark = Object.assign({}, state[Utils.BACK_STATE], { depth: back.depth + 1 });

                // The entry left behind does not restore its scroll position: the page never went away, and what the user
                // scrolled behind a modeless surface stays where it is. The one on top restores it as the page's own did,
                // for a page come back to from the next one.
                history.scrollRestoration = 'manual';
                history.pushState(Object.assign({}, state, { [Utils.BACK_STATE]: mark }), '');
                history.scrollRestoration = mark.scroll;

                back.depth++;
                back.ahead = 0;
            }

            back.href = location.href;
            back.state = history.state;
        }

        export function traverseBackEntries(delta: number) {
            const back = Utils._back;
            Utils.goBackEntries(delta, { to: back.depth + delta, from: back.depth });
        }

        export function goBackEntries(delta: number, traversal: { to: number, from: number, recovering?: boolean }) {
            const back = Utils._back;

            const giveUp = () => {
                back.traversal = null;
                back.ahead = 0;
                Utils.settleBackEntries();
            };

            const started: NonNullable<typeof Utils._back.traversal> = Object.assign({
                length: history.length,
                pushed: [],
                // One that lands does so within milliseconds. Going where there is no entry raises nothing at all, and nor does
                // one that Firefox drops for a navigation right behind it: neither may hold everything after it, and the
                // latter not for long, since the next press of the user would be taken for it.
                timer: window.setTimeout(() => {
                    if (started.pushed.length > 0 || history.length > started.length) giveUp();
                    else started.timer = window.setTimeout(giveUp, 1700);
                }, 300)
            }, traversal);

            back.traversal = started;

            history.go(delta);
        }

        // The app navigated while a traversal of the script's own is on its way, which is about to take the page back from
        // there. What it navigated to is kept, to be put back where the traversal lands: Chromium forgets the entry, and
        // its history.length with it.
        export function handleBackEntryChange(e: any) {
            const back = Utils._back;
            const traversal = back.traversal;
            if (!traversal || traversal.recovering) return;

            const entry = { state: history.state, url: location.href };

            if (e.navigationType === 'push') {
                traversal.pushed.push(entry);
            } else if (e.navigationType === 'replace') {
                if (traversal.pushed.length > 0) {
                    traversal.pushed[traversal.pushed.length - 1] = entry;
                } else {
                    // The url of the page behind the surface, which the entry landed on is given (landOnBackEntry).
                    back.href = entry.url;
                    back.state = entry.state;
                }
            }
        }

        // The page arrived at an entry of the group it was already in: the same page, at another depth.
        export function landOnBackEntry(mark: { group: string, depth: number, scroll: ScrollRestoration }) {
            const back = Utils._back;

            back.ahead = Math.max(0, back.ahead + back.depth - mark.depth);
            back.depth = mark.depth;

            // The entry has the url the page had when the surface opened. Where the app has replaced it since, the page is
            // the one of the later url, and the address bar follows it.
            if (location.href !== back.href) Utils.writeBackEntry(mark, back.state, back.href);

            back.href = location.href;
            back.state = history.state;

            // The entry is the one on top again, which restores the scroll position as the page's own does (pushBackEntries).
            // Not before the event is over: WebKit reads it only then, and would scroll the page back to where it was when
            // the surface opened.
            setTimeout(() => {
                const current = history.state?.[Utils.BACK_STATE];
                if (current && current.group === mark.group && current.depth === mark.depth) history.scrollRestoration = mark.scroll;
            });
        }

        export function handleBackPopState(e: PopStateEvent) {
            const back = Utils._back;
            const mark = history.state?.[Utils.BACK_STATE];

            try {
                const traversal = back.traversal;
                if (traversal) {
                    back.traversal = null;
                    clearTimeout(traversal.timer);

                    if (traversal.recovering) {
                        // Back on the page the app navigated to, which the router never heard was left.
                        e.stopImmediatePropagation();
                        Utils.settleBackEntries();
                        return;
                    }

                    if (mark && mark.group === back.group) {
                        if (traversal.pushed.length > 0) {
                            // The app navigated while this was on its way, and has just been taken back from there. The
                            // router is on that page already, and never hears of any of it.
                            e.stopImmediatePropagation();
                            traversal.pushed.forEach(entry => history.pushState(entry.state, '', entry.url));
                            Utils.settleBackEntries();
                            return;
                        }

                        const pushed = history.length - traversal.length;

                        if (traversal.to < traversal.from && pushed > 0) {
                            // The same in a browser without the Navigation API, where the entry is still ahead.
                            e.stopImmediatePropagation();
                            Utils.goBackEntries(traversal.from - mark.depth + pushed, { to: 0, from: 0, recovering: true });
                            return;
                        }

                        if (mark.depth === traversal.to) {
                            e.stopImmediatePropagation();
                            Utils.landOnBackEntry(mark);
                            Utils.settleBackEntries();
                            return;
                        }
                    }
                }

                const inside = !!mark && mark.group === back.group;

                if (inside && mark.depth > back.depth) {
                    // Forward, onto the entry of a surface that has closed: there is nothing to see on it, so it is passed
                    // over when something is known to come after it, and left the way it was come from when not.
                    e.stopImmediatePropagation();
                    Utils.landOnBackEntry(mark);

                    if (mark.depth > Utils._heldBackLayers().length && (window as any).navigation?.canGoForward) {
                        history.go(1);
                    } else {
                        Utils.settleBackEntries();
                    }
                    return;
                }

                if (inside && back.layers.length > 0) {
                    // The user went back over the entries of open surfaces. The page is the same one, so the router is not
                    // told: it would render the page again, which loses its state in an app whose Router has a Navigating
                    // template, and ask the app's navigation guards about a page nobody is leaving.
                    e.stopImmediatePropagation();

                    const passed = Utils._heldBackLayers().slice(mark.depth).reverse();
                    Utils.landOnBackEntry(mark);

                    const deciding = passed.some(l => l.state === 'held');
                    passed.filter(l => l.state === 'open').forEach(l => Utils.askBackLayer(l));

                    // Still deciding on an earlier press: this one is no other answer.
                    if (deciding) Utils.settleBackEntries(true);
                    return;
                }

                // Any other navigation, which is the router's.
                back.group = mark ? mark.group : null;
                back.depth = mark ? mark.depth : 0;
                back.ahead = 0;
                back.href = location.href;
                back.state = history.state;

                // Back from a page that was opened from inside a surface: its entry is still there, one press that would do
                // nothing. Left later, so the router has settled first - a navigation guard takes the user forth and back.
                if (mark && mark.depth > Utils._heldBackLayers().length) Utils.settleBackEntriesLater();
            } catch (ex) { console.error("BitBlazorUI.Utils.handleBackPopState:", ex); }
        }

        export async function askBackLayer(layer: { id: string, dotnetObj: DotNetObject, state: 'open' | 'asking' | 'held' }) {
            const back = Utils._back;

            layer.state = 'asking';

            const hold = window.setTimeout(() => {
                if (layer.state !== 'asking' || !back.layers.includes(layer)) return;
                layer.state = 'held';
                Utils.settleBackEntries(true);
            }, Utils.BACK_DELAY);

            // An app that cannot answer - a circuit that is gone - must not keep the user on the page.
            let closed = true;
            try {
                closed = await layer.dotnetObj.invokeMethodAsync<boolean>('OnBack');
            } catch { }

            clearTimeout(hold);

            // Closed, or opened again, while it was answering.
            if (!back.layers.includes(layer)) return;

            if (closed) {
                back.layers.splice(back.layers.indexOf(layer), 1);
                Utils.settleBackEntriesLater();
            } else {
                layer.state = 'open';
                Utils.settleBackEntries(true);
            }
        }
    }
}

// bit-lazy: teardown Utils.unwatchBackButton
