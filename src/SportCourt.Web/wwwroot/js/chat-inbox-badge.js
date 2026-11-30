(() => {
    const badge = document.querySelector('[data-chat-inbox-unread]');
    if (!badge || document.querySelector('[data-staff-chat]')) return;
    const api = window.SportCourtChat;
    let timer;
    async function update() {
        try {
            const inbox = await api.getJson(badge.dataset.inboxUrl);
            badge.textContent = inbox.unreadCount > 99 ? '99+' : String(inbox.unreadCount);
            badge.hidden = inbox.unreadCount === 0;
        } catch { /* Keep navigation usable while disconnected. */ }
    }
    const client = api.makeConnection(badge.dataset.hubUrl, async connection => {
        await connection.invoke('WatchInbox'); await update();
    }, () => {});
    client.connection.on('InboxChanged', () => {
        clearTimeout(timer); timer = setTimeout(update, 150);
    });
    client.start();
})();
