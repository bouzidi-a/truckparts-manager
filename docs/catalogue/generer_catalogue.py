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

VERSION = "0.13.0"
ETAPES = "Étapes 0 à 7 et options / Stages 0 to 7 and options"
SORTIE = os.path.join(os.path.dirname(os.path.abspath(__file__)), "catalog.pdf")

# ---------------------------------------------------------------- polices et couleurs
# Liberation et DejaVu sous Linux ; Arial, Georgia et Segoe UI Symbol sous Windows (mêmes métriques qu'Arial).
if os.name == "nt":
    _W = os.path.join(os.environ.get("WINDIR", r"C:\Windows"), "Fonts")
    _POLICES = {"Corps": "arial.ttf", "Corps-Gras": "arialbd.ttf", "Corps-Italique": "ariali.ttf", "Corps-GrasItalique": "arialbi.ttf",
                "Titre": "georgiab.ttf", "Symbole": "seguisym.ttf"}
    _POLICES = {nom: os.path.join(_W, f) for nom, f in _POLICES.items()}
else:
    _L = "/usr/share/fonts/truetype/liberation"
    _POLICES = {"Corps": f"{_L}/LiberationSans-Regular.ttf", "Corps-Gras": f"{_L}/LiberationSans-Bold.ttf",
                "Corps-Italique": f"{_L}/LiberationSans-Italic.ttf", "Corps-GrasItalique": f"{_L}/LiberationSans-BoldItalic.ttf",
                "Titre": f"{_L}/../dejavu/DejaVuSerif-Bold.ttf", "Symbole": f"{_L}/../dejavu/DejaVuSans-Bold.ttf"}
for _nom, _chemin in _POLICES.items():
    pdfmetrics.registerFont(TTFont(_nom, _chemin))
pdfmetrics.registerFontFamily("Corps", normal="Corps", bold="Corps-Gras", italic="Corps-Italique", boldItalic="Corps-GrasItalique")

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
    # La coche ✓ n'existe pas dans Liberation Sans ni Arial : on la prend dans DejaVu (Linux) ou Segoe UI Symbol (Windows).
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
    "toutes les données restent dans le magasin. Plusieurs PC du magasin peuvent travailler ensemble sur le réseau local.",
    "<b>TruckParts Manager</b> is the management software of a spare-parts store for European trucks "
    "(Renault Trucks, Volvo, MAN, Mercedes-Benz, DAF, Scania, Iveco) and for parts from the big makers "
    "(ZF, Knorr-Bremse, WABCO, Bosch, Sachs, Mann-Filter, Febi…). It runs on a Windows PC, without internet: "
    "all data stays in the store. Several PCs of the store can work together over the local network.")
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
    ["4b", "Éditeur de factures complet (A4)", "Full invoice editor (A4)", "Terminée / Done"],
    ["5", "Achats : commandes, réceptions, factures, retours, règlements fournisseurs, réapprovisionnement", "Purchases: orders, receptions, invoices, returns, supplier payments, reordering", "Terminée / Done"],
    ["6", "Rapports, tableau de bord, inventaire, plan du magasin, emplacements détaillés", "Reports, dashboard, stock counts, store map, detailed locations", "Terminée / Done"],
    ["7", "Documents « plus tard », plusieurs postes en réseau, mise en service", "“Later” documents, several networked PCs, go-live", "Terminée / Done"],
    ["Option", "Catalogues fournisseurs : import des listes de prix, comparaison", "Supplier catalogues: price list import, comparison", "Terminée / Done"],
    ["Option", "Copie de sauvegarde chiffrée hors du magasin", "Encrypted off-site backup copy", "Terminée / Done"],
    ["Option", "Arabe : documents bilingues, interface en arabe", "Arabic: bilingual documents, Arabic interface", "Terminée / Done"],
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
         "Les chiffres du jour (chiffre d'affaires, nombre de ventes, encaissé) et du mois (chiffre d'affaires, marge), les "
         "articles en rupture et sous leur minimum, la valeur du stock, ce que doivent les clients et ce que le magasin doit, "
         "les clients au-dessus de leur plafond, les chèques à encaisser et à payer dans les 7 jours, un graphique des 14 "
         "derniers jours. La marge et la valeur du stock seulement avec le droit « voir les prix d'achat ». Un avertissement "
         "s'affiche si des informations obligatoires des factures manquent (RC, NIF…).",
         "Today's figures (turnover, number of sales, cash received) and this month's (turnover, margin), articles out of "
         "stock and under their minimum, stock value, what customers owe and what the store owes, customers over their credit "
         "limit, cheques to cash and to pay in the next 7 days, a chart of the last 14 days. Margin and stock value only with "
         "the “see purchase prices” right. A warning shows if mandatory invoice information is missing (RC, NIF…).")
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
         "prix. Entrée (ou un scan) choisit le premier article, ↑ ↓ changent le choix ; le panneau « Article choisi » montre "
         "stock, prix et emplacement. Ctrl+O ou un double-clic ouvre la fiche, Ctrl+Entrée l'ajoute à la vente.",
         "One box searches the <b>code</b>, the <b>description</b>, <b>all references</b> (OE maker numbers, equivalents, "
         "suppliers, old ones) and the <b>barcode</b>. Numbers are compared without spaces, dots, dashes or slashes: "
         "“51.05501-7174” = “51 05501 7174” = “51055017174”, and part of the number is enough. Words of the description "
         "can be in any order, accents ignored. Exact matches come first. Filters: family (with its sub-families), truck "
         "brand and model, in stock only, deactivated articles. The result shows the stock (red at 0, orange under the "
         "minimum), the <b>location</b> and the price. Enter (or a scan) chooses the first article, ↑ ↓ change the choice; "
         "the “Article choisi” panel shows stock, price and location. Ctrl+O or a double-click opens the card, Ctrl+Enter "
         "adds it to the sale.")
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

