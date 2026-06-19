// admin-users.js

// ========================
// Modal Sửa tài khoản
// ========================
function openEditModal(id, username, email, actived) {
    document.getElementById("editUserId").value = id;
    document.getElementById("editUsername").value = username;
    document.getElementById("editEmail").value = email;
    document.getElementById("editActived").value = actived.toString();

    document.getElementById("editModal").style.display = "block";
}

function closeEditModal() {
    document.getElementById("editModal").style.display = "none";
}

// ========================
// Modal Xóa tài khoản
// ========================
function openDeleteModal(id, username) {
    document.getElementById("deleteUserId").value = id;
    document.getElementById("deleteModalText").innerText = `Bạn có chắc chắn muốn xóa tài khoản "${username}" không?`;
    document.getElementById("deleteModal").style.display = "block";
}

function closeDeleteModal() {
    document.getElementById("deleteModal").style.display = "none";
}

// ========================
// Tìm kiếm nhanh
// ========================
document.getElementById("searchInput").addEventListener("keyup", function () {
    let filter = this.value.toLowerCase();
    let rows = document.querySelectorAll("#usersTable tbody tr.user-row");

    rows.forEach(row => {
        let username = row.dataset.username.toLowerCase();
        let email = row.dataset.email.toLowerCase();
        let role = row.dataset.role.toLowerCase();

        if (username.includes(filter) || email.includes(filter) || role.includes(filter)) {
            row.style.display = "";
        } else {
            row.style.display = "none";
        }
    });
});
