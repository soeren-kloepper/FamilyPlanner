using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IUnitService
{
    Task<List<MeasurementUnitDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<MeasurementUnitDto> EnsureUnitAsync(string name, CancellationToken cancellationToken = default);
}
