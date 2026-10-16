using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace TruckParts.Data;

/// <summary>
/// Montants en DA stockés en centimes entiers (long) : SQLite sait alors les additionner et les trier
/// exactement (docs/12 — Money). Arrondi au centime le plus proche (0,005 → 0,01).
/// </summary>
public sealed class CentimesConverter() : ValueConverter<decimal, long>(
    v => (long)Math.Round(v * 100m, MidpointRounding.AwayFromZero),
    v => v / 100m);

/// <summary>Quantités et poids stockés en millièmes entiers (3 décimales : 1,5 L d'huile, 0,250 kg).</summary>
public sealed class MilliemesConverter() : ValueConverter<decimal, long>(
    v => (long)Math.Round(v * 1000m, MidpointRounding.AwayFromZero),
    v => v / 1000m);

/// <summary>
/// PostgreSQL : toutes les dates de l'application sont en UTC ; elles sont écrites telles quelles dans une colonne
/// « timestamp without time zone » (aucun décalage horaire appliqué) et relues sans fuseau, comme avec SQLite.
/// </summary>
public sealed class DateSansFuseauConverter() : ValueConverter<DateTime, DateTime>(
    v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
    v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));
