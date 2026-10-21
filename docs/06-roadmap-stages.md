# 06 — Roadmap: Build Stages

Each stage ends with something **usable and testable** in the store.
Durations are rough estimates for one developer working with AI assistance.

---

## Status

| Stage | Status |
|-------|--------|
| 0 — Decisions & setup | ✅ Done (2026-10-14) |
| 1 — Foundation | ✅ Done (2026-10-14) — waiting for the owner's check in the store |
| 2 — Articles & Stock | ✅ Done (2026-10-14) — waiting for the owner's check (import of the real catalogue) |
| 3 — Clients & Fournisseurs | ✅ Done (2026-10-14) — waiting for the owner's check (import of the real clients and suppliers) |
| 4 — Vente en comptoir & documents de vente | ✅ Done (2026-10-15) — waiting for the owner's check (a full real day of sales) |
| 4b — Éditeur de factures complet | ✅ Done (2026-10-15) — waiting for the owner's check (recreate the store's paper invoice in < 30 min) |
| 5 — Achats | ✅ Done (2026-10-15) — waiting for the owner's check (receive a real supplier delivery) |
| 6 — Rapports, Inventaire & Tableau de bord | ✅ Done (2026-10-15) — waiting for the owner's check (month-end figures without Excel) |
| 7 — Go-live & extensions | 🟡 In progress — later documents, several PCs and go-live kit done (2026-10-16), waiting for the owner's check; then the switch itself in the store |

## Stage 0 — Decisions & setup (≈ 1 week)
- Answer [07-open-questions.md](07-open-questions.md) (country/taxes, tech stack, single or multi-PC).
- Choose stack, create repository, project structure, coding conventions.
- Collect real samples: 50 real articles with references, 10 clients, 5 suppliers,
  a current invoice and ticket the store uses today.

**Done when**: stack chosen, empty app opens with sidebar + tabs + login screen.

## Stage 1 — Foundation (≈ 2 weeks)
- Database + migrations, users/roles/login, Paramètres société & fiscalité (Algérie, Sans TVA).
- Main shell: sidebar, tabs, status bar, theme, keyboard shortcuts framework.
- Audit log, automatic backup.

**Done when**: admin can log in, create users, set company info; backup file is produced daily.

## Stage 2 — Articles & Stock (≈ 3 weeks)
- Familles, marques fabricants, marques/modèles véhicules.
- Fiche article (all tabs), references, compatibility, kits.
- **Search engine** (normalised, partial, multi-reference) — test with real numbers.
- Mouvements de stock, manual adjustments, barcode labels.
- **Emplacements, simple mode**: dépôt, zones, bulk creation of location codes, main emplacement
  per article, shelf and article labels ([09](09-rayons-emplacements.md)).
- **Excel import** of the existing article list (with emplacement column).

**Done when**: the store's real catalogue is imported, any part is found in < 3 s by any number,
and the search result tells the clerk **where** it is.

## Stage 3 — Clients & Fournisseurs (≈ 2 weeks)
- Fiches client (incl. parc véhicules, conditions, favourites) and fournisseur.
- Price levels per client type.
- Excel import of clients & suppliers.

**Done when**: all real clients/suppliers are in, with opening balances (soldes initiaux).

## Stage 4 — Vente en comptoir & documents de vente (≈ 4 weeks) ⭐ core
- Counter sale screen, payment dialog, parked sales, ticket printing.
- The v1 sales documents of [08](08-document-types.md): Ticket, Devis, Proforma, BL (chiffré/non chiffré),
  Facture, Facture récapitulative, Avoir, Bon de retour client, Reçu de consigne, Retour consigne,
  Reçu de paiement, Relevé, Rapport Z — conversions, numbering, Algeria pack (Sans TVA).
- Print engine + the 3 starter invoice designs + **first invoice editor** (logo, name, title,
  texts, show/hide/rename fields and columns, colours, fonts, positions) — [11](11-editeur-factures.md).
- Credit limit control, retours clients, consignes.
- Caisse: opening/closing, journal, dépenses.
- Règlements clients (partial, multi-document, cheques).

**Done when**: the store runs **a full real day** of sales on the app in parallel with the old method, and the cash count matches.

## Stage 4b — Éditeur de factures complet (≈ 2 weeks)
- Full A4 invoice editor: shapes and frames, layers, alignment tools, variables picker,
  multi-page options, pre-printed paper mode, printer calibration, template versions,
  import/export, Arabic right-to-left texts, legal-field warnings.
