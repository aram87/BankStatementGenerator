using BankStatementGenerator.Models;

namespace BankStatementGenerator.Services;

public interface IStatementPdfService
{
    Task<byte[]> GenerateAsync(BankStatement statement, CancellationToken cancellationToken = default);
    Task<byte[]> GenerateRedactedAsync(BankStatement statement, CancellationToken cancellationToken = default);
}
