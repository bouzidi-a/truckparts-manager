# 10 — Open-Source Research: European ERP / POS projects

We studied the open-source business software made in Europe (and its close relatives)
to see how they solve the same problems: parts catalogue, stock locations, invoice types,
counter sales. **We borrow ideas and designs, not code** (see §4, licences).

---

## 1. The projects

| Project | Origin | Licence | Type | Most useful for us |
|---------|--------|---------|------|--------------------|
| **Odoo** (Community) + **OCA** modules | Belgium (Odoo S.A.); OCA = non-profit community association | Community: LGPLv3 · OCA modules: mostly AGPL-3 | Full ERP + POS, web | Location tree, put-away rules, storage types; market of auto-parts add-ons |
| **Dolibarr** | France | GPLv3 | ERP/CRM for small businesses, web (PHP) | Clear **invoice types** (standard, replacement, credit note, deposit), simple stock |
| **Tryton** | Belgium (private foundation) | GPLv3 | Modular ERP (Python) | Infinite location tree; invoice from order **or** from delivery; B2B net vs B2C gross prices |
| **Axelor** Open Suite | France (Champs-sur-Marne, 2005) | GPLv3 (per published comparisons) | ERP, web | Min-stock rules → purchase proposals; **French e-invoicing** (Factur-X/UBL/CII) |
| **metasfresh** | Germany (metas GmbH) | GPLv2/GPLv3 | ERP for **wholesale & distribution** | Multi-warehouse, GS1 barcodes (GTIN, SSCC), FIFO picking |
| **kivitendo** (ex Lx-Office) | Germany | GPL family | ERP + accounting, web | German-style documents (Angebot → Auftrag → Lieferschein → Rechnung) |
| **iDempiere** (Compiere/ADempiere family) | International community, strong in Europe | GPLv2 | ERP, Java | **Locator = Aisle (X) / Bin (Y) / Level (Z)**, picking priority |
| **Openbravo** (ERP) | Spain | Openbravo Public License (older open-source ERP) | ERP + retail | **Storage bins** per warehouse, default bin, return bin |
| **uniCenta oPOS** | Fork of Openbravo POS | GPLv3 | Desktop **POS**, Java | Counter-sale screen, barcode scanners, customer display, 50+ reports |

---

## 2. What each one teaches us

### Odoo + OCA (Belgium)
- Stock locations form a **tree** (warehouse → zone → shelf → bin); put-away rules by product,
  category or package type decide where received goods go.
- OCA's *stock_storage_type* sorts candidate locations by **max height first** (a physical
  constraint), then a put-away sequence; a variant adds **ABC** classes (fast movers first).
- Standard Odoo has **no vehicle fitment** (make/model/year/engine) and **no OE ↔ aftermarket
  cross-reference**; paid add-ons exist for that (OEM number, make, vehicle application,
  alternate parts), and German vendor Tecsee sells a **TecDoc connector** (search by VIN, OE number).
- **Lesson:** the general ERPs don't solve the truck-parts core problem (multi-reference search +
  fitment). That's exactly where our app must be strongest. → [02](02-industry-research.md), [03 M1](03-modules.md)
- **Lesson:** put-away by height + ABC → our placement rules. → [09 §6](09-rayons-emplacements.md)

### Dolibarr (France)
- Customer invoices come in 4 types: **standard**, **replacement** (fix an unpaid invoice;
  original becomes "abandoned"; only one replacement per invoice), **credit note** (refund or
  keep as discount), **down payment** (deducted later).
- Stock = warehouses + lots/serials; **no native bin locations** (third-party modules add scanning).
- **Lesson:** our Facture / Rectificative / Avoir / Acompte set. → [08](08-document-types.md)
- **Lesson:** a store that outgrows "one warehouse, no bins" suffers → we design bins from day one.

### Tryton (Belgium)
- **Infinite location tree**: see where products are, in arbitrarily complex locations, **at any date**.
- Invoices can be generated **from the order or from the delivery**; parties can differ for
  shipping and invoicing; **net prices (HT) for B2B, gross (TTC) for B2C**.
