using System.Net;
using System.Net.Http.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Client.Services.Api;

/// <summary>
/// HTTP-Client-Implementierung für den Dashboard-REST-Endpunkt.
/// </summary>
public sealed class ApiDashboardService : IDashboardService
{
    private readonly HttpClient _http;

    public ApiDashboardService(HttpClient http)
    {
        _http = http;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        return await _http.GetFromJsonAsync<DashboardSummaryDto>("api/dashboard/summary", cancellationToken)
            ?? new DashboardSummaryDto(0, 0, 0, 0, 0, 0, [], [], [], []);
    }
}
