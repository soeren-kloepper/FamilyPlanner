using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class MealPlanShoppingCalculationTests
{
    private sealed class TestCurrentUserContext(Guid familyGroupId) : ICurrentUserContext
    {
        public Guid? UserId { get; } = Guid.NewGuid();
        public Guid? FamilyGroupId { get; } = familyGroupId;
        public Guid? FamilyMemberId => null;
        public string? Email => "test@familyplanner.local";
        public string? Name => "Test User";
        public bool IsAuthenticated => true;
        public Guid GetRequiredFamilyGroupId() => familyGroupId;
    }

    private readonly Guid _groupId = Guid.NewGuid();
    private readonly AppDbContext _db;
    private readonly PantryService _pantryService;
    private readonly RecipeService _recipeService;
    private readonly MealPlanningService _mealPlanningService;

    public MealPlanShoppingCalculationTests()
    {
        _db = TestDbContextFactory.Create();
        var userContext = new TestCurrentUserContext(_groupId);
        var unitService = new UnitService(_db, userContext);
        _pantryService = new PantryService(_db, userContext, NullLogger<PantryService>.Instance);
        _recipeService = new RecipeService(_db, userContext, _pantryService, NullLogger<RecipeService>.Instance, unitService: unitService);
        _mealPlanningService = new MealPlanningService(_db, userContext, _recipeService, NullLogger<MealPlanningService>.Instance);
    }

    [Fact]
    public async Task GetShoppingPreviewAsync_TwoMealsWithRice_ShouldTrackCumulativePantryStock()
    {
        // Arrange: 400 g Reis im Vorrat
        await _pantryService.CreateAsync(new CreatePantryItemDto("Reis", 400m, "g", "Vorrat", StorageLocation.Pantry, 0m, null, string.Empty));

        var curry = await CreateSimpleRecipeAsync("Gemüse-Curry", 4, ("Reis", 300m, "g"));
        var risotto = await CreateSimpleRecipeAsync("Risotto", 4, ("Reis", 250m, "g"));

        var plan = CreateMealPlan(
            (curry.Id, curry.Title, DateTime.UtcNow.Date, 4),
            (risotto.Id, risotto.Title, DateTime.UtcNow.Date.AddDays(1), 4));

        // Act
        var preview = await _mealPlanningService.GetShoppingPreviewAsync(plan.Id);

        // Assert
        Assert.Equal(2, preview.Groups.Count);

        var curryIng = Assert.Single(preview.Groups[0].Ingredients);
        Assert.Equal("Reis", curryIng.Name);
        Assert.Equal(300m, curryIng.CoveredByPantryQuantity);
        Assert.Equal(0m, curryIng.MissingQuantity);

        var risottoIng = Assert.Single(preview.Groups[1].Ingredients);
        Assert.Equal("Reis", risottoIng.Name);
        Assert.Equal(100m, risottoIng.CoveredByPantryQuantity);
        Assert.Equal(150m, risottoIng.MissingQuantity);
    }

    [Fact]
    public async Task AddMissingToShoppingListAsync_TwoMealsWithRice_ShouldReservePantryAndAddOnly150g()
    {
        // Arrange: 400 g Reis im Vorrat; Gericht 1 braucht 300 g, Gericht 2 braucht 250 g
        var pantryItem = await _pantryService.CreateAsync(new CreatePantryItemDto("Reis", 400m, "g", "Vorrat", StorageLocation.Pantry, 0m, null, string.Empty));

        var curry = await CreateSimpleRecipeAsync("Gemüse-Curry", 4, ("Reis", 300m, "g"));
        var risotto = await CreateSimpleRecipeAsync("Risotto", 4, ("Reis", 250m, "g"));

        var plan = CreateMealPlan(
            (curry.Id, curry.Title, DateTime.UtcNow.Date, 4),
            (risotto.Id, risotto.Title, DateTime.UtcNow.Date.AddDays(1), 4));

        // Act
        int addedCount = await _mealPlanningService.AddMissingToShoppingListAsync(plan.Id);

        // Assert
        Assert.Equal(1, addedCount);

        var shoppingItem = await _db.ShoppingListItems.SingleAsync(s => s.FamilyGroupId == _groupId);
        Assert.Equal("Reis", shoppingItem.Name);
        Assert.Equal(150m, shoppingItem.Quantity);
        Assert.Equal("g", shoppingItem.Unit);

        var updatedPantry = await _db.PantryItems.SingleAsync(p => p.Id == pantryItem.Id);
        Assert.Equal(400m, updatedPantry.ReservedQuantity);
    }

    [Fact]
    public async Task AddMissingToShoppingListAsync_AlreadyReservedPantryItem_ShouldRespectExistingReservation()
    {
        // Arrange: 500 g Reis im Vorrat, davon 350 g bereits für ein anderes Rezept reserviert -> nur 150 g frei
        var pantryEntity = new PantryItem
        {
            FamilyGroupId = _groupId,
            Name = "Reis",
            Quantity = 500m,
            ReservedQuantity = 350m,
            Unit = "g",
            Category = "Vorrat",
            Location = StorageLocation.Pantry
        };
        _db.PantryItems.Add(pantryEntity);
        await _db.SaveChangesAsync();

        var meal = await CreateSimpleRecipeAsync("Reispfanne", 4, ("Reis", 400m, "g"));
        var plan = CreateMealPlan((meal.Id, meal.Title, DateTime.UtcNow.Date, 4));

        // Act
        var preview = await _mealPlanningService.GetShoppingPreviewAsync(plan.Id);
        int addedCount = await _mealPlanningService.AddMissingToShoppingListAsync(plan.Id);

        // Assert: Nur 150 g frei -> 250 g fehlen
        var ing = Assert.Single(preview.Groups[0].Ingredients);
        Assert.Equal(150m, ing.CoveredByPantryQuantity);
        Assert.Equal(250m, ing.MissingQuantity);

        Assert.Equal(1, addedCount);
        var shoppingItem = await _db.ShoppingListItems.SingleAsync(s => s.FamilyGroupId == _groupId);
        Assert.Equal(250m, shoppingItem.Quantity);

        var updatedPantry = await _db.PantryItems.SingleAsync(p => p.Id == pantryEntity.Id);
        Assert.Equal(500m, updatedPantry.ReservedQuantity);
    }

    [Fact]
    public async Task GetShoppingPreviewAsync_CompatibleUnitsKgAndGrams_ShouldConvertAndAccumulateCorrectly()
    {
        // Arrange: 0.5 kg (= 500 g) Mehl im Vorrat
        await _pantryService.CreateAsync(new CreatePantryItemDto("Mehl", 0.5m, "kg", "Backen", StorageLocation.Pantry, 0m, null, string.Empty));

        var meal1 = await CreateSimpleRecipeAsync("Pfannkuchen", 4, ("Mehl", 300m, "g"));
        var meal2 = await CreateSimpleRecipeAsync("Waffeln", 4, ("Mehl", 400m, "g"));

        var plan = CreateMealPlan(
            (meal1.Id, meal1.Title, DateTime.UtcNow.Date, 4),
            (meal2.Id, meal2.Title, DateTime.UtcNow.Date.AddDays(1), 4));

        // Act
        var preview = await _mealPlanningService.GetShoppingPreviewAsync(plan.Id);

        // Assert
        Assert.Equal(300m, preview.Groups[0].Ingredients[0].CoveredByPantryQuantity);
        Assert.Equal(0m, preview.Groups[0].Ingredients[0].MissingQuantity);

        Assert.Equal(200m, preview.Groups[1].Ingredients[0].CoveredByPantryQuantity);
        Assert.Equal(200m, preview.Groups[1].Ingredients[0].MissingQuantity);
    }

    [Fact]
    public async Task GetShoppingPreviewAsync_WithLinkedSubRecipeAndServingsScaling_ShouldScaleAndDeductCorrectly()
    {
        // Arrange: 250 g Kartoffeln im Vorrat; Beilage (2 Port.) braucht 200 g Kartoffeln -> bei 6 Port. = 600 g
        await _pantryService.CreateAsync(new CreatePantryItemDto("Kartoffeln", 250m, "g", "Gemüse", StorageLocation.Pantry, 0m, null, string.Empty));

        var sideDish = await CreateSimpleRecipeAsync("Kartoffelbrei", 2, ("Kartoffeln", 200m, "g"));
        var mainDish = await _recipeService.CreateAsync(new CreateRecipeDto(
            "Fischstäbchen mit Kartoffelbrei",
            string.Empty,
            RecipeCategory.MainDish,
            4,
            10,
            20,
            "Braten",
            null,
            null,
            RecipeSourceType.Manual,
            [new RecipeIngredientDto(Guid.Empty, "Fischstäbchen", 12m, "Stk", false)],
            LinkedRecipeIds: [sideDish.Id]));

        var plan = CreateMealPlan((mainDish.Id, mainDish.Title, DateTime.UtcNow.Date, 6));

        // Act
        var preview = await _mealPlanningService.GetShoppingPreviewAsync(plan.Id);

        // Assert: Fischstäbchen (18 Stk fehlen) + Kartoffeln (600 g benötigt, 250 g im Vorrat, 350 g fehlen)
        var group = Assert.Single(preview.Groups);
        var potatoes = group.Ingredients.Single(i => i.Name == "Kartoffeln");
        Assert.Equal(600m, potatoes.NeededQuantity);
        Assert.Equal(250m, potatoes.CoveredByPantryQuantity);
        Assert.Equal(350m, potatoes.MissingQuantity);
    }

    [Fact]
    public async Task AddMissingToShoppingListAsync_WithExcludedKeys_ShouldSkipExcludedIngredientAndNotReserve()
    {
        // Arrange: 100 g Reis im Vorrat, Rezept braucht 300 g Reis + 500 g Lachs
        var pantryItem = await _pantryService.CreateAsync(new CreatePantryItemDto("Reis", 100m, "g", "Vorrat", StorageLocation.Pantry, 0m, null, string.Empty));
        var meal = await CreateSimpleRecipeAsync("Lachs mit Reis", 4, ("Reis", 300m, "g"), ("Lachs", 500m, "g"));
        var plan = CreateMealPlan((meal.Id, meal.Title, DateTime.UtcNow.Date, 4));

        var preview = await _mealPlanningService.GetShoppingPreviewAsync(plan.Id);
        string riceKey = preview.Groups[0].Ingredients.Single(i => i.Name == "Reis").Key;

        // Act: Reis abwählen
        int addedCount = await _mealPlanningService.AddMissingToShoppingListAsync(
            plan.Id,
            new AddMealPlanToShoppingListRequestDto([riceKey]));

        // Assert: Nur Lachs wurde hinzugefügt, Reis wurde nicht reserviert
        Assert.Equal(1, addedCount);
        var shoppingItem = await _db.ShoppingListItems.SingleAsync(s => s.FamilyGroupId == _groupId);
        Assert.Equal("Lachs", shoppingItem.Name);

        var updatedPantry = await _db.PantryItems.SingleAsync(p => p.Id == pantryItem.Id);
        Assert.Equal(0m, updatedPantry.ReservedQuantity);
    }

    [Fact]
    public async Task RecipeService_AddMissingIngredientsToShoppingListAsync_SequentialCalls_ShouldRespectPriorReservation()
    {
        // Arrange: 400 g Reis im Vorrat
        var pantryItem = await _pantryService.CreateAsync(new CreatePantryItemDto("Reis", 400m, "g", "Vorrat", StorageLocation.Pantry, 0m, null, string.Empty));
        var curry = await CreateSimpleRecipeAsync("Curry", 4, ("Reis", 300m, "g"));
        var risotto = await CreateSimpleRecipeAsync("Risotto", 4, ("Reis", 250m, "g"));

        // Act
        int addedCurry = await _recipeService.AddMissingIngredientsToShoppingListAsync(curry.Id, 4);
        int addedRisotto = await _recipeService.AddMissingIngredientsToShoppingListAsync(risotto.Id, 4);

        // Assert
        Assert.Equal(0, addedCurry);
        Assert.Equal(1, addedRisotto);

        var shoppingItem = await _db.ShoppingListItems.SingleAsync(s => s.FamilyGroupId == _groupId);
        Assert.Equal(150m, shoppingItem.Quantity);

        var updatedPantry = await _db.PantryItems.SingleAsync(p => p.Id == pantryItem.Id);
        Assert.Equal(400m, updatedPantry.ReservedQuantity);
    }

    private async Task<RecipeDto> CreateSimpleRecipeAsync(
        string title,
        int servings,
        params (string Name, decimal Quantity, string Unit)[] ingredients)
    {
        return await _recipeService.CreateAsync(new CreateRecipeDto(
            title,
            string.Empty,
            RecipeCategory.MainDish,
            servings,
            10,
            20,
            "Zubereitung",
            null,
            null,
            RecipeSourceType.Manual,
            ingredients.Select(i => new RecipeIngredientDto(Guid.Empty, i.Name, i.Quantity, i.Unit, false)).ToList()));
    }

    private MealPlan CreateMealPlan(params (Guid RecipeId, string Title, DateTime Date, int Servings)[] items)
    {
        DateTime start = items.Min(i => i.Date);
        MealPlan plan = new()
        {
            FamilyGroupId = _groupId,
            Year = start.Year,
            CalendarWeek = 50,
            StartDate = start,
            EndDate = start.AddDays(6)
        };

        foreach (var item in items)
        {
            plan.Items.Add(new MealPlanItem
            {
                Date = item.Date,
                DayOfWeek = item.Date.DayOfWeek,
                MealType = MealType.Dinner,
                RecipeId = item.RecipeId,
                CustomTitle = item.Title,
                Servings = item.Servings
            });
        }

        _db.MealPlans.Add(plan);
        _db.SaveChanges();
        return plan;
    }
}
