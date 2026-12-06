using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Sterne-Bewertung (0 bis 5) eines Rezepts durch ein Familienmitglied.
/// </summary>
public sealed class RecipeRating : BaseEntity
{
    public Guid RecipeId { get; set; }

    public Recipe? Recipe { get; set; }

    public Guid FamilyMemberId { get; set; }

    public FamilyMember? FamilyMember { get; set; }

    public int Stars { get; set; }
}
