using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Stundenplan-REST-Endpunkt.
/// </summary>
public sealed class ApiTimetableService : ITimetableService
{
    private readonly HttpClient _http;

    public ApiTimetableService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<TimetableEntryDto>> GetByMemberAsync(Guid familyMemberId, CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<TimetableEntryDto>>($"api/timetable/member/{familyMemberId}", cancellationToken) ?? [];
    }

    public async Task<List<TimetableEntryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<TimetableEntryDto>>("api/timetable", cancellationToken) ?? [];
    }

    public async Task<TimetableEntryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.GetAsync($"api/timetable/{id}", cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TimetableEntryDto>(cancellationToken);
    }

    public async Task<TimetableEntryDto> CreateAsync(CreateTimetableEntryDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/timetable", dto, cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<TimetableEntryDto>(cancellationToken))!;
    }

    public async Task<TimetableEntryDto?> UpdateAsync(Guid id, UpdateTimetableEntryDto dto, CancellationToken cancellationToken = default)
    {
        var response = await _http.PutAsJsonAsync($"api/timetable/{id}", dto, cancellationToken);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<TimetableEntryDto>(cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var response = await _http.DeleteAsync($"api/timetable/{id}", cancellationToken);
        return response.IsSuccessStatusCode;
    }
}
