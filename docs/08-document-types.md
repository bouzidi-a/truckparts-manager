# 08 — Document Types (factures, bons, tickets…)

The store prints many different documents. They differ in **what they do** to stock,
to the client's balance, and in whether they are a **legal invoice**. This file is the
reference for all of them.

> Sources for this file: the invoice types in Dolibarr and Odoo (open-source ERPs),
> the European invoice type codes (EN 16931 / UNTDID 1001), and the Algerian décret
> exécutif n° 05-468 (as an example country; to confirm, see [07-open-questions.md](07-open-questions.md)).
> Full links are at the end.

---

## 1. Overview: 26 documents in 6 families

| # | Document | Family | Format | Prefix | Moves stock? | Changes client/supplier balance? | Legal invoice? | v1? |
|---|----------|--------|--------|--------|--------------|-----------------------------------|----------------|-----|
| 1 | **Ticket de caisse** | Vente comptoir | 80 mm | `TK` | Yes (out) | No (paid at once) — Yes if à crédit | No | ✅ |
| 2 | **Devis** | Avant-vente | A4 | `DV` | No | No | No | ✅ |
| 3 | **Facture proforma** | Avant-vente | A4 | `PF` | No | No | No | ✅ |
| 4 | **Bon de commande client** | Avant-vente | A4 | `BCC` | No (no reservation yet) | No | No | Stage 7 ✅ |
| 5 | **Bon de livraison (BL)** chiffré / non chiffré | Livraison | A4 / A5 | `BL` | Yes (out) | Yes (debit) | No | ✅ |
| 6 | **Facture** (standard) | Facturation | A4 | `FA` | Yes if direct, No if from BL | Yes (debit) | **Yes** | ✅ |
| 7 | **Facture récapitulative** (groupe de BL) | Facturation | A4 | `FA` | No (BL already did) | No (BL already did) | **Yes** | ✅ |
| 8 | **Facture d'acompte** | Facturation | A4 | `FAC` | No | Yes (credit when paid) | **Yes** | Stage 7 ✅ |
| 9 | **Facture d'avoir** (avoir) | Correction | A4 | `AV` | Yes (in) if goods return | Yes (credit) | **Yes** | ✅ |
| 10 | **Facture rectificative** (remplacement) | Correction | A4 | `FA` | Same as original | Replaces original | **Yes** | Stage 7 ✅ |
| 11 | **Bon de retour client** | Retours | A4 / 80 mm | `BRC` | Yes (in) | Via avoir | No | ✅ |
| 12 | **Reçu de consigne** | Consignes | 80 mm / A5 | `CS` | No | Yes (deposit) | No | ✅ |
| 13 | **Bon de retour consigne** | Consignes | 80 mm / A5 | `RCS` | Old part → zone Consignes | Yes (refund) | No | ✅ |
| 14 | **Certificat / bon de garantie** | Après-vente | A4 | `GR` | No | No | No | Stage 7 ✅ |
| 15 | **Reçu de paiement** (bon de versement) | Trésorerie | 80 mm / A5 | `RG` | No | Yes (credit) | No | ✅ |
| 16 | **Relevé de compte client** | Trésorerie | A4 | — | No | No (report) | No | ✅ |
| 17 | **Lettre de relance** | Trésorerie | A4 | — | No | No | No | Stage 7 ✅ |
| 18 | **Rapport de clôture de caisse (Z)** | Trésorerie | 80 mm / A4 | `Z` | No | No | No | ✅ |
| 19 | **Bon de commande fournisseur** | Achats | A4 | `BCF` | No (en commande) | No | No | ✅ |
| 20 | **Bon de réception** | Achats | A4 | `BR` | Yes (in) | Yes (we owe) | No | ✅ |
| 21 | **Bon de retour fournisseur** | Achats | A4 | `BRF` | Yes (out) | Yes (they owe) | No | ✅ |
| 22 | **Bon de transfert** (entre dépôts) | Stock | A4 | `BT` | Yes (move) | No | No | Stage 7 ✅ |
| 23 | **Bon de sortie** (casse, usage interne) | Stock | A4 | `BS` | Yes (out) | No | No | ✅ |
| 24 | **Bon de préparation** (picking list) | Stock | A4 / 80 mm | — | No | No | No | ✅ |
| 25 | **Fiche d'inventaire** (feuille de comptage) | Stock | A4 | `INV` | On validation | No | No | ✅ |
| 26 | **Étiquettes** (article / emplacement) | Stock | Label 50×25 / 100×50 | — | No | No | No | ✅ |

