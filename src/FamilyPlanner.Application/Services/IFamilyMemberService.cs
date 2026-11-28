using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IFamilyMemberService
{
    Task<List<FamilyMemberDto>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default);

    Task<FamilyMemberDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<FamilyMemberDto> CreateAsync(CreateFamilyMemberDto dto, CancellationToken cancellationToken = default);

    Task<FamilyMemberDto?> UpdateAsync(Guid id, UpdateFamilyMemberDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);
}
