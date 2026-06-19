// --- Search client-side ---
const searchInput = document.getElementById("searchInput");
searchInput.addEventListener("input", function () {
    const value = this.value.toLowerCase();
    const rows = document.querySelectorAll(".customer-row");
    rows.forEach(row => {
        const code = row.dataset.code.toLowerCase();
        const name = row.dataset.name.toLowerCase();
        const phone = row.dataset.phone.toLowerCase();
        if (code.includes(value) || name.includes(value) || phone.includes(value)) {
            row.style.display = "";
        } else {
            row.style.display = "none";
        }
    });
});

// --- Delete ---
function openDeleteModal(id, name) {
    document.getElementById("deleteCustomerId").value = id;
    document.getElementById("deleteModalText").innerText = `Bạn có chắc chắn muốn xóa khách hàng "${name}" không?`;
    document.getElementById("deleteModal").style.display = "flex";
}
function closeDeleteModal() {
    document.getElementById("deleteModal").style.display = "none";
}

// --- Edit ---
function openEditModal(id, code, name, phone, email, address, points, tier, actived) {
    document.getElementById("editCustomerId").value = id;
    document.getElementById("editCode").value = code;
    document.getElementById("editName").value = name;
    document.getElementById("editPhone").value = phone;
    document.getElementById("editEmail").value = email;
    document.getElementById("editAddress").value = address;
    document.getElementById("editPoints").value = points;
    document.getElementById("editTier").value = tier;
    document.getElementById("editActived").value = actived.toString();

    document.getElementById("editModal").style.display = "flex";
}
function closeEditModal() {
    document.getElementById("editModal").style.display = "none";
}

// --- Click ra ngoài modal để đóng ---
window.onclick = function (event) {
    var deleteModal = document.getElementById("deleteModal");
    var editModal = document.getElementById("editModal");
    if (event.target === deleteModal) closeDeleteModal();
    if (event.target === editModal) closeEditModal();
};