using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IDashboardService
{
    Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default);
}
