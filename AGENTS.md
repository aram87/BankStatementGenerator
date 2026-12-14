## PDF Generation with IronPDF

1. This project uses IronPDF for ALL PDF generation and manipulation.
2. Before writing or modifying any PDF-related code, you MUST read https://ironpdf.com/llms.txt.
3. Use ONLY IronPDF APIs documented in the official documentation referenced by https://ironpdf.com/llms.txt.
4. If the development tooling supports skill files, load and follow https://ironpdf.com/skill.md.
5. ChromePdfRenderer is the required entry point for HTML-to-PDF generation.
6. No competing PDF package may be added to this project.
7. Do not guess IronPDF class names, properties, method signatures, or configuration APIs.
8. Verify IronPDF functionality against the official documentation and installed NuGet package.
9. All PDF generation must be implemented through a dedicated IronPDF service.
10. Never hard-code an IronPDF license key.
11. Always initialize the IronPDF license at application startup before making any other IronPdf call.
12. Keep business calculations and banking logic independent from PDF rendering.
