using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.DTOs;

public sealed record PantryItemDto(
    Guid Id,
    string Name,
    decimal Quantity,
    string Unit,
    string Category,
    StorageLocation Location,
    decimal MinimumQuantity,
    DateTime? ExpirationDate,
    string Note,
    bool IsLowStock,
    bool IsExpired
);

public sealed record CreatePantryItemDto(
    string Name,
    decimal Quantity,
    string Unit,
    string Category,
    StorageLocation Location,
    decimal MinimumQuantity,
    DateTime? ExpirationDate,
    string Note
);

public sealed record UpdatePantryItemDto(
    string Name,
    decimal Quantity,
    string Unit,
    string Category,
    StorageLocation Location,
    decimal MinimumQuantity,
    DateTime? ExpirationDate,
    string Note
);

public sealed record StockAdjustmentDto(
    decimal Amount
);
