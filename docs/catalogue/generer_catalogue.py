#!/usr/bin/env python3
"""Génère docs/catalogue/catalog.pdf : le catalogue bilingue (français / anglais) des fonctions de TruckParts Manager.

Usage : python3 docs/catalogue/generer_catalogue.py   (nécessite reportlab)
Le contenu suit l'application à la version indiquée ci-dessous ; mettez-le à jour à chaque étape.
"""
import os
from datetime import date

from reportlab.lib import colors
from reportlab.lib.enums import TA_CENTER, TA_LEFT
from reportlab.lib.pagesizes import A4
from reportlab.lib.styles import ParagraphStyle
from reportlab.lib.units import mm
from reportlab.pdfbase import pdfmetrics
from reportlab.pdfbase.ttfonts import TTFont
from reportlab.platypus import (BaseDocTemplate, Frame, KeepTogether, NextPageTemplate, PageBreak, PageTemplate,
                                Paragraph, Spacer, Table, TableStyle)
from reportlab.platypus.tableofcontents import TableOfContents

VERSION = "0.4.0"
ETAPES = "Étapes 0 à 4 / Stages 0 to 4"
SORTIE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "catalog.pdf")

# ---------------------------------------------------------------- polices et couleurs
POLICES = "/usr/share/fonts/truetype/liberation"
pdfmetrics.registerFont(TTFont("Corps", f"{POLICES}/LiberationSans-Regular.ttf"))
pdfmetrics.registerFont(TTFont("Corps-Gras", f"{POLICES}/LiberationSans-Bold.ttf"))
pdfmetrics.registerFont(TTFont("Corps-Italique", f"{POLICES}/LiberationSans-Italic.ttf"))
pdfmetrics.registerFont(TTFont("Corps-GrasItalique", f"{POLICES}/LiberationSans-BoldItalic.ttf"))
pdfmetrics.registerFontFamily("Corps", normal="Corps", bold="Corps-Gras", italic="Corps-Italique", boldItalic="Corps-GrasItalique")
pdfmetrics.registerFont(TTFont("Titre", f"{POLICES}/../dejavu/DejaVuSerif-Bold.ttf"))
pdfmetrics.registerFont(TTFont("Symbole", f"{POLICES}/../dejavu/DejaVuSans-Bold.ttf"))

BLEU = colors.HexColor("#185FA5")
BLEU_FONCE = colors.HexColor("#0C447C")
BLEU_DOUX = colors.HexColor("#E6F1FB")
GRIS = colors.HexColor("#5A6270")
GRIS_CLAIR = colors.HexColor("#EEF0F3")
BORDURE = colors.HexColor("#D5D9E0")
VERT_DOUX = colors.HexColor("#EAF3DE")
ORANGE_DOUX = colors.HexColor("#FAEEDA")

S = {
    "corps": ParagraphStyle("corps", fontName="Corps", fontSize=9.5, leading=13.2, textColor=colors.black),
    "petit": ParagraphStyle("petit", fontName="Corps", fontSize=8.5, leading=11.5, textColor=colors.black),
    "gris": ParagraphStyle("gris", fontName="Corps-Italique", fontSize=8.5, leading=11.5, textColor=GRIS),
    "chapitre": ParagraphStyle("chapitre", fontName="Titre", fontSize=22, leading=27, textColor=BLEU_FONCE, spaceAfter=4),
    "chapitre_en": ParagraphStyle("chapitre_en", fontName="Corps-Italique", fontSize=13, leading=17, textColor=GRIS, spaceAfter=14),
    "section": ParagraphStyle("section", fontName="Corps-Gras", fontSize=13.5, leading=17, textColor=BLEU, spaceBefore=12, spaceAfter=6),
    "fonction": ParagraphStyle("fonction", fontName="Corps-Gras", fontSize=10.5, leading=13.5, textColor=colors.white),
    "ou": ParagraphStyle("ou", fontName="Corps-Italique", fontSize=8.5, leading=11, textColor=BLEU_FONCE),
    "entete_col": ParagraphStyle("entete_col", fontName="Corps-Gras", fontSize=8, leading=10, textColor=GRIS),
    "cellule": ParagraphStyle("cellule", fontName="Corps", fontSize=8.5, leading=11),
    "cellule_gras": ParagraphStyle("cellule_gras", fontName="Corps-Gras", fontSize=8.5, leading=11),
    "toc1": ParagraphStyle("toc1", fontName="Corps-Gras", fontSize=11, leading=16, leftIndent=0, textColor=BLEU_FONCE),
    "toc2": ParagraphStyle("toc2", fontName="Corps", fontSize=9.5, leading=13, leftIndent=16),
}

LARGEUR = A4[0] - 2 * 20 * mm


# ---------------------------------------------------------------- mise en page
class Livre(BaseDocTemplate):
    def __init__(self, fichier):
        super().__init__(fichier, pagesize=A4, leftMargin=20 * mm, rightMargin=20 * mm, topMargin=22 * mm, bottomMargin=20 * mm,
                         title="TruckParts Manager — Catalogue des fonctions / Feature catalogue",
                         author="TruckParts Manager", subject=f"Version {VERSION}")
        cadre = Frame(self.leftMargin, self.bottomMargin, self.width, self.height, id="normal")
        self.addPageTemplates([
            PageTemplate(id="couverture", frames=[cadre], onPage=self.couverture),
            PageTemplate(id="page", frames=[cadre], onPageEnd=self.page),
        ])
        self.chapitre = ""

    def handle_documentBegin(self):
        self.chapitre = ""
        super().handle_documentBegin()

    def afterFlowable(self, f):
        if isinstance(f, Paragraph) and getattr(f, "niveau_toc", None) is not None:
            texte = f.getPlainText()
            if f.niveau_toc == 0:
                self.chapitre = texte
            self.notify("TOCEntry", (f.niveau_toc, texte, self.page))

    def couverture(self, c, doc):
        largeur, hauteur = A4
        c.saveState()
        c.setFillColor(BLEU_FONCE)
        c.rect(0, 0, largeur, hauteur, stroke=0, fill=1)
        c.setFillColor(BLEU)
        c.rect(0, hauteur * 0.38, largeur, hauteur * 0.30, stroke=0, fill=1)
        c.setFillColor(colors.white)
        c.setFont("Titre", 34)
        c.drawString(25 * mm, hauteur * 0.58, "TruckParts Manager")
        c.setFont("Corps", 17)
        c.drawString(25 * mm, hauteur * 0.53, "Catalogue des fonctions")
        c.setFont("Corps-Italique", 15)
        c.drawString(25 * mm, hauteur * 0.495, "Feature catalogue")
        c.setFont("Corps", 11)
        c.drawString(25 * mm, hauteur * 0.43, "Gestion de magasin de pièces poids lourds — Algérie · sans TVA · DA")
        c.drawString(25 * mm, hauteur * 0.41, "Truck-parts store management — Algeria · no VAT · Algerian dinar")
        c.setFont("Corps-Gras", 11)
        c.drawString(25 * mm, 40 * mm, f"Version {VERSION} · {ETAPES}")
        c.setFont("Corps", 10)
        c.drawString(25 * mm, 33 * mm, f"Édition du {date.today().strftime('%d/%m/%Y')} · Français et English, côte à côte")
        c.setStrokeColor(colors.white)
        c.setLineWidth(2)
        c.line(25 * mm, hauteur * 0.47, 90 * mm, hauteur * 0.47)
        c.restoreState()

    def page(self, c, doc):
        largeur, hauteur = A4
        c.saveState()
        c.setStrokeColor(BORDURE)
        c.setLineWidth(0.6)
        c.line(20 * mm, hauteur - 14 * mm, largeur - 20 * mm, hauteur - 14 * mm)
        c.setFont("Corps", 8)
        c.setFillColor(GRIS)
        c.drawString(20 * mm, hauteur - 12 * mm, "TruckParts Manager — Catalogue des fonctions / Feature catalogue")
        c.drawRightString(largeur - 20 * mm, hauteur - 12 * mm, self.chapitre[:70])
        c.line(20 * mm, 13 * mm, largeur - 20 * mm, 13 * mm)
        c.drawString(20 * mm, 9 * mm, f"Version {VERSION}")
        c.setFont("Corps-Gras", 9)
        c.drawRightString(largeur - 20 * mm, 9 * mm, str(doc.page))
        c.restoreState()


histoire = []


def p(texte, style="corps"):
    # La coche ✓ n'existe pas dans Liberation Sans : on la prend dans DejaVu.
    return Paragraph(texte.replace("✓", "<font name='Symbole' color='#3B6D11'>✓</font>"), S[style])


