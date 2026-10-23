# 05 — UI Guidelines

## Main layout

```
┌──────────────────────────────────────────────────────────────────────────┐
│ [Logo] TruckParts Manager   🔍 Recherche globale (Ctrl+K)   Caisse ● Ouverte  👤 Ahmed (Vendeur) │
├────────────┬─────────────────────────────────────────────────────────────┤
│ Tableau    │ [Vente comptoir ×] [Fiche client: Transports Salah ×] [Articles ×] │
│ Ventes   ▸ │─────────────────────────────────────────────────────────────│
│ Achats   ▸ │                                                             │
│ Articles ▸ │              active window content                          │
│ Clients    │                                                             │
│ Fournis.   │                                                             │
│ Trésorerie │                                                             │
│ Rapports   │                                                             │
│ Paramètres │                                                             │
├────────────┴─────────────────────────────────────────────────────────────┤
│ Status bar: base de données OK · dernière sauvegarde 08:00 · poste COMPTOIR-1 │
└──────────────────────────────────────────────────────────────────────────┘
```

- **Left sidebar** (collapsible) with modules.
- **Tabs** at the top of the work area — several windows open at once (the "windows" the owner asked for).
  Option: detach a tab into a separate OS window (second screen).
- **Status bar** for system state.

## Keyboard first

| Key | Action |
|-----|--------|
| F2 | New counter sale |
| F3 | Articles search |
| F4 | Pick client |
| F5 | Fournisseurs |
| F6 | Park / resume sale |
| F9 | Payment / encaisser |
| F10 | Print |
| Ctrl+K | Global search (articles, clients, documents) |
| Ctrl+S | Save |
| Esc | Close dialog / cancel line |
| Enter | Choose the searched article; Enter again adds it to the sale |
| +/− | Change quantity of selected line |

Every grid: arrows to move, Del to remove line (with confirmation). In the article list Enter only **chooses** the
article (shown in the « Article choisi » panel); Ctrl+O or a double-click opens its card, Ctrl+Enter adds it to the sale.

## Visual rules

- **Language**: French labels (Arabic RTL as a later option — design must not hard-code LTR).
- **Colours**: neutral background, one accent colour (brand blue), status colours only for meaning:
  green = in stock / paid, amber = low stock / partial, red = out of stock / over credit limit.
- **Numbers** right-aligned, 2 decimals, thousands separator (`12 450,00`).
- **Dense grids** — clerks need to see many lines; row height ~28 px.
- **Big totals** on the sale screen (Net à payer in large font).
- Light and dark theme.
- Minimum window size 1366×768 (common store PCs).

## Lists (every module follows the same pattern)

Toolbar: `Nouveau` · `Modifier` · `Supprimer/Annuler` · `Imprimer` · `Exporter Excel` · search box · filters.
Grid with sortable columns, column chooser, totals row where relevant.
Double-click → opens the fiche in a new tab.

## Printing

Summary below; the complete list of 26 documents is in [08-document-types.md](08-document-types.md).
The owner designs the look of every A4 document (invoice first) in the invoice editor:
[11-editeur-factures.md](11-editeur-factures.md). Invoices are always A4.

| Document | Format |
|----------|--------|
| Ticket de caisse | 80 mm thermal |
| BL, Facture, Devis, Avoir, Bon de commande | A4 with logo, fiscal IDs, amount in words |
| Étiquettes article | Barcode + code + emplacement (label printer) |
| Relevé client | A4 |
| Rapports | A4 / Excel / PDF |
