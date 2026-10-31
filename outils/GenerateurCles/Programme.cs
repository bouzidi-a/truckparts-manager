using System.Security.Cryptography;
using System.Text;
using TruckParts.Domain;

namespace TruckParts.GenerateurCles;

/// <summary>
/// Le client envoie le code de son PC ; ce programme en fait la clé d'activation, signée par la clé secrète
/// (cle-secrete.pem, à côté du programme). Chaque clé faite est notée dans cles-donnees.csv (date, client, code, clé).
/// </summary>
internal static class Programme
{
    public static string Dossier => AppContext.BaseDirectory;
    public static string CheminCleSecrete => Path.Combine(Dossier, "cle-secrete.pem");
    public static string CheminRegistre => Path.Combine(Dossier, "cles-donnees.csv");

    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        if (!File.Exists(CheminCleSecrete))
        {
            MessageBox.Show($"La clé secrète est introuvable :\n{CheminCleSecrete}\n\nPosez « cle-secrete.pem » à côté de ce programme (votre copie de sécurité).",
                "Générateur de clés", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        using var cle = ECDsa.Create();
        cle.ImportFromPem(File.ReadAllText(CheminCleSecrete));
        Application.Run(new Fenetre(cle));
    }
}

internal sealed class Fenetre : Form
{
    private readonly ECDsa _cleSecrete;
    private readonly TextBox _client = new() { Dock = DockStyle.Top };
    private readonly TextBox _code = new() { Dock = DockStyle.Top, Font = new Font("Consolas", 16f, FontStyle.Bold), CharacterCasing = CharacterCasing.Upper };
    private readonly TextBox _resultat = new() { Dock = DockStyle.Top, Height = 74, Multiline = true, ReadOnly = true, Font = new Font("Consolas", 11f), BackColor = Color.White };
    private readonly Button _generer = new() { Text = "Générer la clé", AutoSize = true, MinimumSize = new Size(150, 34), BackColor = Color.FromArgb(37, 99, 235), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
    private readonly Button _copierCle = new() { Text = "Copier la clé", AutoSize = true, MinimumSize = new Size(120, 34), Enabled = false };
    private readonly Button _copierMessage = new() { Text = "Copier le message pour le client", AutoSize = true, MinimumSize = new Size(120, 34), Enabled = false };
    private readonly ListView _historique = new() { Dock = DockStyle.Fill, View = View.Details, FullRowSelect = true, GridLines = true };
    private string _message = "";

    public Fenetre(ECDsa cleSecrete)
    {
        _cleSecrete = cleSecrete;
        Text = "Générateur de clés — TruckParts Manager (PRIVÉ : ne jamais donner ce dossier)";
        Font = new Font("Segoe UI", 10f);
        ClientSize = new Size(760, 600);
        MinimumSize = new Size(640, 480);
        StartPosition = FormStartPosition.CenterScreen;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        var haut = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 1, Padding = new Padding(20, 16, 20, 8) };
        haut.Controls.Add(Etiquette("Client / magasin (pour votre registre)"));
        haut.Controls.Add(_client);
        haut.Controls.Add(Etiquette("Code du PC envoyé par le client (ex. ABCDE-FGHJK-MNPQR)"));
        haut.Controls.Add(_code);
        var boutons = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 10, 0, 6) };
        boutons.Controls.AddRange([_generer, _copierCle, _copierMessage]);
        haut.Controls.Add(boutons);
        haut.Controls.Add(Etiquette("Clé d'activation de ce PC"));
        haut.Controls.Add(_resultat);
        haut.Controls.Add(Etiquette("Clés déjà faites (cles-donnees.csv)"));
        foreach (var (titre, largeur) in new[] { ("Date", 130), ("Client", 200), ("Code du PC", 180), ("Clé", 400) })
            _historique.Columns.Add(titre, largeur);

        var bas = new Panel { Dock = DockStyle.Fill, Padding = new Padding(20, 0, 20, 16) };
        bas.Controls.Add(_historique);
        Controls.Add(bas);
        Controls.Add(haut);

