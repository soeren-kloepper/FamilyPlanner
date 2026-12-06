namespace FamilyPlanner.Application.DTOs;

public sealed record ShoppingListItemDto(
    Guid Id,
    string Name,
    decimal Quantity,
    string Unit,
    string Category,
    string Note,
    bool IsPurchased,
    DateTime? PurchasedAt,
    Guid? AssignedFamilyMemberId,
    string? AssignedFamilyMemberName,
    string? BestOfferMarket = null,
    string? BestOfferTitle = null,
    string? BestOfferPrice = null,
    string? BestOfferUrl = null,
    DateTime? BestOfferCheckedAt = null
);

public sealed record CheckOffersResultDto(
    int CheckedItemsCount,
    int OffersFoundCount,
    string? Message = null
);

public sealed record CreateShoppingListItemDto(
    string Name,
    decimal Quantity,
    string Unit,
    string Category,
    string Note,
    Guid? AssignedFamilyMemberId
);

public sealed record UpdateShoppingListItemDto(
    string Name,
    decimal Quantity,
    string Unit,
    string Category,
    string Note,
    Guid? AssignedFamilyMemberId
);
