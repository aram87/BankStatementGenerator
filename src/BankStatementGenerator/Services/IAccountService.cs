using BankStatementGenerator.Models;

namespace BankStatementGenerator.Services;

public interface IAccountService
{
    IReadOnlyList<BankCustomer> Customers { get; }
    IReadOnlyList<BankAccount> Accounts { get; }
    BankAccount? FindAccount(string accountId);
    BankCustomer GetCustomer(string customerId);
    IReadOnlyList<BankTransaction> GetTransactions(string accountId);
}
