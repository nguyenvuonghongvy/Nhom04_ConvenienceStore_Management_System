function openDeleteModal(productId) {
    document.getElementById("deleteProductId").value = productId;
    document.getElementById("deleteModal").style.display = "flex";
}

function closeDeleteModal() {
    document.getElementById("deleteModal").style.display = "none";
}

function openClearModal() {
    document.getElementById("clearModal").style.display = "flex";
}

function closeClearModal() {
    document.getElementById("clearModal").style.display = "none";
}

window.onclick = function (e) {
    if (e.target.classList.contains("modal-delete")) {
        e.target.style.display = "none";
    }
}

