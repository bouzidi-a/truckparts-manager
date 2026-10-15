# 11 — Éditeur de factures (invoice designer)

The store owner must be able to **design the sales invoice alone**, without a developer:
its shape, the logo, the store name, the title, the colours, the columns, the texts.
The page is always **A4 (210 × 297 mm)**.

This file specifies the **Éditeur de modèles**: a visual editor inside the desktop app
(Paramètres › Impression › Modèles de documents).

---

## 1. Principles

1. **What you see is what prints.** The editor shows a real A4 page; the preview, the PDF
   and the paper print come from the same model.
2. **Full freedom.** Every element can be moved, resized, restyled, renamed, hidden or deleted.
3. **Safe.** The editor warns (never blocks) when a legally required field is hidden (§8),
   and old invoices always reprint exactly as they were (§9).
4. **One editor for all A4 documents.** Designed first for the **facture de vente**, then reused
   for proforma, devis, avoir, bon de livraison, bon de commande, relevé.

---

## 2. Who can edit

- New permission: **"Modifier les modèles d'impression"**.
- Given by default to **Admin** and **Gérant**. The owner can give it to any role or user.
- Every saved change is recorded in the audit journal (who, when, which template).

---

## 3. The editor screen

```
┌──────────────────────────────────────────────────────────────────────────────────┐
│ Modèle : [Facture — Classique ▼]  ★ par défaut   ↶ ↷   Zoom [100% ▼]  Aperçu  Enregistrer │
├──────────────┬────────────────────────────────────────────────┬──────────────────┤
│ ÉLÉMENTS     │   ┌──────────── A4 210 × 297 mm ────────────┐  │ PROPRIÉTÉS       │
│ + Logo       │   │ [LOGO]  NOM DU MAGASIN        FACTURE   │  │ Élément : Titre  │
│ + Texte      │   │         adresse · tél        N° · Date  │  │ Texte : FACTURE  │
│ + Titre      │   │ ┌Client──────────┐ ┌Références────────┐ │  │ Police : …       │
│ + Bloc client│   │ └────────────────┘ └──────────────────┘ │  │ Taille : 22 pt   │
│ + Tableau    │   │ ┌Réf.┬Désignation──┬Qté┬P.U.┬Montant┐ │  │ Couleur : ■      │
│ + Totaux     │   │ │    │              │   │    │       │ │  │ Alignement : ≡   │
│ + Montant    │   │ └────┴──────────────┴───┴────┴───────┘ │  │ Position X/Y mm  │
│   en lettres │   │  Arrêtée la présente…    Net à payer   │  │ Taille L/H mm    │
│ + Image      │   │  Cachet et signature                    │  │ Cadre / fond     │
│ + Forme      │   └─────────────────────────────────────────┘  │ Afficher sur :   │
│ + Code QR    │                                                │ ☑ 1re page ☐ toutes│
│ CALQUES      │   règles en mm · grille 1 mm · aimantation     │ 🔒 Verrouiller    │
└──────────────┴────────────────────────────────────────────────┴──────────────────┘
```

- **Left**: elements to add + list of layers (order, lock, hide).
- **Centre**: the A4 page with rulers in mm, grid, snapping, margins shown as dotted lines.
- **Right**: properties of the selected element.
- Mouse: drag to move, handles to resize. Keyboard: arrows move 1 mm (Shift = 5 mm),
  Ctrl+Z / Ctrl+Y undo/redo, Ctrl+D duplicate, Del delete.
- Tools: align left/centre/right/top, distribute evenly, bring to front / send to back.

---

## 4. Elements and what the owner can change

| Element | What can be edited |
|---------|--------------------|
| **Logo** | Upload PNG / JPG / SVG; position; size (keep proportions); transparency; several logos allowed |
| **Nom du magasin** | Free text, font, size, bold/italic, colour, alignment |
| **Coordonnées & identifiants** | Each line on/off and in any order: adresse, téléphones, email, site, **RC, NIF, NIS, AI**, RIB/CCP, capital; label of each line editable |
| **Titre du document** | Any text: "FACTURE", "Facture de vente", "فاتورة", bilingual; style; frame |
| **Numéro, date, page** | Labels editable ("N°", "Date :", "Page 1/2"); date format |
| **Bloc client** | Fields on/off (nom, adresse, téléphone, RC, NIF, NIS, AI, code client), labels, frame, background |
| **Bloc références** | BL d'origine, véhicule / VIN / immatriculation, vendeur, mode de paiement, échéance — each on/off |
| **Tableau des lignes** | Columns: choose, **order**, **rename**, width, alignment (N°, code, **réf. OE**, désignation, marque, qté, unité, P.U., remise, montant, emplacement); header colour and font; borders; alternate row colour; row height; max lines per page |
| **Totaux** | Each line on/off and renamed: Total, Remise, **Net à payer**, Versé, Reste à payer, Ancien solde, Nouveau solde; position; frame |
| **Montant en lettres** | Prefix text ("Arrêtée la présente facture à la somme de :"), currency words ("dinars algériens", "centimes"), French and/or Arabic |
| **Texte libre** | Unlimited: conditions de vente, garantie, retours, slogan, horaires, "Merci de votre confiance"; may contain **variables** (§5) |
| **Image libre** | Scanned **cachet** (stamp), **signature**, brand pictures, any image |
| **Formes** | Line, rectangle, rounded rectangle, circle; border width/colour; fill colour — to build any shape of invoice |
| **Code QR / code-barres** | Contains the document number (for fast reprint/return search) |
| **Filigrane** (watermark) | Text or image in the background: DUPLICATA, ANNULÉE, PROFORMA, or the logo faded |
| **Fond de page** | A full A4 image (scanned **papier à en-tête**) behind everything |
| **Pied de page** | Text, page number, on every page |

