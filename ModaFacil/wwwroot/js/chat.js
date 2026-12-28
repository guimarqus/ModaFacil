(() => {
    const form = document.querySelector("#messageForm");
    const list = document.querySelector("#messageList");
    if (!form || !list || !window.signalR) return;

    const status = document.querySelector("#chatStatus");
    const button = document.querySelector("#sendMessage");
    const body = form.querySelector("textarea");
    const conversationId = form.dataset.conversationId;
    const currentUserId = list.dataset.currentUser;
    const isAdmin = list.dataset.admin === "True" || list.dataset.admin === "true";
    const draftKey = `chat-draft:${conversationId}`;
    try {
        body.value = sessionStorage.getItem(draftKey) || body.value;
        sessionStorage.removeItem(draftKey);
    } catch { /* Private browsing may disable session storage. */ }

    const addMessage = message => {
        if (list.querySelector(`[data-message-id="${message.id}"]`)) return;
        const item = document.createElement("li");
        item.dataset.messageId = message.id;
        document.querySelector("#emptyMessageList")?.remove();
        const mine = message.senderUserId === currentUserId;
        item.className = `rounded border p-2 ${mine ? "border-stone-400 bg-stone-100" : "border-stone-200 bg-white"}`;
        const meta = document.createElement("div");
        meta.className = "text-xs text-stone-500";
        meta.textContent = `${mine ? "Você" : (isAdmin ? "Cliente" : "Equipe")} · ${new Date(message.createdAtUtc).toLocaleString("pt-BR")}`;
        const text = document.createElement("p");
        text.className = "whitespace-pre-line";
        text.textContent = message.body;
        item.append(meta, text);
        list.append(item);
        item.scrollIntoView({ block: "nearest" });
    };

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/chat")
        .withAutomaticReconnect()
        .build();
    connection.on("ReceiveMessage", addMessage);
    connection.onreconnected(() => {
        try { sessionStorage.setItem(draftKey, body.value); } catch { /* Reload still restores persisted messages. */ }
        window.location.reload();
    });
    connection.onclose(() => { status.textContent = "Chat desconectado. Atualize a página para reconectar."; });

    connection.start()
        .then(() => connection.invoke("JoinConversation", conversationId))
        .then(() => { status.textContent = "Conectado"; })
        .catch(() => { status.textContent = "Chat indisponível. Você ainda pode enviar a mensagem pelo formulário."; });

    form.addEventListener("submit", async event => {
        if (connection.state !== signalR.HubConnectionState.Connected) return;
        event.preventDefault();
        const value = body.value.trim();
        if (!value) return;
        button.disabled = true;
        try {
            await connection.invoke("SendMessage", conversationId, value);
            body.value = "";
        } catch {
            status.textContent = "Não foi possível enviar. Tente novamente.";
        } finally {
            button.disabled = false;
        }
    });
})();
