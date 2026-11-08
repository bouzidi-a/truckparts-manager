# Changelog

## Unreleased

## 0.15.1 — One copy at a time (2026-11-08)

- **One copy at a time**: clicking the icon while TruckParts is already open brings the open window to the front
  instead of opening a second copy. On a new PC, two copies started together (installer « Lancer » + desktop icon)
  created the database at the same time and one failed with « Impossible d'ouvrir la base de données … Clients.Code ».
## 0.15.0 — Ready to sell: installer, activation, simpler article and sale screens (2026-11-03)

- **Lists**: date and time columns wide enough for « jj/mm/aaaa hh:mm » everywhere; the Devis list title no longer reads
  « Deviss »; list titles and totals lines translated in Arabic.
- **Unit of an article: U or JEU**: a drop-down instead of free text, « U » by default (an older article with
  another unit keeps it as a third choice).
- **Fixed product subtitle**: the sidebar and the login window show « Gestion pièces poids lourds » under the name;
  the store's own name (Paramètres › Société) stays on the dashboard and the printed documents.
- **Articles list without the side box**: the « Article choisi » card is gone, the list takes the full width (stock,
  location, sale price, state and family are columns); a hint under the list recalls double-click, right-click and
  Ctrl+Entrée.
- **Not enough stock in a sale: fix it right there**: adding a part with too little stock (sale, not a quote) no
  longer adds it with a warning at the bottom; a panel opens under the search box with the real quantity to set and
  a reason, then « Corriger le stock et ajouter » (Entrée) adjusts the stock and adds the line (Échap cancels).
  Accounts without the stock right are told to ask the manager.
- **Right-click menu on articles** (Articles list): add to the sale, edit the card, correct the stock (opens the
  card on Stock), see the history (opens on Historique), copy the code or the OE reference, new article, refresh.
- **Two prices only on the article**: « Prix d'achat » and « Prix de vente » (was détail / garage / revendeur); the
  price is adjusted line by line while preparing the invoice. Clients set to garage/revendeur pricing get the sale
  price. The average cost (PMP) is shown as information; « Consigne » appears only for « Échange standard » parts.
  Lists show « Prix de vente ».
- **Article brand typed in**: the « Marque » box takes text; a known brand completes while typing, a new one is
  created at « Enregistrer » and remembered for the next articles (no duplicates: « BOSCH » reuses « Bosch »). Before,
  it was a list only, empty on a new database, so no brand could be set.
- **Article fiche: full width, large inputs on every tab**: Général, Références, Compatibilité, Prix, Stock and Kit
  fill the screen (no more width caps) and their fields use a larger font and height; the history and supplier
  tables use a larger font; bigger photo box.
- **Supplier not registering when chosen (fixed)**: choosing a supplier in Nouvel arrivage (and supplier
  payments) loaded it through a list capped at 5000 and sorted by name, so a supplier sorting past the cap (e.g.
  « kamel amer » after many others) was silently dropped and nothing was selected. It now takes the chosen supplier
  directly / loads it by id (`FournisseurService.LireResumeAsync`), whatever the number of suppliers.
- **Supplier/client picker: Enter after clicking works**: in Nouvel arrivage (and the counter-sale client
  picker), the results list now takes Enter to choose the highlighted row, not only a double-click, and the list is
  read-only so a click no longer starts editing a cell. Picking a supplier like « kamel amer » by click + Enter now
  registers it.
- **Activation harder to bypass**: the « Code de ce PC » is now built from three hardware IDs (Windows install,
  motherboard, system disk), not one, so copying a single registry value no longer clones a PC. A key keeps working
  as long as at least two of the three still match, so replacing one part (disk or board) does not need a new key;
  replacing two does. The licence is also re-checked discreetly away from startup, and the program checks its own
  public key has not been swapped. The seller's key maker warns when a PC code was already used for another client.
- **Activation per PC**: the program does not open on a PC without its activation key. It shows the « Code de ce PC »
  (copy button) to send to the seller, who returns the key made for that PC only (signed with the seller's secret key;
  the program holds only the public key, so a copy of the program cannot make keys). Seller's key maker:
  `outils/GenerateurCles` (code of the PC → key, « Copier le message pour le client », record of every key in
  `cles-donnees.csv`). Buyer's « Lisez-moi » explains the activation.
