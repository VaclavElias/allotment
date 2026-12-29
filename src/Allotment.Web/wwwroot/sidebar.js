// The sidebar. Below lg it is a drawer, which the bar's menu button opens. From lg up it is part of the page,
// and the same button takes it away, so the page has the whole width; pressed again, it opens the sidebar over
// the page, as the drawer it is on a narrow screen, and the menu button at the drawer's own head puts it back
// in the page. That the sidebar is away is kept in localStorage, for this browser, and said on <html> as
// data-sidebar="hidden", which the shell's stylesheet reads, before the page paints.
(() => {
    const root = document.documentElement;
    const wide = matchMedia('(min-width: 1024px)');
    const isHidden = () => root.dataset.sidebar === 'hidden';
    let docksWhenClosed = false;

    // A drawer that is in the page from lg up has Bootstrap's lg:drawer, and one that is a drawer at every
    // width its drawer. Blazor draws the shell again when the page becomes interactive, with the class as the
    // markup has it, so the class is put right whenever the page's elements change.
    const sync = () => {
        const drawer = document.getElementById('appSidebar');

        if (!drawer || drawer.classList.contains('drawer') === isHidden()) return;

        drawer.classList.toggle('drawer', isHidden());
        drawer.classList.toggle('lg:drawer', !isHidden());
    };

    const setHidden = hidden => {
        if (hidden) {
            root.dataset.sidebar = 'hidden';
            localStorage.setItem('sidebar', 'hidden');
        } else {
            delete root.dataset.sidebar;
            localStorage.removeItem('sidebar');
        }

        sync();
    };

    if (localStorage.getItem('sidebar') === 'hidden') root.dataset.sidebar = 'hidden';

    new MutationObserver(sync).observe(root, { childList: true, subtree: true });

    // Before Bootstrap hears the click, which it does on the document too: a sidebar that is part of the page
    // is taken away, and not opened.
    document.addEventListener('click', event => {
        if (!(event.target instanceof Element) || !event.target.closest('[data-sidebar-toggle]')) return;

        if (!wide.matches || isHidden()) return;

        event.preventDefault();
        event.stopImmediatePropagation();
        setHidden(true);
    }, true);

    document.addEventListener('click', event => {
        if (!(event.target instanceof Element)) return;

        // The drawer's own menu button closes it, as Bootstrap's attribute on it says, and once it is closed
        // the sidebar is part of the page again.
        if (event.target.closest('[data-sidebar-dock]')) {
            docksWhenClosed = true;
            return;
        }

        // Closes the drawer when a link in it is followed. Blazor changes the page without loading it again,
        // so an open drawer would stay over the new page. A button that opens something over the page, marked
        // with data-closes-drawer, closes it too. The drawer's own close button is pressed, which lets
        // Bootstrap close it its own way, and not the menu button, which would put the sidebar back in the page;
        // a sidebar that is part of the page is not open, so nothing happens.
        const drawer = event.target.closest('a[href], [data-closes-drawer]')?.closest('dialog[open]');

        drawer?.querySelector('[data-bs-dismiss="drawer"]:not([data-sidebar-dock])')?.click();
    });

    // A dialog's close does not bubble, so it is heard on its way down.
    document.addEventListener('close', event => {
        if (!docksWhenClosed || !(event.target instanceof Element) || event.target.id !== 'appSidebar') return;

        docksWhenClosed = false;
        setHidden(false);
    }, true);
})();