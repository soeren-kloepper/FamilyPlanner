namespace FamilyPlanner.Application.DTOs;

public sealed record ShoppingCategoryDto(
    Guid Id,
    string Name,
    int DefaultSortOrder
);

public sealed record CreateShoppingCategoryDto(string Name);

public sealed record UpdateShoppingCategoryDto(string Name);

public sealed record SupermarketDto(
    Guid Id,
    string Name,
    List<Guid> OrderedCategoryIds
);

public sealed record CreateSupermarketDto(string Name);

public sealed record UpdateSupermarketCategoryOrderDto(List<Guid> OrderedCategoryIds);
