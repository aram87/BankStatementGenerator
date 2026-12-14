const statementForm = document.querySelector("[data-statement-form]");

if (statementForm) {
    const customer = statementForm.elements.customerId;
    const account = statementForm.elements.accountId;
    const groups = Array.from(account.querySelectorAll("optgroup"));
    const submit = statementForm.querySelector("button[type=submit]");
    const submitLabel = submit.innerHTML;

    function filterAccounts() {
        const current = account.value;
        for (const group of groups) {
            group.remove();
        }

        const matchingGroup = groups.find(group => group.dataset.customer === customer.value);
        if (matchingGroup) {
            account.append(matchingGroup);
        }

        account.value = current;
        if (!account.value) {
            account.selectedIndex = 0;
        }
    }

    customer.addEventListener("change", filterAccounts);
    statementForm.addEventListener("submit", () => {
        submit.disabled = true;
        submit.textContent = "Generating preview…";
    });
    window.addEventListener("pageshow", () => {
        filterAccounts();
        submit.disabled = false;
        submit.innerHTML = submitLabel;
    });

    filterAccounts();
}
