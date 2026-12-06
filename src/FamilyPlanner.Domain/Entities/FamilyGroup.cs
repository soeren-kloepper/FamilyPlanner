using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Familiengruppe (Mandant) für gemeinsame Kalender, Einkaufslisten, Vorräte und Rezepte.
/// </summary>
public sealed class FamilyGroup : BaseEntity
{
    public string Name { get; set; } = string.Empty;

    public Guid CreatedByUserId { get; set; }

    public TimeSpan BreakfastTime { get; set; } = new(8, 0, 0);

    public TimeSpan LunchTime { get; set; } = new(12, 0, 0);

    public TimeSpan DinnerTime { get; set; } = new(18, 0, 0);

    public Guid? MealPlanCalendarId { get; set; }

    public string? PostalCode { get; set; }

    public List<User> Users { get; set; } = [];

    public List<FamilyMember> Members { get; set; } = [];

    public List<FamilyInvitation> Invitations { get; set; } = [];

    public List<LinkedCalendar> LinkedCalendars { get; set; } = [];
}
