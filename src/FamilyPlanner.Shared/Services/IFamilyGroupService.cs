using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IFamilyGroupService
{
    Task<FamilyGroupDto?> GetCurrentGroupAsync(CancellationToken cancellationToken = default);

    Task<FamilyGroupDto?> RenameGroupAsync(string name, CancellationToken cancellationToken = default);

    Task<FamilyGroupDto?> UpdateMealSettingsAsync(UpdateMealSettingsDto dto, CancellationToken cancellationToken = default);

    Task<FamilyInvitationDto> CreateInvitationAsync(string email, CancellationToken cancellationToken = default);

    Task<bool> RevokeInvitationAsync(Guid invitationId, CancellationToken cancellationToken = default);
}
