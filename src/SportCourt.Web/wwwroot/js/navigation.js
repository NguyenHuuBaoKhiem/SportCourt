(() => {
    const home = document.querySelector('.sc-home:not(.sc-booking-lookup)');
    const nav = document.querySelector('.sc-nav-bar');
    if (!home || !nav) return;

    const links = [...nav.querySelectorAll('[data-sc-nav]')];
    const markers = ['tim-san', 'sports-heading', 'cach-dat-san']
        .map(id => ({ id, element: document.getElementById(id) }))
        .filter(marker => marker.element);
    let frame = 0;

    function update() {
        frame = 0;
        const threshold = nav.getBoundingClientRect().height + 32;
        // The search area begins at the top of Home, so its anchor does not scroll.
        let active = window.location.hash === '#tim-san' ? 'tim-san' : 'home';
        if (window.scrollY > 64) {
            for (const marker of markers) {
                if (marker.element.getBoundingClientRect().top <= threshold) active = marker.id;
            }
        }

        for (const link of links) {
            const selected = link.dataset.scNav === active;
            link.classList.toggle('sc-nav-current', selected);
            if (selected) link.setAttribute('aria-current', active === 'home' ? 'page' : 'location');
            else link.removeAttribute('aria-current');
        }
    }

    function scheduleUpdate() {
        if (!frame) frame = requestAnimationFrame(update);
    }

    window.addEventListener('scroll', scheduleUpdate, { passive: true });
    window.addEventListener('hashchange', scheduleUpdate);
    window.addEventListener('resize', scheduleUpdate);
    window.addEventListener('load', scheduleUpdate);
    scheduleUpdate();
})();