def chapitre(numero, fr, en):
    histoire.append(PageBreak())
    titre = Paragraph(f"{numero}. {fr}", S["chapitre"])
    titre.niveau_toc = 0
    histoire.append(titre)
    histoire.append(p(en, "chapitre_en"))


def section(fr, en):
    titre = Paragraph(f"{fr} <font name='Corps-Italique' color='#5A6270' size='11'>/ {en}</font>", S["section"])
    titre.niveau_toc = 1
    histoire.append(titre)


def deux_colonnes(fr, en, fond=None):
    """Un paragraphe en français à gauche, sa traduction anglaise à droite."""
    t = Table([[p("FRANÇAIS", "entete_col"), p("ENGLISH", "entete_col")], [p(fr), p(en)]],
              colWidths=[LARGEUR / 2] * 2)
    style = [("VALIGN", (0, 0), (-1, -1), "TOP"), ("LEFTPADDING", (0, 0), (-1, -1), 6), ("RIGHTPADDING", (0, 0), (-1, -1), 6),
             ("TOPPADDING", (0, 0), (-1, 0), 2), ("BOTTOMPADDING", (0, 0), (-1, 0), 0),
             ("LINEAFTER", (0, 0), (0, -1), 0.5, BORDURE)]
    if fond:
        style.append(("BACKGROUND", (0, 0), (-1, -1), fond))
    t.setStyle(TableStyle(style))
    histoire.append(t)
    histoire.append(Spacer(1, 6))


def fonction(nom_fr, nom_en, ou, fr, en):
    """Une fiche de fonction : bandeau titre, chemin dans le menu, explication FR | EN."""
    lignes = [
        [p(f"{nom_fr} &nbsp;·&nbsp; <font name='Corps-Italique'>{nom_en}</font>", "fonction"), ""],
        [p(f"Où / Where : {ou}", "ou"), ""],
        [p(fr), p(en)],
    ]
    t = Table(lignes, colWidths=[LARGEUR / 2] * 2)
    t.setStyle(TableStyle([
        ("SPAN", (0, 0), (1, 0)), ("SPAN", (0, 1), (1, 1)),
        ("BACKGROUND", (0, 0), (-1, 0), BLEU), ("BACKGROUND", (0, 1), (-1, 1), BLEU_DOUX),
        ("BOX", (0, 0), (-1, -1), 0.6, BORDURE), ("LINEAFTER", (0, 2), (0, 2), 0.5, BORDURE),
        ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 7), ("RIGHTPADDING", (0, 0), (-1, -1), 7),
        ("TOPPADDING", (0, 0), (-1, -1), 4), ("BOTTOMPADDING", (0, 0), (-1, -1), 5),
    ]))
    histoire.append(KeepTogether([t, Spacer(1, 8)]))


def tableau(entetes, lignes, largeurs, gras_premiere=True):
    donnees = [[p(e, "cellule_gras") for e in entetes]]
    for ligne in lignes:
        donnees.append([p(str(v), "cellule_gras" if (i == 0 and gras_premiere) else "cellule") for i, v in enumerate(ligne)])
    t = Table(donnees, colWidths=[LARGEUR * l for l in largeurs], repeatRows=1)
    t.setStyle(TableStyle([
        ("BACKGROUND", (0, 0), (-1, 0), GRIS_CLAIR), ("LINEBELOW", (0, 0), (-1, 0), 0.8, BLEU),
        ("ROWBACKGROUNDS", (0, 1), (-1, -1), [colors.white, colors.HexColor("#F7F8FA")]),
        ("GRID", (0, 0), (-1, -1), 0.4, BORDURE), ("VALIGN", (0, 0), (-1, -1), "TOP"),
        ("LEFTPADDING", (0, 0), (-1, -1), 5), ("RIGHTPADDING", (0, 0), (-1, -1), 5),
    ]))
    histoire.append(t)
    histoire.append(Spacer(1, 10))


def encadre(fr, en, fond=VERT_DOUX):
    deux_colonnes(fr, en, fond)


# ================================================================= CONTENU
histoire.append(NextPageTemplate("page"))
histoire.append(PageBreak())

# ---------------------------------------------------------------- sommaire
histoire.append(p("Sommaire <font name='Corps-Italique' color='#5A6270' size='13'>/ Contents</font>", "chapitre"))
toc = TableOfContents()
toc.levelStyles = [S["toc1"], S["toc2"]]
toc.dotsMinLevel = 0
histoire.append(toc)

# ---------------------------------------------------------------- 1. Présentation
chapitre(1, "Présentation de l'application", "About the application")
deux_colonnes(
    "<b>TruckParts Manager</b> est le logiciel de gestion d'un magasin de pièces de rechange pour camions européens "
    "(Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco) et pour les pièces des grands fabricants "
    "(ZF, Knorr-Bremse, WABCO, Bosch, Sachs, Mann-Filter, Febi…). Il fonctionne sur un PC Windows, sans internet : "
    "toutes les données restent dans le magasin.",
    "<b>TruckParts Manager</b> is the management software of a spare-parts store for European trucks "
    "(Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco) and for parts from the big makers "
    "(ZF, Knorr-Bremse, WABCO, Bosch, Sachs, Mann-Filter, Febi…). It runs on a Windows PC, without internet: "
    "all data stays in the store.")
deux_colonnes(
    "Le magasin est en <b>Algérie</b> et <b>ne facture pas la TVA</b> : les prix sont des prix finaux en dinars (DA), "
    "les factures montrent le Total et le Net à payer, et portent les identifiants légaux (RC, NIF, NIS, AI). "
    "L'interface est en français ; ce livre explique chaque fonction en français et en anglais.",
    "The store is in <b>Algeria</b> and <b>does not charge VAT</b>: prices are final prices in dinars (DA), "
    "invoices show the Total and the Net to pay, and carry the legal identifiers (RC, NIF, NIS, AI). "
    "The interface is in French; this book explains every function in French and in English.")
section("Comment lire ce livre", "How to read this book")
deux_colonnes(
    "Chaque chapitre correspond à une partie du menu de gauche. Chaque fonction a une fiche : son nom en français et en "
    "anglais, l'endroit où la trouver (<i>Où</i>), puis l'explication en français à gauche et en anglais à droite. "
    "Les annexes résument les documents, les droits des rôles, les raccourcis et un glossaire.",
    "Each chapter matches a part of the left menu. Each function has a card: its name in French and in English, "
    "where to find it (<i>Where</i>), then the explanation in French on the left and in English on the right. "
    "The appendices sum up the documents, the role rights, the shortcuts and a glossary.")
section("Ce que contient la version " + VERSION, "What version " + VERSION + " contains")
tableau(["Étape / Stage", "Contenu", "Content", "État / Status"], [
    ["0", "Choix techniques, installation", "Technical choices, setup", "Terminée / Done"],
    ["1", "Connexion, utilisateurs, droits, paramètres, journal, sauvegardes", "Login, users, rights, settings, audit log, backups", "Terminée / Done"],
    ["2", "Articles, stock, emplacements, recherche, étiquettes, import Excel", "Articles, stock, locations, search, labels, Excel import", "Terminée / Done"],
    ["3", "Clients, fournisseurs, tarifs, soldes initiaux, import Excel", "Customers, suppliers, price levels, opening balances, Excel import", "Terminée / Done"],
    ["4", "Vente en comptoir, documents de vente, règlements, caisse, impression", "Counter sale, sales documents, payments, cash register, printing", "Terminée / Done"],
    ["4b → 7", "Éditeur de factures complet, achats, rapports, inventaire, mise en service", "Full invoice editor, purchases, reports, inventory, go-live", "À venir / Coming"],
], [0.12, 0.36, 0.34, 0.18])

# ---------------------------------------------------------------- 2. Premiers pas
chapitre(2, "Premiers pas", "Getting started")
fonction("Premier démarrage", "First start", "Au tout premier lancement / On the very first launch",
         "L'application demande le nom du magasin et crée le compte <b>administrateur</b> (nom d'utilisateur d'au moins 3 "
         "caractères, mot de passe d'au moins 6 caractères). Elle crée aussi la base de données, les 4 rôles, le dépôt "
         "principal « MAG » avec ses zones, les familles de pièces, les marques et modèles de camions courants et le "
         "« Client comptoir ».",
         "The app asks for the store name and creates the <b>administrator</b> account (user name of at least 3 characters, "
         "password of at least 6 characters). It also creates the database, the 4 roles, the main depot “MAG” with its zones, "
         "the part families, the common truck brands and models, and the “Client comptoir” (walk-in customer).")
