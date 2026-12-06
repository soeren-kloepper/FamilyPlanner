using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Rezepte-REST-Endpunkt.
/// </summary>
public sealed class ApiRecipeService : IRecipeService
{
    private readonly HttpClient _http;

    public ApiRecipeService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<RecipeDto>> GetAllAsync(
        string? searchTerm = null,
        RecipeCategory? category = null,
        CancellationToken cancellationToken = default)
    {
        List<string> query = [];
        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            query.Add($"searchTerm={Uri.EscapeDataString(searchTerm)}");
        }

        if (category.HasValue)
        {
            query.Add($"category={category.Value}");
        }

        string url = query.Count > 0 ? $"api/recipes?{string.Join("&", query)}" : "api/recipes";
        return await _http.GetFromJsonAsync<List<RecipeDto>>(url, cancellationToken) ?? [];
    }

    public async Task<RecipeDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/recipes/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeDto>(cancellationToken);
    }

    public async Task<RecipeDto> CreateAsync(CreateRecipeDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/recipes", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RecipeDto>(cancellationToken))!;
    }

    public async Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/recipes/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeDto>(cancellationToken);
    }

    public async Task<RecipeDto?> UpdatePersonalNotesAsync(Guid id, string personalNotes, CancellationToken cancellationToken = default)
    {
        var response = await _http.PatchAsJsonAsync($"api/recipes/{id}/notes", new UpdateRecipeNotesDto(personalNotes), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeDto>(cancellationToken);
    }

    public async Task<RecipeDto?> SetRatingAsync(Guid recipeId, SetRecipeRatingDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/recipes/{recipeId}/ratings", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<RecipeDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/recipes/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<CookRecipeResultDto> CookRecipeAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/recipes/{recipeId}/cook",
            new CookRecipeRequestDto(servings),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CookRecipeResultDto>(cancellationToken))!;
    }

    public async Task<int> AddMissingIngredientsToShoppingListAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/recipes/{recipeId}/add-missing-to-shopping-list",
            new CookRecipeRequestDto(servings),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>(cancellationToken);
    }

    public async Task<string?> UploadImageAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        using MultipartFormDataContent content = new();
        using StreamContent streamContent = new(fileStream);
        streamContent.Headers.ContentType = new MediaTypeHeaderValue(string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType);
        content.Add(streamContent, "file", fileName);

        var response = await _http.PostAsync("api/recipes/upload-image", content, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        var result = await response.Content.ReadFromJsonAsync<RecipeImageUploadResultDto>(cancellationToken);
        return result?.ImageUrl;
    }
}
