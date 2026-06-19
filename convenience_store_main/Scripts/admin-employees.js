// admin-employees.js

// ==========================
// Xử lý Modal Sửa nhân viên
// ==========================
function openEditModal(id, code, full_name, phone, email, hire_date, actived) {
    document.getElementById("editEmployeeId").value = id;
    document.getElementById("editCode").value = code;
    document.getElementById("editName").value = full_name;
    document.getElementById("editPhone").value = phone;
    document.getElementById("editEmail").value = email;

    // Nếu hire_date là chuỗi trống hoặc null thì để trống input
    if (hire_date && hire_date !== "") {
        // Chuyển sang định dạng yyyy-MM-dd để input type=date hiểu
        const dateObj = new Date(hire_date);
        const year = dateObj.getFullYear();
        const month = ("0" + (dateObj.getMonth() + 1)).slice(-2);
        const day = ("0" + dateObj.getDate()).slice(-2);
        document.getElementById("editHireDate").value = `${year}-${month}-${day}`;
    } else {
        document.getElementById("editHireDate").value = "";
    }

    document.getElementById("editActived").value = actived.toString();

    document.getElementById("editModal").style.display = "block";
}

function closeEditModal() {
    document.getElementById("editModal").style.display = "none";
}

// ==========================
// Xử lý Modal Xóa nhân viên
// ==========================
function openDeleteModal(id, full_name) {
    document.getElementById("deleteEmployeeId").value = id;
    document.getElementById("deleteModalText").innerText = `Bạn có chắc chắn muốn xóa nhân viên "${full_name}" không?`;
    document.getElementById("deleteModal").style.display = "block";
}

function closeDeleteModal() {
    document.getElementById("deleteModal").style.display = "none";
}

// ==========================
// Tìm kiếm nhanh trong bảng
// ==========================
document.getElementById("searchInput").addEventListener("keyup", function () {
    const filter = this.value.toLowerCase();
    const table = document.getElementById("employeesTable");
    const tr = table.getElementsByTagName("tr");

    for (let i = 1; i < tr.length; i++) { // bắt đầu từ 1 để bỏ qua header
        const tdCode = tr[i].dataset.code?.toLowerCase() || "";
        const tdName = tr[i].dataset.name?.toLowerCase() || "";
        const tdPhone = tr[i].dataset.phone?.toLowerCase() || "";

        if (tdCode.includes(filter) || tdName.includes(filter) || tdPhone.includes(filter)) {
            tr[i].style.display = "";
        } else {
            tr[i].style.display = "none";
        }
    }
});
