// Reports how many of Bootstrap's breakpoints the window has reached, now and whenever that changes. Only the browser
// knows the window's width, and a component that lays things out in code, not in CSS, has to be told.

// md, lg, xl and 2xl, read from Bootstrap's own variables so the two cannot disagree.
const style = getComputedStyle(document.documentElement);
const queries = ['md', 'lg', 'xl', '2xl'].map(name => matchMedia(`(min-width: ${style.getPropertyValue(`--bs-breakpoint-${name}`).trim()})`));

export function watch(component) {
    const report = () => component.invokeMethodAsync('SetBreakpoint', queries.filter(query => query.matches).length);

    queries.forEach(query => query.addEventListener('change', report));
    report();

    return { stop: () => queries.forEach(query => query.removeEventListener('change', report)) };
}