- Reuse it for Proforma, Devis, Avoir, BL, Bon de commande, Relevé; simple ticket editor.

**Done when**: the owner, alone, recreates the store's current paper invoice in the editor in
under 30 minutes, prints it on A4, and it matches.

## Stage 5 — Achats (≈ 2 weeks)
- Commande fournisseur, réception (partial), frais d'approche, PMP.
- Facture fournisseur, règlements fournisseurs, retours fournisseurs.
- Bon de réception with destination emplacement and label printing; Bon de sortie.
- Réapprovisionnement suggestions → orders.

**Done when**: a real supplier delivery is received, stock and cost update correctly.

## Stage 6 — Rapports, Inventaire & Tableau de bord (≈ 2 weeks)
- Dashboard, all reports in [03-modules.md](03-modules.md) M9, Excel/PDF export.
- Inventory sessions with scanner (by allée, cyclic counting), fiche d'inventaire.
- **Emplacements, detailed mode**: quantity per emplacement, transfers, Plan du magasin,
  bon de préparation sorted by walking order, ABC placement suggestions.

**Done when**: owner gets month-end figures (CA, marge, créances, valeur stock) without Excel.

## Stage 7 — Go-live & extensions (ongoing)
- ✅ Go-live kit — done 2026-10-16 (v0.10.0): Paramètres › Mise en service (checklist, data checks with duplicate merge,
  opening figures) and the switching and training plan in [14-mise-en-service.md](14-mise-en-service.md).
  **Owner check**: import the real data, reach zero « À corriger », compare the opening figures with the old system,
  then follow the list to the switch day.
- ✅ Multi-PC over local network — done 2026-10-16 (v0.9.0), see [13-multi-postes.md](13-multi-postes.md).
  **Owner check**: install PostgreSQL on the server PC, run `Serveur\PreparerServeur.ps1`, move the data to the
  server, connect a second PC, sell the same part from both PCs and check the stock and numbers.
- ✅ "Later" documents of [08](08-document-types.md): Bon de commande client, Facture d'acompte,
  Facture rectificative, Certificat de garantie, Lettre de relance, Bon de transfert (2nd depot) — done 2026-10-16 (v0.8.0).
  **Owner check**: take an order with a deposit and invoice it; replace a wrong invoice; print a warranty for a
  starter with its serial number; print the reminders of the month; if a second depot exists, transfer parts to it.
- ✅ Option « supplier catalogue import » — done 2026-10-16 (v0.11.0), see [15-catalogues-fournisseurs.md](15-catalogues-fournisseurs.md)
  (without TecDoc). **Owner check**: import the real price list of two suppliers, compare a few fast movers.
- ✅ Option « online backup » — done 2026-10-17 (v0.12.0): encrypted copy of every backup to Google Drive / OneDrive /
  USB / network share, see [16-copie-hors-magasin.md](16-copie-hors-magasin.md). **Owner check**: activate it, write the
  passphrase on paper, restore one copy on another PC.
- ✅ Option « Arabic » — done 2026-10-17 (v0.13.0): bilingual documents and Arabic interface per user, see
  [17-arabe.md](17-arabe.md). **Owner check**: print a bilingual invoice and read the Arabic amount in words; work one
  hour in Arabic and note the words to change (`traductions_ar.txt`).
- ✅ Option « Design » — done 2026-10-21 (v0.14.0): new look, palette Ctrl+K, notifications, dashboard, see
  [18-design.md](18-design.md). **Owner check**: one day at the counter with Ctrl+K and Ctrl+Enter; try the dark
  theme and the reduced menu; note what feels slow or unclear.
- Optional: SMS/WhatsApp payment reminders, TecDoc (with a licence),
  workshop (atelier) module, mobile app for stock lookup.

---

## Timeline view

```
Week:  1   3   5   7   9   11  13  15  17  19
S0     ■
S1      ■■
S2        ■■■
S3           ■■
S4             ■■■■
S4b                ■■
S5                   ■■
S6                     ■■
S7                       ■■■ →
```
≈ 4½ months to a complete v1.

## Testing at each stage
- Use **real** store data (anonymised if needed), not invented data.
- The owner validates each stage in the store before the next one starts.
- Keep a `CHANGELOG.md` and a list of bugs per stage.
