using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Kalender-REST-Endpunkt.
/// </summary>
public sealed class ApiCalendarService : ICalendarService
{
    private readonly HttpClient _http;

    public ApiCalendarService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<CalendarEventDto>> GetEventsAsync(
        DateTime? from = null,
        DateTime? to = null,
        Guid? familyMemberId = null,
        CancellationToken cancellationToken = default)
    {
        List<string> query = [];
        if (from.HasValue)
        {
            query.Add($"from={Uri.EscapeDataString(from.Value.ToString("O"))}");
        }

        if (to.HasValue)
        {
            query.Add($"to={Uri.EscapeDataString(to.Value.ToString("O"))}");
        }

        if (familyMemberId.HasValue)
        {
            query.Add($"familyMemberId={familyMemberId.Value}");
        }

        string url = query.Count > 0 ? $"api/calendar?{string.Join("&", query)}" : "api/calendar";
        return await _http.GetFromJsonAsync<List<CalendarEventDto>>(url, cancellationToken) ?? [];
    }

    public async Task<CalendarEventDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/calendar/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CalendarEventDto>(cancellationToken);
    }

    public async Task<CalendarEventDto> CreateAsync(CreateCalendarEventDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/calendar", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CalendarEventDto>(cancellationToken))!;
    }

    public async Task<CalendarEventDto?> UpdateAsync(Guid id, UpdateCalendarEventDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/calendar/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<CalendarEventDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/calendar/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<int> SyncWithGoogleCalendarAsync(
        Guid? familyMemberId = null,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        List<string> query = [];
        if (familyMemberId.HasValue)
        {
            query.Add($"familyMemberId={familyMemberId.Value}");
        }

        if (from.HasValue)
        {
            query.Add($"from={Uri.EscapeDataString(from.Value.ToString("O"))}");
        }

        if (to.HasValue)
        {
            query.Add($"to={Uri.EscapeDataString(to.Value.ToString("O"))}");
        }

        string url = query.Count > 0 ? $"api/calendar/sync?{string.Join("&", query)}" : "api/calendar/sync";

        var response = await _http.PostAsync(url, null, cancellationToken);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<int>(cancellationToken);
    }

    public async Task<List<LinkedCalendarDto>> GetLinkedCalendarsAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<LinkedCalendarDto>>("api/calendar/linked", cancellationToken) ?? [];
    }

    public async Task<List<GoogleCalendarListItemDto>> GetAvailableGoogleCalendarsAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<GoogleCalendarListItemDto>>("api/calendar/google-available", cancellationToken) ?? [];
    }

    public async Task<LinkedCalendarDto> LinkGoogleCalendarAsync(LinkGoogleCalendarDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/calendar/linked", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<LinkedCalendarDto>(cancellationToken))!;
    }

    public async Task<bool> ToggleLinkedCalendarAsync(Guid linkedCalendarId, bool isEnabled, CancellationToken cancellationToken = default)
    {
        var response = await _http.PatchAsync($"api/calendar/linked/{linkedCalendarId}?isEnabled={isEnabled}", null, cancellationToken);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> UnlinkGoogleCalendarAsync(Guid linkedCalendarId, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/calendar/linked/{linkedCalendarId}", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
