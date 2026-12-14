namespace BankStatementGenerator.Models;

public enum AccountType { Current, Savings }

public sealed record BankAccount(
    string AccountId, string CustomerId, string AccountNumber, string Iban,
    AccountType AccountType, string Currency, decimal InitialBalance, DateOnly InitialBalanceEffectiveDate)
{
    public string LastFour => AccountNumber[^4..];
    public string MaskedNumber => $"•••• {LastFour}";
}
