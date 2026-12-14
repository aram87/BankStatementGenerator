using BankStatementGenerator.Models;
using BankStatementGenerator.Services;

namespace BankStatementGenerator.Tests;

public sealed class StatementServiceTests
{
    private static readonly DateOnly Snapshot = new(2026, 6, 1);
    private static readonly DateOnly Start = new(2026, 6, 10);
    private static readonly DateOnly End = new(2026, 6, 30);

    [Fact]
    public void OpeningBalanceIncludesOnlyPostedHistoryBeforeTheStart()
    {
        var service = CreateService(
            Transaction("001", Snapshot, 50.10m),
            Transaction("002", Start.AddDays(-1), 10.05m, TransactionDirection.Debit),
            Transaction("003", Start.AddDays(-1), 90m, status: TransactionStatus.Pending),
            Transaction("004", Start, 20m));

        Assert.Equal(140.05m, service.Create("A001", Start, End).Summary.OpeningBalance);
    }

    [Fact]
    public void CalculatesCreditsDebitsAndClosingBalanceOnInclusiveBoundaries()
    {
        var service = CreateService(
            Transaction("001", Start, 28.15m),
            Transaction("002", End, 9.04m, TransactionDirection.Debit),
            Transaction("003", End, 100m, status: TransactionStatus.Pending));

        var summary = service.Create("A001", Start, End).Summary;

        Assert.Equal(new StatementSummary(100m, 28.15m, 9.04m, 119.11m, 2), summary);
    }

    [Fact]
    public void OrdersByPostingDateThenIdAndCalculatesEachRunningBalance()
    {
        var service = CreateService(
            Transaction("020", Start, 25m, TransactionDirection.Debit),
            Transaction("010", End, 5m),
            Transaction("001", Start, 10m));

        var rows = service.Create("A001", Start, End).Transactions;

        Assert.Equal(["001", "020", "010"], rows.Select(row => row.Transaction.TransactionId));
        Assert.Equal([110m, 85m, 90m], rows.Select(row => row.RunningBalance));
    }

    [Fact]
    public void IgnoresTransactionsAfterTheEndAndUsesPostingDateRatherThanValueDate()
    {
        var service = CreateService(
            Transaction("001", End, 20m) with { ValueDate = End.AddDays(1) },
            Transaction("002", End.AddDays(1), 50m) with { ValueDate = End });

        var statement = service.Create("A001", Start, End);

        Assert.Equal("001", Assert.Single(statement.Transactions).Transaction.TransactionId);
        Assert.Equal(120m, statement.Summary.ClosingBalance);
    }

    [Fact]
    public void EmptyPeriodRetainsTheHistoricalOpeningBalance()
    {
        var service = CreateService(Transaction("001", Snapshot, 45.06m, TransactionDirection.Debit));

        var statement = service.Create("A001", Start, End);

        Assert.Empty(statement.Transactions);
        Assert.Equal(new StatementSummary(54.94m, 0m, 0m, 54.94m, 0), statement.Summary);
    }

    [Fact]
    public void RejectsAnInvertedPeriod() =>
        Assert.Throws<ArgumentException>(() => CreateService().Create("A001", End, Start));

    [Fact]
    public void RejectsHistoryBeforeTheOpeningSnapshot() =>
        Assert.Throws<ArgumentException>(() => CreateService().Create("A001", Snapshot.AddDays(-1), End));

    [Fact]
    public void RejectsAnUnknownAccount() =>
        Assert.Throws<KeyNotFoundException>(() => CreateService().Create("unknown", Start, End));

    [Theory]
    [InlineData(TransactionStatus.Posted)]
    [InlineData(TransactionStatus.Pending)]
    public void RejectsAnAccountTransactionWithAnotherCurrency(TransactionStatus status)
    {
        var service = CreateService(Transaction("001", Start, 20m, currency: "EUR", status: status));

        Assert.Throws<InvalidDataException>(() => service.Create("A001", Start, End));
    }

    [Fact]
    public void RejectsFractionsSmallerThanACurrencyMinorUnit()
    {
        var service = CreateService(Transaction("001", Start, 0.001m));

        Assert.Throws<InvalidDataException>(() => service.Create("A001", Start, End));
    }

    [Fact]
    public void ReconcilesEveryRowAndTheClosingBalanceToTheExactPenny()
    {
        var service = CreateService(
            Transaction("001", Snapshot, 0.10m),
            Transaction("002", Start, 0.20m),
            Transaction("003", End, 0.30m, TransactionDirection.Debit));

        var statement = service.Create("A001", Start, End);
        var summary = statement.Summary;

        var balance = summary.OpeningBalance;
        foreach (var row in statement.Transactions)
        {
            balance += row.Credit - row.Debit;
            Assert.Equal(balance, row.RunningBalance);
        }

        Assert.Equal(100m, balance);
        Assert.Equal(balance, summary.ClosingBalance);
        Assert.Equal(summary.TotalCredits, statement.Transactions.Sum(row => row.Credit));
        Assert.Equal(summary.TotalDebits, statement.Transactions.Sum(row => row.Debit));
    }

    private static StatementService CreateService(params BankTransaction[] transactions) =>
        new(new TestAccounts(transactions), TimeProvider.System);

    private static BankTransaction Transaction(string id, DateOnly date, decimal amount,
        TransactionDirection direction = TransactionDirection.Credit, string currency = "GBP",
        TransactionStatus status = TransactionStatus.Posted) =>
        new(id, "A001", date, date, "Demo entry", TransactionType.BankFee, direction, amount, currency, id, status);

    private sealed class TestAccounts(BankTransaction[] transactions) : IAccountService
    {
        private static readonly BankCustomer Customer =
            new("C001", "Test Customer", "Demo Address", "test@example.com", "C-0001");
        private static readonly BankAccount Account =
            new("A001", Customer.CustomerId, "00004821", "GB00 NSTR", AccountType.Current, "GBP", 100m, Snapshot);

        public IReadOnlyList<BankCustomer> Customers => [Customer];
        public IReadOnlyList<BankAccount> Accounts => [Account];
        public BankAccount? FindAccount(string accountId) => accountId == Account.AccountId ? Account : null;
        public BankCustomer GetCustomer(string customerId) => Customer;
        public IReadOnlyList<BankTransaction> GetTransactions(string accountId) => transactions;
    }
}
