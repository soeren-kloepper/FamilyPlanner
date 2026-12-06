using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.DTOs;

public sealed record MealPlanItemDto(
    Guid Id,
    Guid MealPlanId,
    DateTime Date,
    DayOfWeek DayOfWeek,
    MealType MealType,
    Guid? RecipeId,
    string? RecipeTitle,
    string CustomTitle,
    int Servings,
    string Notes,
    bool IsCooked,
    DateTime? CookedAt,
    List<string>? Warnings = null
);

public sealed record MealPlanDayAbsenceDto(
    DayOfWeek DayOfWeek,
    Guid FamilyMemberId
);

public sealed record SetMealPlanDayParticipationDto(
    DayOfWeek DayOfWeek,
    Guid FamilyMemberId,
    bool IsAttending
);

public sealed record MealPlanDto(
    Guid Id,
    int Year,
    int CalendarWeek,
    DateTime StartDate,
    DateTime EndDate,
    string Notes,
    List<MealPlanItemDto> Items,
    List<MealPlanDayAbsenceDto>? DayAbsences = null
);

public sealed record GenerateMealPlanRequestDto(
    int Year,
    int CalendarWeek,
    int MainDishCount,
    List<DayOfWeek>? TargetDays,
    MealType MealType = MealType.Dinner
);

public sealed record AddMealPlanItemDto(
    DateTime Date,
    DayOfWeek DayOfWeek,
    MealType MealType,
    Guid? RecipeId,
    string CustomTitle,
    int Servings,
    string Notes
);

public sealed record MealPlanShoppingPreviewIngredientDto(
    string Key,
    string Name,
    decimal NeededQuantity,
    string Unit,
    decimal CoveredByPantryQuantity,
    decimal MissingQuantity
);

public sealed record MealPlanShoppingPreviewGroupDto(
    Guid MealPlanItemId,
    string RecipeTitle,
    DateTime Date,
    int Servings,
    List<MealPlanShoppingPreviewIngredientDto> Ingredients
);

public sealed record MealPlanShoppingPreviewDto(
    Guid MealPlanId,
    List<MealPlanShoppingPreviewGroupDto> Groups
);

public sealed record AddMealPlanToShoppingListRequestDto(
    List<string>? ExcludedKeys = null
);

public sealed record MoveMealPlanItemDto(
    DateTime Date,
    DayOfWeek DayOfWeek,
    MealType MealType
);

public sealed record EnsureMealPlanWeekDto(
    int Year,
    int CalendarWeek
);
