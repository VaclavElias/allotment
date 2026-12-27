// What a box does in the browser at once, where Blazor's answer comes a trip to the server later. Blazor hears
// the same event and draws the same; this file is only first.

// An add box, the box of a form with data-add-box, is emptied as its form is sent. Emptied by the server's
// answer it would lose what was typed meanwhile, the first letters of the next name, so the code that adds
// leaves its box alone: the input event sent from here tells it that the box is empty, and a second Enter
// finds nothing to add. The window hears the form after the document, where Blazor listens, so Blazor has been
// told to add by then.
window.addEventListener('submit', event => {
    const box = event.target.matches('form[data-add-box]') ? event.target.querySelector('input[type=text]') : null;

    if (!box || box.value === '') return;

    box.value = '';
    box.dispatchEvent(new Event('input', { bubbles: true }));
});