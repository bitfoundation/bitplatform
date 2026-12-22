namespace BitBlazorUI {
    // The boxes of the AI components that scroll what they hold - a code block, a table, a reasoning panel, the detail of
    // an error - are marked data-bit-ai-scroll in their markup. Such a box holds nothing that takes the focus, so it takes
    // the focus itself while it has something to scroll, which is what lets a keyboard scroll it in an engine that does
    // not make a scrolling box focusable on its own (WebKit). A box its content fits in is left out of the tab order,
    // where it would only be a stop that does nothing.
    export class AiScrollStops {
        public static readonly SELECTOR = '[data-bit-ai-scroll]';

        // The boxes whose tabindex this script wrote, as opposed to one the markup wrote itself (a data table handed a
        // tabindex), which is left alone.
        private static _owned = new WeakSet<Element>();
        private static _pending = new Set<HTMLElement>();
        private static _frame = 0;
        private static _resizes: ResizeObserver | null = null;
        private static _contents: MutationObserver | null = null;
        private static _boxes: MutationObserver | null = null;

        // Starts watching the page for boxes: once one is on it - found as the page loads, or reported by the first
        // component to render one (BitAiScrollStops.StartAsync) - and never before, so a page of an app that shows no
        // such box is not watched at all (A11.3 of docs/plans/Performance/06-ai.md). The page is then watched for boxes
        // coming and going alone; what changes inside a box is watched on the box (see watch).
        public static start() {
            if (AiScrollStops._boxes) return;

            AiScrollStops._boxes = new MutationObserver(records => {
                for (const record of records) {
                    for (const node of Array.from(record.removedNodes)) {
                        for (const box of AiScrollStops.boxesIn(node)) AiScrollStops.unwatch(box);
                    }

                    for (const node of Array.from(record.addedNodes)) {
                        for (const box of AiScrollStops.boxesIn(node)) AiScrollStops.watch(box);
                    }
                }
            });

            AiScrollStops._boxes.observe(document.documentElement, { childList: true, subtree: true });

            for (const box of AiScrollStops.boxesIn(document.documentElement)) AiScrollStops.watch(box);

            document.addEventListener('focusout', e => {
                if (e.target instanceof HTMLElement && e.target.matches(AiScrollStops.SELECTOR)) AiScrollStops.queue(e.target);
            }, true);
        }

        // Measures a box once the frame it changed in is laid out, along with every other box that changed in it.
        public static queue(box: HTMLElement) {
            AiScrollStops._pending.add(box);

            if (AiScrollStops._frame) return;

            AiScrollStops._frame = requestAnimationFrame(() => {
                AiScrollStops._frame = 0;

                const boxes = Array.from(AiScrollStops._pending);
                AiScrollStops._pending.clear();

                for (const b of boxes) AiScrollStops.sync(b);
            });
        }

        public static sync(box: HTMLElement) {
            if (box.isConnected === false) return;

            const owned = AiScrollStops._owned.has(box);
            if (owned === false && box.hasAttribute('tabindex')) return;

            const scrolls = box.scrollWidth > box.clientWidth + 1 || box.scrollHeight > box.clientHeight + 1;

            if (scrolls) {
                if (owned) return;

                box.setAttribute('tabindex', '0');
                AiScrollStops._owned.add(box);
            } else if (owned && box !== document.activeElement) {
                // A box that stopped scrolling while it held the focus keeps its stop until the focus leaves it (see the
                // focusout in start): taking the tabindex away would drop the focus to the page.
                box.removeAttribute('tabindex');
                AiScrollStops._owned.delete(box);
            }
        }

        // A box changes what it can scroll as its own size changes (the window, a panel opening) and as its content does -
        // a streaming code block grows wider than its box without the box changing size - so each box is watched for both.
        // A box taken off the page needs no unobserving of its content: the watch is the node's, and goes with it.
        public static watch(box: HTMLElement) {
            AiScrollStops._resizes ??= new ResizeObserver(entries => {
                for (const entry of entries) AiScrollStops.queue(entry.target as HTMLElement);
            });

            AiScrollStops._contents ??= new MutationObserver(records => {
                for (const record of records) {
                    const target = record.target instanceof Element ? record.target : record.target.parentElement;
                    const changed = target?.closest<HTMLElement>(AiScrollStops.SELECTOR);
                    if (changed) AiScrollStops.queue(changed);
                }
            });

            AiScrollStops._resizes.observe(box);
            AiScrollStops._contents.observe(box, { childList: true, subtree: true, characterData: true });
            AiScrollStops.queue(box);
        }

        public static unwatch(box: HTMLElement) {
            AiScrollStops._resizes?.unobserve(box);
            AiScrollStops._pending.delete(box);
        }

        // The boxes in a part of the page that was added or taken away, the part itself included.
        public static boxesIn(node: Node): HTMLElement[] {
            if (node instanceof HTMLElement === false) return [];

            const boxes = Array.from(node.querySelectorAll<HTMLElement>(AiScrollStops.SELECTOR));

            if (node.matches(AiScrollStops.SELECTOR)) boxes.push(node);

            return boxes;
        }
    }
}

// bit-trim: markup data-bit-ai-scroll
// Kept for every component that marks a scrolling box in its markup. A page that holds a box as it loads - rendered on the
// server, statically or ahead of its interactivity - starts the watch here, and so does one a static page's enhanced
// navigation brings in; a box rendered interactively is reported by its component, which needs no watch to be found.
namespace BitBlazorUI {
    const startWhereABoxIs = () => {
        if (document.querySelector(AiScrollStops.SELECTOR)) AiScrollStops.start();
    };

    const atLoad = () => {
        startWhereABoxIs();

        (window as any).Blazor?.addEventListener?.('enhancedload', startWhereABoxIs);
    };

    if (document.readyState === 'loading') {
        document.addEventListener('DOMContentLoaded', atLoad, { once: true });
    } else {
        atLoad();
    }
}
