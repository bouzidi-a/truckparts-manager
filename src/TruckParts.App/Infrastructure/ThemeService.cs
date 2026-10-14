using System.Windows;
using TruckParts.Domain.Parametres;
using TruckParts.Services;

namespace TruckParts.App.Infrastructure;

/// <summary>Bascule entre le thème clair et le thème sombre ; le choix est retenu pour ce poste.</summary>
public sealed class ThemeService(ParametresService parametres)
{
    public const string Clair = "Clair";
    public const string Sombre = "Sombre";

    public string Actuel { get; private set; } = Clair;
    public bool EstSombre => Actuel == Sombre;

    public async Task ChargerPreferenceAsync()
    {
        var prefere = await parametres.LirePreferenceAsync(ClesParametres.Theme(AuditService.Poste));
        Appliquer(prefere == Sombre ? Sombre : Clair);
    }

    public async Task BasculerAsync()
    {
        Appliquer(EstSombre ? Clair : Sombre);
        await parametres.EnregistrerPreferenceAsync(ClesParametres.Theme(AuditService.Poste), Actuel);
    }

    private void Appliquer(string theme)
    {
        var dictionnaires = Application.Current.Resources.MergedDictionaries;
        dictionnaires[0] = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/TruckParts.App;component/Themes/{theme}.xaml"),
        };
        Actuel = theme;
    }
}
