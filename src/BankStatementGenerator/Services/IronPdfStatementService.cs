using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using BankStatementGenerator.Models;
using IronPdf;
using IronPdf.Rendering;

namespace BankStatementGenerator.Services;

public sealed partial class IronPdfStatementService(IHostEnvironment environment, IConfiguration configuration)
    : IStatementPdfService, IDisposable
{
    private const string EmptyRow = """<tr><td colspan="6" class="empty">No posted transactions in this period.</td></tr>""";
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Default;
    private readonly string _template = File.ReadAllText(
        Path.Combine(environment.ContentRootPath, "PdfTemplates", "BankStatement.html"));
    private readonly SemaphoreSlim _renderSlots = CreateRenderSlots(configuration);

    public Task<byte[]> GenerateAsync(BankStatement statement, CancellationToken cancellationToken = default) =>
        RenderAsync(statement, redact: false, cancellationToken);

    public Task<byte[]> GenerateRedactedAsync(BankStatement statement, CancellationToken cancellationToken = default) =>
        RenderAsync(statement, redact: true, cancellationToken);

    private async Task<byte[]> RenderAsync(BankStatement statement, bool redact, CancellationToken cancellationToken)
    {
        await _renderSlots.WaitAsync(cancellationToken);
        try
        {
            if (!License.IsLicensed)
            {
                throw new InvalidOperationException("A valid IronPDF license is required to render statements.");
            }

            var renderer = new ChromePdfRenderer();
            var options = renderer.RenderingOptions;
            options.PaperSize = PdfPaperSize.A4;
            options.MarginTop = 24;
            options.MarginBottom = 20;
            options.MarginLeft = 14;
            options.MarginRight = 14;
            options.CssMediaType = PdfCssMediaType.Print;
            options.EnableJavaScript = false;
            options.PrintHtmlBackgrounds = true;
            options.Title = $"Northstar Bank Statement {statement.Reference}";
            options.HtmlHeader = new HtmlHeaderFooter
            {
                MaxHeight = 16,
                HtmlFragment = """
                    <div style="font: bold 13pt Arial, sans-serif; color:#102643; border-bottom:1px solid #d8ae62; padding:5mm 0 2mm">
                        <span style="color:#946624">◆</span> Northstar Bank
                    </div>
                    """
            };
            options.HtmlFooter = new HtmlHeaderFooter
            {
                MaxHeight = 19,
                HtmlFragment = $$"""
                    <div style="font:8pt Arial, sans-serif; color:#52647a; border-top:1px solid #dce4ed; padding:2mm 0 6mm">
                        <div style="float:right">Page {page} of {total-pages}</div>
                        <strong>Northstar Bank</strong> &nbsp;·&nbsp; {{Encoder.Encode(statement.Reference)}}<br>
                        Demo statement generated using synthetic data{{(redact ? " · Redacted copy" : "")}}
                    </div>
                    """
            };

            using var pdf = await renderer.RenderHtmlAsPdfAsync(BuildHtml(statement));
            if (redact)
            {
                RedactStatementDetails(pdf, statement);
            }

            return pdf.BinaryData;
        }
        finally
        {
            _renderSlots.Release();
        }
    }

    private static void RedactStatementDetails(PdfDocument pdf, BankStatement statement)
    {
        var details = statement.Customer.Address.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Append(statement.Account.Iban)
            .Select(NormalizeWhitespace)
            .ToArray();

        var originalText = NormalizeWhitespace(pdf.ExtractAllText());
        if (details.Any(detail => !originalText.Contains(detail, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("A statement field could not be located for redaction.");
        }

        foreach (var detail in details)
        {
            pdf.RedactTextOnAllPages(detail, CaseSensitive: true, DrawRectangles: true, ReplacementText: "");
        }

        var redactedText = NormalizeWhitespace(pdf.ExtractAllText());
        if (details.Any(detail => redactedText.Contains(detail, StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("A statement field remained after redaction.");
        }
    }

    private static string NormalizeWhitespace(string text) => Regex.Replace(text, @"\s+", " ");

    private string BuildHtml(BankStatement statement)
    {
        var summary = statement.Summary;
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["Reference"] = statement.Reference,
            ["Period"] = statement.Period,
            ["GeneratedOn"] = BankStatement.DisplayDate(statement.GeneratedOnUtc),
            ["CustomerName"] = statement.Customer.FullName,
            ["CustomerAddress"] = statement.Customer.Address,
            ["AccountNumber"] = statement.Account.MaskedNumber,
            ["Iban"] = statement.Account.Iban,
            ["AccountType"] = statement.Account.AccountType.ToString(),
            ["Currency"] = statement.Account.Currency,
            ["OpeningBalance"] = statement.Money(summary.OpeningBalance),
            ["TotalCredits"] = statement.Money(summary.TotalCredits),
            ["TotalDebits"] = statement.Money(summary.TotalDebits),
            ["ClosingBalance"] = statement.Money(summary.ClosingBalance),
            ["TransactionCount"] = summary.TransactionCount.ToString(CultureInfo.InvariantCulture)
        };

        // One replacement pass keeps literal placeholder-like text in ledger fields inert.
        return Placeholder().Replace(_template, match =>
        {
            var name = match.Groups[1].Value;
            return name == "Rows" ? BuildRows(statement.Transactions) : Encoder.Encode(fields[name]);
        });
    }

    private static string BuildRows(IReadOnlyList<StatementTransaction> rows)
    {
        if (rows.Count == 0)
        {
            return EmptyRow;
        }

        var html = new StringBuilder();
        foreach (var row in rows)
        {
            var transaction = row.Transaction;
            html.Append($"""
                <tr><td>{Encoder.Encode(BankStatement.DisplayDate(transaction.TransactionDate))}</td>
                <td>{Encoder.Encode(transaction.Description)}</td><td>{Encoder.Encode(transaction.ReferenceNumber)}</td>
                <td class="num debit">{FormatAmount(row.Debit)}</td><td class="num credit">{FormatAmount(row.Credit)}</td>
                <td class="num balance">{FormatAmount(row.RunningBalance, showZero: true)}</td></tr>
                """);
        }

        return html.ToString();
    }

    private static string FormatAmount(decimal value, bool showZero = false) =>
        value == 0m && !showZero ? "-" : Encoder.Encode(BankStatement.Amount(value));

    private static SemaphoreSlim CreateRenderSlots(IConfiguration configuration)
    {
        int limit = configuration.GetValue("IronPdf:MaxConcurrentRenders", 1);
        return new SemaphoreSlim(limit, limit);
    }

    [GeneratedRegex(@"\{\{([A-Za-z]+)\}\}")]
    private static partial Regex Placeholder();

    public void Dispose() => _renderSlots.Dispose();
}
