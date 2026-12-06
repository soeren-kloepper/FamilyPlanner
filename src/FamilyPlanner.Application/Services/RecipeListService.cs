using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class RecipeListService : IRecipeListService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<RecipeListService> _logger;

    public RecipeListService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        ILogger<RecipeListService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<List<RecipeListDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var lists = await _db.RecipeLists
            .Include(l => l.Entries)
            .AsNoTracking()
            .Where(l => l.FamilyGroupId == groupId)
            .OrderBy(l => l.Name)
            .ToListAsync(cancellationToken);

        return lists.Select(MapToDto).ToList();
    }

    public async Task<RecipeListDto> CreateAsync(CreateRecipeListDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        RecipeList list = new()
        {
            FamilyGroupId = groupId,
            Name = dto.Name.Trim(),
            ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#4CAF50" : dto.ColorHex.Trim(),
            Description = dto.Description?.Trim() ?? string.Empty,
            ForBreakfast = dto.ForBreakfast,
            ForLunch = dto.ForLunch,
            ForDinner = dto.ForDinner
        };

        _db.RecipeLists.Add(list);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezeptliste '{Name}' angelegt.", list.Name);
        return MapToDto(list);
    }

    public async Task<RecipeListDto?> UpdateAsync(Guid id, UpdateRecipeListDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var list = await _db.RecipeLists
            .Include(l => l.Entries)
            .FirstOrDefaultAsync(l => l.Id == id && l.FamilyGroupId == groupId, cancellationToken);

        if (list is null)
        {
            return null;
        }

        list.Name = dto.Name.Trim();
        list.ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#4CAF50" : dto.ColorHex.Trim();
        list.Description = dto.Description?.Trim() ?? string.Empty;
        list.ForBreakfast = dto.ForBreakfast;
        list.ForLunch = dto.ForLunch;
        list.ForDinner = dto.ForDinner;
        list.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return MapToDto(list);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var list = await _db.RecipeLists
            .FirstOrDefaultAsync(l => l.Id == id && l.FamilyGroupId == groupId, cancellationToken);

        if (list is null)
        {
            return false;
        }

        _db.RecipeLists.Remove(list);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> AddRecipeToListAsync(Guid listId, Guid recipeId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        bool listExists = await _db.RecipeLists.AnyAsync(l => l.Id == listId && l.FamilyGroupId == groupId, cancellationToken);
        bool recipeExists = await _db.Recipes.AnyAsync(r => r.Id == recipeId && r.FamilyGroupId == groupId, cancellationToken);

        if (!listExists || !recipeExists)
        {
            return false;
        }

        bool alreadyLinked = await _db.RecipeListEntries.AnyAsync(
            e => e.RecipeListId == listId && e.RecipeId == recipeId,
            cancellationToken);

        if (alreadyLinked)
        {
            return true;
        }

        _db.RecipeListEntries.Add(new RecipeListEntry
        {
            RecipeListId = listId,
            RecipeId = recipeId
        });

        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveRecipeFromListAsync(Guid listId, Guid recipeId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var entry = await _db.RecipeListEntries
            .Include(e => e.RecipeList)
            .FirstOrDefaultAsync(e =>
                e.RecipeListId == listId &&
                e.RecipeId == recipeId &&
                e.RecipeList != null &&
                e.RecipeList.FamilyGroupId == groupId,
                cancellationToken);

        if (entry is null)
        {
            return false;
        }

        _db.RecipeListEntries.Remove(entry);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static RecipeListDto MapToDto(RecipeList list)
    {
        return new RecipeListDto(
            list.Id,
            list.Name,
            list.ColorHex,
            list.Description,
            list.Entries.Select(e => e.RecipeId).ToList(),
            list.ForBreakfast,
            list.ForLunch,
            list.ForDinner);
    }
}
