using System.Data;
using System.Data.Common;
using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage;

namespace TruckParts.Data;

public sealed record BilanCopie(int Tables, long Lignes);

/// <summary>
/// Copie toutes les données d'une base vers une autre, au même schéma (SQLite → PostgreSQL au passage en réseau,
/// PostgreSQL → fichier SQLite pour les sauvegardes, et l'inverse pour une restauration). Les identifiants sont gardés ;
/// la base cible est vidée avant. Lecture et écriture passent par les conversions d'EF Core (centimes, dates, énumérations)
/// de chaque côté, donc une valeur arrive exactement comme elle est partie.
/// </summary>
public static class CopieBase
{
    private const int LignesParLot = 200;

    public static async Task<BilanCopie> CopierAsync(TruckPartsDbContext source, TruckPartsDbContext cible, IProgress<string>? progres = null,
        CancellationToken annulation = default)
    {
        var tables = Ordonner(cible.Model);
        var connexionSource = source.Database.GetDbConnection();
        var connexionCible = cible.Database.GetDbConnection();
        await source.Database.OpenConnectionAsync(annulation);
        await cible.Database.OpenConnectionAsync(annulation);
        try
        {
            if (!cible.EstPostgres) await ExecuterAsync(connexionCible, null, "PRAGMA foreign_keys = OFF", annulation);
            await using var transaction = await connexionCible.BeginTransactionAsync(annulation);
            await ViderAsync(cible, connexionCible, transaction, tables, annulation);

            long total = 0;
            var reports = new List<(TableCopiee Table, object?[] Cle, IProperty Propriete, object Valeur)>();
            foreach (var table in tables)
            {
                progres?.Report($"Copie de {table.Nom}…");
                total += await CopierTableAsync(source, cible, connexionSource, connexionCible, transaction, table, reports, annulation);
            }

            // Liens vers une ligne copiée plus tard (un BL vers sa facture, par exemple) : posés une fois tout copié.
            foreach (var (table, cle, propriete, valeur) in reports)
            {
                await using var commande = connexionCible.CreateCommand();
                commande.Transaction = transaction;
                var colonne = Colonne(propriete, table);
                var mapping = (RelationalTypeMapping)propriete.GetRelationalTypeMapping();
                commande.Parameters.Add(mapping.CreateParameter(commande, "@v", valeur, true));
                var conditions = table.Cle.Select((k, i) =>
                {
                    var m = (RelationalTypeMapping)k.GetRelationalTypeMapping();
                    commande.Parameters.Add(m.CreateParameter(commande, $"@k{i}", cle[i], false));
                    return $"{Q(Colonne(k, table))} = @k{i}";
                });
                commande.CommandText = $"UPDATE {Q(table.Nom)} SET {Q(colonne)} = @v WHERE {string.Join(" AND ", conditions)}";
                await commande.ExecuteNonQueryAsync(annulation);
            }

            if (cible.EstPostgres) await RecalerIdentitesAsync(connexionCible, transaction, tables, annulation);
            await transaction.CommitAsync(annulation);
            progres?.Report($"{tables.Count} tables, {total} lignes copiées.");
            return new BilanCopie(tables.Count, total);
        }
        finally
        {
            if (!cible.EstPostgres) await ExecuterAsync(connexionCible, null, "PRAGMA foreign_keys = ON", CancellationToken.None);
            await source.Database.CloseConnectionAsync();
            await cible.Database.CloseConnectionAsync();
        }
    }

