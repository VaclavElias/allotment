// Closes the sidebar's drawer when a link in it is followed. Blazor changes the page without loading it again,
// so an open drawer would stay over the new page. A button that opens something over the page, marked with
// data-closes-drawer, closes it too. The drawer's own close button is pressed, which lets Bootstrap
// close it its own way; from lg up the drawer is part of the page and not open, so nothing happens there.
document.addEventListener('click', event => {
    if (!(event.target instanceof Element)) return;

    const drawer = event.target.closest('a[href], [data-closes-drawer]')?.closest('dialog[open]');

    drawer?.querySelector('[data-bs-dismiss="drawer"]')?.click();
});