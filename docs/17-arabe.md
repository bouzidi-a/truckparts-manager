# 17 — Arabic (option after Stage 7)

Two parts: **printed documents** in French and Arabic, and the **interface in Arabic**, chosen by each user. The
wording follows Algerian commercial usage (فاتورة، وصل تسليم، فاتورة تقديرية، تسبيق، دينار جزائري، سنتيم…).

## 1. Bilingual documents

- **Paramètres › Société › En arabe**: store name, activity and address in Arabic.
- **Modèles de documents › Nouveau modèle (galerie) › Bilingue** (every document type): the Classique layout with
  - a band under the header with the Arabic name, activity and address (right to left);
  - the title « FACTURE — فاتورة »;
  - column headers on two lines (Désignation / التعيين, Qté / الكمية, Prix unit. / سعر الوحدة, Montant / المبلغ…);
  - totals, client and references blocks, signatures in both languages;
  - the amount in words in French **and** in Arabic: « أوقفت هذه الفاتورة عند مبلغ: خمسة وعشرون ألفا وثلاثمائة دينار جزائري ».
- New variables for any template: `{magasin.nom_ar}`, `{magasin.activite_ar}`, `{magasin.adresse_ar}`,
  `{document.titre_ar}`, `{total.lettres_ar}`, `{phrase.lettres_ar}`. Any text element can be written right to left
  (« Écrire de droite à gauche »).
- The amount in words handles the Arabic forms of thousands, millions and billions (ألف، ألفان، ثلاثة آلاف، أحد عشر
  ألفا، مائة ألف; مليون، ملايين…), « دينار جزائري واحد », « ديناران جزائريان » and centimes (« وخمسون سنتيم »).
- 80 mm tickets stay in French; Arabic lines can be added in the ticket header text.

## 2. Interface in Arabic

- Each user chooses: the **ع / FR** button in the top bar switches the language at once (the window is rebuilt, the
  session is kept). The choice is saved on the user's account; the login window uses the last language of the PC.
- In Arabic the windows are **right to left** (menu on the right, columns from right to left) and all the texts
  written in the screens are translated: menu, titles, labels, buttons, tabs, column headers, tooltips, and the fixed
  messages and questions.
- Not translated: what is typed (articles, clients…), the printed pages and their previews (they keep their own
  layout), and some messages built with values (e.g. « 3 ligne(s) importée(s) ») which stay in French.
- **Correcting a word in the store**: create `traductions_ar.txt` in the data folder
  (`%LOCALAPPDATA%\TruckPartsManager`) with lines `texte français → النص العربي`; they replace the delivered
  translation at the next start, without rebuilding.

## How it works (for developers)

- `src/TruckParts.Domain/Traductions/ar.txt` (embedded): one line per French text, `français → arabe`, `\n` for a
  line break. `Traductions.EnArabe(texte)`.
- `Traduction` (App): `Activer(langue)`; for Arabic, each window is set right to left and, after each layout pass
  (batched at background priority), its visual and logical trees are walked once: unbound `TextBlock.Text` / `Run.Text`,
  `ContentControl.Content`, headers, `DataGrid` column headers and tooltips are replaced by their translation.
  Elements marked `Traduction.Ignorer` (printed page canvas, document viewers, template editor surface) are skipped and
  stay left to right. Code-built texts use `Traduction.T(...)` (module titles, messages, dialogs, a few labels).
- `Utilisateur.Langue` (`fr` / `ar`), migrations in both projects.
- Tests: **every literal text of every view must have a translation** (`Tous_les_textes_des_vues_sont_traduits` lists
  the missing ones), no French key twice, the Arabic amount in words (26 cases) and a composed bilingual invoice.
  So a new screen needs its lines in `ar.txt`.
