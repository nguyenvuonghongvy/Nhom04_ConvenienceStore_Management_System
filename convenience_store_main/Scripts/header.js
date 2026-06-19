function updateCartCount() {
    $.getJSON('@Url.Action("GetCartCount", "Cart")', function (data) {
        $('#cartCountBadge').text(data.count);
    });
}

$(document).ready(function () {
    updateCartCount(); // Load lần đầu

    // Nếu bạn dùng nút "Thêm vào giỏ" với Ajax, gọi updateCartCount() sau khi thêm
    $('.btn-add-to-cart').click(function (e) {
        e.preventDefault();
        var productId = $(this).data('id');

        $.post('@Url.Action("AddToCart", "Cart")', { id: productId }, function (res) {
            updateCartCount(); // Cập nhật số lượng giỏ hàng
            alert('Đã thêm vào giỏ!');
        });
    });
});

