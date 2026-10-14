# 02 — Industry Research: what the EU truck makers teach us

We looked at how the big European players organise parts data and parts sales.
Their dealer systems are private, but their public catalogues and parts programmes
show clearly what a parts store needs. Each finding ends with **→ feature for us**.

---

## 1. TecDoc (TecAlliance) — the aftermarket standard

TecDoc is the catalogue the European independent aftermarket uses. Its data holds:
article numbers, technical attributes, **vehicle linkages**, and **OE numbers with their
aftermarket equivalents**. It has a *TecDoc VIN Catalogue – Truck* to look up a truck by
VIN/chassis number and get OE numbers plus aftermarket matches.

Important lessons:
- Cross-references are **not perfect** — sometimes missing, sometimes wrong for your context.
- The catalogue says **what fits**, not **what it costs in your store**. Prices and stock are yours.
- Licensing is paid.

**→ Features for us**
- Each article has a list of **references** (OE + aftermarket), all searchable.
- Each article has a list of **compatible vehicles** (brand / model / engine / years).
- The store can **add and correct** cross-references itself (because external data has gaps).
- Data structure compatible with a future TecDoc import (Stage 7, optional).

Sources: [prodexa – What is TecDoc](https://prodexa.com/en/kb/tecdoc/), [dev-opla – TecDoc guide](https://dev-opla.com/resources/what-is-tecdoc-auto-parts-ecommerce-guide), [SMMT – TecAlliance profile](https://www.smmt.co.uk/2020/11/member-profile-tecalliance-uk-ltd/)

---

## 2. Renault Trucks — OE numbers and the chassis number

- Renault Trucks OE numbers are 10 digits, often printed grouped: `74 22 048 719` = `7422048719`.
  Retailers list them **next to aftermarket equivalents** (e.g., Febi Bilstein).
- The VIN/chassis number identifies the exact truck: `VF6…` = Renault Trucks (France);
  characters 4–9 describe the vehicle, character 10 the model year.
- Third-party truck VIN catalogues (e.g., Topmotive) cover DAF, IVECO, MAN, Mercedes-Benz,
  Renault, Scania and Volvo — the same brand set our store sells.
- Renault Trucks is part of the **Volvo Group**: many parts (DXi engines, gearboxes) are
  shared with Volvo under different numbers.

**→ Features for us**
- **Normalised search**: ignore spaces, dots and dashes, so `74 22 048 719`, `7422048719`
  and `74-22-048-719` all find the same part.
- Client fleet: store each client's **trucks with VIN**, so the clerk can pick "the client's
  Premium 420" instead of re-asking.
- Show the **WMI** (first 3 VIN characters) as the brand automatically.
- Cross-reference between brands (Renault ↔ Volvo) is just another reference line.

Sources: [Topmotive Truck Solutions](https://topmotive.eu/?p=28541), [AZ Motor Factors example listing](https://www.azmotorfactors.co.uk/product/febi-radiator-hose-pipe-for-renault-trucks-c-d-febi-bilstein-107550), [VIN structure example](https://fastcarcheck.uk/vin-check/VF6VF000X67222509)

---

## 3. MAN — "Genuine Parts" vs "ecoline" (remanufactured) and cores

- MAN sells **new genuine parts** and **ecoline** parts: remanufactured, for vehicles older
  than 4 years, priced to match the vehicle's value, same 24-month warranty.
- Returned used parts (**cores**) are the raw material for remanufacturing. For engines,
  a charge depends on the condition of the returned old engine.
- MAN numbers look like `51.05501-7174`.

**→ Features for us**
- Article **condition**: `Neuf`, `Échange standard (reconditionné)`, `Occasion`.
- **Consigne / core deposit**: an exchange part can carry a deposit. The sale adds the
  deposit; when the client brings the old part back, a **retour consigne** refunds it.
  Track open consignes per client.
- **Garantie** field per article (months), shown on the invoice.

Sources: [MAN ecoline brochure](https://www.man.eu/ntg_media/media/hu/content_medien/doc/bw_services_1/original_teile_1/br_MAN_Parts_ecoline_Umwelt_2018.pdf), [MAN ecoline+ engines](https://www.man.eu/ntg_media/media/hu/content_medien/doc/bw_services_1/original_teile_1/br_motoren_ecoline_plus_210x210mm_2017_de_screen.pdf), [Fleet News – MAN 2-year warranty](https://www.fleetnews.co.uk/news/truck-news/2017/05/22/man-extends-warranty-for-parts-and-repairs-to-two-years)

---

## 4. ZF Aftermarket — kits, exploded views, long-term supply

- ZF's catalogue links **exploded drawings** and original part numbers to identify components.
- The range is organised as: complete/exchange units, **repair kits**, components, oil.
- Exchange units (e.g., Ecosplit gearboxes) available in 24 h.
- Spare parts supplied up to 15 years after production ends (transmissions).

**→ Features for us**
- **Kits / nomenclature**: an article can be a kit made of other articles
  (e.g., clutch kit = disc + pressure plate + bearing). Sell as a kit or split.
- **Families / sub-families** follow the way makers organise parts:
  Moteur, Embrayage, Boîte de vitesses, Pont & essieux, Freinage, Suspension, Direction,
  Électricité, Éclairage, Filtration, Refroidissement, Carrosserie & cabine, Huiles & fluides.
- Article can hold **photos / a scanned drawing** to help the clerk confirm the part.

Sources: [ZF press release](https://press.zf.com/press/en/releases/release_26241.html), [ZF trucks product portfolio](https://aftermarket.zf.com/en/aftermarket-portal/our-portfolio/trucks-trailers-buses/products/), [ZF transmissions](https://aftermarket.zf.com/en/aftermarket-portal/our-portfolio/trucks-trailers-buses/products/transmissions/), [ZF axles](https://aftermarket.zf.com/en/aftermarket-portal/our-portfolio/trucks-trailers-buses/products/axles)

---

## 5. Volvo Trucks — PartsASIST

Volvo's public parts tool lets you search by:
**genuine catalogue**, **all-makes catalogue**, **VIN**, **part number**, **description**,
**VMRS code**, or **partial part number**. Its fleet tool (MyFleet) matches a customer to
**the VINs they own**, with favourites and unit numbers.

**→ Features for us**
- One search box accepting: partial number, description words, barcode, vehicle.
- **Partial match** (type `22048` → finds `7422048719`).
- Client **fleet** with unit numbers (e.g., "Camion 12") and **favourite parts per client**
  (what they usually buy → one-click re-sale).

Sources: [Volvo Trucks Canada – PartsASIST](https://www.volvotrucks.ca/en-ca/parts-and-services/parts/partsasist/)

---

## Summary of features driven by research

| Feature | Driven by |
|---------|-----------|
| Multiple references per article, normalised search, partial match | TecDoc, Renault, Volvo |
| Vehicle compatibility + client fleet with VIN | TecDoc, Renault, Volvo |
| Editable cross-references (store fixes gaps) | TecDoc caveats |
| Neuf / Échange standard / Occasion + consigne | MAN ecoline |
| Warranty per article | MAN, ZF |
| Kits (nomenclature) | ZF |
| Families like OEM catalogues, photos/drawings | ZF |
| Favourite parts per client | Volvo MyFleet |
| Future TecDoc import | TecDoc |
