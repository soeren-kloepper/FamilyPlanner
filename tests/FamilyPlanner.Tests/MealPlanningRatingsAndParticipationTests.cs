using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class MealPlanningRatingsAndParticipationTests
{
    private readonly AppDbContext _db;
    private readonly RecipeService _recipeService;
    private readonly MealPlanningService _mealPlanningService;

    public MealPlanningRatingsAndParticipationTests()
    {
        _db = TestDbContextFactory.Create();
        var pantryService = new PantryService(_db, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
        _recipeService = new RecipeService(_db, TestCurrentUserContext.Default, pantryService, NullLogger<RecipeService>.Instance);
        _mealPlanningService = new MealPlanningService(_db, TestCurrentUserContext.Default, _recipeService, NullLogger<MealPlanningService>.Instance);
    }

    [Fact]
    public async Task SetRatingAsync_ShouldStoreMemberRatingsAndComputeAverage()
    {
        var papa = new FamilyMember { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "Papa", IsActive = true };
        var mama = new FamilyMember { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "Mama", IsActive = true };
        var recipe = new Recipe { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Title = "Lasagne" };

        _db.FamilyMembers.AddRange(papa, mama);
        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync();

        var afterPapa = await _recipeService.SetRatingAsync(recipe.Id, new SetRecipeRatingDto(papa.Id, 0));
        Assert.NotNull(afterPapa);
        Assert.Equal(0.0, afterPapa.AverageRating);
        Assert.Equal(1, afterPapa.RatingCount);

        var afterMama = await _recipeService.SetRatingAsync(recipe.Id, new SetRecipeRatingDto(mama.Id, 5));
        Assert.NotNull(afterMama);
        Assert.Equal(2.5, afterMama.AverageRating);
        Assert.Equal(2, afterMama.RatingCount);
    }

    [Fact]
    public async Task SetDayParticipation_AndMove_ShouldAdjustServingsForAttendingMembers()
    {
        var papa = new FamilyMember { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "Papa", IsActive = true };
        var mama = new FamilyMember { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "Mama", IsActive = true };
        var kind = new FamilyMember { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "Kind", IsActive = true };
        var recipe = new Recipe { Id = Guid.NewGuid(), FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Title = "Pfannkuchen", Servings = 4 };

        _db.FamilyMembers.AddRange(papa, mama, kind);
        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync();

        var plan = await _mealPlanningService.GetOrCreatePlanForWeekAsync(2026, 50);
        DateTime wednesday = plan.StartDate.Date.AddDays(2);
        DateTime friday = plan.StartDate.Date.AddDays(4);

        var fridayItem = await _mealPlanningService.AddPlanItemAsync(
            plan.Id,
            new AddMealPlanItemDto(friday, DayOfWeek.Friday, MealType.Dinner, recipe.Id, recipe.Title, 3, ""));

        var wednesdayItem = await _mealPlanningService.AddPlanItemAsync(
            plan.Id,
            new AddMealPlanItemDto(wednesday, DayOfWeek.Wednesday, MealType.Dinner, recipe.Id, recipe.Title, 3, ""));

        // Papa am Freitag abwählen -> Freitags-Gericht geht von 3 auf 2 Portionen, Mittwoch bleibt bei 3
        var updatedPlan = await _mealPlanningService.SetDayParticipationAsync(
            plan.Id,
            new SetMealPlanDayParticipationDto(DayOfWeek.Friday, papa.Id, false));

        Assert.NotNull(updatedPlan);
        Assert.Equal(2, updatedPlan.Items.First(i => i.Id == fridayItem.Id).Servings);
        Assert.Equal(3, updatedPlan.Items.First(i => i.Id == wednesdayItem.Id).Servings);

        // Mittwochs-Gericht auf Freitag verschieben -> übernimmt automatisch 2 Portionen
        var moved = await _mealPlanningService.MovePlanItemAsync(
            wednesdayItem.Id,
            new MoveMealPlanItemDto(friday, DayOfWeek.Friday, MealType.Lunch));

        Assert.NotNull(moved);
        Assert.Equal(2, moved.Servings);
    }

    [Fact]
    public async Task GenerateWeeklyPlanAsync_ShouldPickDistinctRecipes_WhenPoolIsSufficient()
    {
        for (int i = 1; i <= 5; i++)
        {
            _db.Recipes.Add(new Recipe
            {
                Id = Guid.NewGuid(),
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Title = $"Gericht {i}",
                LastCookedDate = DateTime.UtcNow.AddDays(-i * 10)
            });
        }
        await _db.SaveChangesAsync();

        var plan = await _mealPlanningService.GenerateWeeklyPlanAsync(new GenerateMealPlanRequestDto(
            2026, 51, 5, null, MealType.Dinner));

        Assert.Equal(5, plan.Items.Count);
        Assert.Equal(5, plan.Items.Select(i => i.RecipeId).Distinct().Count());
    }

    [Fact]
    public void ComputeRecipeDayWeight_ShouldExcludeAbsentMemberRatingsOnThatDay()
    {
        Guid papaId = Guid.NewGuid();
        Guid mamaId = Guid.NewGuid();
        DateTime now = DateTime.UtcNow;

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            Title = "Fischcurry",
            LastCookedDate = now.AddDays(-10),
            Ratings =
            [
                new RecipeRating { FamilyMemberId = papaId, Stars = 0 },
                new RecipeRating { FamilyMemberId = mamaId, Stars = 5 }
            ]
        };

        // Alle essen mit: Durchschnitt 2.5 Sterne -> Faktor 1.125 -> Gewicht 11.25
        double weightWithPapa = MealPlanningService.ComputeRecipeDayWeight(
            recipe,
            [papaId, mamaId],
            hasActiveFamilyMembers: true,
            now);

        // Papa isst nicht mit: nur Mama zählt (5 Sterne) -> Faktor 2.0 -> Gewicht 20.0
        double weightWithoutPapa = MealPlanningService.ComputeRecipeDayWeight(
            recipe,
            [mamaId],
            hasActiveFamilyMembers: true,
            now);

        Assert.Equal(11.25, weightWithPapa, 2);
        Assert.Equal(20.0, weightWithoutPapa, 2);
    }
}
