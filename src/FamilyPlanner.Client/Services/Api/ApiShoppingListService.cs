using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Einkaufslisten-REST-Endpunkt.
/// </summary>
public sealed class ApiShoppingListService : IShoppingListService
{
    private readonly HttpClient _http;

    public ApiShoppingListService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<ShoppingListItemDto>> GetAllAsync(bool? purchasedFilter = null, CancellationToken cancellationToken = default)
    {
        string url = purchasedFilter.HasValue
            ? $"api/shopping-list?purchasedFilter={purchasedFilter.Value}"
            : "api/shopping-list";

        return await _http.GetFromJsonAsync<List<ShoppingListItemDto>>(url, cancellationToken) ?? [];
    }

    public async Task<ShoppingListItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/shopping-list/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ShoppingListItemDto>(cancellationToken);
    }

    public async Task<ShoppingListItemDto> CreateAsync(CreateShoppingListItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/shopping-list", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<ShoppingListItemDto>(cancellationToken))!;
    }

    public async Task<ShoppingListItemDto?> UpdateAsync(Guid id, UpdateShoppingListItemDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/shopping-list/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ShoppingListItemDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/shopping-list/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<ShoppingListItemDto?> SetPurchasedStatusAsync(Guid id, bool isPurchased, CancellationToken cancellationToken = default)
    {
        var response = await _http.PatchAsJsonAsync(
            $"api/shopping-list/{id}/purchased",
            new SetPurchasedStatusRequestDto(isPurchased),
            cancellationToken);

        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ShoppingListItemDto>(cancellationToken);
    }

    public async Task<int> ClearPurchasedItemsAsync(CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsync("api/shopping-list/clear-purchased", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>(cancellationToken);
    }

    public async Task<CheckOffersResultDto> CheckOffersAsync(CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsync("api/shopping-list/check-offers", null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CheckOffersResultDto>(cancellationToken))!;
    }
}
