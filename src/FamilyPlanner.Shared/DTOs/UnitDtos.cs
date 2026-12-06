namespace FamilyPlanner.Application.DTOs;

public sealed record MeasurementUnitDto(
    Guid Id,
    string Name,
    int SortOrder
);

public sealed record EnsureMeasurementUnitDto(
    string Name
);
