// Seat map: keeps the summary (chosen seats, total) in step with the checkboxes and enforces the seat limit.
(function () {
    const form = document.getElementById("booking");
    if (!form) return;

    const price = parseFloat(form.dataset.price || "0");
    const currency = form.dataset.currency || "";
    const max = parseInt(form.dataset.max || "10", 10);
    const seatsText = form.querySelector("[data-summary-seats]");
    const totalText = form.querySelector("[data-summary-total]");
    const buttons = form.querySelectorAll("[data-needs-seat]");
    const boxes = Array.from(form.querySelectorAll('input[name="Seats"]'));
    // Seats the server disabled (taken, or the visitor is not signed in) stay disabled.
    const selectable = boxes.filter(box => !box.disabled);
    const money = new Intl.NumberFormat("tr-TR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });

    function update() {
        const picked = boxes.filter(box => box.checked);
        seatsText.textContent = picked.length
            ? picked.map(box => box.value.replace(":", "")).join(", ") + ` (${picked.length} koltuk)`
            : "Henüz koltuk seçmediniz.";
        totalText.textContent = `${money.format(price * picked.length)} ${currency}`;
        buttons.forEach(button => button.disabled = picked.length === 0);
        selectable.forEach(box => box.disabled = !box.checked && picked.length >= max);
    }

    boxes.forEach(box => box.addEventListener("change", update));
    update();
})();
