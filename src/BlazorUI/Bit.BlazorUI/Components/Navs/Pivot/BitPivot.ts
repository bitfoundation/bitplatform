namespace BitBlazorUI {
    export class Pivot {
        private static _instances: Record<string, PivotInstance> = {};
        private static _keyHandlers: Record<string, { element: HTMLElement, handler: (e: KeyboardEvent) => void, mouseDownHandler: (e: MouseEvent) => void }> = {};

        public static setup(
            id: string,
            header: HTMLElement,
            moreButton: HTMLElement | null,
            isMenu: boolean,
            isSlide: boolean,
            isReorderable: boolean,
            // The direction the pivot's Dir names, or null when it leaves it to the page or the content.
            isRtl: boolean | null,
            isVertical: boolean,
            dotnetObj: DotNetObject) {
            if (!header) return;

            Pivot.dispose(id);

            // the id of the component changes between renders in some scenarios, so any leftover
            // instance of the same header element gets disposed here to not keep observing it.
            Object.keys(Pivot._instances).forEach(key => {
                if (Pivot._instances[key].isHeader(header)) {
                    Pivot.dispose(key);
                }
            });

            const instance = new PivotInstance(id, header, moreButton, isMenu, isSlide, isReorderable, isRtl, isVertical, dotnetObj);
            Pivot._instances[id] = instance;
            instance.start();
        }

        // Returns the indexes of the items that ended up folded away, so that a caller which has to act
        // on the new fold right away (the overflow menu handing the focus back) reads it from the call
        // itself rather than from the OnSetOverflowItems callback, which lands a turn later. Null when
        // there is no instance, or none that folds anything, and the caller keeps what it has.
        public static refresh(id: string): number[] | null {
            const instance = Pivot._instances[id];
            if (!instance) return null;
            return instance.update();
        }

        public static slide(id: string, forward: boolean) {
            const instance = Pivot._instances[id];
            if (!instance) return;
            instance.slide(forward);
        }

        // The order the tabs are declared in, which is the order they are laid out in but not the order
        // the component registers them in: an item rendered after the first pass is created last.
        public static getItemsOrder(header: HTMLElement): string[] {
            if (!header) return [];

            try {
                return Pivot.getOwnItems(header).map(el => el.id);
            } catch (e) {
                console.error('BitBlazorUI.Pivot.getItemsOrder:', e);
                return [];
            }
        }

        // The tabs of this tablist, wherever they sit in it: an app can wrap each of them in an element of
        // its own, but the tabs of a pivot nested in a header template belong to that pivot's tablist.
        public static getOwnItems(header: HTMLElement): HTMLElement[] {
            return Array.from(header.querySelectorAll<HTMLElement>('.bit-pvti'))
                        .filter(el => el.closest('.bit-pvt-hct') === header);
        }

        // Brings a tab back into view after a selection or a focus move that did not come from a click
        // on it (the keyboard, the bound key, the overflow menu). Works off the element itself rather
        // than an instance, since the Scroll behavior sets up no instance at all.
        // Only the header is scrolled: the scrollIntoView of the item takes every scrollable ancestor
        // of it along, so a pivot sitting below the fold would yank the whole page down to itself as
        // soon as it is rendered on the tab it starts on.
        public static scrollToItem(element: HTMLElement) {
            if (!element || !element.closest) return;

            try {
                const header = element.closest('.bit-pvt-hct') as HTMLElement | null;
                if (!header || !header.scrollBy) return;

                const item = element.getBoundingClientRect();
                const view = header.getBoundingClientRect();

                const top = Pivot.scrollDelta(item.top, item.bottom, view.top, view.bottom);
                const left = Pivot.scrollDelta(item.left, item.right, view.left, view.right);

                if (top === 0 && left === 0) return;

                const reduced = window.matchMedia?.('(prefers-reduced-motion: reduce)')?.matches;
                header.scrollBy({ top, left, behavior: reduced ? 'auto' : 'smooth' });
            } catch (e) {
                console.error('BitBlazorUI.Pivot.scrollToItem:', e);
            }
        }

        // How far the header has to move along one axis for the item to sit inside it, which is nothing
        // at all while the item already fits: the nearest edge is the one it is brought to, the way the
        // nearest of scrollIntoView does it.
        private static scrollDelta(start: number, end: number, viewStart: number, viewEnd: number): number {
            if (start < viewStart) return start - viewStart;

            if (end > viewEnd) return end - viewEnd;

            return 0;
        }

        // Suppresses the default behavior (scrolling the page) of the keys the header navigates with.
        // The keyboard logic itself runs in the Blazor keydown handler, which cannot decide to
        // preventDefault per key: its flag is applied by the render that follows the key, so the first
        // press of each of them would scroll the page anyway and the flag it left standing would then
        // swallow the Tab that takes the focus out of the header.
        public static setupKeys(headerId: string, keys: string[]) {
            Pivot.disposeKeys(headerId);

            const header = document.getElementById(headerId);
            if (!header) return;

            const handler = (e: KeyboardEvent) => {
                if (keys.indexOf(e.key) === -1) return;

                // a modified key is a shortcut of the browser or of the operating system rather than one
                // of the keys the header takes.
                if (e.shiftKey || e.ctrlKey || e.altKey || e.metaKey) return;

                // only the tab itself: a header template can hold something interactive of its own, and
                // the space typed into an input there belongs to the input rather than to the tablist - as
                // do the tabs of a pivot nested in one, whose keys are handled by that pivot.
                const target = e.target as HTMLElement | null;
                if (!target || !target.classList || !target.classList.contains('bit-pvti') || target.closest('.bit-pvt-hct') !== header) return;

                e.preventDefault();
            };

            header.addEventListener('keydown', handler);

            // The tablist carries tabindex="-1" to keep a scrolling header out of the tab order (Firefox gives a
            // scroll container a tab stop of its own), which also makes it focusable by a click on its own padding.
            // That focus would belong to no tab, and the keys the handler above takes would then act on the tab the
            // component last knew of; so a press on the header itself - never on a tab or anything inside it - leaves
            // the focus where it is, as it did before the tablist became focusable at all.
            const mouseDownHandler = (e: MouseEvent) => {
                if (e.target === header) {
                    e.preventDefault();
                }
            };

            header.addEventListener('mousedown', mouseDownHandler);

            Pivot._keyHandlers[headerId] = { element: header, handler, mouseDownHandler };
        }

        public static disposeKeys(headerId: string) {
            const entry = Pivot._keyHandlers[headerId];
            if (!entry) return;

            entry.element.removeEventListener('keydown', entry.handler);
            entry.element.removeEventListener('mousedown', entry.mouseDownHandler);
            delete Pivot._keyHandlers[headerId];
        }

        public static dispose(id: string) {
            const instance = Pivot._instances[id];
            if (!instance) return;
            instance.dispose();
            delete Pivot._instances[id];
        }

        public static disposeInstance(id: string, instance: PivotInstance) {
            // a newer instance may already be registered with this id, so only the
            // instance itself gets disposed here to not take down its replacement.
            if (Pivot._instances[id] === instance) {
                Pivot.dispose(id);
            } else {
                instance.dispose();
            }
        }
    }

    class PivotInstance {
        public static readonly hiddenClass = 'bit-pvt-ovh';
        // The keys of the overflow menu whose default BitPivot.HandleMenuKeyDown takes the place of.
        private static readonly menuKeys = ['Tab', 'Enter', ' ', 'ArrowUp', 'ArrowDown', 'Home', 'End'];

        private id: string;
        private header: HTMLElement;
        private moreButton: HTMLElement | null;
        private isMenu: boolean;
        private isSlide: boolean;
        private isReorderable: boolean;
        private givenRtl: boolean | null;
        private isVertical: boolean;
        private dotnetObj: DotNetObject;
        private disposed: boolean = false;
        private observer: ResizeObserver | null = null;
        private scrollHandler: ((() => void) & { cancel(): void }) | null = null;
        private wheelHandler: ((e: WheelEvent) => void) | null = null;
        private dragStartHandler: ((e: DragEvent) => void) | null = null;
        private menu: HTMLElement | null = null;
        private menuKeyHandler: ((e: KeyboardEvent) => void) | null = null;
        private lastOverflow: string = '';
        private lastSlideState: string = '';

        constructor(
            id: string,
            header: HTMLElement,
            moreButton: HTMLElement | null,
            isMenu: boolean,
            isSlide: boolean,
            isReorderable: boolean,
            isRtl: boolean | null,
            isVertical: boolean,
            dotnetObj: DotNetObject) {
            this.id = id;
            this.header = header;
            this.moreButton = moreButton;
            this.isMenu = isMenu;
            this.isSlide = isSlide;
            this.isReorderable = isReorderable;
            this.givenRtl = isRtl;
            this.isVertical = isVertical;
            this.dotnetObj = dotnetObj;
        }

        // The direction the header is laid out in: the one the pivot's Dir names, or else the one it resolves to -
        // a page's or a content's - read when it is needed (a wheel turn, a slide), so a page that changes direction
        // is followed too. Nothing on the scroll path reads it.
        private get isRtl(): boolean {
            return this.givenRtl ?? Utils.isRtl(this.header);
        }

        public start() {
            try {
                this.observer = new ResizeObserver(() => this.update());
                // the More button of the Menu behavior sits beside the header, so showing it shrinks the
                // header from inside this very callback. the wrapper around the two keeps its size through
                // that, and observing it is what keeps the fold from re-triggering the observer (a resize
                // loop the browser reports on window every time the fold changes).
                const observed = this.isMenu && this.header.parentElement ? this.header.parentElement : this.header;
                this.observer.observe(observed);

                if (this.isSlide) {
                    // the throttle calls on both edges, so a scroll that comes to rest inside its window
                    // leaves the buttons reporting the state the header ended up in rather than the one it
                    // was in on the way - which also covers the smooth scroll a slide() starts.
                    this.scrollHandler = Utils.throttle(() => this.updateSlide(), 100, { trailing: true });
                    this.header.addEventListener('scroll', this.scrollHandler, { passive: true });

                    if (!this.isVertical) {
                        // the header of the Slide behavior scrolls sideways and hides its scrollbar, so a
                        // wheel over it moves it along instead of scrolling the page past the very header
                        // the user is trying to get through. the page keeps the wheel at either end of it.
                        this.wheelHandler = (e: WheelEvent) => {
                            try {
                                if (e.ctrlKey || e.deltaY === 0 || Math.abs(e.deltaX) > Math.abs(e.deltaY)) return;

                                const maxScroll = this.header.scrollWidth - this.header.clientWidth;
                                if (maxScroll <= 1) return;

                                const abs = Math.abs(this.header.scrollLeft);
                                const forward = e.deltaY > 0;
                                if (forward ? abs >= maxScroll - 1 : abs <= 1) return;

                                e.preventDefault();
                                this.header.scrollBy({ left: (this.isRtl ? -1 : 1) * e.deltaY, behavior: 'auto' });
                            } catch { }
                        };
                        this.header.addEventListener('wheel', this.wheelHandler, { passive: false });
                    }
                }

                if (this.isReorderable) {
                    // a drag whose data transfer carries nothing never starts in some browsers, and
                    // the handler of the component itself has no way of filling that in from C#.
                    this.dragStartHandler = (e: DragEvent) => {
                        try {
                            if (!e.dataTransfer) return;
                            e.dataTransfer.effectAllowed = 'move';
                            if (e.dataTransfer.types.length === 0) {
                                e.dataTransfer.setData('text/plain', '');
                            }
                        } catch { }
                    };
                    this.header.addEventListener('dragstart', this.dragStartHandler);
                }

                if (this.isMenu && this.moreButton) {
                    // the keys of the overflow menu are answered by its Blazor keydown handler, which cannot
                    // decide on their default per key (its flag is applied by the render that follows the key),
                    // so their defaults are suppressed here: the arrows, Home, End and Space would scroll the
                    // page, and the keys that close the menu and hand the focus back to the More button (or to
                    // the chosen tab) would act once more on the element the focus is handed to - Tab moving it
                    // on, Enter and Space clicking the button and opening the menu again. Where the handler runs
                    // a round trip later (Blazor Server) that default has acted before the focus moves, but where
                    // it runs during the keydown itself (WebAssembly) it acts after, on the new focus.
                    const menuId = this.moreButton.getAttribute('aria-controls');
                    const menu = menuId ? document.getElementById(menuId) : null;
                    if (menu) {
                        this.menu = menu;
                        this.menuKeyHandler = (e: KeyboardEvent) => {
                            if (e.target !== menu) return;
                            if (e.altKey || e.ctrlKey || e.metaKey) return;
                            if (PivotInstance.menuKeys.indexOf(e.key) === -1) return;

                            e.preventDefault();
                        };
                        menu.addEventListener('keydown', this.menuKeyHandler);

                        // the overlay that closes the menu on a click away sits beside it, rendered by the pivot
                        // itself rather than opened through a callout, so it is made tappable here.
                        Callouts.makeOverlayTappable(menu.parentElement?.querySelector<HTMLElement>(':scope > .bit-pvt-ovl') ?? null);
                    }
                }
            } catch (e) {
                console.error('BitBlazorUI.Pivot.start:', e);
            }

            this.update();
        }

        public update(): number[] | null {
            if (this.disposed) return null;

            // the element gets removed from the dom without the component being able to dispose
            // this instance in some scenarios (like a disconnected circuit), so it disposes itself.
            if (this.header.isConnected === false) {
                Pivot.disposeInstance(this.id, this);
                return null;
            }

            const overflowIndexes = this.isMenu ? this.updateMenu() : null;
            if (this.isSlide) this.updateSlide();

            return overflowIndexes;
        }

        public isHeader(header: HTMLElement) {
            return this.header === header;
        }

        private invoke(method: string, ...args: any[]) {
            if (this.disposed) return;

            try {
                // the dotnet object reference gets disposed before this instance in some scenarios,
                // so the rejection is handled here to not end up as an unhandled promise rejection.
                this.dotnetObj.invokeMethodAsync(method, ...args).catch(() => Pivot.disposeInstance(this.id, this));
            } catch (e) {
                Pivot.disposeInstance(this.id, this);
            }
        }

        private getItems(): HTMLElement[] {
            return Pivot.getOwnItems(this.header);
        }

        private outerSize(el: HTMLElement): number {
            const style = window.getComputedStyle(el);
            if (this.isVertical) {
                const marginTop = parseFloat(style.marginTop) || 0;
                const marginBottom = parseFloat(style.marginBottom) || 0;
                return el.offsetHeight + marginTop + marginBottom;
            }
            const marginLeft = parseFloat(style.marginLeft) || 0;
            const marginRight = parseFloat(style.marginRight) || 0;
            return el.offsetWidth + marginLeft + marginRight;
        }

        private updateMenu(): number[] | null {
            try {
                const items = this.getItems();

                // reset everything to its natural state before measuring. the overflowed items are
                // hidden with a class of their own rather than with an inline display, which would
                // otherwise wipe out the display the component itself puts on a hidden item.
                items.forEach(it => it.classList.remove(PivotInstance.hiddenClass));
                if (this.moreButton) this.moreButton.style.display = 'none';

                const containerSize = this.isVertical ? this.header.clientHeight : this.header.clientWidth;

                // an item the component itself collapses takes part in neither the measuring nor the
                // menu, but keeps its place in the index so that the indexes still address the .NET
                // items. one that it only makes invisible still holds the room it takes in the header,
                // so it is measured along with the rest of them.
                const shown = items
                    .map((it, i) => {
                        const style = window.getComputedStyle(it);
                        return { it, i, display: style.display, visibility: style.visibility };
                    })
                    .filter(x => x.display !== 'none');

                // Every size is read before anything below is written: a tab folded away makes the next read lay the
                // whole header out again, once per folded tab.
                const sizes = shown.map(x => this.outerSize(x.it));
                const total = sizes.reduce((sum, size) => sum + size, 0);

                const overflowIndexes: number[] = [];

                if (total > containerSize + 1) {
                    if (this.moreButton) this.moreButton.style.display = '';
                    const moreSize = this.moreButton ? this.outerSize(this.moreButton) : 0;
                    const available = containerSize - moreSize;

                    let used = 0;
                    shown.forEach((x, n) => {
                        used += sizes[n];
                        if (used <= available) return;

                        // an invisible item is not something the menu can offer either, and folding it
                        // away would take the room it holds in the header with it, so it is left alone.
                        if (x.visibility === 'hidden') return;

                        x.it.classList.add(PivotInstance.hiddenClass);
                        overflowIndexes.push(x.i);
                    });

                    // if nothing actually overflowed (e.g. only the more button didn't fit) hide it.
                    if (overflowIndexes.length === 0 && this.moreButton) {
                        this.moreButton.style.display = 'none';
                    }
                }

                const serialized = overflowIndexes.join(',');
                if (serialized !== this.lastOverflow) {
                    this.lastOverflow = serialized;

                    this.invoke('OnSetOverflowItems', overflowIndexes);
                }

                return overflowIndexes;
            } catch (e) {
                console.error('BitBlazorUI.Pivot.updateMenu:', e);
                return null;
            }
        }

        private updateSlide() {
            try {
                let atStart: boolean;
                let atEnd: boolean;
                let hasOverflow: boolean;

                if (this.isVertical) {
                    const scrollTop = this.header.scrollTop;
                    const maxScroll = this.header.scrollHeight - this.header.clientHeight;
                    hasOverflow = maxScroll > 1;
                    atStart = scrollTop <= 1;
                    atEnd = scrollTop >= maxScroll - 1;
                } else {
                    const scrollLeft = this.header.scrollLeft;
                    const maxScroll = this.header.scrollWidth - this.header.clientWidth;
                    hasOverflow = maxScroll > 1;

                    // The offset from the start edge, whichever way the header reads: a right-to-left one scrolls
                    // from 0 down to -maxScroll, a left-to-right one from 0 up to it, so the distance needs no
                    // direction - and the scroll handler that calls this reads no computed style.
                    const fromStart = Math.abs(scrollLeft);
                    atStart = fromStart <= 1;
                    atEnd = fromStart >= maxScroll - 1;
                }

                const serialized = `${hasOverflow}|${atStart}|${atEnd}`;
                if (serialized === this.lastSlideState) return;
                this.lastSlideState = serialized;

                this.invoke('OnSetSlideState', hasOverflow, atStart, atEnd);
            } catch (e) {
                console.error('BitBlazorUI.Pivot.updateSlide:', e);
            }
        }

        public slide(forward: boolean) {
            if (this.disposed) return;

            try {
                const reduced = window.matchMedia?.('(prefers-reduced-motion: reduce)')?.matches;
                const behavior: ScrollBehavior = reduced ? 'auto' : 'smooth';
                const direction = forward ? 1 : -1;
                if (this.isVertical) {
                    const amount = Math.max(this.header.clientHeight * 0.75, 50);
                    this.header.scrollBy({ top: direction * amount, behavior });
                } else {
                    const amount = Math.max(this.header.clientWidth * 0.75, 50);
                    const sign = this.isRtl ? -1 : 1;
                    this.header.scrollBy({ left: direction * sign * amount, behavior });
                }
            } catch (e) {
                console.error('BitBlazorUI.Pivot.slide:', e);
            }
        }

        public dispose() {
            this.disposed = true;

            try {
                // the items that were folded away are handed back to the header: the overflow
                // behavior may be switching to one that shows all of them again.
                this.getItems().forEach(it => it.classList.remove(PivotInstance.hiddenClass));
                if (this.moreButton) this.moreButton.style.display = 'none';

                if (this.observer) {
                    this.observer.disconnect();
                    this.observer = null;
                }
                if (this.scrollHandler) {
                    this.header.removeEventListener('scroll', this.scrollHandler);
                    this.scrollHandler.cancel();
                    this.scrollHandler = null;
                }
                if (this.wheelHandler) {
                    this.header.removeEventListener('wheel', this.wheelHandler);
                    this.wheelHandler = null;
                }
                if (this.dragStartHandler) {
                    this.header.removeEventListener('dragstart', this.dragStartHandler);
                    this.dragStartHandler = null;
                }
                if (this.menu && this.menuKeyHandler) {
                    this.menu.removeEventListener('keydown', this.menuKeyHandler);
                    this.menu = null;
                    this.menuKeyHandler = null;
                }
            } catch (e) {
                console.error('BitBlazorUI.Pivot.dispose:', e);
            }
        }
    }
}

// bit-lazy: teardown Pivot.dispose Pivot.disposeKeys