fonction("Connexion", "Login", "Fenêtre de connexion / Login window",
         "Chaque employé se connecte avec son propre compte. Après <b>5 mots de passe faux</b>, le compte est bloqué "
         "<b>2 minutes</b>. Un nouveau compte, ou un compte dont le mot de passe a été réinitialisé, doit choisir son mot "
         "de passe à la première connexion. Chaque connexion et chaque échec sont écrits au journal d'audit.",
         "Each employee logs in with their own account. After <b>5 wrong passwords</b>, the account is locked for "
         "<b>2 minutes</b>. A new account, or one whose password was reset, must choose a password at first login. "
         "Every login and every failure is written to the audit log.")
fonction("Fenêtre principale", "Main window", "Après la connexion / After login",
         "À gauche, le <b>menu</b> de tous les modules, groupés (Ventes, Achats, Articles &amp; Stock, Tiers, Trésorerie, "
         "Rapports, Paramètres). Chaque module s'ouvre dans un <b>onglet</b> ; plusieurs onglets peuvent rester ouverts "
         "(par exemple une vente et une fiche article). En haut : la <b>recherche globale</b> de pièces (Ctrl+K), le nom "
         "de l'utilisateur, le thème clair / sombre, la déconnexion. En bas : la barre d'état (poste, dernière sauvegarde, "
         "version). Un module pas encore construit affiche ce qu'il fera et à quelle étape.",
         "On the left, the <b>menu</b> of all modules, grouped (Sales, Purchases, Articles &amp; Stock, Customers &amp; "
         "Suppliers, Cash, Reports, Settings). Each module opens in a <b>tab</b>; several tabs can stay open (for example a "
         "sale and an article card). At the top: the global parts <b>search</b> (Ctrl+K), the user name, light / dark theme, "
         "logout. At the bottom: the status bar (workstation, last backup, version). A module not built yet shows what it "
         "will do and in which stage.")
fonction("Tableau de bord", "Dashboard", "Menu › Tableau de bord (toujours ouvert / always open)",
         "Message d'accueil, nom du magasin, avertissement si des informations obligatoires des factures manquent "
         "(RC, NIF…), date de la dernière sauvegarde et avancement des étapes du projet.",
         "Welcome message, store name, warning if mandatory invoice information is missing (RC, NIF…), date of the "
         "last backup and progress of the project stages.")
fonction("Thème clair / sombre", "Light / dark theme", "Barre du haut / Top bar",
         "Un clic change les couleurs de toute l'application. Le choix est gardé pour ce poste.",
         "One click changes the colours of the whole application. The choice is kept for this workstation.")

# ---------------------------------------------------------------- 3. Articles & Stock
chapitre(3, "Articles et stock", "Articles and stock")
fonction("Recherche d'articles", "Article search", "Menu › Articles &amp; Stock › Articles (F3) — ou Ctrl+K",
         "Une seule case cherche dans le <b>code</b>, la <b>désignation</b>, <b>toutes les références</b> (OE constructeur, "
         "équivalences, fournisseurs, anciennes) et le <b>code-barres</b>. Les numéros sont comparés sans espaces, points, "
         "tirets ni barres : « 51.05501-7174 » = « 51 05501 7174 » = « 51055017174 », et une partie du numéro suffit. "
         "Les mots de la désignation peuvent être dans n'importe quel ordre, sans accents. Les correspondances exactes "
         "viennent en premier. Filtres : famille (avec ses sous-familles), marque et modèle de camion, en stock seulement, "
         "articles désactivés. Le résultat montre le stock (rouge à 0, orange sous le minimum), l'<b>emplacement</b> et le "
         "prix. Entrée (ou un scan) ouvre le premier résultat ; flèche bas → la liste.",
         "One box searches the <b>code</b>, the <b>description</b>, <b>all references</b> (OE maker numbers, equivalents, "
         "suppliers, old ones) and the <b>barcode</b>. Numbers are compared without spaces, dots, dashes or slashes: "
         "“51.05501-7174” = “51 05501 7174” = “51055017174”, and part of the number is enough. Words of the description "
         "can be in any order, accents ignored. Exact matches come first. Filters: family (with its sub-families), truck "
         "brand and model, in stock only, deactivated articles. The result shows the stock (red at 0, orange under the "
         "minimum), the <b>location</b> and the price. Enter (or a scan) opens the first result; down arrow → the list.")
fonction("Fiche article — Général", "Article card — General", "Articles › Nouvel article, ou double-clic / or double-click",
         "Code interne (vide = attribué automatiquement, ART-000001…), désignation, famille / sous-famille, marque de la "
         "pièce, état (<b>Neuf</b>, <b>Échange standard</b>, <b>Occasion</b>), unité (U, JEU, L, KG…), code-barres, "
         "garantie en mois, poids, photo, notes, article actif ou non. Un article n'est jamais supprimé : on le désactive. "
         "Ctrl+S enregistre.",
         "Internal code (empty = given automatically, ART-000001…), description, family / sub-family, part brand, condition "
         "(<b>New</b>, <b>Exchange</b> (reman), <b>Used</b>), unit (U, SET, L, KG…), barcode, warranty in months, weight, "
         "photo, notes, active or not. An article is never deleted: it is deactivated. Ctrl+S saves.")
fonction("Fiche article — Références", "Article card — References", "Fiche article › Références",
         "Tous les numéros de la pièce : type (OE constructeur, aftermarket, fournisseur, ancienne référence), marque "
         "(Renault Trucks, Febi…) et numéro. Ajout et retrait libres ; un même numéro ne peut pas être saisi deux fois.",
         "All the numbers of the part: type (OE maker, aftermarket, supplier, old reference), brand (Renault Trucks, "
         "Febi…) and number. Add and remove freely; the same number cannot be entered twice.")
fonction("Fiche article — Compatibilité", "Article card — Fitment", "Fiche article › Compatibilité",
         "Les camions sur lesquels la pièce se monte : modèle (ex. Renault Trucks Premium), années de début et de fin, note "
         "(moteur, version). Sert au filtre « camion » de la recherche et à la vente au comptoir.",
         "The trucks the part fits: model (e.g. Renault Trucks Premium), start and end years, note (engine, version). "
         "Used by the “truck” search filter and at the counter.")
fonction("Fiche article — Prix", "Article card — Prices", "Fiche article › Prix",
         "Dernier prix d'achat et <b>PMP</b> (prix moyen pondéré, calculé à chaque entrée de stock) — visibles seulement avec "
         "le droit « voir les prix d'achat » —, <b>prix détail, garage et revendeur</b>, marges calculées, et <b>consigne</b> "
         "pour une pièce en échange standard (montant payé en plus si le client ne rend pas l'ancienne pièce).",
         "Last purchase price and <b>WAC</b> (weighted average cost, computed at each stock entry) — visible only with the "
         "“see purchase prices” right —, <b>retail, garage and reseller prices</b>, computed margins, and the <b>core "
         "deposit</b> for an exchange part (extra amount paid if the customer does not return the old part).")
fonction("Fiche article — Stock", "Article card — Stock", "Fiche article › Stock",
         "Stock actuel, stock minimum et maximum, stock initial (à la création), <b>emplacement principal</b> (là où on prend "
         "la pièce, ex. A-03-2-05) et autres emplacements. <b>Ajuster le stock</b> (comptage, inventaire, casse) : nouvelle "
         "quantité et motif obligatoire ; droit « ajuster le stock » ; écrit dans les mouvements et le journal d'audit.",
         "Current stock, minimum and maximum stock, opening stock (at creation), <b>main location</b> (where the part is "
         "picked, e.g. A-03-2-05) and other locations. <b>Adjust stock</b> (count, inventory, breakage): new quantity and "
         "a reason are required; “adjust stock” right; written to stock movements and the audit log.")
fonction("Fiche article — Kit, Historique, Fournisseurs", "Article card — Kit, History, Suppliers", "Fiche article › onglets / tabs",
         "<b>Kit</b> : un article peut être un ensemble (ex. kit embrayage = disque + mécanisme + butée) avec ses composants "
         "et quantités ; un kit ne peut pas se contenir lui-même. <b>Historique</b> : tous les mouvements de stock de "
         "l'article. <b>Fournisseurs</b> : qui vend cet article, sa référence chez eux, le dernier prix, le délai, le "
         "fournisseur préféré.",
         "<b>Kit</b>: an article can be a set (e.g. clutch kit = disc + cover + bearing) with its components and quantities; "
         "a kit cannot contain itself. <b>History</b>: all stock movements of the article. <b>Suppliers</b>: who sells this "
         "article, their reference, last price, lead time, preferred supplier.")
