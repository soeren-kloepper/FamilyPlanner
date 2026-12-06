namespace FamilyPlanner.Application.Common.Interfaces;

/// <summary>
/// Stellt die Identität und Familiengruppe des aktuell angemeldeten Benutzers bereit.
/// </summary>
public interface ICurrentUserContext
{
    Guid? UserId { get; }

    Guid? FamilyGroupId { get; }

    Guid? FamilyMemberId { get; }

    string? Email { get; }

    string? Name { get; }

    bool IsAuthenticated { get; }

    Guid GetRequiredFamilyGroupId();
}
