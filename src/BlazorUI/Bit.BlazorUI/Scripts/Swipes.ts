namespace BitBlazorUI {
    export class Swipes {
        private static _swipes: BitSwipe[] = [];

        public static setup(
            id: string,
            trigger: number,
            position: BitSwipePosition,
            isRtl: boolean | null,
            orientationLock: BitSwipeOrientation,
            dotnetObj: DotNetObject,
            isResponsive: boolean,
            scrollContainerId: string,
            reports: number = BitSwipeReports.None) {

            if (isResponsive) {
                const windowWidth = window.innerWidth;
                if (windowWidth >= Utils.MAX_MOBILE_WIDTH) return;
            }

            const element = document.getElementById(id);
            if (!element) return;

            let touchOnScrollContainer = false;
            const scrollContainer = scrollContainerId ? document.getElementById(scrollContainerId) : null;

            let diffX = 0;
            let diffY = 0;
            let startX = -1;
            let startY = -1;
            let originalTransform: string;
            // The transform the drag itself last left on the element, told apart from one written over it since.
            let dragTransform: string;
            let orientation = BitSwipeOrientation.None;
            // Set once the swipe is disposed: a gesture that dismissed the surface is still awaiting OnClose by then,
            // and the reference it would report its end through goes along with the swipe.
            let disposed = false;
            // Which way Start and End face. A direction the component was given is taken as it is; one it was
            // not given (or left to its content to decide) is the one the element is laid out in - inherited from the page or from whatever box
            // it sits in - read when the gesture starts, so a page whose direction changes is followed.
            let rtl = isRtl ?? false;
            // How far the surface has to be dragged is a fraction of how big it is, so the box is measured
            // when the gesture starts rather than when it is registered: a surface that is resized while it
            // is registered - a panel given a new size, a callout whose content grew - would otherwise be
            // weighed against a box it no longer has.
            let bcr = element.getBoundingClientRect();
            // Whether the gesture under way is a mouse's or a pen's rather than a finger's.
            let isPointerGesture = false;
            // The events the gesture under way is followed through: 'touch' for the touch events, or the pointerType
            // of the pointer events. A gesture is only ever followed through one of the two, since a pen raises both
            // on most touch screens and the two read different coordinates (see getX).
            let gestureSource: string | null = null;
            // The identifier of the touch a gesture followed through the touch events is read off (the first one
            // down, which getX and getY read), so a touchcancel that takes away another finger is told apart from one
            // that takes away the gesture's own.
            let touchId: number | null = null;
            // The snap points of a bottom sheet (BitPanel's SnapPoints), read off the element when a gesture starts so a
            // sheet given new ones is followed: each as the value it was given (a fraction of the viewport's height, or
            // pixels) and the height in pixels it stands for. Null on every other surface, which this leaves as it was.
            let snaps: { raw: number, px: number }[] | null = null;
            // The height of the sheet when the gesture started: the snap point it was at.
            let startHeight = 0;
            // Whether the gesture started on the sheet's grabber (data-bit-swipe-handle), which drags the sheet whatever
            // its content is scrolled to, and whose click a drag ends in is not a press of it.
            let fromHandle = false;
            let moved = false;
            // Whether the finger of the gesture under way scrolls the content of the surface (see scrollsItsContent). The
            // browser goes on scrolling for the rest of that gesture, so the surface stays where it is until the next one:
            // a sheet scrolled back to its top is not thrown away by the same drag.
            let scrolling = false;
            // The frame a reported move waits for (see reportMove): the moves of a frame go to .NET as one call, with
            // the last offsets, rather than one call each.
            let moveFrame = 0;

            // The physical edge the surface is pinned to: the logical pair is read against the direction it is
            // laid out in, the physical pair stays where it is named in both.
            const onLeftEdge = () => position === 'left' || (!rtl && position === 'start') || (rtl && position === 'end');
            const onRightEdge = () => position === 'right' || (!rtl && position === 'end') || (rtl && position === 'start');

            // A finger is followed on the screen, where the viewport a mobile browser's own bars move under it does
            // not drag the gesture along. A mouse or a pen is followed in the viewport, which nothing moves under
            // one - and whose coordinates are always there to read, where WebKit gives the mouse events it
            // synthesizes no screen position (0, 0) at all.
            const isTouch = (e: TouchEvent | PointerEvent): e is TouchEvent => 'touches' in e;
            const getX = (e: TouchEvent | PointerEvent) => isTouch(e) ? e.touches[0].screenX : e.clientX;
            const getY = (e: TouchEvent | PointerEvent) => isTouch(e) ? e.touches[0].screenY : e.clientY;

            const readSnaps = () => {
                if (position !== 'bottom') return null;

                const value = element.getAttribute('data-bit-snaps');
                if (!value) return null;

                const points = value.split(' ').map(Number).filter(v => v > 0 && isFinite(v));
                if (points.length === 0) return null;

                return points.map(raw => ({ raw, px: raw <= 1 ? raw * window.innerHeight : raw }));
            };

            // The CSS height a snap point stands for, written exactly as the component writes it (BitPanel.ToSnapHeight).
            const toSnapHeight = (raw: number) => raw <= 1 ? `${raw * 100}dvh` : `${raw}px`;

            const onStart = async (e: TouchEvent | PointerEvent): Promise<void> => {
                if (belongsElsewhere(e.target)) return;

                rtl = isRtl ?? Utils.isRtl(element);
                isPointerGesture = isTouch(e) === false;
                gestureSource = isTouch(e) ? 'touch' : e.pointerType;
                touchId = isTouch(e) ? e.touches[0].identifier : null;

                startX = getX(e);
                startY = getY(e);

                bcr = element.getBoundingClientRect();

                snaps = readSnaps();
                startHeight = bcr.height;
                fromHandle = e.target instanceof Element && e.target.closest('[data-bit-swipe-handle]') !== null;
                moved = false;
                scrolling = false;

                element.style.transitionDuration = '0s';
                originalTransform = element.style.transform;
                dragTransform = originalTransform;

                if (reports & BitSwipeReports.Start) await dotnetObj.invokeMethodAsync('OnStart', startX, startY);
            };

            // A move is told to .NET only where the component asked for it (BitSwipeReports.Move), and once a frame at
            // most, with the offsets of the last move of the frame: the moves come faster than a frame, and a call each
            // is a round trip each on the server. It is not awaited - the drag follows the pointer here whatever .NET
            // does with it - and a move still waiting when the gesture ends is dropped (dropMove), since OnEnd carries
            // the final offsets.
            const reportMove = () => {
                if ((reports & BitSwipeReports.Move) === 0 || moveFrame !== 0) return;

                moveFrame = requestAnimationFrame(() => {
                    moveFrame = 0;
                    if (disposed) return;

                    Utils.notifyDotNet(dotnetObj, 'OnMove', diffX, diffY);
                });
            };

            const dropMove = () => {
                if (moveFrame === 0) return;

                cancelAnimationFrame(moveFrame);
                moveFrame = 0;
            };

            const onMove = async (e: TouchEvent | PointerEvent): Promise<void> => {
                if (startX === -1 || startY === -1) return;

                // A mouse or a pen that moves with nothing pressed was let go where the surface did not hear of it - over
                // another window, or in a gesture the browser kept to itself - so there is no drag left to follow.
                if (isTouch(e) === false && e.buttons === 0) return abort();

                // A mouse dragged across text is selecting it, which is what a mouse drag inside a surface
                // nearly always means: the drag is given back to the selection before it can throw the
                // surface away with the text the user was about to copy.
                if (isPointerGesture && isSelectingText()) return abort();

                diffX = getX(e) - startX;
                diffY = getY(e) - startY;

                const absX = Math.abs(diffX);
                const absY = Math.abs(diffY);
                const thresX = absX > 5;
                const thresY = absY > 5;
                if (thresX || thresY) moved = true;


                if (orientation === BitSwipeOrientation.None) {
                    if (thresX && !thresY) {
                        orientation = BitSwipeOrientation.Horizontal;
                    } else if (!thresX && thresY) {
                        orientation = BitSwipeOrientation.Vertical;
                    }
                }

                if (orientationLock === BitSwipeOrientation.Horizontal) {
                    if (orientation === BitSwipeOrientation.Horizontal) {
                        cancel();
                        diffY = 0;
                    } else {
                        diffX = 0;
                    }
                } else if (orientationLock === BitSwipeOrientation.Vertical) {
                    if (orientation === BitSwipeOrientation.Vertical) {
                        scrolling = scrolling || scrollsItsContent();
                        if (scrolling === false) cancel();
                        diffX = 0;
                    } else {
                        diffY = 0;
                    }
                } else if ((thresX || thresY)) {
                    cancel();
                }

                if (onLeftEdge()) {
                    if (diffX < 0) {
                        element.style.transform = `translateX(${diffX}px)`;
                    } else {
                        element.style.transform = originalTransform;
                    }
                }

                if (onRightEdge()) {
                    if (diffX > 0) {
                        element.style.transform = `translateX(${diffX}px)`;
                    } else {
                        element.style.transform = originalTransform;
                    }
                }

                if (position === 'top') {
                    if (diffY < 0 && !canScrollAway()) {
                        element.style.transform = `translateY(${diffY}px)`;
                    } else {
                        element.style.transform = originalTransform;
                    }
                }

                if (position === 'bottom' && snaps) {
                    // A bottom sheet with snap points follows the finger up and down between the smallest and the largest,
                    // and slides off the screen below the smallest, the way a sheet without them is dismissed. A content
                    // scrolled down is scrolled back first, unless the sheet is held by its grabber.
                    if (diffY > 0 && !fromHandle && canScrollAway()) {
                        element.style.height = '';
                        element.style.transform = originalTransform;
                    } else {
                        const min = snaps[0].px;
                        const max = snaps[snaps.length - 1].px;
                        const height = startHeight - diffY;

                        if (height >= min) {
                            element.style.height = `${Math.min(height, max)}px`;
                            element.style.transform = originalTransform;
                        } else {
                            element.style.height = `${min}px`;
                            element.style.transform = `translateY(${min - height}px)`;
                        }
                    }
                } else if (position === 'bottom') {
                    if (diffY > 0 && !canScrollAway()) {
                        element.style.transform = `translateY(${diffY}px)`;
                    } else {
                        element.style.transform = originalTransform;
                    }
                }

                dragTransform = element.style.transform;

                reportMove();

                // A surface that scrolls its own content is dragged away only from the end of that content:
                // pulling a bottom sheet down while it is scrolled means scrolling it back up, and it is the
                // gesture the finger is already making. The surfaces whose content scrolls in an element of
                // their own never scroll themselves, so this leaves them where they were.
                function canScrollAway() {
                    if (scrolling) return true;

                    const scrollable = element!.scrollHeight - element!.clientHeight;
                    if (scrollable <= 1) return false;

                    return position === 'bottom'
                        ? element!.scrollTop > 1
                        : element!.scrollTop < scrollable - 1;
                }

                // Whether the move is the finger scrolling the content of a surface that scrolls it itself, along the axis
                // the surface is dragged on: preventing it, as a drag of the surface is, would leave that content out of
                // the finger's reach. A sheet with snap points follows the finger both ways instead, and a mouse or a pen
                // heard through the pointer events scrolls nothing by a drag.
                function scrollsItsContent() {
                    if (isPointerGesture || snaps) return false;

                    const scrollable = element!.scrollHeight - element!.clientHeight;
                    if (scrollable <= 1) return false;

                    const hasRoom = diffY > 0 ? element!.scrollTop > 1 : element!.scrollTop < scrollable - 1;
                    if (hasRoom === false) return false;

                    const overflow = getComputedStyle(element!).overflowY;
                    return overflow === 'auto' || overflow === 'scroll';
                }

                function cancel() {
                    if (!e.cancelable) return;

                    if (touchOnScrollContainer) {
                        const [isScrollAtLeft, isScrollAtRight] = calcScrolls();

                        if (diffX < 0 && (rtl ? isScrollAtRight : isScrollAtLeft)) return;
                        if (diffX > 0 && (rtl ? isScrollAtLeft : isScrollAtRight)) return;
                    }

                    // Only a finger's move has a default the swipe takes over - the scroll it would make. A mouse's is
                    // the selection its drag extends, which the swipe gives the drag back to (see isSelectingText)
                    // rather than prevents: WebKit stops extending a selection under a move that is prevented, and
                    // the swipe would then throw the surface away with the text being selected.
                    if (isTouch(e)) e.preventDefault();
                    e.stopPropagation();
                }
            };

            const onEnd = async (e: TouchEvent | PointerEvent): Promise<void> => {
                touchOnScrollContainer = false;

                if (startX === -1 || startY === -1) return;

                startX = startY = -1;
                gestureSource = null;
                element.style.transitionDuration = '';

                // A drag that started on the grabber ends in a click on it, which is not a press of the button: the press
                // moves the sheet to the next snap point, and the drag has already put it where it was let go.
                if (fromHandle && moved) swallowNextClick();

                try {
                    if (position === 'bottom' && snaps && diffY !== 0) {
                        const scrollableNow = element.scrollHeight - element.clientHeight;
                        const scrolledNow = !fromHandle && scrollableNow > 1 && element.scrollTop > 1;

                        if (!scrolledNow) {
                            const points = snaps;
                            const min = points[0].px;
                            const height = startHeight - diffY;

                            if (height < min && (min - height) / min > trigger) {
                                // The height the sheet was dragged down to is kept while it slides away, and given back to
                                // its snap point once it is gone, so the next time it opens it is the height it was at.
                                const restore = () => { element.style.height = ''; };
                                element.addEventListener('transitionend', restore, { once: true });
                                window.setTimeout(restore, 1000);

                                return await dotnetObj.invokeMethodAsync('OnClose');
                            }

                            let target = 0;
                            let nearest = Infinity;
                            points.forEach((point, i) => {
                                const distance = Math.abs(point.px - height);
                                if (distance < nearest) {
                                    nearest = distance;
                                    target = i;
                                }
                            });

                            // The sheet moves to the snap point it was let go nearest to, and settles at the one the
                            // component answers with: the app may hold it where it was (a SnapPoint bound one way).
                            element.style.height = `${points[target].px}px`;
                            if (element.style.transform === dragTransform) element.style.transform = originalTransform;

                            if (!disposed) {
                                const at: number = await dotnetObj.invokeMethodAsync('OnSnap', target);
                                const settled = points[Math.min(Math.max(at ?? target, 0), points.length - 1)];

                                element.style.setProperty('--bit-pnl-snp', toSnapHeight(settled.raw));
                                element.style.height = '';
                            }

                            return;
                        }
                    }

                    if (onLeftEdge() && diffX < 0) {
                        if ((Math.abs(diffX) / bcr.width) > trigger) {
                            return await dotnetObj.invokeMethodAsync('OnClose');
                        }
                    }

                    if (onRightEdge() && diffX > 0) {
                        if ((diffX / bcr.width) > trigger) {
                            return await dotnetObj.invokeMethodAsync('OnClose');
                        }
                    }

                    // The two vertical edges weigh the drag against the same content scrolling the drag
                    // itself was checked against, so a gesture that only scrolled the surface never ends by
                    // throwing it away.
                    const scrollable = element.scrollHeight - element.clientHeight;
                    const scrolled = scrolling || (scrollable > 1 && (position === 'bottom'
                        ? element.scrollTop > 1
                        : element.scrollTop < scrollable - 1));

                    if (position === 'top' && diffY < 0 && !scrolled) {
                        if ((Math.abs(diffY) / bcr.height) > trigger) {
                            return await dotnetObj.invokeMethodAsync('OnClose');
                        }
                    }

                    if (position === 'bottom' && diffY > 0 && !scrolled) {
                        if ((diffY / bcr.height) > trigger) {
                            return await dotnetObj.invokeMethodAsync('OnClose');
                        }
                    }
                } finally {
                    // The transform the drag wrote onto the element is taken off again however the gesture
                    // ended, the dismissal included: an inline transform left behind outlives the gesture and
                    // overrides whatever the stylesheet has to say about where the surface sits, so the next
                    // time it is shown it would come back offset by however far the last drag got. Only the drag's
                    // own is taken off, though: a dismissal that has written a transform of its own over it (a
                    // responsive callout sliding off the screen) keeps it, since putting back the one the drag
                    // started from would leave the closed surface invisible but in place, over the page it covers.
                    if (element.style.transform === dragTransform) {
                        element.style.transform = originalTransform;
                    }

                    dropMove();
                    if (!disposed && (reports & BitSwipeReports.End)) await dotnetObj.invokeMethodAsync('OnEnd', diffX, diffY);
                    diffX = diffY = 0;
                    orientation = BitSwipeOrientation.None;
                }
            };

            // Gives up a drag that has started without ending it: the surface goes back to where it was and
            // the consumer hears the gesture end where it began.
            const abort = () => {
                startX = startY = -1;
                gestureSource = null;
                diffX = diffY = 0;
                orientation = BitSwipeOrientation.None;
                element.style.transitionDuration = '';
                element.style.transform = originalTransform;
                if (snaps) element.style.height = '';
                stopFollowingWindow();

                dropMove();
                if (reports & BitSwipeReports.End) dotnetObj.invokeMethodAsync('OnEnd', 0, 0);
            };

            const swallowNextClick = () => {
                const swallow = (e: Event) => {
                    e.preventDefault();
                    e.stopPropagation();
                };
                element.addEventListener('click', swallow, { capture: true, once: true });
                window.setTimeout(() => element.removeEventListener('click', swallow, true), 400);
            };

            // A drag that starts on something that takes the pointer for itself is that thing's to handle:
            // a field the caret is moved or the text selected in, a slider, an editable region, a region
            // marked data-no-swipe (a canvas, a table that scrolls sideways) - and a surface nested inside
            // this one, which handles its own swipe and must not drag the one it was opened from along.
            const belongsElsewhere = (target: EventTarget | null) => {
                if (!(target instanceof Element)) return false;

                if (target.closest('input, textarea, select, [contenteditable]:not([contenteditable="false"]), [data-no-swipe]')) return true;

                return Swipes._swipes.some(s => s.element !== element && element.contains(s.element) && s.element.contains(target));
            };

            // Whether a press landed on the scrollbar of what it hit rather than on its content. The browser scrolls by it,
            // and what it tells the page of the moves and the release that follow is up to the engine (Chromium reports the
            // release right after the press), so none of it is a drag of the surface. The box is measured
            // rather than offsetX read, which counts from the other side of a scrollbar on the left. An inline element has no
            // client box, and no scrollbar.
            const isOnScrollbar = (e: PointerEvent) => {
                const target = e.target;
                if (!(target instanceof HTMLElement) || target.clientWidth === 0) return false;

                const style = getComputedStyle(target);
                const size = (value: string) => parseFloat(value) || 0;
                const vertical = target.offsetWidth - target.clientWidth - size(style.borderLeftWidth) - size(style.borderRightWidth);
                const horizontal = target.offsetHeight - target.clientHeight - size(style.borderTopWidth) - size(style.borderBottomWidth);

                const box = target.getBoundingClientRect();
                const x = e.clientX - box.left - target.clientLeft;
                const y = e.clientY - box.top - target.clientTop;

                return (vertical >= 1 && (x < 0 || x >= target.clientWidth)) || (horizontal >= 1 && (y < 0 || y >= target.clientHeight));
            };

            const isSelectingText = () => {
                const selection = window.getSelection();
                if (!selection || selection.isCollapsed || !selection.anchorNode) return false;

                return element.contains(selection.anchorNode) && selection.toString().length > 0;
            };

            // A finger is heard through the touch events and a mouse or a pen through the pointer events, both of them
            // on every device: a touch screen laptop, a tablet with a mouse, a phone with a stylus each have the two,
            // and listening for only the one the device was guessed to have left the other dead there. A finger
            // raises pointer events as well, which are left to the touch events it also raises.
            const onScrollContainerTouchStart = (e: TouchEvent) => {
                touchOnScrollContainer = true;

                // This runs before the surface's own touchstart, so the direction is read here as well.
                rtl = isRtl ?? Utils.isRtl(element);

                // The two flags are the start and the end of the scroll (scrollLeft is 0 at the start in
                // both directions), while the gesture that dismisses the surface runs toward the physical
                // edge it is pinned to. A drag toward the right asks the content to scroll to its left,
                // which is the start left to right and the end right to left, so it is the surface's to
                // take once the content has no further to go that way; a drag toward the left mirrors it.
                const [isScrollAtLeft, isScrollAtRight] = calcScrolls();

                if (onRightEdge() && (rtl ? isScrollAtRight : isScrollAtLeft)) return;
                if (onLeftEdge() && (rtl ? isScrollAtLeft : isScrollAtRight)) return;

                e.stopPropagation();
            };
            // A pen raises both on most touch screens - its pointer events first, then the touch events of the same
            // contact - so its touches take over the gesture its pointerdown has just started, read again in the
            // coordinates the touch events are followed in, and its pointer events are left alone from there on: its
            // pointer events stop the moment the browser pans under it, where its touch events go on. A pen that raises
            // no touch events (Windows) is followed through its pointer events from start to end.
            const onTouchStart = (e: TouchEvent) => {
                if (gestureSource === 'pen' && startX !== -1 && startY !== -1) {
                    gestureSource = 'touch';
                    touchId = e.touches[0].identifier;
                    isPointerGesture = false;
                    startX = getX(e);
                    startY = getY(e);
                    return;
                }

                void onStart(e);
            };
            const ownsTouches = () => gestureSource === null || gestureSource === 'touch';
            const onTouchMove = (e: TouchEvent) => { if (ownsTouches()) void onMove(e); };
            const onTouchEnd = (e: TouchEvent) => { if (ownsTouches()) void onEnd(e); };
            const ownsPointer = (e: PointerEvent) => e.pointerType !== 'touch' && e.pointerType === gestureSource;
            // A mouse or a pen dragging a bottom sheet with snap points is followed on the window rather than on the
            // sheet: the sheet only grows under the pointer once the move has been seen, so a pointer moving up passes
            // over its top edge first, and the leave of the sheet would end the drag right there. (A finger needs none
            // of it: its touch events keep coming to the element it went down on.)
            let followingWindow = false;
            const onWindowPointerMove = (e: PointerEvent) => { if (ownsPointer(e)) void onMove(e); };
            const onWindowPointerEnd = (e: PointerEvent) => {
                if (!ownsPointer(e)) return;

                stopFollowingWindow();
                void onEnd(e);
            };
            const stopFollowingWindow = () => {
                if (!followingWindow) return;

                followingWindow = false;
                window.removeEventListener('pointermove', onWindowPointerMove);
                window.removeEventListener('pointerup', onWindowPointerEnd);
            };
            const onPointerStart = (e: PointerEvent) => {
                if (e.pointerType === 'touch' || (gestureSource === 'touch' && startX !== -1)) return;
                if (isOnScrollbar(e)) return;

                void onStart(e);

                if (snaps && startX !== -1 && !followingWindow) {
                    followingWindow = true;
                    window.addEventListener('pointermove', onWindowPointerMove);
                    window.addEventListener('pointerup', onWindowPointerEnd);
                }
            };
            const onPointerMove = (e: PointerEvent) => { if (!followingWindow && ownsPointer(e)) void onMove(e); };
            const onPointerEnd = (e: PointerEvent) => { if (!followingWindow && ownsPointer(e)) void onEnd(e); };
            // A gesture the browser takes away - a system gesture, an alert, the contact of a pen it starts panning
            // under - ends in a cancel rather than an end, and is given up rather than weighed: nothing the gesture
            // did by then was a decision to dismiss the surface. Left unfinished, it would keep the drag's transform
            // on the element, which the next gesture would then record as where the surface sits, and it would keep
            // the pointer events of a mouse turned away as if a finger were still down. The pointerleave that follows
            // a pointercancel then finds no gesture left to end. A touchcancel names the contacts it takes away, and one
            // that leaves the gesture's own touch down (another finger on the surface) leaves the gesture going.
            const onTouchCancel = (e: TouchEvent) => {
                const following = ownsTouches() && startX !== -1;

                if (following && touchId !== null && Array.from(e.changedTouches).every(t => t.identifier !== touchId)) return;

                touchOnScrollContainer = false;

                if (following) abort();
            };
            const onPointerCancel = (e: PointerEvent) => {
                if (!ownsPointer(e) || startX === -1) return;

                stopFollowingWindow();
                abort();
            };

            scrollContainer?.addEventListener('touchstart', onScrollContainerTouchStart);
            element.addEventListener('touchstart', onTouchStart);
            element.addEventListener('touchmove', onTouchMove);
            element.addEventListener('touchend', onTouchEnd);
            element.addEventListener('touchcancel', onTouchCancel);
            element.addEventListener('pointerdown', onPointerStart);
            element.addEventListener('pointermove', onPointerMove);
            element.addEventListener('pointerup', onPointerEnd);
            element.addEventListener('pointerleave', onPointerEnd, false);
            element.addEventListener('pointercancel', onPointerCancel);

            const swipe = new BitSwipe(id, element, trigger, dotnetObj);
            swipe.setDisposer(() => {
                disposed = true;
                scrollContainer?.removeEventListener('touchstart', onScrollContainerTouchStart);
                element.removeEventListener('touchstart', onTouchStart);
                element.removeEventListener('touchmove', onTouchMove);
                element.removeEventListener('touchend', onTouchEnd);
                element.removeEventListener('touchcancel', onTouchCancel);
                element.removeEventListener('pointerdown', onPointerStart);
                element.removeEventListener('pointermove', onPointerMove);
                element.removeEventListener('pointerup', onPointerEnd);
                element.removeEventListener('pointerleave', onPointerEnd, false);
                element.removeEventListener('pointercancel', onPointerCancel);
                stopFollowingWindow();
                dropMove();
            });
            Swipes._swipes.push(swipe);

            const calcScrolls = () => {
                const isScrollAtLeft = Math.abs(scrollContainer!.scrollLeft) <= 2;
                const isScrollAtRight = Math.abs(scrollContainer!.scrollLeft) + scrollContainer!.clientWidth >= (scrollContainer!.scrollWidth - 2);

                return [isScrollAtLeft, isScrollAtRight];
            }
        }

        public static dispose(id: string) {
            const swipe = Swipes._swipes.find(r => r.id === id);
            if (!swipe) return;

            Swipes._swipes = Swipes._swipes.filter(r => r.id !== id);
            swipe.dispose();
        }
    }

    class BitSwipe {
        id: string;
        element: HTMLElement;
        trigger: number;
        dotnetObj: DotNetObject | undefined;
        disposer: () => void = () => { };

        constructor(id: string, element: HTMLElement, trigger: number, dotnetObj: DotNetObject) {
            this.id = id;
            this.element = element;
            this.trigger = trigger;
            this.dotnetObj = dotnetObj;
        }

        public setDisposer(disposer: () => void) {
            this.disposer = disposer;
        }

        public dispose() {
            this.disposer();
            this.dotnetObj?.dispose();
            this.dotnetObj = undefined;
        }
    }

    // The edge a swipeable surface is pinned to, handed over by name (SwipesJsRuntimeExtensions.BitSwipesSetup)
    // rather than as the ordinal of the C# BitPlacement, so the order of that library-wide enum is no contract
    // with this file. The placements a swipe can never be set up for - Center and the two combined values - have
    // no name here: the C# side resolves its placement to one of these six first (ToPanelSide).
    type BitSwipePosition = 'top' | 'bottom' | 'start' | 'end' | 'left' | 'right';

    enum BitSwipeOrientation {
        None,
        Horizontal,
        Vertical
    }

    // The steps of a gesture the component asked to hear of (the C# BitSwipeReports, handed over as its number).
    enum BitSwipeReports {
        None = 0,
        Start = 1,
        Move = 2,
        End = 4
    }
}

// bit-lazy: teardown Swipes.dispose
