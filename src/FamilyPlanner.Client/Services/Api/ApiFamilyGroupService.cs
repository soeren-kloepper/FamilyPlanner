using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für Familiengruppen und E-Mail-Einladungen.
/// </summary>
public sealed class ApiFamilyGroupService : IFamilyGroupService
{
    private readonly HttpClient _http;

    public ApiFamilyGroupService(HttpClient http)
    {
        _http = http;
    }

    public async Task<FamilyGroupDto?> GetCurrentGroupAsync(CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync("api/family-group", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FamilyGroupDto>(cancellationToken);
    }

    public async Task<FamilyGroupDto?> RenameGroupAsync(string name, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync("api/family-group", new UpdateFamilyGroupDto(name), cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FamilyGroupDto>(cancellationToken);
    }

    public async Task<FamilyGroupDto?> UpdateMealSettingsAsync(UpdateMealSettingsDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync("api/family-group/meal-settings", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<FamilyGroupDto>(cancellationToken);
    }

    public async Task<FamilyInvitationDto> CreateInvitationAsync(string email, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/family-group/invitations", new CreateFamilyInvitationDto(email), cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<FamilyInvitationDto>(cancellationToken))!;
    }

    public async Task<bool> RevokeInvitationAsync(Guid invitationId, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/family-group/invitations/{invitationId}", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
