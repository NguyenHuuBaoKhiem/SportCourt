(() => {
    const header = document.querySelector("[data-public-nav]");
    const reducedMotion = matchMedia("(prefers-reduced-motion: reduce)");
    const directionThreshold = 5;
    const morphDistance = 155;

    const scrollPosition = () => Math.max(0, Math.min(
        window.scrollY, document.documentElement.scrollHeight - document.documentElement.clientHeight));

    let directionStart = scrollPosition();
    let goingUp = false;
    let frame = 0;

    function paint() {
        frame = 0;
        const position = scrollPosition();
        if (Math.abs(position - directionStart) >= directionThreshold) {
            goingUp = position < directionStart;
            directionStart = position;
        }

        if (position <= 2) {
            goingUp = false;
            directionStart = position;
        }

        const hidden = position > directionThreshold && !goingUp;
        const progress = reducedMotion.matches
            ? Number(position >= morphDistance)
            : Math.min(position / morphDistance, 1);
        header.style.setProperty("--nav-progress", progress.toFixed(3));
        header.toggleAttribute("data-nav-hidden", hidden);
        header.toggleAttribute("data-nav-light", progress >= 0.55);
    }

    function schedule() {
        if (!frame) frame = requestAnimationFrame(paint);
    }

    window.addEventListener("scroll", schedule, { passive: true });
    window.addEventListener("resize", schedule);
    window.addEventListener("pageshow", schedule);
    reducedMotion.addEventListener("change", schedule);
    paint();
    header.setAttribute("data-nav-ready", "");
})();
