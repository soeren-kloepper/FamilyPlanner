using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Essensplanungs-REST-Endpunkt.
/// </summary>
public sealed class ApiMealPlanningService : IMealPlanningService
{
    private readonly HttpClient _http;

    public ApiMealPlanningService(HttpClient http)
    {
        _http = http;
    }

    public async Task<MealPlanDto?> GetPlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/meal-plans/week?year={year}&calendarWeek={calendarWeek}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MealPlanDto>(cancellationToken);
    }

    public async Task<List<MealPlanDto>> GetRecentPlansAsync(int count = 4, CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<MealPlanDto>>($"api/meal-plans/recent?count={count}", cancellationToken) ?? [];
    }

    public async Task<MealPlanDto> GenerateWeeklyPlanAsync(GenerateMealPlanRequestDto request, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/meal-plans/generate", request, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MealPlanDto>(cancellationToken))!;
    }

    public async Task<MealPlanItemDto> AddPlanItemAsync(Guid mealPlanId, AddMealPlanItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync($"api/meal-plans/{mealPlanId}/items", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MealPlanItemDto>(cancellationToken))!;
    }

    public async Task<bool> RemovePlanItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/meal-plans/items/{itemId}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<MealPlanItemDto?> MovePlanItemAsync(Guid itemId, MoveMealPlanItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PatchAsJsonAsync($"api/meal-plans/items/{itemId}/move", dto, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MealPlanItemDto>(cancellationToken);
    }

    public async Task<MealPlanDto> GetOrCreatePlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/meal-plans/week/ensure", new EnsureMealPlanWeekDto(year, calendarWeek), cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MealPlanDto>(cancellationToken))!;
    }

    public async Task<MealPlanDto?> SetDayParticipationAsync(Guid mealPlanId, SetMealPlanDayParticipationDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/meal-plans/{mealPlanId}/participation", dto, cancellationToken);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<MealPlanDto>(cancellationToken);
    }

    public async Task<CookRecipeResultDto> CookMealPlanItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsync($"api/meal-plans/items/{itemId}/cook", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CookRecipeResultDto>(cancellationToken))!;
    }

    public async Task<MealPlanShoppingPreviewDto> GetShoppingPreviewAsync(Guid mealPlanId, CancellationToken cancellationToken = default)
    {
        return (await _http.GetFromJsonAsync<MealPlanShoppingPreviewDto>(
            $"api/meal-plans/{mealPlanId}/shopping-preview",
            cancellationToken))!;
    }

    public async Task<int> AddMissingToShoppingListAsync(
        Guid mealPlanId,
        AddMealPlanToShoppingListRequestDto? request = null,
        CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/meal-plans/{mealPlanId}/add-missing-to-shopping-list",
            request ?? new AddMealPlanToShoppingListRequestDto(),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>(cancellationToken);
    }
}
