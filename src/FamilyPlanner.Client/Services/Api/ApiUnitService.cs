using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

public sealed class ApiUnitService : IUnitService
{
    private readonly HttpClient _http;

    public ApiUnitService(HttpClient http)
    {
        _http = http;
    }

    public async Task<List<MeasurementUnitDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<List<MeasurementUnitDto>>("api/units", cancellationToken) ?? [];
    }

    public async Task<MeasurementUnitDto> EnsureUnitAsync(string name, CancellationToken cancellationToken = default)
    {
        var response = await _http.PostAsJsonAsync("api/units/ensure", new EnsureMeasurementUnitDto(name), cancellationToken);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<MeasurementUnitDto>(cancellationToken))!;
    }
}
