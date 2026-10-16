namespace TruckParts.Domain.Entities;

/// <summary>
/// Ligne modifiée par plusieurs postes en même temps (stock, compteurs, documents) : la version augmente à chaque
/// enregistrement, et un enregistrement fait sur une version périmée est refusé au lieu d'écraser le travail d'un autre poste.
/// </summary>
public interface IVersionne
{
    int Version { get; set; }
}
