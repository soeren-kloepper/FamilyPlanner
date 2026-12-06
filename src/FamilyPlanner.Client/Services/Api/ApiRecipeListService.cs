using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für Rezeptlisten.
/// </summary>
public sealed class ApiRecipeListService : IRecipeListService
{
    private readonly HttpClient _http;

    public ApiRecipeListService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<RecipeListDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<RecipeListDto>>("api/recipe-lists", cancellationToken) ?? [];
    }

    public async Task<RecipeListDto> CreateAsync(CreateRecipeListDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/recipe-lists", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RecipeListDto>(cancellationToken))!;
    }

    public async Task<RecipeListDto?> UpdateAsync(Guid id, UpdateRecipeListDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/recipe-lists/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeListDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/recipe-lists/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> AddRecipeToListAsync(Guid listId, Guid recipeId, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsync($"api/recipe-lists/{listId}/recipes/{recipeId}", null, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> RemoveRecipeFromListAsync(Guid listId, Guid recipeId, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/recipe-lists/{listId}/recipes/{recipeId}", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
