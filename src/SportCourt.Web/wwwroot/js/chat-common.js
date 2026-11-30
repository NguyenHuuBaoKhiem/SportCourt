(() => {
    const formatTime = value => new Intl.DateTimeFormat('vi-VN', {
        day: '2-digit', month: '2-digit', hour: '2-digit', minute: '2-digit',
        timeZone: 'Asia/Ho_Chi_Minh'
    }).format(new Date(value));

    async function getJson(url) {
        const response = await fetch(url, { cache: 'no-store', headers: { Accept: 'application/json' } });
        if (response.redirected || response.status === 401 || response.status === 403)
            throw new Error('Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.');
        if (!response.ok) throw new Error('Chưa tải được tin nhắn. Vui lòng thử lại.');
        return response.json();
    }

    async function postForm(url, form) {
        const response = await fetch(url, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' } });
        const payload = await response.json().catch(() => null);
        if (!response.ok) throw new Error(payload?.message ?? 'Chưa lưu được thông tin. Vui lòng tải lại trang rồi thử lại.');
        return payload;
    }

    function makeConnection(url, onReady, onState) {
        const connection = new signalR.HubConnectionBuilder().withUrl(url)
            .withAutomaticReconnect([0, 2000, 5000, 10000]).build();
        let timer = null;
        let working = false;
        let stopped = false;
        async function ready() {
            await onReady(connection);
            onState(true, 'Đã kết nối');
        }
        function retry() {
            clearTimeout(timer);
            if (!stopped) timer = setTimeout(start, 5000);
        }
        async function start() {
            if (working || stopped) return;
            working = true;
            onState(false, 'Đang kết nối…');
            try {
                if (connection.state === signalR.HubConnectionState.Disconnected) await connection.start();
                if (connection.state === signalR.HubConnectionState.Connected) await ready();
            } catch {
                onState(false, 'Chưa kết nối được. Đang thử lại…');
                retry();
            } finally { working = false; }
        }
        connection.onreconnecting(() => onState(false, 'Mất kết nối. Đang kết nối lại…'));
        connection.onreconnected(() => ready().catch(() => {
            onState(false, 'Chưa tải lại được hội thoại. Đang thử lại…'); retry();
        }));
        connection.onclose(() => {
            onState(false, 'Mất kết nối. Đang kết nối lại…'); retry();
        });
        window.addEventListener('pagehide', () => {
            stopped = true; clearTimeout(timer); connection.stop();
        });
        window.addEventListener('pageshow', event => {
            if (event.persisted) { stopped = false; start(); }
        });
        return { connection, start };
    }

    class Transcript {
        constructor(log, ownStaff) {
            this.log = log;
            this.ownStaff = ownStaff;
            this.messages = new Map();
            this.hasOlder = false;
            this.empty('Gửi tin nhắn để bắt đầu trò chuyện.');
        }
        empty(value) {
            this.messages.clear();
            const message = document.createElement('li');
            message.className = 'chat-empty';
            message.textContent = value;
            this.log.replaceChildren(message);
        }
        add(messages, older = false) {
            const oldHeight = this.log.scrollHeight;
            const oldTop = this.log.scrollTop;
            const atBottom = oldHeight - oldTop - this.log.clientHeight < 80;
            for (const message of messages) this.messages.set(message.id, message);
            if (!this.messages.size) return;
            const items = [...this.messages.values()].sort((left, right) => left.id - right.id).map(message => {
                const item = document.createElement('li');
                item.className = 'chat-message' + (message.fromStaff === this.ownStaff ? ' is-own' : '');
                const sender = document.createElement('strong');
                sender.textContent = message.fromStaff ? message.senderName : (this.ownStaff ? 'Khách hàng' : 'Bạn');
                const body = document.createElement('p');
                body.textContent = message.content;
                const time = document.createElement('time');
                time.dateTime = message.sentAt;
                time.textContent = formatTime(message.sentAt);
                item.append(sender, body, time);
                return item;
            });
            this.log.replaceChildren(...items);
            if (older) this.log.scrollTop = oldTop + this.log.scrollHeight - oldHeight;
            else if (atBottom || messages.some(message => message.fromStaff === this.ownStaff))
                this.log.scrollTop = this.log.scrollHeight;
        }
        get firstId() { return Math.min(...this.messages.keys()); }
        get lastId() { return this.messages.size ? Math.max(...this.messages.keys()) : 0; }
    }

    function wireCompose(form, submit) {
        const input = form.querySelector('[data-chat-input]');
        const count = form.querySelector('[data-chat-count]');
        input.addEventListener('input', () => { count.textContent = input.value.length + '/1000'; });
        input.addEventListener('keydown', event => {
            if (event.key === 'Enter' && !event.shiftKey && !event.isComposing) {
                event.preventDefault(); form.requestSubmit();
            }
        });
        form.addEventListener('submit', event => {
            event.preventDefault();
            if (form.reportValidity()) submit();
        });
    }

    function showError(element, error) {
        element.textContent = String(error?.message ?? error)
            .replace(/^.*HubException: /, '').replace(/^An unexpected error occurred invoking.*?\. /, '');
        element.hidden = false;
    }

    window.SportCourtChat = { getJson, postForm, makeConnection, Transcript, wireCompose, showError, formatTime };
})();
