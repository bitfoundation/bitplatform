namespace BitBlazorUI {
    export class Message {
        private static _observers: Record<string, MessageOverflowObserver> = {};

        // Watches a truncated message for whether any of its text is actually clipped, so the button that
        // unfolds it is only offered where there is something folded away to unfold - or, with reflow, an
        // auto-multiline message for whether its single line is too short, so it only wraps where it has to.
        // The answer is measured again whenever the message resizes or anything inside it changes, and only a
        // change of it is sent. The .NET reference is the component's to dispose: it outlives an observer,
        // which is stopped and started again as the message leaves the page and comes back.
        public static observeOverflow(id: string, root: HTMLElement, dotnetObj: DotNetObject, reflow: boolean) {
            if (!root || !(root instanceof Element)) return;

            Message.dispose(id);

            try {
                const observer = new MessageOverflowObserver(root, dotnetObj, !!reflow);
                Message._observers[id] = observer;
                observer.start();
            } catch (err) {
                console.error("BitBlazorUI.Message.observeOverflow:", err);
            }
        }

        // Settles once the page has been painted with what it holds now: a frame, and the task after it, so a render the
        // caller makes next lands in a frame of its own. A delayed announcement waits for it before it fills its live
        // region, which a screen reader only hears change once the empty region has reached the accessibility tree -
        // and on WebAssembly two renders in a row land in the same task. A hidden page paints no frames, so it settles
        // after a short while there instead of holding the text back until the page is shown again.
        public static afterPaint(): Promise<void> {
            return new Promise<void>(resolve => {
                const timeout = setTimeout(resolve, 100);

                requestAnimationFrame(() => setTimeout(() => {
                    clearTimeout(timeout);
                    resolve();
                }, 0));
            });
        }

        public static dispose(id: string) {
            const observer = Message._observers[id];
            if (!observer) return;

            delete Message._observers[id];
            observer.dispose();
        }
    }

    class MessageOverflowObserver {
        private _frame = 0;
        private _timeout = 0;
        private _last: boolean | undefined;
        // The width the message had when its single line stopped fitting, while it is wrapped because of it.
        private _reflowedAt: number | undefined;
        private _resize: ResizeObserver | undefined;
        private _mutation: MutationObserver | undefined;
        private _schedule = () => this.schedule();
        private _settled = (e: Event) => { if (this.isInFold(e.target)) this.schedule(); };
        // The elements of the title and the content whose size is watched, and whether some came or went since.
        private _watched = new Set<Element>();
        private _stale = true;

        constructor(private _root: HTMLElement, private _dotnetObj: DotNetObject, private _reflow: boolean) { }

        public start() {
            const schedule = this._schedule;

            this._resize = new ResizeObserver(schedule);
            this._resize.observe(this._root);

            // A change of the text, or of the classes that fold and unfold it, changes what is clipped
            // without necessarily changing the size of the message. So does an element of the content that is shown,
            // hidden or restyled, but a component in there can restyle itself every frame, so those are measured a few
            // times a second at most. The rest of the message (the paused progress bar) never changes what is clipped.
            this._mutation = new MutationObserver(records => this.handleMutations(records));
            this._mutation.observe(this._root, {
                subtree: true,
                childList: true,
                attributes: true,
                characterData: true,
                attributeFilter: ['class', 'style', 'hidden', 'open', 'aria-expanded']
            });

            // What a change of a class or a style leads to can take a transition to get there.
            this._root.addEventListener('transitionend', this._settled);
            this._root.addEventListener('animationend', this._settled);

            // An image past the cap has no size to watch where the engine leaves what it hides out of the layout.
            this._root.addEventListener('load', this._settled, true);

            // A web font that finishes loading changes how wide the text is, and neither of the above sees it.
            document.fonts?.addEventListener('loadingdone', schedule);

            this.schedule();
        }

        public dispose() {
            if (this._frame) cancelAnimationFrame(this._frame);
            this._frame = 0;

            clearTimeout(this._timeout);
            this._timeout = 0;

            this._resize?.disconnect();
            this._mutation?.disconnect();
            this._watched.clear();

            this._root.removeEventListener('transitionend', this._settled);
            this._root.removeEventListener('animationend', this._settled);
            this._root.removeEventListener('load', this._settled, true);
            document.fonts?.removeEventListener('loadingdone', this._schedule);
        }

        private handleMutations(records: MutationRecord[]) {
            for (const record of records) {
                if (record.type === 'childList') this._stale = true;

                if (record.type !== 'attributes' || this.isFold(record.target as Element)) {
                    this.schedule();
                } else if (this.isInFold(record.target)) {
                    this.scheduleLater();
                }
            }
        }

        // The elements the fold is made of, whose attributes are what folds and unfolds the message.
        private isFold(el: Element) {
            return el === this._root || (el.matches('.bit-msg-ttl, .bit-msg-cnt, .bit-msg-exb') && this.isOwn(el));
        }

        // Anywhere in the title or the content, a message held in there included.
        private isInFold(target: EventTarget | null) {
            const part = target instanceof Element ? target.closest('.bit-msg-ttl, .bit-msg-cnt') : null;

            return part !== null && this._root.contains(part);
        }

        // A message can hold another one in its content, whose parts are not this one's to measure.
        private isOwn(el: Element) {
            return el.closest('.bit-msg') === this._root;
        }

        private getParts() {
            return Array.from(this._root.querySelectorAll<HTMLElement>('.bit-msg-ttl, .bit-msg-cnt')).filter(el => this.isOwn(el));
        }

        // Resizing fires in bursts, so the measurement is taken once per frame at most.
        private schedule() {
            if (this._frame) return;

            this._frame = requestAnimationFrame(() => {
                this._frame = 0;
                this.measure();
            });
        }

        private scheduleLater() {
            if (this._timeout) return;

            this._timeout = setTimeout(() => {
                this._timeout = 0;
                this.schedule();
            }, 100);
        }

        // An image that arrives, or any other element that grows on its own, changes what is clipped while the message
        // keeps its size, so what the title and the content hold is watched along with the message itself.
        private watchParts() {
            if (this._stale === false) return;

            this._stale = false;

            const current = new Set<Element>();
            this.getParts().forEach(part => part.querySelectorAll('*').forEach(el => current.add(el)));

            this._watched.forEach(el => { if (current.has(el) === false) this._resize?.unobserve(el); });
            current.forEach(el => { if (this._watched.has(el) === false) this._resize?.observe(el); });

            this._watched = current;
        }

        private measure() {
            if (this._root.isConnected === false) return;

            this.watchParts();

            if (this._reflow) {
                this.measureReflow();
                return;
            }

            // An unfolded message is unclipped on purpose, which says nothing about the folded one, so it is
            // not measured - and the first measurement once it is folded again is always sent.
            const expander = Array.from(this._root.querySelectorAll('.bit-msg-exb')).find(el => this.isOwn(el));
            if (expander && expander.getAttribute('aria-expanded') === 'true') {
                this._last = undefined;
                return;
            }

            this.send(this.isClipped());
        }

        // A wrapped message has nothing clipped on purpose, which says nothing about whether one line would fit it
        // again, so it is not measured for that. It goes back to one line once it is wider than it was when the line
        // stopped fitting, and is measured afresh there: still too short, and it wraps again, remembering the new
        // width. Each round needs more room than the last, so the two layouts never chase each other.
        private measureReflow() {
            const width = this._root.getBoundingClientRect().width;

            if (this._reflowedAt !== undefined) {
                if (width <= this._reflowedAt) return;

                this._reflowedAt = undefined;
                this.send(false);
                return;
            }

            const clipped = this.isClipped();

            if (clipped) this._reflowedAt = width;

            this.send(clipped);
        }

        // A capped multiline text is clipped at the last line it keeps, a single line at the end of the line.
        private isClipped() {
            return this.getParts().some(el => el.classList.contains('bit-msg-clp')
                ? this.isCapped(el)
                : getComputedStyle(el).whiteSpace === 'nowrap' && el.scrollWidth > el.clientWidth + 1);
        }

        // Whether the cap hides anything is read off what the content grows by with the cap out of the way, never off its
        // scroll height: the engines disagree on what that counts. The standard line-clamp leaves the lines past the cap
        // out of it, a clip of an element inside the content hides them from it, and a padded word on the last line adds
        // to it with nothing hidden. The content grows along the block axis of its lines, the width of a vertical text.
        // The cap is lifted and put back within one task, so nothing of it is ever painted.
        private isCapped(el: HTMLElement) {
            const style = getComputedStyle(el);
            // The box of the engines without the standard line-clamp (WebKit). It ends right at the last line it keeps,
            // so it also grows by the padding and the margin below that line, and it takes "none" to lay out again what
            // it had cut inside a flex item. Anywhere else "none" would bring that very box back, a layout of its own.
            // What it cuts is still laid out below it, so it mostly tells without lifting the cap - all but what an
            // element inside the content clips on its own.
            const legacy = style.display === '-webkit-box';
            const limit = el.getBoundingClientRect().height;

            if (legacy && this.hasContentBelow(el, limit)) return true;

            const animated = /all|line-clamp/.test(style.transitionProperty) && /[1-9]/.test(style.transitionDuration);

            const root = this._root;
            const rootCss = root.style.cssText;
            const css = el.style.cssText;
            const styled = el.hasAttribute('style');

            const height = el.clientHeight;
            const width = el.clientWidth;

            // The message is held to its size, or a page scrolled past it would be moved along by the scroll anchoring.
            const size = getComputedStyle(root).blockSize;
            root.style.setProperty('min-block-size', size, 'important');
            root.style.setProperty('max-block-size', size, 'important');

            if (animated) el.style.setProperty('transition', 'none', 'important');
            el.style.setProperty('--bit-msg-maxlines', legacy ? 'none' : '99999', 'important');

            const grown = Math.max(el.clientHeight - height, el.clientWidth - width) > 1;
            const clipped = grown && (legacy === false || this.hasContentBelow(el, limit));

            el.style.cssText = css;

            // Seen by the styles before the transition is back, the cap is there already and has nothing to run from.
            if (animated) {
                el.style.setProperty('transition', 'none', 'important');
                getComputedStyle(el).getPropertyValue('-webkit-line-clamp');
                el.style.cssText = css;
            }

            if (styled === false && el.hasAttribute('style')) el.removeAttribute('style');
            root.style.cssText = rootCss;

            // The changes are the measurement's own, and would otherwise ask for the next one.
            this._mutation?.takeRecords();

            return clipped;
        }

        // Whether a line of text, or an element that is drawn on its own (an image, an icon), sits past the given height.
        private hasContentBelow(el: HTMLElement, height: number) {
            const top = el.getBoundingClientRect().top;
            const range = document.createRange();
            const walker = document.createTreeWalker(el, NodeFilter.SHOW_ELEMENT | NodeFilter.SHOW_TEXT);

            for (let node = walker.nextNode(); node; node = walker.nextNode()) {
                if (node.hasChildNodes() || (node instanceof Text && node.data.trim() === '')) continue;

                range.selectNode(node);

                for (const rect of Array.from(range.getClientRects())) {
                    if (rect.height > 0 && (rect.top + rect.bottom) / 2 - top > height) return true;
                }
            }

            return false;
        }

        private send(clipped: boolean) {
            if (clipped === this._last) return;

            this._last = clipped;

            this._dotnetObj.invokeMethodAsync('OnOverflowChange', clipped).catch(() => { });
        }
    }
}

// bit-lazy: teardown Message.dispose
