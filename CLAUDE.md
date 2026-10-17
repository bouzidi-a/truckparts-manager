# TruckParts Manager — instructions for Claude

Desktop app (Windows) to manage a truck-parts store in **Algeria**: Renault Trucks, MAN, Volvo and other EU trucks.
The owner reads English, the app's interface is in **French**.

## Read first
- `README.md` (index), `docs/06-roadmap-stages.md` (stages and status), `docs/12-architecture.md` (stack, commands, conventions).
- Specs per area: articles/stock `docs/03-modules.md` M1 + `docs/09-rayons-emplacements.md`, documents `docs/08-document-types.md`,
  invoice editor `docs/11-editeur-factures.md`, data model `docs/04-data-model.md`.

## Rules that matter
- **Git identity — always check before the first commit:** this repo must commit as
  `bouzidi-a <258600853+bouzidi-a@users.noreply.github.com>`. Run
  `git config user.name bouzidi-a` and `git config user.email 258600853+bouzidi-a@users.noreply.github.com`
  if they differ. Never commit with `abdobouzidi64@gmail.com` (it belongs to another GitHub account of the owner).
- **Store context (confirmed):** Algeria, **no TVA charged**, amounts in DA, invoices always A4 and designed by the owner.
- Work **stage by stage**; the owner checks each stage before the next one. New stage work goes on its own branch
  (e.g. `etape-2-articles`), `main` keeps the last validated stage.
- Every stage ends with: build without warnings, all tests passing, `CHANGELOG.md` and the status table in
  `docs/06-roadmap-stages.md` updated.
- Code identifiers and UI texts in French, docs in English.
- **Two databases** (Stage 7): SQLite (one PC) and PostgreSQL (several PCs). Every model change needs a migration in
  `src/TruckParts.Data` **and** `src/TruckParts.Data.Postgres` (docs/12, docs/13); no engine-specific SQL.
- **Arabic interface** (docs/17): every new text written in a view needs its line in
  `src/TruckParts.Domain/Traductions/ar.txt` (a test lists the missing ones); texts built in code use `Traduction.T`. Services return `Resultat`, check rights with
  `SessionUtilisateur.Peut(...)` and write to the audit journal for sensitive changes.

## Build and test
```
dotnet build TruckParts.sln
dotnet test
```
With `TRUCKPARTS_TEST_POSTGRES` set (docs/13), `dotnet test` runs the same tests on PostgreSQL.
On Linux (cloud), the WPF project needs `-p:EnableWindowsTargeting=true` to build and the app cannot be run;
test the Domain/Data/Services layers with xUnit and keep the XAML simple and consistent with existing views.
