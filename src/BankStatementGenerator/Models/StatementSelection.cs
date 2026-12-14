namespace BankStatementGenerator.Models;

public sealed record StatementSelection(
    IReadOnlyList<BankCustomer> Customers, IReadOnlyList<BankAccount> Accounts,
    string CustomerId, string AccountId, string StartDate, string EndDate, string? Error = null);
