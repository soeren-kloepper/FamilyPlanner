using FamilyPlanner.Domain.Common;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Benutzerdefinierte Rezeptliste / Sammlung, die als Tag an Rezepten angezeigt wird.
/// </summary>
public sealed class RecipeList : BaseEntity
{
    public Guid FamilyGroupId { get; set; }

    public string Name { get; set; } = string.Empty;

    public string ColorHex { get; set; } = "#4CAF50";

    public string Description { get; set; } = string.Empty;

    public bool ForBreakfast { get; set; }

    public bool ForLunch { get; set; }

    public bool ForDinner { get; set; }

    public List<RecipeListEntry> Entries { get; set; } = [];
}
