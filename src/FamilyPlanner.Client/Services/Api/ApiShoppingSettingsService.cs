using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für Einkaufskategorien und Supermarkt-Laufrichtungen.
/// </summary>
public sealed class ApiShoppingSettingsService : IShoppingSettingsService
{
    private readonly HttpClient _http;

    public ApiShoppingSettingsService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<ShoppingCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<ShoppingCategoryDto>>("api/shopping-settings/categories", cancellationToken) ?? [];
    }

    public async Task<ShoppingCategoryDto> CreateCategoryAsync(string name, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/shopping-settings/categories", new CreateShoppingCategoryDto(name), cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ShoppingCategoryDto>(cancellationToken))!;
    }

    public async Task<ShoppingCategoryDto?> UpdateCategoryAsync(Guid id, string name, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/shopping-settings/categories/{id}", new UpdateShoppingCategoryDto(name), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ShoppingCategoryDto>(cancellationToken);
    }

    public async Task<bool> DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/shopping-settings/categories/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<List<SupermarketDto>> GetSupermarketsAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<SupermarketDto>>("api/shopping-settings/supermarkets", cancellationToken) ?? [];
    }

    public async Task<SupermarketDto> CreateSupermarketAsync(string name, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/shopping-settings/supermarkets", new CreateSupermarketDto(name), cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<SupermarketDto>(cancellationToken))!;
    }

    public async Task<bool> DeleteSupermarketAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/shopping-settings/supermarkets/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<SupermarketDto?> UpdateSupermarketCategoryOrderAsync(
        Guid supermarketId,
        List<Guid> orderedCategoryIds,
        CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync(
            $"api/shopping-settings/supermarkets/{supermarketId}/order",
            new UpdateSupermarketCategoryOrderDto(orderedCategoryIds),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<SupermarketDto>(cancellationToken);
    }
}
