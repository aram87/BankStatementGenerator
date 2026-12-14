using System.Text.Json;
using System.Text.Json.Serialization;
using BankStatementGenerator.Models;

namespace BankStatementGenerator.Services;

public sealed class AccountService : IAccountService
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) }
    };

    private readonly Dictionary<string, BankAccount> _accounts;
    private readonly Dictionary<string, BankCustomer> _customers;
    private readonly Dictionary<string, IReadOnlyList<BankTransaction>> _transactions;

    public AccountService(IHostEnvironment environment)
    {
        Customers = Load<BankCustomer>(environment, "customers.json");
        Accounts = Load<BankAccount>(environment, "accounts.json");
        _customers = Customers.ToDictionary(customer => customer.CustomerId, StringComparer.Ordinal);
        _accounts = Accounts.ToDictionary(account => account.AccountId, StringComparer.Ordinal);

        foreach (var account in Accounts)
        {
            if (!_customers.ContainsKey(account.CustomerId) || account.AccountNumber.Length < 4 ||
                !account.AccountNumber.All(char.IsAsciiDigit))
            {
                throw new InvalidDataException("The sample data contains an invalid account.");
            }
        }

        var transactions = Load<BankTransaction>(environment, "transactions.json");
        if (transactions.Any(transaction => !_accounts.ContainsKey(transaction.AccountId)) ||
            transactions.DistinctBy(transaction => transaction.TransactionId, StringComparer.Ordinal).Count() != transactions.Count)
        {
            throw new InvalidDataException("The sample data contains an unknown account or duplicate transaction ID.");
        }

        _transactions = transactions.GroupBy(transaction => transaction.AccountId, StringComparer.Ordinal)
            .ToDictionary(group => group.Key,
                group => (IReadOnlyList<BankTransaction>)Array.AsReadOnly(group.ToArray()), StringComparer.Ordinal);
    }

    public IReadOnlyList<BankCustomer> Customers { get; }
    public IReadOnlyList<BankAccount> Accounts { get; }

    public BankAccount? FindAccount(string accountId) => _accounts.GetValueOrDefault(accountId);
    public BankCustomer GetCustomer(string customerId) => _customers[customerId];
    public IReadOnlyList<BankTransaction> GetTransactions(string accountId) =>
        _transactions.GetValueOrDefault(accountId) ?? [];

    private static IReadOnlyList<T> Load<T>(IHostEnvironment environment, string fileName)
    {
        using var stream = File.OpenRead(Path.Combine(environment.ContentRootPath, "Data", fileName));
        var items = JsonSerializer.Deserialize<T[]>(stream, JsonOptions)
            ?? throw new InvalidDataException($"Sample data file {fileName} must contain a JSON array.");
        return Array.AsReadOnly(items);
    }
}
