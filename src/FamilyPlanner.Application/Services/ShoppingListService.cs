using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class ShoppingListService : IShoppingListService
{
    private readonly IAppDbContext _db;
    private readonly ILogger<ShoppingListService> _logger;

    public ShoppingListService(
        IAppDbContext db,
        ILogger<ShoppingListService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<ShoppingListItemDto>> GetAllAsync(bool? purchasedFilter = null, CancellationToken cancellationToken = default)
    {
        IQueryable<ShoppingListItem> query = _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .AsNoTracking();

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
        var item = await _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        if (item is null)
        {
            return null;
        }

        return MapToDto(item);
    }

    public async Task<ShoppingListItemDto> CreateAsync(CreateShoppingListItemDto dto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Einkaufsartikel '{Name}' wird angelegt.", dto.Name);

        ShoppingListItem item = new()
        {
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
        var item = await _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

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
        var item = await _db.ShoppingListItems.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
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
        var item = await _db.ShoppingListItems
            .Include(i => i.AssignedFamilyMember)
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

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
        // Wenn der Artikel neu gekauft wurde (war vorher nicht gekauft), automatisch zur Vorratskammer hinzufügen
        if (!wasPurchased && isPurchased)
        {
            string trimmedName = item.Name.Trim();
            string trimmedUnit = item.Unit.Trim();

            var pantryItem = await _db.PantryItems
                .FirstOrDefaultAsync(p => p.Name.ToLower() == trimmedName.ToLower() && p.Unit.ToLower() == trimmedUnit.ToLower(), cancellationToken);

            if (pantryItem is not null)
            {
                pantryItem.Quantity += item.Quantity;
                pantryItem.UpdatedAt = DateTime.UtcNow;
                _logger.LogInformation("Bestand für Vorratsartikel '{Name}' um {Quantity} {Unit} erhöht (Neuer Bestand: {NewQuantity}).",
                    pantryItem.Name, item.Quantity, item.Unit, pantryItem.Quantity);
            }
            else
            {
                PantryItem newPantryItem = new()
                {
                    Name = trimmedName,
                    Quantity = item.Quantity,
                    Unit = trimmedUnit,
                    Category = item.Category,
                    Location = StorageLocation.Pantry,
                    MinimumQuantity = 1,
                    Note = $"Automatisch übernommen aus Einkaufsliste am {DateTime.UtcNow:dd.MM.yyyy HH:mm}"
                };

                _db.PantryItems.Add(newPantryItem);
                _logger.LogInformation("Neuer Vorratsartikel '{Name}' ({Quantity} {Unit}) aus dem Einkauf angelegt.",
                    newPantryItem.Name, newPantryItem.Quantity, newPantryItem.Unit);
            }
        }
        #endregion

        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(item.Id, cancellationToken);
    }

    public async Task<int> ClearPurchasedItemsAsync(CancellationToken cancellationToken = default)
    {
        var purchasedItems = await _db.ShoppingListItems
            .Where(i => i.IsPurchased)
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
            it.AssignedFamilyMember?.Name
        );
    }
}
