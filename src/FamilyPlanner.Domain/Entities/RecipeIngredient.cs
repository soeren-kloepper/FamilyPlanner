using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Zutat eines Rezepts mit Mengenangabe und Einheit.
/// </summary>
public sealed class RecipeIngredient : BaseEntity
{
    public Guid RecipeId { get; set; }

    public Recipe? Recipe { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Quantity { get; set; } = 1;

    public string Unit { get; set; } = "g";

    public bool IsOptional { get; set; }

    /// <summary>
    /// Optionale Gruppierung (z. B. "Für den Teig", "Für die Soße").
    /// </summary>
    public string GroupName { get; set; } = string.Empty;

    public int SortOrder { get; set; }
}
