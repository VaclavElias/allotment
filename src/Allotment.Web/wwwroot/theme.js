// Sets the colour mode before the page paints and switches it from any element with data-theme-toggle.
// The choice is kept in localStorage; without one the system setting is followed.
(() => {
    const root = document.documentElement;
    const system = matchMedia('(prefers-color-scheme: dark)');
    const apply = theme => root.setAttribute('data-bs-theme', theme);

    apply(localStorage.getItem('theme') ?? (system.matches ? 'dark' : 'light'));

    // On the static welcome page the choice is a preview for this visit. A signed-in user's menu saves it on the account.
    const initialSeason = root.dataset.season;
    document.addEventListener('change', event => {
        const control = event.target;
        if (!control.closest('[data-season-preview]')) return;

        if (control instanceof HTMLSelectElement) {
            const season = control.value === 'Automatic' ? initialSeason : control.value.toLowerCase();
            if (season === 'none') delete root.dataset.season;
            else root.dataset.season = season;
        } else if (control instanceof HTMLInputElement) {
            if (control.checked) delete root.dataset.motion;
            else root.dataset.motion = 'off';
        }
    });

    system.addEventListener('change', event => {
        if (!localStorage.getItem('theme')) apply(event.matches ? 'dark' : 'light');
    });

    document.addEventListener('click', event => {
        if (!event.target.closest('[data-theme-toggle]')) return;

        const next = root.getAttribute('data-bs-theme') === 'dark' ? 'light' : 'dark';
        localStorage.setItem('theme', next);
        apply(next);
    });
})();