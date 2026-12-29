// Small helpers that Blazor cannot do on its own.
window.connectUi = {
    focus(selector) {
        const element = document.querySelector(selector);
        element?.scrollIntoView({
            block: "center",
            behavior: matchMedia("(prefers-reduced-motion: reduce)").matches ? "auto" : "smooth"
        });
        element?.focus({ preventScroll: true });
    },

    // ---- Light or dark: App.razor applies the saved choice before the page appears ----
    toggleTheme() {
        const root = document.documentElement;
        const theme = root.dataset.bsTheme === "dark" ? "light" : "dark";
        root.dataset.bsTheme = theme;
        try { localStorage.setItem("theme", theme); } catch { /* private browsing: only for this page */ }
    },

    // ---- Chat ----
    hasRoomForChat: () => innerWidth > 850,
    // In front, and not hidden by the layout (the windows are, on small screens).
    isVisible: element => document.visibilityState === "visible" && !!element?.getClientRects().length,

    // Enter sends, Shift+Enter starts a line. On a phone, Enter always starts a line.
    chat(root, component) {
        root.addEventListener("keydown", e => {
            if (e.key !== "Enter" || e.shiftKey || e.isComposing || !e.target.matches(".chat-composer textarea")) return;
            if (matchMedia("(pointer: coarse)").matches) return;
            e.preventDefault();
            // Never the thumbs up: Enter on an empty box does nothing.
            if (e.target.value.trim()) sendWhenReady(root, 20);
        });
        const onVisible = () => {
            if (!root.isConnected) return document.removeEventListener("visibilitychange", onVisible);
            if (document.visibilityState === "visible")
                component.invokeMethodAsync("MarkReadAsync").catch(() => { /* the chat was closed */ });
        };
        document.addEventListener("visibilitychange", onVisible);
    },
    scrollToEnd(element) {
        if (element) element.scrollTop = element.scrollHeight;
    },
    stayAtEnd(element) {
        if (element && element.scrollHeight - element.scrollTop - element.clientHeight < 420)
            element.scrollTop = element.scrollHeight;
    },
    rememberScroll(element) {
        if (element) element.fromEnd = element.scrollHeight - element.scrollTop;
    },
    restoreScroll(element) {
        if (element) element.scrollTop = element.scrollHeight - (element.fromEnd ?? 0);
    },
    // The API answers with an attachment, so the page stays where it is.
    download(address) {
        const link = document.createElement("a");
        link.href = address;
        link.download = "";
        document.body.append(link);
        link.click();
        link.remove();
    },
    async showImage(image, stream) {
        const url = URL.createObjectURL(new Blob([await stream.arrayBuffer()]));
        try {
            image.src = url;
            await image.decode();
        } catch { /* closed meanwhile, or not displayable */ }
        finally { URL.revokeObjectURL(url); }
    }
};

// The send button replaces the thumbs up a moment after the first letter: wait for it.
function sendWhenReady(root, attempts) {
    const button = root.querySelector(".chat-send:not(.is-like, :disabled)");
    if (button) button.click();
    else if (attempts > 0) setTimeout(() => sendWhenReady(root, attempts - 1), 50);
}
