function toggleMenu(submenuId, arrowId) {
    const menu = document.getElementById(submenuId);
    const arrow = document.getElementById(arrowId);
    if (menu.style.display === "block") {
        menu.style.display = "none";
        arrow.classList.remove("open");
    } else {
        menu.style.display = "block";
        arrow.classList.add("open");
    }
}