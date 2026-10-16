# 15 — Supplier catalogues (option after Stage 7)

Suppliers send their price lists as Excel files. **Achats › Catalogues fournisseurs** reads them, matches each line
with our articles, updates the suppliers' last prices, creates the parts we do not have yet (only those ticked), and
compares the offers of all suppliers for a part. No TecDoc licence is needed.

Rights: importing needs « achats » and « voir les prix d'achat » (Gérant); comparing is open to « achats », prices
are shown only with « voir les prix d'achat ».

## Importing a catalogue

1. Choose the supplier. For a supplier in euros (or another currency), type the exchange rate (1 EUR = … DA): prices
   stay in the supplier's currency (like on his orders), the rate is only used to compare suppliers in DA.
2. *Choisir le fichier Excel…*. The columns are found by their usual names; only a reference and a price are required:

   | Column | Accepted headers (examples) |
   |--------|-----------------------------|
   | Référence * | Référence, Réf, Code, Code article, Article, Réf fournisseur |
   | Prix * | Prix, Prix net, PU, Prix unitaire, Tarif, Prix HT, Prix achat |
   | Désignation | Désignation, Libellé, Description, Produit |
   | Marque | Marque, Fabricant, Brand |
   | Réf OE | Réf OE, OE, Réf origine, Réf constructeur — several numbers separated by `;` `,` `/` |
   | Remise % | Remise, Discount (the net price is computed) |
   | Conditionnement | Conditionnement, Colisage |
   | Disponibilité | Disponibilité, Dispo, Stock, Délai |

   *Modèle Excel* gives an empty file with these headers.
3. The preview shows, for every line, how it matches our catalogue:

   | État | Meaning | What « Enregistrer » does |
   |------|---------|---------------------------|
   | Déjà lié | This supplier reference is already linked to one of our articles | Updates the supplier's last price (old price and change in % shown) |
   | Trouvé (référence) | One of our articles has this code or reference | Links it to the supplier with his reference, sets the last price |
   | Trouvé (OE) | Exactly one of our articles has one of the line's OE numbers | Same |
   | Plusieurs articles | Several of our articles have this OE number | Nothing (link it by hand on the article) |
   | Nouveau | Not in our catalogue | Kept in the catalogue for comparison; created as an article only if **Créer** is ticked |
   | Erreur | No reference, unreadable price, reference twice in the file | Ignored |

   Filters: nouveaux, déjà dans notre catalogue, hausses de prix, plusieurs articles, erreurs.
4. Options: update the last prices (on by default), link the articles found (on), and for new articles a coefficient
   *prix détail = prix DA × coefficient* (0 = no sale price: *Mise en service › Contrôle des données* will list them).
   A created article gets our automatic code, the designation and brand, the supplier reference and the OE numbers as
   references (so the counter finds it by any of them), the purchase price in DA and no stock.
5. *Enregistrer le catalogue*. The new catalogue replaces the previous one of that supplier. **The average cost (PMP)
   and the sale prices never change here**: only a real reception changes the cost.

## Comparing suppliers

Type our code, any reference, an OE number or words of the designation: every offer of every imported catalogue,
cheapest first in DA, with the supplier's reference, brand, OE numbers, availability, the catalogue date, our article
and its stock. Searching our code also finds the other brands' equivalents through the article's OE numbers.

## Margins to watch

After an import, the articles whose cheapest supplier price (in DA) leaves less than N % margin on the retail price
(20 % by default) are listed, to review their sale price.

## How it works (for developers)

- `TarifFournisseur` (one per supplier, replaced at each import) and `LigneTarifFournisseur` (reference and normalized
  reference, designation, brand, OE numbers and their normalized forms between `|`, net price in the supplier's
  currency and in DA, packaging, availability, matched `ArticleId`). Migrations in both projects.
- `TarifsFournisseursService`: `AnalyserAsync` (read with `LecteurExcel`, match: supplier link → our code or a reference
  → a single OE match), `AppliquerAsync` (one transaction: new articles, links and last prices, catalogue lines in
  batches of 1 000), `OffresAsync` / `OffresArticleAsync`, `AlertesMargeAsync`, `ListerAsync`. Audited
  (« Catalogue fournisseur importé »).