fonction("Familles, marques, véhicules", "Families, brands, vehicles", "Menu › Articles &amp; Stock › Familles, marques, véhicules",
         "Trois listes : <b>familles de pièces</b> et sous-familles (Freinage › Plaquettes…), <b>marques de pièces</b> (ZF, "
         "Knorr-Bremse…), <b>marques et modèles de camions</b> (avec moteur et puissance). Un élément utilisé par des articles "
         "ne peut pas être supprimé. Modification avec le droit « articles et référentiels ».",
         "Three lists: <b>part families</b> and sub-families (Brakes › Pads…), <b>part brands</b> (ZF, Knorr-Bremse…), "
         "<b>truck brands and models</b> (with engine and power). An item used by articles cannot be deleted. Editing needs "
         "the “articles and reference lists” right.")
fonction("Mouvements de stock", "Stock movements", "Menu › Articles &amp; Stock › Mouvements de stock",
         "Chaque entrée et sortie de stock : date, article, type (stock initial, vente, retour client, ajustement, inventaire, "
         "casse…), quantité (+ vert / − rouge), stock après, document, motif, utilisateur. Filtres par période, type et texte. "
         "Double-clic : ouvre la fiche article. Le stock ne change <b>jamais</b> sans mouvement.",
         "Every stock entry and exit: date, article, type (opening stock, sale, customer return, adjustment, inventory, "
         "breakage…), quantity (+ green / − red), stock after, document, reason, user. Filters by period, type and text. "
         "Double-click: opens the article card. Stock <b>never</b> changes without a movement.")
fonction("Emplacements", "Storage locations", "Menu › Articles &amp; Stock › Emplacements / Plan",
         "Le code <b>A-03-2-05</b> = allée A, travée 03 (impaire à gauche, paire à droite), niveau 2 compté depuis le sol, "
         "casier 05. Zones du dépôt : Rayonnage, Comptoir (CPT), Sol (SOL), Extérieur (EXT), Huiles (HUI), Réserve (RES), et "
         "les zones <b>non vendables</b> Réception (REC), Quarantaine (QUA) et Consignes (CON). <b>Création en série</b> "
         "(« allée C, travées 01 à 12, niveaux 1 à 5, casiers 01 à 10 » → 600 codes, aperçu avant création), emplacement "
         "seul (SOL-04), ordre de parcours, poids maximum, activation. Contrôle « articles sans emplacement ». Impression "
         "des étiquettes de rayon de la liste.",
         "The code <b>A-03-2-05</b> = aisle A, bay 03 (odd on the left, even on the right), level 2 counted from the floor, "
         "bin 05. Depot zones: Shelving, Counter (CPT), Floor (SOL), Outside (EXT), Oils (HUI), Reserve (RES), and the "
         "<b>non-sellable</b> zones Receiving (REC), Quarantine (QUA) and Cores (CON). <b>Bulk creation</b> (“aisle C, bays "
         "01 to 12, levels 1 to 5, bins 01 to 10” → 600 codes, preview before creating), single location (SOL-04), walking "
         "order, maximum weight, activation. Check “articles without location”. Printing of shelf labels of the list.")
fonction("Étiquettes", "Labels", "Menu › Articles &amp; Stock › Étiquettes",
         "<b>Étiquettes articles</b> : code, désignation courte, référence OE, emplacement, prix (au choix) et code-barres "
         "(EAN-13 de l'article s'il en a un, sinon Code 128 du code magasin), sur rouleau thermique 50 × 25 mm ou planche A4 "
         "3 × 8. Nombre d'étiquettes libre ou égal au stock. <b>Étiquettes de rayon</b> : code en très grand + code-barres, "
         "rouleau 100 × 30 mm ou planche A4 2 × 9, pour une plage de codes. Aperçu puis impression.",
         "<b>Article labels</b>: code, short description, OE reference, location, price (optional) and barcode (the article's "
         "EAN-13 if it has one, else Code 128 of the store code), on 50 × 25 mm thermal roll or A4 sheet 3 × 8. Number of "
         "labels free or equal to stock. <b>Shelf labels</b>: very large code + barcode, 100 × 30 mm roll or A4 sheet 2 × 9, "
         "for a range of codes. Preview then print.")
fonction("Import Excel des articles", "Excel import of articles", "Menu › Articles &amp; Stock › Import Excel des articles",
         "Pour reprendre la liste existante : télécharger le <b>modèle Excel</b>, ou utiliser son propre fichier .xlsx avec une "
         "ligne d'en-têtes (les noms usuels sont reconnus : « Réf. OE », « Prix vente », « Qté », « Rayon »…). "
         "<b>Aperçu</b> ligne par ligne avec les erreurs, puis import. Familles, marques et emplacements inconnus sont créés ; "
         "le stock entre comme « stock initial » ; les articles déjà connus peuvent être mis à jour. Droit « importer des "
         "articles ».",
         "To bring in the existing list: download the <b>Excel template</b>, or use your own .xlsx file with a header row "
         "(usual names are recognised: “Réf. OE”, “Prix vente”, “Qté”, “Rayon”…). Line-by-line <b>preview</b> with errors, "
         "then import. Unknown families, brands and locations are created; stock comes in as “opening stock”; known "
         "articles can be updated. “Import articles” right.")

# ---------------------------------------------------------------- 4. Clients et fournisseurs
chapitre(4, "Clients et fournisseurs", "Customers and suppliers")
fonction("Liste des clients", "Customer list", "Menu › Tiers › Clients (F4)",
         "Recherche par nom (mots dans n'importe quel ordre), <b>téléphone</b> (avec ou sans espaces), <b>immatriculation</b> "
         "d'un camion du client, code ou NIF. Filtres : type, bloqués, avec un solde, désactivés. La liste montre le solde "
         "et le total des soldes affichés. Le client « <b>Client comptoir</b> » sert aux ventes au comptant sans nom ; il ne "
         "peut être ni bloqué ni désactivé.",
         "Search by name (words in any order), <b>phone</b> (with or without spaces), <b>registration number</b> of one of "
         "the customer's trucks, code or tax number (NIF). Filters: type, blocked, with a balance, deactivated. The list "
         "shows the balance and the total of displayed balances. The “<b>Client comptoir</b>” customer is used for cash "
         "sales without a name; it can be neither blocked nor deactivated.")
fonction("Fiche client", "Customer card", "Clients › Nouveau client, ou double-clic / or double-click",
         "<b>Identité</b> : code (vide = CLI-00001…), type (Particulier / chauffeur, Garage / atelier, Transporteur / flotte, "
         "Revendeur), nom ou raison sociale, forme juridique, activité, contact, téléphones, e-mail, adresse, wilaya, "
         "<b>RC, NIF, NIS, AI</b> (imprimés sur ses factures). <b>Conditions</b> : niveau de prix (détail, garage, revendeur), "
         "remise %, <b>plafond de crédit</b>, délai de paiement, client bloqué (comptant seulement), <b>solde initial</b>. "
         "<b>Parc véhicules</b> : ses camions (modèle, immatriculation, n° de châssis VIN, n° de parc, année, moteur). "
         "<b>Favoris</b> : pièces qu'il achète souvent, à son prix. <b>Situation</b> : son solde.",
         "<b>Identity</b>: code (empty = CLI-00001…), type (Private / driver, Garage / workshop, Transport company / fleet, "
         "Reseller), name or company name, legal form, activity, contact, phones, e-mail, address, province (wilaya), "
         "<b>RC, NIF, NIS, AI</b> (printed on their invoices). <b>Terms</b>: price level (retail, garage, reseller), discount %, "
         "<b>credit limit</b>, payment delay, blocked (cash only), <b>opening balance</b>. <b>Fleet</b>: their trucks (model, "
         "registration, VIN, fleet number, year, engine). <b>Favourites</b>: parts they often buy, at their price. "
         "<b>Situation</b>: their balance.")
fonction("Tarifs par type de client", "Price levels per customer type", "Clients › onglet « Tarifs par type de client »",
         "Pour chaque type de client : le niveau de prix et la remise donnés automatiquement à un nouveau client de ce type. "
         "Prix d'un article pour un client = prix de son niveau (ou prix détail si ce niveau est vide) moins sa remise. "
         "Droit « conditions des clients ».",
         "For each customer type: the price level and discount given automatically to a new customer of that type. "
         "Price of an article for a customer = price of their level (or retail price if that level is empty) minus their "
         "discount. “Customer terms” right.")
