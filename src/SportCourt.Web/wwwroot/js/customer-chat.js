(() => {
    const root = document.querySelector('[data-customer-chat]');
    if (!root) return;
    const api = window.SportCourtChat, q = selector => root.querySelector(selector);
    const launcher = q('.sc-chat-launcher'), panel = q('.sc-chat-panel'), status = q('[data-chat-status]');
    const badge = q('[data-chat-unread]'), older = q('[data-chat-older]'), error = q('[data-chat-error]');
    const form = q('[data-chat-form]'), input = q('[data-chat-input]'), send = q('[data-chat-send]');
    const contact = q('[data-chat-contact]'), name = q('[data-contact-name]'), phone = q('[data-contact-phone]');
    const contactError = q('[data-contact-error]'), contactSubmit = q('[data-contact-submit]'), cancel = q('[data-contact-cancel]');
    const phoneError = q('[data-phone-error]');
    let lastPhoneValue = '';
    const thread = q('[data-customer-thread]'), resolved = q('[data-chat-resolved]');
    const transcript = new api.Transcript(q('[data-chat-log]'), false);
    let client = null, starting = null, connected = false, sending = false, pending = null, current = null;
    let unread = 0, lastRead = 0, historyVersion = 0, sessionVersion = 0, editing = false, restoredDraft = false;
    const hasContact = () => Boolean(current?.name && current?.phone);
    const layout = () => root.dispatchEvent(new Event('chat:layout'));
    function saveDraft() {
        if (!current) return;
        try {
            const key = 'sportcourt.chat.draft.' + current.conversationId;
            if (!input.value) sessionStorage.removeItem(key);
            else sessionStorage.setItem(key, JSON.stringify({ text: input.value, attempt: pending, expires: Date.now() + 86400000 }));
        } catch { /* Chat works when browser storage is disabled. */ }
    }
    function restoreDraft() {
        if (restoredDraft || !current) return;
        restoredDraft = true;
        try {
            const saved = JSON.parse(sessionStorage.getItem('sportcourt.chat.draft.' + current.conversationId));
            if (saved?.expires > Date.now() && typeof saved.text === 'string' && saved.text.length <= 1000) {
                input.value = saved.text;
                if (saved.attempt?.text === saved.text.trim() && /^[a-f0-9-]{36}$/i.test(saved.attempt.id)) pending = saved.attempt;
                input.dispatchEvent(new Event('input'));
            }
        } catch { /* Invalid drafts are ignored. */ }
    }
    function setUnread(value) {
        const announcement = q('[data-chat-announcement]');
        const text = value > 0 ? 'Bạn có ' + value + ' tin nhắn chưa đọc.' : '';
        if (announcement.textContent !== text) announcement.textContent = text;
        unread = value; badge.textContent = value > 99 ? '99+' : String(value); badge.hidden = value === 0;
    }
    function showContact(value) {
        editing = value; contact.hidden = !value; thread.hidden = value; cancel.hidden = !hasContact();
        if (value) { name.value = current?.name ?? ''; phone.value = current?.phone ?? ''; lastPhoneValue = phone.value; }
        layout();
    }
    function applySession(state) {
        if (current && current.conversationId !== state.conversationId) { location.reload(); return; }
        current = state; setUnread(state.unreadCount); resolved.hidden = !state.isResolved;
        q('[data-contact-summary]').textContent = state.name ? state.name + ' · ' + state.phone : '';
        if (!hasContact()) showContact(true);
        else if (!editing) showContact(false);
        restoreDraft();
    }
    async function refreshSession() {
        const version = ++sessionVersion, state = await api.getJson(root.dataset.sessionUrl);
        if (version === sessionVersion) applySession(state);
    }
    async function markRead() {
        if (!connected || panel.hidden || document.hidden || editing || transcript.lastId <= lastRead) return;
        const seen = transcript.lastId;
        try {
            await client.connection.invoke('ReadMine', seen);
            lastRead = Math.max(lastRead, seen);
            // Refresh from SQL, so a new unseen reply is never cleared by an older acknowledgement.
            await refreshSession();
        } catch { /* Focus/reconnect retries read tracking. */ }
    }
    async function loadHistory(beforeId = null) {
        const version = ++historyVersion, url = new URL(root.dataset.historyUrl, location.origin);
        if (beforeId) url.searchParams.set('beforeId', beforeId);
        const page = await api.getJson(url);
        if (version !== historyVersion) return;
        older.hidden = !page.hasOlder; transcript.add(page.messages, Boolean(beforeId));
        if (!page.messages.length && !transcript.lastId)
            transcript.empty('Bạn cần tư vấn sân hoặc giờ chơi?\nGửi câu hỏi để SportCourt hỗ trợ bạn.');
    }
    function acknowledge(message) {
        if (!message.fromStaff && pending?.id === message.clientMessageId) {
            if (input.value.trim() === pending.text) { input.value = ''; input.dispatchEvent(new Event('input')); }
            pending = null; saveDraft();
        }
    }
    async function connect() {
        if (client) return;
        client = api.makeConnection(root.dataset.hubUrl, async connection => {
            await connection.invoke('WatchMine'); transcript.empty('Đang tải tin nhắn…');
            await loadHistory(); await refreshSession(); error.hidden = true;
        }, (value, message) => {
            connected = value; send.disabled = !value || sending || !hasContact(); status.textContent = message;
            if (value) markRead();
        });
        client.connection.on('MessageReceived', message => {
            const isNew = !transcript.messages.has(message.id); transcript.add([message]); acknowledge(message);
            if (isNew && current) { current.isResolved = false; resolved.hidden = true; }
            if (message.fromStaff && isNew && (panel.hidden || document.hidden || editing)) setUnread(unread + 1);
            markRead();
        });
        client.connection.on('GuestReadChanged', () => refreshSession().catch(() => {}));
        client.connection.on('ConversationChanged', () => refreshSession().catch(issue => api.showError(error, issue)));
        await client.start();
    }
    function ensureStarted() {
        if (!starting) starting = (async () => {
            await refreshSession();
            if (hasContact()) { editing = false; showContact(false); await connect(); }
            else status.textContent = 'Cho chúng tôi biết cách xưng hô với bạn.';
        })().catch(issue => { api.showError(contactError, issue); starting = null; });
        return starting;
    }
    function open() {
        panel.hidden = false; root.classList.add('is-open'); launcher.setAttribute('aria-expanded', 'true'); layout();
        ensureStarted().then(() => { if (!panel.hidden) (editing ? name : input).focus(); }); markRead();
    }
    function close() {
        panel.hidden = true; root.classList.remove('is-open'); launcher.setAttribute('aria-expanded', 'false'); launcher.focus();
    }
    launcher.addEventListener('click', () => panel.hidden ? open() : close());
    q('.chat-close').addEventListener('click', close);
    panel.addEventListener('keydown', event => { if (event.key === 'Escape') { event.preventDefault(); close(); } });
    q('[data-edit-contact]').addEventListener('click', () => { showContact(true); contactError.hidden = true; name.focus(); });
    cancel.addEventListener('click', () => { showContact(false); input.focus(); markRead(); });
    name.addEventListener('input', () => name.setCustomValidity(''));
    function phoneMessage(value) {
        if (!value) return 'Vui lòng nhập số điện thoại.';
        if (!/^[0-9]+$/.test(value)) return 'Chỉ được nhập chữ số từ 0 đến 9.';
        if (value.length !== 10) return 'Số điện thoại phải gồm đúng 10 chữ số.';
        return /^0[35789][0-9]{8}$/.test(value) ? '' : 'Số di động Việt Nam phải bắt đầu bằng 03, 05, 07, 08 hoặc 09.';
    }
    function showPhoneError(message) {
        phoneError.textContent = message; phoneError.hidden = !message;
    }
    function allowPhoneInsertion(text) {
        const start = phone.selectionStart ?? phone.value.length, end = phone.selectionEnd ?? start;
        const value = phone.value.slice(0, start) + text + phone.value.slice(end);
        if (!/^[0-9]*$/.test(text)) { showPhoneError('Chỉ nhập chữ số, không dùng +84, khoảng trắng hoặc dấu phân cách.'); return false; }
        if (value.length > 10) { showPhoneError('Chỉ được nhập tối đa 10 chữ số. Nội dung vừa nhập chưa được thêm.'); return false; }
        return true;
    }
    phone.addEventListener('beforeinput', event => {
        if (event.inputType === 'insertText' && event.data && !allowPhoneInsertion(event.data)) event.preventDefault();
    });
    phone.addEventListener('paste', event => {
        const text = event.clipboardData?.getData('text');
        if (text != null && !allowPhoneInsertion(text)) event.preventDefault();
    });
    phone.addEventListener('drop', event => {
        const text = event.dataTransfer?.getData('text');
        if (text != null && !allowPhoneInsertion(text)) event.preventDefault();
    });
    phone.addEventListener('input', () => {
        phone.setCustomValidity('');
        if (!/^[0-9]{0,10}$/.test(phone.value)) {
            phone.value = lastPhoneValue; showPhoneError('Chỉ nhập tối đa 10 chữ số; nội dung không hợp lệ chưa được thêm.');
            return;
        }
        lastPhoneValue = phone.value;
        const wrongPrefix = phone.value.length >= 2 && !/^0[35789]/.test(phone.value);
        const message = wrongPrefix ? 'Số di động Việt Nam phải bắt đầu bằng 03, 05, 07, 08 hoặc 09.' : '';
        phone.setCustomValidity(message); showPhoneError(message);
    });
    phone.addEventListener('invalid', () => {
        const message = phoneMessage(phone.value); phone.setCustomValidity(message); showPhoneError(message);
    });
    phone.addEventListener('blur', () => {
        if (phone.value) { const message = phoneMessage(phone.value); phone.setCustomValidity(message); showPhoneError(message); }
    });
    contact.addEventListener('submit', async event => {
        event.preventDefault();
        const cleanName = name.value.trim().normalize('NFC').replace(/\s+/g, ' ');
        const cleanPhone = phone.value;
        name.setCustomValidity(cleanName.length >= 2 && cleanName.length <= 120 && /^\p{L}[\p{L}\p{M} .'-]*$/u.test(cleanName) ? '' : 'Họ tên cần từ 2–120 ký tự, không chứa số hoặc ký tự đặc biệt.');
        const phoneIssue = phoneMessage(cleanPhone);
        phone.setCustomValidity(phoneIssue); showPhoneError(phoneIssue);
        if (!contact.reportValidity()) return;
        contactSubmit.disabled = true; contactError.hidden = true;
        try {
            if (!current) await refreshSession();
            const state = await api.postForm(root.dataset.startUrl, contact);
            editing = false; applySession(state); await connect(); input.focus();
        } catch (issue) { api.showError(contactError, issue); }
        finally { contactSubmit.disabled = false; }
    });
    older.addEventListener('click', async () => {
        older.disabled = true;
        try { await loadHistory(transcript.firstId); } catch (issue) { api.showError(error, issue); }
        finally { older.disabled = false; }
    });
    api.wireCompose(form, async () => {
        if (!connected || sending || !hasContact() || editing) return;
        const text = input.value.trim();
        if (!text) { input.setCustomValidity('Vui lòng nhập tin nhắn.'); input.reportValidity(); return; }
        if (!pending || pending.text !== text) pending = { id: crypto.randomUUID(), text };
        const attempt = pending; saveDraft(); sending = true; send.disabled = true; error.hidden = true;
        try {
            const message = await client.connection.invoke('SendGuestMessage', attempt.id, attempt.text);
            transcript.add([message]); acknowledge(message); markRead();
        } catch (issue) {
            if (![...transcript.messages.values()].some(message => message.clientMessageId === attempt.id)) api.showError(error, issue);
        } finally { sending = false; send.disabled = !connected; }
    });
    input.addEventListener('input', () => { input.setCustomValidity(''); saveDraft(); });
    document.addEventListener('visibilitychange', () => { if (!document.hidden && client) { refreshSession().catch(() => {}); markRead(); } });
    if (root.dataset.resume === 'true') ensureStarted();
})();
