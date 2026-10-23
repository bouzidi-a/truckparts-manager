# 18 — Design and user experience (option after Stage 7)

The goal: the app should feel like a current product, not an old desktop program, while staying fast with the
keyboard at the counter. Everything below works in light and dark themes and in Arabic (right to left).

## What the user sees

- **Left menu** (dark in both themes): the open screen is highlighted (accent bar, bold label). **Ctrl+B** or the
  ☰ button reduces it to icons; the choice is kept per PC. Hovering a menu item shows its title and description.
  The user block at the bottom opens a small menu: change password, light / dark theme, French / Arabic, log out.
- **Top bar**: a search field that opens the **palette**, the **Nouvelle vente (F2)** button (for users allowed to
  sell), theme and language buttons.
- **Open screens** are shown as tabs above the work area; switching tabs fades the screen in. A dot on a tab means
  it is loading.
- **Palette (Ctrl+K)**, from any screen:
  - type a code, an OE or equivalent reference, a barcode or words of the designation: matching **parts** appear with
    their stock (green, orange under the minimum, red when out of stock) and their retail price;
  - matching **screens** and **actions** (theme, language, reduce the menu, change password, log out, close the tab);
  - **↑ ↓** to choose, **Enter** opens (the part's card, the screen, the action), **Ctrl+Enter** adds the part to the
    counter sale (opened if needed), **Esc** closes; "Voir tous les articles pour « … »" opens the article list.
- **Notifications**: success messages of a screen ("Article enregistré.", automatic backup…) appear a few seconds in
  the bottom corner; errors stay inside the screen, next to what they are about. In separate windows (database
  settings, first start…) messages stay in the window.
- **Dialogs** (confirmations, errors) use the app's colours (dark theme and Arabic included) instead of the Windows
  message box. Enter = main button, Esc = No / close.
- **Dashboard**: date and greeting, quick actions (new sale, articles, clients, collect from a client, receive a
  delivery — shown according to the user's rights), figure cards with coloured icons, the 14-day chart with today in
  the accent colour and the period total, cheques, backups and keyboard shortcuts.
- **Login window**: brand panel on the left (with the logo), form on the right.
- **Logo** (`src/TruckParts.App/Images/logo.png`, `app.ico` with 10 sizes from 16 to 256 px): white truck, amber gear for
  the parts, blue tile. Regenerate with `python docs/logo/generer_logo.py`. It is the program icon and every window's
  icon (`FenetreStyle`).
- **Choose, then confirm** (no window opens by surprise):
  - **Articles**: Enter (or a scan) chooses the first article and ↑ ↓ change the choice, without leaving the search
    box; the « Article choisi » panel shows its stock, price, location and references. **Ctrl+O**, a double-click or
    « Modifier la fiche » opens the card; **Ctrl+Enter** or « Ajouter à la vente » adds it to the counter sale.
  - **Counter sale**: the matching parts appear **while typing** (after a short pause) with the closest one chosen
    (exact code, OE reference or barcode first); ↑ ↓ or a click change it; **Enter adds the chosen part**. After a fast
    scan, the first Enter shows the part and the second adds it. « 3*F1 » keeps the quantity until then. A new text
    clears the choice, so Enter never adds a part from an older search.
  - **Search words** also find the family, the brand, a compatible truck and the location (« A19 », « A-19 », « A3 »
    for `A-03`), combined in any order (« plaquette man a19 »).
  - **OE reference first**: in the article list, the counter sale and the palette, the OE reference comes before the
    store code (the code stays the store's own unique number for each article).
  - **Palette**: Enter on a part shows it chosen in the article list (no card); Ctrl+Enter adds it to the sale.
- **Text**: Segoe UI 14, darker colours, bold titles, labels, buttons and table headers; the chosen table row has an
  accent bar and bold text. Numbers use a non-breaking thousands space (« 4 200,00 »), so they stay whole in Arabic.
- **Fields and tables**: search fields show an icon and a grey hint; tables have no vertical lines, a hover colour
  and a message in the middle when they are empty (e.g. "La vente est vide : scannez un code-barres…").

## How it is built (for developers)

- **Tokens**: `Themes/Clair.xaml` and `Themes/Sombre.xaml` hold the same keys (`B.Fond`, `B.Surface`, `B.Texte…`,
  `B.Accent…`, `B.Danger/Succes/Avertissement` with `…Doux` and `…Bordure`, `B.Halo` for the focus ring, `B.Menu…` for
  the left menu, `B.Superposition` behind the palette). `ThemeService` swaps the first merged dictionary; always use
  `DynamicResource` for colours.
- **Styles**: `Themes/Styles.xaml` — fonts (`Police.Texte`, `Police.Titres`: Segoe UI Variable, falling back to Segoe
  UI), text styles (`Titre`, `SousTitre`, `Secondaire`, `Etiquette`, `Chiffre`), `Carte`, `PuceIcone`, banners,
  `Pastille`, `Touche` (a keyboard key), buttons (`BoutonPrincipal`, `BoutonDanger`, `BoutonDiscret`, `BoutonIcone`),
  and implicit styles for every common control. Floating surfaces put their shadow on a separate background border so
  text stays sharp.
- **Converters** moved from `App.xaml` to `Themes/Convertisseurs.xaml` (also used by the off-screen render harness);
  `Egal` compares values (used for the highlighted menu item).
- **Attached properties** (`Infrastructure/Interface.cs`): `infra:Interface.Indice` (grey hint in an empty TextBox),
  `infra:Interface.Icone` (leading icon), `infra:Interface.TexteVide` (empty-table text; empty string = none). They are
  translated like other texts and the translation test reads them too.
- **Palette**: `PaletteViewModel` (search with a short delay, cancels the previous one, uses `ArticleService`);
  `AjouterArticleVenteMessage` adds a part to the counter sale once it is ready.
- **Notifications**: `ShellViewModel.Notifier(texte, erreur)`; each tab gets `MessageEnNotification = true`, and the
  `BandeauMessage` style then hides success messages (they become notifications).
- **Dialogs**: `Dialogues.Info / Erreur / Confirmer` build a themed window in code.
- The translation test (`Tous_les_textes_des_vues_sont_traduits`) never matched anything before this option (a `\b`
  in a normal C# string is a backspace); it now uses a verbatim string and fails if it reads fewer than 1 000 texts.
