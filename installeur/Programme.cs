using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace TruckParts.Installeur;

/// <summary>
/// Installation de TruckParts Manager pour l'utilisateur Windows (sans droits administrateur) :
/// le programme dans %LOCALAPPDATA%\Programs\TruckParts Manager, raccourcis (menu Démarrer, Bureau) et l'entrée
/// « Applications installées » de Windows. Les données du magasin (%LOCALAPPDATA%\TruckPartsManager) ne sont jamais
/// touchées : une mise à jour ou une désinstallation les garde.
///
/// Options : /silencieux (sans fenêtre), /dossier="C:\…", /sansbureau, /desinstaller.
/// Sans programme intégré (désinstalleur copié dans le dossier d'installation), il désinstalle.
/// </summary>
internal static class Programme
{
    public const string Produit = "TruckParts Manager";
    public const string NomExe = "TruckParts Manager.exe";
    public const string NomDesinstalleur = "Desinstaller.exe";
    private const string CleDesinstallation = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\TruckPartsManager";

    public static string Version
    {
        get
        {
            var v = Assembly.GetExecutingAssembly().GetName().Version;
            return v is null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    public static string DossierParDefaut =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", Produit);

    public static string DossierDonnees =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TruckPartsManager");

    private static string RaccourciMenu => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), Produit + ".lnk");
    private static string RaccourciBureau => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Produit + ".lnk");

    [STAThread]
    private static int Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var silencieux = args.Any(a => Option(a, "silencieux"));
        var dossier = args.Where(a => a.StartsWith("/dossier=", StringComparison.OrdinalIgnoreCase))
            .Select(a => a.Substring("/dossier=".Length).Trim('"')).FirstOrDefault();
        var bureau = !args.Any(a => Option(a, "sansbureau"));
        try
        {
            if (args.Any(a => Option(a, "desinstaller")) || !ContientProgramme())
                return Desinstaller(silencieux) ? 0 : 1;

            if (!Environment.Is64BitOperatingSystem)
            {
                Message(silencieux, "TruckParts Manager demande Windows 10 ou 11 en 64 bits.", MessageBoxIcon.Error);
                return 1;
            }
            if (silencieux)
            {
                if (ProgrammeOuvert()) return 2;
                Installer(dossier ?? DossierInstalle() ?? DossierParDefaut, bureau, null);
                return 0;
            }
            Application.Run(new FenetreInstallation(dossier ?? DossierInstalle() ?? DossierParDefaut, VersionInstallee()));
            return 0;
        }
        catch (Exception ex)
        {
            Message(silencieux, "L'opération n'a pas abouti :\n\n" + ex.Message, MessageBoxIcon.Error);
            return 1;
        }
    }

    private static bool Option(string arg, string nom) =>
        string.Equals(arg.TrimStart('/', '-'), nom, StringComparison.OrdinalIgnoreCase);

    private static void Message(bool silencieux, string texte, MessageBoxIcon icone)
    {
        if (!silencieux) MessageBox.Show(texte, Produit, MessageBoxButtons.OK, icone);
    }

    private static bool ContientProgramme() =>
        Assembly.GetExecutingAssembly().GetManifestResourceInfo("TruckParts.exe.gz") is not null;

    public static string? DossierInstalle()
    {
        using var cle = Registry.CurrentUser.OpenSubKey(CleDesinstallation);
        var dossier = cle?.GetValue("InstallLocation") as string;
        return string.IsNullOrEmpty(dossier) ? null : dossier;
    }

    public static string? VersionInstallee()
    {
        using var cle = Registry.CurrentUser.OpenSubKey(CleDesinstallation);
        return cle?.GetValue("DisplayVersion") as string;
    }

    /// <summary>TruckParts Manager en marche (la version installée ou celle du développement) : il faut le fermer avant.</summary>
    public static bool ProgrammeOuvert() =>
        new[] { "TruckParts Manager", "TruckParts.App" }.Any(n => Process.GetProcessesByName(n).Length > 0);

    // ---------------------------------------------------------------- installation

    /// <summary>Copie le programme, crée les raccourcis et l'entrée de désinstallation. Progression de 0 à 100.</summary>
    public static void Installer(string dossier, bool raccourciBureau, Action<int, string>? progression)
    {
        progression?.Invoke(0, "Préparation du dossier…");
        Directory.CreateDirectory(dossier);
        var exe = Path.Combine(dossier, NomExe);
        var temporaire = exe + ".nouveau";

        progression?.Invoke(2, "Copie de TruckParts Manager…");
        var assembly = Assembly.GetExecutingAssembly();
        using (var source = assembly.GetManifestResourceStream("TruckParts.exe.gz")!)
        using (var gzip = new GZipStream(source, CompressionMode.Decompress))
        using (var cible = File.Create(temporaire))
        {
            var tampon = new byte[1 << 20];
            int lus;
            var dernier = -1;
            while ((lus = gzip.Read(tampon, 0, tampon.Length)) > 0)
            {
                cible.Write(tampon, 0, lus);
                var pct = 2 + (int)(88 * source.Position / Math.Max(1, source.Length));
                if (pct != dernier) progression?.Invoke(dernier = pct, "Copie de TruckParts Manager…");
            }
        }
        if (File.Exists(exe)) File.Delete(exe);
        File.Move(temporaire, exe);

        progression?.Invoke(92, "Désinstalleur…");
        var desinstalleur = Path.Combine(dossier, NomDesinstalleur);
        using (var source = assembly.GetManifestResourceStream("Desinstaller.exe")!)
        using (var cible = File.Create(desinstalleur))
            source.CopyTo(cible);

        progression?.Invoke(95, "Raccourcis…");
        CreerRaccourci(RaccourciMenu, exe, dossier);
        if (raccourciBureau) CreerRaccourci(RaccourciBureau, exe, dossier);

        progression?.Invoke(98, "Inscription dans Windows…");
        using (var cle = Registry.CurrentUser.CreateSubKey(CleDesinstallation))
        {
            cle.SetValue("DisplayName", Produit);
            cle.SetValue("DisplayVersion", Version);
            cle.SetValue("Publisher", Produit);
            cle.SetValue("DisplayIcon", exe + ",0");
            cle.SetValue("InstallLocation", dossier);
            cle.SetValue("UninstallString", $"\"{desinstalleur}\" /desinstaller");
            cle.SetValue("QuietUninstallString", $"\"{desinstalleur}\" /desinstaller /silencieux");
            cle.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
            cle.SetValue("EstimatedSize", (int)(new FileInfo(exe).Length / 1024), RegistryValueKind.DWord);
            cle.SetValue("NoModify", 1, RegistryValueKind.DWord);
            cle.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        }
        progression?.Invoke(100, "Installation terminée.");
    }

    private static void CreerRaccourci(string chemin, string cible, string dossier)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(chemin)!);
        var lien = Raccourci(chemin);
        var type = lien.GetType();
        type.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lien, [cible]);
        type.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lien, [dossier]);
        type.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lien, [cible + ",0"]);
        type.InvokeMember("Description", BindingFlags.SetProperty, null, lien, ["Gestion du magasin de pièces poids lourds"]);
        type.InvokeMember("Save", BindingFlags.InvokeMethod, null, lien, null);
    }

    /// <summary>Raccourci Windows (.lnk) lu ou créé par WScript.Shell.</summary>
    private static object Raccourci(string chemin)
    {
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        return shell.GetType().InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, [chemin])!;
    }

    private static string CibleRaccourci(string chemin)
    {
        var lien = Raccourci(chemin);
        return lien.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, lien, null) as string ?? "";
    }

    // ---------------------------------------------------------------- désinstallation

    private static bool Desinstaller(bool silencieux)
    {
        var dossier = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
        var exe = Path.Combine(dossier, NomExe);
        if (!File.Exists(exe))
        {
            Message(silencieux, "TruckParts Manager n'est pas installé dans ce dossier.", MessageBoxIcon.Information);
            return false;
        }
        if (!silencieux && MessageBox.Show(
                "Désinstaller TruckParts Manager ?\n\nLes données du magasin (base, sauvegardes, modèles de factures) ne sont pas effacées : "
                + $"elles restent dans\n{DossierDonnees}\net seront reprises si vous réinstallez.",
                Produit, MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            return false;
        while (ProgrammeOuvert())
        {
            if (silencieux) return false;
            if (MessageBox.Show("Fermez d'abord TruckParts Manager, puis cliquez sur Réessayer.", Produit,
                    MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry)
                return false;
        }

        File.Delete(exe);
        foreach (var lien in new[] { RaccourciMenu, RaccourciBureau })
        {
            // Seulement les raccourcis de cette installation (pas un raccourci du même nom vers une autre copie).
            if (File.Exists(lien) && MemeDossier(Path.GetDirectoryName(CibleRaccourci(lien)) ?? "", dossier))
                File.Delete(lien);
        }
        using (var cle = Registry.CurrentUser.OpenSubKey(CleDesinstallation))
        {
            if (MemeDossier(cle?.GetValue("InstallLocation") as string ?? "", dossier))
                Registry.CurrentUser.DeleteSubKeyTree(CleDesinstallation, false);
        }

        // Le désinstalleur ne peut pas s'effacer lui-même pendant qu'il tourne : cmd le fait juste après.
        var moi = Assembly.GetExecutingAssembly().Location;
        Process.Start(new ProcessStartInfo("cmd.exe", $"/c ping 127.0.0.1 -n 3 > nul & del /f /q \"{moi}\" & rmdir \"{dossier}\"")
        {
            CreateNoWindow = true,
            UseShellExecute = false,
            WindowStyle = ProcessWindowStyle.Hidden,
        });
        Message(silencieux, "TruckParts Manager a été désinstallé.", MessageBoxIcon.Information);
        return true;
    }

    /// <summary>Même dossier, que Windows l'écrive en nom long (CLICK NED) ou court (CLICKN~1).</summary>
    private static bool MemeDossier(string a, string b) =>
        a.Length > 0 && string.Equals(CheminLong(a), CheminLong(b), StringComparison.OrdinalIgnoreCase);

    private static string CheminLong(string chemin)
    {
        var tampon = new StringBuilder(1024);
        var n = GetLongPathName(chemin, tampon, tampon.Capacity);
        return (n > 0 && n < tampon.Capacity ? tampon.ToString() : chemin).TrimEnd('\\');
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetLongPathName(string court, StringBuilder longChemin, int taille);

    public static Image? Logo()
    {
        var flux = Assembly.GetExecutingAssembly().GetManifestResourceStream("logo.png");
        return flux is null ? null : Image.FromStream(flux);
    }
}

/// <summary>Fenêtre d'installation : dossier, raccourci du Bureau, progression, puis « Lancer TruckParts Manager ».</summary>
internal sealed class FenetreInstallation : Form
{
    private static readonly Color Bleu = Color.FromArgb(37, 99, 235);
    private static readonly Color Gris = Color.FromArgb(100, 116, 139);

    private readonly TextBox _dossier = new() { Dock = DockStyle.Fill };
    private readonly Button _parcourir = new() { Text = "Parcourir…", AutoSize = true, Margin = new Padding(8, 0, 0, 0) };
    private readonly CheckBox _bureau = new() { Text = "Créer un raccourci sur le Bureau", Checked = true, AutoSize = true };
    private readonly CheckBox _lancer = new() { Text = "Lancer TruckParts Manager", Checked = true, AutoSize = true, Visible = false };
    private readonly ProgressBar _progression = new() { Dock = DockStyle.Top, Height = 18, Visible = false };
    private readonly Label _etat = new() { AutoSize = true, ForeColor = Gris, Margin = new Padding(0, 6, 0, 0) };
    private readonly Button _installer = new() { AutoSize = true, MinimumSize = new Size(130, 34), FlatStyle = FlatStyle.Flat, BackColor = Bleu, ForeColor = Color.White };
    private readonly Button _annuler = new() { Text = "Annuler", AutoSize = true, MinimumSize = new Size(100, 34), Margin = new Padding(8, 0, 0, 0) };
    private bool _termine;

    public FenetreInstallation(string dossier, string? versionInstallee)
    {
        Text = $"Installation — {Programme.Produit} {Programme.Version}";
        Font = new Font("Segoe UI", 9.75f);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(600, 400);
        BackColor = Color.White;
        Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);

        // En-tête : logo, nom, version
        var entete = new TableLayoutPanel { Dock = DockStyle.Top, Height = 104, ColumnCount = 2, Padding = new Padding(24, 18, 24, 12), BackColor = Color.FromArgb(15, 23, 42) };
        entete.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        entete.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        entete.Controls.Add(new PictureBox { Image = Programme.Logo(), SizeMode = PictureBoxSizeMode.Zoom, Size = new Size(68, 68), Margin = new Padding(0) }, 0, 0);
        var titres = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, Dock = DockStyle.Fill, WrapContents = false, Margin = new Padding(0, 4, 0, 0) };
        titres.Controls.Add(new Label { Text = Programme.Produit, AutoSize = true, ForeColor = Color.White, Font = new Font("Segoe UI Semibold", 17f) });
        titres.Controls.Add(new Label
        {
            Text = $"Version {Programme.Version} — gestion du magasin de pièces poids lourds",
            AutoSize = true,
            ForeColor = Color.FromArgb(203, 213, 225),
        });
        entete.Controls.Add(titres, 1, 0);

        // Corps
        var corps = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Padding = new Padding(24, 20, 24, 8) };
        var maj = versionInstallee is not null;
        corps.Controls.Add(new Label
        {
            Text = maj
                ? $"TruckParts Manager {versionInstallee} est déjà installé : il sera mis à jour en version {Programme.Version}. Les données du magasin sont gardées."
                : "TruckParts Manager va être installé sur ce PC. Aucun droit administrateur n'est demandé.",
            AutoSize = true,
            MaximumSize = new Size(550, 0),
            Margin = new Padding(0, 0, 0, 14),
        });
        corps.Controls.Add(new Label { Text = "Dossier d'installation", AutoSize = true, Font = new Font(Font, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4) });
        var ligneDossier = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
        ligneDossier.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        ligneDossier.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        ligneDossier.Controls.Add(_dossier, 0, 0);
        ligneDossier.Controls.Add(_parcourir, 1, 0);
        corps.Controls.Add(ligneDossier);
        corps.Controls.Add(_bureau);
        corps.Controls.Add(new Label
        {
            Text = $"Les données du magasin restent dans {Programme.DossierDonnees}.",
            AutoSize = true,
            MaximumSize = new Size(550, 0),
            ForeColor = Gris,
            Margin = new Padding(0, 8, 0, 14),
        });
        corps.Controls.Add(_progression);
        corps.Controls.Add(_etat);
        corps.Controls.Add(_lancer);

        // Boutons
        var bas = new FlowLayoutPanel { Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = 62, Padding = new Padding(24, 12, 24, 14), BackColor = Color.FromArgb(241, 245, 249) };
        bas.Controls.Add(_annuler);
        bas.Controls.Add(_installer);

        Controls.Add(corps);
        Controls.Add(bas);
        Controls.Add(entete);

        _dossier.Text = dossier;
        _installer.Text = maj ? "Mettre à jour" : "Installer";
        _installer.FlatAppearance.BorderSize = 0;
        AcceptButton = _installer;
        CancelButton = _annuler;
        ActiveControl = _installer;
        _parcourir.Click += (_, _) => Parcourir();
        _annuler.Click += (_, _) => Close();
        _installer.Click += async (_, _) => await Installer();
    }

    private void Parcourir()
    {
        using var choix = new FolderBrowserDialog { Description = "Dossier où installer TruckParts Manager", SelectedPath = _dossier.Text };
        if (choix.ShowDialog(this) == DialogResult.OK)
            _dossier.Text = choix.SelectedPath.EndsWith(Programme.Produit, StringComparison.OrdinalIgnoreCase)
                ? choix.SelectedPath
                : Path.Combine(choix.SelectedPath, Programme.Produit);
    }

    private async Task Installer()
    {
        if (_termine)
        {
            if (_lancer.Checked)
            {
                var exe = Path.Combine(_dossier.Text, Programme.NomExe);
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = _dossier.Text, UseShellExecute = true });
            }
            Close();
            return;
        }
        var dossier = _dossier.Text.Trim();
        if (dossier.Length == 0 || !Path.IsPathRooted(dossier))
        {
            MessageBox.Show(this, "Choisissez un dossier d'installation complet (par exemple C:\\TruckParts).", Programme.Produit, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        while (Programme.ProgrammeOuvert())
        {
            if (MessageBox.Show(this, "TruckParts Manager est ouvert. Fermez-le (après avoir terminé la vente en cours), puis cliquez sur Réessayer.",
                    Programme.Produit, MessageBoxButtons.RetryCancel, MessageBoxIcon.Warning) != DialogResult.Retry)
                return;
        }

        _installer.Enabled = _annuler.Enabled = _parcourir.Enabled = _dossier.Enabled = _bureau.Enabled = false;
        _progression.Visible = true;
        var bureau = _bureau.Checked;
        try
        {
            await Task.Run(() => Programme.Installer(dossier, bureau, (pct, texte) => BeginInvoke(new Action(() =>
            {
                _progression.Value = pct;
                _etat.Text = texte;
            }))));
        }
        catch (UnauthorizedAccessException)
        {
            Echec("Windows refuse d'écrire dans ce dossier. Gardez le dossier proposé, ou choisissez un dossier à vous (pas « Program Files »).");
            return;
        }
        catch (Exception ex)
        {
            Echec("L'installation n'a pas abouti :\n\n" + ex.Message);
            return;
        }

        _termine = true;
        _etat.Text = "TruckParts Manager est installé. Le raccourci est dans le menu Démarrer" + (bureau ? " et sur le Bureau." : ".");
        _etat.ForeColor = Color.FromArgb(22, 163, 74);
        _lancer.Visible = true;
        _installer.Text = "Terminer";
        _installer.Enabled = true;
        _installer.Focus();
    }

    private void Echec(string texte)
    {
        MessageBox.Show(this, texte, Programme.Produit, MessageBoxButtons.OK, MessageBoxIcon.Error);
        _progression.Visible = false;
        _etat.Text = "";
        _installer.Enabled = _annuler.Enabled = _parcourir.Enabled = _dossier.Enabled = _bureau.Enabled = true;
    }
}
