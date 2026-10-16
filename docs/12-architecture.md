# 12 — Architecture & conventions (Stage 0)

Decisions taken at Stage 0. They apply to all later stages.

## Stack

| Choice | Value | Why |
|--------|-------|-----|
| Language / runtime | **C# on .NET 10 (LTS, supported until Nov. 2028)** | Long-term support, fast, native Windows |
| Interface | **WPF** (Windows desktop) | Rich forms and grids, strong printing for A4 invoices and tickets |
| Pattern | **MVVM** with CommunityToolkit.Mvvm | Screens stay thin; logic is testable |
| Database | **SQLite** file (one PC) or **PostgreSQL 17** (several PCs, Stage 7) through **Entity Framework Core 10** | Zero installation on one PC; the same model on a store server ([13](13-multi-postes.md)) |
| Tests | **xUnit**, run on a real temporary SQLite file, and on PostgreSQL when `TRUCKPARTS_TEST_POSTGRES` is set | Same engines as production |

## Projects

```
TruckParts.sln
├── src/TruckParts.Domain     Entities, permissions, settings sections, Resultat (no dependencies)
├── src/TruckParts.Data       EF Core DbContext, SQLite migrations, AppPaths, database initialiser,
│                              connection (local / server), CopieBase
├── src/TruckParts.Data.Postgres  PostgreSQL migrations (several PCs)
├── src/TruckParts.Services   Business rules: auth, users, settings, audit, backup, numbering,
│                              catalogue (articles, référentiels, Excel import), stock, emplacements, labels,
│                              tiers (clients, fournisseurs, tarifs par type, Excel import)
├── src/TruckParts.App        WPF application: windows, views, view models, themes
└── tests/TruckParts.Tests    Unit tests of the services
```

Dependencies only go downwards: App → Services → Data → Domain. The services never reference WPF.

## Where the data lives

