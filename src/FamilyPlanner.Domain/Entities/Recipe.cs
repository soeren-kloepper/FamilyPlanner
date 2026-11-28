using FamilyPlanner.Domain.Common;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Domain.Entities;

/// <summary>
/// Kochrezept mit Zutatenliste, Kochanleitung und Herkunftsnachweis.
/// </summary>
public sealed class Recipe : BaseEntity
{
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public RecipeCategory Category { get; set; } = RecipeCategory.MainDish;

    public int Servings { get; set; } = 4;

    public int PreparationTimeMinutes { get; set; } = 15;

    public int CookingTimeMinutes { get; set; } = 30;

    public string Instructions { get; set; } = string.Empty;

    public string? ImageUrl { get; set; }

    public string? SourceUrl { get; set; }

    public RecipeSourceType SourceType { get; set; } = RecipeSourceType.Manual;

    public string? OriginalSourceHtml { get; set; }

    public DateTime? LastCookedDate { get; set; }

    public int TimesCooked { get; set; }

    public List<RecipeIngredient> Ingredients { get; set; } = [];
}
