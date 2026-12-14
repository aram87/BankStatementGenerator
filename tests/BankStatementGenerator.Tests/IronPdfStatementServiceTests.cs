using BankStatementGenerator.Models;
using BankStatementGenerator.Services;
using IronPdf;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;

namespace BankStatementGenerator.Tests;

public sealed class IronPdfStatementServiceTests
{
    [Fact]
    [Trait("Category", "IronPdfIntegration")]
    public async Task GeneratesARealMultiPageStatementWithRepeatedHeadersAndFooters()
    {
        using var service = CreateService("A001", out var statement);
        Assert.Equal(63, statement.Transactions.Count);

        byte[] bytes = await service.GenerateAsync(statement, TestContext.Current.CancellationToken);

        Assert.NotEmpty(bytes);
        Assert.True(bytes.AsSpan().StartsWith("%PDF-"u8), "The file must start with a PDF header.");

        using var document = new PdfDocument(bytes);
        Assert.True(document.PageCount > 1);
        Assert.Contains("Bank Account Statement", document.ExtractTextFromPage(0));
        for (int page = 0; page < document.PageCount; page++)
        {
            string pageText = document.ExtractTextFromPage(page);
            Assert.Contains("Northstar Bank", pageText);
            Assert.Contains("Demo statement generated using synthetic data", pageText);
            Assert.Contains("Running balance", pageText);
            Assert.Contains($"Page {page + 1} of {document.PageCount}", pageText);
        }

        var allText = document.ExtractAllText();
        Assert.Contains(statement.Account.Iban, allText);
        foreach (var addressLine in statement.Customer.Address.Split('\n'))
        {
            Assert.Contains(addressLine, allText);
        }

        foreach (var row in statement.Transactions)
        {
            Assert.Contains(row.Transaction.ReferenceNumber, allText);
        }
    }

    [Theory]
    [InlineData("A001")]
    [InlineData("A004")]
    [InlineData("A005")]
    [Trait("Category", "IronPdfIntegration")]
    public async Task RedactedCopyRemovesAddressAndIbanFromTheSavedPdf(string accountId)
    {
        using var service = CreateService(accountId, out var statement);
        byte[] bytes = await service.GenerateRedactedAsync(statement, TestContext.Current.CancellationToken);
        Assert.True(bytes.AsSpan().StartsWith("%PDF-"u8));

        using var document = new PdfDocument(bytes);
        var text = document.ExtractAllText();
        Assert.DoesNotContain(statement.Account.Iban, text);
        foreach (var addressLine in statement.Customer.Address.Split('\n'))
        {
            Assert.DoesNotContain(addressLine, text);
        }

        Assert.Contains(statement.Customer.FullName, text);
        Assert.Contains(statement.Account.LastFour, text);
        Assert.Contains(statement.Money(statement.Summary.OpeningBalance), text);
        Assert.Contains(statement.Money(statement.Summary.TotalCredits), text);
        Assert.Contains(statement.Money(statement.Summary.TotalDebits), text);
        Assert.Contains(statement.Money(statement.Summary.ClosingBalance), text);
        foreach (var row in statement.Transactions)
        {
            Assert.Contains(row.Transaction.ReferenceNumber, text);
        }

        for (int page = 0; page < document.PageCount; page++)
        {
            var pageText = document.ExtractTextFromPage(page);
            Assert.Contains("Redacted copy", pageText);
            Assert.Contains($"Page {page + 1} of {document.PageCount}", pageText);
        }
    }

    private static IronPdfStatementService CreateService(string accountId, out BankStatement statement)
    {
        Assert.SkipUnless(Environment.GetEnvironmentVariable("RUN_IRONPDF_INTEGRATION") == "1",
            "Set RUN_IRONPDF_INTEGRATION=1 after installing the platform's IronPDF runtime prerequisites.");

        var host = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings
        {
            ContentRootPath = AppContext.BaseDirectory
        });
        var license = Environment.GetEnvironmentVariable("IronPdf__LicenseKey");
        if (string.IsNullOrWhiteSpace(license))
        {
            // Reuse the User Secrets ID from the MVC app's assembly.
            host.Configuration.AddUserSecrets(typeof(BankStatement).Assembly, optional: true);
            license = host.Configuration["IronPdf:LicenseKey"];
        }

        Assert.SkipWhen(string.IsNullOrWhiteSpace(license),
            "Configure IronPdf:LicenseKey in the MVC project's User Secrets or set IronPdf__LicenseKey.");
        License.LicenseKey = license;
        Assert.SkipUnless(License.IsLicensed, "IronPDF rejected the configured license.");
        Installation.SendAnonymousAnalyticsAndCrashData = false;

        var statements = new StatementService(new AccountService(host.Environment), TimeProvider.System);
        statement = statements.Create(accountId, new DateOnly(2026, 9, 1), new DateOnly(2026, 11, 30));
        return new IronPdfStatementService(host.Environment, new ConfigurationBuilder().Build());
    }
}
