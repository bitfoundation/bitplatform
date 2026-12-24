namespace BitBlazorUI {
    export class PdfViewer {
        private static _rezoomTimers = new WeakMap<HTMLElement, number>();
        // The zoom the canvases of a container are to be rasterized at: the latest one .NET named, through a paint
        // or a re-zoom, which a paint still waiting on its fonts reads once it gets to draw (see paintCanvasPages).
        private static _canvasScales = new WeakMap<HTMLElement, number>();
        // The currently trapped dialogs of every viewer on the page, innermost last, each with the control that opened
        // it, so closing one hands focus back to whatever the reader was on when it opened. The viewers' dialogs open
        // and close independently of each other - two documents asking for their passwords as they load, say - so the
        // one released is the dialog of that viewer that left the DOM, not whichever was trapped last.
        // `ifLost` marks a dialog that left the focus where it was (see trapFocus): its opener only gets the focus
        // back once the reader went into the dialog on their own (`entered`) and its closing dropped them onto <body>.
        // `watching` marks the listener waiting for the reader to go into such a dialog.
        private static readonly _focusReturn: { root: Element | null; dialog: HTMLElement; opener: HTMLElement | null; ifLost: boolean; entered: boolean; watching: boolean }[] = [];
        private static readonly _CAPS: CanvasLineCap[] = ["butt", "round", "square"];
        private static readonly _JOINS: CanvasLineJoin[] = ["miter", "round", "bevel"];

        public static getViewport(container: HTMLElement) {
            if (!container) {
                return { width: 0, height: 0 };
            }
            return { width: container.clientWidth, height: container.clientHeight };
        }

        public static scrollToPage(container: HTMLElement, pageNumber: number) {
            if (!container) {
                return;
            }
            const target = container.querySelector(`[data-page='${pageNumber}']`);
            if (target) {
                // .NET is already on this page: the spy has nothing to tell it on arrival.
                (container as any).__bitPdvLastPage = pageNumber;
                PdfViewer.scrollWithin(container, target, "start", "smooth", pageNumber);
                // Render the destination immediately so jumps don't land on a placeholder.
                PdfViewer.scheduleRender(container, (container as any).__bitPdvDotnet);
            }
        }

        // Scrolls `target` into view by scrolling ONLY `container` - unlike
        // scrollIntoView, which also scrolls every scrollable ancestor (including
        // the hosting page, yanking the whole document around when the viewer is
        // embedded mid-page).
        private static scrollWithin(container: HTMLElement, target: Element, block: "start" | "center" | "nearest", behavior: ScrollBehavior = "auto", page?: number) {
            const cRect = container.getBoundingClientRect();
            const tRect = target.getBoundingClientRect();

            let top = container.scrollTop;
            if (block === "start") {
                top += tRect.top - cRect.top;
            } else if (block === "center") {
                top += tRect.top - cRect.top - (container.clientHeight - tRect.height) / 2;
            } else if (tRect.top < cRect.top) {
                top += tRect.top - cRect.top;
            } else if (tRect.bottom > cRect.bottom) {
                top += Math.min(tRect.top - cRect.top, tRect.bottom - cRect.bottom);
            }

            let left = container.scrollLeft;
            if (tRect.left < cRect.left) {
                left += tRect.left - cRect.left;
            } else if (tRect.right > cRect.right) {
                left += Math.min(tRect.left - cRect.left, tRect.right - cRect.right);
            }

            if (top !== container.scrollTop || left !== container.scrollLeft) {
                if (behavior === "smooth") {
                    PdfViewer.holdScrollSpy(container, top, left, page);
                }
                container.scrollTo({ top, left, behavior });
            }
        }

        // A smooth jump crosses every page between where the reader was and where they
        // are going. Reported one by one, each would become the current page in turn -
        // moving a bound CurrentPage, raising OnPageChanged and announcing a page the
        // reader never stopped on. The spy is held until the jump arrives, then reports
        // once, wherever it actually landed. "Arrived" is the target offset reached (or
        // as near as the content allows) - a pause in scroll events is not enough, since
        // a browser that scrolls off the main thread can stall them mid-flight - with
        // the reader taking over, or a hard cap, as the ways out of a jump that never ends.
        private static holdScrollSpy(container: HTMLElement, top?: number, left?: number, page?: number) {
            const c = container as any;
            // Going somewhere replaces keeping the old spot (as GoToPage does in .NET): a
            // position stashed before this jump must not pull the reader back mid-flight.
            if (page) {
                c.__bitPdvViewAnchor = null;
            }
            if (c.__bitPdvSpyHold) {
                c.__bitPdvSpyHold.retarget(top, left);
                if (page) {
                    c.__bitPdvSpyHold.page = page;
                }
                return;
            }
            let settle = 0;
            let cap = 0;
            let goal = { top, left };
            // The goal as the content can actually reach it (a right-to-left surface
            // scrolls through negative offsets).
            const near = (want: number | undefined, now: number, max: number) =>
                want === undefined || Math.abs((want < 0 ? Math.max(want, -max) : Math.min(want, max)) - now) < 2;
            const arrived = () =>
                near(goal.top, container.scrollTop, container.scrollHeight - container.clientHeight)
                && near(goal.left, container.scrollLeft, container.scrollWidth - container.clientWidth);
            // Not keydown: a shortcut starts the next jump itself, which retargets the hold.
            const takeover = ["wheel", "touchstart", "pointerdown"];
            const release = () => {
                clearTimeout(settle);
                clearTimeout(cap);
                container.removeEventListener("scroll", restart);
                takeover.forEach((t) => container.removeEventListener(t, release));
                c.__bitPdvSpyHold = null;
                if (c.__bitPdvReportPage) {
                    c.__bitPdvReportPage();
                }
            };
            // Scrolling has paused (no scroll event for a while) short of the goal: WebKit
            // drops a smooth scroll when the content changes under it - the destination
            // rendering in, say - and nothing would ever finish the jump. The reader did
            // not take over (that releases the hold), so the jump is completed at once.
            const check = () => {
                if (!arrived()) {
                    container.scrollTo({ top: goal.top, left: goal.left, behavior: "instant" as ScrollBehavior });
                }
                release();
            };
            const restart = () => {
                clearTimeout(settle);
                settle = setTimeout(check, 150);
            };
            const retarget = (t?: number, l?: number) => {
                goal = { top: t, left: l };
                clearTimeout(cap);
                cap = setTimeout(release, 2000);
                restart();
            };
            container.addEventListener("scroll", restart, { passive: true });
            takeover.forEach((t) => container.addEventListener(t, release, { passive: true }));
            // `page` is where the jump is heading, which a zoom or resize landing mid-jump
            // keeps as the reading position (see stashViewAnchor).
            c.__bitPdvSpyHold = { retarget, release, page };
            retarget(top, left);
        }

        // Throttles render passes to one per animation frame.
        private static scheduleRender(container: HTMLElement, dotnetRef: any) {
            if (!container || !dotnetRef || (container as any).__bitPdvRenderScheduled) {
                return;
            }
            (container as any).__bitPdvRenderScheduled = true;
            (container as any).__bitPdvRenderFrame = requestAnimationFrame(() => {
                (container as any).__bitPdvRenderScheduled = false;
                PdfViewer.renderVisiblePages(container, dotnetRef);
            });
        }

        // Scroll-driven rendering: rendering a page runs .NET on the UI thread (on
        // WASM there is only one thread), so a render pass on every scroll frame
        // freezes the scroll itself. Instead, while the user is actively scrolling,
        // allow at most one pass every 300ms, plus one trailing pass shortly after
        // scrolling settles - placeholders stay smooth mid-fling and fill in the
        // moment the user slows down (the behavior of native pdf viewers).
        private static throttleRender(container: HTMLElement, dotnetRef: any) {
            const c = container as any;
            clearTimeout(c.__bitPdvRenderDebounce);
            const now = performance.now();
            if (now - (c.__bitPdvLastRenderPass || 0) >= 300) {
                c.__bitPdvLastRenderPass = now;
                PdfViewer.scheduleRender(container, dotnetRef);
            } else {
                c.__bitPdvRenderDebounce = setTimeout(() => {
                    c.__bitPdvLastRenderPass = performance.now();
                    PdfViewer.scheduleRender(container, dotnetRef);
                }, 100);
            }
        }

        // Computes which pages intersect the viewport (expanded by a buffer) and asks
        // .NET to render any that are not rendered yet. Only pages still showing a
        // placeholder are reported, so scrolling across already-rendered pages costs
        // no interop round-trip at all (on WASM every call runs on the UI thread).
        // The pages element carries the document's direction; the surface around it may
        // not, so ask the one that actually lays the pages out.
        private static isRtl(container: HTMLElement) {
            const pages = container.querySelector(".bit-pdv-pages") as HTMLElement | null;
            return getComputedStyle(pages || container).direction === "rtl";
        }

        private static renderVisiblePages(container: HTMLElement, dotnetRef: any) {
            const pages = container.querySelectorAll("[data-page]");
            if (!pages.length) {
                return;
            }
            const rect = container.getBoundingClientRect();
            // Horizontal scrolling is the one layout whose pages do NOT run down the
            // page: measure along the axis they actually flow on, so the early exit
            // below stays valid (in every other mode - including wrapped - document
            // order is monotonic in `top`).
            const horizontal = container.getAttribute("data-bit-pdv-axis") === "h";
            // A right-to-left horizontal layout flows the other way along x: later pages
            // sit further LEFT, so raw left/right would break out of the loop at the very
            // first page once it scrolled off. Mirroring x keeps `near` monotonic in
            // document order, which is what the early break relies on.
            const rtl = horizontal && PdfViewer.isRtl(container);
            const extent = horizontal ? container.clientWidth : container.clientHeight;
            const buffer = Math.max(extent * 1.5, 800);
            const near = (r: DOMRect) => horizontal ? (rtl ? -r.right : r.left) : r.top;
            const far = (r: DOMRect) => horizontal ? (rtl ? -r.left : r.right) : r.bottom;
            const viewNear = horizontal ? (rtl ? -rect.right : rect.left) : rect.top;
            const viewFar = horizontal ? (rtl ? -rect.left : rect.right) : rect.bottom;
            const lo = viewNear - buffer;
            const hi = viewFar + buffer;

            // Pages actually on screen are requested before buffer pages (which are
            // ordered by distance from the viewport) - pages render one at a time on
            // the .NET side, so this ordering is what the user perceives as speed.
            const visible: number[] = [];
            const buffered: { n: number, d: number }[] = [];
            const mid = (viewNear + viewFar) / 2;
            for (let i = 0; i < pages.length; i++) {
                const page = pages[i];
                const r = page.getBoundingClientRect();
                // Page mode (and presentation) hides every page but the current one, and a
                // display:none element measures as all zeros: it is neither visible nor a
                // meaningful distance away, so measuring it would queue the WHOLE document
                // and defeat both the ordered early exit below and eviction.
                if (r.width === 0 && r.height === 0) {
                    continue;
                }
                if (near(r) > hi) {
                    break; // pages are laid out in order; everything after is further along
                }
                if (far(r) < lo || !page.querySelector(".bit-pdv-page-placeholder")) {
                    continue;
                }
                const n = parseInt(page.getAttribute("data-page") || "", 10);
                if (Number.isNaN(n)) {
                    continue;
                }
                if (far(r) >= viewNear && near(r) <= viewFar) {
                    visible.push(n);
                } else {
                    buffered.push({ n, d: Math.abs((near(r) + far(r)) / 2 - mid) });
                }
            }
            buffered.sort((a, b) => a.d - b.d);
            const needed = visible.concat(buffered.map(b => b.n));
            if (needed.length) {
                Utils.notifyDotNet(dotnetRef, "EnsurePagesRendered", needed);
            }
        }

        public static registerScrollSpy(container: HTMLElement, dotnetRef: any) {
            if (!container) {
                return;
            }
            PdfViewer.disposeScrollSpy(container);
            (container as any).__bitPdvDotnet = dotnetRef;

            const ratios = new Map<Element, number>();
            const report = () => {
                let best: Element | null = null;
                let bestRatio = 0;
                ratios.forEach((ratio, el) => {
                    if (ratio > bestRatio) {
                        bestRatio = ratio;
                        best = el;
                    }
                });
                if (best) {
                    const n = parseInt((best as Element).getAttribute("data-page") || "", 10);
                    // Only cross the interop boundary when the focused page actually
                    // changed - the observer fires on every threshold crossing while
                    // scrolling, and each call would otherwise run .NET on the UI thread.
                    if (!Number.isNaN(n) && (container as any).__bitPdvLastPage !== n) {
                        (container as any).__bitPdvLastPage = n;
                        Utils.notifyDotNet(dotnetRef, "OnPageVisible", n);
                    }
                }
            };
            const observer = new IntersectionObserver(
                (entries) => {
                    for (const entry of entries) {
                        ratios.set(entry.target, entry.isIntersecting ? entry.intersectionRatio : 0);
                    }
                    // A jump in flight passes over every page between here and there;
                    // only where it lands is the reader's page (see holdScrollSpy). Nor is
                    // the page under a stale offset while a kept reading position waits to
                    // be restored after a zoom or rotation (bounded, should the restore
                    // never come).
                    const c = container as any;
                    const anchored = c.__bitPdvViewAnchor && performance.now() - c.__bitPdvViewAnchor.at < 2000;
                    if (!c.__bitPdvSpyHold && !anchored) {
                        report();
                    }
                },
                { root: container, threshold: [0, 0.25, 0.5, 0.75, 1] }
            );
            // A held spy reports when the jump settles, which can be before the observer
            // has delivered the entries for it (a page mode hiding the page just left,
            // say) - so that report measures the pages itself instead of trusting ratios
            // that may still describe the layout before the jump.
            (container as any).__bitPdvReportPage = () => {
                const rect = container.getBoundingClientRect();
                ratios.clear();
                container.querySelectorAll("[data-page]").forEach((page) => {
                    const r = page.getBoundingClientRect();
                    const w = Math.max(0, Math.min(r.right, rect.right) - Math.max(r.left, rect.left));
                    const h = Math.max(0, Math.min(r.bottom, rect.bottom) - Math.max(r.top, rect.top));
                    const area = r.width * r.height;
                    ratios.set(page, area > 0 ? (w * h) / area : 0);
                });
                report();
            };

            container.querySelectorAll("[data-page]").forEach((p) => observer.observe(p));
            (container as any).__bitPdvObserver = observer;

            // Lazy rendering: on every scroll (throttled to animation frames) work out
            // which pages fall within the viewport plus a generous buffer and ask .NET
            // to render any that are still placeholders. This fills the surface ahead of
            // the user like the browser's built-in viewer, instead of rendering the whole
            // document up front. A geometry check is used (rather than a second
            // IntersectionObserver with rootMargin) because it fires reliably on every
            // scroll for an element scroll-container.
            const onScroll = () => PdfViewer.throttleRender(container, dotnetRef);
            container.addEventListener("scroll", onScroll, { passive: true });
            (container as any).__bitPdvScroll = onScroll;
            PdfViewer.scheduleRender(container, dotnetRef); // initial fill

            // Delegate clicks on internal-link hotspots ([data-bit-pdv-page]) to page nav.
            const onClick = (e: MouseEvent) => {
                const target = e.target as HTMLElement;
                const hot = target.closest && target.closest("[data-bit-pdv-page]");
                if (hot) {
                    const n = parseInt(hot.getAttribute("data-bit-pdv-page") || "", 10);
                    if (!Number.isNaN(n)) {
                        e.preventDefault();
                        // A link whose destination named a vertical position navigates
                        // through .NET, which knows the page height and zoom the offset
                        // has to be measured against; a plain one scrolls straight away.
                        const raw = hot.getAttribute("data-bit-pdv-top");
                        const top = raw === null ? null : parseFloat(raw);
                        (container as any).__bitPdvLastPage = n;
                        if (top !== null && !Number.isNaN(top)) {
                            Utils.notifyDotNet(dotnetRef, "OnLinkNavigate", n, top);
                        } else {
                            PdfViewer.scrollToPage(container, n);
                            Utils.notifyDotNet(dotnetRef, "OnPageVisible", n);
                        }
                    }
                    return;
                }
                // Presenting: a click anywhere on the slide advances, the way every
                // presentation tool works. A click on a link (handled above) or an
                // actual text selection is not an advance.
                const root = container.closest(".bit-pdv-presenting");
                if (root && !target.closest("a") && !window.getSelection()?.toString()) {
                    Utils.notifyDotNet(dotnetRef, "OnShortcut", e.shiftKey ? "prev" : "next");
                }
            };
            container.addEventListener("click", onClick);
            (container as any).__bitPdvClick = onClick;

            // A Shift+click is how a browser EXTENDS the selection, so left alone the
            // click that means "previous slide" would first select the text between the
            // last click and this one - and a click over a selection is not an advance.
            // Stopping the extension where it starts keeps Shift+click a page turn.
            const onMouseDown = (e: MouseEvent) => {
                if (e.shiftKey && e.button === 0 && container.closest(".bit-pdv-presenting")) {
                    e.preventDefault();
                }
            };
            container.addEventListener("mousedown", onMouseDown);
            (container as any).__bitPdvMouseDown = onMouseDown;

            // Ctrl+wheel (and pinch, which browsers report as ctrl+wheel) zooms, keeping
            // the point under the cursor where it is instead of jumping to the top-left.
            // One zoom is out at a time, since each one draws the viewer anew: the steps taken
            // meanwhile are summed and follow as one, around the point last under the pointer.
            const zoom = { steps: 0, x: 0, y: 0, out: false };
            const zoomBy = (steps: number, x: number, y: number) => {
                PdfViewer.stashZoomAnchor(container, x, y);
                zoom.steps += steps;
                zoom.x = x;
                zoom.y = y;
                sendZoom();
            };
            const sendZoom = () => {
                if (zoom.out || !zoom.steps) {
                    return;
                }
                // The render of the zoom before this one may have taken the anchor with it.
                if (!(container as any).__bitPdvZoomAnchor) {
                    PdfViewer.stashZoomAnchor(container, zoom.x, zoom.y);
                }
                const steps = zoom.steps;
                zoom.steps = 0;
                zoom.out = true;
                Utils.notifyDotNet(dotnetRef, "OnWheelZoomSteps", steps).then(() => {
                    zoom.out = false;
                    if (container.isConnected) {
                        sendZoom();
                    }
                });
            };

            const onWheel = (e: WheelEvent) => {
                if (e.ctrlKey) {
                    e.preventDefault();
                    zoomBy(e.deltaY < 0 ? -1 : 1, e.clientX, e.clientY);
                }
            };
            container.addEventListener("wheel", onWheel, { passive: false });
            (container as any).__bitPdvWheel = onWheel;

            // Hand tool: while .bit-pdv-pan is on the surface, dragging scrolls it
            // instead of selecting. Pointer events cover mouse, pen and single-finger
            // touch alike; touch already pans natively, so only a mouse/pen primary
            // button is captured (capturing touch here would fight the native scroll).
            const pan = { active: false, id: -1, x: 0, y: 0, left: 0, top: 0 };
            const onPointerDown = (e: PointerEvent) => {
                if (!container.classList.contains("bit-pdv-pan") || e.button !== 0 || e.pointerType === "touch") {
                    return;
                }
                pan.active = true;
                pan.id = e.pointerId;
                pan.x = e.clientX;
                pan.y = e.clientY;
                pan.left = container.scrollLeft;
                pan.top = container.scrollTop;
                container.setPointerCapture(e.pointerId);
                e.preventDefault();
            };
            const onPointerMove = (e: PointerEvent) => {
                if (!pan.active || e.pointerId !== pan.id) {
                    return;
                }
                container.scrollLeft = pan.left - (e.clientX - pan.x);
                container.scrollTop = pan.top - (e.clientY - pan.y);
            };
            const onPointerUp = (e: PointerEvent) => {
                if (!pan.active || e.pointerId !== pan.id) {
                    return;
                }
                pan.active = false;
                try {
                    container.releasePointerCapture(e.pointerId);
                } catch { /* the pointer may already be gone */ }
            };
            container.addEventListener("pointerdown", onPointerDown);
            container.addEventListener("pointermove", onPointerMove);
            container.addEventListener("pointerup", onPointerUp);
            container.addEventListener("pointercancel", onPointerUp);
            (container as any).__bitPdvPan = { onPointerDown, onPointerMove, onPointerUp };

            // Two-finger pinch to zoom. Browsers report a trackpad pinch as ctrl+wheel
            // (handled above), but a touchscreen pinch arrives as two touch points and
            // is otherwise swallowed by the page's own zoom.
            const pinch = { active: false, distance: 0, scale: 1 };
            const spread = (t: TouchList) => Math.hypot(
                t[0].clientX - t[1].clientX, t[0].clientY - t[1].clientY);
            // One page (or spread) at a time, a horizontal swipe turns the page - on a phone
            // the surface then has nothing to scroll sideways, and the toolbar's arrows are
            // the only other way on. A page zoomed wider than the surface keeps the swipe
            // for panning it.
            const swipe = { x: 0, y: 0, time: 0, tracking: false };
            const onTouchStart = (e: TouchEvent) => {
                if (e.touches.length === 2) {
                    pinch.active = true;
                    pinch.distance = spread(e.touches);
                    pinch.scale = 1;
                }
                swipe.tracking = e.touches.length === 1;
                if (swipe.tracking) {
                    swipe.x = e.touches[0].clientX;
                    swipe.y = e.touches[0].clientY;
                    swipe.time = Date.now();
                }
            };
            const onTouchMove = (e: TouchEvent) => {
                if (!pinch.active || e.touches.length !== 2 || pinch.distance <= 0) {
                    return;
                }
                e.preventDefault();
                const ratio = spread(e.touches) / pinch.distance;
                const x = (e.touches[0].clientX + e.touches[1].clientX) / 2;
                const y = (e.touches[0].clientY + e.touches[1].clientY) / 2;
                PdfViewer.stashZoomAnchor(container, x, y);
                // Only cross the interop boundary once the pinch has actually moved a
                // step's worth: .NET clamps and re-renders, so a call per touchmove
                // frame would stall the UI thread on WebAssembly.
                if (ratio / pinch.scale > 1.1) {
                    pinch.scale *= 1.1;
                    zoomBy(-1, x, y);
                } else if (pinch.scale / ratio > 1.1) {
                    pinch.scale /= 1.1;
                    zoomBy(1, x, y);
                }
            };
            const onTouchEnd = (e: TouchEvent) => {
                if (e.touches.length < 2) {
                    pinch.active = false;
                }
                if (!swipe.tracking || e.type !== "touchend" || e.changedTouches.length !== 1) {
                    swipe.tracking = false;
                    return;
                }
                swipe.tracking = false;
                const root = container.closest(".bit-pdv") as HTMLElement | null;
                if (!root || !PdfViewer.isPaged(root) || container.scrollWidth > container.clientWidth + 1) {
                    return;
                }
                const dx = e.changedTouches[0].clientX - swipe.x;
                const dy = e.changedTouches[0].clientY - swipe.y;
                if (Math.abs(dx) < 50 || Math.abs(dx) < 2 * Math.abs(dy) || Date.now() - swipe.time > 800) {
                    return;
                }
                // The pages run the way the reading direction does, so a right-to-left
                // viewer turns forward on a swipe to the right.
                const forward = getComputedStyle(root).direction === "rtl" ? dx > 0 : dx < 0;
                Utils.notifyDotNet(dotnetRef, "OnShortcut", forward ? "next" : "prev");
            };
            container.addEventListener("touchstart", onTouchStart, { passive: true });
            container.addEventListener("touchmove", onTouchMove, { passive: false });
            container.addEventListener("touchend", onTouchEnd, { passive: true });
            container.addEventListener("touchcancel", onTouchEnd, { passive: true });
            (container as any).__bitPdvTouch = { onTouchStart, onTouchMove, onTouchEnd };

            // Notify .NET when the container resizes (used for fit-to-width/page).
            if (typeof ResizeObserver !== "undefined") {
                // One report at a time: a fit measures the box again itself, so those of the
                // frames it takes (a sidebar sliding, a window being dragged) become one more.
                let out = false, again = false;
                const report = () => {
                    if (out) {
                        again = true;
                        return;
                    }
                    out = true;
                    Utils.notifyDotNet(dotnetRef, "OnViewportResized").then(() => {
                        out = false;
                        if (again && container.isConnected) {
                            again = false;
                            report();
                        }
                    });
                };
                const resize = new ResizeObserver(() => {
                    report();
                    PdfViewer.scheduleRender(container, dotnetRef);
                });
                resize.observe(container);
                (container as any).__bitPdvResize = resize;
            }
        }

        public static disposeScrollSpy(container: HTMLElement) {
            if (!container) {
                return;
            }
            PdfViewer.clearSearch(container);
            const c = container as any;
            if (c.__bitPdvObserver) {
                c.__bitPdvObserver.disconnect();
                c.__bitPdvObserver = null;
            }
            // A held jump outlives this: a layout change re-registers the spy mid-jump,
            // and the jump is still heading where it was. Its release reports through
            // whichever spy is registered by then - none, once the viewer is gone - and
            // its own cap bounds how long it lingers.
            c.__bitPdvReportPage = null;
            if (c.__bitPdvScroll) {
                container.removeEventListener("scroll", c.__bitPdvScroll);
                c.__bitPdvScroll = null;
            }
            clearTimeout(c.__bitPdvRenderDebounce);
            c.__bitPdvRenderDebounce = null;
            c.__bitPdvLastRenderPass = 0;
            // A render pass queued for the next animation frame would invoke the
            // (about to be disposed) .NET reference; cancel it and clear the flag so
            // a re-registration can schedule its initial render normally.
            cancelAnimationFrame(c.__bitPdvRenderFrame);
            c.__bitPdvRenderFrame = null;
            c.__bitPdvRenderScheduled = false;
            if (c.__bitPdvClick) {
                container.removeEventListener("click", c.__bitPdvClick);
                c.__bitPdvClick = null;
            }
            if (c.__bitPdvMouseDown) {
                container.removeEventListener("mousedown", c.__bitPdvMouseDown);
                c.__bitPdvMouseDown = null;
            }
            if (c.__bitPdvWheel) {
                container.removeEventListener("wheel", c.__bitPdvWheel);
                c.__bitPdvWheel = null;
            }
            if (c.__bitPdvPan) {
                container.removeEventListener("pointerdown", c.__bitPdvPan.onPointerDown);
                container.removeEventListener("pointermove", c.__bitPdvPan.onPointerMove);
                container.removeEventListener("pointerup", c.__bitPdvPan.onPointerUp);
                container.removeEventListener("pointercancel", c.__bitPdvPan.onPointerUp);
                c.__bitPdvPan = null;
            }
            if (c.__bitPdvTouch) {
                container.removeEventListener("touchstart", c.__bitPdvTouch.onTouchStart);
                container.removeEventListener("touchmove", c.__bitPdvTouch.onTouchMove);
                container.removeEventListener("touchend", c.__bitPdvTouch.onTouchEnd);
                container.removeEventListener("touchcancel", c.__bitPdvTouch.onTouchEnd);
                c.__bitPdvTouch = null;
            }
            c.__bitPdvDotnet = null;
            c.__bitPdvLastPage = null;
            if (c.__bitPdvResize) {
                c.__bitPdvResize.disconnect();
                c.__bitPdvResize = null;
            }
        }

        // Remembers where the point being zoomed about sits in the content, as a
        // fraction of the scrollable extent plus its offset inside the viewport. Both
        // change when the pages are re-sized, which is why the fraction (not the pixel
        // offset) is what survives the zoom.
        private static stashZoomAnchor(container: HTMLElement, clientX: number, clientY: number) {
            const rect = container.getBoundingClientRect();
            const x = clientX - rect.left;
            const y = clientY - rect.top;
            (container as any).__bitPdvZoomAnchor = {
                x, y,
                fx: container.scrollWidth > 0 ? (container.scrollLeft + x) / container.scrollWidth : 0,
                fy: container.scrollHeight > 0 ? (container.scrollTop + y) / container.scrollHeight : 0,
            };
        }

        // Remembers the reading position ahead of a zoom that has no cursor to keep
        // still (a toolbar button, the dropdown, a bound Zoom, the API): the page at
        // the viewport's leading edge and how far into it that edge falls. Kept as a
        // fraction OF THE PAGE, not of the whole content, because the gaps between
        // pages do not scale - over a long document a content fraction drifts by
        // whole pages. A wheel or pinch anchor already stashed takes precedence.
        public static stashViewAnchor(container: HTMLElement) {
            const c = container as any;
            if (!container || c.__bitPdvZoomAnchor) {
                return;
            }
            const horizontal = container.getAttribute("data-bit-pdv-axis") === "h";
            // Mid-jump the spot under the viewport is only a page being flown over: the
            // reader's position is the page the jump is heading for.
            if (c.__bitPdvSpyHold && c.__bitPdvSpyHold.page) {
                c.__bitPdvViewAnchor = { at: performance.now(), page: String(c.__bitPdvSpyHold.page), horizontal, fx: 0, fy: 0 };
                return;
            }
            const rect = container.getBoundingClientRect();
            const pages = container.querySelectorAll("[data-page]");
            for (let i = 0; i < pages.length; i++) {
                const r = pages[i].getBoundingClientRect();
                if (r.width === 0 && r.height === 0) {
                    continue; // hidden by page mode
                }
                if ((horizontal ? r.right : r.bottom) <= (horizontal ? rect.left : rect.top)) {
                    continue; // entirely before the viewport
                }
                c.__bitPdvViewAnchor = {
                    at: performance.now(),
                    page: pages[i].getAttribute("data-page"),
                    horizontal,
                    fx: r.width > 0 ? (rect.left - r.left) / r.width : 0,
                    fy: r.height > 0 ? (rect.top - r.top) / r.height : 0,
                };
                return;
            }
        }

        // Puts the stashed point back under the cursor (or the stashed page back at
        // the viewport's edge) now that the pages have been re-sized. A no-op when
        // nothing was stashed.
        public static restoreZoomAnchor(container: HTMLElement) {
            if (!container) {
                return;
            }
            const c = container as any;
            const anchor = c.__bitPdvZoomAnchor;
            const view = c.__bitPdvViewAnchor;
            c.__bitPdvZoomAnchor = null;
            c.__bitPdvViewAnchor = null;
            if (anchor) {
                container.scrollLeft = anchor.fx * container.scrollWidth - anchor.x;
                container.scrollTop = anchor.fy * container.scrollHeight - anchor.y;
                return;
            }
            if (!view) {
                return;
            }
            const page = container.querySelector(`[data-page='${view.page}']`);
            if (!page) {
                return;
            }
            const rect = container.getBoundingClientRect();
            const r = page.getBoundingClientRect();
            // The scrolling axis always follows the page; the cross axis only when the
            // viewport started inside the page, since a page narrower than the surface
            // is centered by a margin that does not scale with it.
            let top = container.scrollTop;
            let left = container.scrollLeft;
            if (!view.horizontal || view.fy >= 0) {
                top += r.top - rect.top + view.fy * r.height;
            }
            if (view.horizontal || view.fx >= 0) {
                left += r.left - rect.left + view.fx * r.width;
            }
            // An explicit instant scroll, not an offset assignment: a jump still in
            // flight is heading for where its page sat before the re-size, and WebKit
            // lets that animation run on over a plain assignment. The hold then waits
            // for this offset - the computed one, since reading it back mid-animation
            // can return where the animation had got to.
            container.scrollTo({ top, left, behavior: "instant" as ScrollBehavior });
            if (c.__bitPdvSpyHold) {
                c.__bitPdvSpyHold.retarget(top, left);
            }
            // The spy stayed quiet while the spot was pending; once the observer has
            // seen the restored offset, report the page it shows - unless a jump is
            // still held, whose own release reports where it lands.
            setTimeout(() => !c.__bitPdvSpyHold && c.__bitPdvReportPage && c.__bitPdvReportPage(), 100);
        }

        // Scrolls a page to the top of the surface, then a further `offset` CSS pixels
        // down it - which is how a bookmark or link that points into the MIDDLE of a
        // long page lands where it means to instead of at the page's top edge.
        public static scrollToPageOffset(container: HTMLElement, pageNumber: number, offset: number) {
            if (!container) {
                return;
            }
            const target = container.querySelector(`[data-page='${pageNumber}']`);
            if (!target) {
                return;
            }
            const cRect = container.getBoundingClientRect();
            const tRect = target.getBoundingClientRect();
            const top = container.scrollTop + (tRect.top - cRect.top) + (offset || 0);
            const left = container.scrollLeft + Math.min(0, tRect.left - cRect.left);
            (container as any).__bitPdvLastPage = pageNumber;
            PdfViewer.holdScrollSpy(container, top, left, pageNumber);
            container.scrollTo({ top, left, behavior: "smooth" });
            PdfViewer.scheduleRender(container, (container as any).__bitPdvDotnet);
        }

        // ----- Keyboard shortcuts -----
        //
        // Matched here rather than in .NET because only the event carries the target
        // (so typing in the find or page box is never mistaken for a shortcut) and
        // only preventDefault can stop the BROWSER's own Ctrl+P / Ctrl+F / Ctrl+S.
        // Every match is forwarded to .NET as a single command string.

        // Whether the event originates from something the user is typing into, where
        // a bare letter is text and not a command.
        private static isTypingTarget(target: EventTarget | null) {
            const el = target as HTMLElement | null;
            if (!el || !el.tagName) {
                return false;
            }
            const tag = el.tagName.toLowerCase();
            return tag === "input" || tag === "textarea" || tag === "select" || el.isContentEditable === true;
        }

        // Whether the event originates from a control that gives the navigation keys
        // (Home/End, the arrows, Space) a meaning of its own: a button presses on
        // Space, and the bookmark tree, the thumbnail list and the dialogs move their
        // own focus with the arrows and Home/End. Taking those keys there would page
        // the document instead of - or as well as - doing what the control says.
        private static ownsNavigationKeys(target: EventTarget | null, root: HTMLElement) {
            const el = target as HTMLElement | null;
            if (!el || !el.closest) {
                return false;
            }
            const owner = el.closest("button,summary,[role='tree'],[role='listbox'],[role='dialog']");
            return !!owner && root.contains(owner);
        }

        // Whether the viewer is showing one page (or spread) at a time - the layout in
        // which the surface does not scroll, so the arrow and space keys have nothing to
        // scroll and page instead. Presentation mode is that layout by definition.
        private static isPaged(root: HTMLElement) {
            return !!root.querySelector(".bit-pdv-pages.bit-pdv-single");
        }

        private static resolveShortcut(e: KeyboardEvent, root: HTMLElement): { command: string, prevent: boolean } | null {
            const mod = e.ctrlKey || e.metaKey;
            const typing = PdfViewer.isTypingTarget(e.target);

            if (mod && e.altKey && (e.key === "p" || e.key === "P")) {
                return { command: "presentation", prevent: true };
            }
            if (mod && !e.altKey) {
                switch (e.key) {
                    case "+": case "=": return { command: "zoomIn", prevent: true };
                    case "-": return { command: "zoomOut", prevent: true };
                    case "0": return { command: "actualSize", prevent: true };
                    case "f": case "F": return { command: "find", prevent: true };
                    case "g": case "G": return { command: e.shiftKey ? "findPrev" : "findNext", prevent: true };
                    case "p": case "P": return { command: "print", prevent: true };
                    case "s": case "S": return { command: "download", prevent: true };
                }
                return null;
            }

            if (e.key === "F4") {
                return { command: "sidebar", prevent: true };
            }
            if (e.key === "Escape") {
                // Only the plain key, the one the root claims (EscapeClaim): an Escape with a
                // modifier is claimed by nobody, so it goes on to a dialog the viewer sits in,
                // and closing something here as well would make one press do two things.
                if (e.altKey || e.ctrlKey || e.metaKey || e.shiftKey) {
                    return null;
                }
                // The find box closes itself on Escape (so it still does with the
                // shortcuts off). Forwarding that same key as well would reach .NET a
                // second time and, depending on which call lands first, either close
                // the box twice or close it and then also leave presentation mode.
                const el = e.target as HTMLElement | null;
                if (el && el.classList && el.classList.contains("bit-pdv-search-input")) {
                    return null;
                }
                // Nor is one a part of the viewer claimed first (data-bit-esc, see
                // Utils.claimEscape) - the properties or the password dialog closing on
                // it - forwarded on top: one Escape does one thing. The root's own claim
                // (EscapeClaim) is this shortcut's, so it is still forwarded.
                const claimer = (BitBlazorUI as any).Utils?.escapeClaimer?.(e) as Element | null | undefined;
                if (claimer && claimer !== root && root.contains(claimer)) {
                    return null;
                }
                return { command: "escape", prevent: false };
            }
            if (typing || e.altKey) {
                return null;
            }

            switch (e.key) {
                case "n": case "j": case "PageDown": return { command: "next", prevent: e.key !== "PageDown" };
                case "p": case "k": case "PageUp": return { command: "prev", prevent: e.key !== "PageUp" };
                case "r": return { command: "rotateCw", prevent: true };
                case "R": return { command: "rotateCcw", prevent: true };
            }

            if (PdfViewer.ownsNavigationKeys(e.target, root)) {
                return null;
            }

            switch (e.key) {
                case "Home": return { command: "first", prevent: true };
                case "End": return { command: "last", prevent: true };
            }

            // One page at a time: the surface has nothing to scroll, so the keys that
            // would scroll it turn the page instead (and only then - in a scrolling
            // layout they must keep scrolling).
            if (PdfViewer.isPaged(root)) {
                switch (e.key) {
                    case "ArrowRight": case "ArrowDown": return { command: "next", prevent: true };
                    case "ArrowLeft": case "ArrowUp": return { command: "prev", prevent: true };
                    case " ": case "Spacebar":
                        return { command: e.shiftKey ? "prev" : "next", prevent: true };
                }
            }
            return null;
        }

        public static registerKeyboard(root: HTMLElement, dotnetRef: any) {
            if (!root || !dotnetRef) {
                return;
            }
            PdfViewer.disposeKeyboard(root);
            const onKeyDown = (e: KeyboardEvent) => {
                const hit = PdfViewer.resolveShortcut(e, root);
                if (!hit) {
                    return;
                }
                if (hit.prevent) {
                    e.preventDefault();
                }
                Utils.notifyDotNet(dotnetRef, "OnShortcut", hit.command);
            };
            root.addEventListener("keydown", onKeyDown);
            (root as any).__bitPdvKeys = onKeyDown;
        }

        public static disposeKeyboard(root: HTMLElement) {
            if (!root) {
                return;
            }
            const r = root as any;
            if (r.__bitPdvKeys) {
                root.removeEventListener("keydown", r.__bitPdvKeys);
                r.__bitPdvKeys = null;
            }
        }

        // ----- Drag and drop -----
        //
        // A pdf dropped on the viewer is handed to the file input the open-file control
        // already renders, and a synthetic change event lets Blazor read it exactly as
        // it reads a picked file - no second path across interop for the bytes.

        public static registerDropZone(root: HTMLElement) {
            if (!root) {
                return;
            }
            PdfViewer.disposeDropZone(root);

            const isFileDrag = (e: DragEvent) =>
                !!e.dataTransfer && Array.prototype.indexOf.call(e.dataTransfer.types || [], "Files") !== -1;

            const onDragOver = (e: DragEvent) => {
                if (!isFileDrag(e)) {
                    return;
                }
                e.preventDefault();
                if (e.dataTransfer) {
                    e.dataTransfer.dropEffect = "copy";
                }
                root.classList.add("bit-pdv-dropping");
            };
            const onDragLeave = (e: DragEvent) => {
                // Only when the pointer actually left the viewer, not when it crossed
                // into one of its children (which fires dragleave on the parent too).
                if (!root.contains(e.relatedTarget as Node)) {
                    root.classList.remove("bit-pdv-dropping");
                }
            };
            const onDrop = (e: DragEvent) => {
                if (!isFileDrag(e)) {
                    return;
                }
                e.preventDefault();
                root.classList.remove("bit-pdv-dropping");
                const files = e.dataTransfer?.files;
                const input = root.querySelector("input.bit-pdv-file") as HTMLInputElement | null;
                if (!files || !files.length || !input) {
                    return;
                }
                const pdf = Array.prototype.find.call(files, (f: File) =>
                    f.type === "application/pdf" || /\.pdf$/i.test(f.name)) as File | undefined;
                if (!pdf) {
                    return;
                }
                try {
                    const carrier = new DataTransfer();
                    carrier.items.add(pdf);
                    input.files = carrier.files;
                    input.dispatchEvent(new Event("change", { bubbles: true }));
                } catch { /* a browser that forbids assigning .files cannot accept drops */ }
            };

            root.addEventListener("dragover", onDragOver);
            root.addEventListener("dragleave", onDragLeave);
            root.addEventListener("drop", onDrop);
            (root as any).__bitPdvDrop = { onDragOver, onDragLeave, onDrop };
        }

        public static disposeDropZone(root: HTMLElement) {
            if (!root) {
                return;
            }
            const r = root as any;
            if (r.__bitPdvDrop) {
                root.removeEventListener("dragover", r.__bitPdvDrop.onDragOver);
                root.removeEventListener("dragleave", r.__bitPdvDrop.onDragLeave);
                root.removeEventListener("drop", r.__bitPdvDrop.onDrop);
                r.__bitPdvDrop = null;
            }
            root.classList.remove("bit-pdv-dropping");
        }

        // Moves focus to an element, used after .NET opens a control that was not in
        // the DOM yet (the find box) so the user can type into it straight away.
        // `preventScroll` keeps the hosting page where it is when focus only moves
        // within an element the reader is already looking at (the surface).
        public static focus(element: HTMLElement, preventScroll?: boolean) {
            if (element && element.focus) {
                element.focus({ preventScroll: !!preventScroll });
            }
        }

        private static readonly panelSelector = ".bit-pdv-thumbs,.bit-pdv-outline,.bit-pdv-attachments,.bit-pdv-layers";

        // Remembers whether focus last landed inside a side panel, so a panel that closes
        // can hand its focus to the surface without .NET asking first. Only a move to
        // somewhere else clears it: a focused element taken out of the DOM blurs with no
        // relatedTarget, and that is exactly the case worth remembering.
        public static registerFocusTracker(root: HTMLElement) {
            if (!root) {
                return;
            }
            // The listeners alone: the viewer's trapped dialogs stay. A dialog may open before the viewer's first render
            // gets this far - a pass of a later render awaits nothing of this one - and its record is still needed.
            PdfViewer.removeFocusListeners(root);
            const r = root as any;
            const onFocusIn = (e: FocusEvent) => {
                r.__bitPdvPanelFocus = !!(e.target as Element)?.closest?.(PdfViewer.panelSelector);
            };
            const onFocusOut = (e: FocusEvent) => {
                const next = e.relatedTarget as Node | null;
                if (next && !root.contains(next)) {
                    r.__bitPdvPanelFocus = false;
                }
            };
            root.addEventListener("focusin", onFocusIn);
            root.addEventListener("focusout", onFocusOut);
            r.__bitPdvFocusIn = onFocusIn;
            r.__bitPdvFocusOut = onFocusOut;
        }

        public static disposeFocusTracker(root: HTMLElement) {
            // A disposed viewer is off the page by now, which leaves its root unreachable (null) from here.
            PdfViewer.dropDialogs(root ?? undefined);
            PdfViewer.removeFocusListeners(root);
        }

        private static removeFocusListeners(root: HTMLElement) {
            if (!root) {
                return;
            }
            const r = root as any;
            if (r.__bitPdvFocusIn) {
                root.removeEventListener("focusin", r.__bitPdvFocusIn);
                root.removeEventListener("focusout", r.__bitPdvFocusOut);
                r.__bitPdvFocusIn = null;
                r.__bitPdvFocusOut = null;
            }
            r.__bitPdvPanelFocus = false;
        }

        // Called after a side panel has left the DOM. A reader who was inside it (F4 from a
        // thumbnail, say) has been dropped onto the body - outside the viewer and its
        // shortcuts - so focus moves to the surface. One whose focus was anywhere else
        // keeps it.
        public static restorePanelFocus(root: HTMLElement, container: HTMLElement) {
            const r = root as any;
            if (!root || !r.__bitPdvPanelFocus) {
                return;
            }
            r.__bitPdvPanelFocus = false;
            const active = document.activeElement;
            if (active && active !== document.body && active.isConnected) {
                return;
            }
            container?.focus?.({ preventScroll: true });
        }

        // The text the reader has selected inside the document surface, or "" when the
        // selection is empty or lies outside it (a selection elsewhere on the hosting
        // page is not the document's).
        public static getSelectedText(container: HTMLElement) {
            const selection = window.getSelection();
            if (!container || !selection || selection.rangeCount === 0 || selection.isCollapsed) {
                return "";
            }
            const range = selection.getRangeAt(0);
            return container.contains(range.commonAncestorContainer) ? selection.toString() : "";
        }

        // Drops the reader's selection, but only when it is inside the surface: clearing
        // one made elsewhere on the page would be none of the viewer's business.
        public static clearSelection(container: HTMLElement) {
            const selection = window.getSelection();
            if (!container || !selection || selection.rangeCount === 0) {
                return;
            }
            if (container.contains(selection.getRangeAt(0).commonAncestorContainer)) {
                selection.removeAllRanges();
            }
        }

        // Writes a value straight into an input. Blazor only re-emits a value attribute
        // that CHANGED, so an entry the component ignored (it moved nothing) would
        // otherwise stay in the box; going through the DOM puts it right without
        // re-creating the element, which would take the reader's focus with it.
        public static setValue(element: HTMLInputElement, value: string) {
            if (element && element.value !== value) {
                element.value = value;
            }
        }

        // Focuses a modal dialog and keeps Tab inside it. A modal the keyboard can tab
        // out of is a modal in name only: focus lands behind it, on controls the dialog
        // is covering. The listener lives on the dialog element, which .NET removes from
        // the DOM when the dialog closes, so it needs no separate teardown. `initial`,
        // when given, is the control focus starts on instead of the first one. `unasked` marks a dialog the reader did
        // not open (the password a document asks for as it loads), which the reader may be anywhere on the page by then,
        // away from: it takes the focus only from the viewer itself or from nobody, and when from nobody without moving
        // the page to itself. Focus taken from another control of the page, or the page moved under the reader (or under
        // the pointer mid-click), is a change of context the reader did not ask for and is not theirs to undo.
        public static trapFocus(dialog: HTMLElement, initial?: HTMLElement | null, unasked?: boolean) {
            if (!dialog) {
                return;
            }
            const opener = document.activeElement as HTMLElement | null;
            const root = dialog.closest(".bit-pdv");
            const inViewer = !!opener && !!root && root.contains(opener);
            const nobody = !opener || opener === document.body || opener === document.documentElement;
            const takeFocus = !unasked || inViewer || nobody;

            // Remember where focus was, so releaseFocus can put it back: a modal that
            // closes leaving focus on <body> drops a keyboard reader out of the viewer.
            // Focus left where it is is remembered too, but only handed back when the reader went into the dialog
            // on their own and its closing lost them the focus.
            // The record of focus left where it is stays inactive until the reader goes into the dialog.
            const outside = opener && opener !== dialog && !dialog.contains(opener) ? opener : null;
            // A dialog trapped again while it is still open (a new password request taking the place of the one on
            // screen) keeps its one record and its one Tab handler. A second record would name no opener while the
            // reader is in the dialog, and would hide the first one, whose opener would then never get the focus back.
            // Only a reader who has gone somewhere else meanwhile starts the record over, from where they are now.
            let record = PdfViewer._focusReturn.find(r => r.dialog === dialog);
            const retrapped = !!record;
            if (!record) {
                record = { root, dialog, opener: outside, ifLost: !takeFocus, entered: takeFocus, watching: false };
                PdfViewer._focusReturn.push(record);
            } else if (outside) {
                record.opener = outside;
                record.ifLost = !takeFocus;
                record.entered = takeFocus;
            }

            // A dialog that leaves the focus on another control of the page is not modal to assistive tech until
            // the reader goes into it: aria-modal would hide the rest of the page, the focused control included,
            // from a screen reader. Blazor only re-emits an attribute whose value changed, so a render keeps this.
            if (!record.entered) {
                const entering = record;
                dialog.setAttribute("aria-modal", "false");
                if (!entering.watching) {
                    entering.watching = true;
                    dialog.addEventListener("focusin", () => {
                        dialog.setAttribute("aria-modal", "true");
                        entering.entered = true;
                        entering.watching = false;
                    }, { once: true });
                }
            }

            const focusables = () => Utils.getFocusables(dialog);

            // The requested control, else the first one, else the dialog itself - which
            // carries tabindex="-1" so it can hold focus while the reader has not
            // reached a control yet.
            const start = initial && dialog.contains(initial) && !(initial as any).disabled
                ? initial
                : focusables()[0];
            if (takeFocus) {
                const preventScroll = !!unasked && !inViewer;
                // WebKit still reveals a text field it focuses, preventScroll or not, so the boxes that scroll are put back.
                const kept = preventScroll ? PdfViewer.scrollPositions(dialog) : [];
                (start || dialog).focus({ preventScroll });
                for (const [box, top, left] of kept) {
                    if (box.scrollTop !== top || box.scrollLeft !== left) {
                        box.scrollTo({ top, left, behavior: "instant" as ScrollBehavior });
                    }
                }
            }

            if (retrapped) {
                return;
            }

            const onKeyDown = (e: KeyboardEvent) => {
                if (e.key !== "Tab") {
                    return;
                }
                const items = focusables();
                if (!items.length) {
                    e.preventDefault();
                    return;
                }
                const head = items[0];
                const tail = items[items.length - 1];
                const active = document.activeElement;
                if (e.shiftKey && (active === head || active === dialog)) {
                    e.preventDefault();
                    tail.focus();
                } else if (!e.shiftKey && active === tail) {
                    e.preventDefault();
                    head.focus();
                }
            };
            dialog.addEventListener("keydown", onKeyDown);
        }

        // Where every box around an element that can scroll stands, the page's own scrolling element included.
        private static scrollPositions(element: HTMLElement): [Element, number, number][] {
            const positions: [Element, number, number][] = [];
            for (let box = element.parentElement; box; box = box.parentElement) {
                if (box.scrollHeight > box.clientHeight || box.scrollWidth > box.clientWidth) {
                    positions.push([box, box.scrollTop, box.scrollLeft]);
                }
            }
            const page = document.scrollingElement;
            if (page && positions.every(([box]) => box !== page)) {
                positions.push([page, page.scrollTop, page.scrollLeft]);
            }
            return positions;
        }

        // The other half of trapFocus: called once a dialog of the viewer has left the DOM, it
        // returns focus to the control that opened it.
        public static releaseFocus(root: HTMLElement) {
            const records = PdfViewer._focusReturn;
            PdfViewer.dropDialogs();
            let index = records.length - 1;
            while (index >= 0 && (records[index].root !== root || records[index].dialog.isConnected)) {
                index--;
            }
            if (index < 0) {
                return;
            }
            const { opener, ifLost, entered } = records.splice(index, 1)[0];
            if (!opener || !entered) {
                return;
            }
            const active = document.activeElement;
            const lost = !active || active === document.body || active === document.documentElement;
            // A reader who went on to a control outside the viewer - another viewer's dialog, say - keeps it.
            if ((lost || (!ifLost && root.contains(active))) && opener.isConnected && opener.focus) {
                opener.focus();
            }
        }

        // A viewer disposed or taken off the page while one of its dialogs was open never released that dialog: its
        // record goes without handing the focus anywhere, so it holds none of the viewer's elements.
        private static dropDialogs(root?: Element) {
            const records = PdfViewer._focusReturn;
            for (let i = records.length - 1; i >= 0; i--) {
                if (records[i].root === root || records[i].root?.isConnected === false) {
                    records.splice(i, 1);
                }
            }
        }

        // Follows the roving tabindex of the thumbnail listbox: arrowing changes the
        // active option, and focus has to move with it or the next key is lost.
        public static focusThumb(container: HTMLElement, pageNumber: number) {
            if (!container) {
                return;
            }
            const target = container.querySelector(`[data-thumb='${pageNumber}']`) as HTMLElement | null;
            if (target && target.focus) {
                target.focus({ preventScroll: true });
            }
        }

        // Moves focus onto a bookmark row by its paint order, which is how the tree's
        // arrow keys follow the tab stop .NET just moved.
        public static focusOutlineItem(root: HTMLElement, index: number) {
            if (!root) {
                return;
            }
            const target = root.querySelector(`[data-bit-pdv-outline='${index}']`) as HTMLElement | null;
            if (target && target.focus) {
                target.focus({ preventScroll: false });
            }
        }

        // ----- Thumbnail sidebar (its own lazy-render cycle) -----
        //
        // The sidebar renders thumbnails on demand as they scroll into its own viewport,
        // independent of the main surface. Its element only exists in the DOM while the
        // panel is open, so registration is driven from .NET after that element renders.

        private static scheduleThumbRender(container: HTMLElement, dotnetRef: any) {
            if (!container || !dotnetRef || (container as any).__bitPdvThumbScheduled) {
                return;
            }
            (container as any).__bitPdvThumbScheduled = true;
            (container as any).__bitPdvThumbFrame = requestAnimationFrame(() => {
                (container as any).__bitPdvThumbScheduled = false;
                PdfViewer.renderVisibleThumbs(container, dotnetRef);
            });
        }

        // Works out which thumbnails fall within the sidebar viewport (plus a buffer)
        // and asks .NET to render any that are still placeholders.
        private static renderVisibleThumbs(container: HTMLElement, dotnetRef: any) {
            const thumbs = container.querySelectorAll("[data-thumb]");
            if (!thumbs.length) {
                return;
            }
            const rect = container.getBoundingClientRect();
            const buffer = Math.max(container.clientHeight, 400);
            const lo = rect.top - buffer;
            const hi = rect.bottom + buffer;

            const needed: number[] = [];
            for (let i = 0; i < thumbs.length; i++) {
                const thumb = thumbs[i];
                const r = thumb.getBoundingClientRect();
                if (r.top > hi) {
                    break; // thumbnails are stacked in order; everything after is further down
                }
                // Only thumbnails still showing a placeholder need .NET.
                if (r.bottom < lo || !thumb.querySelector(".bit-pdv-page-placeholder")) {
                    continue;
                }
                const n = parseInt(thumb.getAttribute("data-thumb") || "", 10);
                if (!Number.isNaN(n)) {
                    needed.push(n);
                }
            }
            if (needed.length) {
                Utils.notifyDotNet(dotnetRef, "EnsureThumbsRendered", needed);
            }
        }

        public static registerThumbSpy(container: HTMLElement, dotnetRef: any) {
            if (!container) {
                return;
            }
            PdfViewer.disposeThumbSpy(container);
            (container as any).__bitPdvThumbDotnet = dotnetRef;
            const onScroll = () => PdfViewer.scheduleThumbRender(container, dotnetRef);
            container.addEventListener("scroll", onScroll, { passive: true });
            (container as any).__bitPdvThumbScroll = onScroll;
            PdfViewer.scheduleThumbRender(container, dotnetRef); // initial fill
        }

        public static disposeThumbSpy(container: HTMLElement) {
            if (!container) {
                return;
            }
            const c = container as any;
            if (c.__bitPdvThumbScroll) {
                container.removeEventListener("scroll", c.__bitPdvThumbScroll);
                c.__bitPdvThumbScroll = null;
            }
            // A thumb render queued for the next animation frame would invoke the
            // (about to be disposed) .NET reference; cancel it and clear the flag
            // so a re-registration can schedule its initial fill normally.
            cancelAnimationFrame(c.__bitPdvThumbFrame);
            c.__bitPdvThumbFrame = null;
            c.__bitPdvThumbDotnet = null;
            c.__bitPdvThumbScheduled = false;
        }

        // Keeps the active thumbnail visible in the sidebar as the current page changes.
        // Scrolls the minimum amount (block:"nearest") so it never fights the user, then
        // nudges the lazy renderer to fill anything the scroll brought into view.
        public static scrollThumbIntoView(container: HTMLElement, pageNumber: number) {
            if (!container) {
                return;
            }
            const target = container.querySelector(`[data-thumb='${pageNumber}']`);
            if (target) {
                PdfViewer.scrollWithin(container, target, "nearest");
                if ((container as any).__bitPdvThumbDotnet) {
                    PdfViewer.scheduleThumbRender(container, (container as any).__bitPdvThumbDotnet);
                }
            }
        }

        // Streams the document bytes from .NET (via a DotNetStreamReference) into a Blob
        // and triggers a download, avoiding a multi-megabyte base64 string over SignalR.
        // The blob carries the file's own type: Firefox renames a download to match
        // it, so an attachment typed as a pdf would be saved as "notes.pdf".
        public static async download(fileName: string, streamRef: any, mimeType?: string) {
            const buffer = await streamRef.arrayBuffer();
            const blob = new Blob([buffer], { type: mimeType || "application/pdf" });
            const url = URL.createObjectURL(blob);
            const link = document.createElement("a");
            link.href = url;
            link.download = fileName || "document.pdf";
            document.body.appendChild(link);
            link.click();
            link.remove();
            setTimeout(() => URL.revokeObjectURL(url), 10000);
        }

        // Corrects each text run's horizontal extent to the PDF-computed advance stored
        // in its data-w attribute. Because runs are laid out with a substitute font when
        // the real font isn't embedded, their natural width differs from the PDF's; this
        // scales each run (via the --bit-pdv-sx custom property consumed by its transform)
        // so it occupies exactly its intended advance, restoring correct word spacing.
        public static async correctTextWidths(container: HTMLElement) {
            if (!container) {
                return;
            }
            // Wait for any @font-face fonts to load so measurements are stable.
            try {
                if (document.fonts && document.fonts.ready) {
                    await document.fonts.ready;
                }
            } catch { /* ignore */ }

            // Only spans not corrected yet: this runs after every lazily-rendered page,
            // and re-measuring the (up to tens of thousands of) spans of every already
            // rendered page on each pass would stall the UI thread while scrolling.
            // Evicted pages re-render fresh markup, so their spans re-qualify naturally.
            const spans = Array.prototype.slice.call(container.querySelectorAll("span[data-w]:not([data-bit-pdv-wc])")) as HTMLElement[];
            // Batch all reads before all writes to avoid layout thrashing.
            const naturalWidths = spans.map((s) => s.offsetWidth);
            for (let i = 0; i < spans.length; i++) {
                const target = parseFloat(spans[i].getAttribute("data-w") || "");
                const natural = naturalWidths[i];
                // A zero natural width means the span wasn't laid out (e.g. hidden);
                // leave it unmarked so a later pass can retry the measurement.
                if (natural > 0) {
                    spans[i].setAttribute("data-bit-pdv-wc", "");
                    if (target > 0) {
                        spans[i].style.setProperty("--bit-pdv-sx", (target / natural).toString());
                    }
                }
            }
        }

        public static toggleFullscreen(element: HTMLElement) {
            if (!element) {
                return;
            }
            if (document.fullscreenElement) {
                document.exitFullscreen();
            } else if (element.requestFullscreen) {
                element.requestFullscreen();
            }
        }

        public static exitFullscreen() {
            if (document.fullscreenElement) {
                document.exitFullscreen();
            }
        }

        // Reports fullscreen transitions to .NET. The browser can leave fullscreen on
        // its own (Escape, or the user switching away), and presentation mode has to
        // hear about it or the two states drift apart.
        public static registerFullscreenSpy(root: HTMLElement, dotnetRef: any) {
            if (!root || !dotnetRef) {
                return;
            }
            PdfViewer.disposeFullscreenSpy(root);
            const onChange = () => Utils.notifyDotNet(dotnetRef, "OnFullscreenChanged", document.fullscreenElement === root);
            document.addEventListener("fullscreenchange", onChange);
            (root as any).__bitPdvFsc = onChange;
        }

        public static disposeFullscreenSpy(root: HTMLElement) {
            if (!root) {
                return;
            }
            const r = root as any;
            if (r.__bitPdvFsc) {
                document.removeEventListener("fullscreenchange", r.__bitPdvFsc);
                r.__bitPdvFsc = null;
            }
        }

        // Prints the rendered pages at their true physical size by cloning each page
        // into a hidden iframe (one sheet per page) and invoking the browser dialog.
        public static async print(container: HTMLElement, from?: number, to?: number) {
            if (!container) {
                return;
            }
            // A range prints the sheets it names and nothing else; without one every
            // rendered page goes to the printer, as it always has.
            const lo = typeof from === "number" && from > 0 ? from : 1;
            const hi = typeof to === "number" && to > 0 ? to : Number.MAX_SAFE_INTEGER;
            const pages = Array.prototype.slice.call(
                container.querySelectorAll("[data-page] .bit-pdv-html-page")) as HTMLElement[];
            const selected = pages.filter((el) => {
                const host = el.closest("[data-page]");
                const n = parseInt(host?.getAttribute("data-page") || "", 10);
                return !Number.isNaN(n) && n >= lo && n <= hi;
            });
            if (!selected.length) {
                return;
            }

            const frame = document.createElement("iframe");
            frame.setAttribute("aria-hidden", "true");
            frame.style.cssText = "position:fixed;right:0;bottom:0;width:0;height:0;border:0";
            document.body.appendChild(frame);

            const doc = (frame.contentDocument || frame.contentWindow?.document)!;
            // The sheet size drives the paper the browser picks; without it a landscape
            // page is laid onto portrait paper and cropped. Taken from the first page in
            // the range, which is the size a single-format document has throughout.
            const first = selected[0];
            const pageW = (parseFloat(first.style.width) || 612) * (96 / 72);
            const pageH = (parseFloat(first.style.height) || 792) * (96 / 72);
            doc.open();
            doc.write(
                "<!DOCTYPE html><html><head><meta charset='utf-8'><style>" +
                "@page{size:" + pageW.toFixed(2) + "px " + pageH.toFixed(2) + "px;margin:0}" +
                "html,body{margin:0;padding:0;background:#fff}" +
                ".bit-pdv-sheet{position:relative;overflow:hidden;page-break-after:always;break-after:page}" +
                ".bit-pdv-sheet:last-child{page-break-after:auto;break-after:auto}" +
                "</style></head><body></body></html>");
            doc.close();

            // Html-mode glyphs resolve through the document-wide embedded @font-face
            // rules kept in <style> elements inside the viewer surface; without them the
            // print document falls back to default fonts with wrong metrics.
            container.querySelectorAll("style").forEach((style) => {
                doc.head.appendChild(doc.importNode(style, true));
            });

            const ptToPx = 96 / 72; // PDF points to CSS pixels for physical-size output
            for (const inner of selected) {
                const el = inner;
                const w = parseFloat(el.style.width) || 0;
                const h = parseFloat(el.style.height) || 0;
                const sheet = doc.createElement("div");
                sheet.className = "bit-pdv-sheet";
                sheet.style.width = (w * ptToPx).toFixed(2) + "px";
                sheet.style.height = (h * ptToPx).toFixed(2) + "px";
                sheet.innerHTML = el.outerHTML;
                const clone = sheet.firstElementChild as HTMLElement | null;
                if (clone) {
                    clone.style.transform = "scale(" + ptToPx + ")";
                    clone.style.transformOrigin = "top left";
                    // A cloned <canvas> loses its pixels: substitute a snapshot image so
                    // canvas-mode pages print their painted content. Pages with a cached
                    // display list re-rasterize at print resolution - the screen-resolution
                    // bitmap is sized for on-screen zoom and prints blurry.
                    const srcCanvases = el.querySelectorAll("canvas[data-bit-pdv-canvas]");
                    const dstCanvases = clone.querySelectorAll("canvas[data-bit-pdv-canvas]");
                    for (let i = 0; i < srcCanvases.length; i++) {
                        const src = srcCanvases[i] as HTMLCanvasElement;
                        const dst = dstCanvases[i];
                        if (!dst) {
                            continue;
                        }
                        try {
                            const img = doc.createElement("img");
                            img.src = (await PdfViewer.rasterizeForPrint(src)) || src.toDataURL();
                            img.style.cssText = src.style.cssText;
                            dst.replaceWith(img);
                        } catch { /* tainted or unpainted canvas: leave the clone as-is */ }
                    }
                }
                doc.body.appendChild(sheet);
            }

            // Printing focuses the frame, and removing a focused frame drops focus on the
            // body - outside the viewer, where its shortcuts no longer reach. The reader
            // goes back to wherever they printed from.
            const returnFocus = document.activeElement as HTMLElement | null;
            const cleanup = () => setTimeout(() => {
                const hadFocus = document.activeElement === frame;
                frame.remove();
                if (hadFocus && returnFocus && returnFocus.isConnected && returnFocus.focus) {
                    returnFocus.focus({ preventScroll: true });
                }
            }, 1000);
            if (frame.contentWindow) {
                frame.contentWindow.addEventListener("afterprint", cleanup, { once: true });
            }
            // The copied @font-face fonts load lazily after layout; wait for them
            // (bounded, in case a face is rejected) so the print snapshot uses the
            // embedded faces instead of fallbacks.
            const start = () => {
                try {
                    frame.contentWindow!.focus();
                    frame.contentWindow!.print();
                } catch {
                    frame.remove();
                }
            };
            setTimeout(() => {
                const fonts = doc.fonts;
                if (fonts && fonts.ready) {
                    Promise.race([
                        fonts.ready,
                        new Promise((resolve) => setTimeout(resolve, 3000))
                    ]).then(start, start);
                } else {
                    start();
                }
            }, 100);
        }

        // Re-rasterizes a canvas-mode page at print resolution (300 dpi) from the
        // display list cached by paintCanvasPages, so printouts stay crisp instead of
        // upscaling the screen-resolution bitmap. Returns null when no display list is
        // cached or rasterization fails (the caller falls back to a plain snapshot).
        private static async rasterizeForPrint(src: HTMLCanvasElement): Promise<string | null> {
            const cache = (src as any).__bitPdvOps;
            if (!cache) {
                return null;
            }
            try {
                const off = document.createElement("canvas");
                (off as any).__bitPdvOps = cache; // shares the decoded-image cache
                await PdfViewer.replayOps(off, 1, 300 / 72); // device px per PDF point at 300 dpi
                return off.toDataURL();
            } catch {
                return null;
            }
        }

        // ----- Canvas rendering (display-list replay) -----

        // Replays each page's display list (produced by the C# canvas renderer) onto its
        // <canvas data-bit-pdv-canvas> placeholder. `pages` is [{page, w, h, ops}] with
        // ops a JSON array of drawing ops; the op's first element is its code:
        //   ["g", path, evenOdd]                            save + clip
        //   ["G"]                                           restore
        //   ["f", path, evenOdd, color, alpha, blend]       fill
        //   ["s", path, color, width, cap, join, miter,     stroke
        //         dash, phase, alpha, blend]
        //   ["i", src, a,b,c,d,e,f, alpha, blend, pix]      image (matrix: pixel->device)
        //   ["t", text, size, family, bold, italic,         text (matrix: em->device,
        //         a,b,c,d,e,f, fill, stroke, strokeW,        origin on the baseline)
        //         targetW, alpha, blend, ls, ws]
        //   ["sh", kind, coords, stops, alpha, blend, bbox]  gradient fill of the clip
        // Path data is SVG syntax, consumed directly by Path2D.
        public static async paintCanvasPages(container: HTMLElement, pages: any[], scale: number) {
            if (!container || !pages) {
                return;
            }
            PdfViewer._canvasScales.set(container, scale || 1);
            // Embedded @font-face fonts must be loaded before fillText can use them.
            try {
                if (document.fonts && document.fonts.ready) {
                    await document.fonts.ready;
                }
            } catch { /* ignore */ }

            for (const p of pages) {
                const canvas = container.querySelector('[data-page="' + p.page + '"] canvas[data-bit-pdv-canvas]') as HTMLCanvasElement | null;
                if (!canvas || !p.ops) {
                    continue;
                }
                let ops: any[];
                try {
                    ops = JSON.parse(p.ops);
                } catch {
                    continue;
                }
                // Cache the display list (and decoded images) on the element so zoom
                // changes can re-rasterize without another interop round-trip.
                (canvas as any).__bitPdvOps = { ops, w: p.w, h: p.h, images: new Map() };
                // The zoom as it stands now, not as it stood when the paint was asked for: a zoom that settled while
                // the fonts loaded (the fit-width zoom of a viewer that has just opened) re-zoomed every canvas that
                // was painted by then, and this one was not yet.
                await PdfViewer.replayOps(canvas, PdfViewer._canvasScales.get(container) || scale || 1);
            }
        }

        // Re-rasterizes every painted canvas at the new zoom so text and lines stay
        // crisp instead of being CSS-upscaled (the CSS-scaled bitmap shows instantly,
        // the sharp re-render replaces it when zooming settles).
        // Debounced per container: zoom buttons and pinches arrive in bursts.
        public static rezoomCanvases(container: HTMLElement, scale: number) {
            if (!container) {
                return;
            }
            PdfViewer._canvasScales.set(container, scale || 1);
            clearTimeout(PdfViewer._rezoomTimers.get(container));
            PdfViewer._rezoomTimers.set(container, setTimeout(() => {
                container.querySelectorAll("canvas[data-bit-pdv-canvas]").forEach((canvas) => {
                    if ((canvas as any).__bitPdvOps) {
                        PdfViewer.replayOps(canvas as HTMLCanvasElement, scale || 1);
                    }
                });
            }, 180) as unknown as number);
        }

        private static async replayOps(canvas: HTMLCanvasElement, scale: number, pixelRatio?: number) {
            const { ops, w, h, images } = (canvas as any).__bitPdvOps as { ops: any[][], w: number, h: number, images: Map<string, HTMLImageElement> };
            // Two replays of one canvas overlap when a zoom settles while the first still waits on its fonts or
            // images: only the latest one draws, so the canvas is neither left at the earlier zoom nor drawn over
            // at two scales at once.
            const replay = ((canvas as any).__bitPdvReplay = ((canvas as any).__bitPdvReplay || 0) + 1);

            // @font-face faces load lazily - only when DOM text uses them - and canvas
            // fillText never waits for (or reliably triggers) a load: it draws with the
            // fallback immediately. In canvas mode no DOM references the embedded
            // families, so without an explicit load the FIRST paint renders tofu until
            // something replays. Force-load every face the ops use before drawing.
            try {
                if (document.fonts && document.fonts.load) {
                    const fonts = new Set<string>();
                    for (const o of ops) {
                        if (o[0] === "t") {
                            fonts.add((o[5] ? "italic " : "") + (o[4] ? "bold " : "") + "12px " + o[3]);
                        }
                    }
                    await Promise.all([...fonts].map((f) => document.fonts.load(f).catch(() => { })));
                }
            } catch { /* ignore */ }

            // Preload any images not already decoded (reused across zoom re-renders) so
            // the replay itself is synchronous and in order.
            await Promise.all(ops.filter((o) => o[0] === "i" && !images.has(o[1])).map((o) =>
                new Promise<void>((resolve) => {
                    const img = new Image();
                    img.onload = () => { images.set(o[1], img); resolve(); };
                    img.onerror = () => resolve();
                    img.src = o[1];
                })));

            if ((canvas as any).__bitPdvReplay !== replay) {
                return;
            }

            // Rasterize at devicePixelRatio x zoom so the backing store matches the
            // on-screen pixel density (the element is CSS-scaled by --bit-pdv-scale).
            // Print passes an explicit pixelRatio to rasterize at printer resolution.
            // Cap the backing store to stay inside browser canvas limits on large pages.
            // Sized only now, after the waits above, so the bitmap on screen stays until
            // the one replacing it is drawn.
            const dpr = pixelRatio || Math.min(window.devicePixelRatio || 1, 3);
            let px = dpr * Math.max(scale, 0.1);
            px = Math.min(px, 8192 / w, 8192 / h, Math.sqrt(16777216 / (w * h)));
            canvas.width = Math.max(1, Math.round(w * px));
            canvas.height = Math.max(1, Math.round(h * px));
            const ctx = canvas.getContext("2d");
            if (!ctx) {
                return;
            }

            ctx.setTransform(px, 0, 0, px, 0, 0);
            let depth = 0;

            const setPaintState = (alpha: any, blend: any) => {
                ctx.globalAlpha = typeof alpha === "number" ? alpha : 1;
                ctx.globalCompositeOperation = blend ? blend : "source-over";
            };

            for (const op of ops) {
                try {
                    switch (op[0]) {
                        case "g": {
                            ctx.save();
                            depth++;
                            ctx.clip(new Path2D(op[1]), op[2] ? "evenodd" : "nonzero");
                            break;
                        }
                        case "G": {
                            // Guarded: content hidden by optional-content groups can drop
                            // one side of a save/restore pair.
                            if (depth > 0) {
                                ctx.restore();
                                depth--;
                            }
                            break;
                        }
                        case "f": {
                            setPaintState(op[4], op[5]);
                            ctx.fillStyle = op[3];
                            ctx.fill(new Path2D(op[1]), op[2] ? "evenodd" : "nonzero");
                            break;
                        }
                        case "s": {
                            setPaintState(op[9], op[10]);
                            ctx.strokeStyle = op[2];
                            ctx.lineWidth = op[3];
                            ctx.lineCap = PdfViewer._CAPS[op[4]] || "butt";
                            ctx.lineJoin = PdfViewer._JOINS[op[5]] || "miter";
                            ctx.miterLimit = op[6] || 10;
                            ctx.setLineDash(op[7] || []);
                            ctx.lineDashOffset = op[8] || 0;
                            ctx.stroke(new Path2D(op[1]));
                            ctx.setLineDash([]);
                            break;
                        }
                        case "i": {
                            // ["i", src, a, b, c, d, e, f, alpha, blend, pixelated]
                            const img = images.get(op[1]);
                            if (!img) {
                                break;
                            }
                            setPaintState(op[8], op[9]);
                            ctx.save();
                            ctx.transform(op[2], op[3], op[4], op[5], op[6], op[7]);
                            ctx.imageSmoothingEnabled = !op[10];
                            ctx.drawImage(img, 0, 0);
                            ctx.restore();
                            break;
                        }
                        case "t": {
                            const [, text, size, family, bold, italic, a, b, c, d, e, f,
                                fill, stroke, strokeW, targetW, alpha, blend, ls, ws] = op;
                            setPaintState(alpha, blend);
                            ctx.save();
                            ctx.font = (italic ? "italic " : "") + (bold ? "bold " : "") + size + "px " + family;
                            ctx.textBaseline = "alphabetic";
                            if ("letterSpacing" in ctx) {
                                (ctx as any).letterSpacing = (ls || 0) + "px";
                                (ctx as any).wordSpacing = (ws || 0) + "px";
                            }
                            ctx.transform(a, b, c, d, e, f);
                            // Width-correct the run to its PDF-computed advance (the same
                            // scaleX(--bit-pdv-sx) mechanism as the HTML text layer, inline).
                            if (targetW > 0.01) {
                                const natural = ctx.measureText(text).width;
                                if (natural > 0) {
                                    ctx.scale(targetW / natural, 1);
                                }
                            }
                            if (fill) {
                                ctx.fillStyle = fill;
                                ctx.fillText(text, 0, 0);
                            }
                            if (stroke) {
                                ctx.strokeStyle = stroke;
                                ctx.lineWidth = strokeW || 1;
                                ctx.strokeText(text, 0, 0);
                            }
                            ctx.restore();
                            break;
                        }
                        case "sh": {
                            const [, kind, coords, stops, alpha, blend, bbox] = op;
                            setPaintState(alpha, blend);
                            ctx.save();
                            if (bbox) {
                                ctx.clip(new Path2D(bbox));
                            }
                            if (kind === 0) {
                                ctx.fillStyle = stops; // sampled solid fallback
                            } else {
                                const g = kind === 2
                                    ? ctx.createLinearGradient(coords[0], coords[1], coords[2], coords[3])
                                    : ctx.createRadialGradient(coords[0], coords[1], coords[2], coords[0], coords[1], coords[3]);
                                for (const s of stops) {
                                    g.addColorStop(s[0], s[1]);
                                }
                                ctx.fillStyle = g;
                            }
                            ctx.fillRect(0, 0, w, h);
                            ctx.restore();
                            break;
                        }
                    }
                } catch {
                    // One malformed op must not abort the page; skip it.
                }
            }

            while (depth > 0) {
                ctx.restore();
                depth--;
            }
            setPaintState(1, "");
        }

        // ----- Text search (CSS Custom Highlight API) -----

        private static searchSupported() {
            return typeof (globalThis as any).Highlight !== "undefined" && typeof CSS !== "undefined" && !!(CSS as any).highlights;
        }

        private static locate(nodes: { node: Node; start: number }[], pos: number) {
            for (const entry of nodes) {
                if (pos >= entry.start && pos <= entry.start + (entry.node.nodeValue || "").length) {
                    return { node: entry.node, offset: pos - entry.start };
                }
            }
            return null;
        }

        private static buildRange(nodes: { node: Node; start: number }[], start: number, end: number) {
            const a = PdfViewer.locate(nodes, start);
            const b = PdfViewer.locate(nodes, end);
            if (!a || !b) {
                return null;
            }
            const range = document.createRange();
            try {
                range.setStart(a.node, a.offset);
                range.setEnd(b.node, b.offset);
            } catch {
                return null;
            }
            return range;
        }

        // Folds a string's combining marks away, returning the folded text alongside a
        // map from each folded index back to the index it came from in the original.
        // The map is what lets a match found in folded text be highlighted over the
        // real DOM text. .NET folds identically (NFD, then drop the non-spacing marks),
        // so the counter and this highlighter agree on what matched.
        private static fold(text: string): { text: string, map: number[] } {
            let folded = "";
            const map: number[] = [];
            for (let i = 0; i < text.length; i++) {
                const parts = text[i].normalize("NFD");
                for (const ch of parts) {
                    // \p{Mn} is the non-spacing-mark class - the accents themselves.
                    if (/\p{Mn}/u.test(ch)) {
                        continue;
                    }
                    folded += ch;
                    map.push(i);
                }
            }
            map.push(text.length); // one past the end, so an end offset always maps
            return { text: folded, map };
        }

        // The one form both sides of the search compare over: folded (unless diacritics
        // are being matched), then every run of whitespace collapsed to a single space,
        // with a map from each canonical index back to the index it came from in the
        // DOM text. .NET canonicalizes its extracted page text identically - which is
        // what stops its '\n'-per-line, space-per-gap heuristics from disagreeing with
        // the selection layer's positional ones about how many matches a page holds.
        private static canonical(text: string, matchDiacritics: boolean): { text: string, map: number[] } {
            const base = matchDiacritics ? null : PdfViewer.fold(text);
            const src = base ? base.text : text;
            const at = (i: number) => base ? base.map[i] : i;

            let out = "";
            const map: number[] = [];
            let pendingSpace = false;
            let pendingAt = 0;
            for (let i = 0; i < src.length; i++) {
                if (/\s/.test(src[i])) {
                    if (!pendingSpace) {
                        pendingSpace = true;
                        pendingAt = at(i);
                    }
                    continue;
                }
                if (pendingSpace) {
                    out += " ";
                    map.push(pendingAt);
                    pendingSpace = false;
                }
                out += src[i];
                map.push(at(i));
            }
            if (pendingSpace) {
                out += " ";
                map.push(pendingAt);
            }
            map.push(at(src.length)); // one past the end, so an end offset always maps
            return { text: out, map };
        }

        // Whether the character at `index` of `text` can be part of a word, used to
        // reject a substring hit that sits inside a longer word in whole-word mode.
        private static isWordChar(text: string, index: number) {
            if (index < 0 || index >= text.length) {
                return false;
            }
            // Unicode-aware: letters, digits, marks and the underscore count as word
            // characters, so accented and non-Latin scripts behave like ASCII does.
            return /[\p{L}\p{N}\p{M}_]/u.test(text[index]);
        }

        // Paints every occurrence of `query` on the pages currently in the DOM and
        // marks the one at (currentPage, currentOrdinal) - the match .NET counted its
        // way to - optionally scrolling it into view. Counting happens in .NET over
        // the whole document; this only decorates what is rendered, so an unrendered
        // page costs nothing here.
        // `matchCase` compares case-sensitively; `wholeWord` rejects hits whose
        // neighbouring characters are word characters.
        public static highlight(container: HTMLElement, query: string, matchCase: boolean, wholeWord: boolean,
            matchDiacritics: boolean, highlightAll: boolean,
            currentPage: number, currentOrdinal: number, scrollToCurrent: boolean) {
            PdfViewer.clearSearch(container);
            if (!container || !query || !PdfViewer.searchSupported()) {
                return;
            }

            let needle = PdfViewer.canonical(query, matchDiacritics).text;
            needle = matchCase ? needle : needle.toLowerCase();
            if (!needle) {
                return;
            }
            const ranges: Range[] = [];
            let current: Range | null = null;

            container.querySelectorAll("[data-page]").forEach((page) => {
                const pageNumber = parseInt(page.getAttribute("data-page") || "", 10);
                // Search only the coalesced selection layer ([data-bit-pdv-sel]) - it
                // holds the real Unicode in reading order. The painted layer beneath is
                // presentational (real glyphs or Private-Use codepoints) and would
                // otherwise double-count.
                const walker = document.createTreeWalker(page, NodeFilter.SHOW_TEXT, {
                    acceptNode(n) {
                        return n.parentElement && n.parentElement.hasAttribute("data-bit-pdv-sel")
                            ? NodeFilter.FILTER_ACCEPT
                            : NodeFilter.FILTER_REJECT;
                    },
                });
                const nodes: { node: Node; start: number }[] = [];
                let text = "";
                let node: Node | null;
                while ((node = walker.nextNode())) {
                    // Each selection run is its own visual line, separated in the DOM by
                    // a <br> the walker never sees. .NET's extracted text marks the same
                    // break with '\n', so put one here too - the canonical form collapses
                    // both to the single space that keeps the two counts in step.
                    if (text.length) {
                        text += "\n";
                    }
                    nodes.push({ node, start: text.length });
                    text += node.nodeValue;
                }
                // Matching runs over the canonical text, and the map takes each hit's
                // offsets back to the real text the ranges address.
                const canonical = PdfViewer.canonical(text, matchDiacritics);
                const haystack = matchCase ? canonical.text : canonical.text.toLowerCase();
                const toSource = (pos: number) => canonical.map[Math.min(pos, canonical.map.length - 1)];
                let idx = haystack.indexOf(needle);
                let ordinal = 0;
                while (idx !== -1) {
                    const end = idx + needle.length;
                    const bounded = !wholeWord
                        || (!PdfViewer.isWordChar(haystack, idx - 1) && !PdfViewer.isWordChar(haystack, end));
                    if (bounded) {
                        const range = PdfViewer.buildRange(nodes, toSource(idx), toSource(end));
                        if (range) {
                            ranges.push(range);
                            if (pageNumber === currentPage && ordinal === currentOrdinal) {
                                current = range;
                            }
                        }
                        ordinal++;
                    }
                    // Advance by one when a whole-word hit was rejected, so an
                    // overlapping later occurrence is still found.
                    idx = haystack.indexOf(needle, bounded ? end : idx + 1);
                }
            });

            (container as any).__bitPdvRanges = ranges;
            // With "highlight all" off only the match being walked to is painted, so the
            // page reads as it does without a search running.
            if (ranges.length && highlightAll) {
                (CSS as any).highlights.set("bit-pdv-search", new (globalThis as any).Highlight(...ranges));
            }
            if (current) {
                (CSS as any).highlights.set("bit-pdv-search-current", new (globalThis as any).Highlight(current));
                if (scrollToCurrent) {
                    const el = (current as Range).startContainer.parentElement;
                    if (el) {
                        PdfViewer.scrollWithin(container, el, "center", "smooth");
                    }
                }
            }
        }

        public static clearSearch(container: HTMLElement) {
            if (PdfViewer.searchSupported()) {
                (CSS as any).highlights.delete("bit-pdv-search");
                (CSS as any).highlights.delete("bit-pdv-search-current");
            }
            if (container) {
                (container as any).__bitPdvRanges = null;
            }
        }
    }
}

// bit-lazy: teardown PdfViewer.disposeDropZone PdfViewer.disposeFocusTracker PdfViewer.disposeFullscreenSpy PdfViewer.disposeKeyboard PdfViewer.disposeScrollSpy PdfViewer.disposeThumbSpy
