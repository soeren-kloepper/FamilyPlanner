using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Verknüpfung eines Hauptrezepts mit einem eigenständigen Teilrezept (z. B. Beilage oder Soße).
/// </summary>
public sealed class RecipeLink : BaseEntity
{
    public Guid ParentRecipeId { get; set; }

    public Recipe ParentRecipe { get; set; } = null!;

    public Guid ChildRecipeId { get; set; }

    public Recipe ChildRecipe { get; set; } = null!;

    public int SortOrder { get; set; }
}
