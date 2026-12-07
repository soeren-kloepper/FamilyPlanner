using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Benutzerkonto für Anmeldung und Rechteverwaltung.
/// </summary>
public sealed class User : BaseEntity
{
    public string Email { get; set; } = string.Empty;

    public string PasswordHash { get; set; } = string.Empty;

    public string FirstName { get; set; } = string.Empty;

    public string LastName { get; set; } = string.Empty;

    public string Role { get; set; } = "User";

    public bool IsActive { get; set; } = true;

    public Guid? FamilyMemberId { get; set; }

    public FamilyMember? FamilyMember { get; set; }

    public Guid? FamilyGroupId { get; set; }

    public FamilyGroup? FamilyGroup { get; set; }

    public string? GoogleSubjectId { get; set; }

    public string? GoogleAccessToken { get; set; }

    public string? GoogleRefreshToken { get; set; }

    public DateTime? GoogleTokenExpiresAt { get; set; }

    public string? AppRefreshToken { get; set; }

    public DateTime? AppRefreshTokenExpiresAt { get; set; }

    public DateTime? LastLoginAt { get; set; }
}
