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
    DateTime? CookedAt
);

public sealed record MealPlanDto(
    Guid Id,
    int Year,
    int CalendarWeek,
    DateTime StartDate,
    DateTime EndDate,
    string Notes,
    List<MealPlanItemDto> Items
);

public sealed record GenerateMealPlanRequestDto(
    int Year,
    int CalendarWeek,
    int MainDishCount,
    List<DayOfWeek>? TargetDays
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