- **Installer and files to sell** (`installeur\Publier.ps1` → « Ready to sell » folder on the Desktop): one installer
  .exe (French window, no administrator rights, installs to `%LOCALAPPDATA%\Programs\TruckParts Manager`, Start menu
  and Desktop shortcuts, entry in Windows « Applications installées », update over an older version, uninstaller that
  keeps the store data), the program as one self-contained .exe (Windows 10/11 64-bit, no .NET to install), a
  « Lisez-moi » for the buyer and the third-party licences.
- **One-click update** (`MettreAJour.cmd` + `MettreAJour.ps1`): gets the latest version from GitHub, or from a
  `.bundle` update file when GitHub cannot be reached; local edits are stashed; builds in Release, starts the app
  and creates a desktop shortcut. `-Diagnostic` checks DNS, port 443 and git proxy settings.
- `MettreAJour.cmd -Branche etape-5-achats` installs a stage branch to try it in the store (default: `main`, the last
  validated stage; it was the old `main-acavkg`, so a double-click installed a very old version).

## 0.14.0 — Option: design and user experience (2026-10-21)

Guide: [docs/18-design.md](docs/18-design.md).

- **New look**: refreshed light and dark colours, rounded controls with a focus ring, thin scrollbars, tables without
  vertical lines and with a message when empty, styled check boxes, radio buttons, date pickers, menus and tooltips.
  Search fields show an icon and a grey hint. The editable list (expense category) now shows what is typed.
- **Main window**: dark left menu with the open screen highlighted, reducible to icons (Ctrl+B, kept per PC), user
  menu (password, theme, language, log out), tabs as chips with a fade on change, « Nouvelle vente (F2) » button.
- **Palette Ctrl+K**: find a part (stock and price shown), a screen or an action from anywhere; Enter shows the part
  chosen in the article list, Ctrl+Enter adds it to the counter sale.
- **Choose, then confirm**: in Articles, Enter only chooses the article (« Article choisi » panel with stock, price,
  location); Ctrl+O / double-click opens the card, Ctrl+Enter adds it to the sale. In the counter sale, Enter (or a
  click) chooses the part and Enter again adds it, even for a single exact match.
- **Search, everywhere articles are searched**: each word can match the designation, code, references, barcode,
  **family**, **brand**, a **compatible truck** or the **location** (« A19 », « A-19 », « A3 » for A-03), in any order
  (« plaquette man a19 »). The counter sale now searches **while typing**; Enter adds the chosen part.
- **OE reference first** in the article list, the counter sale and the palette; the store code comes after it.
- **Logo**: a white truck with an amber gear on a blue tile, used as the program icon (taskbar, title bars, desktop
  shortcut), in the left menu and on the login window (`docs/logo/generer_logo.py` regenerates it).
- **Desktop shortcuts**: « TruckParts Manager » now opens the app directly, without the console window; the update
  has its own shortcut « Mettre à jour TruckParts ». The updater remembers the installed branch instead of going back
  to `main` (which had silently reinstalled the old stage 4b version).
- **Counter sale screen**: the totals box is gone, the lines table fills the screen; under it, two slim lines (note,
  « Ventes en attente », totals; then payment mode, Net à payer, « En attente (F8) », « Encaisser (F9) »). **No more
  « Encaissement » window**: F9 validates in the chosen mode (Espèces with « espèces données » and change, Chèque with
  number/bank/date, Carte, Virement, À crédit). Mixed payments of one sale are no longer entered at the counter.
- **No more « Frais d'approche » box** in the purchase screens (Nouvel arrivage, Réceptions, Factures fournisseurs):
  the lines table takes the whole width. Costs already saved on old receptions are kept.
- **Automatic simple codes**: new suppliers, clients and articles get a plain number (1, 2, 3… continuing the existing
  counter); the « Code » box is read-only and shows « Automatique » (the Excel import can still bring codes).
