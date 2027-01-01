namespace BitBlazorUI {
    interface BitChartZoomOptions {
        wheel: boolean;
        pan: boolean;
        drag: boolean;
    }

    // BitChart pointer interop - used for responsive sizing (always) and zoom/pan (optional).
    // Computes normalized cursor fractions and forwards wheel/drag gestures to .NET. All drawing
    // (geometry, scales, layout, animation) is done in C# and rendered as plain SVG.
    export class BitChart {
        // Observe an element's pixel size and report changes to .NET so the chart can render at real
        // device pixels (keeping font sizes constant, like Chart.js) instead of scaling a fixed viewBox.
        public static observe(element: HTMLElement, dotnet: DotNetObject, responsive: boolean) {
            let lastW = 0, lastH = 0, lastRtl = false;

            // The labels follow the direction the page lays the chart out in (SVG's own start and end do), and .NET
            // leaves them room by it: it is told of it before the first size, and again whenever it changes.
            function reportDirection() {
                const rtl = Utils.isRtl(element);
                if (rtl === lastRtl) return;
                lastRtl = rtl;
                dotnet.invokeMethodAsync('OnDirectionChange', rtl);
            }

            // A size reaches .NET only once the last one is answered: each one rebuilds the whole scene, and a window
            // dragged by its edge reports one every frame, which would queue up behind a chart slower than that. What
            // the element measures by then is read again, so the last size is always the one drawn.
            let resizing = false, resized = false, disposed = false;

            function report() {
                reportDirection();
                if (resizing) { resized = true; return; }

                const r = element.getBoundingClientRect();
                const w = Math.round(r.width), h = Math.round(r.height);
                if (w > 0 && h > 0 && (Math.abs(w - lastW) > 1 || Math.abs(h - lastH) > 1)) {
                    lastW = w; lastH = h;
                    resizing = true;
                    Utils.notifyDotNet(dotnet, 'OnResize', w, h).then(() => {
                        resizing = false;
                        if (!resized) return;
                        resized = false;
                        if (!disposed) report();
                    });
                }
            }

            // Arrow/Home/End/Space navigate the focused chart. Blazor evaluates @onkeydown:preventDefault
            // at render time, so it cannot decide per key - and cancelling every keydown would break Tab.
            // A capture listener decides per key, and only while the SVG itself has focus.
            const NAV_KEYS = ['ArrowUp', 'ArrowDown', 'ArrowLeft', 'ArrowRight', 'Home', 'End', ' ', 'Spacebar'];
            function onKeyDown(e: KeyboardEvent) {
                const target = e.target as Element | null;
                if (!target || target.tagName.toLowerCase() !== 'svg') return;
                if (NAV_KEYS.indexOf(e.key) >= 0) e.preventDefault();
            }
            element.addEventListener('keydown', onKeyDown, true);

            // WCAG 1.4.13: a tooltip the pointer opened can be dismissed without moving the pointer. Escape is heard
            // on the whole document, since the pointer gives the chart no focus, but only while this chart shows a
            // tooltip; a keydown from inside the plot is the plot's own Escape, already handled in .NET.
            // One Escape does one thing, as with a BitTooltip shown on hover (Utils.setupTooltip): the press is the
            // tooltip's alone, taken in the capture phase before a dialog the chart sits in hears it - unless a
            // component where the focus is claimed it first (Utils.claimEscape), or a modifier sends it on to the
            // surface around the chart, or an input method is composing.
            function onDocumentKeyDown(e: KeyboardEvent) {
                if (e.key !== 'Escape' || e.defaultPrevented) return;
                if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey || Utils.isComposingKey(e)) return;
                if (e.target instanceof Node && element.contains(e.target)) return;
                // Only a tooltip the pointer opened: one the keyboard position shows goes with the plot's focus.
                if (!element.querySelector('.bit-cht-tt') || !element.matches(':hover')) return;

                e.preventDefault();
                e.stopImmediatePropagation();
                Utils.notifyDotNet(dotnet, 'OnDismissTooltip');
            }
            document.addEventListener('keydown', onDocumentKeyDown, true);

            // A direction switched on the chart or on anything around it, which resizes nothing: by its dir, or by a class
            // or a style setting the CSS direction. Only the chart's own ancestors are watched, since a class or a style
            // changes all the time elsewhere on a page.
            reportDirection();
            const directions = new MutationObserver(reportDirection);
            for (let el: Element | null = element; el; el = el.parentElement) {
                directions.observe(el, { attributes: true, attributeFilter: ['dir', 'class', 'style'] });
            }

            let ro: ResizeObserver | null = null;
            let listening = false;
            if (responsive) {
                if (typeof ResizeObserver !== 'undefined') {
                    ro = new ResizeObserver(report);
                    ro.observe(element);
                } else {
                    window.addEventListener('resize', report);
                    listening = true;
                }
                report();
            }

            return {
                dispose() {
                    disposed = true;
                    element.removeEventListener('keydown', onKeyDown, true);
                    document.removeEventListener('keydown', onDocumentKeyDown, true);
                    directions.disconnect();
                    if (ro) ro.disconnect();
                    if (listening) window.removeEventListener('resize', report);
                }
            };
        }

        public static register(element: HTMLElement, dotnet: DotNetObject, opts: BitChartZoomOptions) {
            const state = { panning: false, lastX: 0, lastY: 0, startX: 0, startY: 0 };

            // Live touch/pen contacts, so a second finger can be recognised as a pinch.
            const contacts = new Map<number, { x: number, y: number }>();
            let pinchDistance = 0;

            function frac(e: { clientX: number, clientY: number }) {
                const r = element.getBoundingClientRect();
                return {
                    x: r.width ? (e.clientX - r.left) / r.width : 0.5,
                    y: r.height ? (e.clientY - r.top) / r.height : 0.5
                };
            }

            // A gesture reaches .NET once a frame, and the next only once the last is answered: every notch and move
            // until then adds up here, where each used to be a round trip and a rebuild of the whole scene.
            const acc = { steps: 0, wheelX: 0.5, wheelY: 0.5, scale: 1, pinchX: 0.5, pinchY: 0.5, dx: 0, dy: 0 };
            let frame = 0;
            let inFlight = false;
            let disposed = false;

            function pending() {
                return acc.steps !== 0 || acc.scale !== 1 || acc.dx !== 0 || acc.dy !== 0;
            }

            function schedule() {
                if (frame || inFlight || disposed) return;
                frame = requestAnimationFrame(flush);
            }

            async function flush() {
                frame = 0;
                inFlight = true;
                try {
                    if (acc.steps !== 0) {
                        const steps = acc.steps;
                        acc.steps = 0;
                        await dotnet.invokeMethodAsync('OnWheelZoomSteps', acc.wheelX, acc.wheelY, steps);
                    }
                    if (acc.scale !== 1) {
                        const scale = acc.scale;
                        acc.scale = 1;
                        await dotnet.invokeMethodAsync('OnPinchZoom', acc.pinchX, acc.pinchY, scale);
                    }
                    if (acc.dx !== 0 || acc.dy !== 0) {
                        const dx = acc.dx, dy = acc.dy;
                        acc.dx = acc.dy = 0;
                        await dotnet.invokeMethodAsync('OnPan', dx, dy);
                    }
                } catch {
                    // The chart is gone (or the circuit with it); what was left is dropped.
                } finally {
                    inFlight = false;
                    if (pending()) schedule();
                }
            }

            // The box a drag zooms into, drawn here on the rect the chart renders hidden for it (.bit-cht-drg), in the
            // coordinates of the chart's view box: no render of the chart per move.
            function drawBox(x0: number, y0: number, x1: number, y1: number) {
                const box = element.querySelector<SVGRectElement>('.bit-cht-drg');
                const svg = element.querySelector<SVGSVGElement>('svg.bit-cht-svg');
                if (!box || !svg) return;
                const vb = svg.viewBox.baseVal;
                const w = vb && vb.width ? vb.width : 0;
                const h = vb && vb.height ? vb.height : 0;
                box.setAttribute('x', String(Math.min(x0, x1) * w));
                box.setAttribute('y', String(Math.min(y0, y1) * h));
                box.setAttribute('width', String(Math.abs(x1 - x0) * w));
                box.setAttribute('height', String(Math.abs(y1 - y0) * h));
                box.setAttribute('visibility', 'visible');
            }

            function hideBox() {
                element.querySelector('.bit-cht-drg')?.setAttribute('visibility', 'hidden');
            }

            function onWheel(e: WheelEvent) {
                if (!opts.wheel) return;
                e.preventDefault();
                const f = frac(e);
                acc.wheelX = f.x;
                acc.wheelY = f.y;
                acc.steps += e.deltaY < 0 ? -1 : 1;
                schedule();
            }

            function distance() {
                const points = Array.from(contacts.values());
                const dx = points[0].x - points[1].x;
                const dy = points[0].y - points[1].y;
                return Math.sqrt(dx * dx + dy * dy);
            }

            function onDown(e: PointerEvent) {
                if (e.button !== 0) return;
                // Contacts are tracked whatever the pan settings are: pinching is the touch equivalent
                // of the wheel, so it belongs to zoom rather than to panning.
                if (e.pointerType !== 'mouse' && (opts.wheel || opts.pan || opts.drag)) {
                    contacts.set(e.pointerId, { x: e.clientX, y: e.clientY });
                    if (contacts.size === 2) {
                        // A second finger turns the gesture into a pinch, so the pan stops here.
                        state.panning = false;
                        pinchDistance = distance();
                        return;
                    }
                }
                if (!opts.pan && !opts.drag) return;
                state.panning = true;
                state.lastX = e.clientX;
                state.lastY = e.clientY;
                state.startX = e.clientX;
                state.startY = e.clientY;
                if (!opts.drag) element.style.cursor = 'grabbing';
                try { element.setPointerCapture(e.pointerId); } catch { }
            }

            function onMove(e: PointerEvent) {
                if (contacts.has(e.pointerId)) contacts.set(e.pointerId, { x: e.clientX, y: e.clientY });

                if (contacts.size === 2 && opts.wheel) {
                    const next = distance();
                    if (pinchDistance > 0 && next > 0) {
                        const points = Array.from(contacts.values());
                        const r = element.getBoundingClientRect();
                        const midX = (points[0].x + points[1].x) / 2;
                        const midY = (points[0].y + points[1].y) / 2;
                        acc.pinchX = r.width ? (midX - r.left) / r.width : 0.5;
                        acc.pinchY = r.height ? (midY - r.top) / r.height : 0.5;
                        acc.scale *= next / pinchDistance;
                        schedule();
                    }
                    pinchDistance = next;
                    return;
                }

                if (!state.panning) return;
                const r = element.getBoundingClientRect();
                if (opts.drag) {
                    const x0 = r.width ? (state.startX - r.left) / r.width : 0;
                    const y0 = r.height ? (state.startY - r.top) / r.height : 0;
                    const x1 = r.width ? (e.clientX - r.left) / r.width : 0;
                    const y1 = r.height ? (e.clientY - r.top) / r.height : 0;
                    drawBox(x0, y0, x1, y1);
                    return;
                }
                acc.dx += r.width ? (e.clientX - state.lastX) / r.width : 0;
                acc.dy += r.height ? (e.clientY - state.lastY) / r.height : 0;
                state.lastX = e.clientX;
                state.lastY = e.clientY;
                schedule();
            }

            function onUp(e: PointerEvent) {
                contacts.delete(e.pointerId);
                if (contacts.size < 2) pinchDistance = 0;
                if (!state.panning) return;
                state.panning = false;
                element.style.cursor = '';
                if (opts.drag) {
                    hideBox();
                    const r = element.getBoundingClientRect();
                    const x0 = r.width ? (state.startX - r.left) / r.width : 0;
                    const y0 = r.height ? (state.startY - r.top) / r.height : 0;
                    const x1 = r.width ? (e.clientX - r.left) / r.width : 0;
                    const y1 = r.height ? (e.clientY - r.top) / r.height : 0;
                    Utils.notifyDotNet(dotnet, 'OnDragEnd', x0, y0, x1, y1);
                }
            }

            function onDouble() {
                Utils.notifyDotNet(dotnet, 'OnResetZoom');
            }

            element.addEventListener('wheel', onWheel, { passive: false });
            element.addEventListener('pointerdown', onDown);
            element.addEventListener('pointermove', onMove);
            window.addEventListener('pointerup', onUp);
            window.addEventListener('pointercancel', onUp);
            element.addEventListener('dblclick', onDouble);

            return {
                dispose() {
                    disposed = true;
                    if (frame) cancelAnimationFrame(frame);
                    hideBox();
                    element.removeEventListener('wheel', onWheel);
                    element.removeEventListener('pointerdown', onDown);
                    element.removeEventListener('pointermove', onMove);
                    window.removeEventListener('pointerup', onUp);
                    window.removeEventListener('pointercancel', onUp);
                    element.removeEventListener('dblclick', onDouble);
                }
            };
        }

        // ---- export ----

        // Theme tokens an exported SVG always carries, beside the ones found in its markup (see serialize).
        private static readonly THEME_VARS = [
            '--bit-clr-fg-pri', '--bit-clr-fg-sec', '--bit-clr-brd-pri', '--bit-clr-brd-sec',
            '--bit-clr-bg-pri', '--bit-clr-pri', '--bit-tpg-font-family'
        ];

        // A background may be a var() - the default one is the chart's surface - which neither a canvas fill nor a
        // standalone file can read, so it is resolved against the chart the way the page itself would resolve it.
        // The probe reads background-color rather than color: it does not inherit, so a var() chain that resolves to
        // nothing falls back to transparent - no fill at all - instead of the chart's own text color.
        private static resolveColor(element: HTMLElement, color: string | null): string | null {
            if (!color || color.indexOf('var(') < 0) return color;
            const probe = document.createElement('span');
            probe.style.display = 'none';
            probe.style.backgroundColor = color;
            element.appendChild(probe);
            const resolved = getComputedStyle(probe).backgroundColor;
            element.removeChild(probe);
            if (!resolved || resolved === 'transparent' || /^rgba\([^)]*,\s*0\)$/.test(resolved)) return null;
            return resolved;
        }

        private static serialize(element: HTMLElement, background: string | null): string | null {
            const svg = element.querySelector('svg') as SVGSVGElement | null;
            if (!svg) return null;
            background = BitChart.resolveColor(element, background);

            const clone = svg.cloneNode(true) as SVGSVGElement;
            const box = svg.getBoundingClientRect();
            const width = Math.max(1, Math.round(box.width));
            const height = Math.max(1, Math.round(box.height));
            clone.setAttribute('xmlns', 'http://www.w3.org/2000/svg');
            clone.setAttribute('width', String(width));
            clone.setAttribute('height', String(height));
            clone.style.overflow = 'visible';

            // Interaction-only layers are not part of the picture.
            clone.querySelectorAll('.bit-cht-hover, .bit-cht-bands').forEach(n => n.remove());

            // A file is a picture, not the widget on the page: it takes no focus, has no keys to hand an application,
            // and the hint its description points at stays behind on the page.
            clone.setAttribute('role', 'img');
            clone.removeAttribute('tabindex');
            clone.removeAttribute('aria-describedby');

            // The background goes in before the scan below, so a var() only its fill reads is carried too.
            if (background) {
                const rect = document.createElementNS('http://www.w3.org/2000/svg', 'rect');
                rect.setAttribute('width', '100%');
                rect.setAttribute('height', '100%');
                rect.setAttribute('fill', background);
                clone.insertBefore(rect, clone.firstChild);
            }

            // Every custom property the drawing reads - the theme tokens, and the public --bit-Chart-* ones a
            // page may have set on :root, an ancestor or the chart's Style - resolves against the document, so
            // a standalone file has to carry the computed values with it. One left unset stays unset, and its
            // var() falls back exactly as it does on the page.
            const computed = getComputedStyle(svg);
            const names: string[] = BitChart.THEME_VARS.slice();
            const pattern = /var\(\s*(--[\w-]+)/g;
            const markup = clone.outerHTML;
            let match: RegExpExecArray | null;
            while ((match = pattern.exec(markup)) !== null) {
                if (names.indexOf(match[1]) < 0) names.push(match[1]);
            }
            for (const name of names) {
                const value = computed.getPropertyValue(name);
                if (value) clone.style.setProperty(name, value.trim());
            }

            // The direction the chart reads in comes from the page as well, so the file carries it too: its labels read
            // the way they did on the page, whatever page the file ends up in. The labels the renderer anchored to a side
            // of the screen keep their place in either direction by their own markup (see BitChartSvgPrimitive).
            clone.style.direction = computed.direction;
            return new XMLSerializer().serializeToString(clone);
        }

        public static exportSvg(element: HTMLElement, fileName: string, background: string | null) {
            const markup = BitChart.serialize(element, background);
            if (!markup) return false;
            BitChart.downloadBlob(fileName || 'chart.svg', new Blob([markup], { type: 'image/svg+xml;charset=utf-8' }));
            return true;
        }

        // Rasterizes the serialized SVG onto a canvas the caller can then read as a blob or a data URL.
        private static async rasterize(element: HTMLElement, scale: number, background: string | null) {
            background = BitChart.resolveColor(element, background);
            const markup = BitChart.serialize(element, background);
            if (!markup) return null;
            const svg = element.querySelector('svg') as SVGSVGElement;
            const box = svg.getBoundingClientRect();
            const ratio = Math.max(1, scale || 1);
            const width = Math.max(1, Math.round(box.width * ratio));
            const height = Math.max(1, Math.round(box.height * ratio));

            const url = URL.createObjectURL(new Blob([markup], { type: 'image/svg+xml;charset=utf-8' }));
            try {
                const image = new Image();
                image.width = width;
                image.height = height;
                await new Promise<void>((resolve, reject) => {
                    image.onload = () => resolve();
                    image.onerror = () => reject(new Error('svg load failed'));
                    image.src = url;
                });
                const canvas = document.createElement('canvas');
                canvas.width = width;
                canvas.height = height;
                const ctx = canvas.getContext('2d');
                if (!ctx) return null;
                if (background) {
                    ctx.fillStyle = background;
                    ctx.fillRect(0, 0, width, height);
                }
                ctx.drawImage(image, 0, 0, width, height);
                return canvas;
            } finally {
                URL.revokeObjectURL(url);
            }
        }

        public static async exportPng(element: HTMLElement, fileName: string, scale: number, background: string | null) {
            const canvas = await BitChart.rasterize(element, scale, background);
            if (!canvas) return false;
            const blob: Blob | null = await new Promise(resolve => canvas.toBlob(resolve, 'image/png'));
            if (!blob) return false;
            BitChart.downloadBlob(fileName || 'chart.png', blob);
            return true;
        }

        // Returns the standalone SVG markup instead of downloading it, so the caller can embed,
        // upload or store the picture itself.
        public static toSvgString(element: HTMLElement, background: string | null) {
            return BitChart.toStream(BitChart.serialize(element, background));
        }

        // Returns the rasterized chart as a data URL (the same picture exportPng downloads).
        public static async toDataUrl(element: HTMLElement, mimeType: string, scale: number, background: string | null) {
            const canvas = await BitChart.rasterize(element, scale, background);
            return BitChart.toStream(canvas ? canvas.toDataURL(mimeType || 'image/png') : null);
        }

        // The markup and the data URL of a sizeable chart are far larger than the 32 KB one message of a
        // Blazor Server circuit holds, and a result past it tears the circuit down, so they reach .NET as
        // the UTF-8 bytes of the text, which it reads as a stream (an IJSStreamReference) in chunks.
        // Nothing to read - a chart not rendered yet - is an empty array.
        private static toStream(text: string | null | undefined) {
            return new TextEncoder().encode(text ?? '');
        }

        public static downloadText(fileName: string, content: string, mimeType: string) {
            const type = mimeType || 'text/plain;charset=utf-8';
            // Spreadsheets read a CSV as the local codepage unless it opens with a byte order mark, so a
            // file of Japanese or Persian labels arrives as mojibake without one.
            const parts = type.indexOf('text/csv') === 0 ? ['﻿', content] : [content];
            BitChart.downloadBlob(fileName || 'chart.csv', new Blob(parts, { type }));
        }

        private static downloadBlob(fileName: string, blob: Blob) {
            const url = URL.createObjectURL(blob);
            const anchor = document.createElement('a');
            anchor.href = url;
            anchor.download = fileName;
            document.body.appendChild(anchor);
            anchor.click();
            document.body.removeChild(anchor);
            setTimeout(() => URL.revokeObjectURL(url), 0);
        }
    }
}