fonction("Inventaire", "Stock count", "Menu › Articles &amp; Stock › Inventaire",
         "Compter tout le magasin, une zone, une <b>allée</b> (comptage tournant : les allées sont classées par date du dernier "
         "comptage) ou une famille. <b>Fiche de comptage</b> dans l'ordre de passage, à l'aveugle ou avec le stock de "
         "l'application. Au <b>scanner</b> : code ou référence → Entrée → quantité → Entrée ; un second comptage s'ajoute, une "
         "pièce trouvée mais non prévue est ajoutée. Les écarts et leur valeur se voient en direct ; la validation transforme "
         "les écarts en mouvements « Inventaire » (option : mettre à zéro ce qui n'a pas été trouvé). Les ventes faites "
         "pendant le comptage ne sont pas perdues. Droit « faire les inventaires ».",
         "Count the whole store, a zone, an <b>aisle</b> (cycle counting: aisles are listed by last count date) or a family. "
         "<b>Count sheet</b> in walking order, blind or with the app's stock. With a <b>scanner</b>: code or reference → Enter → "
         "quantity → Enter; a second count adds up, a part found but not expected is added. Differences and their value show "
         "live; validation turns differences into “Inventaire” movements (option: set what was not found to zero). Sales made "
         "during the count are not lost. “Stock counts” right.")
fonction("Plan et rangement", "Store map and put-away", "Menu › Articles &amp; Stock › Plan et rangement",
         "<b>Plan du magasin</b> (allées × travées, vides, occupées, trop lourdes) et « où est cette pièce ? ». <b>Mode "
         "détaillé</b> (option du gérant) : quantité par emplacement ; une vente prend d'abord à l'emplacement principal puis "
         "aux autres dans l'ordre de passage ; une réception range là où la ligne le dit ; <b>transferts</b> d'un emplacement "
         "à l'autre. <b>Contrôles</b> : en stock sans emplacement, emplacements vides, même pièce à plusieurs endroits, pièces "
         "restées trop longtemps en réception ou en quarantaine. <b>Suggestions</b> ABC sur 12 mois : ce qui se vend souvent "
         "près du comptoir, le lourd en bas.",
         "<b>Store map</b> (aisles × bays, empty, used, too heavy) and “where is this part?”. <b>Detailed mode</b> (manager's "
         "option): quantity per location; a sale takes from the main location first, then the others in walking order; a "
         "reception puts parts where the line says; <b>transfers</b> from one location to another. <b>Checks</b>: in stock "
         "without a location, empty locations, the same part in several places, parts left too long in reception or "
         "quarantine. ABC <b>suggestions</b> over 12 months: fast movers near the counter, heavy parts low.")
fonction("Bon de préparation", "Picking list", "Ticket, BL ou facture › Bon de préparation",
         "Les lignes d'un document dans l'ordre de passage dans le magasin, avec l'emplacement de chaque pièce : on prend tout "
         "en un seul tour.",
         "The lines of a document in walking order through the store, with the location of each part: everything is picked "
         "in one round.")
