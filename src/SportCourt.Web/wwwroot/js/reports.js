(() => {
    const form = document.getElementById('report-filter-form');
    if (!form) return;
    const from = form.querySelector('#from'), to = form.querySelector('#to');
    const preset = form.querySelector('#report-preset');
    const sport = form.querySelector('#report-sport'), court = form.querySelector('#report-court');
    const error = document.getElementById('report-date-error');
    const hint = document.getElementById('report-date-changed');
    const download = document.getElementById('report-export');
    const exportUrl = download?.getAttribute('href');
    const snapshot = () => new URLSearchParams(new FormData(form)).toString();
    const initial = snapshot();
    const minimum = '0001-01-02', maximum = '9999-12-30';
    function date(value) {
        if (!/^\d{4}-\d{2}-\d{2}$/.test(value)) return null;
        const [year, month, day] = value.split('-').map(Number);
        const result = new Date(0);
        result.setUTCFullYear(year, month - 1, day); result.setUTCHours(0, 0, 0, 0);
        return result.getUTCFullYear() === year && result.getUTCMonth() === month - 1 && result.getUTCDate() === day ? result : null;
    }
    const iso = d => `${String(d.getUTCFullYear()).padStart(4, '0')}-${String(d.getUTCMonth() + 1).padStart(2, '0')}-${String(d.getUTCDate()).padStart(2, '0')}`;
    function range(key) {
        const today = date(form.dataset.today), first = new Date(today), last = new Date(today);
        if (key === 'month') first.setUTCDate(1);
        else if (key === 'previous') { first.setUTCDate(1); first.setUTCMonth(first.getUTCMonth() - 1); last.setUTCDate(0); }
        else if (key !== 'today') first.setUTCDate(first.getUTCDate() - Number(key) + 1);
        return [iso(first), iso(last)];
    }
    function selectPreset() {
        preset.value = 'custom';
        for (const key of ['today', 'month', 'previous', '7', '30']) {
            const [start, end] = range(key);
            if (from.value === start && to.value === end) { preset.value = key; break; }
        }
        preset.dispatchEvent(new Event('report-select-sync'));
    }
    function validate(showMissing = false) {
        const start = date(from.value), end = date(to.value);
        from.setCustomValidity(''); to.setCustomValidity('');
        to.min = start ? from.value : minimum;
        to.max = maximum;
        if (start) {
            const latest = new Date(start); latest.setUTCDate(latest.getUTCDate() + 365);
            if (latest.getUTCFullYear() <= 9999 && iso(latest) < maximum) to.max = iso(latest);
        }
        let message = '';
        if (!start || !end) {
            if (showMissing) message = 'Vui lòng chọn đầy đủ ngày bắt đầu và ngày kết thúc.';
        } else if (from.value < minimum || to.value > maximum) message = 'Ngày nhập nằm ngoài khoảng hỗ trợ.';
        else if (end < start) message = 'Ngày kết thúc phải bằng hoặc sau ngày bắt đầu.';
        else if ((end - start) / 86400000 + 1 > 366) message = 'Chỉ được chọn tối đa 366 ngày, gồm cả hai đầu.';
        const invalidStart = !start || from.value < minimum || from.value > maximum;
        if (message) (invalidStart ? from : to).setCustomValidity(message);
        error.textContent = message; error.hidden = !message;
        from.setAttribute('aria-invalid', String(invalidStart));
        to.setAttribute('aria-invalid', String(!end || (!!message && !invalidStart)));
        const changed = snapshot() !== initial;
        hint.hidden = !changed;
        if (download && exportUrl) {
            const disabled = changed || !!message || !start || !end;
            download.setAttribute('aria-disabled', String(disabled));
            if (disabled) { download.removeAttribute('href'); download.setAttribute('tabindex', '-1'); }
            else { download.setAttribute('href', exportUrl); download.removeAttribute('tabindex'); }
        }
        return !message && !!start && !!end;
    }
    function filterCourts() {
        for (const option of court.options) {
            const excluded = !!option.value && !!sport.value && option.dataset.sportId !== sport.value;
            option.disabled = excluded; option.hidden = excluded;
        }
        if (court.selectedOptions[0]?.disabled) court.value = '';
        court.dispatchEvent(new Event('report-select-sync'));
    }
    preset.addEventListener('change', () => {
        if (preset.value !== 'custom') [from.value, to.value] = range(preset.value);
        validate(true);
    });
    for (const input of [from, to]) input.addEventListener('input', () => { selectPreset(); validate(true); });
    sport.addEventListener('change', filterCourts);
    form.addEventListener('change', () => validate(true));
    form.addEventListener('submit', event => {
        if (!validate(true) || !form.checkValidity()) { event.preventDefault(); form.reportValidity(); }
    });
    selectPreset(); validate();
})();
