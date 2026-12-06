using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Verknüpfter Google Kalender (persönlich oder gemeinsam/abonniert, z. B. Familienkalender, Abfallkalender, BVB Spiele).
/// </summary>
public sealed class LinkedCalendar : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public FamilyGroup? FamilyGroup { get; set; }

    public Guid OwnerUserId { get; set; }

    public User? OwnerUser { get; set; }

    public Guid? FamilyMemberId { get; set; }

    public FamilyMember? FamilyMember { get; set; }

    public string GoogleCalendarId { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string ColorHex { get; set; } = "#4CAF50";

    public bool IsShared { get; set; }

    public bool IsReadOnly { get; set; }

    public bool IsEnabled { get; set; } = true;

    public List<CalendarEvent> Events { get; set; } = [];
}
