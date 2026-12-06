using FamilyPlanner.Domain.Common;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Artikel in der Vorratskammer mit Mengenerfassung und Mindesthaltbarkeitsdatum.
/// </summary>
public sealed class PantryItem : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Quantity { get; set; }

    /// <summary>
    /// Menge, die bereits für geplante Rezepte/Gerichte verplant (reserviert) ist.
    /// </summary>
    public decimal ReservedQuantity { get; set; }

    public string Unit { get; set; } = "Stk";

    public string Category { get; set; } = "Vorrat";

    public StorageLocation Location { get; set; } = StorageLocation.Pantry;

    public decimal MinimumQuantity { get; set; }

    public DateTime? ExpirationDate { get; set; }

    public string Note { get; set; } = string.Empty;

    /// <summary>
    /// Gibt an, ob der Artikel frisch eingekauft wurde und noch eingeräumt werden muss.
    /// </summary>
    public bool IsPendingPutAway { get; set; }

    /// <summary>
    /// Optionale Referenz auf den ursprünglichen Einkaufslisten-Eintrag.
    /// </summary>
    public Guid? SourceShoppingListItemId { get; set; }
}
