namespace BitBlazorUI {
    // The keys of a BitFileManager (BL-56 §6, §11). Its rows hand their keys to .NET, which decides what is selected and
    // where the focus goes; the browser would act on some of those keys as well (Space scrolls, Ctrl+A selects the page's
    // text, Alt+Left goes back in the browser's history), and so would the list the rows are in (BitVirtualize moves its
    // focus with the arrows, Home, End and the page keys), so this takes the keys the rows act on away from both, before
    // either sees them. Nothing here decides what a key does.
    //
    // Alt+Left, Alt+Right and Alt+Up go back, forward and up from anywhere in the file manager but a field, and the toolbar
    // and the row of the column headers are one tab stop each, the arrow keys moving between their buttons.
    export class FileManager {
        private static _managers = new Map<string, () => void>();

        // The keys that move through the list, which the selection follows; Left and Right move nothing in the details list.
        private static readonly MOVE_KEYS = ['ArrowDown', 'ArrowUp', 'ArrowLeft', 'ArrowRight', 'Home', 'End', 'PageDown', 'PageUp'];

        public static setup(id: string, root: HTMLElement, dotnetObj: DotNetObject) {
            FileManager.dispose(id);
            if (!root) return;

            // A row of this file manager's list, not of one nested in it.
            const isRow = (el: Element | null) => !!el && el.classList.contains('bit-flm-row') && el.closest('.bit-flm') === root;

            const isField = (el: Element | null) => {
                if (!el) return false;
                const tag = el.tagName;
                return tag === 'INPUT' || tag === 'TEXTAREA' || tag === 'SELECT' || (el as HTMLElement).isContentEditable;
            };

            // Heard in the capture phase on the root, ahead of the list's own listener (on its root, inside this one), which
            // leaves a key whose default was prevented alone.
            const onKeyDown = (e: KeyboardEvent) => {
                if (e.defaultPrevented || Utils.isComposingKey(e)) return;
                const target = e.target as Element | null;
                if (!target || !root.contains(target)) return;

                const key = e.key;

                if (e.altKey && !e.ctrlKey && !e.metaKey && !e.shiftKey && (key === 'ArrowLeft' || key === 'ArrowRight' || key === 'ArrowUp')) {
                    if (isField(target) || target.closest('.bit-flm') !== root) return;
                    e.preventDefault();
                    Utils.notifyDotNet(dotnetObj, 'Shortcut', key, isRow(target));
                    return;
                }

                if (isRow(target)) {
                    if (e.altKey || (e.metaKey && key !== 'a' && key !== 'A')) return;

                    const moves = FileManager.MOVE_KEYS.indexOf(key) >= 0;
                    const selectsAll = (key === 'a' || key === 'A') && (e.ctrlKey || e.metaKey) && !e.shiftKey;
                    const space = key === ' ';
                    const up = key === 'Backspace' && !e.ctrlKey && !e.shiftKey;

                    if (moves || selectsAll || space || up) e.preventDefault();
                    return;
                }

                FileManager.rove(e, target, root);
            };

            root.addEventListener('keydown', onKeyDown, true);

            FileManager._managers.set(id, () => root.removeEventListener('keydown', onKeyDown, true));
        }

        public static dispose(id: string) {
            const stop = FileManager._managers.get(id);
            if (!stop) return;
            FileManager._managers.delete(id);
            stop();
        }

        // The arrow keys, Home and End between the buttons of the toolbar or of the header row: the one the focus goes to
        // becomes the group's tab stop. The next button is on the left in a layout read right to left.
        private static rove(e: KeyboardEvent, target: Element, root: HTMLElement) {
            if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) return;

            const key = e.key;
            if (key !== 'ArrowLeft' && key !== 'ArrowRight' && key !== 'Home' && key !== 'End') return;

            const group = target.closest('[data-bit-flm-rove]') as HTMLElement | null;
            if (!group || group.closest('.bit-flm') !== root || target.tagName !== 'BUTTON') return;

            const buttons = Array.from(group.querySelectorAll('button')).filter(b => b.offsetParent !== null || b === target) as HTMLElement[];
            const at = buttons.indexOf(target as HTMLElement);
            if (at < 0 || buttons.length < 2) return;

            const forward = Utils.isRtl(group) ? 'ArrowLeft' : 'ArrowRight';
            const next = key === 'Home' ? 0
                       : key === 'End' ? buttons.length - 1
                       : key === forward ? (at + 1) % buttons.length
                       : (at - 1 + buttons.length) % buttons.length;

            e.preventDefault();
            buttons.forEach((b, i) => b.setAttribute('tabindex', i === next ? '0' : '-1'));
            buttons[next].focus();
        }
    }
}

// bit-lazy: teardown FileManager.dispose
