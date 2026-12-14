namespace BankStatementGenerator.Models;

public sealed record BankCustomer(
    string CustomerId, string FullName, string Address, string Email, string CustomerReferenceNumber);
