document.getElementById('paymentSelect').addEventListener('change', function () {
    var qrContainer = document.getElementById('qrContainer');

    if (this.value === 'Online') {
        qrContainer.style.display = 'block';
    } else {
        qrContainer.style.display = 'none';
    }
});
