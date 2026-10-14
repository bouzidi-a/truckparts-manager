# 01 — Vision & Scope

## The problem

A truck-parts store has thousands of small references, each known under several numbers:

- the store's own code,
- the **OE number** (original manufacturer: Renault Trucks `74 22 048 719`, MAN `51.05501-7174`, Volvo `21380475`…),
- one or more **aftermarket equivalents** (Febi, Sachs, Knorr-Bremse, Mann-Filter…),
- a barcode.

Customers (garages, transport companies, drivers) arrive at the counter saying
*"I need a clutch for a Renault Premium 420 DCi"* or show an old part with a number on it.
The clerk must find the part, check stock and price, sell it, and know whether that
customer is allowed to buy on credit. Spreadsheets and generic POS software can't do this well.

## Goal

Build a desktop application that:

1. Finds any part in **under 3 seconds** from any of its numbers or from the vehicle.
2. Handles the full cycle: **purchase → stock → sale → payment → reporting**.
3. Tracks **who owes what** (clients) and **what we owe** (fournisseurs).
4. Works **offline** on the store PC, and on 2–5 PCs over the local network later.
5. Is in **French** (UI labels), with Arabic as a possible later addition.

## Users

| Role | What they do daily |
|------|--------------------|
| **Vendeur comptoir** (counter clerk) | Search parts, sell, print tickets/BL, take payments |
| **Magasinier** (storekeeper) | Receive supplier deliveries, place parts, run inventory |
| **Gérant / Propriétaire** (owner) | Prices, purchases, credit limits, reports, users |
| **Comptable** (optional) | Invoices, payments, exports |

## In scope (version 1)

- Gestion des **articles** (parts catalogue + stock + cross-references + vehicle compatibility)
- Gestion des **clients** (incl. their trucks / fleet)
- Gestion des **fournisseurs**
- **Vente en comptoir** (fast counter sale)
- **Devis, Bon de livraison, Facture, Avoir** (quote, delivery note, invoice, credit note)
- **Achats**: bon de commande fournisseur, réception, facture fournisseur
- **Règlements**: client payments, supplier payments, credit (crédit client)
- **Caisse**: open/close, daily cash report, expenses
- **Inventaire** and stock movements
- **Rapports** / tableau de bord
- **Utilisateurs & droits**, audit log, backup

## Out of scope (version 1)

- Workshop / repair orders (atelier) — maybe version 2
- E-commerce website
- Full accounting (general ledger) — we export to the accountant instead
- Live connection to TecDoc / OEM catalogues (licensed, paid) — designed for, not built in v1

## Success criteria

- A counter sale of 3 items, paid in cash, takes **< 30 seconds**.
- The owner can answer "how much does client X owe?" and "what is below minimum stock?"
  in **one click**.
- Zero lost data: automatic daily backup.
