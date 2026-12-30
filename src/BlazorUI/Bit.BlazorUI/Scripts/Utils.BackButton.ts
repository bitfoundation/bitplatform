namespace BitBlazorUI {
    export namespace Utils {

        // The surfaces that close when the user goes back (CloseOnBack of BitModal, BitDialog, BitPanel and
        // BitNavPanel).
        //
        // Each open one is given an entry of its own in the browser's history, at the url the page is already at, so going
        // back lands on the page itself rather than on the one before it. The entries of one page are a group: every one
        // carries the id of the group and its depth in it, the page's own entry being depth 0, and the script keeps the
        // depth the page is at equal to the number of open surfaces. A depth is all an entry stands for - never a
        // particular surface - so surfaces can close in any order. (For a while there can be fewer entries than surfaces: see
        // settleBackEntries.)
        //
        // The router numbers the entries it pushes (_index), and the ones added here carry the number of the page's own. So it
        // never hears of a move within a group: to it nothing has moved, and undoing that, as it does to ask a navigation
        // guard, is a history.go(0), which reloads the page.

        // How long an entry outlives the surface it was added for. A surface that closes is often followed by another one
        // opening, which takes the entry over, or by a navigation, which a history.back() still under way would undo.
        export const BACK_DELAY = 100;

        // How long .NET has to say it heard of a press (acknowledgeBackPress) before the next one asks it again.
        export const BACK_HEARD_DELAY = 3000;

        // The answers of OnBack: the surface stays, the press closed it, or it was closed already.
        export const BACK_STAYED = 0;
        export const BACK_CLOSED = 1;
        export const BACK_WAS_CLOSED = 2;

        // `state` of a layer: open; asking, while .NET is deciding on a press that has already taken its entry; held, the
        // same with the entry given back, for a guard that takes its time (a confirmation shown to the user).
        export const _back = {
            layers: [] as BitBackLayer[],
            // The group and depth of the entry the page is at, as last seen; no group when it is not one of ours.
            group: null as string | null,
            depth: 0,
            // How many entries of the group are known to be ahead: the ones going back has left.
            ahead: 0,
            // The url and the state of that entry, which tell a navigation that replaced it from one that left it.
            href: '',
            state: null as any,
            // The history.go of the script's own that has not landed yet.
            traversal: null as { to: number, from: number, length: number, timer: number, pushed: { state: any, url: string }[], place: BitBackPlace, recovering?: boolean, restore?: boolean } | null,
            // The group left by a press that came before the last one was decided on (holdBackPress).
            pressed: null as string | null,
            timer: 0,
            // Whether the settling that is waiting for the timer is to restore (settleBackEntries).
            timerRestore: false,
            // Whether another document is on its way (a link to another site, an address the router does not serve): a move of
            // the script's own would cancel it, and an entry added now would be one of the page being left. Where it never
            // comes - a download, a tel: link, which nothing tells of - the next press or the next surface ends it, and until
            // then a press passes over the entries that are left (handleBackPopState). Needs the Navigation API.
            leaving: false,
            // Where the page was as the move under way began (readBackPlace). Firefox has dropped the focus by the popstate.
            // Of the Navigation API too: without it the popstate is the first there is to hear.
            place: null as BitBackPlace | null,
            // Where the page is in the history and the number the router gave that entry, whether a script asked for the last
            // traversal, whether the browser is known to tell (WebKit says of every one that the user did), and the jump the
            // router may be about to undo (correctBackJump). All of the Navigation API.
            at: -1,
            index: 0,
            scripted: false,
            tells: false,
            jump: null as { short: number, to: number, time: number } | null
        };

        // Gives an open surface its entry, and calls its OnBack once the user goes back over it. OnBack answers whether the
        // surface closed (BACK_*): one that did not is given its entry back, so the page is not left on the next press either.
        // surfaceId is an element of the surface, which tells what covers it.
        export function watchBackButton(id: string, dotnetObj: DotNetObject, surfaceId: string) {
            const back = Utils._back;
            const layer: BitBackLayer = { id, surfaceId, dotnetObj, state: 'open' };

            const index = back.layers.findIndex(l => l.id === id);
            if (index < 0) back.layers.push(layer); else back.layers[index] = layer;

            back.leaving = false;

            // From here on for good: the entries outlive the surfaces they were added for.
            if (!Utils._backPopState) {
                Utils._backPopState = Utils.handleBackPopState;

                const navigation = (window as any).navigation;
                navigation?.addEventListener?.('currententrychange', Utils.handleBackEntryChange);
                navigation?.addEventListener?.('navigate', (e: any) => {
                    if (e.destination?.sameDocument === false) back.leaving = true;

                    if (e.navigationType !== 'traverse') return;
                    back.scripted = !e.userInitiated;
                    back.tells ||= back.scripted;
                    back.place = Utils.readBackPlace();
                });
                // Come back to as it was left (the back/forward cache).
                window.addEventListener('pageshow', e => {
                    if (!e.persisted) return;
                    back.leaving = false;
                    Utils.settleBackEntriesLater();
                });
                Utils.trackBackEntry();
            }

            // One that only marks itself as a surface (data-bit-surface) makes no call of its own as it opens, which where
            // scripts load lazily is what would have the ones already open in the stack (see stackSurface).
            Utils.stackSurface();

            Utils.settleBackEntries();
        }

        // Takes the entry of a surface that closed some other way out of the history again.
        export function unwatchBackButton(id: string) {
            const back = Utils._back;
            const index = back.layers.findIndex(l => l.id === id);
            if (index < 0) return;

            back.layers.splice(index, 1);
            Utils.settleBackEntriesLater();
            Utils.passBackPress();
        }

        // The app navigated with a surface still open: the entry it had belongs to the page that was left, so it is given
        // one on top of the page the app is at now.
        export function syncBackButton() {
            Utils.settleBackEntries();
            // Once more after what the new page adds to the state of its entry as it renders (BitAppShell): without the
            // Navigation API nothing tells of that, and the entry is given this state when it is come back to.
            Utils.settleBackEntriesLater();
        }

        export function _heldBackLayers() {
            return Utils._back.layers.filter(l => l.state !== 'asking');
        }

        export function settleBackEntriesLater(restore?: boolean) {
            const back = Utils._back;

            clearTimeout(back.timer);
            back.timerRestore ||= !!restore;
            back.timer = window.setTimeout(() => {
                const restoring = back.timerRestore;
                back.timerRestore = false;
                Utils.settleBackEntries(restoring);
            }, Utils.BACK_DELAY);
        }

        // Brings the entries in line with the surfaces that are open. `restore` takes a press back by going forward to the
        // entry it left rather than by adding one: a browser may skip an entry added without the user having touched the page
        // since, and the guard would then hold only the first press. The same goes for a surface opened while a press is being
        // decided on - the confirmation of a guard, itself closing on Back. Where there are not enough entries to go forward
        // to, the ones there are do: a press takes one, closes the surface on top, and is given back for the others.
        export function settleBackEntries(restore?: boolean) {
            const back = Utils._back;

            if (back.leaving) return;

            // Where the traversal lands settles again.
            if (back.traversal) {
                back.traversal.restore ||= !!restore;
                return;
            }

            try {
                Utils.locateBackEntry();

                let wanted = Utils._heldBackLayers().length;

                restore ||= back.layers.some(l => l.state !== 'open');
                if (restore) wanted = Math.min(wanted, Math.max(1, back.depth + back.ahead));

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

            // The entry left behind does not restore its scroll position, as when one is added on top of it.
            if (delta > 0) history.scrollRestoration = 'manual';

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
                place: Utils.readBackPlace(),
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

        // Where the focus is and what is scrolled how far. At an url with a fragment, a browser takes a move between two entries
        // of the page for a visit to that part of it: it scrolls there, and drops the focus on the body. The page never went
        // away, so both are put back (restoreBackPlace).
        export function readBackPlace(): BitBackPlace {
            const scrolled = new Set<Element>();
            if (document.scrollingElement) scrolled.add(document.scrollingElement);
            for (let element = Utils.backFragment()?.parentElement; element; element = element.parentElement) {
                if (element.scrollHeight > element.clientHeight || element.scrollWidth > element.clientWidth) scrolled.add(element);
            }

            return {
                fragment: location.hash !== '',
                focused: document.activeElement as HTMLElement | null,
                scrolled: Array.from(scrolled).map(element => ({ element, left: element.scrollLeft, top: element.scrollTop }))
            };
        }

        // The element the fragment of the url names.
        export function backFragment() {
            try {
                return document.getElementById(decodeURIComponent(location.hash.slice(1)));
            } catch { return null; } // no valid encoding, so no id either
        }

        // Once the event is over, after which a browser goes to the fragment, and once more with the next frame, by which every
        // engine has. A focus that is anywhere but on the body has been moved since, and is left where it is.
        export function restoreBackPlace(place: BitBackPlace) {
            if (!place.fragment && location.hash === '') return;

            const restore = () => {
                const { focused } = place;
                if (focused && focused !== document.body && focused.isConnected && (document.activeElement ?? document.body) === document.body) {
                    focused.focus({ preventScroll: true });
                }

                for (const { element, left, top } of place.scrolled) {
                    if (element.scrollLeft !== left || element.scrollTop !== top) element.scrollTo({ left, top, behavior: 'instant' });
                }
            };

            setTimeout(() => {
                restore();
                requestAnimationFrame(restore);
            });
        }

        // The app added an entry or replaced the one the page is at.
        export function handleBackEntryChange(e: any) {
            if (e.navigationType !== 'push' && e.navigationType !== 'replace') return;

            const back = Utils._back;
            const traversal = back.traversal;

            Utils.trackBackEntry();

            if (!traversal) {
                // The script's own.
                if (e.navigationType === 'push' && history.state?.[Utils.BACK_STATE]?.group === back.group && back.group !== null) return;

                const left = back.href;
                Utils.locateBackEntry();

                // The router raises no LocationChanged for a link to a part of the page (syncBackButton), and nothing of
                // the page goes away with it. Not from inside its pushState, which it is not done with.
                if (e.navigationType === 'push' && back.layers.length > 0 && location.hash && left.split('#')[0] === location.href.split('#')[0]) {
                    queueMicrotask(() => Utils.settleBackEntries());
                }
                return;
            }

            if (traversal.recovering) return;

            // A traversal of the script's own is on its way, which is about to take the page back from there. What the app
            // navigated to is kept, to be put back where the traversal lands: Chromium forgets the entry, and its
            // history.length with it.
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

            // The entry has the url and the state the page had when the surface opened. What the app has replaced since - the
            // state alone too (a HistoryEntryState) - is what the page is at now, and the entry follows it.
            Utils.writeBackEntry(mark, back.state, back.href);

            back.href = location.href;
            back.state = history.state;

            // The entry is the one on top again, which restores the scroll position as the page's own does (pushBackEntries).
            // Not before the event is over: WebKit reads it only then, and would scroll the page back to where it was when
            // the surface opened.
            setTimeout(() => {
                // On the way forward again: see traverseBackEntries.
                if (back.traversal && back.traversal.to > back.traversal.from) return;

                const current = history.state?.[Utils.BACK_STATE];
                if (current && current.group === mark.group && current.depth === mark.depth) history.scrollRestoration = mark.scroll;
            });
        }

        // Remembers where in the history the page is.
        export function trackBackEntry() {
            const back = Utils._back;
            back.at = (window as any).navigation?.currentEntry?.index ?? -1;
            back.index = history.state?._index ?? 0;
            back.jump = null;
        }

        // To ask a navigation guard, the router undoes a traversal, and repeats it once it is let through - by as many entries
        // as its own numbers are apart. A jump over the entries added here (from the menu of the Back button) is more than
        // that, so either would end up short of where it was meant to go, on another page than the app is showing. Where the
        // page lands on just that entry because a script asked for it, it is taken the rest of the way, and the router hears of
        // the landing it was waiting for. Answers whether it was. WebKit does not tell who asked, so one right behind the jump
        // counts as well: the router undoes it as it hears of it. (A guard that then takes its time to let the jump through
        // leaves WebKit on a page short of it, shown as it should be.) Needs the Navigation API: without it nothing tells how
        // far the page has come.
        export function correctBackJump() {
            const back = Utils._back;
            const { at, index, jump } = back;

            const landed = (window as any).navigation?.currentEntry?.index ?? -1;

            if (jump && landed === jump.short && (back.scripted || performance.now() - jump.time < 500)) {
                back.jump = null;
                history.go(jump.to - landed);
                return true;
            }

            Utils.trackBackEntry();

            const moved = back.at - at;
            const told = back.index - index;
            if (at >= 0 && back.at >= 0 && told !== 0 && Math.sign(told) === Math.sign(moved) && told !== moved) {
                back.jump = { short: back.at - told, to: at, time: performance.now() };
            }

            return false;
        }

        export function backLayerRoot(layer: { surfaceId: string }) {
            return document.getElementById(layer.surfaceId)?.closest<HTMLElement>(Utils.SURFACES) ?? null;
        }

        // Orders surfaces from the bottom up as the user sees them, whatever order they were watched in (CloseOnBack can be set
        // on one that is open already): one inside another is over it, and any two others go by the stack, where each is as
        // recent as the last one opened inside it (see restackSurfaces).
        export function compareSurfaces(a: HTMLElement, b: HTMLElement) {
            if (a === b) return 0;
            if (a.contains(b)) return -1;
            if (b.contains(a)) return 1;

            const stack = Utils._surfaceStack;
            const recency = (surface: HTMLElement, other: HTMLElement) => {
                const around = stack.filter(s => s.contains(surface) && !s.contains(other));
                const outermost = around.find(s => around.every(o => s.contains(o)));
                return outermost ? Math.max(...stack.map((s, i) => outermost.contains(s) ? i : -1)) : -1;
            };

            return recency(a, b) - recency(b, a);
        }

        // The held layers whose surface is still open on the screen, from the bottom up: one that is closed there is let go of
        // a round trip later on a circuit (unwatchBackButton), and a press in between is not about it.
        export function shownBackLayers() {
            return Utils._heldBackLayers()
                .filter(l => Utils.backLayerRoot(l)?.hasAttribute('inert') === false)
                .sort((a, b) => Utils.compareSurfaces(Utils.backLayerRoot(a)!, Utils.backLayerRoot(b)!));
        }

        // Whether another surface is open over that of a layer, one that holds the page and does not close on Back itself (a
        // message box): the user is looking at that one, so a press does not close what is under it.
        export function isBackLayerCovered(layer: { surfaceId: string }) {
            const root = Utils.backLayerRoot(layer);
            if (!root || !Utils._surfaceStack.includes(root)) return false;

            const watched = Utils._back.layers.map(Utils.backLayerRoot);

            return Utils._surfaceStack.some(s => Utils.compareSurfaces(s, root) > 0 && !s.hasAttribute('inert') && !watched.includes(s) && Utils.takesLayer(s)
                // What a modeless one renders without.
                && (s.hasAttribute('data-bit-surface') || s.querySelector(':scope > .bit-mdl-ovl, :scope > .bit-dlg-ovl, :scope > .bit-pnl-ovl') !== null));
        }

        // Closes the popup that is open over a layer, opened from inside it (a menu, a dropdown): the user is looking at that
        // one, so a press goes to it first, as an Escape does, and the surface stays. Not a popup nothing outside of it
        // closes. Answers whether there was one.
        export function closeBackPopup(layer: { surfaceId: string }) {
            if (Callouts.current.noDismiss || !Callouts._closeTop || !Callouts.isOpenedFrom(Utils.backLayerRoot(layer))) return false;

            Callouts._closeTop();
            return true;
        }

        // A press that comes while the last one is being decided on, before its entry is given back (askBackLayer), leaves the
        // page behind the surface: the page is taken back, and the press waits for the answer (passBackPress). Answers whether
        // it was one. Not one that leaves the document, which nothing here hears of in time.
        export function holdBackPress(mark?: { group: string }) {
            const back = Utils._back;
            if (back.group === null || mark?.group === back.group || !back.layers.some(l => l.state === 'asking')) return false;

            const landed = (window as any).navigation?.currentEntry?.index ?? -1;
            // Without the Navigation API nothing tells how far the page has come: a press is one entry.
            const delta = back.at >= 0 && landed >= 0 ? back.at - landed : Math.sign(back.index - (history.state?._index ?? 0));
            if (delta === 0) return false;

            back.pressed = back.group;
            Utils.goBackEntries(delta, { to: back.depth, from: back.depth });
            return true;
        }

        // Lets the press that was held go on once no surface is left for it, and drops it where one stayed.
        export function passBackPress() {
            const back = Utils._back;
            const group = back.pressed;
            if (group === null || back.layers.some(l => l.state === 'asking')) return;

            back.pressed = null;
            if (back.layers.length === 0) Utils.leaveBackEntries(group, -1);
        }

        // Goes back to a depth of the group, -1 being what comes before it, once the script's own traversal has landed.
        export function leaveBackEntries(group: string | null, depth: number) {
            const back = Utils._back;

            if (back.traversal) setTimeout(() => Utils.leaveBackEntries(group, depth), 20);
            else if (back.group === group) history.go(depth - back.depth);
        }

        export function handleBackPopState(e: PopStateEvent) {
            const back = Utils._back;
            const mark = history.state?.[Utils.BACK_STATE];
            const place = back.place ?? Utils.readBackPlace();
            back.place = null;

            try {
                const traversal = back.traversal;

                // Still here, so the other document never came - but for a move that was on its way before it was asked for.
                if (!traversal) back.leaving = false;

                if (traversal) {
                    back.traversal = null;
                    clearTimeout(traversal.timer);
                    Utils.trackBackEntry();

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
                            Utils.restoreBackPlace(traversal.place);
                            Utils.landOnBackEntry(mark);
                            Utils.settleBackEntries(traversal.restore || traversal.to > traversal.from);
                            return;
                        }
                    }
                } else if (Utils.holdBackPress(mark) || Utils.correctBackJump()) {
                    e.stopImmediatePropagation();
                    return;
                }

                // Not where the depth is the same: the page is back from an entry the app added without a word - a link to a
                // part of the page, in a browser without the Navigation API - which the router knows of.
                const inside = !!mark && mark.group === back.group && mark.depth !== back.depth;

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

                if (inside) {
                    // The user went back over the entries of open surfaces. The page is the same one, so the router is not
                    // told: it would render the page again, which loses its state in an app whose Router has a Navigating
                    // template, and ask the app's navigation guards about a page nobody is leaving.
                    e.stopImmediatePropagation();

                    const steps = back.depth - mark.depth;
                    const held = Utils.shownBackLayers();
                    // The entries on top that no surface is left for go first, and then one goes for each surface.
                    const count = Math.max(0, Math.min(back.depth, held.length) - mark.depth);
                    const passed = held.slice(held.length - count).reverse();

                    if (count > 0) Utils.restoreBackPlace(place);
                    Utils.landOnBackEntry(mark);

                    if (count === 0) {
                        // Only over what a surface that has just closed left behind, or one a page was opened from: the
                        // press was meant for what comes next. Once the entry has its scroll position (landOnBackEntry).
                        setTimeout(() => history.go(-steps));
                        return;
                    }

                    const asked = passed.filter(l => l.state === 'open' && !Utils.isBackLayerCovered(l));
                    if (!asked.some(Utils.closeBackPopup)) asked.forEach(l => Utils.askBackLayer(l));

                    // The ones that stay: still deciding on an earlier press, which this one is no other answer to, covered
                    // by another surface or by a popup of its own, or under the one this press was for.
                    if (Utils.shownBackLayers().length > back.depth) {
                        Utils.settleBackEntries(true);
                        // The way back starts out from what this press has left of the focus.
                        if (back.traversal) back.traversal.place = place;
                    }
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

        // .NET has heard of the press (BitBackButtonWatch), and its answer is on its way, however long that takes.
        export function acknowledgeBackPress(id: string) {
            const layer = Utils._back.layers.find(l => l.id === id);
            if (layer) layer.heard = true;
        }

        export async function askBackLayer(layer: typeof Utils._back.layers[number]) {
            const back = Utils._back;
            const { group, depth } = back;
            const byUser = back.tells && !back.scripted;

            layer.state = 'asking';
            layer.heard = false;

            const hold = window.setTimeout(() => {
                if (layer.state !== 'asking' || !back.layers.includes(layer)) return;
                layer.state = 'held';
                // The user is being asked, and a press is no answer to that.
                back.pressed = null;
                Utils.settleBackEntries(true);
            }, Utils.BACK_DELAY);

            // A call sent while the connection of a circuit is down is lost, and never settles, not even once the connection is
            // back: the surface would take no press any more.
            const lost = window.setTimeout(() => {
                if (layer.heard || layer.state !== 'held') return;
                layer.state = 'open';
                layer.askedAgain = true;
            }, Utils.BACK_HEARD_DELAY);

            // An app that cannot answer - a circuit that is gone - must not keep the user on the page. (One that is there always
            // answers, whatever its guard throws: see BitBackButtonWatch.)
            let answer = Utils.BACK_CLOSED;
            try {
                answer = await layer.dotnetObj.invokeMethodAsync<number>('OnBack');
            } catch { }

            clearTimeout(hold);
            clearTimeout(lost);

            // (One asked twice about a press that was only late has closed on the first call.)
            if (answer === Utils.BACK_WAS_CLOSED && !byUser && !layer.askedAgain && !back.layers.some(l => l.id === layer.id && l !== layer)) {
                // The app closed the surface and went back itself, in one handler, and the press came ahead of the render that
                // takes the surface off the screen: it was meant for what comes next. Not one known to be the user's, who
                // pressed with the surface in front of them.
                back.layers = back.layers.filter(l => l !== layer);
                back.pressed = null;
                // Its entry may have been given back meanwhile (hold).
                Utils.leaveBackEntries(group, depth - 1);
                Utils.settleBackEntriesLater(true);
                return;
            }

            // Closed, or opened again, while it was answering, where it is not there any more.
            if (back.layers.includes(layer)) {
                if (answer !== Utils.BACK_STAYED) {
                    back.layers.splice(back.layers.indexOf(layer), 1);
                    Utils.settleBackEntriesLater(true);
                } else {
                    layer.state = 'open';
                    Utils.settleBackEntries(true);
                }
            }

            Utils.passBackPress();
        }
    }

    // A surface that closes on Back.
    interface BitBackLayer {
        id: string;
        surfaceId: string;
        dotnetObj: DotNetObject;
        // See _back.
        state: 'open' | 'asking' | 'held';
        // Whether .NET has said it heard of the last press, and whether one it did not hear of in time was given up on
        // (askBackLayer).
        heard?: boolean;
        askedAgain?: boolean;
    }

    // See readBackPlace.
    interface BitBackPlace {
        fragment: boolean;
        focused: HTMLElement | null;
        scrolled: { element: Element, left: number, top: number }[];
    }
}

// bit-lazy: teardown Utils.unwatchBackButton
