using BankStatementGenerator.Models;

namespace BankStatementGenerator.Services;

public sealed class StatementService(IAccountService accounts, TimeProvider clock) : IStatementService
{
    public BankStatement Create(string accountId, DateOnly startDate, DateOnly endDate)
    {
        if (startDate > endDate)
        {
            throw new ArgumentException("The start date must be on or before the end date.");
        }

        var account = accounts.FindAccount(accountId)
            ?? throw new KeyNotFoundException("The selected account does not exist.");

        if (startDate < account.InitialBalanceEffectiveDate)
        {
            throw new ArgumentException(
                $"This account’s history starts on {BankStatement.DisplayDate(account.InitialBalanceEffectiveDate)}.");
        }

        if (account.Currency is not ("GBP" or "USD" or "EUR") ||
            decimal.Round(account.InitialBalance, 2) != account.InitialBalance)
        {
            throw new InvalidDataException("The account currency or opening snapshot precision is unsupported.");
        }

        decimal openingBalance = account.InitialBalance;
        decimal totalCredits = 0m;
        decimal totalDebits = 0m;
        var rows = new List<StatementTransaction>();

        var transactions = accounts.GetTransactions(accountId)
            .OrderBy(transaction => transaction.TransactionDate)
            .ThenBy(transaction => transaction.TransactionId, StringComparer.Ordinal);

        foreach (var transaction in transactions)
        {
            if (transaction.Currency != account.Currency || transaction.Amount <= 0m ||
                decimal.Round(transaction.Amount, 2) != transaction.Amount ||
                transaction.TransactionDate < account.InitialBalanceEffectiveDate ||
                !Enum.IsDefined(transaction.Direction) || !Enum.IsDefined(transaction.Status))
            {
                throw new InvalidDataException("The account contains a transaction with invalid ledger data.");
            }

            if (transaction.Status != TransactionStatus.Posted || transaction.TransactionDate > endDate)
            {
                continue;
            }

            bool isCredit = transaction.Direction == TransactionDirection.Credit;
            if (transaction.TransactionDate < startDate)
            {
                openingBalance += isCredit ? transaction.Amount : -transaction.Amount;
                continue;
            }

            if (isCredit)
            {
                totalCredits += transaction.Amount;
            }
            else
            {
                totalDebits += transaction.Amount;
            }

            rows.Add(new StatementTransaction(transaction, openingBalance + totalCredits - totalDebits));
        }

        var summary = new StatementSummary(
            openingBalance, totalCredits, totalDebits, openingBalance + totalCredits - totalDebits, rows.Count);
        var generatedOnUtc = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        return new BankStatement(accounts.GetCustomer(account.CustomerId), account, startDate, endDate,
            generatedOnUtc, summary, rows.AsReadOnly());
    }
}
