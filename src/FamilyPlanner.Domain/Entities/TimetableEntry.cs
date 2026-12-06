using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Eintrag im Schul- bzw. Wochenstundenplan eines Familienmitglieds.
/// </summary>
public sealed class TimetableEntry : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public Guid FamilyMemberId { get; set; }

    public FamilyMember? FamilyMember { get; set; }

    public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;

    public int PeriodNumber { get; set; } = 1;

    public TimeSpan StartTime { get; set; } = new(8, 0, 0);

    public TimeSpan EndTime { get; set; } = new(8, 45, 0);

    public string Subject { get; set; } = string.Empty;

    public string Room { get; set; } = string.Empty;

    public string Teacher { get; set; } = string.Empty;

    public string ColorHex { get; set; } = "#4CAF50";

    public string Notes { get; set; } = string.Empty;
}
