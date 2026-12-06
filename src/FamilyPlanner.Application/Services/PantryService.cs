using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Shared.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class PantryService : IPantryService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<PantryService> _logger;

    public PantryService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        ILogger<PantryService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<List<PantryItemDto>> GetAllAsync(
        string? category = null,
        StorageLocation? location = null,
        bool? lowStockOnly = null,
        CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        IQueryable<PantryItem> query = _db.PantryItems
            .AsNoTracking()
            .Where(p => p.FamilyGroupId == groupId && !p.IsPendingPutAway);

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(p => p.Category == category);
        }

        if (location.HasValue)
        {
            query = query.Where(p => p.Location == location.Value);
        }

        var items = await query
            .OrderBy(p => p.Category)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);

        List<PantryItemDto> dtos = [];
        foreach (var item in items)
        {
            var dto = MapToDto(item);
            if (lowStockOnly == true && !dto.IsLowStock)
            {
                continue;
            }

            dtos.Add(dto);
        }

        return dtos;
    }

    public async Task<List<PantryItemDto>> GetPendingPutAwayAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var items = await _db.PantryItems
            .AsNoTracking()
            .Where(p => p.FamilyGroupId == groupId && p.IsPendingPutAway)
            .OrderByDescending(p => p.CreatedAt)
            .ThenBy(p => p.Name)
            .ToListAsync(cancellationToken);

        List<PantryItemDto> result = [];
        foreach (var item in items)
        {
            result.Add(MapToDto(item));
        }

        return result;
    }

    public async Task<PantryItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.PantryItems.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id && p.FamilyGroupId == groupId, cancellationToken);

        if (item is null)
        {
            return null;
        }

        return MapToDto(item);
    }

    public async Task<PantryItemDto> CreateAsync(CreatePantryItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Neuer Vorratsartikel '{Name}' wird angelegt.", dto.Name);

        PantryItem item = new()
        {
            FamilyGroupId = groupId,
            Name = dto.Name.Trim(),
            Quantity = dto.Quantity,
            Unit = string.IsNullOrWhiteSpace(dto.Unit) ? "Stk" : dto.Unit.Trim(),
            Category = string.IsNullOrWhiteSpace(dto.Category) ? "Vorrat" : dto.Category.Trim(),
            Location = dto.Location,
            MinimumQuantity = dto.MinimumQuantity,
            ExpirationDate = dto.ExpirationDate,
            Note = dto.Note.Trim()
        };

        _db.PantryItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Vorratsartikel '{Name}' mit ID {Id} erfolgreich angelegt.", item.Name, item.Id);
        return MapToDto(item);
    }

    public async Task<PantryItemDto?> UpdateAsync(Guid id, UpdatePantryItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id && p.FamilyGroupId == groupId, cancellationToken);
        if (item is null)
        {
            _logger.LogWarning("Vorratsartikel mit ID {Id} nicht gefunden.", id);
            return null;
        }

        item.Name = dto.Name.Trim();
        item.Quantity = dto.Quantity;
        item.Unit = dto.Unit.Trim();
        item.Category = dto.Category.Trim();
        item.Location = dto.Location;
        item.MinimumQuantity = dto.MinimumQuantity;
        item.ExpirationDate = dto.ExpirationDate;
        item.Note = dto.Note.Trim();
        item.ReservedQuantity = Math.Min(item.ReservedQuantity, Math.Max(0m, item.Quantity));
        item.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(item);
    }

    public async Task<PantryItemDto?> PutAwayAsync(Guid id, PutAwayPantryItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var pendingItem = await _db.PantryItems
            .FirstOrDefaultAsync(p => p.Id == id && p.FamilyGroupId == groupId && p.IsPendingPutAway, cancellationToken);

        if (pendingItem is null)
        {
            _logger.LogWarning("Einzuräumender Vorratsartikel mit ID {Id} nicht gefunden.", id);
            return null;
        }

        var resultItem = await PutAwayEntityAsync(pendingItem, dto.Location, dto.ExpirationDate, groupId, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(resultItem);
    }

    public async Task<List<PantryItemDto>> PutAwayBatchAsync(List<PutAwayBatchItemDto> items, CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
        {
            return [];
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        List<Guid> ids = items.Select(i => i.Id).ToList();
        var pendingItems = await _db.PantryItems
            .Where(p => p.FamilyGroupId == groupId && p.IsPendingPutAway && ids.Contains(p.Id))
            .ToListAsync(cancellationToken);

        Dictionary<Guid, PantryItem> pendingById = pendingItems.ToDictionary(p => p.Id);
        List<PantryItem> resultItems = [];

        foreach (var entry in items)
        {
            if (!pendingById.TryGetValue(entry.Id, out var pendingItem))
            {
                continue;
            }

            var resultItem = await PutAwayEntityAsync(pendingItem, entry.Location, entry.ExpirationDate, groupId, cancellationToken);
            if (!resultItems.Contains(resultItem))
            {
                resultItems.Add(resultItem);
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        return resultItems.Select(MapToDto).ToList();
    }

    public async Task<PantryItemDto?> AdjustStockAsync(Guid id, decimal amount, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id && p.FamilyGroupId == groupId, cancellationToken);
        if (item is null)
        {
            return null;
        }

        item.Quantity += amount;
        if (item.Quantity < 0)
        {
            item.Quantity = 0;
        }

        item.ReservedQuantity = Math.Min(item.ReservedQuantity, item.Quantity);
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Bestand für '{Name}' um {Amount} angepasst. Neuer Bestand: {Quantity} {Unit}.",
            item.Name, amount, item.Quantity, item.Unit);

        return MapToDto(item);
    }

    public async Task<PantryItemDto?> ClearReservationAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id && p.FamilyGroupId == groupId, cancellationToken);
        if (item is null)
        {
            return null;
        }

        item.ReservedQuantity = 0m;
        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(item);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id && p.FamilyGroupId == groupId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        _db.PantryItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Vorratsartikel mit ID {Id} gelöscht.", id);
        return true;
    }

    public async Task<List<string>> DeductIngredientsAsync(
        List<RecipeIngredientDto> ingredients,
        decimal servingsRatio = 1.0m,
        CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        List<string> missingWarnings = [];

        foreach (var ing in ingredients)
        {
            decimal neededQuantity = ing.Quantity * servingsRatio;
            string ingName = ing.Name.Trim().ToLower();

            // Versuche den Artikel im Vorrat zu finden (ältestes MHD zuerst)
            var matchingItems = await _db.PantryItems
                .Where(p => p.FamilyGroupId == groupId &&
                            !p.IsPendingPutAway &&
                            (p.Name.ToLower() == ingName || p.Name.ToLower().Contains(ingName) || ingName.Contains(p.Name.ToLower())))
                .OrderBy(p => p.ExpirationDate == null ? 1 : 0)
                .ThenBy(p => p.ExpirationDate)
                .ToListAsync(cancellationToken);

            PantryItem? pantryItem = matchingItems.FirstOrDefault(p => UnitConverter.AreCompatible(p.Unit, ing.Unit))
                                     ?? matchingItems.FirstOrDefault();

            if (pantryItem is null)
            {
                missingWarnings.Add($"Zutat '{ing.Name}' ({neededQuantity} {ing.Unit}) ist nicht im Vorrat vorhanden.");
                continue;
            }

            string oldUnit = pantryItem.Unit;
            if (UnitConverter.AreCompatible(pantryItem.Unit, ing.Unit))
            {
                (decimal remaining, string normUnit) = UnitConverter.SubtractQuantities(
                    pantryItem.Quantity, pantryItem.Unit, neededQuantity, ing.Unit);
                pantryItem.Quantity = remaining;
                pantryItem.Unit = normUnit;
            }
            else if (pantryItem.Quantity < neededQuantity)
            {
                missingWarnings.Add($"Nicht genügend '{pantryItem.Name}' im Vorrat vorhanden (Vorhanden: {pantryItem.Quantity} {pantryItem.Unit}, Benötigt: {neededQuantity} {ing.Unit}).");
                pantryItem.Quantity = 0;
            }
            else
            {
                pantryItem.Quantity -= neededQuantity;
            }

            if (pantryItem.ReservedQuantity > 0m)
            {
                decimal resInNewUnit = UnitConverter.ConvertUnit(pantryItem.ReservedQuantity, oldUnit, pantryItem.Unit);
                decimal deductedInNewUnit = UnitConverter.ConvertUnit(neededQuantity, ing.Unit, pantryItem.Unit);
                pantryItem.ReservedQuantity = Math.Max(0m, Math.Min(pantryItem.Quantity, resInNewUnit - deductedInNewUnit));
            }

            pantryItem.UpdatedAt = DateTime.UtcNow;
            _logger.LogInformation("Zutat '{Name}' abgebucht: -{Amount} {NeededUnit}. Restbestand: {Remaining} {Unit}.",
                pantryItem.Name, neededQuantity, ing.Unit, pantryItem.Quantity, pantryItem.Unit);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return missingWarnings;
    }

    private async Task<PantryItem> PutAwayEntityAsync(
        PantryItem pendingItem,
        StorageLocation targetLocation,
        DateTime? expirationDate,
        Guid groupId,
        CancellationToken cancellationToken)
    {
        DateTime? targetDate = expirationDate?.Date;
        string lowerName = pendingItem.Name.Trim().ToLower();
        string lowerNote = pendingItem.Note.Trim().ToLower();

        // Prüfen, ob am Ziel-Lagerort bereits ein identischer Artikel mit gleichem MHD existiert
        var candidates = await _db.PantryItems
            .Where(p =>
                p.FamilyGroupId == groupId &&
                !p.IsPendingPutAway &&
                p.Id != pendingItem.Id &&
                p.Location == targetLocation &&
                p.Name.ToLower() == lowerName &&
                p.Note.ToLower() == lowerNote)
            .ToListAsync(cancellationToken);

        PantryItem? existing = candidates.FirstOrDefault(p =>
            p.ExpirationDate?.Date == targetDate &&
            UnitConverter.AreCompatible(p.Unit, pendingItem.Unit));

        if (existing is not null)
        {
            string oldUnit = existing.Unit;
            (decimal totalQty, string normalizedUnit) = UnitConverter.AddQuantities(
                existing.Quantity, existing.Unit, pendingItem.Quantity, pendingItem.Unit);

            existing.Quantity = totalQty;
            existing.Unit = normalizedUnit;
            if (existing.ReservedQuantity > 0m)
            {
                existing.ReservedQuantity = Math.Min(
                    existing.Quantity,
                    UnitConverter.ConvertUnit(existing.ReservedQuantity, oldUnit, normalizedUnit));
            }
            existing.UpdatedAt = DateTime.UtcNow;

            _db.PantryItems.Remove(pendingItem);
            _logger.LogInformation("Eingekaufter Artikel '{Name}' in bestehenden Vorrat ({Location}) zusammengeführt. Neuer Bestand: {Quantity} {Unit}.",
                existing.Name, targetLocation, existing.Quantity, existing.Unit);
            return existing;
        }

        pendingItem.Location = targetLocation;
        pendingItem.ExpirationDate = expirationDate;
        pendingItem.IsPendingPutAway = false;
        pendingItem.SourceShoppingListItemId = null;
        pendingItem.UpdatedAt = DateTime.UtcNow;

        _logger.LogInformation("Eingekaufter Artikel '{Name}' in Lagerort {Location} eingeräumt.",
            pendingItem.Name, targetLocation);
        return pendingItem;
    }

    private static PantryItemDto MapToDto(PantryItem item)
    {
        bool isLowStock = item.Quantity <= item.MinimumQuantity;
        bool isExpired = item.ExpirationDate.HasValue && item.ExpirationDate.Value.Date < DateTime.UtcNow.Date;

        return new PantryItemDto(
            item.Id,
            item.Name,
            item.Quantity,
            item.Unit,
            item.Category,
            item.Location,
            item.MinimumQuantity,
            item.ExpirationDate,
            item.Note,
            isLowStock,
            isExpired,
            item.ReservedQuantity,
            item.IsPendingPutAway
        );
    }
}
