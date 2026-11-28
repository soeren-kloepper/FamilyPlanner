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
    string? AssignedFamilyMemberName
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