fonction("Fournisseurs et fiche fournisseur", "Suppliers and supplier card", "Menu › Tiers › Fournisseurs (F5)",
         "Recherche par nom, téléphone, code ou NIF ; filtre « à l'étranger ». Fiche : code (FRS-00001…), nom, contact, "
         "téléphones, adresse, pays, <b>import</b> ou local, devise, délai de livraison, conditions de paiement, RC, NIF, NIS, "
         "AI, RIB, <b>solde initial</b> (ce que le magasin lui doit). Onglet <b>Articles fournis</b> : article, référence chez "
         "le fournisseur, dernier prix, délai, fournisseur préféré (un seul par article). La recherche d'articles retrouve "
         "aussi une pièce par la référence du fournisseur.",
         "Search by name, phone, code or tax number; “abroad” filter. Card: code (FRS-00001…), name, contact, phones, "
         "address, country, <b>import</b> or local, currency, delivery time, payment terms, RC, NIF, NIS, AI, bank account "
         "(RIB), <b>opening balance</b> (what the store owes them). <b>Supplied articles</b> tab: article, supplier's reference, "
         "last price, lead time, preferred supplier (one per article). The article search also finds a part by the "
         "supplier's reference.")
fonction("Import Excel clients / fournisseurs", "Excel import of customers / suppliers", "Menu › Tiers › Import Excel clients / fournisseurs",
         "Choisir Clients ou Fournisseurs, télécharger le modèle ou prendre son fichier .xlsx (« Raison sociale », « Tél », "
         "« Wilaya », « Solde »… sont reconnus). L'aperçu montre les erreurs et le <b>total des soldes initiaux</b> à comparer "
         "avec les anciens comptes. Sans code, un tiers déjà connu est retrouvé par son nom : pas de doublon.",
         "Choose Customers or Suppliers, download the template or use your .xlsx file (“Raison sociale”, “Tél”, “Wilaya”, "
         "“Solde”… are recognised). The preview shows errors and the <b>total of opening balances</b> to compare with the old "
         "books. Without a code, a known party is found by name: no duplicates.")

# ---------------------------------------------------------------- 5. Ventes
chapitre(5, "Ventes", "Sales")
fonction("Vente en comptoir", "Counter sale", "Menu › Ventes › Vente en comptoir (F2)",
         "L'écran principal du magasin, fait pour le clavier. <b>1. Client</b> : « Client comptoir » par défaut ; F4 cherche "
         "un autre client (nom, téléphone, immatriculation) ; son solde et son plafond s'affichent ; on peut choisir un de ses "
         "camions et ne voir que les pièces compatibles. <b>2. Recherche</b> : taper ou scanner un code, une référence ou un "
         "code-barres puis Entrée ajoute la ligne ; « 3*F1 » ajoute 3 pièces ; plusieurs résultats → liste (↑ ↓, Entrée). "
         "<b>3. Lignes</b> : quantité, prix et remise modifiables ; prix du niveau du client ; ligne rouge si le prix est sous "
         "le coût ; stock restant ; case « ancienne rendue » pour la consigne ; Suppr retire la ligne. <b>4. Totaux</b> : "
         "total, remise, consignes, <b>Net à payer</b>. <b>5. Document</b> : ticket, bon de livraison (chiffré ou non), "
         "facture, devis ou proforma.",
         "The store's main screen, made for the keyboard. <b>1. Customer</b>: “Client comptoir” by default; F4 searches another "
         "customer (name, phone, registration); their balance and credit limit are shown; you can pick one of their trucks "
         "and see only fitting parts. <b>2. Search</b>: type or scan a code, a reference or a barcode then Enter adds the line; "
         "“3*F1” adds 3 pieces; several results → list (↑ ↓, Enter). <b>3. Lines</b>: quantity, price and discount can be "
         "changed; customer's price level; red line if price is under cost; remaining stock; “old part returned” box for the "
         "core deposit; Delete removes the line. <b>4. Totals</b>: total, discount, deposits, <b>Net to pay</b>. "
         "<b>5. Document</b>: receipt (ticket), delivery note (with or without prices), invoice, quote or proforma.")
fonction("Encaissement (F9)", "Payment (F9)", "Vente en comptoir › Encaisser",
         "Espèces (avec « espèces données » et <b>monnaie à rendre</b>), chèque (numéro, banque, date d'encaissement), "
         "virement, carte, <b>paiement mixte</b>, ou <b>à crédit</b> (le reste s'ajoute au solde du client). Boutons « tout en "
         "espèces / chèque / carte / crédit ». Entrée valide, Échap annule. Le document est alors numéroté, le stock sort, "
         "et l'impression part selon le réglage (aperçu, directe ou rien).",
         "Cash (with “cash given” and <b>change to give back</b>), cheque (number, bank, cashing date), transfer, card, "
         "<b>mixed payment</b>, or <b>on credit</b> (the rest is added to the customer's balance). Buttons “all in cash / cheque / "
         "card / credit”. Enter confirms, Escape cancels. The document is then numbered, stock goes out, and printing starts "
         "according to the setting (preview, direct or nothing).")
fonction("Ventes en attente (F8)", "Parked sales (F8)", "Vente en comptoir › En attente",
         "Met la vente de côté (par exemple quand le mécanicien va vérifier le camion) et libère l'écran. La liste « Ventes en "
         "attente » permet de la reprendre ou de la supprimer, sur n'importe quel poste. Une vente en attente ne sort pas de "
         "stock et n'a pas de numéro.",
         "Puts the sale aside (for example while the mechanic checks the truck) and frees the screen. The “parked sales” "
         "list lets you resume or delete it, from any workstation. A parked sale takes no stock and has no number.")
fonction("Règles de vente", "Sales rules", "Automatiques / Automatic",
         "<b>Numérotation sans trou</b> par type et par année (FA-2026-00001…), prise à la validation : une vente refusée ne "
         "consomme pas de numéro. <b>Client comptoir</b> : paie toujours tout de suite. <b>Plafond de crédit</b> : si le solde "
         "dépasserait le plafond (ou plafond à 0), ou si le client est <b>bloqué</b>, la vente à crédit est refusée — sauf "
         "pour un utilisateur ayant le droit « dépasser le plafond », et c'est écrit au journal. <b>Prix sous le coût</b> "
         "(PMP) : refusé sans le droit « vendre sous le prix de revient ». <b>Espèces</b> : il faut une caisse ouverte. Un "
         "document validé ne se modifie plus : on le corrige par un avoir.",
         "<b>Numbering without gaps</b> per type and year (FA-2026-00001…), taken at validation: a refused sale uses no number. "
         "<b>Client comptoir</b>: always pays at once. <b>Credit limit</b>: if the balance would exceed the limit (or the limit "
         "is 0), or if the customer is <b>blocked</b>, the credit sale is refused — except for a user with the “exceed credit "
         "limit” right, and it is written to the audit log. <b>Price under cost</b> (WAC): refused without the “sell under "
         "cost” right. <b>Cash</b>: needs an open cash register. A validated document can no longer be changed: it is "
         "corrected by a credit note.")
fonction("Listes de documents", "Document lists", "Menu › Ventes › Tickets, Devis, Factures proforma, Bons de livraison, Factures, Avoirs",
         "Recherche par période, numéro ou client ; filtres « non payés » et « non facturés ». Le détail montre les lignes, "
         "le payé et le reste. Actions : <b>Imprimer</b> (la 2e impression porte « DUPLICATA »), <b>convertir</b> un devis ou "
         "une proforma en facture, BL ou ticket (mêmes lignes et prix), <b>annuler</b> un devis, <b>facturer</b>, <b>avoir / "
         "retour</b>, <b>encaisser</b>.",
         "Search by period, number or customer; “unpaid” and “not invoiced” filters. The detail shows the lines, paid and "
         "remaining amounts. Actions: <b>Print</b> (the 2nd print says “DUPLICATA”), <b>convert</b> a quote or proforma into an "
         "invoice, delivery note or ticket (same lines and prices), <b>cancel</b> a quote, <b>invoice</b>, <b>credit note / "
         "return</b>, <b>collect payment</b>.")