`%LOCALAPPDATA%\TruckPartsManager\`

| Item | Path |
|------|------|
| Database | `truckparts.db` |
| Automatic backups (default) | `Sauvegardes\truckparts_AAAA-MM-JJ_hh-mm-ss.db` |
| Logo and images | `Images\` |
| Error log | `Journaux\erreurs_AAAA-MM.log` |
| Pending restore | `restauration_en_attente.db` (applied at next start) |
| Where the database is (per PC) | `connexion.json` (local, or the store server; password encrypted with DPAPI) |

For tests or trials, the environment variable `TRUCKPARTS_DATA_DIR` points the app to another folder.

## Commands

Build and run:
```
dotnet build TruckParts.sln
dotnet run --project src/TruckParts.App
```

Run the tests:
```
dotnet test
```

Add a database migration after changing an entity (tool installed locally by `dotnet tool restore`):
```
dotnet tool run dotnet-ef migrations add NomDeLaMigration -p src/TruckParts.Data -s src/TruckParts.Data -o Migrations
dotnet tool run dotnet-ef migrations add NomDeLaMigration -p src/TruckParts.Data.Postgres -s src/TruckParts.Data.Postgres -o Migrations
```
Every model change needs **both** (SQLite and PostgreSQL). Migrations are applied automatically when the app starts.

Run the tests on PostgreSQL too (see [13](13-multi-postes.md) for a Docker test server):
```
set TRUCKPARTS_TEST_POSTGRES=Host=127.0.0.1;Port=55432;Username=postgres;Password=tp-test
dotnet test
```

## Conventions

- **Language**: code identifiers and UI texts in **French** (the domain is French: facture, avoir, consigne…);
  docs in English.
- **Errors for the user**: services return `Resultat` (Ok / message in French); exceptions are only for bugs,
  and are written to the error log.
- **Rights**: every sensitive service method checks `SessionUtilisateur.Peut(permission)` itself,
  even if the screen is hidden — the UI is never the only protection.
- **Audit**: every sensitive change writes a line with `AuditService` (who, what, when, which PC).
- **Passwords**: PBKDF2-SHA256, 600 000 iterations, random salt; never stored or logged in clear.
- **Dates**: stored in UTC, shown in local time, French format (dd/MM/yyyy).
- **Money (decided in Stage 2)**: `decimal` in C#, stored as integer **centimes** (`long`) by `CentimesConverter`,
  applied to every `decimal` property by convention (so SQLite sums and sorts exactly). Rounding: nearest centime,
  0.005 → 0.01. **Quantities and weights** are also `decimal`, stored as integer **thousandths** (`MilliemesConverter`,
  3 decimals: 1.5 L of oil) — set per property in `TruckPartsDbContext`.
- **Enums** (état, type de référence, zone, mouvement) are stored as their name (text), readable in the database.
- **Search**: `Normalisation.Reference` (letters and digits only, uppercase, no accents) is stored next to every code
  and reference number (`CodeNormalise`, `NumeroNormalise`, indexed); désignations are stored uppercase without accents.
- **Excel imports** share `Excel/LecteurExcel` (header row detection with synonyms, number parsing, template).
- **Balances (from Stage 3)**: clients and suppliers carry a `SoldeInitial`; the displayed balance is the
  opening balance until documents and payments are added (Stage 4 for clients, Stage 5 for suppliers).
- **Purchases (Stage 5)**: one `DocumentAchat` table for BCF, BR, FF, BRF and BS (`AchatService`). A reception spreads its
  frais d'approche over the lines (by value, weight or quantity, last centime on the biggest line), stores the coût de
  revient per unit and enters stock through `StockService.Appliquer` (so the PMP follows). A supplier invoice either takes
  over receptions (`SensSolde` 0, no double stock or debt) or is a direct invoice (acts as a reception). Supplier balance =
  opening balance + Σ(SensSolde × montant) − Σ(payment direction × amount) (`ComptesFournisseurs`); cash payments to
  suppliers belong to the open cash session and lower the expected cash of the Z report.
- **Reports (Stage 6)**: `RapportService` returns a `TableauRapport` (columns with a format, rows, total) that the
  screen shows, `ExportRapport.VersExcel` writes with real numbers, and `ExportRapport.PourImpression` turns into a
  template for the A4 print engine. Sales = valid tickets, BL and direct invoices that moved stock, minus avoirs
  (invoices of tickets/BL never count twice); turnover excludes consignes; margin = line total − quantity × cost at sale.
- **Stock counts (Stage 6)**: `InventaireService` — the expected stock of a line is read when the line is counted, and
  validation applies the difference (not the counted value), so sales made during a count are kept.
- **Detailed locations (Stage 6)**: `ArticleEmplacement.Quantite` is used when `ReglagesStock.ModeDetaille` is on.
  `StockService.Appliquer` then puts entries at the given destination (or the main location, or `REC`) and takes exits
  from the main location first, then the other sellable ones in walking order. The article total (`StockQte`) stays
  the sum of all its locations, `REC` included (the docs/09 idea of counting only sellable zones is not applied, so
  that a reception is sellable at once as in simple mode). Transfers are `Transfert` movements with source and
  destination; removing a location from an article moves its quantity to the main one.
- **Sales (Stage 4)**: one `Document` table for all sale documents; `SensSolde` (+1 sale, −1 avoir / consigne
  return, 0 offers and invoices of tickets/BL) and `MouvementeStock` say what a validated document did. Validation
  runs in one transaction and takes its number there (`NumerotationService.PrendreAsync`), so a refused sale never
  consumes a number. Client balance = opening balance + Σ(SensSolde × net) − Σ(payment direction × amount),
  computed in memory (`ComptesClients`). Tickets, receipts and Z reports (80 mm) use WPF `FlowDocument` in
  `ImpressionDocuments`.
- **A4 printing (Stage 4b)**: templates (`ModeleDocument`, one `ModeleVersion` per save, content = `ModeleContenu` in
  JSON, enums as text). `MiseEnPage.Composer` (Services, no WPF) turns a template + `DonneesImpression` into pages of
  positioned shapes in mm (`FormeTexte`, `FormeRectangle`, `FormeTrait`, `FormeImage`, `FormeCode`); `RenduModele`
  (App) draws those shapes for the editor, the preview and the printer, so all three are identical. A document keeps
  `ModeleVersionId` from its first print; reprints use it. Template images live in the `Images` folder (file name in
  the element) — no separate `ImageModele` table.
- **Stock**: never changed directly — always through `StockService.Appliquer`, which writes a `MouvementStock`
  with the stock after the movement and updates the PMP on entries with a cost.
- **Numbering**: `PREFIXE-ANNEE-NNNNN` from `NumerotationService`, number taken at validation (no gaps).
- **Several PCs (Stage 7)**: on PostgreSQL every transaction takes one advisory lock first (`VerrouEcriture`), so
  validations of two PCs never interleave; `IVersionne` rows (articles, locations, counters, documents) carry a
  `Version` concurrency token. Never write raw SQL that only one of the two engines understands; use EF Core.
- **Nothing validated is deleted**: users are deactivated, documents are cancelled by a correcting document.
- **Git**: this repository commits as `bouzidi-a` (local git config). One commit per finished stage or feature.

## Third-party packages

See [LICENSES.md](../LICENSES.md). Only permissive licences (MIT, Apache-2.0, BSD) are allowed.
