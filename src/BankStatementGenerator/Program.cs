using BankStatementGenerator.Services;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);

var licenseKey = builder.Configuration["IronPdf:LicenseKey"];
if (string.IsNullOrWhiteSpace(licenseKey))
{
    throw new InvalidOperationException(
        "IronPDF license key is missing. Configure IronPdf:LicenseKey.");
}

IronPdf.License.LicenseKey = licenseKey;
IronPdf.Installation.SendAnonymousAnalyticsAndCrashData = false;

builder.Services.AddControllersWithViews(options =>
    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IAccountService, AccountService>();
builder.Services.AddSingleton<IStatementService, StatementService>();
builder.Services.AddSingleton<IStatementPdfService, IronPdfStatementService>();

var app = builder.Build();

app.UseExceptionHandler("/error");
app.MapStaticAssets();
app.MapControllers();

app.Run();