fonction("Transferts entre dépôts", "Transfers between depots", "Menu › Articles &amp; Stock › Transferts entre dépôts",
         "Pour un deuxième magasin ou un entrepôt. <b>Bon de transfert</b> (BT) : dépôt de départ → dépôt d'arrivée, pièces "
         "choisies dans ce qui est rangé au départ, quantité et emplacement d'arrivée (facultatif). Le stock total ne change "
         "pas ; le bon s'imprime avec « Pris en / Rangé en » et deux signatures (expédié par, reçu par). Onglet <b>Dépôts</b> "
         "pour créer un dépôt (avec sa réception « CODE-REC »). Demande le mode détaillé.",
         "For a second store or a warehouse. <b>Transfer slip</b> (BT): from depot → to depot, parts chosen from what is stored "
         "at departure, quantity and arrival location (optional). Total stock does not change; the slip prints with “Taken "
         "from / Put in” and two signatures (sent by, received by). <b>Depots</b> tab to create a depot (with its reception "
         "“CODE-REC”). Needs the detailed mode.")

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
         "code-barres puis Entrée : la pièce la plus proche est choisie, Entrée encore l'ajoute ; ↑ ↓ ou un clic changent "
         "le choix ; « 3*F1 » ajoute 3 pièces. "
         "<b>3. Lignes</b> : quantité, prix et remise modifiables ; prix du niveau du client ; ligne rouge si le prix est sous "
         "le coût ; stock restant ; case « ancienne rendue » pour la consigne ; Suppr retire la ligne. <b>4. Totaux</b> : "
         "total, remise, consignes, <b>Net à payer</b>. <b>5. Document</b> : ticket, bon de livraison (chiffré ou non), "
         "facture, devis ou proforma.",
         "The store's main screen, made for the keyboard. <b>1. Customer</b>: “Client comptoir” by default; F4 searches another "
         "customer (name, phone, registration); their balance and credit limit are shown; you can pick one of their trucks "
         "and see only fitting parts. <b>2. Search</b>: type or scan a code, a reference or a barcode then Enter: the closest "
         "part is chosen, Enter again adds it; ↑ ↓ or a click change the choice; “3*F1” adds 3 pieces. <b>3. Lines</b>: quantity, price and discount can be "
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

fonction("Bon de commande client", "Customer order", "Menu › Ventes › Commandes clients — ou devis / proforma › Commande",
         "Pour une pièce commandée (boîte de vitesses…) : créée depuis un devis ou une proforma, ou tapée au comptoir, puis "
         "transformée en BL ou en facture. Elle ne réserve pas encore le stock.",
         "For an ordered part (gearbox…): made from a quote or a proforma, or typed at the counter, then turned into a delivery "
         "note or an invoice. It does not reserve stock yet.")
fonction("Facture d'acompte", "Deposit invoice", "Commande, devis ou proforma › Acompte",
         "Le client paie une avance (espèces ou autre mode, comptée dans la caisse) : facture d'acompte FAC. Le BL ou la facture "
         "faits depuis la commande <b>déduisent</b> les acomptes une seule fois (« Acomptes déduits » à l'impression). Un acompte "
         "non utilisé se rembourse par un avoir ; une commande avec un acompte non remboursé ne peut pas être annulée.",
         "The customer pays an advance (cash or another mode, counted in the register): deposit invoice FAC. The delivery note or "
         "invoice made from the order <b>deducts</b> the deposits once (“Acomptes déduits” on the print). An unused deposit is "
         "refunded with a credit note; an order with an unrefunded deposit cannot be cancelled.")
fonction("Facture rectificative", "Corrective invoice", "Facture › Rectifier",
         "Remplace une facture directe qui a une erreur et <b>aucun paiement, avoir ni consigne</b> : la nouvelle facture prend "
         "un nouveau numéro, l'ancienne est annulée (son stock revient), toutes deux portent « annule et remplace ». Après un "
         "paiement, faire un avoir.",
         "Replaces a direct invoice that has an error and <b>no payment, credit note or deposit</b>: the new invoice takes a new "
         "number, the old one is cancelled (its stock comes back), both say “cancels and replaces”. After a payment, make a "
         "credit note.")
fonction("Certificat de garantie", "Warranty certificate", "Ticket, BL ou facture › ligne vendue › Garantie ; Menu › Ventes › Garanties",
         "Pour une pièce chère : numéro de série (facultatif), durée en mois reprise de la fiche article (ou tapée), date de fin, "
         "conditions des réglages. Un certificat par pièce vendue, un numéro de série une seule fois par article. L'écran "
         "<b>Garanties</b> retrouve un certificat par numéro de série, client, article ou document (« en cours » ou "
         "« terminée ») et le réimprime ; les conditions imprimées se modifient là.",
         "For an expensive part: serial number (optional), months taken from the article card (or typed), end date, terms from "
         "the settings. One certificate per piece sold, a serial number only once per article. The <b>Garanties</b> screen finds a "
         "certificate by serial number, customer, article or document (“running” or “ended”) and reprints it; the printed terms "
         "are edited there.")

# ---------------------------------------------------------------- 6. Achats (étape 5)
chapitre(6, "Achats", "Purchases")
fonction("Commandes fournisseurs", "Supplier orders", "Menu › Achats › Commandes fournisseurs",
         "Bon de commande BCF : fournisseur, lignes avec <b>la référence du fournisseur</b> et le dernier prix (en DA ou dans "
         "sa devise), date de livraison prévue, brouillon puis validation. État : en attente, reçue en partie, reçue, "
         "clôturée. Imprimé en A4 avec son propre modèle.",
         "Purchase order BCF: supplier, lines with <b>the supplier's reference</b> and last price (in DA or in their currency), "
         "expected delivery date, draft then validation. State: waiting, partly received, received, closed. Printed on A4 with "
         "its own template.")
