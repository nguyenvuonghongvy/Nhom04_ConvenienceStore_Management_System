
const searchInput = document.getElementById("searchInput");
const categoryFilter = document.getElementById("categoryFilter");

function filterProducts() {
    const searchValue = searchInput.value.toLowerCase();
    const categoryValue = categoryFilter.value.toLowerCase();

    const products = document.querySelectorAll(".product-card");

    products.forEach(p => {
        const name = p.dataset.name.toLowerCase();
        const code = p.dataset.code.toLowerCase();
        const category = p.dataset.category.toLowerCase();

        const matchSearch = name.includes(searchValue) || code.includes(searchValue);
        const matchCategory = categoryValue === "" || category.includes(categoryValue);

        if (matchSearch && matchCategory) {
            p.style.display = "block";
        } else {
            p.style.display = "none";
        }
    });
}

searchInput.addEventListener("input", filterProducts);
categoryFilter.addEventListener("change", filterProducts);
