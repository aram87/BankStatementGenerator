using BankStatementGenerator.Models;
using BankStatementGenerator.Services;
using Microsoft.AspNetCore.Mvc;

namespace BankStatementGenerator.Controllers;

public sealed class HomeController(IAccountService accounts) : Controller
{
    [HttpGet("/")]
    public IActionResult Index() => View(new StatementSelection(
        accounts.Customers, accounts.Accounts, "C001", "A001", "2026-11-01", "2026-11-30"));

    [Route("/error")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Error() => View();
}