fonction("Réceptions", "Receptions", "Menu › Achats › Réceptions",
         "Bon de réception BR depuis une commande (seulement ce qui reste attendu, <b>livraisons partielles</b>) ou sans "
         "commande ; la recherche trouve aussi une pièce par la référence du fournisseur. Devise et <b>taux de change</b> pour "
         "l'import, <b>frais d'approche</b> (transport, douane, transitaire, banque…) répartis par valeur, poids ou quantité. "
         "À la validation : le stock entre au <b>coût de revient</b> (le PMP est recalculé), dernier prix et référence mis à "
         "jour, emplacement donné à une pièce qui n'en a pas, et le magasin doit le montant. <b>Étiquettes</b> des pièces reçues "
         "et bon imprimé avec « Ranger en ».",
         "Reception BR from an order (only what is still expected, <b>partial deliveries</b>) or without order; the search also "
         "finds a part by the supplier's reference. Currency and <b>exchange rate</b> for imports, <b>landed costs</b> "
         "(transport, customs, forwarder, bank…) spread by value, weight or quantity. On validation: stock comes in at "
         "<b>landed cost</b> (WAC recalculated), last price and reference updated, a location given to a part that has none, and "
         "the store owes the amount. <b>Labels</b> of the received parts and printed note with “Put in”.")
fonction("Factures et retours fournisseurs", "Supplier invoices and returns", "Menu › Achats › Factures fournisseurs, Retours fournisseurs",
         "Facture FF : cocher les réceptions d'un fournisseur (sans double stock ni double dette), avec l'<b>écart</b> par "
         "rapport au montant écrit sur sa facture ; ou facture directe sans réception. Retour BRF : pièces défectueuses, "
         "garantie, erreur de livraison (le stock sort) et anciennes pièces / consignes renvoyées ; le fournisseur doit le "
         "montant.",
         "Invoice FF: tick the receptions of a supplier (no double stock or debt), with the <b>difference</b> from the amount "
         "written on their invoice; or a direct invoice without reception. Return BRF: defective parts, warranty, delivery "
         "errors (stock goes out) and old parts / cores sent back; the supplier owes the amount.")
fonction("Règlements fournisseurs", "Supplier payments", "Menu › Trésorerie › Règlements fournisseurs",
         "Ce que le magasin doit à chaque fournisseur ; payer une ou plusieurs réceptions (partiel possible, les plus anciennes "
         "d'abord), <b>chèques avec échéance</b> et liste des chèques à venir, remboursement d'un retour. Les espèces payées "
         "sortent de la caisse ouverte et figurent sur le rapport Z. Droit « payer les fournisseurs ».",
         "What the store owes each supplier; pay one or several receptions (partial allowed, oldest first), <b>cheques with due "
         "date</b> and list of cheques coming due, refund of a return. Cash paid leaves the open register and shows on the Z "
         "report. “Pay suppliers” right.")
fonction("Bons de sortie", "Stock exits", "Menu › Achats › Bons de sortie",
         "Sortie de stock sans vente : casse, perte, usage interne (camion du magasin), échantillon. Motif obligatoire, valorisé "
         "au PMP, tracé. Droit « faire des bons de sortie ».",
         "Stock out without a sale: breakage, loss, internal use (the store's truck), sample. Reason required, valued at WAC, "
         "logged. “Stock exits” right.")
fonction("Réapprovisionnement", "Reordering", "Menu › Achats › Réapprovisionnement",
         "Les articles sous leur minimum (ce qui est déjà commandé est déduit), quantité jusqu'au maximum, fournisseur préféré "
         "avec sa référence et son dernier prix → <b>un bon de commande brouillon par fournisseur</b>.",
         "Articles under their minimum (what is already ordered is deducted), quantity up to the maximum, preferred supplier "
         "with their reference and last price → <b>one draft order per supplier</b>.")

fonction("Catalogues fournisseurs", "Supplier catalogues", "Menu › Achats › Catalogues fournisseurs",
         "Importer la <b>liste de prix Excel</b> d'un fournisseur (référence et prix suffisent ; désignation, marque, numéros "
         "OE, remise, disponibilité si présents), avec le taux de change pour un fournisseur étranger. Chaque ligne est "
         "<b>rapprochée</b> de nos articles (déjà lié, trouvé par notre code ou une référence, trouvé par un numéro OE, "
         "plusieurs articles, nouveau) ; l'aperçu montre l'ancien prix et la hausse. Enregistrer met à jour les derniers prix, "
         "lie les articles trouvés et crée les nouvelles pièces cochées ; le PMP et les prix de vente ne changent pas. "
         "<b>Comparer les fournisseurs</b> : toutes les offres pour une pièce, de la moins chère à la plus chère en DA, "
         "équivalences comprises par les numéros OE. <b>Marges à surveiller</b> : articles dont le coût fournisseur laisse "
         "moins de N % de marge.",
         "Import a supplier's <b>Excel price list</b> (reference and price are enough; designation, brand, OE numbers, "
         "discount, availability if present), with the exchange rate for a foreign supplier. Each line is <b>matched</b> with "
         "our articles (already linked, found by our code or a reference, found by an OE number, several articles, new); the "
         "preview shows the old price and the rise. Saving updates the last prices, links the found articles and creates the "
         "ticked new parts; the WAC and sale prices do not change. <b>Compare suppliers</b>: all offers for a part, cheapest "
         "first in DA, equivalents included through OE numbers. <b>Margins to watch</b>: articles whose supplier cost leaves "
         "less than N % margin.")

