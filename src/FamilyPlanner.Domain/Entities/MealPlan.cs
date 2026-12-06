using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Wöchentlicher Essensplan für die Familie.
/// </summary>
public sealed class MealPlan : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public int Year { get; set; } = DateTime.UtcNow.Year;

    public int CalendarWeek { get; set; }

    public DateTime StartDate { get; set; }

    public DateTime EndDate { get; set; }

    public string Notes { get; set; } = string.Empty;

    public List<MealPlanItem> Items { get; set; } = [];

    public List<MealPlanDayAbsence> DayAbsences { get; set; } = [];
}
