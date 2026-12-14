# Architecture

```mermaid
flowchart LR
    User --> MVC[MVC controller]
    MVC --> Accounts[Account service]
    Accounts --> Statements[Statement service]
    Statements -->|Calculated BankStatement| Template[HTML template]
    Template --> IronPDF
    IronPDF --> PDF[Downloadable PDF]
    Statements --> Preview[Razor statement preview]
    JSON[(Local synthetic JSON)] --> Accounts
```

The arrows describe how data moves through a request. The controller calls `IStatementService`, which reads the selected account, customer, and ledger through `IAccountService`. Every balance is calculated before presentation. The preview renders the result in Razor. The download recalculates the model from the same immutable ledger and passes it to `IStatementPdfService`. The statement reference is derived from account ID and the inclusive dates. The generation date records the UTC date of the request.

## Ledger rules

- The initial balance is a start-of-day snapshot. Earlier dates are outside recorded history.
- Use `DateOnly` for both ends of the period and compare by posting date. Use the ordinal transaction ID to break ties. Value dates are informational.
- Use positive `decimal` amounts with an explicit direction. Supported currencies have two fractional digits. The statement service checks amounts and currency consistency before applying posting rules.
- Apply historical posted debits and credits to the snapshot for the opening balance. Then accumulate period credits and debits and compute each running balance. Closing balance is opening balance plus period credits minus period debits. An empty statement carries forward the opening balance.

## HTTP and rendering

| GET route | Result |
| --- | --- |
| `/` | Customer, account, and dates |
| `/statements` | Selection with optional previous account and dates |
| `/statements/preview` | Ledger summary and table for the selected period |
| `/statements/download` | PDF attachment from the same statement calculation in local Development |
| `/statements/download/redacted` | Same statement with postal address and fictional IBAN redacted |

The controllers validate the account and date parameters. Preview and download responses use `Cache-Control: no-store`. The download checks both connection endpoints for loopback addresses and accepts a local Host header. MVC has a global antiforgery filter for unsafe methods. All four demo endpoints are read-only.

The IronPDF adapter reads a fixed template path under the content root, encodes all dynamic text, and supplies only program-generated markup for transaction rows. The print stylesheet keeps each row together and exposes the table header to Chromium's page layout. Renderer margins reserve space for the recurring header and footer. `{page}` and `{total-pages}` are resolved by IronPDF. The service disposes each PDF document and limits concurrent Chromium renders with a semaphore. The download reports a recoverable error if rendering fails and logs only the exception type. [IronPDF pagination](https://ironpdf.com/how-to/html-to-pdf-page-breaks/) · [IronPDF page numbers](https://ironpdf.com/how-to/page-numbers/)

The sample assumes a loopback Development environment with synthetic data. Real account access would require authentication, account-level authorization, audit controls, secure storage and transport, and regulatory review.

The redacted download uses the same renderer and applies `RedactTextOnAllPages` to the address lines and IBAN before serializing the document. The service checks that it can locate each field and that the extracted text contains none of them after redaction. The integration test reopens the resulting PDF bytes to check that the fields are absent and the balances and transaction references remain. [IronPDF redaction guide](https://ironpdf.com/tutorials/pdf-redaction-csharp/)