- **Lesson:** "stock at a past date" report. (The HT/TTC display per client type only matters
  if the store charges TVA one day — today it doesn't.) → [03 M9](03-modules.md)

### Axelor (France)
- **Minimum-stock rules** generate alerts and **purchase proposals** automatically.
- Registered French e-invoicing platform; supports **Factur-X, UBL, CII**.
- **Lesson:** our Réapprovisionnement screen; keep an EN 16931 code on each invoice type in
  case the store ever needs e-invoicing. → [08 §5](08-document-types.md)

### metasfresh (Germany)
- Built for **wholesale/distribution**: multi-warehouse, FEFO/FIFO picking, batch traceability,
  **GS1** barcodes (GTIN, SSCC), tour planning.
- **Lesson:** use real **EAN-13/GTIN** barcodes when the part's box has one; fall back to Code 128.
  Delivery tours could be a later feature for a store that delivers to garages.

### kivitendo (Germany)
- Classic German document chain *Angebot → Auftrag → Lieferschein → Rechnung* (= devis →
  commande → BL → facture), with documents generated as PDF.
- **Lesson:** confirms our one-click conversion chain. → [08 §2](08-document-types.md)

### iDempiere (Compiere family)
- Each **locator** has Aisle (X), Bin (Y), Level (Z) and a **priority**; for outgoing shipments
  the system picks the highest-priority locator that holds the whole quantity.
- **Lesson:** our `allée / travée / niveau / casier` code and `ordre_parcours`. → [09](09-rayons-emplacements.md)

### Openbravo (Spain)
- Storage bins **belong to one warehouse** (a bug was filed when a bin of another warehouse could
  be picked — so: validate it!). Each warehouse has a **default bin** and a **return bin**.
- **Lesson:** our `REC` (default reception) and `QUA` (returns) zones; validation that an
  emplacement belongs to the document's dépôt.

### uniCenta oPOS (Openbravo POS fork)
- A **desktop** POS, single or multi-terminal, many databases, barcode scanners, scales,
  customer display, 17 languages, 50+ reports.
- **Lesson:** a desktop counter screen with hardware support is realistic; it confirms our
  desktop-first choice and the multi-PC option later. → [05](05-ui-guidelines.md)

---

## 3. Patterns we adopt (summary)

| Pattern | Seen in | Our spec |
|---------|---------|----------|
| Location tree + coded bins (aisle/bin/level) | Odoo, Tryton, iDempiere, Openbravo | [09](09-rayons-emplacements.md) |
| Default reception bin, return bin | Openbravo | [09 §2](09-rayons-emplacements.md) (`REC`, `QUA`) |
| Put-away by height and ABC | OCA | [09 §6](09-rayons-emplacements.md) |
| Invoice types: standard / replacement / credit / deposit | Dolibarr | [08](08-document-types.md) |
| EN 16931 type codes, Factur-X | Axelor, EU standard | [08 §5](08-document-types.md) |
| Devis → Commande → BL → Facture chain | kivitendo, Odoo, Tryton | [08 §2](08-document-types.md) |
| Invoice from order **or** delivery | Tryton | [08 §2](08-document-types.md) |
| HT prices for B2B, TTC for B2C | Tryton | [03 M2](03-modules.md) |
| Min-stock → purchase proposals | Axelor | [03 M1](03-modules.md) |
| GS1 barcodes | metasfresh | [09 §8](09-rayons-emplacements.md) |
| Desktop POS with scanners | uniCenta | [05](05-ui-guidelines.md) |
| OE number + fitment + alternate parts | paid Odoo add-ons, TecDoc | [02](02-industry-research.md), [04](04-data-model.md) |

---

## 4. Licences — important

- **GPL / AGPL** code (Dolibarr, Tryton, Axelor, metasfresh, iDempiere, OCA modules, uniCenta)
  can only be reused inside software that is **also released under a compatible open licence**.
- If our app stays private, or if one day the owner wants to **sell it to other stores** as
  closed software, we must **not copy their code**. Ideas, screen flows and data-model
  concepts are fine to reuse; source code is not.
- Libraries we use later (PDF, barcode, database) must have permissive licences (MIT, Apache-2.0,
  BSD) or LGPL used as a separate library. We'll keep a `LICENSES.md` from Stage 1.

---

## 5. Build or adopt? (decision to confirm)

| Option | Good | Bad |
|--------|------|-----|
| **A. Build our own desktop app** (current plan) | Built around truck parts: multi-reference search, fitment, consignes, rayons; fast counter; works offline; simple UI | Takes ~4 months; we maintain everything |
| **B. Odoo Community + add-ons** | Accounting, stock, POS ready; big ecosystem | Web/server based; fitment and cross-reference need paid/custom add-ons; heavy version upgrades; many features the store won't use |
| **C. Dolibarr + custom module** | Simple, French-language, GPL | Web/PHP; no native bins; counter screen not built for multi-reference search |

**Recommendation: A**, using these projects as reference designs. Before Stage 1 it's worth
spending one hour on the online demos of Dolibarr and Odoo with the owner: it shows quickly
what they like or dislike in a ready-made ERP, and confirms the decision.

---

## Sources
- Odoo / OCA: [OCA stock_storage_type](https://pypi.org/project/odoo-addon-stock-storage-type), [OCA putaway ABC](https://github.com/OCA/wms/blob/16.0/stock_storage_type_putaway_abc/README.rst), [Odoo apps – Stock Lot Warehouse (OCA)](https://apps.odoo.com/apps/modules/18.0/stock_lot_warehouse), [Odoo apps – Auto Parts](https://apps.odoo.com/apps/modules/19.0/auto_parts), [Odoo apps – GSK Auto Parts Stock](https://apps.odoo.com/apps/modules/18.0/gsk_auto_parts_stock), [Ecosire – automobile spare parts](https://ecosire.com/fr/apps/odoo/automobile-spare-parts), [Tecsee – Odoo TecDoc connector](https://tecsee.de/en/odoo-automotive-parts/)
- Dolibarr: [Wikipedia](https://en.wikipedia.org/wiki/Dolibarr), [Customers Invoices](https://wiki.dolibarr.org/index.php/Customers_Invoices), [Stocks](https://wiki.dolibarr.org/index.php/Module_Stocks_En), [Lot/Serial](https://wiki.dolibarr.org/index.php/Module_Lot/Serial), [Warehouse Scanner Pro](https://wiki.dolibarr.org/index.php/Module_Warehouse_Scanner_Pro)
- Tryton: [Wikipedia](https://en.wikipedia.org/wiki/Tryton), [What can Tryton offer (PDF)](https://downloads-cdn.tryton.org/TSD2019/What%20can%20Tryton%20offer%20to%20my%20company.pdf)
- Axelor: [Axelor e-invoicing](https://axelor.com/e-invoicing-software/), [Odoo vs Axelor comparison](https://ecosire.com/fr/blog/odoo-vs-axelor-comparison-2026), [Capterra](https://www.capterra.ca/software/157711/axelor)
- metasfresh: [GS1 Germany – metasfresh](https://en.pine.gs1.de/solutions/metasfresh-erp-von-metas-gmbh), [Odoo vs metasfresh](https://ecosire.com/blog/odoo-vs-metasfresh-comparison-2026), [listicler](https://listicler.com/tools/metasfresh)
- kivitendo: [Univention](https://www.univention.de/?p=67372), [SourceForge – Lx-Office](https://www.sourceforge.net/projects/lx-office), [Taler forum](https://ich.taler.net/t/about-kivitendo-erp/616)
- iDempiere: [Warehouse & Locators](https://wiki.idempiere.org/en/Warehouse_&_Locators_(Window_ID-139)), [I_M_Locator Javadoc](https://jenkins-artifacts.idempiere.org/javadoc12/org/compiere/model/I_M_Locator.html)
- Openbravo: [issue 11413](https://issues.openbravo.com/view.php?id=11413), [issue 12016](https://issues-new.openbravo.com/view.php?id=12016), [issue 33387](https://issues.openbravo.com/view.php?id=33387), [issue 30124](https://issues.openbravo.com/view.php?id=30124)
- uniCenta oPOS: [LinuxLinks](https://linuxlinks.com/unicenta-open-source-point-sale), [Ubunlog](https://ubunlog.com/en/unicenta-oppos-tpv-open-code/), [GitHub mirror](https://github.com/Metawired/UnicentaPOS)