- **Nouvel arrivage fixed**: Enter on the supplier works even right after typing (or opens the whole list when the box is
  empty, also with ↓ or the list button); parts appear while typing; with no match the list stays open with
  « Nouvel article… ». Same Enter fix for the client box of the counter sale.
- **Factures: « Modifier » and « Supprimer »**. « Modifier » opens the facture in Vente en comptoir to add or remove
  parts: not yet paid, the new facture replaces it (rectificative); already paid, it is first cancelled by a full avoir
  (parts back in stock, money refunded to the counter customer or credited), then reopened with the same customer and
  lines. « Supprimer » cancels the whole facture by an avoir (a numbered facture is never erased).
- **No more tickets at the counter**: « Ticket » is no longer offered in « Vente en comptoir » and the « Tickets » menu
  entry is gone (facture, BL, devis, proforma and bon de commande remain; old tickets stay in the data).
- **Discounts**: every line starts at 0 % (« Remise % » editable in the table); new « Remise sur le total (%) » under
  the lines, combined with each line's discount (5 % then 10 % → 14,5 %) so totals, margins and reports stay exact.
- **Choosing another client**: « Autre client (F4) » with a « Liste des clients » button (F4 or ↓ opens the whole list).
- **Nouvel arrivage** (menu, under Vente en comptoir): a reception without order — choose the supplier, then each part:
  quantity, Enter, purchase price, Enter. A part not in the list opens a « Nouvel article » form on the spot
  (designation, OE reference and brand, selling price, location): created and added without leaving the screen.
- **Purchase price in the sale lines**: a « Prix d'achat » column just before « Prix unit. » (« — » for a part never
  bought), shown only to users allowed to see purchase prices.
- **Choosing a part**: quantity, Enter, then **price** (customer's price proposed, can be changed), Enter adds the line;
  meanwhile the part's stock, the customer's price and the purchase price (for users allowed to see it) are shown, with
  a warning if the price is under the purchase price.
- **Counter sale: « Facture » is the default document** (the ticket stays in the list).
- **Quantity asked before adding a part** (counter sale, supplier orders, receptions, supplier invoices): choose the
  part, Enter → the « Quantité » box (1 selected, or the « 3*F1 » quantity) → type the quantity → Enter adds the line.
  A single exact match is no longer added at once.
- **Print preview fits the screen** (laptops included) and opens with the whole page visible.
- **Consigne line under a part** is shorter: « Consigne 27 000,00 DA × 1, rendue au retour de l'ancienne pièce »
  (templates still using the old text get the new one; the text can be changed in the template editor).
- **« Enregistrer » closes the article card** and goes back to the screen it was opened from (usually the article list),
  with the saved article selected and a « Modifications enregistrées. » notification. Closing any tab now goes back to
  the screen shown before it.
- **Simple shelf codes for a store**: one capital letter and three digits (`A019`). « a19 », « A-19 », « a 019 » are
  written `A019`; a series with a letter and numbers only creates A001, A002… Special zones (REC, QUA, CPT…) and older
  detailed codes (A-03-2-05) keep working, and a code is always found as typed first.
- **Type a new location in the article card**: a location that doesn't exist yet is created on « Enregistrer » (as the
  Excel import already did); a deactivated one is reactivated. No detour through « Emplacements ».
- **Article card, Stock tab**: « Réglages du stock et emplacements » (saved with « Enregistrer », no reason needed) is
  separated from « Correction manuelle du stock », opened only with « Corriger le stock… ». The correction starts from
  the current stock, shows the gap (« Écart : −7 »), stays disabled until the quantity changes and a reason is typed,
  and shows its errors inside its own card; editing a location or saving clears an old correction error.
- **Clearer, bolder text**: Segoe UI 14, darker colours, bold titles, labels, buttons and table headers, chosen row
  highlighted with an accent bar. Numbers keep their thousands space in Arabic (« 4 200,00 », no longer « 200,00 4 »).
- **Notifications** in the corner for success messages; **dialogs** in the app's colours instead of Windows message
  boxes (dark theme and Arabic included).
- **Dashboard** redesigned (quick actions, figure cards, chart with today highlighted and the period total); the
  development stage list is removed. **Login window** with a brand panel.
