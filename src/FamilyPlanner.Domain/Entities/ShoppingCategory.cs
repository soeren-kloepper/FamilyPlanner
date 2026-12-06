using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Frei konfigurierbare Einkaufs- und Vorratskategorie einer Familiengruppe.
/// </summary>
public sealed class ShoppingCategory : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public int DefaultSortOrder { get; set; }
}
