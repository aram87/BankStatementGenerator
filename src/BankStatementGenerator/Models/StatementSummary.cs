namespace BankStatementGenerator.Models;

public sealed record StatementSummary(
    decimal OpeningBalance, decimal TotalCredits, decimal TotalDebits, decimal ClosingBalance, int TransactionCount);
