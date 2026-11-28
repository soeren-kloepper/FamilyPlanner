using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class RecipeService : IRecipeService
{
    private readonly IAppDbContext _db;
    private readonly IPantryService _pantryService;
    private readonly ILogger<RecipeService> _logger;

    public RecipeService(
        IAppDbContext db,
        IPantryService pantryService,
        ILogger<RecipeService> logger)
    {
        _db = db;
        _pantryService = pantryService;
        _logger = logger;
    }

    public async Task<List<RecipeDto>> GetAllAsync(
        string? searchTerm = null,
        RecipeCategory? category = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<Recipe> query = _db.Recipes
            .Include(r => r.Ingredients)
            .AsNoTracking();

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim().ToLower();
            query = query.Where(r => r.Title.ToLower().Contains(term) || r.Description.ToLower().Contains(term));
        }

        if (category.HasValue)
        {
            query = query.Where(r => r.Category == category.Value);
        }

        var recipes = await query
            .OrderBy(r => r.Title)
            .ToListAsync(cancellationToken);

        List<RecipeDto> result = [];
        foreach (var r in recipes)
        {
            result.Add(MapToDto(r));
        }

        return result;
    }

    public async Task<RecipeDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (recipe is null)
        {
            return null;
        }

        return MapToDto(recipe);
    }

    public async Task<RecipeDto> CreateAsync(CreateRecipeDto dto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Neues Rezept '{Title}' wird angelegt.", dto.Title);

        Recipe recipe = new()
        {
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            Category = dto.Category,
            Servings = dto.Servings > 0 ? dto.Servings : 4,
            PreparationTimeMinutes = dto.PreparationTimeMinutes,
            CookingTimeMinutes = dto.CookingTimeMinutes,
            Instructions = dto.Instructions.Trim(),
            ImageUrl = dto.ImageUrl,
            SourceUrl = dto.SourceUrl,
            SourceType = dto.SourceType,
            TimesCooked = 0,
            LastCookedDate = null
        };

        foreach (var ing in dto.Ingredients)
        {
            recipe.Ingredients.Add(new RecipeIngredient
            {
                Name = ing.Name.Trim(),
                Quantity = ing.Quantity,
                Unit = ing.Unit.Trim(),
                IsOptional = ing.IsOptional
            });
        }

        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezept '{Title}' erfolgreich mit ID {Id} gespeichert.", recipe.Title, recipe.Id);

        return await GetByIdAsync(recipe.Id, cancellationToken) ?? MapToDto(recipe);
    }

    public async Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeDto dto, CancellationToken cancellationToken = default)
    {
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (recipe is null)
        {
            _logger.LogWarning("Rezept mit ID {Id} nicht gefunden.", id);
            return null;
        }

        recipe.Title = dto.Title.Trim();
        recipe.Description = dto.Description.Trim();
        recipe.Category = dto.Category;
        recipe.Servings = dto.Servings > 0 ? dto.Servings : 4;
        recipe.PreparationTimeMinutes = dto.PreparationTimeMinutes;
        recipe.CookingTimeMinutes = dto.CookingTimeMinutes;
        recipe.Instructions = dto.Instructions.Trim();
        recipe.ImageUrl = dto.ImageUrl;
        recipe.SourceUrl = dto.SourceUrl;
        recipe.UpdatedAt = DateTime.UtcNow;

        // Zutaten aktualisieren: Alte entfernen und neue hinzufügen
        recipe.Ingredients.Clear();
        foreach (var ing in dto.Ingredients)
        {
            recipe.Ingredients.Add(new RecipeIngredient
            {
                RecipeId = recipe.Id,
                Name = ing.Name.Trim(),
                Quantity = ing.Quantity,
                Unit = ing.Unit.Trim(),
                IsOptional = ing.IsOptional
            });
        }

        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(recipe.Id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        if (recipe is null)
        {
            return false;
        }

        _db.Recipes.Remove(recipe);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezept mit ID {Id} gelöscht.", id);
        return true;
    }

    public async Task<CookRecipeResultDto> CookRecipeAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default)
    {
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == recipeId, cancellationToken);

        if (recipe is null)
        {
            throw new InvalidOperationException($"Das Rezept mit ID {recipeId} wurde nicht gefunden.");
        }

        _logger.LogInformation("Rezept '{Title}' wird gekocht für {Servings} Portionen.", recipe.Title, servings);

        decimal ratio = recipe.Servings > 0 ? (decimal)servings / recipe.Servings : 1.0m;

        List<RecipeIngredientDto> ingDtos = [];
        foreach (var ing in recipe.Ingredients)
        {
            ingDtos.Add(new RecipeIngredientDto(ing.Id, ing.Name, ing.Quantity, ing.Unit, ing.IsOptional));
        }

        // Zutaten aus Vorratskammer abbuchen
        List<string> warnings = await _pantryService.DeductIngredientsAsync(ingDtos, ratio, cancellationToken);

        // Historie & Statistik aktualisieren
        recipe.TimesCooked++;
        recipe.LastCookedDate = DateTime.UtcNow;
        recipe.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezept '{Title}' erfolgreich gekocht. Gesamtanzahl: {TimesCooked}.", recipe.Title, recipe.TimesCooked);

        return new CookRecipeResultDto(
            true,
            recipe.Title,
            DateTime.UtcNow,
            warnings
        );
    }

    public async Task<int> AddMissingIngredientsToShoppingListAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default)
    {
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == recipeId, cancellationToken);

        if (recipe is null)
        {
            return 0;
        }

        decimal ratio = recipe.Servings > 0 ? (decimal)servings / recipe.Servings : 1.0m;
        int addedCount = 0;

        foreach (var ing in recipe.Ingredients)
        {
            decimal needed = ing.Quantity * ratio;
            string trimmedName = ing.Name.Trim();

            // Prüfe aktuellen Vorrat
            var pantryItem = await _db.PantryItems.AsNoTracking()
                .FirstOrDefaultAsync(p => p.Name.ToLower() == trimmedName.ToLower(), cancellationToken);

            decimal currentStock = pantryItem?.Quantity ?? 0;
            if (currentStock < needed)
            {
                decimal buyQuantity = needed - currentStock;

                _db.ShoppingListItems.Add(new ShoppingListItem
                {
                    Name = trimmedName,
                    Quantity = buyQuantity,
                    Unit = ing.Unit.Trim(),
                    Category = "Zutaten",
                    Note = $"Für Rezept '{recipe.Title}'",
                    IsPurchased = false
                });

                addedCount++;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("{Count} fehlende Zutaten für Rezept '{Title}' zur Einkaufsliste hinzugefügt.", addedCount, recipe.Title);

        return addedCount;
    }

    private static RecipeDto MapToDto(Recipe r)
    {
        List<RecipeIngredientDto> ingDtos = [];
        foreach (var ing in r.Ingredients)
        {
            ingDtos.Add(new RecipeIngredientDto(
                ing.Id,
                ing.Name,
                ing.Quantity,
                ing.Unit,
                ing.IsOptional
            ));
        }

        return new RecipeDto(
            r.Id,
            r.Title,
            r.Description,
            r.Category,
            r.Servings,
            r.PreparationTimeMinutes,
            r.CookingTimeMinutes,
            r.Instructions,
            r.ImageUrl,
            r.SourceUrl,
            r.SourceType,
            r.LastCookedDate,
            r.TimesCooked,
            ingDtos
        );
    }
}
