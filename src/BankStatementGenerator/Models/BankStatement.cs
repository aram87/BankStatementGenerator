using System.Globalization;

namespace BankStatementGenerator.Models;

public sealed record BankStatement(
    BankCustomer Customer, BankAccount Account, DateOnly StartDate, DateOnly EndDate,
    DateOnly GeneratedOnUtc, StatementSummary Summary, IReadOnlyList<StatementTransaction> Transactions)
{
    public string Reference => FormattableString.Invariant($"NS-{Account.AccountId}-{StartDate:yyyyMMdd}-{EndDate:yyyyMMdd}");
    public string Period => $"{DisplayDate(StartDate)} to {DisplayDate(EndDate)}";

    public static string DisplayDate(DateOnly date) => date.ToString("dd MMM yyyy", CultureInfo.InvariantCulture);

    public string Money(decimal amount) => $"{Account.Currency} {Amount(amount)}";
    public static string Amount(decimal amount) => amount.ToString("N2", CultureInfo.InvariantCulture);
}

public sealed record StatementTransaction(BankTransaction Transaction, decimal RunningBalance)
{
    public decimal Debit => Transaction.Direction == TransactionDirection.Debit ? Transaction.Amount : 0m;
    public decimal Credit => Transaction.Direction == TransactionDirection.Credit ? Transaction.Amount : 0m;
}