    /// <summary>Nombre de lignes par table (pour vérifier une copie, ou voir si une base est vide).</summary>
    public static async Task<Dictionary<string, long>> CompterAsync(TruckPartsDbContext db, CancellationToken annulation = default)
    {
        var connexion = db.Database.GetDbConnection();
        await db.Database.OpenConnectionAsync(annulation);
        try
        {
            var resultat = new Dictionary<string, long>();
            foreach (var table in Ordonner(db.Model))
            {
                await using var commande = connexion.CreateCommand();
                commande.CommandText = $"SELECT COUNT(*) FROM {Q(table.Nom)}";
                resultat[table.Nom] = Convert.ToInt64(await commande.ExecuteScalarAsync(annulation));
            }
            return resultat;
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }

    private sealed class TableCopiee(IEntityType type, string nom)
    {
        public IEntityType Type { get; } = type;
        public string Nom { get; } = nom;
        public StoreObjectIdentifier Objet { get; } = StoreObjectIdentifier.Table(nom, type.GetSchema());
        public IReadOnlyList<IProperty> Proprietes { get; } = type.GetProperties().ToList();
        public IReadOnlyList<IProperty> Cle { get; } = type.FindPrimaryKey()!.Properties;

        /// <summary>Clés étrangères posées après la copie (ligne liée copiée plus tard).</summary>
        public HashSet<IProperty> Reportees { get; } = [];
    }

    /// <summary>Tables dans l'ordre des liens : une table vient après celles qu'elle référence.</summary>
    private static List<TableCopiee> Ordonner(IModel model)
    {
        var restantes = model.GetEntityTypes().Where(t => t.GetTableName() is not null && !t.IsOwned())
            .Select(t => new TableCopiee(t, t.GetTableName()!)).ToList();
        var ordre = new List<TableCopiee>();
        var faites = new HashSet<IEntityType>();
        while (restantes.Count > 0)
        {
            var pretes = restantes.Where(t => t.Type.GetForeignKeys()
                    .Where(fk => fk.PrincipalEntityType != t.Type && !faites.Contains(fk.PrincipalEntityType))
                    .All(fk => fk.Properties.All(t.Reportees.Contains)))
                .ToList();
            if (pretes.Count == 0)
            {
                // Boucle entre tables : on reporte les liens facultatifs de la première qui en a.
                var table = restantes.First(t => t.Type.GetForeignKeys().Any(fk => !faites.Contains(fk.PrincipalEntityType) && fk.PrincipalEntityType != t.Type
                    && fk.Properties.All(p => p.IsNullable)));
                foreach (var fk in table.Type.GetForeignKeys().Where(fk => !faites.Contains(fk.PrincipalEntityType) && fk.PrincipalEntityType != table.Type))
                    foreach (var p in fk.Properties) table.Reportees.Add(p);
                continue;
            }
            foreach (var t in pretes)
            {
                // Lien d'une table vers elle-même (document → document d'origine) : toujours reporté.
                foreach (var fk in t.Type.GetForeignKeys().Where(fk => fk.PrincipalEntityType == t.Type))
                    foreach (var p in fk.Properties.Where(p => p.IsNullable && !t.Cle.Contains(p))) t.Reportees.Add(p);
                ordre.Add(t);
                faites.Add(t.Type);
                restantes.Remove(t);
            }
        }
        return ordre;
    }

    private static async Task ViderAsync(TruckPartsDbContext cible, DbConnection connexion, DbTransaction transaction, List<TableCopiee> tables, CancellationToken annulation)
    {
        if (cible.EstPostgres)
        {
            await ExecuterAsync(connexion, transaction, $"TRUNCATE {string.Join(", ", tables.Select(t => Q(t.Nom)))} RESTART IDENTITY CASCADE", annulation);
            return;
        }
        for (var i = tables.Count - 1; i >= 0; i--) await ExecuterAsync(connexion, transaction, $"DELETE FROM {Q(tables[i].Nom)}", annulation);
    }

    private static async Task<long> CopierTableAsync(TruckPartsDbContext source, TruckPartsDbContext cible, DbConnection connexionSource, DbConnection connexionCible,
        DbTransaction transaction, TableCopiee table, List<(TableCopiee, object?[], IProperty, object)> reports, CancellationToken annulation)
    {
        // Mêmes propriétés des deux côtés : on prend celles du modèle source pour lire, du modèle cible pour écrire.
        var typeSource = source.Model.FindEntityType(table.Type.Name)
            ?? throw new InvalidOperationException($"La table {table.Nom} n'existe pas dans la base source.");
        var lecture = table.Proprietes.Select(p => typeSource.FindProperty(p.Name)
            ?? throw new InvalidOperationException($"Colonne {p.Name} absente de la base source.")).ToList();
        var lecteurs = lecture.Select(p => Lecteur((RelationalTypeMapping)p.GetRelationalTypeMapping())).ToList();
        var colonnes = table.Proprietes.Select(p => Colonne(p, table)).ToList();
        var mappings = table.Proprietes.Select(p => (RelationalTypeMapping)p.GetRelationalTypeMapping()).ToList();
        var indexCle = table.Cle.Select(k => table.Proprietes.ToList().IndexOf(k)).ToArray();

        await using var selection = connexionSource.CreateCommand();
        selection.CommandText = $"SELECT {string.Join(", ", lecture.Select(p => Q(Colonne(p, typeSource))))} FROM {Q(table.Nom)} " +
                                $"ORDER BY {string.Join(", ", table.Cle.Select(k => Q(Colonne(typeSource.FindProperty(k.Name)!, typeSource))))}";
        await using var lecteur = await selection.ExecuteReaderAsync(annulation);

        long lignes = 0;
        var lot = new List<object?[]>(LignesParLot);
        while (await lecteur.ReadAsync(annulation))
        {
            var valeurs = new object?[lecture.Count];
            for (var i = 0; i < lecture.Count; i++)
            {
                if (await lecteur.IsDBNullAsync(i, annulation)) continue;
                var brute = lecteurs[i](lecteur, i);
                var modele = lecture[i].GetTypeMapping().Converter is { } c ? c.ConvertFromProvider(brute) : brute;
                if (table.Reportees.Contains(table.Proprietes[i]))
                {
                    if (modele is not null) reports.Add((table, indexCle.Select(k => valeurs[k] ?? ValeurCle(lecteur, k, lecture, lecteurs)).ToArray(), table.Proprietes[i], modele));
                    continue;
                }
                valeurs[i] = modele;
            }
            lot.Add(valeurs);
            if (lot.Count == LignesParLot)
            {
                await InsererAsync(connexionCible, transaction, table, colonnes, mappings, lot, annulation);
                lignes += lot.Count;
                lot.Clear();
            }
        }
        if (lot.Count > 0)
        {
            await InsererAsync(connexionCible, transaction, table, colonnes, mappings, lot, annulation);
            lignes += lot.Count;
        }
        return lignes;
    }

    private static object? ValeurCle(DbDataReader lecteur, int index, IReadOnlyList<IProperty> lecture, IReadOnlyList<Func<DbDataReader, int, object>> lecteurs)
    {
        var brute = lecteurs[index](lecteur, index);
        return lecture[index].GetTypeMapping().Converter is { } c ? c.ConvertFromProvider(brute) : brute;
    }

    private static async Task InsererAsync(DbConnection connexion, DbTransaction transaction, TableCopiee table, IReadOnlyList<string> colonnes,
        IReadOnlyList<RelationalTypeMapping> mappings, List<object?[]> lot, CancellationToken annulation)
    {
        var liste = string.Join(", ", colonnes.Select(Q));
        await using var commande = connexion.CreateCommand();
        commande.Transaction = transaction;
        var lignesSql = new List<string>(lot.Count);
        var n = 0;
        foreach (var valeurs in lot)
        {
            var noms = new string[colonnes.Count];
            for (var i = 0; i < colonnes.Count; i++)
            {
                noms[i] = $"@p{n++}";
                // CreateParameter applique lui-même la conversion d'EF (valeur du modèle → valeur en base).
                commande.Parameters.Add(mappings[i].CreateParameter(commande, noms[i], valeurs[i], true));
            }
            lignesSql.Add($"({string.Join(", ", noms)})");
        }
        commande.CommandText = $"INSERT INTO {Q(table.Nom)} ({liste}) VALUES {string.Join(", ", lignesSql)}";
        await commande.ExecuteNonQueryAsync(annulation);
    }

    /// <summary>PostgreSQL : les compteurs d'identifiants repartent après le plus grand identifiant copié.</summary>
    private static async Task RecalerIdentitesAsync(DbConnection connexion, DbTransaction transaction, List<TableCopiee> tables, CancellationToken annulation)
    {
        foreach (var table in tables.Where(t => t.Cle is [{ ValueGenerated: ValueGenerated.OnAdd } cle] && (cle.ClrType == typeof(int) || cle.ClrType == typeof(long))))
        {
            var colonne = Colonne(table.Cle[0], table);
            await ExecuterAsync(connexion, transaction,
                $"SELECT setval(pg_get_serial_sequence('{Q(table.Nom)}', '{colonne}'), COALESCE((SELECT MAX({Q(colonne)}) FROM {Q(table.Nom)}), 0) + 1, false)", annulation);
        }
    }

    private static string Colonne(IProperty propriete, TableCopiee table) => propriete.GetColumnName(table.Objet)!;

    private static string Colonne(IProperty propriete, IEntityType type) =>
        propriete.GetColumnName(StoreObjectIdentifier.Table(type.GetTableName()!, type.GetSchema()))!;

    private static string Q(string nom) => $"\"{nom.Replace("\"", "\"\"")}\"";

    private static async Task ExecuterAsync(DbConnection connexion, DbTransaction? transaction, string sql, CancellationToken annulation)
    {
        await using var commande = connexion.CreateCommand();
        commande.Transaction = transaction;
        commande.CommandText = sql;
        await commande.ExecuteNonQueryAsync(annulation);
    }

    /// <summary>Lit une colonne dans le type attendu par EF côté base (long pour les centimes, string pour une énumération…).</summary>
    private static Func<DbDataReader, int, object> Lecteur(RelationalTypeMapping mapping)
    {
        var type = mapping.Converter?.ProviderClrType ?? mapping.ClrType;
        type = Nullable.GetUnderlyingType(type) ?? type;
        var lecteur = Expression.Parameter(typeof(DbDataReader));
        var index = Expression.Parameter(typeof(int));
        var appel = Expression.Call(lecteur, typeof(DbDataReader).GetMethod(nameof(DbDataReader.GetFieldValue))!.MakeGenericMethod(type), index);
        return Expression.Lambda<Func<DbDataReader, int, object>>(Expression.Convert(appel, typeof(object)), lecteur, index).Compile();
    }
}