**v1 = 19 documents.** The "Later" documents were built in Stage 7 (v0.8.0); the facture export / en devise is still later.

The **Facture** also has 4 **variants** (§3.5b): facture sur ticket, **facture exonérée de TVA**,
facture avec droit de timbre, facture export. The printed layouts are in §7.

---

## 2. The sales flow (how documents turn into each other)

```
                    ┌──────────► Facture proforma (PF) ──┐
                    │                                     │ client accepts
 Devis (DV) ────────┤                                     ▼
                    └──────────► Bon de commande (BCC) ──► Bon de livraison (BL) ──┐
                                                          │                         │ several BL
                                                          ▼                         ▼
 Ticket (TK) ──── "facture sur ticket" ──────────►   Facture (FA)  ◄──  Facture récapitulative (FA)
                                                          │
                                       error before payment│ error after payment / return
                                                          ▼                ▼
                                          Facture rectificative     Facture d'avoir (AV)
```

**One click converts** a document into the next one. Lines are copied, and the new
document remembers its origin (`document_origine`).

**Rule against double counting:** stock and balance move **once**, at the first document
that represents the real delivery:
- Ticket or BL → moves stock and balance.
- Facture made from a BL / ticket → moves **nothing** again, it only becomes the legal document.
- Facture made directly (no BL) → moves stock and balance itself.

---

## 3. Each document in detail

### 3.1 Ticket de caisse `TK` — the everyday counter sale
- Printed on the **80 mm thermal printer**, in under a second.
- Content: store header, date/time, ticket number, clerk name, lines (code, short
  désignation, qty, price, total), total, payment mode, cash given, change (rendu),
  short footer (return policy, "merci").
- If the client asks for an invoice later → **"Facture sur ticket"**: creates a facture
  linked to the ticket, no new stock movement. A ticket can be invoiced **only once**.

### 3.2 Devis `DV`
- A price offer with a **validity date** (default 15 days, configurable).
- Optional: reserve stock for the devis (off by default).
- Status: brouillon → envoyé → accepté / refusé / expiré.

### 3.3 Facture proforma `PF`
- Looks like an invoice, titled **"FACTURE PROFORMA"**, with the mention
  *"Document sans valeur comptable"*.
- Used by companies and public bodies to get budget approval or to pay **before** delivery.
- Has its own numbering (`PF-2026-00001`), never mixed with real invoices.
- Converts into BL or Facture when the client pays/orders.

### 3.4 Bon de livraison `BL` — chiffré or non chiffré
- Proof that the goods left the store. Signed by the client (signature box + name + date).
- **Chiffré** (with prices) or **non chiffré** (quantities only — e.g., when the driver
  of a transport company collects the parts and the boss should see prices only on the invoice).
- Shows the **emplacement** (rayon) of each line on the internal copy, to help preparation.
- Moves stock and adds to the client balance.
- Legal note (Algeria example): between businesses a facture is the rule. Under décret 05-468
  a BL may **replace** the invoice only for regular, repeated sales to the same client
  (at least 3 per week) and with prior authorisation from the Direction de wilaya du commerce.
  Otherwise the BLs must end in a facture (often the monthly facture récapitulative).

