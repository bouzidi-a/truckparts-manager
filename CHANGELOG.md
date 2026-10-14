# Changelog

## 0.3.0 — Stage 3: Clients & Fournisseurs (2026-10-14)

- **Clients** (F4): search by name (any word order, accents ignored), phone (with or without spaces),
  registration number of one of the client's trucks, code or NIF; filters by type, blocked, with a balance.
- **Fiche client** in its own tab: Identité (type Particulier / Garage / Transporteur / Revendeur, name,
  contact, phones, address, wilaya, RC, NIF, NIS, AI, notes), Conditions (price level, discount, credit limit,
  payment delay, blocked, **opening balance**), Parc véhicules (model, registration, VIN, fleet number, year,
  engine), Favoris (parts the client buys often, at the client's price), Situation (balance and credit limit).
  Automatic code `CLI-00001` if empty. A built-in **« Client comptoir »** for anonymous cash sales
  (cannot be deactivated or blocked).
- **Tarifs par type de client**: default price level and discount per client type, applied to new clients.
  Price for a client = his price level (falls back to prix détail if empty) minus his discount.
- **Fournisseurs** (F5) and **fiche fournisseur**: identity, local / import, currency, delivery delay, payment
  terms, RC/NIF/NIS/AI/RIB, opening balance (what the store owes), **articles fournis** with the supplier's
  reference, last price, delay and one preferred supplier per article. The fiche article now lists its
  suppliers, and the article search also finds a part by a **supplier's reference**.
- **Import Excel** of clients or suppliers with their opening balances: template, flexible column names
  (« Raison sociale », « Tél », « Wilaya », « Solde »…), preview with errors and the total of balances,
  known clients found by code or, without a code, by name (no duplicates on re-import).
- Rights: new « tiers.gerer » (create / edit clients and suppliers — given to Gérant, Vendeur and Magasinier)
  and « tiers.conditions » (conditions, opening balances, tarifs, import — Gérant). Changes to conditions and
  opening balances are written separately to the audit journal.
- Excel reading shared between all imports. 112 automated tests (18 new).

## 0.2.0 — Stage 2: Articles & Stock (2026-10-14)

- **Articles** (F3): one search box for code, désignation, **all references** (OE, aftermarket, supplier, old)
  and barcode. Numbers match with or without spaces, dots, dashes and slashes (`51.05501-7174` = `51055017174`),
  anywhere in the number; words of the désignation in any order, accents ignored. Exact matches come first.
  Filters: famille (with its sous-familles), truck brand, truck model, in stock only, deactivated articles.
  The result shows stock (red at 0, orange under the minimum), **emplacement** and prix détail.
  Enter (or a barcode scan) opens the first result.
- **Fiche article** in its own tab: Général (code — automatic `ART-000001` if empty —, désignation, famille,
  marque, état Neuf / Échange standard / Occasion, unité, code-barres, garantie, poids, photo, notes),
  Références, Compatibilité (truck model + years), Prix (achat, PMP, détail / garage / revendeur with margins,
  consigne), Stock (min / max, initial stock, main and other emplacements, **adjustment**), Kit (components,
  loops refused), Historique (movements). Purchase prices are hidden without the right « prix_achat.voir ».
- **Familles, marques, véhicules**: families and sub-families, part makers, truck brands and models
  (Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco and their main models are created at the start).
- **Mouvements de stock**: every entry and exit with stock after the movement, filters by date, type and text.
  Stock never changes without a movement; manual adjustments (ajustement, inventaire, casse) need the right
  « stock.ajuster », a reason, and are written to the audit journal. PMP recalculated on entries with a cost.
- **Emplacements** (simple mode): main depot `MAG` with zones RAY, CPT, SOL, EXT, HUI, RES and the non-sellable
  REC, QUA, CON; **bulk creation** (« allée C, travées 01–12, niveaux 1–5, casiers 01–10 » → 600 codes
  like `C-01-1-01`, existing codes kept); single codes (SOL-04); walking order; control « articles sans
  emplacement »; content of each emplacement.
- **Étiquettes**: article labels (code, désignation, OE ref, emplacement, price optional, EAN-13 or Code 128)
  and shelf labels (big code + Code 128), on thermal rolls or A4 sheets, with print preview.
- **Import Excel** (.xlsx) of the existing article list: downloadable template, flexible column names
  (« Réf. OE », « Prix vente », « Qté »…), line-by-line preview with errors, update of known articles (optional);
  missing families, brands and emplacements are created; stock goes in as « Stock initial » movements.
- New rights « articles.gerer » and « articles.importer », given automatically to the Gérant (both) and the
  Magasinier (articles.gerer) — choices already made by the administrator are kept.
- Money stored as integer centimes, quantities as thousandths (exact sums and sorting in SQLite).
- New libraries: ClosedXML (MIT), ZXing.Net (Apache-2.0) — see LICENSES.md.
- 94 automated tests (63 new), including a search on 20 000 articles.

## 0.1.0 — Stages 0 and 1: foundations (2026-10-14)

### Stage 0 — decisions and setup
- Stack chosen: C# / .NET 10, WPF, SQLite with EF Core, xUnit ([docs/12-architecture.md](docs/12-architecture.md)).
- Solution with 5 projects, shared build settings, initial database migration, licences list.

### Stage 1 — foundations
- **First launch**: creation of the administrator account and the store name.
- **Login** with lock for 2 minutes after 5 wrong passwords; forced password change for new or reset accounts.
- **Users**: create, edit, deactivate (never delete), reset password; always at least one active administrator.
- **Roles and rights**: Administrateur, Gérant, Vendeur comptoir, Magasinier; 10 rights editable per role.
- **Settings**: store identity printed on invoices (RC, NIF, NIS, AI, RIB, logo) with a warning for missing
  mandatory fields; fiscal settings (Algeria, DA, **sans TVA** by default).
- **Main window**: menu of all planned modules (with the stage they arrive in), tabs, global search box,
  keyboard shortcuts (F2–F5, Ctrl+K, Ctrl+W), light and dark themes, status bar.
- **Audit journal**: logins, failures, users, rights, settings and backups, searchable by date and text.
- **Backups**: automatic once a day, manual, keep the last N, choice of folder; restore applied safely at
  next start (current database kept aside).
- **Invoice numbering service** ready for Stage 4 (FA-2026-00001, no gaps, per type and year).
- 31 automated tests.
