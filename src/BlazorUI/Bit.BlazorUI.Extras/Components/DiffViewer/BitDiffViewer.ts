namespace BitBlazorUI {
    // The sideways scroll of a BitDiffViewer (BL-55 §8). A row holds both sides, so a side cannot scroll on its own the way
    // a box does: each side has one scroll bar under the lines instead, as wide as its longest line, and its scroll moves
    // the text of that side's cells by a variable on the body (--bit-dfv-sxo, -sxn, -sxi), which costs no render. A
    // sideways wheel or swipe over a side scrolls that side's bar. The bars and the code are laid out left to right
    // whatever the page reads, so the offset is a plain scrollLeft.
    export class DiffViewer {
        private static _viewers = new Map<string, () => void>();

        public static setup(id: string, root: HTMLElement) {
            DiffViewer.dispose(id);
            if (!root) return;

            // A scroll does not bubble, so the bars are heard in the capture phase, all of them through the root, which
            // stays while the bars come and go with the texts.
            const onScroll = (e: Event) => {
                const bar = e.target as HTMLElement | null;
                if (!bar || !bar.classList || !bar.classList.contains('bit-dfv-hsb')) return;
                const side = bar.getAttribute('data-bit-dfv-side');
                const body = bar.closest('.bit-dfv-bdy') as HTMLElement | null;
                if (!side || !body) return;
                body.style.setProperty(`--bit-dfv-sx${side}`, `${Math.max(0, bar.scrollLeft)}px`);
            };

            const onWheel = (e: WheelEvent) => {
                if (e.ctrlKey) return;
                let delta = e.deltaX !== 0 ? e.deltaX : (e.shiftKey ? e.deltaY : 0);
                if (delta === 0) return;
                if (e.deltaMode === 1) delta *= 16;
                else if (e.deltaMode === 2) delta *= 400;

                const target = e.target as Element | null;
                const cell = target && target.closest ? target.closest('[data-bit-dfv-side]') : null;
                if (!cell || !root.contains(cell)) return;
                const side = cell.getAttribute('data-bit-dfv-side');
                const bar = root.querySelector(`.bit-dfv-hsb[data-bit-dfv-side="${side}"]`) as HTMLElement | null;
                if (!bar || bar.scrollWidth <= bar.clientWidth) return;

                const before = bar.scrollLeft;
                bar.scrollLeft = before + delta;
                // Only a wheel that moved the side is taken from the page: at the side's edge it scrolls what is around.
                if (bar.scrollLeft !== before) e.preventDefault();
            };

            root.addEventListener('scroll', onScroll, true);
            root.addEventListener('wheel', onWheel, { passive: false });

            DiffViewer._viewers.set(id, () => {
                root.removeEventListener('scroll', onScroll, true);
                root.removeEventListener('wheel', onWheel);
            });
        }

        public static dispose(id: string) {
            const stop = DiffViewer._viewers.get(id);
            if (!stop) return;
            DiffViewer._viewers.delete(id);
            stop();
        }
    }
}

// bit-lazy: teardown DiffViewer.dispose