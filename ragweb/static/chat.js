function initChat(botId) {
  const socket = io();
  const messages = document.getElementById("messages");
  const input = document.getElementById("input-msg");
  const sendBtn = document.getElementById("btn-send");

  // Persist clientId in sessionStorage so history is maintained within a tab
  let clientId = sessionStorage.getItem("rag_client_id") || null;

  // Enable send button once connected
  socket.on("connect", () => { sendBtn.disabled = false; });
  socket.on("disconnect", () => { sendBtn.disabled = true; });

  function appendMsg(text, role) {
    const div = document.createElement("div");
    div.className = "msg msg-" + role;
    div.textContent = text;
    messages.appendChild(div);
    messages.scrollTop = messages.scrollHeight;
    return div;
  }

  function send() {
    const text = input.value.trim();
    if (!text) return;

    appendMsg(text, "user");
    input.value = "";
    input.style.height = "auto";
    sendBtn.disabled = true;

    const thinking = document.createElement("div");
    thinking.className = "thinking";
    thinking.textContent = "Thinking…";
    messages.appendChild(thinking);
    messages.scrollTop = messages.scrollHeight;

    socket.emit("message", {
      bot_id: botId,
      message: text,
      client_id: clientId
    });

    socket.once("response", (data) => {
      thinking.remove();
      sendBtn.disabled = false;
      if (data.error) {
        appendMsg("Error: " + data.error, "system");
      } else {
        appendMsg(data.message, "bot");
        if (data.clientId && !clientId) {
          clientId = data.clientId;
          sessionStorage.setItem("rag_client_id", clientId);
        }
      }
    });
  }

  sendBtn.addEventListener("click", send);

  input.addEventListener("keydown", (e) => {
    if (e.key === "Enter" && !e.shiftKey) {
      e.preventDefault();
      send();
    }
  });

  // Auto-resize textarea
  input.addEventListener("input", () => {
    input.style.height = "auto";
    input.style.height = Math.min(input.scrollHeight, 120) + "px";
  });
}
