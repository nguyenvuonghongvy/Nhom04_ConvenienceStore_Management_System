function sendMsg() {
    var input = document.getElementById("userMsg");
    var msg = input.value.trim();
    if (!msg) return;

    var box = document.getElementById("chatBox");

    // 1. Hiện tin nhắn User
    box.innerHTML += `<div class="message user">${escapeHtml(msg)}</div>`;
    input.value = "";
    scrollToBottom();

    // 2. Hiện loading
    var loadingId = "load_" + Date.now();
    box.innerHTML += `<div id="${loadingId}" class="message bot"><i class="bi bi-three-dots"></i> Đang soạn tin...</div>`;
    scrollToBottom();

    // 3. Gọi API
    fetch('@Url.Action("AskChef", "AI")', {
        method: 'POST',
        headers: { 'Content-Type': 'application/x-www-form-urlencoded' },
        body: 'message=' + encodeURIComponent(msg)
    })
        .then(res => res.json())
        .then(data => {
            var loadDiv = document.getElementById(loadingId);
            if (loadDiv) loadDiv.remove();

            var answer = data.success ? data.answer.replace(/\n/g, "<br>") : "Mất kết nối server.";

            var botDiv = document.createElement("div");
            botDiv.className = "message bot";
            botDiv.innerHTML = answer;
            box.appendChild(botDiv);

            scrollToBottom();
        })
        .catch(err => {
            var loadDiv = document.getElementById(loadingId);
            if (loadDiv) loadDiv.remove();
            box.innerHTML += `<div class="message bot" style="color:red">Lỗi kết nối mạng.</div>`;
        });
}

function scrollToBottom() {
    var box = document.getElementById("chatBox");
    box.scrollTop = box.scrollHeight;
}

function escapeHtml(text) {
    return text.replace(/&/g, "&amp;").replace(/</g, "&lt;").replace(/>/g, "&gt;").replace(/"/g, "&quot;").replace(/'/g, "&#039;");
}

document.getElementById("userMsg").addEventListener("keypress", function (e) {
    if (e.key === "Enter") sendMsg();
});