For every element: position X/Y and size in mm, rotation (0/90°), shown on *first page / last page /
every page*, locked or not, hidden or not.

---

## 5. Variables (dynamic fields)

Any text element can mix fixed words and variables between braces. Examples:

| Variable | Prints |
|----------|--------|
| `{magasin.nom}` `{magasin.adresse}` `{magasin.tel}` | Store info from Paramètres |
| `{magasin.rc}` `{magasin.nif}` `{magasin.nis}` `{magasin.ai}` | Store identifiers |
| `{document.titre}` `{document.numero}` `{document.date}` | Invoice title, number, date |
| `{client.nom}` `{client.adresse}` `{client.nif}` … | Client info |
| `{vehicule.modele}` `{vehicule.vin}` `{vehicule.immatriculation}` | The client's truck |
| `{total.net}` `{total.lettres}` `{total.remise}` | Totals |
| `{paiement.mode}` `{paiement.verse}` `{paiement.reste}` | Payment |
| `{vendeur.nom}` | Clerk |
| `{page}` / `{pages}` | Page numbers |

Example: `Facture n° {document.numero} du {document.date} — Client : {client.nom}`.
The editor offers a **variable picker** so the owner never needs to type braces.

---

## 6. Templates (modèles)

- **Several templates** per document type (e.g., "Facture — Classique", "Facture — Garage").
- One is the **default**; the clerk can choose another at print time.
- Optional: a **default template per client** (e.g., a big transport company wants its PO number shown).
- **Starter gallery**: 3 ready designs to start from — *Classique* (frames, sober), *Moderne*
  (coloured header band), *Compact* (more lines per page).
- **Duplicate**, rename, delete (not the last one), **reset** to the original design.
- **Export / import** a template as a file (backup, or copy from one PC to another).
- The **ticket 80 mm** has a simpler editor: logo, header lines, footer lines, show/hide fields
  (not a free canvas, because thermal paper is narrow).

---

## 7. A4 rules

- Paper: **A4 portrait, 210 × 297 mm** (fixed for invoices).
- Margins: editable (default 10 mm all sides); elements can't go outside the printable area
  (the editor shows it in grey).
- **Several pages**: the lines table continues on the next page automatically.
  Options: repeat header on every page or only the first; totals on the last page only;
  optional *"À reporter"* sub-total at the bottom of each page and *"Report"* at the top of the next.
- **Pre-printed paper mode**: if the store uses paper with the header already printed,
  the static elements (logo, name, frames) are shown in the editor but **not printed**.
- **Printer calibration**: shift X/Y in mm per printer, to fix printers that print a few mm off.
- Output: print directly, or save as **PDF** (same result).

---

## 8. Safety checks (warn, never block)

When saving, the editor checks that the **facture** still shows what Algerian invoices must carry
(décret exécutif 05-468, see [08 §4](08-document-types.md)):
store name, address, **RC, NIF, NIS, AI**, invoice number, date, client identity, désignation,
quantity, unit price, total, **total in words**.

If one is hidden: a yellow message *"Le NIF du magasin n'est pas affiché sur la facture"*, with
**Afficher** / **Garder ainsi**. The owner decides.

Other checks: element outside the printable area, text too small (< 7 pt), logo of very low
resolution, table too narrow for the selected columns.

---

## 9. Versions — old invoices never change

- Each save creates a **new version** of the template.
- A validated invoice remembers the **template version** used to print it.
- A **reprint** of an old invoice uses its original version (identical to the first print,
  plus the DUPLICATA watermark). Option: "Réimprimer avec le modèle actuel".

---

## 10. Language and writing direction

- Each text element: French or Arabic, with direction **left-to-right** or **right-to-left**.
- Bilingual layouts are possible (French on the left, Arabic on the right).
- Arabic-capable fonts are bundled with the app; the owner can add fonts installed on Windows.

---

## 11. Data model (see [04-data-model.md](04-data-model.md))

- **ModeleImpression**: id, nom*, type_document* (FACTURE, PROFORMA, DEVIS, AVOIR, BL, …),
  format (`A4` | `TICKET_80`), par_defaut (bool), actif, version_courante
- **ModeleVersion**: modele →, numero_version, contenu (the full design: page settings + list of
  elements with type, position and size in mm, style, text/variables, visibility rules),
  cree_par →, cree_le
- **ImageModele**: id, nom, fichier (logo, cachet, signature, fond de page)
- **Document** gets: modele_version → (version used for the first print)

---

## 12. Build plan

- **Stage 4** (with the sales documents): the engine that prints a template, the 3 starter
  designs, and a **first editor**: logo, texts, title, show/hide/rename fields and columns,
  colours, fonts, positions with the mouse.
- **Stage 4b** (≈ 2 weeks): full editor — shapes, layers, alignment tools, variables picker,
  multi-page options, pre-printed paper, calibration, versions, import/export, Arabic RTL.
- Then reuse the same editor for every other A4 document.

**Built in Stage 4b** (2026-10-15): everything above for Facture, BL, Devis, Proforma, Avoir and Relevé, plus the simple
ticket editor and printer calibration. Not built yet: amount in words **in Arabic** (French only; Arabic text and
right-to-left are supported), a default template per client (optional), templates for Bon de commande (arrives with
Stage 5 — Achats; done: Bon de commande, Bon de réception, Retour fournisseur and Bon de sortie templates). PDF output goes through the Windows « Microsoft Print to PDF » printer. No fonts are bundled:
Windows fonts that write Arabic (Segoe UI, Arial, Tahoma) are used.

**Done when**: the owner, alone, recreates the store's current paper invoice in the editor in
under 30 minutes, prints it, and it matches on paper.
