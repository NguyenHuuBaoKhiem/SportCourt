(() => {
    const root = document.querySelector('[data-staff-chat]');
    if (!root) return;
    const api = window.SportCourtChat, q = selector => root.querySelector(selector);
    const list = q('[data-chat-conversations]'), title = q('[data-conversation-title]'), phone = q('[data-conversation-phone]');
    const status = q('[data-chat-status]'), count = q('[data-inbox-count]'), more = q('[data-inbox-more]');
    const older = q('[data-chat-older]'), error = q('[data-chat-error]'), inboxError = q('[data-inbox-error]');
    const form = q('[data-chat-form]'), input = q('[data-chat-input]'), send = q('[data-chat-send]');
    const search = q('[data-inbox-search]'), filter = q('[data-inbox-filter]'), resolve = q('[data-chat-resolve]');
    const stateBadge = q('[data-conversation-state]'), info = q('[data-thread-info]'), avatar = q('[data-thread-avatar]');
    const transcript = new api.Transcript(q('[data-chat-log]'), true);
    transcript.empty('Mỗi cuộc trò chuyện là một khách hàng.\nChọn hội thoại để xem thông tin và trả lời.');
    const drafts = new Map(), attempts = new Map();
    const labels = { waiting: 'Chờ trả lời', replied: 'Đã trả lời', resolved: 'Đã xử lý' };
    let selected = null, connected = false, sending = false, resolving = false, loadedPages = 1, historyReady = false;
    let selectionVersion = 0, inboxVersion = 0, detailsVersion = 0, readTo = 0, refreshTimer = null;
    function controls() {
        input.disabled = !selected || !historyReady || selected.status === 'resolved';
        input.placeholder = selected?.status === 'resolved' ? 'Hội thoại đã xử lý. Bấm Mở lại để tiếp tục trả lời.' : 'Nhập tin nhắn trả lời…';
        send.disabled = !connected || input.disabled || sending;
        resolve.hidden = !selected; resolve.disabled = !connected || !historyReady || resolving || sending;
        if (!selected) return;
        title.textContent = selected.name;
        phone.textContent = selected.phone ?? 'Khách cũ chưa cung cấp số điện thoại';
        avatar.textContent = [...selected.name][0]?.toUpperCase() ?? '?';
        info.hidden = false; stateBadge.dataset.state = selected.status; stateBadge.textContent = labels[selected.status];
        resolve.textContent = selected.status === 'resolved' ? 'Mở lại hội thoại' : 'Đánh dấu đã xử lý';
    }
    async function refreshDetails() {
        if (!selected) return;
        const id = selected.id, version = ++detailsVersion, url = new URL(root.dataset.detailsUrl, location.origin);
        url.searchParams.set('conversationId', id);
        const conversation = await api.getJson(url);
        if (selected?.id !== id || version !== detailsVersion) return;
        selected = conversation; controls();
    }
    async function markRead() {
        if (!connected || !selected || document.hidden || !historyReady || transcript.lastId <= readTo) return;
        const id = selected.id, seen = transcript.lastId;
        try {
            await client.connection.invoke('ReadConversation', id, seen);
            if (selected?.id === id) readTo = Math.max(readTo, seen);
        } catch { /* Focus or the next message retries the read receipt. */ }
    }
    async function loadHistory(beforeId = null) {
        if (!selected) return;
        const id = selected.id, version = selectionVersion, url = new URL(root.dataset.historyUrl, location.origin);
        url.searchParams.set('conversationId', id); if (beforeId) url.searchParams.set('beforeId', beforeId);
        const page = await api.getJson(url);
        if (selected?.id !== id || version !== selectionVersion) return;
        transcript.add(page.messages, Boolean(beforeId)); older.hidden = !page.hasOlder;
        historyReady = true; controls(); markRead();
    }
    async function selectConversation(conversation) {
        if (selected) drafts.set(selected.id, input.value);
        const version = ++selectionVersion; ++detailsVersion;
        selected = conversation; readTo = 0; historyReady = false; error.hidden = true;
        input.value = drafts.get(conversation.id) ?? ''; input.dispatchEvent(new Event('input'));
        older.hidden = true; transcript.empty('Đang tải hội thoại…'); controls();
        for (const button of list.querySelectorAll('[data-conversation-id]'))
            button.setAttribute('aria-pressed', String(button.dataset.conversationId === conversation.id));
        try {
            if (connected) await client.connection.invoke('WatchConversation', conversation.id);
            if (version !== selectionVersion) return;
            await loadHistory(); await refreshDetails();
            if (version === selectionVersion) controls();
        } catch (issue) { if (version === selectionVersion) api.showError(error, issue); }
    }
    async function refreshInbox() {
        const version = ++inboxVersion;
        try {
            const conversations = new Map(); let page;
            for (let index = 0; index < loadedPages; index++) {
                const url = new URL(root.dataset.inboxUrl, location.origin);
                url.searchParams.set('offset', index * 50); url.searchParams.set('search', search.value.trim()); url.searchParams.set('state', filter.value);
                page = await api.getJson(url); if (version !== inboxVersion) return;
                page.conversations.forEach(conversation => conversations.set(conversation.id, conversation));
                if (!page.hasMore) break;
            }
            inboxError.hidden = true; more.hidden = !page.hasMore; count.textContent = page.unreadCount + ' chưa đọc';
            for (const badge of document.querySelectorAll('[data-chat-inbox-unread]')) {
                badge.textContent = page.unreadCount > 99 ? '99+' : String(page.unreadCount); badge.hidden = page.unreadCount === 0;
            }
            if (selected && conversations.has(selected.id)) { selected = conversations.get(selected.id); controls(); }
            const focused = document.activeElement?.dataset.conversationId;
            const buttons = [...conversations.values()].map(conversation => {
                const button = document.createElement('button'); button.type = 'button'; button.className = 'chat-conversation';
                button.dataset.conversationId = conversation.id; button.setAttribute('aria-pressed', String(selected?.id === conversation.id));
                const heading = document.createElement('span'); heading.className = 'chat-conversation-top';
                const name = document.createElement('strong'); name.textContent = conversation.name; heading.append(name);
                if (conversation.unreadCount) { const badge = document.createElement('span'); badge.className = 'chat-unread'; badge.textContent = String(conversation.unreadCount); heading.append(badge); }
                const contact = document.createElement('small'); contact.textContent = conversation.phone ?? 'Chưa có số điện thoại';
                const preview = document.createElement('p'); preview.textContent = conversation.preview;
                const footer = document.createElement('span'); footer.className = 'chat-conversation-footer';
                const state = document.createElement('span'); state.className = 'chat-state'; state.dataset.state = conversation.status; state.textContent = labels[conversation.status];
                const time = document.createElement('time'); time.textContent = api.formatTime(conversation.updatedAt);
                footer.append(state, time); button.append(heading, contact, preview, footer);
                button.addEventListener('click', () => selectConversation(conversation)); return button;
            });
            if (!buttons.length) { const empty = document.createElement('p'); empty.className = 'chat-empty'; empty.textContent = search.value || filter.value !== 'all' ? 'Không có hội thoại phù hợp.' : 'Chưa có tin nhắn.\nTin khách gửi sẽ xuất hiện tại đây.'; list.replaceChildren(empty); }
            else { list.replaceChildren(...buttons); buttons.find(button => button.dataset.conversationId === focused)?.focus({ preventScroll: true }); }
        } catch (issue) { if (version === inboxVersion) api.showError(inboxError, issue); }
    }
    function scheduleRefresh() { clearTimeout(refreshTimer); refreshTimer = setTimeout(refreshInbox, 150); }
    const client = api.makeConnection(root.dataset.hubUrl, async connection => {
        await connection.invoke('WatchInbox'); await refreshInbox();
        if (selected) {
            await connection.invoke('WatchConversation', selected.id);
            await selectConversation(selected);
        }
    }, (value, message) => { connected = value; status.textContent = message; controls(); if (value) markRead(); });
    client.connection.on('InboxChanged', scheduleRefresh);
    client.connection.on('ConversationChanged', id => {
        if (selected?.id === id) refreshDetails().catch(issue => api.showError(error, issue)); scheduleRefresh();
    });
    client.connection.on('MessageReceived', message => {
        if (selected?.id === message.conversationId) {
            transcript.add([message]); selected.status = message.fromStaff ? 'replied' : 'waiting'; controls(); markRead();
        }
        scheduleRefresh();
    });
    const applyFilter = () => { loadedPages = 1; ++inboxVersion; scheduleRefresh(); };
    search.addEventListener('input', applyFilter); filter.addEventListener('change', applyFilter);
    more.addEventListener('click', async () => { more.disabled = true; loadedPages++; await refreshInbox(); more.disabled = false; });
    older.addEventListener('click', async () => {
        older.disabled = true;
        try { await loadHistory(transcript.firstId); } catch (issue) { api.showError(error, issue); }
        finally { older.disabled = false; }
    });
    resolve.addEventListener('click', async () => {
        if (!selected || !connected || resolving || sending) return;
        const id = selected.id, value = selected.status !== 'resolved'; resolving = true; controls(); error.hidden = true;
        try { await client.connection.invoke('SetResolved', id, value); if (selected?.id === id) await refreshDetails(); await refreshInbox(); }
        catch (issue) { if (selected?.id === id) api.showError(error, issue); }
        finally { resolving = false; controls(); }
    });
    api.wireCompose(form, async () => {
        if (!connected || !selected || input.disabled || sending) return;
        const id = selected.id, text = input.value.trim();
        if (!text) { input.setCustomValidity('Vui lòng nhập tin nhắn.'); input.reportValidity(); return; }
        if (attempts.get(id)?.text !== text) attempts.set(id, { id: crypto.randomUUID(), text });
        const attempt = attempts.get(id); sending = true; error.hidden = true; controls();
        try {
            const message = await client.connection.invoke('SendStaffMessage', id, attempt.id, text);
            if (selected?.id === id) {
                transcript.add([message]);
                if (input.value.trim() === text) { input.value = ''; input.dispatchEvent(new Event('input')); }
                markRead(); await refreshDetails();
            }
            if (drafts.get(id)?.trim() === text) drafts.delete(id); attempts.delete(id);
        } catch (issue) { if (selected?.id === id) api.showError(error, issue); }
        finally { sending = false; controls(); }
    });
    input.addEventListener('input', () => input.setCustomValidity(''));
    document.addEventListener('visibilitychange', () => { if (!document.hidden) { refreshInbox(); markRead(); } });
    client.start();
})();
