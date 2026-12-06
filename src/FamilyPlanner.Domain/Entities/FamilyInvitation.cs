using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Einladung per E-Mail zum Beitritt in eine Familiengruppe.
/// </summary>
public sealed class FamilyInvitation : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public FamilyGroup? FamilyGroup { get; set; }

    public string Email { get; set; } = string.Empty;

    public Guid InvitedByUserId { get; set; }

    public string Token { get; set; } = Guid.NewGuid().ToString("N");

    public bool IsAccepted { get; set; }

    public DateTime? AcceptedAt { get; set; }

    public DateTime ExpiresAt { get; set; } = DateTime.UtcNow.AddDays(14);
}
