using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Application.Services;

public sealed class ShoppingSettingsService : IShoppingSettingsService
{
    private static readonly string[] DefaultCategories =
    [
        "Allgemein",
        "Obst & Gemüse",
        "Milchprodukte",
        "Fleisch & Fisch",
        "Nudeln & Getreide",
        "Konserven",
        "Kräuter & Gewürze",
        "Getränke",
        "Haushalt"
    ];

    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;

    public ShoppingSettingsService(IAppDbContext db, ICurrentUserContext currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<ShoppingCategoryDto>> GetCategoriesAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        await EnsureDefaultCategoriesAsync(groupId, cancellationToken);

        return await _db.ShoppingCategories
            .AsNoTracking()
            .Where(c => c.FamilyGroupId == groupId)
            .OrderBy(c => c.DefaultSortOrder)
            .ThenBy(c => c.Name)
            .Select(c => new ShoppingCategoryDto(c.Id, c.Name, c.DefaultSortOrder))
            .ToListAsync(cancellationToken);
    }

    public async Task<ShoppingCategoryDto> CreateCategoryAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Der Kategoriename darf nicht leer sein.");
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        await EnsureDefaultCategoriesAsync(groupId, cancellationToken);

        string trimmed = name.Trim();
        ShoppingCategory? existing = await _db.ShoppingCategories
            .FirstOrDefaultAsync(c => c.FamilyGroupId == groupId && c.Name.ToLower() == trimmed.ToLower(), cancellationToken);

        if (existing is not null)
        {
            return new ShoppingCategoryDto(existing.Id, existing.Name, existing.DefaultSortOrder);
        }

        int nextOrder = (await _db.ShoppingCategories
            .Where(c => c.FamilyGroupId == groupId)
            .Select(c => (int?)c.DefaultSortOrder)
            .MaxAsync(cancellationToken)) ?? 0;

        ShoppingCategory category = new()
        {
            FamilyGroupId = groupId,
            Name = trimmed,
            DefaultSortOrder = nextOrder + 1
        };

        _db.ShoppingCategories.Add(category);
        await _db.SaveChangesAsync(cancellationToken);

        return new ShoppingCategoryDto(category.Id, category.Name, category.DefaultSortOrder);
    }

    public async Task<ShoppingCategoryDto?> UpdateCategoryAsync(Guid id, string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Der Kategoriename darf nicht leer sein.");
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        ShoppingCategory? category = await _db.ShoppingCategories
            .FirstOrDefaultAsync(c => c.Id == id && c.FamilyGroupId == groupId, cancellationToken);

        if (category is null)
        {
            return null;
        }

        string oldName = category.Name;
        string newName = name.Trim();
        category.Name = newName;
        category.UpdatedAt = DateTime.UtcNow;

        if (!string.Equals(oldName, newName, StringComparison.Ordinal))
        {
            List<ShoppingListItem> shoppingItems = await _db.ShoppingListItems
                .Where(i => i.FamilyGroupId == groupId && i.Category == oldName)
                .ToListAsync(cancellationToken);
            foreach (var item in shoppingItems)
            {
                item.Category = newName;
            }

            List<PantryItem> pantryItems = await _db.PantryItems
                .Where(p => p.FamilyGroupId == groupId && p.Category == oldName)
                .ToListAsync(cancellationToken);
            foreach (var item in pantryItems)
            {
                item.Category = newName;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return new ShoppingCategoryDto(category.Id, category.Name, category.DefaultSortOrder);
    }

    public async Task<bool> DeleteCategoryAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        ShoppingCategory? category = await _db.ShoppingCategories
            .FirstOrDefaultAsync(c => c.Id == id && c.FamilyGroupId == groupId, cancellationToken);

        if (category is null)
        {
            return false;
        }

        _db.ShoppingCategories.Remove(category);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<List<SupermarketDto>> GetSupermarketsAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        await EnsureDefaultCategoriesAsync(groupId, cancellationToken);

        List<Supermarket> markets = await _db.Supermarkets
            .AsNoTracking()
            .Include(m => m.CategoryOrders)
            .Where(m => m.FamilyGroupId == groupId)
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);

        return markets.Select(MapSupermarket).ToList();
    }

    public async Task<SupermarketDto> CreateSupermarketAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Der Name des Supermarkts darf nicht leer sein.");
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        List<ShoppingCategory> categories = await _db.ShoppingCategories
            .AsNoTracking()
            .Where(c => c.FamilyGroupId == groupId)
            .OrderBy(c => c.DefaultSortOrder)
            .ToListAsync(cancellationToken);

        Supermarket market = new()
        {
            FamilyGroupId = groupId,
            Name = name.Trim()
        };

        int idx = 0;
        foreach (var cat in categories)
        {
            market.CategoryOrders.Add(new SupermarketCategoryOrder
            {
                SupermarketId = market.Id,
                CategoryId = cat.Id,
                SortOrder = idx++
            });
        }

        _db.Supermarkets.Add(market);
        await _db.SaveChangesAsync(cancellationToken);

        return MapSupermarket(market);
    }

    public async Task<bool> DeleteSupermarketAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        Supermarket? market = await _db.Supermarkets
            .FirstOrDefaultAsync(m => m.Id == id && m.FamilyGroupId == groupId, cancellationToken);

        if (market is null)
        {
            return false;
        }

        _db.Supermarkets.Remove(market);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<SupermarketDto?> UpdateSupermarketCategoryOrderAsync(
        Guid supermarketId,
        List<Guid> orderedCategoryIds,
        CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        Supermarket? market = await _db.Supermarkets
            .Include(m => m.CategoryOrders)
            .FirstOrDefaultAsync(m => m.Id == supermarketId && m.FamilyGroupId == groupId, cancellationToken);

        if (market is null)
        {
            return null;
        }

        _db.SupermarketCategoryOrders.RemoveRange(market.CategoryOrders);
        market.CategoryOrders.Clear();

        for (int i = 0; i < orderedCategoryIds.Count; i++)
        {
            market.CategoryOrders.Add(new SupermarketCategoryOrder
            {
                SupermarketId = market.Id,
                CategoryId = orderedCategoryIds[i],
                SortOrder = i
            });
        }

        market.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return MapSupermarket(market);
    }

    private async Task EnsureDefaultCategoriesAsync(Guid groupId, CancellationToken cancellationToken)
    {
        bool any = await _db.ShoppingCategories.AnyAsync(c => c.FamilyGroupId == groupId, cancellationToken);
        if (any)
        {
            return;
        }

        for (int i = 0; i < DefaultCategories.Length; i++)
        {
            _db.ShoppingCategories.Add(new ShoppingCategory
            {
                FamilyGroupId = groupId,
                Name = DefaultCategories[i],
                DefaultSortOrder = i
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
    }

    private static SupermarketDto MapSupermarket(Supermarket market)
    {
        List<Guid> ordered = market.CategoryOrders
            .OrderBy(o => o.SortOrder)
            .Select(o => o.CategoryId)
            .ToList();

        return new SupermarketDto(market.Id, market.Name, ordered);
    }
}
