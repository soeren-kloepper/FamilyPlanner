using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Rezept-Import-REST-Endpunkt.
/// </summary>
public sealed class ApiRecipeImportService : IRecipeImportService
{
    private readonly HttpClient _http;

    public ApiRecipeImportService(HttpClient http)
    {
        _http = http;
    }

    public async Task<CreateRecipeDto> ImportFromUrlAsync(string url, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync(
            "api/recipes/import/url",
            new ImportRecipeUrlRequestDto(url),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateRecipeDto>(cancellationToken))!;
    }

    public async Task<CreateRecipeDto> ImportFromHtmlAsync(string html, string? sourceUrl = null, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync(
            "api/recipes/import/html",
            new ImportRecipeHtmlRequestDto(html, sourceUrl),
            cancellationToken);

        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CreateRecipeDto>(cancellationToken))!;
    }
}
