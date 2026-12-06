using FamilyPlanner.Domain.Common;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Terminkalender-Eintrag mit Zuordnung zu Familienmitgliedern und Google Kalender Sync.
/// </summary>
public sealed class CalendarEvent : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public Guid? LinkedCalendarId { get; set; }

    public LinkedCalendar? LinkedCalendar { get; set; }

    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public string Location { get; set; } = string.Empty;

    public DateTime StartTime { get; set; }

    public DateTime EndTime { get; set; }

    public bool IsAllDay { get; set; }

    public Guid? FamilyMemberId { get; set; }

    public FamilyMember? FamilyMember { get; set; }

    public Guid? MealPlanItemId { get; set; }

    public string? GoogleEventId { get; set; }

    public string? ColorHex { get; set; }

    public GoogleSyncStatus SyncStatus { get; set; } = GoogleSyncStatus.LocalOnly;

    public DateTime? LastSyncedAt { get; set; }
}
