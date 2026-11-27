(() => {
    const catalog = document.querySelector('[data-court-catalog]');
    if (!catalog) return;
    let loading = null;

    async function loadCourts(url, addHistory, top) {
        loading?.abort();
        const request = new AbortController();
        loading = request;
        catalog.setAttribute('aria-busy', 'true');
        try {
            const response = await fetch(url, { signal: request.signal, cache: 'no-store' });
            if (!response.ok) throw new Error('HTTP ' + response.status);
            const page = new DOMParser().parseFromString(await response.text(), 'text/html');
            const content = page.querySelector('[data-court-catalog]');
            if (!content) throw new Error('Missing court catalog');
            if (request.signal.aborted) return;
            // Reserve enough height to keep the viewport stable when fewer courts match.
            catalog.style.minHeight = Math.max(catalog.offsetHeight,
                top + window.innerHeight - (catalog.getBoundingClientRect().top + window.scrollY)) + 'px';
            catalog.replaceChildren(...content.childNodes);
            if (addHistory) history.pushState({ courtScroll: top }, '', url);
            window.scrollTo({ top, behavior: 'instant' });
        } catch {
            if (request.signal.aborted) return;
            catalog.querySelector('[data-filter-error]')?.remove();
            const message = document.createElement('p');
            message.setAttribute('data-filter-error', '');
            message.setAttribute('role', 'alert');
            message.className = 'text-danger';
            message.textContent = 'Chưa tải được danh sách sân. Vui lòng thử lại.';
            catalog.prepend(message);
        } finally {
            if (loading === request) {
                loading = null;
                catalog.removeAttribute('aria-busy');
            }
        }
    }

    document.addEventListener('click', (event) => {
        const link = event.target.closest('a[data-court-filter]');
        if (!link || !catalog.contains(link) || event.defaultPrevented || event.button !== 0 ||
            event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        const top = window.scrollY;
        history.replaceState({ ...history.state, courtScroll: top }, '', location.href);
        loadCourts(link.href, true, top);
    });

    window.addEventListener('popstate', (event) => {
        loadCourts(location.href, false, event.state?.courtScroll ?? window.scrollY);
    });
})();
