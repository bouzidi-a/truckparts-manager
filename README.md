# TruckParts Manager — Gestion de magasin de pièces poids lourds

A desktop application for managing a store that sells spare parts for European trucks:
**Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco**, plus
component makers such as **ZF, Knorr-Bremse, WABCO, Bosch, Sachs, Mann-Filter, Febi**.

> Status: **Stages 0 to 6 done** (foundations; articles, stock, emplacements, search, labels; clients and
> suppliers; counter sales, sale documents, payments, cash register, printing; full A4 invoice editor; purchases;
> reports, dashboard, stock counts, detailed locations). Waiting for the owner's check; next: **Stage 7 — Go-live**.
> See [CHANGELOG.md](CHANGELOG.md).

## Run the application

Requires the **.NET 10 SDK** on Windows.

```
dotnet run --project src/TruckParts.App
```

**Update and start in one double-click:** `MettreAJour.cmd` gets the latest version (from GitHub, or from an
update file `*.bundle` saved in the project folder, Downloads or Desktop when GitHub is blocked), builds and starts
the app, and puts two desktop shortcuts: « TruckParts Manager » opens the app directly (no console window) and
« Mettre à jour TruckParts » runs the update again. The installed branch is remembered: `MettreAJour.cmd -Branche
option-design` once, then the update shortcut keeps that branch (default `main`). `MettreAJour.cmd -Diagnostic` checks
the GitHub connection.

On first launch the app asks for the store name and creates the administrator account.

**Files to sell:** `powershell -ExecutionPolicy Bypass -File installeur\Publier.ps1` makes the folder « Ready to sell »
on the Desktop: `Installation TruckParts Manager <version>.exe` (installer for the Windows user, no administrator
rights; Start menu and Desktop shortcuts; uninstall from Windows Settings; store data kept), `TruckParts Manager.exe`
(the program alone, nothing else to install), `Lisez-moi.txt` for the buyer and `Licences tierces.txt`. Installer
options: `/silencieux`, `/dossier="C:\…"`, `/sansbureau`.

**Activation per PC:** on a PC without a key the app shows its « Code de ce PC », three 5-character segments built from
the Windows install ID, the motherboard and the system disk (`Activation.cs`); the key is the ECDSA P-256 signature of
that code (`src/TruckParts.Domain/Licence.cs`, which holds only the public key). A key stays valid while ≥ 2 of the 3
segments match (one part may be replaced); the licence is re-checked away from startup (`GardeLicence`) and the public
key is fingerprint-checked against a swap.
Keys are made with the seller's key maker (`outils/GenerateurCles`, rebuilt with `installeur\Publier.ps1 -Generateur`)
in the private Desktop folder next to `cle-secrete.pem`. The secret key is never in this repository nor in « Ready to
sell »; the key saved on the PC is `licence.cle` in the data folder.
Tests: `dotnet test`. Architecture and conventions: [docs/12-architecture.md](docs/12-architecture.md).

## Documents

| # | File | What it covers |
|---|------|----------------|
| 1 | [docs/01-vision.md](docs/01-vision.md) | Goal, users, scope, what is *in* and *out* |
| 2 | [docs/02-industry-research.md](docs/02-industry-research.md) | What Renault Trucks, Volvo, MAN, ZF and TecDoc teach us, and the features that follow |
| 3 | [docs/03-modules.md](docs/03-modules.md) | Every module ("window") in detail: Articles, Clients, Fournisseurs, Vente comptoir, Achats, Caisse, Rapports… |
| 4 | [docs/04-data-model.md](docs/04-data-model.md) | Main entities and their fields |
| 5 | [docs/05-ui-guidelines.md](docs/05-ui-guidelines.md) | Layout, navigation, keyboard shortcuts, printing |
| 6 | [docs/06-roadmap-stages.md](docs/06-roadmap-stages.md) | Build stages (Stage 0 → Stage 7) with deliverables and "done" criteria |
| 7 | [docs/07-open-questions.md](docs/07-open-questions.md) | Decisions we still need from the owner |
| 8 | [docs/08-document-types.md](docs/08-document-types.md) | All 26 printed documents (ticket, devis, proforma, BL, facture, récapitulative, avoir…), their flow, legal fields, numbering |
| 9 | [docs/09-rayons-emplacements.md](docs/09-rayons-emplacements.md) | Rayons and storage locations: location codes, zones, store map, labels, put-away rules |
| 10 | [docs/10-open-source-research.md](docs/10-open-source-research.md) | European open-source ERP/POS projects (Odoo, Dolibarr, Tryton, Axelor, metasfresh, iDempiere…), what we borrow, licences, build vs adopt |
| 11 | [docs/11-editeur-factures.md](docs/11-editeur-factures.md) | Invoice editor: the owner designs the A4 facture alone (logo, name, title, shape, columns, texts) |
| 12 | [docs/12-architecture.md](docs/12-architecture.md) | Stack (.NET 10, WPF, SQLite / PostgreSQL), projects, data folder, commands, coding conventions |
| 13 | [docs/13-multi-postes.md](docs/13-multi-postes.md) | Several PCs: server PC with PostgreSQL, setup script, what is shared, backups, how it works |
| 14 | [docs/14-mise-en-service.md](docs/14-mise-en-service.md) | Going live: checklist, data checks and duplicate merge, opening figures, switching plan, training |
| 15 | [docs/15-catalogues-fournisseurs.md](docs/15-catalogues-fournisseurs.md) | Supplier price lists: import, matching with our articles, price updates, comparison, margin alerts |
| 16 | [docs/16-copie-hors-magasin.md](docs/16-copie-hors-magasin.md) | Off-site backup: encrypted copy to Google Drive / OneDrive / USB / network, passphrase, alerts, restore |
| 17 | [docs/17-arabe.md](docs/17-arabe.md) | Arabic: bilingual invoices (amount in words in Arabic) and the interface in Arabic per user |
| 18 | [docs/18-design.md](docs/18-design.md) | Design: new look, palette Ctrl+K, notifications, dashboard, themed dialogs |
| 📖 | [docs/catalogue/catalog.pdf](docs/catalogue/catalog.pdf) | **Feature catalogue (book, French + English)**: every function of the app, where to find it, rights, shortcuts, glossary. Regenerate with `python3 docs/catalogue/generer_catalogue.py` |

**Store context (confirmed):** Algeria · no TVA charged · amounts in DA · invoices always A4,
designed by the owner.

## One-sentence summary

A fast, offline-first, multi-window desktop app where the counter clerk can find a truck
part by **any** reference (internal, OE Renault/Volvo/MAN, aftermarket, barcode, or
vehicle), sell it in seconds, and where the owner sees stock, debts, and margins at a glance.