### 3.5 Facture `FA` — the legal invoice
- Continuous numbering **without gaps** per year: `FA-2026-00001`, `FA-2026-00002`…
- Once validated it is **locked**: no edit, no delete. Corrections only via avoir or rectificative.
- Shows: all mandatory fields (§4), lines with **OE reference** if wanted, **Total** and
  **Net à payer** (no TVA lines — the store doesn't charge TVA, see §4), **total in words**
  ("Arrêtée la présente facture à la somme de…"), payment mode and due date, amounts already
  paid, rest to pay.
- Print copies: **Original** + **Copie** (configurable). Reprints say **"DUPLICATA"**.
- Its look (logo, name, title, shape, columns, texts) is **designed by the owner** in the
  invoice editor: [11-editeur-factures.md](11-editeur-factures.md). Always A4.

### 3.5b Variants of the facture (same `FA` numbering, different content)

A variant is **not a new document type**: it's a normal facture whose content changes because
of the client or the payment. The app picks the variant automatically.

| Variant | When | What changes on the printed facture | v1? |
|---------|------|-------------------------------------|-----|
| **Facture sur ticket** | A walk-in client already paid with a ticket and comes back for an invoice | Mention *"Facture établie sur ticket n° TK-…"*; no new stock movement, no new payment; a ticket can be invoiced only once | ✅ |
| **Facture exonérée de TVA** | *Only if the store switches to "Avec TVA" mode one day.* The client has a valid TVA exemption | TVA column = 0 and hidden; mention *"Exonéré de TVA"* + exemption reference | Off |
| **Facture avec droit de timbre** | *Only if the accountant asks for it.* Paid in cash | Extra line *"Droit de timbre"* before *"Net à payer"* | Off |
| **Facture export / en devise** | Sale to a client abroad, priced in EUR or another currency | Currency, exchange rate and date; Incoterm optional | Later |

> **The store's case (confirmed): Algeria, no TVA.** The default settings are *Régime fiscal =
> Sans TVA*: prices are final, invoices show **Total / Net à payer** only, and the two "Off"
> variants are hidden. They stay in the design so a future change of tax regime is a setting,
> not a rewrite.

**Rules for the tax-free invoice (only in "Avec TVA" mode)**
1. The exemption is stored on the **fiche client**: *exonéré TVA* (yes/no), attestation number,
   issue date, **end date**, scanned copy of the document.
2. When the attestation is **expired or missing**, the app refuses the exemption and invoices
   with normal TVA (owner can override with a password — logged in the audit journal).
3. The exemption reference is **copied into the facture** at validation, so later changes on the
   client don't change old invoices.
4. Exempt sales are reported separately in the TVA report (for the accountant).
5. An exempt client can still buy with TVA (e.g., parts not covered by the exemption):
   the clerk can switch the exemption off **for one document**.

### 3.6 Facture récapitulative `FA` (groupe de BL)
- For garages and transport companies that take parts all month: at month end, select the
  client's non-invoiced BL → one facture listing them (grouped by BL number and date, or merged).
- It's a normal legal invoice (same `FA` numbering); it only references BLs.

### 3.7 Facture d'acompte `FAC` *(Stage 7)*
- When a client pays an advance (e.g., an ordered gearbox). The final facture deducts it.
- Built: created from a BCC, devis or proforma (« Acompte »), paid at once (it counts in the cash register like a
  payment). The BL or facture made from that order deducts every unused deposit once; an unused deposit can be refunded
  with an avoir.

### 3.8 Facture d'avoir `AV`
- Cancels all or part of a facture: return of goods, price error after payment, commercial gesture.
- Always linked to the original facture.
- The credit can be **refunded** (cash) or **kept as a credit** on the client account.

### 3.9 Facture rectificative `FA` *(Stage 7)*
- Replaces an invoice that has an error **and no payment yet** (like Dolibarr's "replacement invoice").
  The original becomes "abandonnée". After payment → use an avoir instead.
- Built: only for a direct facture (not a récapitulative) without payment, avoir or consigne. The new facture takes a
  new FA number; the original is cancelled, its stock comes back, and both carry « annule et remplace » notes.

### 3.10 Bon de retour client `BRC`
- Records what came back, why (erreur de référence, défectueux, non monté…), and where it goes:
  back to its **rayon** (resaleable) or to the **Quarantaine** zone (defective → supplier warranty).
- Generates an avoir or a cash refund (owner right needed for cash refunds).

### 3.11 Reçu de consigne `CS` & Bon de retour consigne `RCS`
- Exchange parts (échange standard: injectors, starters, compressors, clutches, gearboxes…)
  carry a **deposit**. The sale prints the deposit amount separately from the part price.
- When the old part comes back: inspection result (bon / incomplet / refusé), refunded amount,
  and the old part goes to the **Consignes** zone, waiting to be sent to the supplier.

### 3.12 Certificat de garantie `GR` *(Stage 7)*
- For expensive parts: article, serial number (if any), date, warranty months, conditions.
- Built on A4 (the store prints everything on A4): one per piece sold, months from the article fiche by default,
  conditions from the settings (kept on the certificate), searchable by serial number.

### 3.13 Reçu de paiement `RG`
- Every payment received from a client: amount, mode (espèces, chèque n°/banque/échéance,
  virement), which documents it pays, new balance.

### 3.14 Relevé de compte client
- Statement for a period: opening balance, every document and payment, closing balance,
  aging (0–30 / 31–60 / 61–90 / >90 days).

### 3.15 Lettre de relance *(Stage 7)*
- Payment reminder for overdue amounts, 3 levels (amicale, ferme, mise en demeure).
- Built: overdue = due date passed (or N days after the document when it has none); the next level is proposed after
  N days since the last reminder; texts and delays in the settings; every letter is kept (history, reprint).

### 3.16 Rapport de clôture de caisse `Z`
- Opening float, sales by payment mode, cash in/out, expenses, expected cash, counted cash,
  difference (écart), clerk signature.

### 3.17 Bon de commande fournisseur `BCF`
- Lines with **the supplier's reference** (not ours), quantities, last price, currency.
- Can be sent as PDF.

### 3.18 Bon de réception `BR`
- What arrived vs what was ordered (partial reception allowed), with **destination emplacement**
  per line → prints the labels to put on the parts. Frais d'approche for imports.

### 3.19 Bon de retour fournisseur `BRF`
- Defective/warranty parts or consignes (old cores) sent back to the supplier.

### 3.20 Bon de transfert `BT` *(Stage 7)*
- Moves stock between two **dépôts** (e.g., store → second store or warehouse). Both
  sides sign. (The Algerian décret 05-468 names "bon de transfert" as a regulated document.)
- Built: needs the detailed location mode (quantity per location, so per depot). Each line goes from a location of the
  departure depot to one of the arrival depot (default: where the part already is there, otherwise the depot's
  reception `CODE-REC`). Location codes are unique across depots. Sales still take stock from the main location
  first, whatever its depot.

### 3.21 Bon de sortie `BS`
- Stock out with no sale: casse, perte, usage interne (store's own truck), échantillon.
  Reason is mandatory; owner right needed.

### 3.22 Bon de préparation (picking list)
- For a BL or a big order: lines **sorted by emplacement order** (allée → travée → niveau),
  so the storekeeper walks the store once. See [09-rayons-emplacements.md](09-rayons-emplacements.md).

### 3.23 Fiche d'inventaire `INV`
- Count sheet by allée/zone, sorted by emplacement, with blank "quantité comptée" column
  (theoretical quantity hidden by default for honest counting).

### 3.24 Étiquettes
- **Article label**: code, short désignation, OE ref, emplacement, price (optional), barcode.
- **Emplacement label**: emplacement code in big letters + barcode. See file 09.

---

## 4. Mandatory fields (country pack)

**Confirmed for this store: 🇩🇿 Algeria, régime sans TVA.** The store doesn't charge TVA
(this is typically the case of the *Impôt forfaitaire unique* — IFU — regime, which replaces
TVA, IRG and TAP for small businesses; the accountant confirms the exact regime and any
mention to print, such as "non assujetti à la TVA").

Settings › Fiscalité therefore has:

| Setting | Value for this store | Effect |
|---------|----------------------|--------|
| Pays | Algérie | Identifiers RC, NIF, NIS, AI; currency **DA** (dinar algérien) |
| Régime fiscal | **Sans TVA** | No HT/TVA/TTC columns or lines; prices are final; totals = Total, Remise, Net à payer |
| Mention fiscale (optional text) | empty — to fill if the accountant asks | Printed under the totals |
| Droit de timbre | **Off** | Can be switched on later |

The identifiers (RC, NIF, NIS, AI) are **not taxes**: they identify the store and the client
and are still printed on invoices.

Mandatory mentions are **configured, not hard-coded**, so the app keeps working if the regime changes.
They're printed on legal documents (Facture, Avoir, Rectificative, Acompte) and optionally on others.

**Seller (store) block** — common base:
raison sociale / nom, forme juridique, capital social, activité, adresse, téléphone, email,
bank (RIB), plus the country's identifiers.

**Buyer (client) block**: name / raison sociale, forme juridique, activité, adresse, + identifiers
(when the client is a business).

**Invoice block**: number, date, payment mode, payment date/due date, désignation & quantity,
unit price, total **in figures and in words** (+ tax nature and rate only in "Avec TVA" mode).

| Country pack | Seller/buyer identifiers | Tax notes |
|------------------------|--------------------------|-----------|
| 🇩🇿 **Algeria (this store)** | RC, NIF, NIS, Article d'imposition (AI) | **Sans TVA** (confirmed by the owner). Décret 05-468 governs facture, BL, bon de transfert and facture récapitulative. |
| 🇲🇦 Morocco | ICE, IF, RC, Patente, CNSS | TVA 20 % normal |
| 🇹🇳 Tunisia | Matricule fiscal, RC | TVA 19 % normal, timbre fiscal |
| 🇪🇺 EU (France, etc.) | SIREN/SIRET, TVA intracom | EN 16931 e-invoicing (Factur-X) — only if one day needed |

> These are starting points. The store's accountant validates the final list before Stage 4.

---

## 5. Common rules for all documents

1. **Numbering**: `PREFIX-YEAR-NNNNN`, one counter per type and per year, never reused.
   Legal invoices: no gaps — a cancelled draft never takes a number (numbers are given at validation).
2. **Draft → Validated → (Paid) → (Cancelled)**. Only drafts can be edited or deleted.
3. **Nothing validated is ever deleted.** Cancellation = a linked correcting document + audit log.
4. **Prices are frozen** in the document (later price changes don't modify old documents).
5. **Reprint** of a validated document prints "DUPLICATA" and is logged.
6. **Language**: French by default; Arabic text blocks (right-to-left) possible in templates.
7. **Templates**: the owner designs every A4 document (logo, name, title, shape, colours, columns,
   texts) in the **invoice editor** — see [11-editeur-factures.md](11-editeur-factures.md).
   Number of copies and printer per document type in Paramètres › Impression.
8. **Export**: PDF for every document; email/WhatsApp sending later.
9. **EU code mapping** (for a future e-invoice export): Facture = 380, Avoir = 381,
   Rectificative = 384, Acompte = 386, Proforma = 325.

---

## 6. What each module prints (quick map)

| Module | Documents |
|--------|-----------|
| Vente comptoir | Ticket, BL, Facture, Reçu de consigne, Reçu de paiement |
| Ventes | Devis, Proforma, BCC, BL, Facture, Facture récapitulative, Avoir, Bon de retour client |
| Achats | BCF, Bon de réception, Bon de retour fournisseur |
| Stock | Bon de sortie, Bon de transfert, Bon de préparation, Fiche d'inventaire, Étiquettes |
| Trésorerie | Reçu de paiement, Relevé, Relance, Rapport Z |

---

## 7. Print layouts

All A4 documents share **one skeleton** (header, parties, lines, totals, footer). Only the title,
the columns and the bottom block change. The example values are invented.

These are the **default designs** delivered with the app. The owner can change everything
(logo, name, title, shape, colours, columns, texts) in the invoice editor —
[11-editeur-factures.md](11-editeur-factures.md). Invoices are always **A4**.

### 7.1 Facture A4 (also used by Proforma, Avoir, Rectificative, Acompte, Récapitulative)

```
┌─────────────────────────────────────────────────────────────────────────────┐
│ [LOGO]  SARL EXEMPLE PIÈCES PL                          FACTURE             │
│         Pièces de rechange poids lourds                 N° FA-2026-00153    │
│         Zone industrielle, lot 12 — Ville               Date : 14/10/2026   │
│         Tél. 000 00 00 00                               Page 1/1   ORIGINAL │
│         RC … · NIF … · NIS … · AI … · RIB …                                 │
├──────────────────────────────────┬──────────────────────────────────────────┤
│ CLIENT                           │ RÉFÉRENCES                               │
│ TRANSPORTS SALAH (SARL)          │ BL n° BL-2026-00412 du 12/10/2026        │
│ Transport de marchandises        │ Véhicule : Renault Premium 420 · VF6…    │
│ Adresse …                        │ Vendeur : Ahmed                          │
│ RC … · NIF … · NIS … · AI …      │ Mode de paiement : à crédit, 30 jours    │
├────┬──────────────┬──────────────────────────┬─────┬─────────┬─────┬────────┤
│ N° │ Référence    │ Désignation              │ Qté │ P.U.    │ Rem.│ Montant│
├────┼──────────────┼──────────────────────────┼─────┼─────────┼─────┼────────┤
│ 1  │ 7422048719   │ Durite radiateur (Febi)  │  2  │ 4850,00 │ 5 % │ 9215,00│
│ 2  │ 51.05501-7174│ Filtre à huile MAN D26   │  4  │ 2150,00 │ 5 % │ 8170,00│
│ 3  │ 1316298056   │ Kit réparation ZF Ecospl.│  1  │38500,00 │ 5 % │36575,00│
├────┴──────────────┴──────────────────────────┴─────┴──┬──────┴─────┴────────┤
│ Arrêtée la présente facture à la somme de :           │ Total     56 800,00 │
│ cinquante-trois mille neuf cent soixante              │ Remise     2 840,00 │
│ dinars algériens.                                     │ NET À PAYER         │
│                                                       │        53 960,00 DA │
├───────────────────────────────────────────────────────┴─────────────────────┤
│ Conditions : garantie selon article · retours sous 8 jours avec facture     │
│ Cachet et signature                                                          │
└─────────────────────────────────────────────────────────────────────────────┘
```

What changes per type:

| Type | Title | Bottom block |
|------|-------|--------------|
| Proforma | FACTURE PROFORMA + *"Document sans valeur comptable"*, validity date | No "Net à payer", shows "Valable jusqu'au …" |
| Avoir | FACTURE D'AVOIR + *"Avoir sur facture n° …"* | Amounts as credits; "Remboursé" or "Crédit client" |
| Récapitulative | FACTURE (récapitulative) | Lines grouped under each BL number and date |
| Reprint | + diagonal watermark **DUPLICATA** | — |
| *Avec TVA (only if the regime changes)* | FACTURE | Columns P.U. HT / Mt HT, lines Total HT, TVA, Total TTC |

### 7.2 Bon de livraison A4/A5 (chiffré or non chiffré)

```
┌───────────────────────────────────────────────────────────────┐
│ [LOGO] SARL EXEMPLE PIÈCES PL              BON DE LIVRAISON   │
│                                            N° BL-2026-00412   │
│ Client : TRANSPORTS SALAH                  Date : 12/10/2026  │
│ Enlevé par : chauffeur ……………  Véhicule : ………………              │
├────┬──────────────┬───────────────────────────┬─────┬─────────┤
│ N° │ Référence    │ Désignation               │ Qté │ Empl.*  │
├────┼──────────────┼───────────────────────────┼─────┼─────────┤
│ 1  │ 7422048719   │ Durite radiateur (Febi)   │  2  │B-04-2-05│
│ 2  │ 51.05501-7174│ Filtre à huile MAN D26    │  4  │A-02-3-01│
├────┴──────────────┴───────────────────────────┴─────┴─────────┤
│ Nombre d'articles : 6                                          │
│ Signature magasin               Signature et nom du client     │
└───────────────────────────────────────────────────────────────┘
 * Empl. (emplacement) printed only on the internal copy.
   "Chiffré" adds the P.U., Mt HT and totals columns.
```

### 7.3 Ticket 80 mm

```
      SARL EXEMPLE PIÈCES PL
   Pièces poids lourds — Ville
       Tél. 000 00 00 00
--------------------------------
Ticket TK-2026-08841
14/10/2026 10:42   Caisse 1
Vendeur : Ahmed
--------------------------------
Filtre à air FH13
  1 x 3 200,00          3 200,00
Ampoule H7 24V
  2 x   350,00            700,00
--------------------------------
TOTAL DA                3 900,00
Espèces                 4 000,00
Rendu                     100,00
--------------------------------
Facture sur demande avec ce ticket
Retour sous 8 jours, emballage
d'origine. Merci de votre visite.
        ||| |||| || |||
         TK-2026-08841
```

The barcode at the bottom lets the clerk scan the ticket for a return or a "facture sur ticket".

---

## Sources
- Dolibarr customer invoice types (standard, replacement, credit note, deposit): [Dolibarr wiki – Customers Invoices](https://wiki.dolibarr.org/index.php/Customers_Invoices), [Dolibarr wiki – Suppliers Invoices](https://wiki.dolibarr.org/index.php/Suppliers_Invoices)
- EU invoice type codes 380/381/384/386/389: [i-effect – UNTDID 1001](https://manual.i-effect.com/en/i-effect-manual/latest/untdid-1001-invoice-type-code-bt-3), [Peppol BIS 3.0 – InvoiceTypeCode](https://docs.peppol.eu/poacc/billing/3.0/syntax/ubl-invoice/cbc-InvoiceTypeCode), [Factur-X DocumentTypeCode](https://jsr.io/@stackforge-eu/factur-x/doc/~/DocumentTypeCode)
- Factur-X (Franco-German hybrid PDF invoice): [FNFE-MPE – Factur-X](https://fnfe-mpe.org/factur-x/factur-x_en/)
- Algeria décret 05-468 (facture, BL, bon de transfert, facture récapitulative): [Ministère du Commerce – recueil](https://commerce.gov.dz/fr/reglementation/recueil/conditions-et-modalites-d-etablissement-de-la-facture), [Ministère du Commerce – FAQ facture](https://commerce.gov.dz/fr/questions-frequentes/themes/facture), [Legal Doctrine – summary](https://legal-doctrine.com/edition/quelles-sont-les-conditions-et-modalites-detablissement-dune-facture-en-algerie)
