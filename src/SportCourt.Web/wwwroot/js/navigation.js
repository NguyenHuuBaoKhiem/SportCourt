(() => {
    const nav = document.querySelector('.sc-nav-bar');
    if (!nav) return;

    const brand = nav.querySelector('.sc-brand');
    brand?.addEventListener('click', event => {
        const target = new URL(brand.href);
        if (target.origin !== location.origin || target.pathname !== location.pathname || location.search) return;
        event.preventDefault();
        history.scrollRestoration = 'manual';
        history.replaceState(null, '', target.href);
        window.scrollTo(0, 0);
        location.reload();
    });

    const home = document.querySelector('.sc-home:not(.sc-booking-lookup)');
    if (!home) return;

    const links = [...nav.querySelectorAll('[data-sc-nav]')];
    const markers = ['tim-san', 'sports-heading', 'cach-dat-san']
        .map(id => ({ id, element: document.getElementById(id) }))
        .filter(marker => marker.element);
    let frame = 0;

    function select(active) {
        for (const link of links) {
            const selected = link.dataset.scNav === active;
            link.classList.toggle('sc-nav-current', selected);
            if (selected) link.setAttribute('aria-current', 'location');
            else link.removeAttribute('aria-current');
        }
    }

    function update() {
        frame = 0;
        const threshold = nav.getBoundingClientRect().height + 32;
        let active = 'tim-san';
        if (window.scrollY > 64) {
            for (const marker of markers) {
                if (marker.element.getBoundingClientRect().top <= threshold) active = marker.id;
            }
        }
        select(active);
    }

    function scheduleUpdate() {
        if (!frame) frame = requestAnimationFrame(update);
    }

    for (const link of links) {
        link.addEventListener('click', () => select(link.dataset.scNav));
    }

    window.addEventListener('scroll', scheduleUpdate, { passive: true });
    window.addEventListener('hashchange', scheduleUpdate);
    window.addEventListener('resize', scheduleUpdate);
    window.addEventListener('load', scheduleUpdate);
    scheduleUpdate();
})();
