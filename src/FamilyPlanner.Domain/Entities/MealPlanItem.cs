using FamilyPlanner.Domain.Common;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Geplante Mahlzeit an einem Wochentag.
/// </summary>
public sealed class MealPlanItem : BaseEntity
{
    public Guid MealPlanId { get; set; }

    public MealPlan? MealPlan { get; set; }

    public DateTime Date { get; set; }

    public DayOfWeek DayOfWeek { get; set; }

    public MealType MealType { get; set; } = MealType.Dinner;

    public Guid? RecipeId { get; set; }

    public Recipe? Recipe { get; set; }

    public string CustomTitle { get; set; } = string.Empty;

    public int Servings { get; set; } = 4;

    public string Notes { get; set; } = string.Empty;

    public bool IsCooked { get; set; }

    public DateTime? CookedAt { get; set; }
}
