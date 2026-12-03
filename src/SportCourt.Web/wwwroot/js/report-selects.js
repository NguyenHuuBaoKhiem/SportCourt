(() => {
    let opened = null;
    const normalize = value => value.toLocaleLowerCase('vi').normalize('NFD').replace(/\p{M}/gu, '').replaceAll('đ', 'd');
    document.querySelectorAll('select[data-report-select]').forEach(select => {
        const label = document.querySelector(`label[for="${select.id}"]`);
        if (!label || select.multiple) return;
        const wrapper = document.createElement('div');
        wrapper.className = 'report-select';
        select.before(wrapper); wrapper.append(select);
        const trigger = document.createElement('button');
        trigger.type = 'button'; trigger.id = select.id + '-trigger'; trigger.className = 'report-select-trigger';
        trigger.setAttribute('role', 'combobox'); trigger.setAttribute('aria-haspopup', 'listbox');
        trigger.setAttribute('aria-expanded', 'false');
        label.id ||= select.id + '-label'; label.htmlFor = trigger.id;
        trigger.setAttribute('aria-labelledby', label.id);
        const value = document.createElement('span'); value.className = 'report-select-value';
        const chevron = document.createElement('span'); chevron.className = 'report-select-chevron'; chevron.setAttribute('aria-hidden', 'true');
        trigger.append(value, chevron); wrapper.append(trigger);
        const menu = document.createElement('div'); menu.id = select.id + '-list'; menu.className = 'report-select-menu';
        menu.setAttribute('role', 'listbox'); menu.setAttribute('aria-labelledby', label.id); menu.hidden = true;
        // A fixed portal avoids clipping by the rounded filter card and adjusts to the viewport.
        document.body.append(menu); trigger.setAttribute('aria-controls', menu.id);
        let active = -1, typed = '', typedAt = 0;
        const options = () => Array.from(select.options);
        const available = () => options().map((option, index) => ({option, index})).filter(x => !x.option.hidden && !x.option.disabled);
        function highlight(index, scroll = true) {
            active = index;
            for (const item of menu.children) item.classList.toggle('is-active', Number(item.dataset.index) === active);
            const item = menu.querySelector(`[data-index="${active}"]`);
            if (item) {
                trigger.setAttribute('aria-activedescendant', item.id);
                if (scroll) item.scrollIntoView({block:'nearest'});
            } else trigger.removeAttribute('aria-activedescendant');
        }
        function place() {
            const rect = trigger.getBoundingClientRect();
            const viewport = window.visualViewport;
            const topEdge = viewport?.offsetTop ?? 0, leftEdge = viewport?.offsetLeft ?? 0;
            const width = viewport?.width ?? innerWidth, height = viewport?.height ?? innerHeight;
            const menuWidth = Math.min(Math.max(rect.width, 180), width - 24);
            const below = Math.max(0, topEdge + height - rect.bottom - 14), above = Math.max(0, rect.top - topEdge - 14);
            const desired = Math.min(280, menu.children.length * 40 + 12);
            const upward = below < desired && above > below;
            const maxHeight = Math.min(280, upward ? above : below);
            menu.style.width = menuWidth + 'px'; menu.style.maxHeight = maxHeight + 'px';
            menu.style.left = Math.max(leftEdge + 12, Math.min(rect.left, leftEdge + width - menuWidth - 12)) + 'px';
            menu.style.top = (upward ? rect.top - menu.getBoundingClientRect().height - 6 : rect.bottom + 6) + 'px';
        }
        function render() {
            value.textContent = select.selectedOptions[0]?.textContent ?? 'Chọn một mục';
            trigger.title = value.textContent; trigger.disabled = select.disabled;
            const wasOpen = !menu.hidden;
            if (trigger.disabled && wasOpen) close();
            menu.replaceChildren();
            options().forEach((option, index) => {
                if (option.hidden) return;
                const item = document.createElement('div');
                item.id = select.id + '-option-' + index; item.dataset.index = String(index);
                item.className = 'report-select-option'; item.setAttribute('role', 'option');
                item.setAttribute('aria-selected', String(option.selected)); item.setAttribute('aria-disabled', String(option.disabled));
                const text = document.createElement('span'); text.textContent = option.textContent;
                const check = document.createElement('span'); check.className = 'report-select-check'; check.setAttribute('aria-hidden', 'true');
                item.append(text, check); item.addEventListener('click', () => { if (!option.disabled) choose(index); });
                menu.append(item);
            });
            if (wasOpen && !menu.hidden) {
                if (!available().some(x => x.index === active)) active = available().find(x => x.option.selected)?.index ?? available()[0]?.index ?? -1;
                place(); highlight(active);
            }
        }
        function close() {
            menu.hidden = true; trigger.setAttribute('aria-expanded', 'false'); trigger.removeAttribute('aria-activedescendant');
            wrapper.classList.remove('is-open'); typed = '';
            if (opened?.trigger === trigger) opened = null;
        }
        function open() {
            opened?.close(); render();
            if (trigger.disabled || !available().length) return;
            menu.hidden = false; trigger.setAttribute('aria-expanded', 'true'); wrapper.classList.add('is-open');
            opened = {trigger, menu, close, place}; place();
            highlight(available().find(x => x.option.selected)?.index ?? available()[0].index);
        }
        function choose(index, focus = true) {
            const option = options()[index];
            if (!option || option.hidden || option.disabled) return;
            const changed = select.value !== option.value;
            select.value = option.value; close(); render();
            if (changed) { select.dispatchEvent(new Event('input', {bubbles:true})); select.dispatchEvent(new Event('change', {bubbles:true})); }
            if (focus) trigger.focus({preventScroll:true});
        }
        trigger.addEventListener('click', () => menu.hidden ? open() : close());
        trigger.addEventListener('keydown', event => {
            if (event.isComposing || event.ctrlKey || event.metaKey || event.altKey) return;
            const key = event.key;
            if (key === 'Escape') { if (!menu.hidden) { event.preventDefault(); close(); } return; }
            if (key === 'Tab') { if (!menu.hidden) choose(active, false); return; }
            if (key === 'Enter' || key === ' ') { event.preventDefault(); if (menu.hidden) open(); else choose(active); return; }
            if (['ArrowDown', 'ArrowUp', 'Home', 'End'].includes(key)) {
                event.preventDefault(); const wasClosed = menu.hidden;
                if (wasClosed) open();
                const choices = available(); if (!choices.length) return;
                const current = choices.findIndex(x => x.index === active);
                const position = key === 'Home' ? 0 : key === 'End' ? choices.length - 1
                    : wasClosed ? Math.max(0, current) : Math.min(choices.length - 1, Math.max(0, current + (key === 'ArrowDown' ? 1 : -1)));
                highlight(choices[position].index); return;
            }
            if (key.length === 1) {
                event.preventDefault(); if (menu.hidden) open();
                const stamp = Date.now(), character = normalize(key);
                typed = stamp - typedAt > 700 ? character : typed + character; typedAt = stamp;
                const query = [...typed].every(c => c === character) ? character : typed;
                const choices = available(), current = choices.findIndex(x => x.index === active);
                const ordered = choices.slice(current + 1).concat(choices.slice(0, current + 1));
                const match = ordered.find(x => normalize(x.option.textContent.trim()).startsWith(query));
                if (match) highlight(match.index);
            }
        });
        select.addEventListener('change', render); select.addEventListener('report-select-sync', render);
        new MutationObserver(render).observe(select, {subtree:true, childList:true, characterData:true, attributes:true, attributeFilter:['disabled','hidden','selected','label']});
        render(); select.hidden = true; select.setAttribute('aria-hidden', 'true'); select.tabIndex = -1;
    });
    document.addEventListener('pointerdown', event => {
        if (opened && !opened.trigger.contains(event.target) && !opened.menu.contains(event.target)) opened.close();
    });
    document.addEventListener('focusin', event => {
        if (opened && !opened.trigger.contains(event.target) && !opened.menu.contains(event.target)) opened.close();
    });
    document.addEventListener('scroll', event => {
        if (!opened || opened.menu.contains(event.target)) return;
        const rect = opened.trigger.getBoundingClientRect();
        if (rect.bottom < 0 || rect.top > innerHeight) opened.close();
        else opened.place();
    }, true);
    window.addEventListener('resize', () => opened?.place());
    window.visualViewport?.addEventListener('resize', () => opened?.place());
})();
