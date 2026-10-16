# 04 — Data Model (main entities)

Conceptual model only — not a database script. `*` = required, `→` = link to another entity.

## Catalogue

**Article**
- id, code_interne*, designation*, famille →, sous_famille →, marque_fabricant →
- etat* (`NEUF` | `ECHANGE_STANDARD` | `OCCASION`), unite, code_barres
- garantie_mois, poids_kg, photo, notes (emplacements: see **Locations** below)
- prix_achat_dernier, pmp, prix_detail, prix_garage, prix_revendeur, taux_tva →
- montant_consigne (0 if none), est_kit (bool)
- stock_qte, stock_min, stock_max, actif

**ArticleReference** — many per article
- article →, type* (`OE` | `AFTERMARKET` | `FOURNISSEUR` | `ANCIENNE`), marque* (Renault Trucks, MAN, Volvo, Febi…), numero*, numero_normalise* (indexed, for search)

**ArticleCompatibilite** — many per article
- article →, modele_vehicule →, annee_debut, annee_fin, note

**KitComposant**: kit (article) →, composant (article) →, quantite

**Famille / SousFamille**, **MarqueFabricant** (ZF, Knorr-Bremse, WABCO, Bosch, Sachs…)

**MarqueVehicule** (Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco)
→ **ModeleVehicule** (Premium, Magnum, Kerax, T, C, K / FH, FM, FMX / TGA, TGS, TGX / Actros… ; moteur, puissance)

## Tiers

**Client**: code*, type*, nom*, contacts, adresse, ville, identifiants_fiscaux (JSON / configurable fields),
niveau_prix*, remise_pct, plafond_credit, delai_paiement_jours, bloque, solde (computed),
exonere_tva (bool), exoneration_numero, exoneration_date_debut, exoneration_date_fin, exoneration_document (scan)

**VehiculeClient**: client →, modele_vehicule →, vin, immatriculation, numero_parc, annee

**ClientFavori**: client →, article →

**Fournisseur**: code*, nom*, contacts, adresse, pays, devise, delai_livraison_jours,
conditions_paiement, identifiants_fiscaux, solde (computed)

**ArticleFournisseur**: article →, fournisseur →, reference_fournisseur, dernier_prix, devise, prefere (bool)

## Documents (one generic structure)

**Document**: id, type* (`TICKET` | `DEVIS` | `PROFORMA` | `BC_CLIENT` | `BL` | `FACTURE` | `FACTURE_ACOMPTE` | `AVOIR` | `FACTURE_RECTIFICATIVE` | `RETOUR_CLIENT` | `CONSIGNE` | `RETOUR_CONSIGNE` | `BC_FOURNISSEUR` | `RECEPTION` | `FACTURE_FOURNISSEUR` | `RETOUR_FOURNISSEUR` | `TRANSFERT` | `SORTIE`),
numero* (unique per type+year, given at validation), date*, tiers →, vehicule_client → (optional), utilisateur →, depot →,
statut (`BROUILLON` | `VALIDE` | `PAYE` | `ANNULE` | `ABANDONNE`), document_origine →, documents_lies (e.g. BLs of a facture récapitulative),
chiffre (bool, for BL), date_validite (devis/proforma), date_echeance, nb_impressions, modele_version → (template version of the first print),
exonere_tva (bool) + exoneration_reference (copied from the client at validation), droit_timbre,
devise, taux_change (export, later),
total_ht, total_remise, total_tva, total_consigne, total_ttc, net_a_payer, montant_en_lettres, note
(all types and rules: [08-document-types.md](08-document-types.md))

**LigneDocument**: document →, article →, designation (copied), reference_affichee, quantite, prix_unitaire,
remise_pct, taux_tva, montant_consigne, cout_unitaire (for margin), total

**FraisApproche**: reception →, type (transport, douane, transitaire, banque), montant, mode_repartition

**Built in Stage 5**: purchases live in their own tables — **DocumentAchat** (type `COMMANDE` | `RECEPTION` | `FACTURE` |
`RETOUR` | `SORTIE`, numero BCF / BR / FF / BRF / BS, fournisseur →, reference_fournisseur, commande →, facture →, devise,
taux_change, total_marchandise, total_frais, frais_fournisseur, montant, sens_solde, montant_facture, motif, cloturee,
modele_version →), **LigneAchat** (article →, reference_fournisseur, quantite, prix_unitaire, remise, total DA, frais,
cout_unitaire, emplacement, ligne_commande →, mouvemente_stock), **FraisApproche** (+ paye_au_fournisseur),
**ReglementFournisseur** (numero RF, sens, mode, montant, cheque, banque, echeance, session_caisse →) and
**AffectationReglementFournisseur**.