# ---------------------------------------------------------------- 7. Trésorerie
chapitre(7, "Trésorerie", "Cash and payments")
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

fonction("Relances", "Payment reminders", "Menu › Trésorerie › Relances",
         "Les clients en retard (échéance passée, ou N jours sans échéance), leur plus vieux retard, leur dernière relance et le "
         "<b>niveau proposé</b> : 1 rappel amical, 2 relance ferme, 3 mise en demeure (après N jours entre deux relances). La "
         "lettre liste les documents en retard et le total dû ; chaque lettre est gardée (historique, réimpression) et tracée. "
         "Textes, objets et délais modifiables.",
         "Customers who are late (due date passed, or N days without due date), their oldest delay, their last reminder and the "
         "<b>proposed level</b>: 1 friendly reminder, 2 firm reminder, 3 formal notice (after N days between reminders). The "
         "letter lists the overdue documents and the total due; each letter is kept (history, reprint) and logged. Texts, "
         "subjects and delays can be edited.")

# ---------------------------------------------------------------- 8. Rapports (étape 6)
chapitre(8, "Rapports", "Reports")
fonction("Rapports", "Reports", "Menu › Rapports",
         "Bilan de la période (chiffre d'affaires, marge, encaissé, dépenses, achats, dettes, valeur du stock), chiffre "
         "d'affaires mensuel pour le comptable, ventes par jour, mois, vendeur, client, famille, marque de camion, meilleurs "
         "articles, marge par article et par famille, valeur et rotation du stock, <b>stock dormant</b> (3 à 24 mois), "
         "ruptures et sous le minimum, <b>ancienneté des créances</b> (0–30, 31–60, 61–90, plus de 90 jours), dettes "
         "fournisseurs, journal de caisse, dépenses par catégorie, achats par fournisseur, évolution des prix d'achat. "
         "Périodes rapides (aujourd'hui, semaine, mois, mois dernier, 3 mois, année…). Droit « consulter les rapports ».",
         "Period summary (turnover, margin, cash received, expenses, purchases, debts, stock value), monthly turnover for the "
         "accountant, sales by day, month, clerk, customer, family, truck brand, best articles, margin by article and family, "
         "stock value and turnover, <b>dead stock</b> (3 to 24 months), shortages and under minimum, <b>receivables aging</b> "
         "(0–30, 31–60, 61–90, over 90 days), supplier debts, cash journal, expenses by category, purchases by supplier, purchase "
         "price history. Quick periods (today, week, month, last month, 3 months, year…). “View reports” right.")
fonction("Export Excel et PDF", "Excel and PDF export", "Rapports › Exporter, Imprimer",
         "Chaque rapport s'exporte en <b>Excel</b> (.xlsx, vrais nombres, filtre, en-tête figé) ou s'imprime en A4 sur "
         "plusieurs pages ; « Enregistrer en PDF » pour l'envoyer au comptable.",
         "Every report exports to <b>Excel</b> (.xlsx, real numbers, filter, frozen header) or prints on A4 over several pages; "
         "“Save as PDF” to send it to the accountant.")

# ---------------------------------------------------------------- 9. Impression
chapitre(9, "Impression et modèles de documents", "Printing and document templates")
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
fonction("Éditeur de modèles A4", "A4 template editor", "Menu › Paramètres › Modèles de documents",
         "Une vraie page A4 avec règles en mm, grille, aimantation au mm (Alt = libre) et marges. On ajoute des <b>textes</b>, "
         "le <b>logo</b>, des <b>images</b> (cachet, signature), des <b>cadres, cercles, traits</b>, le <b>tableau des "
         "lignes</b>, les <b>totaux</b>, un <b>QR code</b> ou un code-barres du numéro. Déplacer à la souris ou aux flèches (1 mm, "
         "Maj 5 mm, Ctrl 0,1 mm), redimensionner, Ctrl+clic pour en choisir plusieurs ; <b>aligner</b>, <b>répartir</b>, même "
         "largeur, <b>calques</b> (ordre, masquer, verrouiller), dupliquer (Ctrl+D), annuler / rétablir (Ctrl+Z / Ctrl+Y), "
         "Ctrl+S pour enregistrer. Un modèle par type : facture, BL, devis, proforma, avoir, relevé, commande client, facture "
         "d'acompte, bons d'achat, bon de sortie, certificat de garantie, lettre de relance, bon de transfert.",
         "A real A4 page with rulers in mm, grid, 1 mm snapping (Alt = free) and margins. You add <b>texts</b>, the <b>logo</b>, "
         "<b>images</b> (stamp, signature), <b>frames, circles, lines</b>, the <b>lines table</b>, the <b>totals</b>, a <b>QR "
         "code</b> or barcode of the number. Move with the mouse or the arrows (1 mm, Shift 5 mm, Ctrl 0.1 mm), resize, Ctrl+click "
         "to select several; <b>align</b>, <b>distribute</b>, same width, <b>layers</b> (order, hide, lock), duplicate (Ctrl+D), "
         "undo / redo (Ctrl+Z / Ctrl+Y), Ctrl+S to save. One template per type: invoice, delivery note, quote, proforma, credit "
         "note, statement, customer order, deposit invoice, purchase documents, stock exit, warranty certificate, reminder "
         "letter, transfer slip.")
