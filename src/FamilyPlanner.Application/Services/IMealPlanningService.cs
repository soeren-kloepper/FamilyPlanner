using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IMealPlanningService
{
    Task<MealPlanDto?> GetPlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default);

    Task<List<MealPlanDto>> GetRecentPlansAsync(int count = 4, CancellationToken cancellationToken = default);

    Task<MealPlanDto> GenerateWeeklyPlanAsync(GenerateMealPlanRequestDto request, CancellationToken cancellationToken = default);

    Task<MealPlanItemDto> AddPlanItemAsync(Guid mealPlanId, AddMealPlanItemDto dto, CancellationToken cancellationToken = default);

    Task<bool> RemovePlanItemAsync(Guid itemId, CancellationToken cancellationToken = default);

    Task<CookRecipeResultDto> CookMealPlanItemAsync(Guid itemId, CancellationToken cancellationToken = default);
}