- Fixed: the test « every text of every view is translated » did not check anything; it does now, and all new texts
  have their Arabic line.

## 0.13.0 — Option: Arabic (2026-10-17)

Guide: [docs/17-arabe.md](docs/17-arabe.md). Wording: Algerian commercial usage.

- **Bilingual documents**: store name, activity and address in Arabic (Paramètres › Société); new starter template
  **Bilingue** for every document (Arabic store band, « FACTURE — فاتورة », two-line FR / AR column headers, bilingual
  totals, blocks and signatures); **amount in words in Arabic** (« خمسة وعشرون ألفا وثلاثمائة دينار جزائري ») next to
  the French one; variables `{magasin.nom_ar}`, `{document.titre_ar}`, `{total.lettres_ar}`, `{phrase.lettres_ar}`…
- Table headers and totals labels shrink to fit instead of being cut.
- **Interface in Arabic, per user**: the « ع / FR » button in the top bar; windows right to left; menu, screens,
  buttons, columns, tooltips and fixed messages translated (about 1 100 texts); printed pages and previews untouched.
  The choice is kept on the user's account; the login window uses the PC's last language.
- `traductions_ar.txt` in the data folder lets the store correct a word without rebuilding.
- 268 automated tests (30 new, including « every text of every view is translated »), on SQLite and PostgreSQL.

## 0.12.0 — Option: off-site backup copy (2026-10-17)

- **Paramètres › Sauvegarde › Copie hors du magasin** (guide: [docs/16-copie-hors-magasin.md](docs/16-copie-hors-magasin.md)):
  every backup is also written, **encrypted** (AES-256-GCM, key from a secret passphrase), to a Google Drive or
  OneDrive folder (sent to the internet by their own app), a USB key or a network share. Folders found on the PC are
  suggested. Each copy is read back and checked before it counts; the last N are kept.
- The passphrase is stored on this PC only, encrypted for the Windows account; without it a copy cannot be read.
- If a copy fails (key unplugged, drive missing), the local backup is still made, the failure is audited and a
  **warning** shows on the dashboard and the Sauvegarde screen (also after 2 days without a copy). *Copier maintenant*.
- **Restaurer depuis une copie**: passphrase + `.tpsauv` file → checked, then restored like any backup (one PC or
  server). A wrong passphrase or a damaged or cut copy is refused without replacing anything.
- Dashboard: stage list up to date (Stage 7 and options done).
- 238 automated tests (7 new), on SQLite and PostgreSQL.

## 0.11.0 — Option: supplier catalogues (2026-10-16)

- **Achats › Catalogues fournisseurs** (guide: [docs/15-catalogues-fournisseurs.md](docs/15-catalogues-fournisseurs.md)):
  - **Import** of a supplier's Excel price list: columns found by their usual names (reference and price required;
    designation, brand, OE numbers, discount, packaging, availability), prices in the supplier's currency with an
    exchange rate for comparison. Each line is **matched** with our articles: already linked, found by our code or a
    reference, found by a single OE number, several articles (left alone), or new. The preview shows old price and
    change in %; filters for new parts, price rises, errors.
  - **Apply**: the supplier's last prices are updated, found articles are linked with the supplier's reference, ticked
    new parts are created (automatic code, supplier reference and OE numbers as references, purchase price in DA,
    optional retail price = DA price × coefficient). The catalogue replaces the previous one; PMP and sale prices never
    change here. Audited.
  - **Comparer les fournisseurs**: all offers for a part by our code, any reference, an OE number or words, cheapest
    first in DA, with availability, catalogue date, our article and stock; equivalents found through OE numbers.
  - **Marges à surveiller**: articles whose cheapest supplier price leaves less than N % margin on the retail price.
- 231 automated tests (2 new), on SQLite and PostgreSQL.

## 0.10.0 — Stage 7: go-live kit (2026-10-16)

