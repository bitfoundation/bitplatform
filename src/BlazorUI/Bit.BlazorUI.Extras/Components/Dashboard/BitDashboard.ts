namespace BitBlazorUI {
    // The columns of a BitDashboard follow its own width (BL-54 §6.8), not the viewport's, since a dashboard often sits in
    // a pane. The script tells .NET only the band the width is in - how many of the breakpoints' widths (ascending) it has
    // reached - and only when that changes, so a window dragged wider costs no call but the ones that cross a breakpoint.
    // The width is read on the frame after it changed rather than inside the observer: in WebAssembly the call renders the
    // dashboard right where it is made, a size the observer would have to report again within the same frame.
    export class BitDashboard {
        public static observe(root: HTMLElement, dotnet: DotNetObject, widths: number[]) {
            // A watch already on this root is one .NET never got the handle of (its setup timed out on the way back),
            // so it is stopped here rather than left reporting bands of widths .NET has moved on from.
            ((root as any)._bitDsbWatch as { dispose(): void } | undefined)?.dispose();

            let limits = widths;
            let band = -1;
            let width = -1;
            let frame = 0;

            const report = () => {
                if (width < 0) return;
                let next = 0;
                while (next < limits.length && width >= limits[next]) next++;
                if (next === band) return;
                band = next;
                Utils.notifyDotNet(dotnet, 'OnColumnBand', next);
            };

            const observer = new ResizeObserver(entries => {
                const entry = entries[entries.length - 1];
                if (!entry) return;
                width = entry.contentRect.width;
                if (frame) return;
                frame = requestAnimationFrame(() => {
                    frame = 0;
                    report();
                });
            });
            observer.observe(root);

            const watch = {
                update(next: number[]) {
                    limits = next;
                    band = -1;
                    report();
                },
                dispose() {
                    observer.disconnect();
                    if (frame) cancelAnimationFrame(frame);
                    frame = 0;
                    if ((root as any)._bitDsbWatch === watch) delete (root as any)._bitDsbWatch;
                },
            };
            (root as any)._bitDsbWatch = watch;

            return watch;
        }
    }
}