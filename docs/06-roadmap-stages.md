# 06 — Roadmap: Build Stages

Each stage ends with something **usable and testable** in the store.
Durations are rough estimates for one developer working with AI assistance.

---

## Stage 0 — Decisions & setup (≈ 1 week)
- Answer [07-open-questions.md](07-open-questions.md) (country/taxes, tech stack, single or multi-PC).
- Choose stack, create repository, project structure, coding conventions.
- Collect real samples: 50 real articles with references, 10 clients, 5 suppliers,
  a current invoice and ticket the store uses today.

**Done when**: stack chosen, empty app opens with sidebar + tabs + login screen.

## Stage 1 — Foundation (≈ 2 weeks)
- Database + migrations, users/roles/login, Paramètres société & TVA.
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
  Reçu de paiement, Relevé, Rapport Z — conversions, numbering, country pack, A4/80 mm templates.
- Credit limit control, retours clients, consignes.
- Caisse: opening/closing, journal, dépenses.
- Règlements clients (partial, multi-document, cheques).

**Done when**: the store runs **a full real day** of sales on the app in parallel with the old method, and the cash count matches.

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
- Training, data cleanup, switch off the old system.
- Multi-PC over local network (if not done earlier).
- "Later" documents of [08](08-document-types.md): Bon de commande client, Facture d'acompte,
  Facture rectificative, Certificat de garantie, Lettre de relance, Bon de transfert (2nd depot).
- Optional: Arabic interface, SMS/WhatsApp payment reminders, TecDoc / supplier catalogue import,
  workshop (atelier) module, mobile app for stock lookup, online backup.

---

## Timeline view

```
Week:  1   3   5   7   9   11  13  15  17
S0     ■
S1      ■■
S2        ■■■
S3           ■■
S4             ■■■■
S5                 ■■
S6                   ■■
S7                     ■■■ →
```
≈ 4 months to a complete v1.

## Testing at each stage
- Use **real** store data (anonymised if needed), not invented data.
- The owner validates each stage in the store before the next one starts.
- Keep a `CHANGELOG.md` and a list of bugs per stage.
