using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Vorratskammer-REST-Endpunkt.
/// </summary>
public sealed class ApiPantryService : IPantryService
{
    private readonly HttpClient _http;

    public ApiPantryService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<PantryItemDto>> GetAllAsync(
        string? category = null,
        StorageLocation? location = null,
        bool? lowStockOnly = null,
        CancellationToken cancellationToken = default)
    {
        List<string> query = [];
        if (!string.IsNullOrWhiteSpace(category))
        {
            query.Add($"category={Uri.EscapeDataString(category)}");
        }

        if (location.HasValue)
        {
            query.Add($"location={location.Value}");
        }

        if (lowStockOnly.HasValue)
        {
            query.Add($"lowStockOnly={lowStockOnly.Value}");
        }

        string url = query.Count > 0 ? $"api/pantry?{string.Join("&", query)}" : "api/pantry";
        return await _http.GetFromJsonAsync<List<PantryItemDto>>(url, cancellationToken) ?? [];
    }

    public async Task<List<PantryItemDto>> GetPendingPutAwayAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<PantryItemDto>>("api/pantry/pending", cancellationToken) ?? [];
    }

    public async Task<PantryItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/pantry/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PantryItemDto>(cancellationToken);
    }

    public async Task<PantryItemDto> CreateAsync(CreatePantryItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/pantry", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<PantryItemDto>(cancellationToken))!;
    }

    public async Task<PantryItemDto?> UpdateAsync(Guid id, UpdatePantryItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/pantry/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PantryItemDto>(cancellationToken);
    }

    public async Task<PantryItemDto?> PutAwayAsync(Guid id, PutAwayPantryItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync($"api/pantry/{id}/put-away", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PantryItemDto>(cancellationToken);
    }

    public async Task<List<PantryItemDto>> PutAwayBatchAsync(List<PutAwayBatchItemDto> items, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/pantry/put-away-batch", items, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<PantryItemDto>>(cancellationToken) ?? [];
    }

    public async Task<PantryItemDto?> AdjustStockAsync(Guid id, decimal amount, CancellationToken cancellationToken = default)
    {
        var response = await _http.PatchAsJsonAsync(
            $"api/pantry/{id}/adjust-stock",
            new AdjustStockRequestDto(amount),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PantryItemDto>(cancellationToken);
    }

    public async Task<PantryItemDto?> ClearReservationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.PatchAsJsonAsync(
            $"api/pantry/{id}/clear-reservation",
            new { },
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PantryItemDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/pantry/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<List<string>> DeductIngredientsAsync(
        List<RecipeIngredientDto> ingredients,
        decimal servingsRatio = 1.0m,
        CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync(
            "api/pantry/deduct-ingredients",
            new DeductIngredientsRequestDto(ingredients, servingsRatio),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<List<string>>(cancellationToken) ?? [];
    }
}
