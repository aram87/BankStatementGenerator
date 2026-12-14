using System.Globalization;
using System.Net;
using BankStatementGenerator.Models;
using BankStatementGenerator.Services;
using Microsoft.AspNetCore.Mvc;

namespace BankStatementGenerator.Controllers;

[Route("statements")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class StatementsController(
    IAccountService accounts, IStatementService statements, IStatementPdfService pdf,
    IWebHostEnvironment environment, ILogger<StatementsController> logger) : Controller
{
    [HttpGet("")]
    public IActionResult Index(string? accountId, string? startDate, string? endDate) =>
        Selection(null, accountId, startDate, endDate);

    [HttpGet("preview")]
    public IActionResult Preview(string? accountId, string? startDate, string? endDate, string? customerId)
    {
        if (!TryCreate(accountId, startDate, endDate, customerId, out var statement, out var error))
        {
            return Selection(customerId, accountId, startDate, endDate, error);
        }

        ViewData["CanDownload"] = CanDownload();
        return View(statement);
    }

    [HttpGet("download")]
    public Task<IActionResult> Download(string? accountId, string? startDate, string? endDate,
        CancellationToken cancellationToken) =>
        DownloadStatement(accountId, startDate, endDate, redact: false, cancellationToken);

    [HttpGet("download/redacted")]
    public Task<IActionResult> DownloadRedacted(string? accountId, string? startDate, string? endDate,
        CancellationToken cancellationToken) =>
        DownloadStatement(accountId, startDate, endDate, redact: true, cancellationToken);

    private async Task<IActionResult> DownloadStatement(string? accountId, string? startDate, string? endDate,
        bool redact, CancellationToken cancellationToken)
    {
        if (!CanDownload())
        {
            return NotFound();
        }

        if (!TryCreate(accountId, startDate, endDate, null, out var statement, out var error))
        {
            return Problem(statusCode: Response.StatusCode, title: "Invalid statement request", detail: error);
        }

        try
        {
            var bytes = redact
                ? await pdf.GenerateRedactedAsync(statement!, cancellationToken)
                : await pdf.GenerateAsync(statement!, cancellationToken);
            var suffix = redact ? "_Redacted" : "";
            var fileName = FormattableString.Invariant(
                $"NorthstarBank_Statement_{statement!.Account.LastFour}_{statement.EndDate:yyyy-MM}{suffix}.pdf");
            return File(bytes, "application/pdf", fileName);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Avoid logging renderer exception messages, which may include rendered content.
            logger.LogError("Statement PDF generation failed ({FailureType}).", exception.GetType().Name);
            Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
            ViewData["CanDownload"] = true;
            ViewData["DownloadError"] = redact
                ? "The redacted PDF could not be generated. Try again or choose a different statement."
                : "The PDF is temporarily unavailable. Check the local IronPDF license and runtime, then try again.";
            return View(nameof(Preview), statement);
        }
    }

    private bool CanDownload() =>
        environment.IsDevelopment() &&
        HttpContext.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote) &&
        HttpContext.Connection.LocalIpAddress is { } local && IPAddress.IsLoopback(local) &&
        Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]";

    private IActionResult Selection(string? customerId, string? accountId, string? startDate,
        string? endDate, string? error = null) =>
        View(nameof(Index), new StatementSelection(accounts.Customers, accounts.Accounts,
            customerId ?? accounts.FindAccount(accountId ?? "")?.CustomerId ?? "C001",
            accountId ?? "A001", startDate ?? "2026-11-01",
            endDate ?? "2026-11-30", error));

    private bool TryCreate(string? accountId, string? startDate, string? endDate, string? customerId,
        out BankStatement? statement, out string? error)
    {
        statement = null;
        error = null;
        if (string.IsNullOrWhiteSpace(accountId) ||
            !DateOnly.TryParseExact(startDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var start) ||
            !DateOnly.TryParseExact(endDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var end))
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            error = "Select an account and enter both dates.";
            return false;
        }

        var account = accounts.FindAccount(accountId);
        if (account is null)
        {
            Response.StatusCode = StatusCodes.Status404NotFound;
            error = "The selected account does not exist.";
            return false;
        }

        if (!string.IsNullOrEmpty(customerId) && customerId != account.CustomerId)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            error = "Select an account that belongs to the selected customer.";
            return false;
        }

        try
        {
            statement = statements.Create(accountId, start, end);
            return true;
        }
        catch (ArgumentException exception)
        {
            Response.StatusCode = StatusCodes.Status400BadRequest;
            error = exception.Message;
            return false;
        }
    }
}
