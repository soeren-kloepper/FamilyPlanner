using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Familienmitglied mit individueller Farbkodierung und Kalenderzuordnung.
/// </summary>
public sealed class FamilyMember : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public FamilyGroup? FamilyGroup { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Role { get; set; } = "Mitglied";

    public string ColorHex { get; set; } = "#4CAF50";

    public string Icon { get; set; } = "Person";

    public string? Email { get; set; }

    public string? GoogleCalendarId { get; set; }

    public DateTime? BirthDate { get; set; }

    public bool IsStudent { get; set; }

    public bool IsActive { get; set; } = true;

    public List<CalendarEvent> Events { get; set; } = [];

    public List<TimetableEntry> TimetableEntries { get; set; } = [];
}
