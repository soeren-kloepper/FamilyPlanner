using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class PantryService : IPantryService
{
    private readonly IAppDbContext _db;
    private readonly ILogger<PantryService> _logger;

    public PantryService(
        IAppDbContext db,
        ILogger<PantryService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<List<PantryItemDto>> GetAllAsync(
        string? category = null,
        StorageLocation? location = null,
        bool? lowStockOnly = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<PantryItem> query = _db.PantryItems.AsNoTracking();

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

    public async Task<PantryItemDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _db.PantryItems.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

        if (item is null)
        {
            return null;
        }

        return MapToDto(item);
    }

    public async Task<PantryItemDto> CreateAsync(CreatePantryItemDto dto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Neuer Vorratsartikel '{Name}' wird angelegt.", dto.Name);

        PantryItem item = new()
        {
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
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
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
        item.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(item);
    }

    public async Task<PantryItemDto?> AdjustStockAsync(Guid id, decimal amount, CancellationToken cancellationToken = default)
    {
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (item is null)
        {
            return null;
        }

        item.Quantity += amount;
        if (item.Quantity < 0)
        {
            item.Quantity = 0;
        }

        item.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Bestand für '{Name}' um {Amount} angepasst. Neuer Bestand: {Quantity} {Unit}.",
            item.Name, amount, item.Quantity, item.Unit);

        return MapToDto(item);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var item = await _db.PantryItems.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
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
        List<string> missingWarnings = [];

        foreach (var ing in ingredients)
        {
            decimal neededQuantity = ing.Quantity * servingsRatio;
            string ingName = ing.Name.Trim().ToLower();

            // Versuche den Artikel im Vorrat zu finden (per Name-Teilabgleich oder exakter Name)
            var pantryItem = await _db.PantryItems
                .FirstOrDefaultAsync(p => p.Name.ToLower() == ingName || p.Name.ToLower().Contains(ingName) || ingName.Contains(p.Name.ToLower()), cancellationToken);

            if (pantryItem is null)
            {
                missingWarnings.Add($"Zutat '{ing.Name}' ({neededQuantity} {ing.Unit}) ist nicht im Vorrat vorhanden.");
                continue;
            }

            if (pantryItem.Quantity < neededQuantity)
            {
                missingWarnings.Add($"Nicht genügend '{pantryItem.Name}' im Vorrat vorhanden (Vorhanden: {pantryItem.Quantity} {pantryItem.Unit}, Benötigt: {neededQuantity} {ing.Unit}).");
                pantryItem.Quantity = 0;
            }
            else
            {
                pantryItem.Quantity -= neededQuantity;
            }

            pantryItem.UpdatedAt = DateTime.UtcNow;
            _logger.LogInformation("Zutat '{Name}' abgebucht: -{Amount} {NeededUnit}. Restbestand: {Remaining} {Unit}.",
                pantryItem.Name, neededQuantity, ing.Unit, pantryItem.Quantity, pantryItem.Unit);
        }

        await _db.SaveChangesAsync(cancellationToken);
        return missingWarnings;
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
            isExpired
        );
    }
}
