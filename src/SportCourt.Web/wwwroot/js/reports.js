(() => {
    const form = document.getElementById('report-filter-form');
    if (!form) return;
    const from = form.querySelector('#from'), to = form.querySelector('#to');
    const preset = form.querySelector('#report-preset');
    const sport = form.querySelector('#report-sport'), court = form.querySelector('#report-court');
    const error = document.getElementById('report-date-error');
    const hint = document.getElementById('report-date-changed');
    const snapshot = () => new URLSearchParams(new FormData(form)).toString();
    const initial = snapshot();
    function date(value) {
        const parts = value.split('-').map(Number);
        if (parts.length !== 3 || parts.some(n => !Number.isInteger(n))) return null;
        const result = new Date(0);
        result.setUTCFullYear(parts[0], parts[1] - 1, parts[2]);
        result.setUTCHours(0, 0, 0, 0);
        return Number.isNaN(result.getTime()) ? null : result;
    }
    const iso = d => `${String(d.getUTCFullYear()).padStart(4, '0')}-${String(d.getUTCMonth() + 1).padStart(2, '0')}-${String(d.getUTCDate()).padStart(2, '0')}`;
    function validate() {
        const start = date(from.value), end = date(to.value);
        to.min = from.value || '0001-01-02';
        let message = '';
        if (start) {
            const latest = new Date(start); latest.setUTCDate(latest.getUTCDate() + 365);
            to.max = latest.getUTCFullYear() > 9999 ? '9999-12-30' : (iso(latest) > '9999-12-30' ? '9999-12-30' : iso(latest));
        }
        if (start && end && end < start) message = 'Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.';
        else if (start && end && (end - start) / 86400000 + 1 > 366) message = 'Chỉ được chọn tối đa 366 ngày, gồm cả hai đầu.';
        to.setCustomValidity(message);
        error.textContent = message; error.hidden = !message;
        hint.hidden = snapshot() === initial;
    }
    function filterCourts() {
        for (const option of court.options) {
            const excluded = !!option.value && !!sport.value && option.dataset.sportId !== sport.value;
            option.disabled = excluded; option.hidden = excluded;
        }
        if (court.selectedOptions[0]?.disabled) court.value = '';
    }
    preset.addEventListener('change', () => {
        if (preset.value === 'custom') return;
        const today = date(form.dataset.today), first = new Date(today), last = new Date(today);
        if (preset.value === 'month') first.setUTCDate(1);
        else if (preset.value === 'previous') { first.setUTCDate(1); first.setUTCMonth(first.getUTCMonth() - 1); last.setUTCDate(0); }
        else if (preset.value !== 'today') first.setUTCDate(first.getUTCDate() - Number(preset.value) + 1);
        from.value = iso(first); to.value = iso(last); validate();
    });
    from.addEventListener('change', () => {
        preset.value = 'custom';
        if (from.value && to.value && to.value < from.value) to.value = from.value;
        validate();
    });
    to.addEventListener('change', () => { preset.value = 'custom'; validate(); });
    sport.addEventListener('change', () => { filterCourts(); validate(); });
    form.addEventListener('change', validate);
    form.addEventListener('submit', event => { validate(); if (!form.checkValidity()) { event.preventDefault(); form.reportValidity(); } });
    validate();
})();
