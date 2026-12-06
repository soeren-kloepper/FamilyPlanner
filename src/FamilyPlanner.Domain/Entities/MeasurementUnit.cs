using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Konfigurierbare Maßeinheit für Rezepte, Einkaufsliste und Vorratskammer.
/// </summary>
public sealed class MeasurementUnit : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int SortOrder { get; set; }
}
