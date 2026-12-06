using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class ShoppingListOfferCheckTests
{
    private sealed class FakeGeminiOfferSearchClient : IGeminiOfferSearchClient
    {
        public bool IsConfigured { get; set; } = true;
        public string? LastPostalCode { get; private set; }
        public List<string> LastSupermarkets { get; private set; } = [];
        public List<ShoppingOfferMatch> MatchesToReturn { get; set; } = [];

        public Task<List<ShoppingOfferMatch>> FindBestOffersAsync(
            IReadOnlyList<ShoppingListItem> items,
            IReadOnlyList<string> supermarkets,
            string? postalCode,
            CancellationToken cancellationToken = default)
        {
            LastPostalCode = postalCode;
            LastSupermarkets = supermarkets.ToList();
            return Task.FromResult(MatchesToReturn);
        }
    }

    private readonly AppDbContext _db;
    private readonly FakeGeminiOfferSearchClient _offerClient;
    private readonly ShoppingListService _service;

    public ShoppingListOfferCheckTests()
    {
        _db = TestDbContextFactory.Create();
        _offerClient = new FakeGeminiOfferSearchClient();
        _service = new ShoppingListService(
            _db,
            TestCurrentUserContext.Default,
            NullLogger<ShoppingListService>.Instance,
            _offerClient);
    }

    [Fact]
    public async Task CheckOffersAsync_WithoutSupermarkets_ShouldReturnHintMessage()
    {
        _db.ShoppingListItems.Add(new ShoppingListItem
        {
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Name = "Butter",
            Quantity = 1,
            Unit = "Packung",
            IsPurchased = false
        });
        await _db.SaveChangesAsync();

        var result = await _service.CheckOffersAsync();

        Assert.Equal(1, result.CheckedItemsCount);
        Assert.Equal(0, result.OffersFoundCount);
        Assert.Contains("Supermarkt", result.Message);
    }

    [Fact]
    public async Task CheckOffersAsync_WithSupermarketsAndPostalCode_ShouldPersistBestOfferAndClearStaleOffers()
    {
        var group = await _db.FamilyGroups.FirstAsync(g => g.Id == TestCurrentUserContext.DefaultGroupId);
        group.PostalCode = "44135";

        _db.Supermarkets.AddRange(
            new Supermarket { FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "REWE" },
            new Supermarket { FamilyGroupId = TestCurrentUserContext.DefaultGroupId, Name = "Marktkauf" });

        var butter = new ShoppingListItem
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Name = "Butter",
            Quantity = 1,
            Unit = "Packung",
            IsPurchased = false
        };

        var milkWithStaleOffer = new ShoppingListItem
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Name = "Milch",
            Quantity = 2,
            Unit = "l",
            IsPurchased = false,
            BestOfferMarket = "Aldi",
            BestOfferPrice = "0,89 €"
        };

        _db.ShoppingListItems.AddRange(butter, milkWithStaleOffer);
        await _db.SaveChangesAsync();

        _offerClient.MatchesToReturn =
        [
            new ShoppingOfferMatch(
                butter.Id,
                "Marktkauf",
                "Kerrygold Original Irische Butter 250g",
                "1,99 €",
                "https://www.marktkauf.de/angebote/butter")
        ];

        var result = await _service.CheckOffersAsync();

        Assert.Equal(2, result.CheckedItemsCount);
        Assert.Equal(1, result.OffersFoundCount);
        Assert.Equal("44135", _offerClient.LastPostalCode);
        Assert.Equal(["Marktkauf", "REWE"], _offerClient.LastSupermarkets);

        var updatedButter = await _db.ShoppingListItems.FirstAsync(i => i.Id == butter.Id);
        Assert.Equal("Marktkauf", updatedButter.BestOfferMarket);
        Assert.Equal("1,99 €", updatedButter.BestOfferPrice);
        Assert.Equal("https://www.marktkauf.de/angebote/butter", updatedButter.BestOfferUrl);
        Assert.NotNull(updatedButter.BestOfferCheckedAt);

        var updatedMilk = await _db.ShoppingListItems.FirstAsync(i => i.Id == milkWithStaleOffer.Id);
        Assert.Null(updatedMilk.BestOfferMarket);
        Assert.Null(updatedMilk.BestOfferPrice);
    }
}
