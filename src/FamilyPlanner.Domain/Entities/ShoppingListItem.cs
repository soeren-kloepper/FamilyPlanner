using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Artikel auf der Einkaufsliste.
/// Wird beim Abhaken automatisch in die Vorratskammer übertragen.
/// </summary>
public sealed class ShoppingListItem : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public decimal Quantity { get; set; } = 1;

    public string Unit { get; set; } = "Stk";

    public string Category { get; set; } = "Allgemein";

    public string Note { get; set; } = string.Empty;

    public bool IsPurchased { get; set; }

    public DateTime? PurchasedAt { get; set; }

    public Guid? AssignedFamilyMemberId { get; set; }

    public FamilyMember? AssignedFamilyMember { get; set; }

    public string? BestOfferMarket { get; set; }

    public string? BestOfferTitle { get; set; }

    public string? BestOfferPrice { get; set; }

    public string? BestOfferUrl { get; set; }

    public DateTime? BestOfferCheckedAt { get; set; }
}
