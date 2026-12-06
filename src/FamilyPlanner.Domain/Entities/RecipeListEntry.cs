using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Zuordnung eines Rezepts zu einer Rezeptliste.
/// </summary>
public sealed class RecipeListEntry : BaseEntity
{
    public Guid RecipeListId { get; set; }

    public RecipeList? RecipeList { get; set; }

    public Guid RecipeId { get; set; }

    public Recipe? Recipe { get; set; }
}
