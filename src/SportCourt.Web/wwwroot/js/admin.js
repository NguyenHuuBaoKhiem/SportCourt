(() => {
    const root = document.documentElement;
    const collapse = document.querySelector("#admin-collapse");
    const theme = document.querySelector("#admin-theme");
    const search = document.querySelector("#admin-search");
    const query = search.querySelector("input");
    const panel = document.querySelector("#admin-panel");
    const panelTitle = document.querySelector("#admin-panel-title");
    const panelBody = document.querySelector("#admin-panel-body");
    let loading = null;

    function savePreference(key, value) {
        try { localStorage.setItem(key, value); } catch { /* Storage is optional. */ }
    }

    function updateAppearanceControls() {
        const collapsed = root.hasAttribute("data-admin-collapsed");
        const dark = root.dataset.bsTheme === "dark";
        collapse.setAttribute("aria-expanded", String(!collapsed));
        const sidebarLabel = collapsed ? "Mở rộng sidebar" : "Thu gọn sidebar";
        collapse.setAttribute("aria-label", sidebarLabel);
        collapse.title = sidebarLabel;
        theme.setAttribute("aria-pressed", String(dark));
        theme.querySelector("i").className = dark ? "ph-light ph-sun" : "ph-light ph-moon";
    }

    collapse.addEventListener("click", () => {
        const collapsed = root.toggleAttribute("data-admin-collapsed");
        savePreference("sportcourt-admin-sidebar", collapsed ? "collapsed" : "expanded");
        updateAppearanceControls();
    });
    theme.addEventListener("click", () => {
        const selected = root.dataset.bsTheme === "dark" ? "light" : "dark";
        root.dataset.bsTheme = selected;
        savePreference("sportcourt-admin-theme", selected);
        updateAppearanceControls();
    });
    updateAppearanceControls();

    const normalize = (value) => value.toLowerCase().normalize("NFD")
        .replace(/\p{M}/gu, "").replaceAll("đ", "d").trim();

    function openSearch() {
        if (panel.open || search.open) return;
        search.showModal();
        query.select();
    }

    document.querySelector("#admin-search-open").addEventListener("click", openSearch);
    document.addEventListener("keydown", (event) => {
        if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k") {
            event.preventDefault();
            openSearch();
        }
    });
    const searchLinks = Array.from(search.querySelectorAll(".admin-search-links a"));
    query.addEventListener("input", () => {
        const term = normalize(query.value);
        for (const link of searchLinks) link.hidden = !normalize(link.textContent).includes(term);
    });

    function activateTable(container) {
        const rows = Array.from(container.querySelectorAll("tbody [data-admin-row]"));
        const filterSearch = container.querySelector("[data-admin-search]");
        const filters = Array.from(container.querySelectorAll("[data-admin-filter]"));
        const empty = container.querySelector("[data-admin-empty]");
        const count = container.querySelector("[data-admin-count]");
        const pageLabel = container.querySelector("[data-admin-page]");
        const previous = container.querySelector("[data-admin-prev]");
        const next = container.querySelector("[data-admin-next]");
        const pageSize = 10;
        let page = 1;

        function render() {
            const term = normalize(filterSearch.value);
            const matches = rows.filter((row) => normalize(row.dataset.adminRow).includes(term) &&
                filters.every((filter) => !filter.value || row.dataset[filter.dataset.adminFilter] === filter.value));
            const pages = Math.max(1, Math.ceil(matches.length / pageSize));
            const start = (page - 1) * pageSize;
            const visible = new Set(matches.slice(start, start + pageSize));
            for (const row of rows) row.hidden = !visible.has(row);
            empty.hidden = matches.length > 0;
            count.textContent = matches.length ? `${start + 1}–${start + visible.size} / ${matches.length}` : "0 kết quả";
            pageLabel.textContent = `${page} / ${pages}`;
            previous.disabled = page <= 1;
            next.disabled = page >= pages;
        }

        function reset() {
            page = 1;
            render();
        }
        filterSearch.addEventListener("input", reset);
        for (const filter of filters) filter.addEventListener("change", reset);
        previous.addEventListener("click", () => { page--; render(); });
        next.addEventListener("click", () => { page++; render(); });
        render();
    }

    for (const table of document.querySelectorAll("[data-admin-table]")) activateTable(table);

    function activateCourtForm(container) {
        const sport = container.querySelector("[data-court-sport]");
        if (!sport) return;
        const field = sport.form.querySelector("[data-football-type]");
        const type = field.querySelector("select");
        function updateFootballType() {
            const football = sport.value === sport.dataset.footballSportId;
            field.hidden = !football;
            type.disabled = !football;
            type.required = football;
        }
        sport.addEventListener("change", updateFootballType);
        updateFootballType();
    }

    activateCourtForm(document);

    function showPanelMessage(text, kind) {
        const message = document.createElement("p");
        message.className = `alert alert-${kind}`;
        message.setAttribute("role", kind === "danger" ? "alert" : "status");
        message.textContent = text;
        panelBody.prepend(message);
    }

    async function displayPanelResponse(response, preserveScroll = false) {
        if (response.redirected) {
            location.assign(response.url);
            return;
        }
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        const page = new DOMParser().parseFromString(await response.text(), "text/html");
        const content = page.querySelector("#admin-content [data-panel-page]");
        const heading = content?.querySelector("h1");
        if (!content || !heading) {
            location.assign(response.url);
            return;
        }
        const scrollTop = panelBody.scrollTop;
        panelTitle.textContent = heading.textContent.trim();
        panelBody.replaceChildren(content);
        activateCourtForm(panelBody);
        panelBody.scrollTop = preserveScroll ? scrollTop : 0;
        window.jQuery?.validator?.unobtrusive?.parse(panelBody);
        if (preserveScroll) {
            panelBody.querySelector(".input-validation-error")?.focus({ preventScroll: true });
        }
    }

    document.addEventListener("submit", async (event) => {
        const form = event.target;
        if (!panel.contains(form) || form.method.toLowerCase() !== "post") return;
        event.preventDefault();
        if (loading || !form.reportValidity()) return;
        if (window.jQuery?.validator && !window.jQuery(form).valid()) return;

        const request = new AbortController();
        const data = new FormData(form);
        if (event.submitter?.name) data.append(event.submitter.name, event.submitter.value);
        const buttons = Array.from(form.querySelectorAll('[type="submit"]'));
        buttons.forEach(button => { button.disabled = true; });
        loading = request;
        form.setAttribute("aria-busy", "true");
        panelBody.querySelectorAll("[data-panel-submit-error]").forEach(message => message.remove());
        try {
            const response = await fetch(form.action, {
                method: "POST", body: data, signal: request.signal, cache: "no-store"
            });
            if (!request.signal.aborted) await displayPanelResponse(response, true);
        } catch {
            if (!request.signal.aborted) {
                showPanelMessage("Chưa thể lưu dữ liệu. Vui lòng kiểm tra kết nối và thử lại.", "danger");
                panelBody.firstElementChild.setAttribute("data-panel-submit-error", "");
            }
        } finally {
            buttons.forEach(button => { button.disabled = false; });
            form.removeAttribute("aria-busy");
            if (loading === request) loading = null;
        }
    });

    async function openPanel(url) {
        loading?.abort();
        const request = new AbortController();
        loading = request;
        if (!panel.open) panel.showModal();
        panelTitle.textContent = "Đang tải";
        panelBody.replaceChildren();
        panelBody.setAttribute("aria-busy", "true");
        showPanelMessage("Đang tải nội dung…", "light");
        try {
            const response = await fetch(url, { signal: request.signal, cache: "no-store" });
            if (!request.signal.aborted) await displayPanelResponse(response);
        } catch {
            if (request.signal.aborted) return;
            panelTitle.textContent = "Không tải được nội dung";
            panelBody.replaceChildren();
            showPanelMessage("Vui lòng mở trang đầy đủ để thử lại.", "danger");
            const link = document.createElement("a");
            link.className = "btn btn-outline-secondary";
            link.href = url;
            link.textContent = "Mở trang đầy đủ";
            panelBody.append(link);
        } finally {
            if (loading === request) {
                loading = null;
                panelBody.removeAttribute("aria-busy");
            }
        }
    }

    panel.addEventListener("close", () => loading?.abort());

    document.addEventListener("click", (event) => {
        const dismiss = event.target.closest("[data-admin-close]");
        if (dismiss) {
            const dialog = dismiss.closest("dialog");
            if (dialog) dialog.close();
        }
        if (event.defaultPrevented || event.button !== 0 || event.ctrlKey || event.metaKey ||
            event.shiftKey || event.altKey) return;
        const link = event.target.closest("a[data-admin-panel], a[data-panel-cancel]");
        if (!link || link.origin !== location.origin) return;
        if (panel.contains(link) && link.hasAttribute("data-panel-cancel")) {
            event.preventDefault();
            panel.close();
        } else if (link.hasAttribute("data-admin-panel")) {
            event.preventDefault();
            openPanel(link.href);
        }
    });
})();
