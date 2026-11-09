(() => {
    const desktopMotion = window.matchMedia("(min-width: 1024px) and (prefers-reduced-motion: no-preference)");
    if (!("IntersectionObserver" in window) || typeof Element.prototype.animate !== "function") {
        return;
    }

    const targets = document.querySelectorAll([
        ".sc-home section[aria-labelledby='sports-heading'] > div",
        ".sc-home #san-noi-bat > .sc-section-heading",
        ".sc-home #san-noi-bat > .sc-court-grid",
        ".sc-home .sc-collections > header",
        ".sc-home .sc-collection-grid"
    ].join(", "));

    const observer = new IntersectionObserver((entries) => {
        for (const entry of entries) {
            if (!entry.isIntersecting) {
                continue;
            }

            observer.unobserve(entry.target);
            if (desktopMotion.matches && !entry.target.contains(document.activeElement)) {
                entry.target.animate(
                    [
                        { opacity: 0.4, transform: "translateY(12px)" },
                        { opacity: 1, transform: "translateY(0)" }
                    ],
                    { duration: 240, easing: "ease-out" }
                );
            }
        }
    }, { rootMargin: "0px 0px -24px 0px" });

    function watchUpcomingContent() {
        observer.disconnect();
        if (!desktopMotion.matches) {
            return;
        }

        for (const target of targets) {
            if (target.getBoundingClientRect().top >= window.innerHeight) {
                observer.observe(target);
            }
        }
    }

    watchUpcomingContent();
    desktopMotion.addEventListener("change", watchUpcomingContent);
})();
