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
        const nearBottom = list.scrollHeight - list.scrollTop - list.clientHeight < 80;
        const item = document.createElement("li");
        item.dataset.messageId = message.id;
        document.querySelector("#emptyMessageList")?.remove();
        const mine = message.senderUserId === currentUserId;
        item.className = `max-w-[90%] rounded-lg px-4 py-3 [overflow-wrap:anywhere] ${mine ? "self-end bg-[#722F45] text-white" : "self-start bg-[#FAF8F6] text-[#252225]"}`;
        const meta = document.createElement("div");
        meta.className = "mb-1 text-sm opacity-80";
        meta.textContent = `${mine ? "Você" : (isAdmin ? "Cliente" : "Equipe")} · ${new Date(message.createdAtUtc).toLocaleString("pt-BR", { timeZone: "UTC" })} UTC`;
        const text = document.createElement("p");
        text.className = "whitespace-pre-line leading-relaxed";
        text.textContent = message.body;
        item.append(meta, text);
        list.append(item);
        if (mine || nearBottom) list.scrollTop = list.scrollHeight;
    };

    list.scrollTop = list.scrollHeight;

    const connection = new signalR.HubConnectionBuilder()
        .withUrl("/hubs/chat")
        .withAutomaticReconnect()
        .build();
    connection.on("ReceiveMessage", addMessage);
    connection.onreconnecting(() => { status.textContent = "Reconectando ao chat…"; });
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
        button.textContent = "Enviando…";
        try {
            await connection.invoke("SendMessage", conversationId, value);
            body.value = "";
            status.textContent = "Mensagem enviada";
        } catch {
            status.textContent = "Não foi possível enviar. Tente novamente.";
        } finally {
            button.disabled = false;
            button.textContent = "Enviar mensagem";
        }
    });
})();
