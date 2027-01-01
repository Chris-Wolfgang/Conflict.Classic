// Resizes the game board inside the window it scrolls in. BoardZoom.razor owns
// the buttons; this file does what needs the page itself: keeping the same spot
// of the map in place, a two-finger pinch, and Ctrl with the mouse wheel (which
// is also what a pinch on a laptop's touchpad sends).
window.conflictBoardZoom = (() => {
    const viewOf = bar => bar.nextElementSibling;
    const zoomOf = view => Number(view.style.getPropertyValue("--zoom")) || 1;

    // Changes the zoom and scrolls so that the spot of the map at (x, y) stays there.
    const apply = (view, zoom, x, y) => {
        const board = view.querySelector(".hex-board");
        const before = board.getBoundingClientRect();
        const acrossMap = (x - before.left) / before.width;
        const downMap = (y - before.top) / before.height;
        view.style.setProperty("--zoom", zoom);
        view.classList.toggle("zoomed", zoom > 1);
        const after = board.getBoundingClientRect();
        view.scrollLeft += after.left + acrossMap * after.width - x;
        view.scrollTop += after.top + downMap * after.height - y;
        // How far down the page the spot still is from where it was, when the
        // window grew or shrank and had nothing left to scroll.
        return board.getBoundingClientRect().top + downMap * after.height - y;
    };

    // The middle of the part of the board that is on the screen.
    const middleOf = view => {
        const box = view.getBoundingClientRect();
        return [
            (Math.max(box.left, 0) + Math.min(box.right, window.innerWidth)) / 2,
            (Math.max(box.top, 0) + Math.min(box.bottom, window.innerHeight)) / 2,
        ];
    };

    const fingers = ([a, b]) => ({
        x: (a.clientX + b.clientX) / 2,
        y: (a.clientY + b.clientY) / 2,
        apart: Math.hypot(a.clientX - b.clientX, a.clientY - b.clientY),
    });

    return {
        set: (bar, zoom) => { apply(viewOf(bar), zoom, ...middleOf(viewOf(bar))); },

        attach: (bar, owner, smallest, largest) => {
            const view = viewOf(bar);
            const change = (wanted, x, y) => {
                const zoom = Math.min(largest, Math.max(smallest, wanted));
                if (zoom !== zoomOf(view)) {
                    // The page makes up the rest, so the spot stays under the
                    // fingers. Not for the buttons: they would slide away.
                    window.scrollBy(0, apply(view, zoom, x, y));
                    owner.invokeMethodAsync("ShowZoom", zoom);
                }
            };

            view.addEventListener("wheel", e => {
                if (!e.ctrlKey) {
                    return;
                }
                e.preventDefault();
                // One click of a mouse wheel is a far bigger step than one
                // event of a touchpad pinch, so cap it.
                const step = Math.max(-25, Math.min(25, e.deltaY));
                change(zoomOf(view) * Math.exp(-step / 100), e.clientX, e.clientY);
            }, { passive: false });

            let pinch = null;
            view.addEventListener("touchstart", e => {
                pinch = e.touches.length === 2
                    ? { ...fingers(e.touches), startApart: fingers(e.touches).apart, startZoom: zoomOf(view) }
                    : null;
            }, { passive: true });
            view.addEventListener("touchmove", e => {
                if (!pinch || e.touches.length !== 2) {
                    return;
                }
                e.preventDefault();
                const now = fingers(e.touches);
                change(pinch.startZoom * now.apart / pinch.startApart, pinch.x, pinch.y);
                // Two fingers moving together drag the map along.
                view.scrollLeft += pinch.x - now.x;
                view.scrollTop += pinch.y - now.y;
                pinch.x = now.x;
                pinch.y = now.y;
            }, { passive: false });
            view.addEventListener("touchend", () => { pinch = null; });
            view.addEventListener("touchcancel", () => { pinch = null; });
        },
    };
})();