fonction("Facture sur ticket et facture récapitulative", "Invoice from a ticket and summary invoice", "Tickets ou Bons de livraison › Facturer les cochés",
         "Un client qui a payé avec un ticket revient demander une facture : « Facture établie sur ticket n° … ». Un garage "
         "qui prend des pièces tout le mois : on coche ses BL et on fait <b>une seule facture</b>. Dans les deux cas, pas de "
         "nouvelle sortie de stock ni de nouvelle dette, et chaque ticket ou BL n'est facturé qu'une fois.",
         "A customer who paid with a ticket comes back for an invoice: “Invoice made from ticket no. …”. A garage that takes "
         "parts all month: tick their delivery notes and make <b>one single invoice</b>. In both cases, no new stock exit and "
         "no new debt, and each ticket or delivery note is invoiced only once.")
fonction("Avoir et retour client", "Credit note and customer return", "Ticket, BL ou Facture › Avoir / retour",
         "On indique la quantité retournée par ligne (jamais plus que vendu moins déjà retourné) et le motif. Case « en "
         "rayon » : la pièce revient en stock ; décochée (pièce défectueuse) : elle part en quarantaine, sans retour en stock. "
         "Le montant reste <b>au crédit du client</b>, ou lui est <b>rendu en espèces</b> (droit « rembourser en espèces », "
         "caisse ouverte).",
         "Enter the returned quantity per line (never more than sold minus already returned) and the reason. “Back to shelf” "
         "box: the part goes back into stock; unticked (defective part): it goes to quarantine, not back into stock. The "
         "amount stays <b>as a credit for the customer</b>, or is <b>refunded in cash</b> (“cash refund” right, open register).")
fonction("Consignes", "Core deposits", "Menu › Ventes › Consignes",
         "Une pièce en échange standard (démarreur, compresseur, injecteur…) est vendue avec une consigne, imprimée à part. "
         "Si le client rend son ancienne pièce tout de suite, on coche « ancienne rendue » : pas de consigne. Sinon la "
         "consigne reste <b>ouverte</b>. Au retour de l'ancienne pièce : état (bon, incomplet, refusé) et montant rendu "
         "(tout, une partie, ou rien = consigne perdue), au crédit du client ou en espèces ; un « retour de consigne » "
         "numéroté est créé et la pièce va en zone Consignes (CON).",
         "An exchange part (starter, compressor, injector…) is sold with a core deposit, printed separately. If the customer "
         "returns the old part at once, tick “old part returned”: no deposit. Otherwise the deposit stays <b>open</b>. When the "
         "old part comes back: condition (good, incomplete, refused) and amount given back (all, part, or nothing = deposit "
         "lost), as a customer credit or in cash; a numbered “deposit return” is created and the part goes to the Cores "
         "zone (CON).")

# ---------------------------------------------------------------- 6. Trésorerie
chapitre(6, "Trésorerie", "Cash and payments")
fonction("Règlements clients", "Customer payments", "Menu › Trésorerie › Règlements",
         "Choisir le client (nom, téléphone…) : ses <b>documents non payés</b> s'affichent. Cocher ceux qu'il paie et ajuster "
         "les montants (paiement partiel possible), ou ne rien cocher : le paiement règle les plus anciens d'abord, le surplus "
         "reste à son crédit. Mode : espèces, chèque (numéro, banque, date), virement, carte. Un <b>reçu</b> numéroté (RG-…) "
         "peut être imprimé avec le nouveau solde. Onglet « Derniers règlements » des 7 derniers jours.",
         "Choose the customer (name, phone…): their <b>unpaid documents</b> appear. Tick those they pay and adjust the amounts "
         "(partial payment possible), or tick nothing: the payment settles the oldest first, any surplus stays as their credit. "
         "Mode: cash, cheque (number, bank, date), transfer, card. A numbered <b>receipt</b> (RG-…) can be printed with the new "
         "balance. “Latest payments” tab for the last 7 days.")
fonction("Relevé de compte", "Customer statement", "Règlements › Relevé de compte",
         "Pour une période : solde d'ouverture, chaque document et règlement avec débit, crédit et solde progressif, solde "
         "de clôture, et <b>ancienneté</b> de ce qui reste dû (0–30, 31–60, 61–90, plus de 90 jours). Imprimable en A4 pour "
         "l'envoyer au client.",
         "For a period: opening balance, each document and payment with debit, credit and running balance, closing balance, "
         "and <b>aging</b> of what is still owed (0–30, 31–60, 61–90, over 90 days). Printable on A4 to send to the customer.")
fonction("Caisse", "Cash register", "Menu › Trésorerie › Caisse (et bandeau jaune de la vente / and yellow bar on the sale screen)",
         "Chaque utilisateur <b>ouvre sa caisse</b> avec un fond (espèces de départ). Le soir, il compte les espèces et "
         "<b>clôture</b> : l'application calcule les espèces attendues (fond + encaissé − rendu − dépenses en espèces), "
         "l'<b>écart</b>, et imprime le <b>rapport Z</b> numéroté (ventes, chiffre d'affaires, totaux par mode de paiement, "
         "dépenses, signature). Historique des journées et réimpression des Z.",
         "Each user <b>opens their register</b> with a float (starting cash). In the evening, they count the cash and "
         "<b>close</b>: the app computes the expected cash (float + received − refunded − cash expenses), the "
         "<b>difference</b>, and prints the numbered <b>Z report</b> (sales, turnover, totals per payment mode, expenses, "
         "signature). History of days and reprint of Z reports.")
fonction("Dépenses", "Expenses", "Menu › Trésorerie › Dépenses",
         "Loyer, électricité, transport, salaires… : catégorie, montant, mode de paiement, note. Une dépense en espèces sort "
         "de la caisse ouverte de l'utilisateur. Liste par période avec le total. Droit « saisir les dépenses ».",
         "Rent, electricity, transport, salaries…: category, amount, payment mode, note. A cash expense comes out of the user's "
         "open register. List by period with the total. “Enter expenses” right.")

# ---------------------------------------------------------------- 7. Impression
chapitre(7, "Impression et modèles de documents", "Printing and document templates")
fonction("Documents A4", "A4 documents", "Bouton Imprimer / Print button",
         "Factures, bons de livraison, devis, proformas et avoirs sur A4 : logo et coordonnées du magasin, identifiants légaux "
         "(RC, NIF, NIS, AI, RIB, capital), bloc client (avec ses identifiants et son camion), lignes, totaux, <b>montant en "
         "toutes lettres</b> (« Arrêtée la présente facture à la somme de : vingt-cinq mille trois cents dinars algériens »), "
         "mention « Document sans valeur comptable » sur la proforma, cadres de signature, conditions et phrase de fin. "
         "Un BL non chiffré n'imprime pas les prix ; un BL peut montrer l'emplacement de chaque ligne.",
         "Invoices, delivery notes, quotes, proformas and credit notes on A4: store logo and details, legal identifiers "
         "(RC, NIF, NIS, AI, bank account, capital), customer block (with identifiers and truck), lines, totals, <b>amount in "
         "words</b> (“Arrêtée la présente facture à la somme de : vingt-cinq mille trois cents dinars algériens”), “document "
         "with no accounting value” on proformas, signature boxes, terms and closing sentence. A delivery note without prices "
         "does not print prices; a delivery note can show the location of each line.")
fonction("Tickets 80 mm", "80 mm receipts", "Après une vente / After a sale",
         "Tickets de caisse, retours de consigne, reçus de paiement et rapports Z sur imprimante thermique 80 mm : en-tête du "
         "magasin, numéro, date, vendeur, lignes, total, paiements, pied de ticket.",
         "Cash tickets, deposit returns, payment receipts and Z reports on an 80 mm thermal printer: store header, number, "
         "date, clerk, lines, total, payments, ticket footer.")
fonction("Aperçu et duplicata", "Preview and duplicate", "Fenêtre d'aperçu / Preview window",
         "Chaque impression s'ouvre d'abord dans un aperçu (zoom, pages) avec un bouton <b>Imprimer</b> qui propose "
         "l'imprimante. L'application compte les impressions : à partir de la 2e, le document porte « <b>DUPLICATA</b> ».",
         "Each print first opens in a preview (zoom, pages) with a <b>Print</b> button that offers the printer. The app counts "
         "prints: from the 2nd one, the document says “<b>DUPLICATA</b>”.")