- **Paramètres › Mise en service** (Gérant), guide in [docs/14-mise-en-service.md](docs/14-mise-en-service.md):
  - **Liste de mise en service**: 24 steps in 5 groups (préparation, reprise des données, essais en vrai, formation,
    bascule). Ticking a step keeps who and when (audited), with a note; *Ouvrir l'écran* goes where the step is done;
    the list prints on A4.
  - **Contrôle des données** of the import: negative stock and missing sale price (« À corriger »); duplicate codes
    (ignoring dashes, spaces, dots), same designation and brand, price under cost, stock without cost (« À vérifier »);
    no location, no family, company without NIF, client without phone (« Conseil »); duplicate clients and suppliers
    by name, phone or NIF. *Ouvrir la fiche* from each line.
  - **Fusion of duplicates** without history: an article's references, trucks, suppliers, locations and stock move to
    the kept article (average cost recalculated, the old code stays searchable as an « ancienne » reference); a
    client's trucks, favourites and opening balance, a supplier's articles and opening balance move too. The duplicate
    is deactivated with a note, never deleted.
  - **Chiffres d'ouverture**: stock value at average cost, total owed by clients, total owed to suppliers — to compare
    with the old system on the day of the switch.
- docs/14: day-by-day switching plan (D − 14 to D + 7), training exercises for clerks, storekeeper and manager.
- 229 automated tests (4 new), on SQLite and PostgreSQL.
- **Feature book** (`docs/catalogue/catalog.pdf`, French / English) updated to v0.10: new chapters Achats and Rapports,
  the full template editor, stock counts, store map, transfers, Stage 7 documents, several PCs and go-live; the
  generator now also runs on Windows (Arial, Georgia, Segoe UI Symbol).

## 0.9.0 — Stage 7: several PCs on the store network (2026-10-16)

- **Plusieurs postes**: one PC runs PostgreSQL and becomes the store's server; the counter, storeroom and office PCs
  work on the same data over the local network (no Internet needed). One PC alone keeps its local base as before.
  Guide: [docs/13-multi-postes.md](docs/13-multi-postes.md).
- **`Serveur\PreparerServeur.ps1`** prepares the server PC after PostgreSQL is installed: database user and database,
  listening on the store network only, Windows firewall rule for that network only; prints what to type on the PCs.
- **Paramètres › Poste et base de données**: where this PC's data is, which PCs are connected, *Régler la connexion…*
  (server name or IP, port, base, user, password encrypted for the Windows session, « Ce PC est le serveur »).
  **Passage en réseau**: copy the data of this PC to the server, after a local backup, checked table by table.
- New PCs: « Ce PC rejoint le serveur du magasin… » on the first window, « Base de données / serveur du magasin… » on
  the login window. If the server cannot be reached at start-up, the app says why (password, server off, port closed,
  PostgreSQL stopped) and lets you retry or fix the settings.
- **Safe at the same moment**: validations of two PCs (sales, receptions, numbers, stock moves) run one after the
  other on the server, so document numbers stay without gaps or doubles and the stock stays exact (tested with 8
  simultaneous sales). A change computed from data another PC has just changed is refused with a clear message
  instead of overwriting it.
- **Backups on the server**: made once a day by the server PC, in the same `.db` format (a backup opens on one PC as
  well as on the server). Restoring on the server is immediate, after a safety backup. Two backups in the same second
  no longer overwrite each other.
- **Images** (logo, template images, article photos) are shared through the server.
- **Printers are per PC**: each PC keeps its own A4 and ticket printer; the rest of the print settings stays common.
- 225 automated tests (5 new), all passing on SQLite **and** on PostgreSQL 17 (`TRUCKPARTS_TEST_POSTGRES`).

## 0.8.0 — Stage 7: later documents (2026-10-16)

- **Bon de commande client** (BCC): from a quote or proforma, or typed at the counter; turned into a BL or an invoice.
  No stock is reserved in this version (the order is a document only).
- **Facture d'acompte** (FAC): advance paid on an order (cash or other mode, counted in the cash register); the final
  BL or invoice deducts the unused deposits once (« Acomptes déduits » on the print). An unused deposit can be refunded
  with an avoir; an order with an unrefunded deposit cannot be cancelled.
- **Facture rectificative**: replaces a direct invoice that has an error and **no payment, avoir or consigne yet**. The
  original is cancelled (its stock comes back), both carry a note « annule et remplace » and the change is audited.
  After a payment, use an avoir.
