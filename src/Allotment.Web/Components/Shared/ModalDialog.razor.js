// Opens and closes a dialog as the browser's own modal dialog, which a component cannot do from C#:
// showModal() gives the backdrop, keeps the focus inside and closes on Escape. Bootstrap's styles follow
// the dialog's `open` attribute, so its script is not needed.

// Bootstrap's class on <html> that stops the page behind a dialog from scrolling.
const pageClass = 'dialog-open';

let pressedOnBackdrop = false;

export function show(dialog) {
    // A click on the backdrop lands on the dialog element itself. The press must start there too:
    // a selection dragged out of the text box ends on the backdrop and must not close the dialog.
    dialog.addEventListener('mousedown', event => pressedOnBackdrop = event.target === dialog);
    dialog.addEventListener('click', event => {
        if (pressedOnBackdrop && event.target === dialog) dialog.close();
    });
    dialog.addEventListener('close', release);

    // A closed dialog hands the focus back to what opened it, and the browser draws a focus ring there
    // when a key was used inside the dialog. A title in a list should not stay outlined, so it lets go.
    dialog.addEventListener('close', () => setTimeout(() => document.activeElement?.blur()));

    document.documentElement.classList.add(pageClass);
    dialog.showModal();
}

export function close(dialog) {
    dialog.close();
}

export function release() {
    document.documentElement.classList.remove(pageClass);
}