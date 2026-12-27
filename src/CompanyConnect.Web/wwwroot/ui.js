// Small helpers that Blazor cannot do on its own.
window.connectUi = {
    focus(selector) {
        const element = document.querySelector(selector);
        element?.scrollIntoView({
            block: "center",
            behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth"
        });
        element?.focus({ preventScroll: true });
    }
};
