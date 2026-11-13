(() => {
    const hero = document.querySelector("[data-hero]");
    const sportsIntro = document.querySelector(".sc-sports-intro");
    const scenes = [...document.querySelectorAll("[data-scene]")];
    const preference = matchMedia("(prefers-reduced-motion: reduce)");
    let frame = 0;

    const clamp = (value, min, max) => Math.min(max, Math.max(min, value));

    function entranceProgress(top, viewportHeight, distance) {
        const progress = clamp((viewportHeight - top) / distance, 0, 1);
        return (1 - (1 - progress) ** 2).toFixed(3);
    }

    function paint() {
        frame = 0;
        const height = window.innerHeight;
        const heroBounds = hero.getBoundingClientRect();
        const introBounds = sportsIntro.getBoundingClientRect();
        const sceneBounds = scenes.map(scene => [scene, scene.getBoundingClientRect()]);

        if (heroBounds.bottom > 0) {
            const progress = clamp(-heroBounds.top / heroBounds.height, 0, 1);
            hero.style.setProperty("--hero-travel", `${(progress * heroBounds.height * 0.32).toFixed(2)}px`);
            hero.style.setProperty("--hero-scale", (1 + progress * 0.18).toFixed(3));
        }

        sportsIntro.style.setProperty("--intro-entry", entranceProgress(introBounds.top, height, height * 0.38));

        for (const [scene, bounds] of sceneBounds) {
            scene.toggleAttribute("data-scene-offscreen", bounds.top > height * 0.82);
            if (bounds.bottom <= 0 || bounds.top >= height) continue;
            const center = bounds.top + bounds.height / 2;
            const travel = clamp((height / 2 - center) / height, -0.5, 0.5);
            const zoom = 1 - Math.abs(travel) * 0.8;
            scene.style.setProperty("--scene-travel", travel.toFixed(3));
            scene.style.setProperty("--scene-zoom", zoom.toFixed(3));
        }
    }

    function schedule() {
        if (!frame && !preference.matches) {
            frame = requestAnimationFrame(paint);
        }
    }

    function syncPreference() {
        if (preference.matches) {
            cancelAnimationFrame(frame);
            frame = 0;
            hero.style.removeProperty("--hero-travel");
            hero.style.removeProperty("--hero-scale");
            sportsIntro.style.removeProperty("--intro-entry");
            for (const scene of scenes) {
                scene.removeAttribute("data-scene-offscreen");
                scene.style.removeProperty("--scene-travel");
                scene.style.removeProperty("--scene-zoom");
            }
        } else {
            schedule();
        }
    }

    window.addEventListener("scroll", schedule, { passive: true });
    window.addEventListener("resize", schedule);
    preference.addEventListener("change", syncPreference);
    syncPreference();
})();
