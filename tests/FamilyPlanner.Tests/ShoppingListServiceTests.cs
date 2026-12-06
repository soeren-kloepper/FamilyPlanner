using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class ShoppingListServiceTests
{
    private readonly AppDbContext _db;
    private readonly PantryService _pantryService;
    private readonly ShoppingListService _shoppingListService;

    public ShoppingListServiceTests()
    {
        _db = TestDbContextFactory.Create();
        _pantryService = new PantryService(_db, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
        _shoppingListService = new ShoppingListService(_db, TestCurrentUserContext.Default, NullLogger<ShoppingListService>.Instance);
    }

    [Fact]
    public async Task CreateAsync_ShouldAddNewItem()
    {
        // Act
        var created = await _shoppingListService.CreateAsync(new CreateShoppingListItemDto(
            "Haferflocken",
            500,
            "g",
            "Getreide",
            string.Empty,
            null
        ));

        // Assert
        Assert.NotNull(created);
        Assert.Equal("Haferflocken", created.Name);
        Assert.False(created.IsPurchased);

        var inDb = await _db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == created.Id);
        Assert.NotNull(inDb);
        Assert.Equal("Haferflocken", inDb.Name);
    }

    [Fact]
    public async Task SetPurchasedStatusAsync_WhenPurchased_ShouldAutomaticallyAddToPantry()
    {
        // Arrange: Create shopping item
        var item = await _shoppingListService.CreateAsync(new CreateShoppingListItemDto(
            "Vollmilch 3.8%",
            2,
            "Liter",
            "Milchprodukte",
            string.Empty,
            null
        ));

        // Act: Mark as purchased
        var updated = await _shoppingListService.SetPurchasedStatusAsync(item.Id, isPurchased: true);

        // Assert: Item is marked purchased
        Assert.NotNull(updated);
        Assert.True(updated.IsPurchased);
        Assert.NotNull(updated.PurchasedAt);

        // Assert: Item automatically transferred to pantry
        var pantryItem = await _db.PantryItems.FirstOrDefaultAsync(p => p.Name.ToLower() == "vollmilch 3.8%");
        Assert.NotNull(pantryItem);
        Assert.Equal(2, pantryItem.Quantity);
        Assert.Equal("l", pantryItem.Unit);
    }

    [Fact]
    public async Task SetPurchasedStatusAsync_WhenExistingPantryItem_ShouldIncreaseQuantity()
    {
        // Arrange: Existing pantry item
        await _pantryService.CreateAsync(new CreatePantryItemDto(
            "Nudeln",
            1000,
            "g",
            "Vorrat",
            StorageLocation.Pantry,
            500,
            null,
            string.Empty
        ));

        var item = await _shoppingListService.CreateAsync(new CreateShoppingListItemDto(
            "Nudeln",
            500,
            "g",
            "Vorrat",
            string.Empty,
            null
        ));

        // Act: Mark purchased
        await _shoppingListService.SetPurchasedStatusAsync(item.Id, isPurchased: true);

        // Assert: Existing pantry item + newly staged put-away item sum up to 1500g
        decimal totalNudeln = await _db.PantryItems
            .Where(p => p.Name.ToLower() == "nudeln")
            .SumAsync(p => p.Quantity);
        Assert.Equal(1500, totalNudeln);
    }
}
