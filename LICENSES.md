# Third-party components

Only permissive licences are used, so the application can stay private or be sold later
(see [docs/10-open-source-research.md](docs/10-open-source-research.md) §4).

| Component | Used for | Licence |
|-----------|----------|---------|
| .NET 10 runtime, WPF | Application platform | MIT |
| Microsoft.EntityFrameworkCore.Sqlite / .Design | Database access and migrations | MIT |
| Microsoft.Data.Sqlite / SQLitePCLRaw | SQLite driver | MIT (SQLite itself: public domain) |
| Microsoft.Extensions.DependencyInjection | Service container | MIT |
| CommunityToolkit.Mvvm | MVVM helpers (properties, commands, messages) | MIT |
| ClosedXML 0.105 (with ClosedXML.Parser, DocumentFormat.OpenXml, ExcelNumberFormat, RBush) | Excel import of articles and the import template | MIT |
| SixLabors.Fonts 1.0.0 (pulled in by ClosedXML) | Text measuring inside ClosedXML | Apache-2.0 (do not move to 2.x: different licence) |
| ZXing.Net | Barcodes on labels (Code 128, EAN-13) | Apache-2.0 |
| xUnit, Microsoft.NET.Test.Sdk, coverlet | Tests only (not shipped) | Apache-2.0 / MIT |

| System.Management | Numéros de série matériel (activation) | MIT |

Icons come from the Segoe Fluent Icons / Segoe MDL2 Assets fonts that are part of Windows.