fonction("Modèles de documents (premier éditeur)", "Document templates (first editor)", "Menu › Paramètres › Modèles de documents",
         "Le gérant choisit l'allure de ses documents, avec un <b>aperçu en direct</b> (facture, BL, proforma ou ticket "
         "d'exemple) : modèle de départ <b>Classique</b>, <b>Moderne</b> ou <b>Compact</b> ; couleur principale ; police et "
         "taille ; logo affiché et sa place (gauche, centre, droite) ; phrase sous le nom du magasin ; titres de chaque "
         "document ; colonnes affichées (code, référence OE, remise, emplacement sur le BL) et leurs noms ; montant en "
         "lettres ; cadres de signature ; mention fiscale ; conditions ; phrase de fin ; bas du ticket ; imprimantes A4 et "
         "tickets ; après une vente : aperçu, impression directe ou rien. Droit « modifier les modèles d'impression ». "
         "L'éditeur complet (positions libres, formes, calques) arrive à l'étape 4b.",
         "The manager chooses how documents look, with a <b>live preview</b> (sample invoice, delivery note, proforma or "
         "ticket): starting design <b>Classic</b>, <b>Modern</b> or <b>Compact</b>; main colour; font and size; logo shown and "
         "its place (left, centre, right); sentence under the store name; title of each document; columns shown (code, OE "
         "reference, discount, location on delivery notes) and their names; amount in words; signature boxes; tax mention; "
         "terms; closing sentence; ticket footer; A4 and ticket printers; after a sale: preview, direct print or nothing. "
         "“Edit print templates” right. The full editor (free positions, shapes, layers) comes in stage 4b.")

# ---------------------------------------------------------------- 8. Paramètres et sécurité
chapitre(8, "Paramètres et sécurité", "Settings and security")
fonction("Société", "Company", "Menu › Paramètres › Société",
         "Identité du magasin imprimée sur les documents : raison sociale, forme juridique, activité, capital, adresse, ville, "
         "téléphones, e-mail, <b>RC, NIF, NIS, Article d'imposition, RIB</b>, logo. Un avertissement liste les champs "
         "obligatoires des factures encore vides (décret exécutif 05-468).",
         "Store identity printed on documents: company name, legal form, activity, capital, address, city, phones, e-mail, "
         "<b>RC, NIF, NIS, tax article (AI), bank account (RIB)</b>, logo. A warning lists mandatory invoice fields still "
         "empty (executive decree 05-468).")
fonction("Fiscalité", "Tax settings", "Menu › Paramètres › Fiscalité",
         "Pays (Algérie), devise (DA), régime <b>sans TVA</b> (le cas du magasin). Les variantes « avec TVA » et droit de "
         "timbre existent dans la conception mais restent cachées tant que le régime ne change pas.",
         "Country (Algeria), currency (DA), <b>no VAT</b> regime (the store's case). The “with VAT” and stamp-duty variants exist "
         "in the design but stay hidden as long as the regime does not change.")
fonction("Utilisateurs", "Users", "Menu › Paramètres › Utilisateurs",
         "Créer un compte (nom d'utilisateur, nom complet, rôle, mot de passe provisoire), modifier, <b>désactiver</b> (jamais "
         "supprimer), réinitialiser le mot de passe. Il reste toujours au moins un administrateur actif ; on ne peut pas "
         "désactiver son propre compte.",
         "Create an account (user name, full name, role, temporary password), edit, <b>deactivate</b> (never delete), reset the "
         "password. There is always at least one active administrator; you cannot deactivate your own account.")
fonction("Rôles et droits", "Roles and rights", "Menu › Paramètres › Rôles et droits",
         "Quatre rôles : <b>Administrateur</b> (tous les droits, toujours), <b>Gérant</b>, <b>Vendeur comptoir</b>, "
         "<b>Magasinier</b>. Les droits de chaque rôle se cochent librement (voir l'annexe B). Ils s'appliquent à la "
         "prochaine connexion. Chaque service vérifie lui-même les droits : cacher un bouton n'est jamais la seule protection.",
         "Four roles: <b>Administrator</b> (all rights, always), <b>Manager</b>, <b>Counter clerk</b>, <b>Storekeeper</b>. The rights "
         "of each role can be ticked freely (see appendix B). They apply at the next login. Each service checks rights itself: "
         "hiding a button is never the only protection.")
fonction("Journal d'audit", "Audit log", "Menu › Paramètres › Journal d'audit",
         "Qui a fait quoi, quand et sur quel poste : connexions et échecs, utilisateurs et droits, paramètres, sauvegardes, "
         "articles et prix modifiés, ajustements de stock, imports, clients et conditions, soldes initiaux, documents validés "
         "et annulés, dépassements de plafond, ventes sous le coût, règlements, remboursements, caisses, dépenses, consignes. "
         "Recherche par période et par texte.",
         "Who did what, when and on which workstation: logins and failures, users and rights, settings, backups, changed "
         "articles and prices, stock adjustments, imports, customers and terms, opening balances, validated and cancelled "
         "documents, credit-limit overrides, sales under cost, payments, refunds, cash registers, expenses, deposits. Search "
         "by period and text.")
fonction("Sauvegarde et restauration", "Backup and restore", "Menu › Paramètres › Sauvegarde",
         "Sauvegarde <b>automatique une fois par jour</b> (au démarrage et toutes les 30 minutes si besoin), sauvegarde "
         "manuelle, choix du dossier (une clé USB ou un autre disque est conseillé), conservation des <b>30</b> dernières "
         "(réglable). Restauration d'une sauvegarde : appliquée au prochain démarrage, la base actuelle étant gardée de côté.",
         "<b>Automatic backup once a day</b> (at start and every 30 minutes if needed), manual backup, choice of folder (a USB "
         "key or another disk is advised), keeps the last <b>30</b> (adjustable). Restoring a backup: applied at the next start, "
         "the current database being kept aside.")
section("Où sont les données", "Where the data lives")
deux_colonnes(
    "Tout est dans <b>%LOCALAPPDATA%\\TruckPartsManager</b> : la base <b>truckparts.db</b>, le dossier <b>Sauvegardes</b>, "
    "le dossier <b>Images</b> (logo, photos d'articles) et le dossier <b>Journaux</b> (erreurs inattendues, à envoyer en cas "
    "de problème).",
    "Everything is in <b>%LOCALAPPDATA%\\TruckPartsManager</b>: the database <b>truckparts.db</b>, the <b>Sauvegardes</b> "
    "(backups) folder, the <b>Images</b> folder (logo, article photos) and the <b>Journaux</b> folder (unexpected errors, to "
    "send if there is a problem).")

# ---------------------------------------------------------------- Annexes
chapitre("A", "Annexe — Documents et numérotation", "Appendix — Documents and numbering")
tableau(["Document", "Préfixe", "Stock", "Solde client / Customer balance", "Format"], [
    ["Ticket de caisse / Cash ticket", "TK", "Sort / Out", "Oui si à crédit / Yes if on credit", "80 mm"],
    ["Devis / Quote", "DV", "—", "—", "A4"],
    ["Facture proforma / Proforma invoice", "PF", "—", "—", "A4"],
    ["Bon de livraison / Delivery note", "BL", "Sort / Out", "Débit / Debit", "A4"],
    ["Facture / Invoice", "FA", "Sort si directe / Out if direct", "Débit si directe / Debit if direct", "A4"],
    ["Facture sur ticket ou récapitulative / From ticket or summary", "FA", "— (déjà sorti / already out)", "— (déjà compté / already counted)", "A4"],
    ["Facture d'avoir / Credit note", "AV", "Rentre si en rayon / In if back to shelf", "Crédit / Credit", "A4"],
    ["Retour de consigne / Deposit return", "RCS", "— (zone CON)", "Crédit / Credit", "80 mm"],
    ["Reçu de paiement / Payment receipt", "RG", "—", "Crédit / Credit", "80 mm"],
    ["Rapport de caisse Z / Z report", "Z", "—", "—", "80 mm"],
], [0.32, 0.09, 0.2, 0.27, 0.12])
deux_colonnes(
    "Format des numéros : <b>PRÉFIXE-ANNÉE-NNNNN</b>, par exemple FA-2026-00001. Un compteur par type et par année, sans "
    "trou. Le solde d'un client = solde initial + ventes − avoirs et retours de consigne − encaissements + remboursements.",
    "Number format: <b>PREFIX-YEAR-NNNNN</b>, for example FA-2026-00001. One counter per type and year, without gaps. A "
    "customer's balance = opening balance + sales − credit notes and deposit returns − payments received + refunds.")

chapitre("B", "Annexe — Droits par rôle", "Appendix — Rights per role")
deux_colonnes("✓ = donné par défaut à la création. L'administrateur a toujours tout. Les droits se changent dans Rôles et droits.",
              "✓ = given by default at creation. The administrator always has everything. Rights are changed in Roles and rights.")
