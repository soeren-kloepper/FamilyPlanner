using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Shared.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class ShoppingListService : IShoppingListService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<ShoppingListService> _logger;
    private readonly IGeminiOfferSearchClient? _offerSearchClient;

    public ShoppingListService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        ILogger<ShoppingListService> logger,
        IGeminiOfferSearchClient? offerSearchClient = null)
    {
        _db = db;
        _currentUser = currentUser;
        _logger = logger;
        _offerSearchClient = offerSearchClient;
    }

    public async Task<List<ShoppingListItemDto>> GetAllAsync(bool? purchasedFilter = null, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        IQueryable<ShoppingListItem> query = _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .AsNoTracking()
            .Where(i => i.FamilyGroupId == groupId);

        if (purchasedFilter.HasValue)
        {
            query = query.Where(i => i.IsPurchased == purchasedFilter.Value);
        }

        var items = await query
            .OrderBy(i => i.IsPurchased)
            .ThenBy(i => i.Category)
            .ThenBy(i => i.Name)
            .ToListAsync(cancellationToken);

        List<ShoppingListItemDto> result = [];
        foreach (var it in items)
        {
            result.Add(MapToDto(it));
        }

        return result;
    }

    public async Task<ShoppingListItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id && i.FamilyGroupId == groupId, cancellationToken);

        if (item is null)
        {
            return null;
        }

        return MapToDto(item);
    }

    public async Task<ShoppingListItemDto> CreateAsync(CreateShoppingListItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Einkaufsartikel '{Name}' wird angelegt.", dto.Name);

        ShoppingListItem item = new()
        {
            FamilyGroupId = groupId,
            Name = dto.Name.Trim(),
            Quantity = dto.Quantity > 0 ? dto.Quantity : 1,
            Unit = string.IsNullOrWhiteSpace(dto.Unit) ? "Stk" : dto.Unit.Trim(),
            Category = string.IsNullOrWhiteSpace(dto.Category) ? "Allgemein" : dto.Category.Trim(),
            Note = dto.Note.Trim(),
            IsPurchased = false,
            AssignedFamilyMemberId = dto.AssignedFamilyMemberId
        };

        _db.ShoppingListItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(item.Id, cancellationToken) ?? MapToDto(item);
    }

    public async Task<ShoppingListItemDto?> UpdateAsync(Guid id, UpdateShoppingListItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .FirstOrDefaultAsync(i => i.Id == id && i.FamilyGroupId == groupId, cancellationToken);

        if (item is null)
        {
            _logger.LogWarning("Einkaufsartikel mit ID {Id} nicht gefunden.", id);
            return null;
        }

        item.Name = dto.Name.Trim();
        item.Quantity = dto.Quantity;
        item.Unit = dto.Unit.Trim();
        item.Category = dto.Category.Trim();
        item.Note = dto.Note.Trim();
        item.AssignedFamilyMemberId = dto.AssignedFamilyMemberId;
        item.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(item.Id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == id && i.FamilyGroupId == groupId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        _db.ShoppingListItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Einkaufsartikel mit ID {Id} gelöscht.", id);
        return true;
    }

    public async Task<ShoppingListItemDto?> SetPurchasedStatusAsync(Guid id, bool isPurchased, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .FirstOrDefaultAsync(i => i.Id == id && i.FamilyGroupId == groupId, cancellationToken);

        if (item is null)
        {
            _logger.LogWarning("Einkaufsartikel mit ID {Id} nicht gefunden.", id);
            return null;
        }

        bool wasPurchased = item.IsPurchased;
        item.IsPurchased = isPurchased;
        item.PurchasedAt = isPurchased ? DateTime.UtcNow : null;
        item.UpdatedAt = DateTime.UtcNow;

        #region Automatische Vorratsübernahme bei Kauf
        // Wenn der Artikel neu gekauft wurde, landet er in der Zwischenliste ("bereit zum Ausräumen")
        if (!wasPurchased && isPurchased)
        {
            bool alreadyPending = await _db.PantryItems.AnyAsync(
                p => p.FamilyGroupId == groupId && p.SourceShoppingListItemId == item.Id && p.IsPendingPutAway,
                cancellationToken);

            if (!alreadyPending)
            {
                string trimmedName = item.Name.Trim();
                string trimmedUnit = item.Unit.Trim();
                string trimmedNote = item.Note.Trim();
                string pantryNote = trimmedNote.StartsWith("Für Rezept ", StringComparison.OrdinalIgnoreCase)
                    ? string.Empty
                    : trimmedNote;

                StorageLocation suggestedLocation = await SuggestStorageLocationAsync(
                    groupId, trimmedName, item.Category, cancellationToken);

                (decimal normQty, string normUnit) = UnitConverter.NormalizeDisplay(item.Quantity, trimmedUnit);
                PantryItem newPantryItem = new()
                {
                    FamilyGroupId = groupId,
                    Name = trimmedName,
                    Quantity = normQty,
                    Unit = normUnit,
                    Category = item.Category,
                    Location = suggestedLocation,
                    MinimumQuantity = 1,
                    Note = pantryNote,
                    IsPendingPutAway = true,
                    SourceShoppingListItemId = item.Id
                };

                _db.PantryItems.Add(newPantryItem);
                _logger.LogInformation("Eingekaufter Artikel '{Name}' ({Quantity} {Unit}) in Zwischenliste mit Vorschlag {Location} abgelegt.",
                    newPantryItem.Name, newPantryItem.Quantity, newPantryItem.Unit, suggestedLocation);
            }
        }
        else if (wasPurchased && !isPurchased)
        {
            // Falls der Artikel wieder abgehakt/entfernt wird und noch nicht eingeräumt wurde, aus Zwischenliste entfernen
            var pendingItems = await _db.PantryItems
                .Where(p => p.FamilyGroupId == groupId && p.SourceShoppingListItemId == item.Id && p.IsPendingPutAway)
                .ToListAsync(cancellationToken);

            if (pendingItems.Count > 0)
            {
                _db.PantryItems.RemoveRange(pendingItems);
                _logger.LogInformation("Noch nicht eingeräumter Artikel '{Name}' wieder aus der Zwischenliste entfernt.", item.Name);
            }
        }
        #endregion

        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(item.Id, cancellationToken);
    }

    public async Task<int> ClearPurchasedItemsAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var purchasedItems = await _db.ShoppingListItems
            .Where(i => i.FamilyGroupId == groupId && i.IsPurchased)
            .ToListAsync(cancellationToken);

        int count = purchasedItems.Count;
        if (count == 0)
        {
            return 0;
        }

        _db.ShoppingListItems.RemoveRange(purchasedItems);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("{Count} gekaufte Artikel aus der Einkaufsliste entfernt.", count);
        return count;
    }

    private async Task<StorageLocation> SuggestStorageLocationAsync(
        Guid groupId,
        string itemName,
        string category,
        CancellationToken cancellationToken)
    {
        string lowerName = itemName.Trim().ToLower();

        // 1. Exakter Namens-Treffer in bereits eingeräumten Vorratsartikeln (häufigster / letzter Lagerort)
        var exactMatches = await _db.PantryItems
            .AsNoTracking()
            .Where(p => p.FamilyGroupId == groupId && !p.IsPendingPutAway && p.Name.ToLower() == lowerName)
            .Select(p => new { p.Location, SortDate = p.UpdatedAt ?? p.CreatedAt })
            .ToListAsync(cancellationToken);

        if (exactMatches.Count > 0)
        {
            return exactMatches
                .GroupBy(m => m.Location)
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.Max(x => x.SortDate))
                .First()
                .Key;
        }

        // 2. Teil-Namens-Treffer in bereits eingeräumten Vorratsartikeln
        var partialMatches = await _db.PantryItems
            .AsNoTracking()
            .Where(p => p.FamilyGroupId == groupId && !p.IsPendingPutAway &&
                        (p.Name.ToLower().Contains(lowerName) || lowerName.Contains(p.Name.ToLower())))
            .Select(p => new { p.Location, SortDate = p.UpdatedAt ?? p.CreatedAt })
            .ToListAsync(cancellationToken);

        if (partialMatches.Count > 0)
        {
            return partialMatches
                .GroupBy(m => m.Location)
                .OrderByDescending(g => g.Count())
                .ThenByDescending(g => g.Max(x => x.SortDate))
                .First()
                .Key;
        }

        // 3. Fallback-Heuristik anhand Kategorie und Artikelname
        string lowerCategory = category.Trim().ToLower();
        if (lowerName.Contains("tiefkühl") || lowerName.Contains("tk ") || lowerName.Contains("gefroren") ||
            lowerName.Contains("pommes") || lowerName.Contains("fischstäbchen") || lowerName.Contains("speiseeis") ||
            lowerCategory.Contains("tiefkühl") || lowerCategory.Contains("tk"))
        {
            return StorageLocation.Freezer;
        }

        if (lowerCategory.Contains("milch") || lowerCategory.Contains("fleisch") || lowerCategory.Contains("fisch") ||
            lowerCategory.Contains("kühl") || lowerCategory.Contains("wurst") || lowerCategory.Contains("käse") ||
            lowerName.Contains("milch") || lowerName.Contains("butter") || lowerName.Contains("käse") ||
            lowerName.Contains("joghurt") || lowerName.Contains("quark") || lowerName.Contains("sahne") ||
            lowerName.Contains("hackfleisch") || lowerName.Contains("hähnchen") || lowerName.Contains("lachs") ||
            lowerName.Contains("wurst") || lowerName.Contains("schinken") || lowerName.Contains("eier"))
        {
            return StorageLocation.Fridge;
        }

        if (lowerCategory.Contains("gewürz") || lowerCategory.Contains("kräuter") ||
            lowerName.Contains("salz") || lowerName.Contains("pfeffer") || lowerName.Contains("oregano") ||
            lowerName.Contains("basilikum") || lowerName.Contains("zimt") || lowerName.Contains("curry") ||
            lowerName.Contains("muskat") || lowerName.Contains("gewürz"))
        {
            return StorageLocation.SpiceRack;
        }

        if (lowerCategory.Contains("getränke") || lowerName.Contains("mineralwasser") ||
            lowerName.Contains("limo") || lowerName.Contains("bier") || lowerName.Contains("wein"))
        {
            return StorageLocation.Cellar;
        }

        return StorageLocation.Pantry;
    }

    public async Task<CheckOffersResultDto> CheckOffersAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        List<ShoppingListItem> openItems = await _db.ShoppingListItems
            .Where(i => i.FamilyGroupId == groupId && !i.IsPurchased)
            .OrderBy(i => i.Name)
            .ToListAsync(cancellationToken);

        if (openItems.Count == 0)
        {
            return new CheckOffersResultDto(0, 0, "Keine offenen Artikel auf der Einkaufsliste.");
        }

        List<string> supermarkets = await _db.Supermarkets
            .AsNoTracking()
            .Where(s => s.FamilyGroupId == groupId)
            .OrderBy(s => s.Name)
            .Select(s => s.Name)
            .ToListAsync(cancellationToken);

        if (supermarkets.Count == 0)
        {
            return new CheckOffersResultDto(
                openItems.Count,
                0,
                "Bitte legen Sie zuerst mindestens einen Supermarkt unter 'Kategorien & Supermärkte' an.");
        }

        if (_offerSearchClient is null || !_offerSearchClient.IsConfigured)
        {
            return new CheckOffersResultDto(
                openItems.Count,
                0,
                "Google Gemini API-Key ist nicht konfiguriert oder deaktiviert.");
        }

        string? postalCode = await _db.FamilyGroups
            .AsNoTracking()
            .Where(g => g.Id == groupId)
            .Select(g => g.PostalCode)
            .FirstOrDefaultAsync(cancellationToken);

        List<ShoppingOfferMatch> matches = await _offerSearchClient.FindBestOffersAsync(
            openItems,
            supermarkets,
            postalCode,
            cancellationToken);

        Dictionary<Guid, ShoppingOfferMatch> matchByItemId = matches
            .GroupBy(m => m.ShoppingListItemId)
            .ToDictionary(g => g.Key, g => g.First());

        DateTime checkedAt = DateTime.UtcNow;
        foreach (var item in openItems)
        {
            if (matchByItemId.TryGetValue(item.Id, out var offer))
            {
                item.BestOfferMarket = offer.Market;
                item.BestOfferTitle = offer.OfferTitle;
                item.BestOfferPrice = offer.Price;
                item.BestOfferUrl = offer.OfferUrl;
                item.BestOfferCheckedAt = checkedAt;
            }
            else
            {
                item.BestOfferMarket = null;
                item.BestOfferTitle = null;
                item.BestOfferPrice = null;
                item.BestOfferUrl = null;
                item.BestOfferCheckedAt = checkedAt;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        return new CheckOffersResultDto(openItems.Count, matchByItemId.Count);
    }

    private static ShoppingListItemDto MapToDto(ShoppingListItem it)
    {
        return new ShoppingListItemDto(
            it.Id,
            it.Name,
            it.Quantity,
            it.Unit,
            it.Category,
            it.Note,
            it.IsPurchased,
            it.PurchasedAt,
            it.AssignedFamilyMemberId,
            it.AssignedFamilyMember?.Name,
            it.BestOfferMarket,
            it.BestOfferTitle,
            it.BestOfferPrice,
            it.BestOfferUrl,
            it.BestOfferCheckedAt
        );
    }
}