fonction("Propriétés et variables", "Properties and variables", "Éditeur › panneau Propriétés / Properties panel",
         "Position et taille en mm, rotation, pages où l'élément apparaît (toutes, première, dernière, suivantes), « seulement "
         "si » (avec les prix, si un logo est choisi…), police, gras, couleurs, alignement, <b>de droite à gauche (arabe)</b>, "
         "cadre, fond, coins arrondis. Tableau : colonnes dans l'ordre voulu, renommées, largeur, hauteurs, couleurs, nombre "
         "de lignes par page, « À reporter ». <b>Variables</b> choisies dans une liste ({client.nom}, {magasin.nif}, "
         "{total.lettres}, {page}/{pages}…) ; « [Tél. {magasin.tel}] » ne s'imprime que si le téléphone est rempli.",
         "Position and size in mm, rotation, pages where the element shows (all, first, last, following), “only if” (with prices, "
         "if a logo is chosen…), font, bold, colours, alignment, <b>right-to-left (Arabic)</b>, frame, background, rounded "
         "corners. Table: columns in any order, renamed, width, heights, colours, lines per page, “carried forward”. "
         "<b>Variables</b> picked from a list ({client.nom}, {magasin.nif}, {total.lettres}, {page}/{pages}…); “[Tél. "
         "{magasin.tel}]” prints only when the phone is filled in.")
fonction("Galerie, versions et contrôles", "Gallery, versions and checks", "Modèles de documents",
         "Départ <b>Classique</b>, <b>Moderne</b> ou <b>Compact</b> ; plusieurs modèles par document, un par défaut ; dupliquer, "
         "renommer, exporter / importer un fichier .tpmodele avec ses images. Papier <b>pré-imprimé</b> (l'en-tête ne s'imprime "
         "pas), image de fond, filigrane. Chaque enregistrement crée une <b>version</b> : un document se réimprime toujours "
         "comme la première fois (avec DUPLICATA). Contrôles jamais bloquants : RC, NIF, NIS, AI, numéro, date, client, montant "
         "en lettres manquants sur une facture, élément hors marges, texte trop petit. <b>Calibrage</b> de l'imprimante "
         "(décalage en mm) avec une page d'essai. Ticket 80 mm : petit éditeur à part.",
         "Start from <b>Classic</b>, <b>Modern</b> or <b>Compact</b>; several templates per document, one by default; duplicate, "
         "rename, export / import a .tpmodele file with its images. <b>Pre-printed paper</b> (the letterhead is not printed), "
         "background image, watermark. Each save makes a <b>version</b>: a document always reprints as the first time (with "
         "DUPLICATA). Checks, never blocking: RC, NIF, NIS, AI, number, date, customer, amount in words missing on an invoice, "
         "element outside the margins, text too small. Printer <b>calibration</b> (shift in mm) with a test page. 80 mm ticket: "
         "small separate editor.")

# ---------------------------------------------------------------- 8. Paramètres et sécurité
chapitre(10, "Paramètres et sécurité", "Settings and security")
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
         "(réglable). Restauration d'une sauvegarde : appliquée au prochain démarrage, la base actuelle étant gardée de côté. "
         "En réseau, la sauvegarde du jour est faite par le PC serveur, et une restauration remplace tout de suite les données "
         "de tous les postes (après une sauvegarde de sécurité). <b>Copie hors du magasin</b> : chaque sauvegarde est aussi "
         "écrite, <b>chiffrée</b> avec une phrase secrète, dans un dossier Google Drive ou OneDrive, sur une clé USB ou un "
         "partage réseau ; une alerte s'affiche si la copie échoue ; « Restaurer depuis une copie » avec la phrase.",
         "<b>Automatic backup once a day</b> (at start and every 30 minutes if needed), manual backup, choice of folder (a USB "
         "key or another disk is advised), keeps the last <b>30</b> (adjustable). Restoring a backup: applied at the next start, "
         "the current database being kept aside. On a network, the daily backup is made by the server PC, and a restore "
         "replaces the data of all PCs at once (after a safety backup). <b>Off-site copy</b>: every backup is also written, "
         "<b>encrypted</b> with a secret passphrase, to a Google Drive or OneDrive folder, a USB key or a network share; a "
         "warning shows if the copy fails; “Restore from a copy” with the passphrase.")
