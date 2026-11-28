using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.DTOs;

public sealed record RecipeIngredientDto(
    Guid Id,
    string Name,
    decimal Quantity,
    string Unit,
    bool IsOptional
);

public sealed record RecipeDto(
    Guid Id,
    string Title,
    string Description,
    RecipeCategory Category,
    int Servings,
    int PreparationTimeMinutes,
    int CookingTimeMinutes,
    string Instructions,
    string? ImageUrl,
    string? SourceUrl,
    RecipeSourceType SourceType,
    DateTime? LastCookedDate,
    int TimesCooked,
    List<RecipeIngredientDto> Ingredients
);

public sealed record CreateRecipeDto(
    string Title,
    string Description,
    RecipeCategory Category,
    int Servings,
    int PreparationTimeMinutes,
    int CookingTimeMinutes,
    string Instructions,
    string? ImageUrl,
    string? SourceUrl,
    RecipeSourceType SourceType,
    List<RecipeIngredientDto> Ingredients
);

public sealed record UpdateRecipeDto(
    string Title,
    string Description,
    RecipeCategory Category,
    int Servings,
    int PreparationTimeMinutes,
    int CookingTimeMinutes,
    string Instructions,
    string? ImageUrl,
    string? SourceUrl,
    List<RecipeIngredientDto> Ingredients
);

public sealed record ImportRecipeRequestDto(
    string? Url,
    string? RawHtml
);