DROITS = [
    ("Gérer les utilisateurs et les rôles", "Manage users and roles", "", ""),
    ("Modifier les paramètres (société, fiscalité)", "Edit settings (company, tax)", "✓", ""),
    ("Modifier les modèles d'impression", "Edit print templates", "✓", ""),
    ("Consulter le journal d'audit", "View the audit log", "✓", ""),
    ("Gérer les sauvegardes et restaurations", "Manage backups and restores", "✓", ""),
    ("Voir les prix d'achat et les marges", "See purchase prices and margins", "✓", ""),
    ("Vendre sous le prix de revient", "Sell under cost", "✓", ""),
    ("Dépasser le plafond de crédit", "Exceed the credit limit", "✓", ""),
    ("Annuler des documents validés (par avoir)", "Cancel validated documents (credit note)", "✓", ""),
    ("Vendre (tickets, devis, BL, factures, encaissements)", "Sell (tickets, quotes, delivery notes, invoices, payments)", "✓", "✓"),
    ("Rembourser un client en espèces", "Refund a customer in cash", "✓", ""),
    ("Saisir les dépenses", "Enter expenses", "✓", ""),
    ("Ajuster le stock", "Adjust stock", "✓", ""),
    ("Créer / modifier articles, familles, marques, emplacements", "Create / edit articles, families, brands, locations", "✓", ""),
    ("Importer des articles depuis Excel", "Import articles from Excel", "✓", ""),
    ("Créer / modifier clients et fournisseurs", "Create / edit customers and suppliers", "✓", "✓"),
    ("Conditions clients, soldes initiaux, import des tiers", "Customer terms, opening balances, import of parties", "✓", ""),
]
MAGASINIER = {"Ajuster le stock", "Créer / modifier articles, familles, marques, emplacements", "Créer / modifier clients et fournisseurs"}
tableau(["Droit / Right", "", "Gérant / Manager", "Vendeur / Clerk", "Magasinier / Storekeeper"],
        [[fr, en, g, v, "✓" if fr in MAGASINIER else ""] for fr, en, g, v in DROITS], [0.30, 0.30, 0.13, 0.12, 0.15])

chapitre("C", "Annexe — Raccourcis clavier", "Appendix — Keyboard shortcuts")
tableau(["Touche / Key", "Action (FR)", "Action (EN)"], [
    ["F2", "Vente en comptoir", "Counter sale"],
    ["F3", "Articles", "Articles"],
    ["F4", "Clients (dans la vente : choisir le client)", "Customers (in the sale: choose the customer)"],
    ["F5", "Fournisseurs", "Suppliers"],
    ["Ctrl+K", "Recherche globale de pièces", "Global parts search"],
    ["Ctrl+W / Ctrl+F4", "Fermer l'onglet", "Close the tab"],
    ["Ctrl+S", "Enregistrer la fiche (article, client, fournisseur)", "Save the card (article, customer, supplier)"],
    ["F9", "Encaisser / valider la vente", "Take payment / validate the sale"],
    ["F8", "Mettre la vente en attente", "Park the sale"],
    ["Entrée / Enter", "Ajouter l'article, ouvrir la fiche, valider le paiement", "Add the article, open the card, confirm payment"],
    ["Échap / Esc", "Fermer la liste de résultats, annuler le paiement, effacer les filtres", "Close the results list, cancel payment, clear filters"],
    ["↓", "De la recherche vers la liste", "From the search box to the list"],
    ["Suppr / Delete", "Retirer la ligne de vente", "Remove the sale line"],
    ["3*CODE", "Ajouter 3 pièces d'un coup", "Add 3 pieces at once"],
], [0.2, 0.4, 0.4])

chapitre("D", "Annexe — Glossaire français / anglais", "Appendix — French / English glossary")
tableau(["Français", "English", "Explication / Explanation"], [
    ["Article", "Item / part", "Une pièce vendue par le magasin / A part sold by the store"],
    ["Référence OE", "OE number", "Numéro du constructeur du camion / Truck maker's part number"],
    ["Équivalence (aftermarket)", "Equivalent (aftermarket)", "Même pièce chez un autre fabricant / Same part from another maker"],
    ["Désignation", "Description", "Nom de la pièce / Name of the part"],
    ["Famille", "Family / category", "Groupe de pièces (Freinage…) / Group of parts (Brakes…)"],
    ["Échange standard", "Exchange / remanufactured", "Pièce reconditionnée contre l'ancienne / Reman part against the old one"],
    ["Consigne", "Core deposit", "Montant rendu au retour de l'ancienne pièce / Amount refunded when the old part returns"],
    ["Emplacement", "Location / bin", "Adresse du rangement (A-03-2-05) / Storage address"],
    ["Allée, travée, niveau, casier", "Aisle, bay, level, bin", "Parties du code d'emplacement / Parts of the location code"],
    ["PMP", "WAC", "Prix moyen pondéré / Weighted average cost"],
    ["Prix détail / garage / revendeur", "Retail / garage / reseller price", "Les trois niveaux de prix / The three price levels"],
    ["Client comptoir", "Walk-in customer", "Client anonyme au comptant / Anonymous cash customer"],
    ["Plafond de crédit", "Credit limit", "Dette maximale autorisée / Maximum debt allowed"],
    ["Solde", "Balance", "Ce que le client doit / What the customer owes"],
    ["Solde initial", "Opening balance", "Dette au démarrage de l'application / Debt when the app starts"],
    ["Ticket", "Cash ticket / receipt", "Preuve de vente au comptoir / Proof of a counter sale"],
    ["Devis", "Quote", "Offre de prix / Price offer"],
    ["Facture proforma", "Proforma invoice", "Facture provisoire sans valeur comptable / Provisional invoice"],
    ["Bon de livraison (BL)", "Delivery note", "Preuve de livraison, chiffrée ou non / Proof of delivery"],
    ["Facture récapitulative", "Summary invoice", "Une facture pour plusieurs BL / One invoice for several delivery notes"],
    ["Avoir", "Credit note", "Document qui annule tout ou partie d'une vente / Cancels all or part of a sale"],
    ["Règlement", "Payment", "Argent reçu ou rendu / Money received or refunded"],
    ["Relevé de compte", "Account statement", "Historique et solde d'un client / Customer history and balance"],
    ["Caisse, fond de caisse", "Cash register, float", "Espèces de départ / Starting cash"],
    ["Rapport Z", "Z report", "Clôture de caisse / Cash register closing"],
    ["Écart", "Difference", "Compté moins attendu / Counted minus expected"],
    ["Dépense", "Expense", "Sortie d'argent du magasin / Money spent by the store"],
    ["RC, NIF, NIS, AI", "Trade register, tax ID, statistics ID, tax article", "Identifiants légaux algériens / Algerian legal identifiers"],
    ["Wilaya", "Province", "Division administrative / Administrative region"],
    ["DUPLICATA", "Duplicate", "Réimpression d'un document / Reprint of a document"],
], [0.27, 0.27, 0.46], gras_premiere=True)

chapitre("E", "Annexe — Ce qui arrive ensuite", "Appendix — What comes next")
tableau(["Étape / Stage", "Contenu", "Content"], [
    ["4b", "Éditeur de factures complet : positions libres, formes, calques, variables, papier pré-imprimé, versions, textes arabes",
     "Full invoice editor: free positions, shapes, layers, variables, pre-printed paper, versions, Arabic texts"],
    ["5", "Achats : commandes fournisseurs, réceptions (stock et PMP), frais d'approche, factures et règlements fournisseurs, retours, réapprovisionnement",
     "Purchases: supplier orders, receptions (stock and WAC), landed costs, supplier invoices and payments, returns, reordering"],
    ["6", "Rapports (ventes, marges, stock dormant, créances), inventaire au scanner, emplacements détaillés, plan du magasin",
     "Reports (sales, margins, dead stock, receivables), scanner inventory, detailed locations, store map"],
    ["7", "Mise en service, plusieurs postes en réseau, documents « plus tard », options (arabe, SMS, TecDoc…)",
     "Go-live, several networked workstations, “later” documents, options (Arabic, SMS, TecDoc…)"],
], [0.12, 0.44, 0.44])
encadre("Ce catalogue est mis à jour à chaque étape. Pour toute remarque, notez la page et la fonction concernée.",
        "This catalogue is updated at each stage. For any remark, note the page and the function concerned.", ORANGE_DOUX)

# ---------------------------------------------------------------- construction
livre = Livre(SORTIE)
livre.multiBuild(histoire)
print(SORTIE)