fonction("Poste et base de données", "Workstation and database", "Menu › Paramètres › Poste et base de données",
         "Où ce PC trouve ses données : seul (base sur ce PC) ou <b>serveur du magasin</b> (plusieurs postes : un PC a "
         "PostgreSQL, les autres s'y branchent). Postes connectés, <b>Régler la connexion</b> (nom ou adresse du serveur, mot "
         "de passe gardé chiffré), « Ce PC est le serveur » (il fait la sauvegarde du jour), et une seule fois, sur le PC qui a "
         "les données : <b>copier les données de ce PC sur le serveur</b>. Le script Serveur\\PreparerServeur.ps1 prépare le "
         "PC serveur. Deux postes qui valident en même temps passent l'un après l'autre : numéros et stock restent justes. "
         "Chaque poste garde ses imprimantes ; les images sont partagées.",
         "Where this PC finds its data: alone (database on this PC) or <b>store server</b> (several PCs: one PC runs PostgreSQL, "
         "the others connect to it). Connected PCs, <b>Set the connection</b> (server name or address, password kept "
         "encrypted), “This PC is the server” (it makes the daily backup), and once, on the PC that has the data: <b>copy this "
         "PC's data to the server</b>. The Serveur\\PreparerServeur.ps1 script prepares the server PC. Two PCs validating at "
         "the same moment go one after the other: numbers and stock stay right. Each PC keeps its printers; images are shared.")
fonction("Arabe", "Arabic", "Barre du haut › ع / FR ; Paramètres › Société › En arabe ; Modèles › Bilingue",
         "<b>Interface en arabe</b> pour chaque utilisateur : le bouton « ع / FR » change la langue tout de suite ; les "
         "fenêtres passent de droite à gauche, menus, écrans, boutons et messages sont traduits (usage commercial algérien). "
         "<b>Documents bilingues</b> : nom, activité et adresse du magasin en arabe, modèle de départ « Bilingue » (titres, "
         "colonnes, totaux et signatures en français et en arabe) et <b>montant en lettres en arabe</b>. Un mot à changer se "
         "corrige dans traductions_ar.txt du dossier de données.",
         "<b>Arabic interface</b> for each user: the “ع / FR” button switches the language at once; windows go right to left, "
         "menus, screens, buttons and messages are translated (Algerian commercial usage). <b>Bilingual documents</b>: store "
         "name, activity and address in Arabic, “Bilingue” starter template (titles, columns, totals and signatures in French "
         "and Arabic) and the <b>amount in words in Arabic</b>. A word to change is corrected in traductions_ar.txt in the data "
         "folder.")
fonction("Mise en service", "Go-live", "Menu › Paramètres › Mise en service",
         "Pour passer de l'ancien système à TruckParts. <b>Liste de mise en service</b> : 24 étapes (préparation, reprise des "
         "données, essais en vrai, formation, bascule) cochées par le gérant, avec qui, quand et une note ; imprimable. "
         "<b>Contrôle des données</b> reprises : stock négatif, prix de vente manquant, codes ou désignations en double, prix "
         "sous le coût, stock sans coût, clients et fournisseurs en double (nom, téléphone, NIF), sans emplacement, famille, NIF "
         "ou téléphone ; <b>fusion</b> d'un doublon qui n'a encore aucune vente ni achat. <b>Chiffres d'ouverture</b> : valeur du "
         "stock, dû par les clients, dû aux fournisseurs, à comparer avec l'ancien système.",
         "To move from the old system to TruckParts. <b>Go-live checklist</b>: 24 steps (preparation, data import, real-life "
         "trials, training, switch) ticked by the manager, with who, when and a note; printable. <b>Checks</b> of the imported "
         "data: negative stock, missing sale price, duplicate codes or designations, price under cost, stock without cost, "
         "duplicate customers and suppliers (name, phone, NIF), no location, family, NIF or phone; <b>merge</b> of a duplicate "
         "that has no sale or purchase yet. <b>Opening figures</b>: stock value, owed by customers, owed to suppliers, to "
         "compare with the old system.")
