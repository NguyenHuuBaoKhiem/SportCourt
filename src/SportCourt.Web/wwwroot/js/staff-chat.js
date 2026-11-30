(() => {
    const root = document.querySelector('[data-staff-chat]');
    if (!root) return;
    const api = window.SportCourtChat;
    const list = root.querySelector('[data-chat-conversations]');
    const title = root.querySelector('[data-conversation-title]');
    const status = root.querySelector('[data-chat-status]');
    const count = root.querySelector('[data-inbox-count]');
    const more = root.querySelector('[data-inbox-more]');
    const older = root.querySelector('[data-chat-older]');
    const error = root.querySelector('[data-chat-error]');
    const inboxError = root.querySelector('[data-inbox-error]');
    const form = root.querySelector('[data-chat-form]');
    const input = root.querySelector('[data-chat-input]');
    const send = root.querySelector('[data-chat-send]');
    const transcript = new api.Transcript(root.querySelector('[data-chat-log]'), true);
    transcript.empty('Chọn hội thoại bên cạnh để xem và trả lời khách.');
    const drafts = new Map(), attempts = new Map();
    let selected = null, connected = false, sending = false, loadedPages = 1;
    let selectionVersion = 0, inboxVersion = 0, readTo = 0, refreshTimer = null;

    async function markRead() {
        if (!connected || !selected || document.hidden || transcript.lastId <= readTo) return;
        const id = selected.id, seen = transcript.lastId;
        try {
            await client.connection.invoke('ReadConversation', id, seen);
            if (selected?.id === id) readTo = Math.max(readTo, seen);
        } catch { /* A later message or focus retries read tracking. */ }
    }
    async function loadHistory(beforeId = null) {
        if (!selected) return;
        const id = selected.id, version = selectionVersion;
        const url = new URL(root.dataset.historyUrl, location.origin);
        url.searchParams.set('conversationId', id);
        if (beforeId) url.searchParams.set('beforeId', beforeId);
        const page = await api.getJson(url);
        if (selected?.id !== id || version !== selectionVersion) return;
        transcript.add(page.messages, Boolean(beforeId));
        older.hidden = !page.hasOlder;
        markRead();
    }
    async function selectConversation(conversation) {
        if (selected) drafts.set(selected.id, input.value);
        const version = ++selectionVersion;
        selected = conversation; readTo = 0; error.hidden = true;
        title.textContent = conversation.name;
        input.value = drafts.get(conversation.id) ?? '';
        input.dispatchEvent(new Event('input'));
        input.disabled = true; send.disabled = true; older.hidden = true;
        transcript.empty('Đang tải hội thoại…');
        for (const button of list.querySelectorAll('[data-conversation-id]'))
            button.setAttribute('aria-pressed', String(button.dataset.conversationId === conversation.id));
        try {
            await client.connection.invoke('WatchConversation', conversation.id);
            if (version !== selectionVersion) return;
            await loadHistory();
            if (version === selectionVersion) {
                input.disabled = false; input.placeholder = 'Nhập tin nhắn trả lời…'; send.disabled = !connected || sending;
            }
        } catch (issue) { if (version === selectionVersion) api.showError(error, issue); }
    }
    async function refreshInbox() {
        const version = ++inboxVersion;
        try {
            const conversations = new Map();
            let page;
            for (let index = 0; index < loadedPages; index++) {
                const url = new URL(root.dataset.inboxUrl, location.origin);
                url.searchParams.set('offset', index * 50);
                page = await api.getJson(url);
                if (version !== inboxVersion) return;
                page.conversations.forEach(conversation => conversations.set(conversation.id, conversation));
                if (!page.hasMore) break;
            }
            inboxError.hidden = true;
            more.hidden = !page.hasMore;
            count.textContent = page.unreadCount + ' chưa đọc';
            for (const badge of document.querySelectorAll('[data-chat-inbox-unread]')) {
                badge.textContent = page.unreadCount > 99 ? '99+' : String(page.unreadCount);
                badge.hidden = page.unreadCount === 0;
            }
            const buttons = [...conversations.values()].map(conversation => {
                const button = document.createElement('button');
                button.type = 'button'; button.className = 'chat-conversation';
                button.dataset.conversationId = conversation.id;
                button.setAttribute('aria-pressed', String(selected?.id === conversation.id));
                const heading = document.createElement('span'); heading.className = 'chat-conversation-top';
                const name = document.createElement('strong'); name.textContent = conversation.name;
                heading.append(name);
                if (conversation.unreadCount) {
                    const badge = document.createElement('span'); badge.className = 'chat-unread';
                    badge.textContent = String(conversation.unreadCount); heading.append(badge);
                }
                const preview = document.createElement('p'); preview.textContent = conversation.preview;
                const time = document.createElement('time'); time.textContent = api.formatTime(conversation.updatedAt);
                heading.title = conversation.name; button.append(heading, preview, time);
                button.addEventListener('click', () => selectConversation(conversation));
                return button;
            });
            if (!buttons.length) {
                const empty = document.createElement('p'); empty.className = 'chat-empty';
                empty.textContent = 'Chưa có tin nhắn từ khách.'; list.replaceChildren(empty);
            } else list.replaceChildren(...buttons);
        } catch (issue) { if (version === inboxVersion) api.showError(inboxError, issue); }
    }
    function scheduleRefresh() {
        clearTimeout(refreshTimer); refreshTimer = setTimeout(refreshInbox, 150);
    }
    const client = api.makeConnection(root.dataset.hubUrl, async connection => {
        await connection.invoke('WatchInbox');
        await refreshInbox();
        if (selected) await selectConversation(selected);
    }, (value, message) => {
        connected = value; status.textContent = message; send.disabled = !value || !selected || input.disabled || sending;
        if (value) markRead();
    });
    client.connection.on('InboxChanged', scheduleRefresh);
    client.connection.on('MessageReceived', message => {
        if (selected?.id === message.conversationId) { transcript.add([message]); markRead(); }
        scheduleRefresh();
    });
    more.addEventListener('click', async () => {
        more.disabled = true; loadedPages++; await refreshInbox(); more.disabled = false;
    });
    older.addEventListener('click', async () => {
        older.disabled = true;
        try { await loadHistory(transcript.firstId); }
        catch (issue) { api.showError(error, issue); }
        finally { older.disabled = false; }
    });
    api.wireCompose(form, async () => {
        if (!connected || !selected || input.disabled || sending) return;
        const id = selected.id, text = input.value.trim();
        if (!text) { input.setCustomValidity('Vui lòng nhập tin nhắn.'); input.reportValidity(); return; }
        if (attempts.get(id)?.text !== text) attempts.set(id, { id: crypto.randomUUID(), text });
        const attempt = attempts.get(id);
        sending = true; send.disabled = true; error.hidden = true;
        try {
            const message = await client.connection.invoke('SendStaffMessage', id, attempt.id, text);
            if (selected?.id === id) {
                transcript.add([message]);
                if (input.value.trim() === text) { input.value = ''; input.dispatchEvent(new Event('input')); }
                markRead();
            }
            if (drafts.get(id)?.trim() === text) drafts.delete(id);
            attempts.delete(id);
        } catch (issue) { if (selected?.id === id) api.showError(error, issue); }
        finally { sending = false; send.disabled = !connected || !selected || input.disabled; }
    });
    input.addEventListener('input', () => input.setCustomValidity(''));
    document.addEventListener('visibilitychange', () => {
        if (!document.hidden) { refreshInbox(); markRead(); }
    });
    client.start();
})();
