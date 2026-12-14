# BankStatementGenerator

Northstar Bank is a fictional banking portal for creating account statements from a local transaction ledger. Choose an account and a date range, review the posted activity and balances, and download a branded PDF with IronPDF. The scenario mirrors how customers obtain records for reconciliation, proof of transactions, or an application that requests a bank statement. The demo data and documents have no official banking validity.

## Features

- Three fictional customers and six current and savings accounts with 270 posted transactions from June through November 2026. Six additional pending entries demonstrate the posting rule.
- Historical opening balances, period credits and debits, closing balances, and a running balance for every posted entry.
- Responsive statement selection and preview with local Bootstrap assets and masked account numbers.
- A4 document template with a financial summary, transaction table, repeating column headings, and page numbering supplied by IronPDF.
- Redacted PDF copies that retain balances and transactions while removing the postal address and fictional IBAN.
- Read-only JSON data, xUnit ledger tests, and an opt-in IronPDF integration test.

## Stack and prerequisites

- .NET 10 SDK, C#, ASP.NET Core MVC, Razor views, and dependency injection.
- Bootstrap 5.3.3, local CSS and JavaScript, HTML/CSS for the PDF template, and xUnit v3.
- Windows 10 or 11 with the Windows-native `IronPdf` NuGet package and a valid IronPDF trial or commercial license. The first render may take longer while Chromium initializes. For a Linux or macOS port, select the official platform package and install its native prerequisites. [Windows setup](https://ironpdf.com/get-started/windows/) · [Platform package selection](https://ironpdf.com/get-started/advanced-installation-nuget/) · [IronPDF licensing](https://ironpdf.com/get-started/license-keys/)

## Restore and run

The MVC project already references `IronPdf` version `2026.11.1`. The package was added with the following command, which is only needed to add IronPDF to a new project.

```powershell
dotnet add src/BankStatementGenerator/BankStatementGenerator.csproj package IronPdf
```

From the repository root, restore and build the existing solution.

```powershell
dotnet restore BankStatementGenerator.slnx
dotnet build BankStatementGenerator.slnx --no-restore
```

Configure `IronPdf:LicenseKey` with one of these options. The web project already declares a User Secrets ID. ASP.NET Core loads User Secrets in Development.

```powershell
dotnet user-secrets set "IronPdf:LicenseKey" "YOUR_LICENSE_KEY" --project src/BankStatementGenerator
```

Alternatively, set the environment variable in the shell that will launch the application. Colons in the configuration path map to double underscores in environment variable names.

```powershell
$env:IronPdf__LicenseKey = "YOUR_LICENSE_KEY"
```

Replace the placeholder with your key and keep the key out of source files, shell history, and logs. `Program.cs` reads the configured value immediately after creating the builder, fails startup if it is missing, and sets the IronPDF license before any other IronPDF call. A rejected key produces a download error before a renderer is created.

```powershell
dotnet run --project src/BankStatementGenerator --launch-profile http
```

Open [the local Northstar Bank demo](http://localhost:5195/). The profile uses Development and a loopback HTTP listener. The download endpoint requires Development, loopback connections, and a local Host header. Keep the demo on loopback and avoid exposing it through a proxy or tunnel.

## Generate a statement

1. Choose a fictional customer and one of their accounts.
2. Edit the start and end dates, then select **Generate Statement**.
3. Compare the summary and the running balances in the preview.
4. Select **Download PDF Statement**. The November current-account example downloads as `NorthstarBank_Statement_4821_2026-11.pdf`.
5. Select **Download Redacted PDF** for a sharing copy. IronPDF removes the address and IBAN from the PDF text, marks their positions with black bars, and labels each footer **Redacted copy**. The filename ends in `_Redacted.pdf`. [IronPDF redaction guide](https://ironpdf.com/tutorials/pdf-redaction-csharp/)

| Customer | Account | Reference for URLs |
| --- | --- | --- |
| Eleanor Whitmore | Current · 4821 · GBP | `A001` |
| Eleanor Whitmore | Savings · 4910 · GBP | `A002` |
| Marcus Bellamy | Current · 6137 · GBP | `A003` |
| Marcus Bellamy | Savings · 6206 · EUR | `A004` |
| Priya Ashcombe | Current · 7354 · GBP | `A005` |
| Priya Ashcombe | Savings · 7485 · GBP | `A006` |

Try these ranges on Eleanor's current account.

| Period | Dates | Posted rows | Opening balance | Closing balance |
| --- | --- | ---: | ---: | ---: |
| November | 2026-11-01 to 2026-11-30 | 21 | GBP 8,886.85 | GBP 10,161.98 |
| Three months | 2026-09-01 to 2026-11-30 | 63 | GBP 6,324.50 | GBP 10,161.98 |
| Empty period | 2026-10-29 to 2026-10-31 | 0 | GBP 8,886.85 | GBP 8,886.85 |

With the licensed app running, generate the three-month sample from the repository root. `--fail` ensures that an HTTP error cannot be saved under the PDF filename.

```powershell
curl.exe --fail --show-error --output samples/SampleBankStatement.pdf "http://localhost:5195/statements/download?accountId=A001&startDate=2026-09-01&endDate=2026-11-30"
```

## How balances and PDF rendering work

A statement period includes both selected calendar dates. The ledger uses date-only posting dates for inclusion and the ordinal transaction ID to order same-day entries. The value date remains in the data for reference. The opening snapshot is the balance at the start of its effective date, immediately before that day's activity. Periods that start before the snapshot are rejected.

Each transaction uses a positive `decimal` amount and an explicit credit or debit direction. Each account uses one currency. GBP, EUR, and USD use two decimal places in this demo, and the service rejects sub-cent or sub-penny values instead of rounding them. Pending entries contribute zero to statements. Display amounts use consistent grouping and two decimal places with the account currency shown on the summary and table.

For November, the GBP 8,886.85 opening balance is the initial GBP 2,450.75 plus GBP 6,436.10 in net posted movement from June through October. Adding GBP 3,139.00 in November credits and subtracting GBP 1,863.87 in debits gives GBP 10,161.98 at close. Each row applies its own credit or debit to the previous balance.

`StatementService` computes the statement before rendering. `IronPdfStatementService` fills the local HTML template with encoded values and renders it with `ChromePdfRenderer`. The template uses inline print CSS and no remote resources. The renderer uses separate HTML header and footer fragments and expands the page placeholders on each page. The service returns `PdfDocument.BinaryData` and disposes the document. MVC sends the bytes as an attachment. A process-wide gate defaults to one active render and accepts a positive integer through `IronPdf:MaxConcurrentRenders`. [IronPDF API index](https://ironpdf.com/llms.txt) · [IronPDF agent skill](https://ironpdf.com/skill.md) · [HTML headers and footers](https://ironpdf.com/how-to/headers-and-footers/)

## Solution structure

```text
BankStatementGenerator.slnx
AGENTS.md
src/BankStatementGenerator/
  Controllers/       Selection, preview, and download endpoints
  Models/            Accounts, transactions, and statements
  Services/          JSON account data, ledger math, and IronPDF rendering
  Data/              Synthetic customers, accounts, and ledger
  PdfTemplates/      Self-contained A4 statement template
  Views/             Razor pages and shared layout
  wwwroot/           Local Bootstrap, styles, script, and brand asset
  Program.cs         License and service registration
  appsettings.json   Render concurrency and local host settings
tests/BankStatementGenerator.Tests/
docs/                 Architecture and application screenshots
samples/              Destination for the licensed sample PDF
```

## Run tests

```powershell
dotnet test BankStatementGenerator.slnx
```

The unit tests cover historical openings, inclusivity, deterministic ordering, running balances, currency consistency, rejection of invalid requests and precision, and reconciliation. The IronPDF integration tests check real PDF output, including pagination and redaction. They use `IronPdf__LicenseKey` when set, then fall back to `IronPdf:LicenseKey` in the MVC project's User Secrets. Without a valid license, the integration tests are skipped.

The test project automatically uses [IronPdfIntegration.runsettings](IronPdfIntegration.runsettings), which sets the integration opt-in flag. In Visual Studio, find `IronPdfStatementServiceTests` in **Test Explorer** and run the class. [Visual Studio project-level run settings](https://learn.microsoft.com/en-us/visualstudio/test/configure-unit-tests-by-using-a-dot-runsettings-file?view=visualstudio#set-a-build-property)

To run only the integration tests from the solution root, filter by category.

```powershell
dotnet test BankStatementGenerator.slnx --filter "Category=IronPdfIntegration"
```

## Screenshots

**Account and period selection**

![Northstar Bank dashboard with customer, account, and statement dates](docs/screenshots/dashboard.png)

**Three-month statement preview**

![Statement preview with both PDF download buttons, balances, and posted activity](docs/screenshots/redacted-download-preview.png)

Compare the [three-month statement](samples/SampleBankStatement.pdf) with its [redacted copy](samples/SampleBankStatement-Redacted.pdf). Both contain the same 63 posted transactions.

## Limitations and future improvements

This project uses a fixed synthetic ledger and is intended for local demonstration. A real banking system requires authentication, account-level authorization, secure data access, audit and retention controls, and regulatory review. Further development could include issued-statement versioning, accessibility validation of exported PDFs, and a currency minor-unit policy for additional currencies.

[Architecture](docs/architecture.md)
