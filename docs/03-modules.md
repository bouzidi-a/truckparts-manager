# 03 — Modules (the "windows" of the app)

Each module opens as its own **window/tab** inside the main application, so the clerk can
keep *Vente comptoir* open while checking a *Fiche client*.

```
Tableau de bord
├── Ventes
│   ├── Vente en comptoir      (F2)
│   ├── Devis
│   ├── Factures proforma
│   ├── Bons de livraison
│   ├── Factures (+ récapitulatives)
│   ├── Avoirs / Retours
│   └── Consignes (échange standard)
├── Achats
│   ├── Commandes fournisseurs
│   ├── Réceptions
│   ├── Factures fournisseurs
│   └── Retours fournisseurs
├── Articles & Stock
│   ├── Articles               (F3)
│   ├── Familles / Marques / Véhicules
│   ├── Mouvements de stock
│   ├── Emplacements / Plan du magasin
│   ├── Transferts & Bons de sortie
│   ├── Inventaire
│   ├── Réapprovisionnement
│   └── Étiquettes
├── Tiers
│   ├── Clients                (F4)
│   └── Fournisseurs           (F5)
├── Trésorerie
│   ├── Caisse
│   ├── Règlements clients
│   ├── Règlements fournisseurs
│   └── Dépenses
├── Rapports
└── Paramètres (société, fiscalité, utilisateurs, impression, modèles de documents, sauvegarde)
```

---

## M1. Articles & Stock (Gestion des articles)

**Fiche article** — tabs:

| Tab | Content |
|-----|---------|
| Général | Code interne, désignation, famille / sous-famille, marque fabricant (ZF, Knorr…), état (Neuf / Échange standard / Occasion), unité, code-barres, emplacement principal (e.g. `A-03-2-05`, see [09](09-rayons-emplacements.md)), garantie (mois), photo |
| Références | List of references: type (OE / Aftermarket / Interne fournisseur), marque (Renault Trucks, Volvo, MAN, Febi…), numéro. Add/remove freely |
| Compatibilité | Vehicles: marque camion, modèle (Premium, T, Magnum, FH, TGX…), moteur (DXi11, D26…), années |
| Prix | Prix d'achat dernier, PMP (prix moyen pondéré), prix de vente: **Détail**, **Garage**, **Revendeur**; marge % calculated; consigne amount (if exchange part); TVA rate (hidden while the store is "Sans TVA") |
| Stock | Quantité, stock min, stock max, réservé (on quotes/orders), en commande; quantity **per emplacement** (main, reserve, floor, other depot) |
| Kit | If the article is a kit: list of component articles and quantities |
| Historique | All movements: purchases, sales, adjustments, with dates and documents |
| Fournisseurs | Which suppliers sell it, their reference, their last price, delay |

**Search rules (the most important feature of the app)**
- One box, searching **as you type**. Searches code, désignation, **all references**, barcode, and also the
  **family**, the **brand**, the **compatible trucks** and the **location**. Several words combine in any order, each
  word matching any of these (« plaquette man a19 »).
- Locations are typed with or without dashes or leading zeros: « A19 », « A-19 » → `A-19-…`; « A3 » → `A-03-…`.
  A location word needs a digit (or the exact code, e.g. « REC »).
- Normalise: remove spaces, `.`, `-`, `/`, uppercase. `51.05501-7174` = `51055017174`.
- Partial match anywhere in the number.
- Filters: famille, marque camion, modèle, en stock only.
- Result grid shows: **OE ref first**, then the store code, désignation, marque, **stock** (red if 0), emplacement, prix.
- At the counter, the matching parts appear while typing with the closest one chosen; Enter adds it (after a scan,
  the first Enter shows the part, the second adds it).

**Other screens**
- **Mouvements de stock**: every in/out with reason (vente, achat, ajustement, retour, inventaire, casse).
- **Inventaire**: start a count session (all or by family/location), enter counted quantities
  (scanner or keyboard), see differences, validate → adjustments.
- **Réapprovisionnement**: articles below min stock, suggested quantity = max − stock − en commande,
  grouped by preferred supplier → one click creates purchase orders.
- **Emplacements / Plan du magasin**: zones, allées, travées, niveaux, casiers; store map; transfers;
  shelf labels; controls (articles without emplacement, stock left in reception/quarantine).
  Full spec in [09-rayons-emplacements.md](09-rayons-emplacements.md).

---

## M2. Clients (Gestion des clients)

**Client types**: Particulier / Chauffeur, Garage / Atelier, Transporteur / Flotte, Revendeur.
The type sets the **default price level** (Détail / Garage / Revendeur) and default discount.

**Fiche client** — tabs:
- **Identité**: nom / raison sociale, contact, téléphone(s), adresse, wilaya/ville,
  identifiants fiscaux (configurable — see open questions), notes.
- **Conditions**: niveau de prix, remise %, **plafond de crédit**, délai de paiement, bloqué oui/non.
- **Parc véhicules**: trucks of the client — marque, modèle, VIN, immatriculation, numéro de parc, moteur.
- **Situation / Relevé**: all documents and payments, **solde** (balance), aging (0–30, 31–60, 61–90, >90 days).
- **Consignes ouvertes**: exchange parts whose old part is not yet returned.
- **Favoris**: parts they buy often.

**Rules**
- Selling on credit beyond the **plafond** → warning; owner password to override.
- Blocked client → cash only.
- Default "Client comptoir" for anonymous cash sales.

---

## M3. Fournisseurs (Gestion des fournisseurs)