section("Où sont les données", "Where the data lives")
deux_colonnes(
    "Tout est dans <b>%LOCALAPPDATA%\\TruckPartsManager</b> : la base <b>truckparts.db</b> (sur un seul PC), le dossier "
    "<b>Sauvegardes</b>, le dossier <b>Images</b> (logo, photos d'articles), le dossier <b>Journaux</b> (erreurs inattendues, à "
    "envoyer en cas de problème) et <b>connexion.json</b> (base locale ou serveur du magasin). En réseau, les données sont "
    "sur le PC serveur ; une sauvegarde reste un fichier .db qui s'ouvre sur un PC seul comme sur le serveur.",
    "Everything is in <b>%LOCALAPPDATA%\\TruckPartsManager</b>: the database <b>truckparts.db</b> (on a single PC), the "
    "<b>Sauvegardes</b> (backups) folder, the <b>Images</b> folder (logo, article photos), the <b>Journaux</b> folder (unexpected "
    "errors, to send if there is a problem) and <b>connexion.json</b> (local database or store server). On a network, the data "
    "is on the server PC; a backup is still a .db file that opens on a single PC as well as on the server.")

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
    ["Bon de commande client / Customer order", "BCC", "—", "—", "A4"],
    ["Facture d'acompte / Deposit invoice", "FAC", "—", "Crédit à la déduction / Credit when deducted", "A4"],
    ["Facture rectificative / Corrective invoice", "FA", "Comme l'originale / As the original", "Remplace l'originale / Replaces the original", "A4"],
    ["Certificat de garantie / Warranty certificate", "GR", "—", "—", "A4"],
    ["Lettre de relance / Payment reminder", "—", "—", "—", "A4"],
    ["Bon de commande fournisseur / Purchase order", "BCF", "—", "—", "A4"],
    ["Bon de réception / Reception note", "BR", "Entre / In", "Dette fournisseur / Supplier debt", "A4"],
    ["Facture fournisseur / Supplier invoice", "FF", "Entre si directe / In if direct", "Dette si directe / Debt if direct", "—"],
    ["Retour fournisseur / Supplier return", "BRF", "Sort / Out", "Le fournisseur doit / Supplier owes", "A4"],
    ["Bon de sortie / Stock exit", "BS", "Sort / Out", "—", "A4"],
    ["Inventaire / Stock count", "INV", "Écarts / Differences", "—", "A4"],
    ["Bon de transfert / Transfer slip", "BT", "Déplacé / Moved", "—", "A4"],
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
    ("Commandes, réceptions, factures et retours fournisseurs", "Supplier orders, receptions, invoices and returns", "✓", ""),
    ("Payer les fournisseurs", "Pay suppliers", "✓", ""),
    ("Faire des bons de sortie", "Make stock exits", "✓", ""),
    ("Inventaires et transferts", "Stock counts and transfers", "✓", ""),
    ("Consulter les rapports", "View reports", "✓", ""),
]
MAGASINIER = {"Ajuster le stock", "Créer / modifier articles, familles, marques, emplacements", "Créer / modifier clients et fournisseurs",
              "Commandes, réceptions, factures et retours fournisseurs", "Inventaires et transferts"}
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
    ["Frais d'approche", "Landed costs", "Transport, douane… ajoutés au coût / Transport, customs… added to cost"],
    ["Coût de revient", "Landed cost", "Prix d'achat + frais d'approche / Purchase price + landed costs"],
    ["Acompte", "Deposit / advance", "Avance payée sur une commande / Advance paid on an order"],
    ["Mise en demeure", "Formal notice", "Dernière lettre de relance / Last reminder letter"],
    ["Stock dormant", "Dead stock", "Pièces qui ne se vendent plus / Parts that no longer sell"],
    ["Dépôt", "Depot / warehouse", "Lieu qui a son propre stock / Place with its own stock"],
    ["Poste, serveur", "Workstation, server", "PC du magasin ; celui qui garde la base / Store PC; the one holding the data"],
], [0.27, 0.27, 0.46], gras_premiere=True)

chapitre("E", "Annexe — Ce qui arrive ensuite", "Appendix — What comes next")
deux_colonnes(
    "Les étapes 0 à 7, les catalogues fournisseurs et la copie hors du magasin et l'arabe sont construits. La suite, c'est la <b>mise en service</b> dans le "
    "magasin (voir Paramètres › Mise en service) puis, au choix du gérant, d'autres options :",
    "Stages 0 to 7, supplier catalogues and the off-site copy and Arabic are built. Next comes <b>going live</b> in the store (see Paramètres › Mise en "
    "service), then, as the manager chooses, other options:")
tableau(["Option", "Contenu", "Content"], [
    ["TecDoc", "Catalogue TecDoc des équivalences (avec une licence) ; les catalogues Excel des fournisseurs sont déjà là",
     "TecDoc cross-reference catalogue (with a licence); suppliers' Excel catalogues are already there"],
    ["SMS / WhatsApp", "Relances et avis de commande arrivée envoyés par message", "Reminders and order-arrived notices sent by message"],
    ["Atelier / Workshop", "Ordres de réparation, main-d'œuvre, pièces posées", "Repair orders, labour, fitted parts"],
    ["Mobile", "Consulter le stock depuis un téléphone dans le magasin", "Look up stock from a phone in the store"],
], [0.2, 0.4, 0.4])
encadre("Ce catalogue est mis à jour à chaque étape. Pour toute remarque, notez la page et la fonction concernée.",
        "This catalogue is updated at each stage. For any remark, note the page and the function concerned.", ORANGE_DOUX)

# ---------------------------------------------------------------- construction
livre = Livre(SORTIE)
livre.multiBuild(histoire)
print(SORTIE)