        _generer.FlatAppearance.BorderSize = 0;
        AcceptButton = _generer;
        _generer.Click += (_, _) => Generer();
        _copierCle.Click += (_, _) => Clipboard.SetText(_resultat.Text);
        _copierMessage.Click += (_, _) => Clipboard.SetText(_message);
        ChargerHistorique();
    }

    private static Label Etiquette(string texte) => new() { Text = texte, AutoSize = true, Margin = new Padding(0, 8, 0, 3), ForeColor = Color.FromArgb(71, 85, 105) };

    private void Generer()
    {
        var code = Licence.Normaliser(_code.Text);
        var segments = code.Length / Licence.TailleSegment;
        if (code.Length == 0 || code.Length % Licence.TailleSegment != 0)
        {
            MessageBox.Show(this, "Le code du PC a 15 caractères (3 groupes de 5). Vérifiez-le avec le client : demandez-lui de cliquer sur « Copier » et de vous le renvoyer.",
                Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var codeGroupe = string.Join("-", Enumerable.Range(0, segments).Select(i => code.Substring(i * Licence.TailleSegment, Licence.TailleSegment)));

        // Ce code a-t-il déjà servi ? (même client = renvoyer sa clé ; autre client = prévenir avant d'en refaire une)
        if (ChercherCode(code) is { } deja)
        {
            if (string.Equals(deja.Client, _client.Text.Trim(), StringComparison.OrdinalIgnoreCase) || string.IsNullOrWhiteSpace(_client.Text))
            {
                MessageBox.Show(this, $"Ce PC a déjà sa clé (faite le {deja.Date} pour « {deja.Client} »). La voici de nouveau, à renvoyer au client — pas besoin d'en refaire une.",
                    Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                Afficher(codeGroupe, deja.Cle);
                return;
            }
            if (MessageBox.Show(this, $"ATTENTION : ce code de PC a déjà été utilisé le {deja.Date} pour « {deja.Client} ».\n\n"
                    + $"Si c'est le même PC, il s'agit peut-être d'une copie du programme. Faire quand même une clé pour « {_client.Text.Trim()} » ?",
                    Text, MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
        }

        var cle = Licence.Signer(codeGroupe, _cleSecrete);
        if (!Licence.Verifier(codeGroupe, cle))
        {
            MessageBox.Show(this, "La clé secrète ne correspond pas à la clé publique du programme : cette clé ne serait pas acceptée.", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        Afficher(codeGroupe, cle);

        var client = _client.Text.Trim().Replace(";", ",");
        var ligne = $"{DateTime.Now:yyyy-MM-dd HH:mm};{client};{codeGroupe};{cle}";
        if (!File.Exists(Programme.CheminRegistre))
            File.WriteAllText(Programme.CheminRegistre, "Date;Client;Code du PC;Clé" + Environment.NewLine, new UTF8Encoding(true));
        File.AppendAllText(Programme.CheminRegistre, ligne + Environment.NewLine, Encoding.UTF8);
        _historique.Items.Insert(0, new ListViewItem(ligne.Split(';')));
    }

    private void Afficher(string codeGroupe, string cle)
    {
        _resultat.Text = cle;
        _message = $"TruckParts Manager — clé d'activation du PC {codeGroupe} :\r\n{cle}";
        _copierCle.Enabled = _copierMessage.Enabled = true;
    }

    /// <summary>Dernière ligne du registre dont le code (sans tirets) est le même, ou null.</summary>
    private static (string Date, string Client, string Cle)? ChercherCode(string codeNormalise)
    {
        if (!File.Exists(Programme.CheminRegistre)) return null;
        foreach (var ligne in File.ReadAllLines(Programme.CheminRegistre).Skip(1).Reverse())
            if (ligne.Split(';') is { Length: 4 } c && Licence.Normaliser(c[2]) == codeNormalise)
                return (c[0], c[1], c[3]);
        return null;
    }

    private void ChargerHistorique()
    {
        if (!File.Exists(Programme.CheminRegistre)) return;
        foreach (var ligne in File.ReadAllLines(Programme.CheminRegistre).Skip(1).Reverse())
            if (ligne.Split(';') is { Length: 4 } champs) _historique.Items.Add(new ListViewItem(champs));
    }
}
