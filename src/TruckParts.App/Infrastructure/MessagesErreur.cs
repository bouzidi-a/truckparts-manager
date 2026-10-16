using Microsoft.EntityFrameworkCore;
using Npgsql;
using TruckParts.Data;

namespace TruckParts.App.Infrastructure;

/// <summary>Message affiché pour une erreur inattendue ; les cas du travail à plusieurs postes sont expliqués en français.</summary>
public static class MessagesErreur
{
    public static string Pour(Exception ex) => ex switch
    {
        DbUpdateConcurrencyException =>
            "Un autre poste vient de modifier les mêmes données (stock, document, numéro). Rien n'a été enregistré : actualisez puis recommencez.",
        NpgsqlException or TimeoutException or DbUpdateException { InnerException: NpgsqlException } =>
            $"Problème avec le serveur du magasin : {ConnexionBase.Expliquer(ex)} Rien n'a été enregistré ; réessayez dans un instant.",
        _ => $"Erreur : {ex.Message}",
    };
}
