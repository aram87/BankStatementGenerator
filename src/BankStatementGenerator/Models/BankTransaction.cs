namespace BankStatementGenerator.Models;

public enum TransactionDirection { Credit, Debit }
public enum TransactionStatus { Posted, Pending }
public enum TransactionType
{
    SalaryDeposit, CashDeposit, AtmWithdrawal, BankTransferIn, BankTransferOut,
    UtilityPayment, CardPurchase, BankFee, InterestCredit
}

public sealed record BankTransaction(
    string TransactionId, string AccountId, DateOnly TransactionDate, DateOnly ValueDate,
    string Description, TransactionType Type, TransactionDirection Direction,
    decimal Amount, string Currency, string ReferenceNumber, TransactionStatus Status);
