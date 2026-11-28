namespace FamilyPlanner.Domain.Common;

/// <summary>
/// Basisklasse für alle Domänenentitäten mit eindeutiger Identifikation.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public DateTime? UpdatedAt { get; set; }
}