- **Certificat de garantie** (GR): « Garantie » button on a sold line (ticket, BL, invoice): serial number (optional),
  months taken from the article (or typed), end date, conditions from the settings; one certificate per piece sold, a
  serial number only once per article. New **Garanties** screen: search by serial number, client, article or document,
  « en cours / terminée », reprint, edit the default conditions. Printed on A4 (letter layout).
- **Lettres de relance**: new **Relances** screen (Trésorerie): clients with overdue documents (due date passed, or N
  days without due date), oldest delay, last reminder, **proposed level** (1 rappel amical → 2 relance ferme → 3 mise en
  demeure, after N days between reminders). The letter lists the overdue documents and the total due; each letter is
  kept in the history (reprint) and audited. Texts, objects and delays are editable (variables {relance.montant},
  {relance.date_limite}, {relance.delai}).
- **Bon de transfert** (BT) between depots: new **Transferts entre dépôts** screen (right « inventaire.gerer »): from
  depot → to depot, parts searched in what is stored in the departure depot, quantity and optional destination
  location (default: where the part already is in the arrival depot, otherwise its reception). Total stock does not
  change; one « Transfert » movement per line. Printed with « Pris en / Rangé en » and two signature boxes (sent by /
  received by). Needs the **detailed location mode** (stock per depot). Tab **Dépôts**: create a second store or a
  warehouse (it gets a rayonnage zone and a reception « CODE-REC »).
- Location codes are now unique across all depots (a code always points to one place).
- Starter templates for all new documents in Modèles de documents (Classique, Moderne, Compact).
- 220 automated tests (13 new).

## 0.7.0 — Stage 6: Rapports, Inventaire & Tableau de bord (2026-10-15)

- **Tableau de bord** (home): today's turnover, number of sales and cash received; this month's turnover and margin;
  articles out of stock and under their minimum, stock value; what clients owe and what the store owes; clients over
  their credit limit; client cheques to cash and supplier cheques to pay in the next 7 days; a chart of the last 14 days.
  Margin and stock value only with the right « Voir les prix d'achat et les marges ».
- **Rapports** (new right « rapports.consulter », Gérant): period summary (CA, margin, cash, expenses, purchases,
  debts, stock value), monthly turnover for the accountant, sales by day / month / clerk / client / family / truck
  brand, best articles, margin by article and by family, stock value and rotation, dormant stock (3 to 24 months),
  shortages and under-minimum, client aging (0–30, 31–60, 61–90, + 90 days), supplier debts with next due date, cash
  journal, expenses by category, purchases by supplier, purchase price history. Quick periods (today, this week, this
  month, last month, 3 months, this year, last year); **Excel export** (.xlsx with real numbers, filter, frozen header)
  and **A4 print / PDF** over several pages.
- **Inventaire** (new right « inventaire.gerer », Gérant and Magasinier): count the whole store, a zone, an **aisle**
  (cyclic counting, aisles listed by last count date) or a family; **count sheet** in walking order, blind or with the
  app's stock; **scanner flow** (code or reference → Enter → quantity → Enter), add to an earlier count, parts found
  but not expected are added; gaps and their value live; validation turns gaps into « Inventaire » movements (option:
  set what was not found to zero). Sales made during the count are not lost.
- **Plan et rangement**: **store map** (aisles × bays, empty / used / too heavy, « where is this part? »), what is in a
  bay; **detailed mode** (option, Gérant): quantity per location, sales taken from the main location first then the
  others in walking order, receptions put where the line says, **transfers** between locations; **checks** (in stock
  without a location, empty locations, the same part in several places, stock not put away from reception after N days,
  quarantine / consignes to send back after N days); **placement suggestions** (ABC over 12 months: fast movers near the
  counter, slow movers out of the counter, heavy parts low).
- **Bon de préparation** from any sale document: lines in walking order with where to take each part.
- 207 automated tests (19 new).

## 0.6.0 — Stage 5: Achats (2026-10-15)

