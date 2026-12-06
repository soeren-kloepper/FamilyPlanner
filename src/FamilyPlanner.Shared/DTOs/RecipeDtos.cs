using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.DTOs;

public sealed record RecipeIngredientDto(
    Guid Id,
    string Name,
    decimal Quantity,
    string Unit,
    bool IsOptional,
    string GroupName = ""
);

public sealed record RecipeStepDto(
    Guid Id,
    int StepNumber,
    string GroupName,
    string Instruction,
    string? ThermomixSettings
);

public sealed record RecipeListSummaryDto(
    Guid Id,
    string Name,
    string ColorHex
);

public sealed record RecipeListDto(
    Guid Id,
    string Name,
    string ColorHex,
    string Description,
    List<Guid> RecipeIds,
    bool ForBreakfast = false,
    bool ForLunch = false,
    bool ForDinner = false
);

public sealed record CreateRecipeListDto(
    string Name,
    string ColorHex,
    string Description,
    bool ForBreakfast = false,
    bool ForLunch = false,
    bool ForDinner = false
);

public sealed record UpdateRecipeListDto(
    string Name,
    string ColorHex,
    string Description,
    bool ForBreakfast = false,
    bool ForLunch = false,
    bool ForDinner = false
);

public sealed record RecipeImageUploadResultDto(
    string ImageUrl
);

public sealed record LinkedRecipeDto(
    Guid Id,
    string Title,
    string? ImageUrl,
    int Servings,
    int PreparationTimeMinutes,
    int CookingTimeMinutes,
    List<RecipeIngredientDto> Ingredients,
    List<RecipeStepDto> Steps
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
    List<RecipeIngredientDto> Ingredients,
    List<RecipeStepDto>? Steps = null,
    List<RecipeListSummaryDto>? Lists = null,
    string Tips = "",
    string PersonalNotes = "",
    bool IsThermomix = false,
    List<LinkedRecipeDto>? LinkedRecipes = null,
    double AverageRating = 0,
    int RatingCount = 0,
    List<RecipeRatingDto>? Ratings = null
);

public sealed record RecipeRatingDto(
    Guid FamilyMemberId,
    string FamilyMemberName,
    string FamilyMemberColorHex,
    int Stars
);

public sealed record SetRecipeRatingDto(
    Guid FamilyMemberId,
    int Stars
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
    List<RecipeIngredientDto> Ingredients,
    List<RecipeStepDto>? Steps = null,
    List<Guid>? RecipeListIds = null,
    string Tips = "",
    string PersonalNotes = "",
    bool IsThermomix = false,
    List<Guid>? LinkedRecipeIds = null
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
    List<RecipeIngredientDto> Ingredients,
    List<RecipeStepDto>? Steps = null,
    List<Guid>? RecipeListIds = null,
    string Tips = "",
    string PersonalNotes = "",
    bool IsThermomix = false,
    List<Guid>? LinkedRecipeIds = null
);

public sealed record UpdateRecipeNotesDto(
    string PersonalNotes
);

public sealed record ImportRecipeRequestDto(
    string? Url,
    string? RawHtml
);
