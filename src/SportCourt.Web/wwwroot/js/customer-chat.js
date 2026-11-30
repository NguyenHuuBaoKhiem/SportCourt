(() => {
    const root = document.querySelector('[data-customer-chat]');
    if (!root) return;
    const api = window.SportCourtChat;
    const launcher = root.querySelector('.sc-chat-launcher');
    const panel = root.querySelector('.sc-chat-panel');
    const status = root.querySelector('[data-chat-status]');
    const badge = root.querySelector('[data-chat-unread]');
    const older = root.querySelector('[data-chat-older]');
    const error = root.querySelector('[data-chat-error]');
    const form = root.querySelector('[data-chat-form]');
    const input = root.querySelector('[data-chat-input]');
    const send = root.querySelector('[data-chat-send]');
    const transcript = new api.Transcript(root.querySelector('[data-chat-log]'), false);
    let client = null, starting = null, connected = false, sending = false, pending = null;
    let unread = 0, lastRead = 0, historyVersion = 0;
    function setUnread(value) {
        unread = value;
        badge.textContent = value > 99 ? '99+' : String(value);
        badge.hidden = value === 0;
    }
    async function markRead() {
        if (!connected || panel.hidden || document.hidden || transcript.lastId <= lastRead) return;
        const seen = transcript.lastId;
        try {
            await client.connection.invoke('ReadMine', seen);
            lastRead = Math.max(lastRead, seen);
            setUnread(0);
        } catch { /* Retry when the panel is visible again. */ }
    }
    async function loadHistory(beforeId = null) {
        const version = ++historyVersion;
        const url = new URL(root.dataset.historyUrl, location.origin);
        if (beforeId) url.searchParams.set('beforeId', beforeId);
        const page = await api.getJson(url);
        if (version !== historyVersion) return;
        transcript.hasOlder = page.hasOlder;
        older.hidden = !page.hasOlder;
        transcript.add(page.messages, Boolean(beforeId));
        if (!page.messages.length && !transcript.lastId) transcript.empty('Bạn cần hỗ trợ gì? Gửi tin nhắn để nhân viên hỗ trợ.');
    }
    async function initialize() {
        if (client) return;
        const session = await api.getJson(root.dataset.sessionUrl);
        setUnread(session.unreadCount);
        client = api.makeConnection(root.dataset.hubUrl, async connection => {
            await connection.invoke('WatchMine');
            transcript.empty('Đang tải tin nhắn…');
            await loadHistory();
            const state = await api.getJson(root.dataset.sessionUrl);
            setUnread(state.unreadCount);
        }, (value, message) => {
            connected = value;
            send.disabled = !value || sending;
            status.textContent = message;
            if (value) markRead();
        });
        client.connection.on('MessageReceived', message => {
            const isNew = !transcript.messages.has(message.id);
            transcript.add([message]);
            if (message.fromStaff && isNew && (panel.hidden || document.hidden)) setUnread(unread + 1);
            markRead();
        });
        await client.start();
    }
    function ensureStarted() {
        if (!starting) starting = initialize().catch(issue => {
            api.showError(error, issue); starting = null;
        });
        return starting;
    }
    launcher.addEventListener('click', () => {
        panel.hidden = !panel.hidden;
        launcher.setAttribute('aria-expanded', String(!panel.hidden));
        if (!panel.hidden) {
            ensureStarted(); markRead(); input.focus();
            root.querySelector('[data-chat-log]').scrollTop = root.querySelector('[data-chat-log]').scrollHeight;
        }
    });
    root.querySelector('.chat-close').addEventListener('click', () => {
        panel.hidden = true; launcher.setAttribute('aria-expanded', 'false'); launcher.focus();
    });
    panel.addEventListener('keydown', event => {
        if (event.key === 'Escape') root.querySelector('.chat-close').click();
    });
    older.addEventListener('click', async () => {
        older.disabled = true;
        try { await loadHistory(transcript.firstId); }
        catch (issue) { api.showError(error, issue); }
        finally { older.disabled = false; }
    });
    api.wireCompose(form, async () => {
        if (!connected || sending) return;
        const text = input.value.trim();
        if (!text) { input.setCustomValidity('Vui lòng nhập tin nhắn.'); input.reportValidity(); return; }
        if (!pending || pending.text !== text) pending = { id: crypto.randomUUID(), text };
        const attempt = pending;
        sending = true; send.disabled = true; error.hidden = true;
        try {
            const message = await client.connection.invoke('SendGuestMessage', attempt.id, attempt.text);
            transcript.add([message]);
            if (input.value.trim() === attempt.text) { input.value = ''; input.dispatchEvent(new Event('input')); }
            pending = null; markRead();
        } catch (issue) { api.showError(error, issue); }
        finally { sending = false; send.disabled = !connected; }
    });
    input.addEventListener('input', () => input.setCustomValidity(''));
    document.addEventListener('visibilitychange', () => { if (!document.hidden) markRead(); });
    if (root.dataset.resume === 'true') ensureStarted();
})();