- **Commandes fournisseurs** (BCF): supplier, lines with **the supplier's reference** and last price (in DA or in the
  supplier's currency), expected delivery date, draft then validation; state « en attente / reçue en partie / reçue /
  clôturée ». Printed on A4 with its own template (Bon de commande).
- **Réceptions** (BR): from an order (only what is still expected, **partial deliveries**) or without order; the
  article search also finds a part by **the supplier's reference** on his delivery note. Currency and **exchange rate**
  for imports, **frais d'approche** (transport, douane, transitaire, banque, other) spread by value, weight or quantity,
  paid to the supplier or to someone else. On validation: stock in at the **coût de revient** (the PMP is recalculated),
  last purchase price and supplier reference updated, main **emplacement** given to a part that has none, and the store
  owes the supplier. **Labels** of the received parts (one per piece) and printed Bon de réception with « Ranger en ».
- **Factures fournisseurs** (FF): tick the receptions of one supplier → the invoice takes them over (no double stock or
  debt) and shows the **difference** with the amount written on the invoice received; or a **direct invoice** without
  reception (enters the stock like a reception).
- **Retours fournisseurs** (BRF): defective parts, warranty, delivery errors (stock out), and **old parts / consignes**
  sent back (outside the stock); the supplier owes the amount.
- **Règlements fournisseurs** (new right « achats.payer »): what the store owes each supplier, pay one or several
  receptions (partial allowed, oldest first by default), **cheques with due date** and the list of cheques coming due,
  refund of a return by the supplier. **Cash paid to suppliers leaves the open cash register** and appears on the
  **rapport Z**. The supplier list and fiche now show the real balance.
- **Bons de sortie** (BS, new right « stock.sortie »): casse, perte, usage interne, échantillon — reason required,
  valued at the PMP, audited.
- **Réapprovisionnement**: articles under their minimum (what is already ordered is deducted), quantity up to the
  maximum, preferred supplier with his reference and last price → **one draft order per supplier**.
- New rights « achats.gerer » (Gérant, Magasinier), « achats.payer » and « stock.sortie » (Gérant).
- New A4 templates in the editor: Bon de commande, Bon de réception, Retour fournisseur, Bon de sortie.
- 188 automated tests (15 new).

## 0.5.0 — Stage 4b: Éditeur de factures complet (2026-10-15)

- **Éditeur de modèles A4** (Paramètres › Modèles de documents): a real A4 page with rulers in mm, grid, 1 mm snapping
  (Alt = free) and margins shown. Add **texts, title, logo, images** (cachet, signature…), **frames, circles, lines**,
  the **lines table**, the **totals**, **QR codes and barcodes** of the document number. Move with the mouse or the
  arrows (1 mm, Shift 5 mm, Ctrl 0.1 mm), resize with the handles, Ctrl+click to select several; **align**
  (left / centre / right / top / middle / bottom — one element aligns on the page margins), **distribute**, same width,
  **layers** (order, show / hide, lock), duplicate (Ctrl+D), delete, **undo / redo** (Ctrl+Z / Ctrl+Y), Ctrl+S to save.
- **Properties** of each element: position and size in mm, rotation 0/90°, shown on all pages / first / last /
  following pages, « only if » (e.g. only with prices, only if a logo is chosen), font, size, bold / italic /
  underline, colours, alignment, **right-to-left (Arabic)**, frame, background, rounded corners, transparency,
  « one line, shrunk if too long ». Table: columns in any order, renamed, width, alignment, shown only if…, row and
  header heights, header colours, lines or grid, alternate rows, maximum lines per page, top on following pages,
  **« À reporter » / « Report »** subtotals, text of the consigne line. Totals: each line renamed, hidden if zero,
  highlighted.
- **Variables** ({client.nom}, {magasin.nif}, {total.lettres}, {page}/{pages}…) with a **picker** — no braces to
  type; `[Tél. {magasin.tel}]` prints only when the phone is filled in; empty lines disappear.
- **Several pages**: the table continues automatically; header elements on every page, client block on the first,
  totals and signatures on the last. **Pre-printed paper** mode (letterhead elements and background shown, not
  printed), **background image** (scanned letterhead), **watermark** (DUPLICATA added on reprints).
