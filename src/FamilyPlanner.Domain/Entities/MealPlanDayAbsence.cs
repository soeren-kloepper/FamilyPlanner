using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Markiert ein Familienmitglied als an einem bestimmten Wochentag des Essensplans abwesend (isst nicht mit).
/// </summary>
public sealed class MealPlanDayAbsence : BaseEntity
{
    public Guid MealPlanId { get; set; }

    public MealPlan? MealPlan { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public Guid FamilyMemberId { get; set; }

    public FamilyMember? FamilyMember { get; set; }
}
