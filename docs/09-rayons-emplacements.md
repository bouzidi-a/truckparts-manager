# 09 — Rayons & Emplacements (where each part is stored)

A truck-parts store has thousands of references: small boxes (filters, bulbs, seals),
heavy parts on the floor (brake drums, discs, leaf springs, clutch kits), long parts
(exhaust pipes, hoses), barrels of oil. The clerk must **walk straight to the part**.
This file defines how the app models and uses storage locations.

> Inspired by how open-source ERPs do it: iDempiere (locator = aisle X / bin Y / level Z),
> Openbravo (storage bins per warehouse, with a default bin and a return bin),
> Odoo and Tryton (a tree of locations of any depth, plus put-away rules), and
> common warehouse labelling practice. Links at the end.

---

## 1. Vocabulary

| Term in the app | Meaning | Example |
|-----------------|---------|---------|
| **Dépôt** | A building / site with its own stock | `MAG` (magasin), `DEP2` (second depot) |
| **Zone** | A part of the depot with a purpose | Comptoir, Rayonnage, Sol/Vrac, Extérieur, Huiles, Réserve, Quarantaine, Consignes, Réception |
| **Allée** (= rayon) | A corridor between shelving | `A`, `B`, `C`… |
| **Travée** (= colonne) | One shelving section along the allée | `01`, `02`… (odd on the left, even on the right) |
| **Niveau** | Shelf height, **counted from the floor** (1 = lowest) | `1` … `6` |
| **Casier** (= bac, position) | Box or position on the shelf | `01` … `20` |
| **Emplacement** | The full address = one physical spot | `A-03-2-05` |

---

## 2. The location code

**Default for a store (since v0.14): one capital letter and three digits — `A019`.** Typing « a19 », « A-19 » or « a 019 »
gives `A019`; a series with only a letter and numbers creates `A001…A050`. A location typed in an article card that
doesn't exist yet is created on save. The detailed format below remains available (fill in levels in the series form)
and older codes are kept.

### Detailed format (warehouses)

```
   A  -  03  -  2  -  05
   │     │      │     └── Casier (2 digits)
   │     │      └──────── Niveau (1 digit, from the floor)
   │     └─────────────── Travée (2 digits, odd = left, even = right)
   └───────────────────── Allée (1 letter)
```

Rules (from warehouse best practice):
- **Same length and format everywhere**, with leading zeros (`03`, not `3`) → codes sort correctly.
- **Levels counted from the floor**, so adding a shelf on top doesn't renumber anything.
- **Odd travées on one side, even on the other** → natural zig-zag walk.
- Unused parts of the code can be dropped by configuration (a small store may use only `A-03-2`).
- Special zones use a **3-letter prefix** instead of the allée:

| Zone code | Use | Example code |
|-----------|-----|--------------|
| `CPT` | Behind the counter: fastest-moving small parts (filters, bulbs, fuses) | `CPT-01-3` |
| `SOL` | Floor storage for heavy/bulky parts (drums, discs, springs) | `SOL-04` |
| `EXT` | Outdoor yard (bumpers, tanks, used exchange cores) | `EXT-02` |
| `HUI` | Oils and fluids (barrels, cans) | `HUI-01` |
| `RES` | Reserve / overflow stock | `RES-B-02-1` |
| `REC` | Reception area: received, not yet put away | `REC` |
| `QUA` | Quarantine: defective returns, waiting for supplier warranty | `QUA` |
| `CON` | Consignes: old exchange parts waiting to go back to the supplier | `CON` |

`REC`, `QUA` and `CON` are **not sellable** — stock there is not offered at the counter.

---

## 3. Article ↔ emplacement

- Each article has **one main emplacement** (emplacement principal), where the clerk picks it.
- It can also have **secondary emplacements** (reserve, floor, another depot) with their own quantity.
- The app stores **quantity per emplacement**. The article's total stock = sum of sellable emplacements.
- Several articles may share an emplacement (e.g., a casier of small seals); the label shows all of them.

**Two levels of use** (same data model, the owner chooses):

| Mode | For | What the clerk does |
|------|-----|---------------------|
| **Simple** (v1 default) | Small store, one depot | Each article has a main emplacement; all its stock is considered there. Moving it = editing the field. |
| **Détaillé** | Bigger store, reserve, yard, 2nd depot | Quantities per emplacement; every move is a stock movement (from → to); reception asks *where* to put it. |

---

## 4. Where emplacements appear in the app

| Screen / document | What is shown |
|-------------------|---------------|
| Search results (comptoir) | Emplacement column next to stock; secondary places in a tooltip |
| Fiche article › Stock | Table: emplacement · quantity · type · last movement |
| Bon de livraison (internal copy) and **Bon de préparation** | Emplacement per line, lines **sorted in walking order** |
| Bon de réception | Proposed emplacement per line (the main one), editable; prints labels |
| Fiche d'inventaire | Grouped by allée, sorted by emplacement |
| Étiquettes | Emplacement code on the article label; separate shelf labels |
| Bon de retour client | Goes back to its emplacement, or to `QUA` if defective |
| Retour consigne | Old part goes to `CON` |

---

## 5. Screens dedicated to emplacements

