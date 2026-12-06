using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.Services;

public sealed record CookRecipeResultDto(
    bool Success,
    string RecipeTitle,
    DateTime CookedAt,
    List<string> Warnings
);

public interface IRecipeService
{
    Task<List<RecipeDto>> GetAllAsync(
        string? searchTerm = null,
        RecipeCategory? category = null,
        CancellationToken cancellationToken = default);

    Task<RecipeDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<RecipeDto> CreateAsync(CreateRecipeDto dto, CancellationToken cancellationToken = default);

    Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeDto dto, CancellationToken cancellationToken = default);

    Task<RecipeDto?> UpdatePersonalNotesAsync(Guid id, string personalNotes, CancellationToken cancellationToken = default);

    Task<RecipeDto?> SetRatingAsync(Guid recipeId, SetRecipeRatingDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kocht ein Rezept: Zieht die Zutaten aus dem Vorrat ab und aktualisiert das LastCookedDate sowie die Kochhäufigkeit.
    /// </summary>
    Task<CookRecipeResultDto> CookRecipeAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default);

    /// <summary>
    /// Überträgt die Zutaten eines Rezepts direkt auf die Einkaufsliste (unter Berücksichtigung des aktuellen Vorrats).
    /// </summary>
    Task<int> AddMissingIngredientsToShoppingListAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default);

    Task<string?> UploadImageAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default);
}