- **Templates**: several per document (Facture, BL, Devis, Proforma, Avoir, **Relevé de compte**), one by default,
  **starter gallery** Classique / Moderne / Compact with a colour, duplicate, rename, delete (never the last), back to
  the original design, **export / import** of a `.tpmodele` file with its images. The first use creates one template
  per document from the Stage 4 settings, so the invoice keeps its look.
- **Versions**: each save makes a new version; a document remembers the version of its first print and **reprints
  identically** (with DUPLICATA); the preview offers « current template » and the other templates. Version history
  with « restore this version ». Every change is in the audit journal (right « modeles.modifier »).
- **Checks, never blocking**: missing RC, NIF, NIS, AI, store name or address, number, date, client, amount in words,
  table columns or net total on an invoice / avoir (with **Afficher** to fix), element outside the margins, text under
  7 pt, table too narrow or too low, blurry logo, unknown variable.
- **Printing**: one engine for the editor, the preview and the printer (what you see is what prints); preview with
  template choice, Print and **Save as PDF**; **printer calibration** (X / Y shift in mm) with a test page.
- **Ticket 80 mm**: simple editor — logo, lines under the store name, address, phone, NIF, clerk, client, article
  code, titles and bottom text, with a live preview.
- Not yet: amount in words in Arabic, default template per client, Bon de commande (Stage 5).
- 173 automated tests (30 new).

## 0.4.0 — Stage 4: Vente en comptoir & documents de vente (2026-10-15)

- **Vente en comptoir** (F2): client (Client comptoir by default, F4 to search by name, phone, registration…,
  balance and credit limit shown), optional truck of the client with "compatible parts only"; search box always
  ready — scan or type then Enter adds the line (`3*F1` adds 3); price from the client's price level and discount;
  quantity, price and discount editable; stock left; red line if under cost; consigne per exchange part with
  "old part returned" box. Totals, **Net à payer**. **Encaissement (F9)**: cash with change, cheque (number,
  bank, date), transfer, card, mixed, or on credit. **En attente (F8)** and resume. Also makes devis, proformas,
  BL (with or without prices) and factures.
- **Rules**: numbering without gaps per type and year (TK, DV, PF, BL, FA, AV, RCS, RG, Z) taken at validation;
  stock out on tickets, BL and direct factures; client balance; credit limit and blocked client (override with
  « credit.depasser », audited); price under cost (« ventes.sous_cout », audited); cash needs an open cash register;
  Client comptoir always pays at once.
- **Documents** screens (Tickets, Devis, Proformas, BL, Factures, Avoirs): search, detail, print/reprint
  (**DUPLICATA** after the first print), convert devis/proforma → facture / BL / ticket, **facture sur ticket**
  and **facture récapitulative** of several BL (no double stock or balance), **avoir / retour** by line
  (back to shelf or quarantine if defective; refund in cash needs the new right « ventes.rembourser_especes »),
  cancel a devis.
- **Consignes**: open consignes, return of the old part with the amount given back (all, part, or lost).
- **Règlements**: pay one or several documents (partial allowed, oldest first by default), cheques with due date,
  printed **receipt**; **relevé de compte** with opening balance and aging (0–30, 31–60, 61–90, > 90 days), printable.
- **Caisse**: open with a float, close by counting cash → expected, counted, difference; **rapport Z** printed;
  history. **Dépenses** (new right « caisse.depenses »).
- **Printing**: invoices, BL, devis, proformas and avoirs on A4 in 3 starter designs (Classique, Moderne, Compact)
  with logo, store identifiers (RC, NIF, NIS, AI, RIB), client block, lines, totals, **amount in words**
  (« Arrêtée la présente facture à la somme de … dinars algériens »), signatures and texts; tickets, receipts and
  Z reports on 80 mm. **Modèles de documents** (first invoice editor): design, colour, font, logo place, titles,
  columns and their names, texts, printers for A4 and tickets, what to do after a sale (preview / print directly /
  nothing), with a live preview.
- New rights: « ventes.vendre » (given to Vendeur and Gérant), « ventes.rembourser_especes », « caisse.depenses ».
- 143 automated tests (31 new).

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
