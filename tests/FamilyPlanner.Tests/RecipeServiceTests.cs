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

    [Fact]
    public async Task UpdateAsync_ShouldPersistEditedFieldsIngredientsStepsListsAndLinks()
    {
        // Arrange
        var unitService = new UnitService(_db, TestCurrentUserContext.Default);
        var recipeServiceWithUnits = new RecipeService(
            _db,
            TestCurrentUserContext.Default,
            _pantryService,
            NullLogger<RecipeService>.Instance,
            null,
            unitService);

        var listService = new RecipeListService(_db, TestCurrentUserContext.Default, NullLogger<RecipeListService>.Instance);
        var list1 = await listService.CreateAsync(new CreateRecipeListDto("Favoriten", "#4CAF50", "Lieblingsgerichte"));
        var list2 = await listService.CreateAsync(new CreateRecipeListDto("Schnell", "#2196F3", "Unter 30 Min"));

        var sideRecipe = await recipeServiceWithUnits.CreateAsync(new CreateRecipeDto(
            "Beilagensalat",
            "Frischer Salat",
            RecipeCategory.Salad,
            4,
            10,
            0,
            "1. Salat waschen",
            null,
            null,
            RecipeSourceType.Manual,
            [new RecipeIngredientDto(Guid.Empty, "Blattsalat", 1, "Stk", false)],
            [new RecipeStepDto(Guid.Empty, 1, string.Empty, "Salat waschen", null)]
        ));

        var created = await recipeServiceWithUnits.CreateAsync(new CreateRecipeDto(
            "Spaghetti Bolognese",
            "Alte Beschreibung",
            RecipeCategory.MainDish,
            4,
            15,
            45,
            "1. Hack anbraten",
            null,
            "https://example.com/alt",
            RecipeSourceType.Manual,
            [
                new RecipeIngredientDto(Guid.Empty, "Spaghetti", 500, "g", false, "Pasta"),
                new RecipeIngredientDto(Guid.Empty, "Hackfleisch", 400, "g", false, "Soße")
            ],
            [
                new RecipeStepDto(Guid.Empty, 1, "Soße", "Hack anbraten", null)
            ],
            [list1.Id],
            "Alter Tipp",
            "Alte Notiz",
            false,
            [sideRecipe.Id]
        ));

        // Act: Rezept vollständig bearbeiten (inkl. bestehender Liste, neuer Liste, neuer Einheit und geändertem Schritt)
        var updateDto = new UpdateRecipeDto(
            "Spaghetti Bolognese Spezial",
            "Neue Beschreibung",
            RecipeCategory.MainDish,
            6,
            20,
            50,
            "1. Zwiebeln anbraten\n\n2. Hackfleisch zugeben",
            "/uploads/recipes/test.jpg",
            "https://example.com/neu",
            [
                new RecipeIngredientDto(created.Ingredients[0].Id, "Spaghetti", 600, "g", false, "Pasta"),
                new RecipeIngredientDto(Guid.NewGuid(), "Zwiebeln", 2, "Knolle", false, "Soße")
            ],
            [
                new RecipeStepDto(created.Steps![0].Id, 1, "Soße", "Zwiebeln anbraten", "3 Min. / 120°C / Stufe 1"),
                new RecipeStepDto(Guid.NewGuid(), 2, "Soße", "Hackfleisch zugeben", null)
            ],
            [list1.Id, list2.Id],
            "Neuer Tipp",
            "Neue Notiz",
            true,
            [sideRecipe.Id]
        );

        var updated = await recipeServiceWithUnits.UpdateAsync(created.Id, updateDto);

        // Assert
        Assert.NotNull(updated);
        Assert.Equal("Spaghetti Bolognese Spezial", updated.Title);
        Assert.Equal("Neue Beschreibung", updated.Description);
        Assert.Equal(6, updated.Servings);
        Assert.Equal(20, updated.PreparationTimeMinutes);
        Assert.Equal(50, updated.CookingTimeMinutes);
        Assert.Equal("/uploads/recipes/test.jpg", updated.ImageUrl);
        Assert.Equal("https://example.com/neu", updated.SourceUrl);
        Assert.Equal("Neuer Tipp", updated.Tips);
        Assert.Equal("Neue Notiz", updated.PersonalNotes);
        Assert.True(updated.IsThermomix);
        Assert.Equal(2, updated.Ingredients.Count);
        Assert.Equal("Spaghetti", updated.Ingredients[0].Name);
        Assert.Equal(600, updated.Ingredients[0].Quantity);
        Assert.Equal("Zwiebeln", updated.Ingredients[1].Name);
        Assert.Equal(2, updated.Steps!.Count);
        Assert.Equal("Zwiebeln anbraten", updated.Steps[0].Instruction);
        Assert.Equal("3 Min. / 120°C / Stufe 1", updated.Steps[0].ThermomixSettings);
        Assert.Equal(2, updated.Lists!.Count);
        Assert.Single(updated.LinkedRecipes!);
        Assert.Equal(sideRecipe.Id, updated.LinkedRecipes![0].Id);
    }

    [Fact]
    public async Task UpdateAsync_WithoutUnitService_ShouldPersistIngredientsAndSteps()
    {
        // Arrange
        var created = await _recipeService.CreateAsync(new CreateRecipeDto(
            "Pfannkuchen",
            "Einfaches Grundrezept",
            RecipeCategory.MainDish,
            4,
            10,
            15,
            "1. Teig rühren",
            null,
            null,
            RecipeSourceType.Manual,
            [
                new RecipeIngredientDto(Guid.Empty, "Mehl", 250, "g", false),
                new RecipeIngredientDto(Guid.Empty, "Milch", 500, "ml", false)
            ],
            [
                new RecipeStepDto(Guid.Empty, 1, string.Empty, "Teig rühren", null)
            ]
        ));

        // Act
        var updated = await _recipeService.UpdateAsync(created.Id, new UpdateRecipeDto(
            "Pfannkuchen mit Vanille",
            "Verfeinertes Grundrezept",
            RecipeCategory.Dessert,
            6,
            15,
            20,
            "1. Teig rühren\n\n2. Ausbacken",
            null,
            null,
            [
                new RecipeIngredientDto(created.Ingredients[0].Id, "Mehl", 300, "g", false),
                new RecipeIngredientDto(Guid.NewGuid(), "Vanillezucker", 1, "Päckchen", false)
            ],
            [
                new RecipeStepDto(created.Steps![0].Id, 1, string.Empty, "Teig glatt rühren", null),
                new RecipeStepDto(Guid.NewGuid(), 2, string.Empty, "Goldbraun ausbacken", null)
            ],
            [],
            "Warm servieren",
            "Mit Apfelmus",
            false,
            []
        ));

        // Assert
        Assert.NotNull(updated);
        Assert.Equal("Pfannkuchen mit Vanille", updated.Title);
        Assert.Equal(RecipeCategory.Dessert, updated.Category);
        Assert.Equal(2, updated.Ingredients.Count);
        Assert.Equal("Vanillezucker", updated.Ingredients[1].Name);
        Assert.Equal(2, updated.Steps!.Count);
        Assert.Equal("Goldbraun ausbacken", updated.Steps[1].Instruction);
    }

    [Fact]
    public async Task UpdateAsync_ShouldSupportConsecutiveEditsAndRemovals_AcrossFreshDbContexts()
    {
        // Arrange: Gemeinsame In-Memory-SQLite-Verbindung mit getrennten DbContext-Instanzen (wie bei echten HTTP-Requests)
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection("DataSource=:memory:");
        connection.Open();
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        await using (var setupDb = new AppDbContext(options))
        {
            setupDb.Database.EnsureCreated();
            setupDb.FamilyGroups.Add(new Domain.Entities.FamilyGroup
            {
                Id = TestCurrentUserContext.DefaultGroupId,
                Name = "Test Familie"
            });
            await setupDb.SaveChangesAsync();
        }

        Guid list1Id;
        Guid list2Id;
        Guid child1Id;
        Guid child2Id;
        Guid recipeId;

        await using (var db1 = new AppDbContext(options))
        {
            var pantry = new PantryService(db1, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
            var units = new UnitService(db1, TestCurrentUserContext.Default);
            var recipes = new RecipeService(db1, TestCurrentUserContext.Default, pantry, NullLogger<RecipeService>.Instance, null, units);
            var lists = new RecipeListService(db1, TestCurrentUserContext.Default, NullLogger<RecipeListService>.Instance);

            list1Id = (await lists.CreateAsync(new CreateRecipeListDto("Liste A", "#4CAF50", ""))).Id;
            list2Id = (await lists.CreateAsync(new CreateRecipeListDto("Liste B", "#FF9800", ""))).Id;

            child1Id = (await recipes.CreateAsync(new CreateRecipeDto(
                "Soße A", "", RecipeCategory.MainDish, 4, 5, 10, "Kochen", null, null, RecipeSourceType.Manual, []))).Id;
            child2Id = (await recipes.CreateAsync(new CreateRecipeDto(
                "Beilage B", "", RecipeCategory.MainDish, 4, 5, 10, "Kochen", null, null, RecipeSourceType.Manual, []))).Id;

            var created = await recipes.CreateAsync(new CreateRecipeDto(
                "Hauptgericht",
                "Initial",
                RecipeCategory.MainDish,
                4,
                15,
                30,
                "1. Zubereiten",
                null,
                null,
                RecipeSourceType.Manual,
                [new RecipeIngredientDto(Guid.Empty, "Kartoffeln", 800, "g", false)],
                [new RecipeStepDto(Guid.Empty, 1, string.Empty, "Zubereiten", null)],
                [list1Id, list2Id],
                "",
                "",
                false,
                [child1Id, child2Id]
            ));
            recipeId = created.Id;
        }

        // Act 1: Erste Bearbeitung im frischen DbContext (Liste entfernen, Reihenfolge der Teilrezepte tauschen)
        await using (var db2 = new AppDbContext(options))
        {
            var pantry = new PantryService(db2, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
            var units = new UnitService(db2, TestCurrentUserContext.Default);
            var recipes = new RecipeService(db2, TestCurrentUserContext.Default, pantry, NullLogger<RecipeService>.Instance, null, units);

            var updated1 = await recipes.UpdateAsync(recipeId, new UpdateRecipeDto(
                "Hauptgericht v2",
                "Geändert",
                RecipeCategory.MainDish,
                4,
                15,
                25,
                "1. Schritt 1",
                null,
                null,
                [new RecipeIngredientDto(Guid.NewGuid(), "Kartoffeln", 1, "kg", false)],
                [new RecipeStepDto(Guid.NewGuid(), 1, string.Empty, "Schritt 1", null)],
                [list2Id],
                "Tipp 1",
                "Notiz 1",
                true,
                [child2Id, child1Id]
            ));

            Assert.NotNull(updated1);
            Assert.Equal("Hauptgericht v2", updated1.Title);
            Assert.Single(updated1.Lists!);
            Assert.Equal(list2Id, updated1.Lists![0].Id);
            Assert.Equal(2, updated1.LinkedRecipes!.Count);
            Assert.Equal(child2Id, updated1.LinkedRecipes[0].Id);
            Assert.Equal(child1Id, updated1.LinkedRecipes[1].Id);
        }

        // Act 2: Zweite Bearbeitung im frischen DbContext (alle Listen & Teilrezepte entfernen)
        await using (var db3 = new AppDbContext(options))
        {
            var pantry = new PantryService(db3, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
            var units = new UnitService(db3, TestCurrentUserContext.Default);
            var recipes = new RecipeService(db3, TestCurrentUserContext.Default, pantry, NullLogger<RecipeService>.Instance, null, units);

            var updated2 = await recipes.UpdateAsync(recipeId, new UpdateRecipeDto(
                "Hauptgericht v3",
                "Final",
                RecipeCategory.MainDish,
                2,
                10,
                20,
                string.Empty,
                null,
                null,
                [],
                [],
                [],
                string.Empty,
                string.Empty,
                false,
                []
            ));

            Assert.NotNull(updated2);
            Assert.Equal("Hauptgericht v3", updated2.Title);
            Assert.Empty(updated2.Ingredients);
            Assert.Empty(updated2.Steps!);
            Assert.Empty(updated2.Lists!);
            Assert.Empty(updated2.LinkedRecipes!);
        }
    }

    [Fact]
    public async Task UpdateAsync_ShouldReturnNull_WhenRecipeDoesNotExist()
    {
        var result = await _recipeService.UpdateAsync(Guid.NewGuid(), new UpdateRecipeDto(
            "Unbekannt",
            "",
            RecipeCategory.MainDish,
            4,
            10,
            10,
            "",
            null,
            null,
            []
        ));

        Assert.Null(result);
    }
}
