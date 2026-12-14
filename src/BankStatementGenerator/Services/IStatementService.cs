using BankStatementGenerator.Models;

namespace BankStatementGenerator.Services;

public interface IStatementService
{
    BankStatement Create(string accountId, DateOnly startDate, DateOnly endDate);
}
