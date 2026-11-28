using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface ITimetableService
{
    Task<List<TimetableEntryDto>> GetByMemberAsync(Guid familyMemberId, CancellationToken cancellationToken = default);

    Task<List<TimetableEntryDto>> GetAllAsync(CancellationToken cancellationToken = default);

    Task<TimetableEntryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<TimetableEntryDto> CreateAsync(CreateTimetableEntryDto dto, CancellationToken cancellationToken = default);

    Task<TimetableEntryDto?> UpdateAsync(Guid id, UpdateTimetableEntryDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
