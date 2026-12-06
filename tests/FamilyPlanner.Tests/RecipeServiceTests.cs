using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class RecipeServiceTests
{
    private readonly AppDbContext _db;
    private readonly PantryService _pantryService;
    private readonly RecipeService _recipeService;

    public RecipeServiceTests()
    {
        _db = TestDbContextFactory.Create();
        _pantryService = new PantryService(_db, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
        _recipeService = new RecipeService(_db, TestCurrentUserContext.Default, _pantryService, NullLogger<RecipeService>.Instance);
    }

    [Fact]
    public async Task CreateAsync_ShouldSaveRecipeWithIngredients()
    {
        // Arrange
        var dto = new CreateRecipeDto(
            "Spaghetti Bolognese",
            "Klassische italienische Hackfleischsauce",
            RecipeCategory.MainDish,
            4,
            20,
            60,
            "1. Hack anbraten\n2. Tomaten zugeben\n3. Köcheln lassen",
            null,
            null,
            RecipeSourceType.Manual,
            new List<RecipeIngredientDto>
            {
                new(Guid.Empty, "Rinderhackfleisch", 500, "g", false),
                new(Guid.Empty, "Passierte Tomaten", 800, "g", false),
                new(Guid.Empty, "Spaghetti", 500, "g", false)
            }
        );

        // Act
        var created = await _recipeService.CreateAsync(dto);

        // Assert
        Assert.NotNull(created);
        Assert.Equal("Spaghetti Bolognese", created.Title);
        Assert.Equal(3, created.Ingredients.Count);
        Assert.Equal(0, created.TimesCooked);
        Assert.Null(created.LastCookedDate);
    }

    [Fact]
    public async Task CookRecipeAsync_ShouldDeductIngredientsFromPantry_AndIncrementCookCount()
    {
        // Arrange: Stock pantry
        await _pantryService.CreateAsync(new CreatePantryItemDto("Spaghetti", 1000, "g", "Nudeln", StorageLocation.Pantry, 200, null, string.Empty));
        await _pantryService.CreateAsync(new CreatePantryItemDto("Rinderhackfleisch", 600, "g", "Fleisch", StorageLocation.Fridge, 0, null, string.Empty));
        await _pantryService.CreateAsync(new CreatePantryItemDto("Passierte Tomaten", 1000, "g", "Konserven", StorageLocation.Pantry, 200, null, string.Empty));

        var recipe = await _recipeService.CreateAsync(new CreateRecipeDto(
            "Spaghetti Bolognese",
            "Klassiker",
            RecipeCategory.MainDish,
            4,
            15,
            45,
            "Kochen",
            null,
            null,
            RecipeSourceType.Manual,
            new List<RecipeIngredientDto>
            {
                new(Guid.Empty, "Spaghetti", 500, "g", false),
                new(Guid.Empty, "Rinderhackfleisch", 500, "g", false),
                new(Guid.Empty, "Passierte Tomaten", 400, "g", false)
            }
        ));

        // Act: Cook recipe
        var result = await _recipeService.CookRecipeAsync(recipe.Id);

        // Assert
        Assert.True(result.Success);

        // Verify pantry deductions
        var spaghetti = await _db.PantryItems.FirstAsync(p => p.Name.ToLower() == "spaghetti");
        Assert.Equal(500, spaghetti.Quantity); // 1000 - 500

        var hack = await _db.PantryItems.FirstAsync(p => p.Name.ToLower() == "rinderhackfleisch");
        Assert.Equal(100, hack.Quantity); // 600 - 500

        var tomaten = await _db.PantryItems.FirstAsync(p => p.Name.ToLower() == "passierte tomaten");
        Assert.Equal(600, tomaten.Quantity); // 1000 - 400

        // Verify recipe cook count & date
        var updatedRecipe = await _recipeService.GetByIdAsync(recipe.Id);
        Assert.NotNull(updatedRecipe);
        Assert.Equal(1, updatedRecipe.TimesCooked);
        Assert.NotNull(updatedRecipe.LastCookedDate);
    }
}
