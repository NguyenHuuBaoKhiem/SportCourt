(() => {
    const root = document.querySelector('[data-customer-chat]');
    if (!root) return;
    const bubble = root.querySelector('.sc-chat-launcher');
    const panel = root.querySelector('.sc-chat-panel');
    const key = 'sportcourt.chat.position.v2';
    let point = { x: 1, y: 1 }, drag = null, suppressClick = false;
    try {
        const saved = JSON.parse(localStorage.getItem(key));
        if (saved && Number.isFinite(saved.x) && Number.isFinite(saved.y))
            point = { x: Math.max(0, Math.min(1, saved.x)), y: Math.max(0, Math.min(1, saved.y)) };
    } catch { /* Storage may be disabled or contain invalid data. */ }
    const viewport = () => ({ width: visualViewport?.width ?? innerWidth, height: visualViewport?.height ?? innerHeight,
        left: visualViewport?.offsetLeft ?? 0, top: visualViewport?.offsetTop ?? 0 });
    const clamp = (value, min, max) => Math.max(min, Math.min(value, Math.max(min, max)));
    function placePanel() {
        if (panel.hidden) return;
        const v = viewport(), r = bubble.getBoundingClientRect();
        const width = Math.min(400, v.width - 24), height = Math.min(640, v.height - 24);
        panel.style.width = width + 'px'; panel.style.height = height + 'px';
        panel.style.right = 'auto'; panel.style.bottom = 'auto';
        panel.style.left = clamp(r.left + r.width / 2 - width / 2, v.left + 12, v.left + v.width - width - 12) + 'px';
        const top = r.top - height - 12 >= v.top + 12 ? r.top - height - 12 :
            r.bottom + height + 12 <= v.top + v.height - 12 ? r.bottom + 12 : v.top + (v.height - height) / 2;
        panel.style.top = clamp(top, v.top + 12, v.top + v.height - height - 12) + 'px';
    }
    function place(x, y, save = false) {
        const v = viewport(), rangeX = Math.max(1, v.width - 84), rangeY = Math.max(1, v.height - 84);
        const left = clamp(x, v.left + 12, v.left + v.width - 72), top = clamp(y, v.top + 12, v.top + v.height - 72);
        root.style.left = left + 'px'; root.style.top = top + 'px'; root.style.right = 'auto'; root.style.bottom = 'auto';
        if (save) {
            point = { x: (left - v.left - 12) / rangeX, y: (top - v.top - 12) / rangeY };
            try { localStorage.setItem(key, JSON.stringify(point)); } catch { /* Layout still works without storage. */ }
        }
        placePanel();
    }
    function restore() {
        const v = viewport();
        place(v.left + 12 + point.x * Math.max(1, v.width - 84), v.top + 12 + point.y * Math.max(1, v.height - 84));
    }
    bubble.addEventListener('pointerdown', event => {
        if (!event.isPrimary || event.button !== 0) return;
        const r = bubble.getBoundingClientRect();
        suppressClick = false;
        drag = { id: event.pointerId, startX: event.clientX, startY: event.clientY, left: r.left, top: r.top, moved: false };
        bubble.setPointerCapture(event.pointerId);
    });
    bubble.addEventListener('pointermove', event => {
        if (!drag || drag.id !== event.pointerId) return;
        const dx = event.clientX - drag.startX, dy = event.clientY - drag.startY;
        if (Math.hypot(dx, dy) > 6) drag.moved = true;
        if (drag.moved) { event.preventDefault(); root.classList.add('is-dragging'); place(drag.left + dx, drag.top + dy); }
    });
    function endDrag(event) {
        if (!drag || event.pointerId !== drag.id) return;
        suppressClick = drag.moved;
        if (drag.moved) { const r = bubble.getBoundingClientRect(); place(r.left, r.top, true); }
        drag = null; root.classList.remove('is-dragging');
        if (bubble.hasPointerCapture(event.pointerId)) bubble.releasePointerCapture(event.pointerId);
    }
    bubble.addEventListener('pointerup', endDrag);
    bubble.addEventListener('pointercancel', event => { endDrag(event); suppressClick = false; });
    bubble.addEventListener('lostpointercapture', () => { drag = null; root.classList.remove('is-dragging'); });
    bubble.addEventListener('click', event => {
        if (suppressClick) { suppressClick = false; event.preventDefault(); event.stopImmediatePropagation(); }
    }, true);
    bubble.addEventListener('keydown', event => {
        const moves = { ArrowLeft: [-24, 0], ArrowRight: [24, 0], ArrowUp: [0, -24], ArrowDown: [0, 24] };
        if (event.key === 'Home') { event.preventDefault(); point = { x: 1, y: 1 }; restore(); const r = bubble.getBoundingClientRect(); place(r.left, r.top, true); }
        else if (moves[event.key]) { event.preventDefault(); const r = bubble.getBoundingClientRect(); place(r.left + moves[event.key][0], r.top + moves[event.key][1], true); }
    });
    root.addEventListener('chat:layout', placePanel);
    addEventListener('resize', restore);
    visualViewport?.addEventListener('resize', restore);
    visualViewport?.addEventListener('scroll', placePanel);
    restore();
})();
