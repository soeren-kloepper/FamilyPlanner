using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Sortierreihenfolge einer Kategorie innerhalb eines bestimmten Supermarkts.
/// </summary>
public sealed class SupermarketCategoryOrder : BaseEntity
{
    public Guid SupermarketId { get; set; }

    public Supermarket? Supermarket { get; set; }

    public Guid CategoryId { get; set; }

    public ShoppingCategory? Category { get; set; }

    public int SortOrder { get; set; }
}
