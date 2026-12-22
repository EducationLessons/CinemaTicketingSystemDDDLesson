// Seat map: keeps the summary (chosen seats, total) in step with the checkboxes and enforces the seat limit.
// Only while seats are being chosen; once they are held, the server renders the summary.
(function () {
    const form = document.getElementById("booking");
    const seatsText = form?.querySelector("[data-summary-seats]");
    if (!form || !seatsText) return;

    const price = parseFloat(form.dataset.price || "0");
    const currency = form.dataset.currency || "";
    const max = parseInt(form.dataset.max || "10", 10);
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

// Hold countdown: counts the seconds the API said are left. At zero the hold is gone; the page reloads to show it.
(function () {
    document.querySelectorAll("[data-countdown]").forEach(timer => {
        const endsAt = Date.now() + parseInt(timer.dataset.secondsLeft || "0", 10) * 1000;

        function tick() {
            const left = Math.max(0, Math.round((endsAt - Date.now()) / 1000));
            const minutes = String(Math.floor(left / 60)).padStart(2, "0");
            const seconds = String(left % 60).padStart(2, "0");
            timer.textContent = `${minutes}:${seconds}`;
            timer.classList.toggle("ending", left <= 60);
            if (left === 0) {
                clearInterval(handle);
                setTimeout(() => location.reload(), 1000);
            }
        }

        const handle = setInterval(tick, 1000);
        tick();
    });
})();