## Locations (rayons) — details in [09-rayons-emplacements.md](09-rayons-emplacements.md)

**Depot**: code*, nom, adresse, actif

**Zone**: depot →, code*, nom, type (`RAYONNAGE` | `COMPTOIR` | `SOL` | `EXTERIEUR` | `RESERVE` | `RECEPTION` | `QUARANTAINE` | `CONSIGNES`), vendable (bool)

**Emplacement**: depot →, zone →, code* (unique across all depots since Stage 7, e.g. `A-03-2-05`), allee, travee, niveau, casier, ordre_parcours, poids_max, actif, notes

**StockEmplacement**: article →, emplacement →, quantite

**ArticleEmplacement**: article →, emplacement →, principal (bool)

## Stock & Money

**MouvementStock**: article →, date, quantite (+/−), type (vente, achat, retour, ajustement, inventaire, casse, transfert), document →, emplacement_source →, emplacement_destination →, cout_unitaire, utilisateur →

**Inventaire** + **LigneInventaire** (article, qte_theorique, qte_comptee, ecart) — built in Stage 6: numero INV, perimetre (tout / zone / allée / famille), statut, lines with emplacement, walking order, cout (PMP) and who counted. **ArticleEmplacement** gets `quantite` (detailed mode).

**Reglement**: date, tiers →, sens (encaissement / décaissement), mode (espèces, chèque, virement, carte), montant, numero_cheque, banque, date_echeance, statut_cheque

**AffectationReglement**: reglement →, document →, montant (allows partial and multi-document payments)

**Consigne**: client →, article →, document_vente →, montant, statut (`OUVERTE` | `RETOURNEE` | `PERDUE`), date_retour

**SessionCaisse**: utilisateur, ouverture (date, fond), cloture (date, compté, attendu, écart)

**Depense**: date, categorie, montant, mode, note

**BonTransfert** (Stage 7, `BT`): numero, date, depot_source →, depot_destination → (names kept), transporteur, note, utilisateur, impressions, modele_version; **LigneTransfert**: article →, code, designation, quantite, emplacement_source, emplacement_destination (codes kept), cout_unitaire (PMP)

**CertificatGarantie** (Stage 7, `GR`): numero, document →, ligne →, article →, client →, numero_serie, date_debut, mois, date_fin, conditions (copied), impressions, modele_version

**RelanceClient** (Stage 7): client →, niveau (1–3), date, montant_echu, documents (numbers), utilisateur, modele_version

**Document** gets `total_acomptes` (deposits deducted) and the FAC / BCC types; a facture d'acompte points to the final document through `facture`.

## System

**Utilisateur**, **Role**, **Permission**, **JournalAudit** (date, utilisateur, action, entité, avant, après),
**Parametre** (key/value: société, fiscalité — pays `DZ`, régime `SANS_TVA` —, numbering, printers), **Compteur** (numbering sequences)

## Print templates — details in [11-editeur-factures.md](11-editeur-factures.md)

**ModeleDocument** (built in Stage 4b): id, nom*, type (Facture, BonLivraison, Devis, Proforma, Avoir, Releve), par_defaut (bool),
actif, version_courante, depart (Classique / Moderne / Compact) — A4 only; the 80 mm ticket keeps its simple settings

**ModeleVersion**: modele →, numero, contenu (JSON: page settings + elements: type, position/size in mm, style, text with variables, visibility rules), nom_utilisateur, cree_le

**Document.modele_version →**: version used at the first print (reprints use it)

Images (logo, cachet, signature, fond de page) are files in the `Images` data folder, referenced by name in the
template — no separate table (export embeds them in the `.tpmodele` file).

**ClientModele** (optional): client →, type_document, modele → (default template for one client)

## Key rules

- `solde client` = Σ factures/BL non facturés validés − Σ avoirs − Σ règlements.
- `PMP` recalculated at each reception: (stock×PMP + qté_reçue×coût_revient) / (stock + qté_reçue).
- Stock never changes without a **MouvementStock** row (full traceability).
- Validated documents are never deleted — only cancelled (`ANNULE`) with audit trail.
