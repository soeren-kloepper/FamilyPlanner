using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Supermarkt mit individueller Kategorie-Sortierung (Laufrichtung).
/// </summary>
public sealed class Supermarket : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public List<SupermarketCategoryOrder> CategoryOrders { get; set; } = [];
}