**Fiche fournisseur**: identité, contacts, pays (local / import), devise, délai de livraison
moyen, conditions de paiement, identifiants fiscaux, notes.

Tabs: **Articles fournis** (with their reference & last price), **Commandes**, **Réceptions**,
**Factures**, **Règlements**, **Solde** (what we owe), **Historique des prix**.

**Import purchases (frais d'approche)**: for suppliers abroad, a reception can carry extra
costs (transport, douane, transitaire, banque). These are **spread over the lines**
(by value or by weight) to compute the real **coût de revient**, which feeds the PMP.

---

## M4. Vente en comptoir (counter sale) — the heart of the app

One screen, keyboard-first:

1. **Client** (default "Client comptoir"; F4 to pick). Shows solde & plafond in the header.
   Optional: pick one of the client's trucks → search filters to compatible parts.
2. **Search box** always focused. While typing, the matching parts appear with the closest one chosen (exact
   match first); Enter adds the chosen part. If nothing is shown yet (fast scan + Enter), the first Enter shows the
   parts and the second adds. ↑ ↓ or a click change the choice; nothing is added by a single click.
3. **Lines grid**: code, désignation, ref OE, qté, prix unitaire (from client price level),
   remise %, total, stock left. Edit qty/price/remise inline (price below cost → warning).
4. **Totals**: total, remise, consignes, **Net à payer** (in DA; the store doesn't charge TVA —
   HT/TVA/TTC appear only if the tax regime setting is changed one day).
5. **Payment** (F9), chosen under the lines (no window): Espèces (with « espèces données » → change), Chèque (number,
   bank, date), Carte, Virement or **À crédit**; F9 validates the whole net amount in that mode.
   Shows *rendu monnaie* (change).
6. **Document**: Ticket (80 mm thermal) or Bon de livraison (A4) or Facture (A4).
7. **Mettre en attente** (park the sale) and resume later — useful when a mechanic goes to
   check the truck.

Also: price lookup without selling, quick return of an item, reprint last ticket.

---

## M5. Documents de vente

Flow: **Devis → (Proforma / Bon de commande client) → Bon de livraison → Facture → (Avoir)**.
Each step can convert to the next with one click, keeping lines.
All 26 document types, their effects on stock and balances, legal fields and templates are
specified in [08-document-types.md](08-document-types.md).

- Automatic numbering per type and year: `FA-2026-00001`, `BL-2026-00001`, `DV-2026-00001`.
- A validated facture **cannot be edited** — corrections go through an **avoir**.
- Several BL can be grouped into one facture (monthly invoice for garages/fleets).
- Devis has validity date; reserved stock optional.

## M6. Retours & Consignes

- **Retour client**: from a sale, choose lines and quantities; restock or mark defective;
  generates avoir or cash refund.
- **Consigne**: sale of an exchange part adds the consigne amount; **retour consigne**
  refunds it (fully or partially depending on the old part's condition).
- **Retour fournisseur**: defective / warranty claims back to supplier.

## M7. Achats

**Bon de commande fournisseur** → **Réception** (partial receptions allowed; update stock & PMP;
print location labels) → **Facture fournisseur** (match with receptions) → **Règlement**.

## M8. Trésorerie / Caisse

- **Ouverture de caisse** (fond de caisse) and **clôture** with counted cash vs expected → écart.
- **Journal de caisse**: all cash in/out of the day.
- **Dépenses**: rent, electricity, transport, salaries (category + amount + note).
- **Règlements clients**: pay one or several open documents; partial payments; advances.
- **Règlements fournisseurs**: same on the supplier side; cheques with due dates (échéancier).

## M9. Rapports & Tableau de bord

**Tableau de bord** (home screen): CA du jour / du mois, nombre de ventes, marge,
encaissements, articles en rupture, clients au-delà du plafond, chèques à encaisser cette semaine.

**Rapports** (all filterable by date, exportable to Excel/PDF):
- Ventes par jour / mois / vendeur / client / famille / **marque camion**
- Marge par article / famille
- Top articles (quantité, CA, marge)
- **Stock dormant** (no sale for 6/12 months) — money sleeping on shelves
- Rotation de stock, valeur du stock (au PMP)
- Ruptures & sous-minimum
- Créances clients (aging) & dettes fournisseurs
- Journal de caisse, dépenses par catégorie
- Achats par fournisseur, évolution des prix d'achat
- Chiffre d'affaires by period for the accountant (TVA collectée / déductible only in "Avec TVA" mode)

## M10. Paramètres & Sécurité

- **Société**: name, logo, address, identifiants fiscaux, footer text on documents.
- **Fiscalité**: pays = Algérie, **régime fiscal = Sans TVA** (default for this store), optional
  fiscal mention text; TVA rates and droit de timbre exist but are switched off.
- **Utilisateurs & rôles**: Admin, Gérant, Vendeur, Magasinier. Rights per action
  (e.g., vendeur cannot sell below cost, cannot see purchase prices, cannot delete).
- **Journal d'audit**: who changed price / deleted / overrode credit, when.
- **Impression**: printers for ticket, A4, labels; number of copies per document type.
- **Modèles de documents** — the **invoice editor**: the owner designs the A4 facture (logo, name,
  title, shape, colours, columns, texts, stamp, signature) and the other A4 documents, plus the
  ticket header/footer. Full spec in [11-editeur-factures.md](11-editeur-factures.md).
- **Sauvegarde**: automatic daily backup + manual backup/restore; copy to USB/cloud folder.
- **Import**: articles, clients, fournisseurs from Excel (for the first data load).
