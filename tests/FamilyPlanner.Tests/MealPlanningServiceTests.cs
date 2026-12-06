using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class MealPlanningServiceTests
{
    private readonly AppDbContext _db;
    private readonly MealPlanningService _mealPlanningService;

    public MealPlanningServiceTests()
    {
        _db = TestDbContextFactory.Create();
        var pantryService = new PantryService(_db, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
        var recipeService = new RecipeService(_db, TestCurrentUserContext.Default, pantryService, NullLogger<RecipeService>.Instance);
        _mealPlanningService = new MealPlanningService(_db, TestCurrentUserContext.Default, recipeService, NullLogger<MealPlanningService>.Instance);
    }

    [Fact]
    public async Task GenerateWeeklyPlanAsync_ShouldCreateItemsForRequestedDays()
    {
        // Arrange: Add 5 recipes with various LastCookedDate dates
        _db.Recipes.AddRange(
            new Recipe
            {
                Id = Guid.NewGuid(),
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Title = "Kartoffelsuppe",
                Category = RecipeCategory.Soup,
                LastCookedDate = DateTime.UtcNow.AddDays(-60), // Long ago -> High weight (60)
                TimesCooked = 3
            },
            new Recipe
            {
                Id = Guid.NewGuid(),
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Title = "Lasagne",
                Category = RecipeCategory.MainDish,
                LastCookedDate = DateTime.UtcNow.AddDays(-2), // Cooked 2 days ago -> Low weight (2)
                TimesCooked = 10
            },
            new Recipe
            {
                Id = Guid.NewGuid(),
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Title = "Gemüse-Curry",
                Category = RecipeCategory.MainDish,
                LastCookedDate = null, // Never cooked -> Highest weight (100)
                TimesCooked = 0
            },
            new Recipe
            {
                Id = Guid.NewGuid(),
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Title = "Pfannkuchen",
                Category = RecipeCategory.Dessert,
                LastCookedDate = DateTime.UtcNow.AddDays(-30), // 30 days ago
                TimesCooked = 5
            }
        );
        await _db.SaveChangesAsync();

        var request = new GenerateMealPlanRequestDto(
            Year: 2026,
            CalendarWeek: 49,
            MainDishCount: 7,
            TargetDays: null
        );

        // Act: Generate plan for 7 days
        var plan = await _mealPlanningService.GenerateWeeklyPlanAsync(request);

        // Assert
        Assert.NotNull(plan);
        Assert.Equal(2026, plan.Year);
        Assert.Equal(49, plan.CalendarWeek);
        Assert.Equal(7, plan.Items.Count);

        // Every generated item should have a recipe assigned
        Assert.All(plan.Items, item => Assert.NotNull(item.RecipeId));
    }

    [Fact]
    public async Task GenerateWeeklyPlanAsync_WeightedSelectionPrefersRecipesCookedLongAgoOrNever()
    {
        // Statistical verification of weighting:
        // Recipe A: Never cooked (Weight 100)
        // Recipe B: Cooked yesterday (Weight 1)
        var recipeNever = new Recipe
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Title = "NieGekocht",
            Category = RecipeCategory.MainDish,
            LastCookedDate = null,
            TimesCooked = 0
        };

        var recipeRecent = new Recipe
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Title = "GesternGekocht",
            Category = RecipeCategory.MainDish,
            LastCookedDate = DateTime.UtcNow.AddDays(-1),
            TimesCooked = 20
        };

        _db.Recipes.AddRange(recipeNever, recipeRecent);
        await _db.SaveChangesAsync();

        int neverCount = 0;
        int recentCount = 0;
        int trials = 50;

        for (int i = 0; i < trials; i++)
        {
            var singlePlan = await _mealPlanningService.GenerateWeeklyPlanAsync(new GenerateMealPlanRequestDto(
                Year: 2026 + i,
                CalendarWeek: 1,
                MainDishCount: 1,
                TargetDays: new List<DayOfWeek> { DayOfWeek.Monday }
            ));

            var chosenId = singlePlan.Items[0].RecipeId;
            if (chosenId == recipeNever.Id) neverCount++;
            else if (chosenId == recipeRecent.Id) recentCount++;
        }

        // With weight 100 vs 1, recipeNever should be chosen vastly more frequently (>70% of trials)
        Assert.True(neverCount > 35, $"Expected recipeNever to be selected majority of time, but got {neverCount}/{trials}");
    }
}
