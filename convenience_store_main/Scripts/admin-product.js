// --- Tìm kiếm sản phẩm ---
document.addEventListener("DOMContentLoaded", function () {
    const searchInput = document.getElementById("searchInput");

    searchInput.addEventListener("input", function () {
        const value = this.value.toLowerCase();
        const rows = document.querySelectorAll("table tbody tr");

        rows.forEach(row => {
            // bỏ qua dòng "Chưa có sản phẩm nào"
            if (row.querySelector("td[colspan]")) return;

            const code = row.cells[2].innerText.toLowerCase(); // Mã sản phẩm
            const name = row.cells[4].innerText.toLowerCase(); // Tên sản phẩm

            if (name.includes(value) || code.includes(value)) {
                row.style.display = "";
            } else {
                row.style.display = "none";
            }
        });
    });
});


// --- Delete ---
function openDeleteModal(id, tag) {
    document.getElementById("deleteProductId").value = id;
    document.getElementById("deleteModalText").innerText = `Bạn có chắc chắn muốn xóa sản phẩm "${tag}" không?`;
    document.getElementById("deleteModal").style.display = "flex";
}
function closeDeleteModal() {
    document.getElementById("deleteModal").style.display = "none";
}

// --- Edit ---
function openEditModal(id, tag, brand, sale_price, cost_price, code_product, descriptions) {
    document.getElementById("editProductId").value = id;
    document.getElementById("editTag").value = tag;
    document.getElementById("editBrand").value = brand;
    document.getElementById("editSalePrice").value = sale_price;
    document.getElementById("editCostPrice").value = cost_price;
    document.getElementById("editDescriptions").value = descriptions;

    document.getElementById("editModal").style.display = "flex";
}
function closeEditModal() {
    document.getElementById("editModal").style.display = "none";
}

// Click ra ngoài modal để đóng
window.onclick = function (event) {
    var deleteModal = document.getElementById("deleteModal");
    var editModal = document.getElementById("editModal");
    if (event.target === deleteModal) closeDeleteModal();
    if (event.target === editModal) closeEditModal();
};
