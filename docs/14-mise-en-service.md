# 14 — Going live in the store (Stage 7)

How to move the store from the old system (software, notebooks, Excel) to TruckParts Manager, and how to train the
team. In the app: **Paramètres › Mise en service** (Gérant). It has three tabs:

| Tab | What it is for |
|-----|----------------|
| **Liste de mise en service** | The 24 steps below. Tick a step when it is done: the app keeps who and when; add a note for what is left. *Imprimer la liste* prints it on A4 to tick by hand. *Ouvrir l'écran* opens the screen where the step is done. |
| **Contrôle des données** | Checks the imported data: « À corriger » (must be fixed before starting), « À vérifier », « Conseil ». *Ouvrir la fiche* to fix; *Garder cette fiche et fusionner le doublon* for duplicates. |
| **Chiffres d'ouverture** | Stock value (at average purchase cost), total owed by clients, total owed to suppliers, from the opening balances. Compare them with the old system on the day of the switch. |

## The checks

| Check | Level | Why it matters |
|-------|-------|----------------|
| Stock négatif | À corriger | The stock is wrong from day one; count the part (Inventaire). |
| Sans prix de vente | À corriger | The clerk would have to type the price at every sale. |
| Code en double (same code without dashes, spaces, dots) | À vérifier | The same part imported twice: stock split in two, searches show both. |
| Désignation en double (same name and same brand) | À vérifier | Probably the same part under two codes. |
| Prix sous le coût (détail, garage or revendeur) | À vérifier | Sold at a loss. |
| Sans coût d'achat (in stock) | À vérifier | Stock value and margin would be wrong. |
| Doublon probable client / fournisseur (same name, phone or NIF) | À vérifier | Balance and history split over two fiches. |
| Sans emplacement (in stock), sans famille, entreprise sans NIF, client sans téléphone | Conseil | Finding the part, reports by family, legal invoice fields, reminders. |

**Merging duplicates** (*fusionner*): choose the fiche to keep, then *Garder cette fiche et fusionner le doublon*.
Only for duplicates of the import, which have no history yet (no sale, purchase, count, consigne, warranty, transfer
for an article; no document or payment for a client or supplier) — otherwise deactivate the duplicate on its fiche.
- Article: references, truck compatibilities, suppliers, locations and stock move to the kept article (average cost
  recalculated); the old code becomes an « ancienne » reference, so searching it still finds the part; empty prices,
  family and brand are taken from the duplicate.
- Client: trucks, favourites and opening balance move; missing phone, NIF, RC, NIS, AI and address are copied.
- Supplier: articles supplied and opening balance move; missing phone, NIF and RIB are copied.
- The duplicate is deactivated (never deleted) with a note « Fusionné dans … », and the merge is in the audit log.

## The steps (Liste de mise en service)

1. **Préparation** — store fiche complete (RC, NIF, NIS, AI, RIB); invoice template made; printers chosen on each PC;
   one account per employee; off-site backup copy activated ([16](16-copie-hors-magasin.md)), passphrase on paper, and one restore tried; network set up if
   there are several PCs ([13](13-multi-postes.md)).
2. **Reprise des données** — articles imported; clients and suppliers imported with their balance on the day of the
   import; *Contrôle des données* without « À corriger »; *Chiffres d'ouverture* equal to the old system; opening
   stock count.
3. **Essais en vrai** — the owner checks of each stage (roadmap, [06](06-roadmap-stages.md)): one real day of sales,
   the paper invoice reproduced, one real supplier delivery, month-end figures, the Stage 7 documents, two PCs at once.
4. **Formation** — clerks, storekeeper and manager trained (exercises below).
5. **Bascule** — start date chosen, last day of the old system, first day with TruckParts, old system stopped.

## Switching day by day

| When | What |
|------|------|
| **D − 14** | Import articles, clients, suppliers. Fix « À corriger », merge duplicates. Make the invoice template. Create the accounts. |
| **D − 7** | Training (half a day per role, on a copy: make a backup before, restore it after). Count the store by aisle (Inventaire) if the old stock is not reliable. |
| **D − 1 (evening)** | Last sales typed in the old system. Note its stock value, client total and supplier total. Update stock and balances in TruckParts (new import, or counts and fiche edits). *Chiffres d'ouverture* must match. Backup. |
| **D** | Open the cash register with the float. Every sale in TruckParts only. Evening: rapport Z, backup checked. |
| **D + 7** | Look at *Contrôle des données* again, at the stock of the fast movers, at the first client balances. Stop the old system (keep it read-only for the history). |

If something goes wrong on day D, keep selling on paper (numbered pages), then type the sales the same evening.

## Training (exercises per role)

**Vendeur comptoir**
1. Find a part by our code, by an OE reference (with or without dashes), by truck (brand, model).
2. Counter sale for a walk-in client, cash, ticket; same with a cheque.
3. Garage on credit: BL, then the month-end invoice of all its BLs (facture récapitulative); see its balance.
4. Quote → order with deposit → invoice that deducts the deposit.
5. Return of a part (avoir), back to the shelf or to quarantine; consigne of an old starter.
6. Payment of a client who owes several invoices.

**Magasinier**
1. Supplier order, then a partial reception with labels; put the parts away where the reception says.
2. Supplier invoice taking over two receptions; return of a defective part.
3. Bon de sortie (breakage); transfer between two locations; count one aisle.
4. Find where a part is (Plan et rangement) and prepare an order with the picking list.

**Gérant**
1. Open and close the cash register, rapport Z, expenses.
2. Reports: day, month, margin, best articles, dormant stock, client aging; export to Excel.
3. Reminders of the month (Relances), statements of account.
4. Users and rights, audit log, backup and restore, invoice template.

## Going back

Nothing is lost by trying: every action is in the audit log, and a backup taken before training or before day D can
be restored (Paramètres › Sauvegarde). The old system stays available read-only until D + 7.
