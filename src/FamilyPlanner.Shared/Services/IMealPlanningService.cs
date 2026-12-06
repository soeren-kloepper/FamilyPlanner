using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IMealPlanningService
{
    Task<MealPlanDto?> GetPlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default);

    Task<List<MealPlanDto>> GetRecentPlansAsync(int count = 4, CancellationToken cancellationToken = default);

    Task<MealPlanDto> GenerateWeeklyPlanAsync(GenerateMealPlanRequestDto request, CancellationToken cancellationToken = default);

    Task<MealPlanItemDto> AddPlanItemAsync(Guid mealPlanId, AddMealPlanItemDto dto, CancellationToken cancellationToken = default);

    Task<bool> RemovePlanItemAsync(Guid itemId, CancellationToken cancellationToken = default);

    Task<MealPlanItemDto?> MovePlanItemAsync(Guid itemId, MoveMealPlanItemDto dto, CancellationToken cancellationToken = default);

    Task<MealPlanDto> GetOrCreatePlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default);

    Task<MealPlanDto?> SetDayParticipationAsync(Guid mealPlanId, SetMealPlanDayParticipationDto dto, CancellationToken cancellationToken = default);

    Task<CookRecipeResultDto> CookMealPlanItemAsync(Guid itemId, CancellationToken cancellationToken = default);

    Task<MealPlanShoppingPreviewDto> GetShoppingPreviewAsync(Guid mealPlanId, CancellationToken cancellationToken = default);

    Task<int> AddMissingToShoppingListAsync(Guid mealPlanId, AddMealPlanToShoppingListRequestDto? request = null, CancellationToken cancellationToken = default);
}
