using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Familienmitglieder-REST-Endpunkt.
/// </summary>
public sealed class ApiFamilyMemberService : IFamilyMemberService
{
    private readonly HttpClient _http;

    public ApiFamilyMemberService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<FamilyMemberDto>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<FamilyMemberDto>>($"api/family-members?activeOnly={activeOnly}", cancellationToken) ?? [];
    }

    public async Task<FamilyMemberDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/family-members/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FamilyMemberDto>(cancellationToken);
    }

    public async Task<FamilyMemberDto> CreateAsync(CreateFamilyMemberDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/family-members", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FamilyMemberDto>(cancellationToken))!;
    }

    public async Task<FamilyMemberDto?> UpdateAsync(Guid id, UpdateFamilyMemberDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/family-members/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FamilyMemberDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/family-members/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
