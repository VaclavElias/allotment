// Keeps the header of a table of months in view, under the shell's bar, while the page scrolls past the table.
// Such a table scrolls sideways in a frame of its own (table-frame), and a header that the stylesheet keeps in
// place stays within what scrolls, which is that frame and not the page: so the header is moved down here, by
// as much of the frame as is above the bar's foot, through --head-shift, which wwwroot/app.css reads. It stops
// while a row is still in sight under it. A table that scrolls in no frame needs none of this
// (table-head-sticky).
(() => {
    let isAsked = false;

    const place = () => {
        isAsked = false;

        const bar = document.querySelector('.app-bar');
        const top = bar ? bar.getBoundingClientRect().bottom : 0;

        for (const frame of document.querySelectorAll('.table-frame')) {
            const head = frame.querySelector('thead');

            if (!head) continue;

            const box = frame.getBoundingClientRect();
            const most = box.height - head.offsetHeight * 2;
            const shift = Math.max(0, Math.min(top - box.top, most));

            frame.style.setProperty('--head-shift', `${shift}px`);
        }
    };

    const ask = () => {
        if (isAsked) return;

        isAsked = true;
        requestAnimationFrame(place);
    };

    addEventListener('scroll', ask, { passive: true });
    addEventListener('resize', ask);
})();