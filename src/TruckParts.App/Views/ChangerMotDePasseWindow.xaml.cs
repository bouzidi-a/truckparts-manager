using System.Windows;
using TruckParts.App.ViewModels;

namespace TruckParts.App.Views;

public partial class ChangerMotDePasseWindow : Window
{
    public ChangerMotDePasseWindow(ChangerMotDePasseViewModel vm)
    {
        InitializeComponent();
        DataContext = vm;
        if (vm.Obligatoire) BoutonAnnuler.Content = "Se déconnecter";
        ChampAncien.PasswordChanged += (_, _) => vm.Ancien = ChampAncien.Password;
        ChampNouveau.PasswordChanged += (_, _) => vm.Nouveau = ChampNouveau.Password;
        ChampConfirmation.PasswordChanged += (_, _) => vm.Confirmation = ChampConfirmation.Password;
        vm.Terminee += (_, _) =>
        {
            DialogResult = true;
            if (!vm.Obligatoire) Infrastructure.Dialogues.Info("Votre mot de passe a été changé.");
        };
    }
}