1. **Plan du magasin** — a grid of allées and travées. Each cell is coloured by fill:
   empty / used / overloaded. Click a cell → list of the articles and quantities there.
   Search "where is 7422048719?" → the cell is highlighted.
2. **Liste des emplacements** — create in bulk ("Allée C, travées 01–12, niveaux 1–5, casiers 01–10"
   → 600 codes at once), activate/deactivate, print shelf labels for a range.
3. **Fiche emplacement** — code, zone, type, sellable yes/no, walking order, max weight
   (optional, for heavy parts), notes; contents.
4. **Transfert entre emplacements** — scan from-emplacement, scan article, qty, scan to-emplacement.
5. **Contrôles** — articles **without emplacement**, emplacements **empty**, articles found in
   several places, stock in `REC` for more than 2 days (not put away), stock in `QUA`/`CON`
   for more than 30 days (send back to supplier!).

---

## 6. Placement rules (rangement)

The app *suggests*, the storekeeper decides:
- **Fast movers near the counter**: an ABC classification from the last 12 months of sales
  (A = top 20 % of sales lines). A-articles not in `CPT` or allée A are listed as "à rapprocher".
- **Heavy parts low**: articles with a weight above a threshold should be on niveau 1–2 or `SOL`.
- **Same family together**: one allée per big family (Freinage, Filtration, Embrayage…) helps
  the clerk even without the app.
- **Kits next to their components**.

---

## 7. Processes

**Reception** → parts arrive in `REC` → bon de réception proposes the main emplacement →
labels printed → storekeeper puts away and confirms (scan emplacement) → stock becomes sellable.

**Sale** → clerk sees emplacement on screen; for big orders a bon de préparation sorted by walking order.

**Inventory** → by zone or allée (cyclic counting: e.g., one allée per week instead of closing
the store once a year). Scanner flow: scan emplacement → scan each article → enter qty → next.

**Reorganisation** → move a whole travée or allée: the app re-addresses all articles in one operation
and prints the new labels.

---

## 8. Labels

| Label | Size | Content |
|-------|------|---------|
| **Shelf label** (emplacement) | 100×30 mm | Code in very large letters (`A-03-2-05`) + Code 128 barcode; optional arrow ↑/↓ for levels |
| **Article label** | 50×25 mm | Store code, short désignation, OE ref, emplacement, barcode (EAN-13 if the part has one, else Code 128 of the store code) |
| **Floor / yard sign** | A4 | Zone code (`SOL-04`, `EXT-02`) in huge letters |

Printed on a thermal label printer; A4 sheets of labels as a fallback.

---

## 9. Data model additions (see [04-data-model.md](04-data-model.md))

- **Depot**: code*, nom, adresse, actif
- **Zone**: depot →, code*, nom, type (`RAYONNAGE` | `COMPTOIR` | `SOL` | `EXTERIEUR` | `RESERVE` | `RECEPTION` | `QUARANTAINE` | `CONSIGNES`), vendable (bool)
- **Emplacement**: depot →, zone →, code* (unique per depot), allee, travee, niveau, casier,
  ordre_parcours (walking order), poids_max, actif, notes
- **StockEmplacement**: article →, emplacement →, quantite
- **ArticleEmplacement**: article →, emplacement →, principal (bool)
- **MouvementStock** gets: emplacement_source →, emplacement_destination →

---

## Sources
- iDempiere locator with Aisle (X), Bin (Y), Level (Z): [iDempiere wiki – Warehouse & Locators](https://wiki.idempiere.org/en/Warehouse_&_Locators_(Window_ID-139)), [iDempiere Javadoc – I_M_Locator](https://jenkins-artifacts.idempiere.org/javadoc12/org/compiere/model/I_M_Locator.html)
- Openbravo storage bins tied to a warehouse, default bin and return bin: [Openbravo issue 11413](https://issues.openbravo.com/view.php?id=11413), [issue 33387](https://issues.openbravo.com/view.php?id=33387), [issue 30124](https://issues.openbravo.com/view.php?id=30124)
- Odoo put-away and storage types (height, ABC): [OCA stock_storage_type](https://pypi.org/project/odoo-addon-stock-storage-type), [OCA putaway ABC](https://github.com/OCA/wms/blob/16.0/stock_storage_type_putaway_abc/README.rst)
- Tryton infinite location tree: [Tryton – Wikipedia](https://en.wikipedia.org/wiki/Tryton), [What can Tryton offer (PDF)](https://downloads-cdn.tryton.org/TSD2019/What%20can%20Tryton%20offer%20to%20my%20company.pdf)
- Dolibarr: warehouses only, no native bins: [Dolibarr wiki – Stocks](https://wiki.dolibarr.org/index.php/Module_Stocks_En)
- Naming and labelling practice: [Linnworks – bin location best practices](https://www.linnworks.com/blog/warehouse-locations-and-bin-labeling-best-practices-and-tips/), [Hopstack – naming location codes](https://help.hopstack.io/home/guidelines-for-naming-location-codes), [Racklify – bin locations for small warehouses](https://racklify.com/encyclopedia/setting-up-bin-locations-practical-steps-for-small-warehouses)
