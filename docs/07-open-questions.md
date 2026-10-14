# 07 — Open Questions (to answer before Stage 1)

## Business
1. ✅ **Country**: **Algeria**, and the store **doesn't charge TVA** (answered by the owner).
   Invoices carry RC, NIF, NIS, AI and show Total / Net à payer in DA. Still to ask the
   accountant: the exact tax regime name (probably IFU) and whether a fiscal mention must be
   printed on invoices.
   ✅ **Invoice design**: the owner must be able to design the invoice alone (logo, name, title,
   shape), always A4 → [11-editeur-factures.md](11-editeur-factures.md).
2. **Currency** and whether some suppliers are paid in EUR (imports).
3. How many **price levels**? (Proposed: Détail, Garage, Revendeur.)
4. Do you sell **exchange (reconditioned) parts with a consigne**? Same for batteries?
5. Do you want **invoices for every sale**, or tickets/BL for walk-in clients and invoices on request?
6. Do clients pay by **cheque with due dates** (traites / chèques à échéance)?
7. Approximate size: number of articles (1 000? 20 000?), sales per day, number of employees.
8. Is there an **existing file** (Excel or old software) with articles/clients to import?

## Documents & rayons (see [08](08-document-types.md) and [09](09-rayons-emplacements.md))
9. Take a **photo of each paper the store prints or writes by hand today** (facture, bon de
   livraison, ticket, proforma…). We'll turn it into the first invoice design, so the owner
   starts from what the clients already know and then changes it in the editor.
10. Which of the 26 documents in file 08 do you really use? Any missing (e.g., "bon de versement",
    "bon de sortie" with a special name)?
11. Does the client sign the BL? Do some garages get **one invoice per month** (facture récapitulative)?
12. How is the store laid out today: how many allées, shelves per allée, levels? Is there an
    **outdoor yard** or a **second depot**? Are the shelves already numbered?
13. Which **label printer** (or A4 label sheets)? Do part boxes usually carry an EAN barcode?

## Technical
14. **Single PC or several PCs** (counter + storeroom + office) on a local network?
15. Interface **language**: French only, or French + Arabic?
16. Printers: thermal ticket printer model? Barcode scanner?
17. ✅ **Tech stack** — decided at Stage 0: Option A, on **.NET 10** (see [12-architecture.md](12-architecture.md)).
    Original proposal:
    - **Option A (recommended)**: C# / .NET 8 + WPF + SQLite (single PC) → PostgreSQL (multi-PC).
      Native Windows look, strong printing support, very fast grids.
    - **Option B**: Electron or Tauri + React + SQLite/PostgreSQL. Modern web look, easier
      to port to other OSes, heavier memory (Electron).
18. Backup destination: USB disk, network folder, Google Drive?
19. **Build or adopt?** Should we look at the **Dolibarr / Odoo demos** together for one hour
    before confirming we build our own app? (see [10](10-open-source-research.md) §5)

## Later (not blocking)
20. Interest in a **TecDoc** licence or supplier catalogue imports?
21. Workshop/repair (atelier) module in the future?
