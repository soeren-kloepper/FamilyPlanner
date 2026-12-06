using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Shared.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class RecipeService : IRecipeService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly IPantryService _pantryService;
    private readonly ILogger<RecipeService> _logger;
    private readonly IRecipeImageStorageService? _imageStorage;
    private readonly IUnitService? _unitService;

    public RecipeService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        IPantryService pantryService,
        ILogger<RecipeService> logger,
        IRecipeImageStorageService? imageStorage = null,
        IUnitService? unitService = null)
    {
        _db = db;
        _currentUser = currentUser;
        _pantryService = pantryService;
        _logger = logger;
        _imageStorage = imageStorage;
        _unitService = unitService;
    }

    public async Task<List<RecipeDto>> GetAllAsync(
        string? searchTerm = null,
        RecipeCategory? category = null,
        CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        IQueryable<Recipe> query = _db.Recipes
            .Include(r => r.Ingredients.OrderBy(i => i.SortOrder))
            .Include(r => r.Steps.OrderBy(s => s.StepNumber))
            .Include(r => r.ListEntries)
                .ThenInclude(le => le.RecipeList)
            .Include(r => r.Ratings)
                .ThenInclude(rt => rt.FamilyMember)
            .Include(r => r.LinkedSubRecipes.OrderBy(rl => rl.SortOrder))
                .ThenInclude(rl => rl.ChildRecipe)
                    .ThenInclude(c => c.Ingredients.OrderBy(i => i.SortOrder))
            .Include(r => r.LinkedSubRecipes.OrderBy(rl => rl.SortOrder))
                .ThenInclude(rl => rl.ChildRecipe)
                    .ThenInclude(c => c.Steps.OrderBy(s => s.StepNumber))
            .AsNoTracking()
            .Where(r => r.FamilyGroupId == groupId);

        if (!string.IsNullOrWhiteSpace(searchTerm))
        {
            string term = searchTerm.Trim().ToLower();
            query = query.Where(r => r.Title.ToLower().Contains(term) || r.Description.ToLower().Contains(term));
        }

        if (category.HasValue)
        {
            query = query.Where(r => r.Category == category.Value);
        }

        var recipes = await query
            .OrderBy(r => r.Title)
            .ToListAsync(cancellationToken);

        List<RecipeDto> result = [];
        foreach (var r in recipes)
        {
            result.Add(MapToDto(r));
        }

        return result;
    }

    public async Task<RecipeDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients.OrderBy(i => i.SortOrder))
            .Include(r => r.Steps.OrderBy(s => s.StepNumber))
            .Include(r => r.ListEntries)
                .ThenInclude(le => le.RecipeList)
            .Include(r => r.Ratings)
                .ThenInclude(rt => rt.FamilyMember)
            .Include(r => r.LinkedSubRecipes.OrderBy(rl => rl.SortOrder))
                .ThenInclude(rl => rl.ChildRecipe)
                    .ThenInclude(c => c.Ingredients.OrderBy(i => i.SortOrder))
            .Include(r => r.LinkedSubRecipes.OrderBy(rl => rl.SortOrder))
                .ThenInclude(rl => rl.ChildRecipe)
                    .ThenInclude(c => c.Steps.OrderBy(s => s.StepNumber))
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            return null;
        }

        return MapToDto(recipe);
    }

    public async Task<RecipeDto> CreateAsync(CreateRecipeDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Neues Rezept '{Title}' wird angelegt.", dto.Title);

        string? storedImageUrl = _imageStorage is not null
            ? await _imageStorage.EnsureLocalImageAsync(dto.ImageUrl, cancellationToken)
            : dto.ImageUrl;

        Recipe recipe = new()
        {
            FamilyGroupId = groupId,
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            Category = dto.Category,
            Servings = dto.Servings > 0 ? dto.Servings : 4,
            PreparationTimeMinutes = dto.PreparationTimeMinutes,
            CookingTimeMinutes = dto.CookingTimeMinutes,
            Instructions = dto.Instructions.Trim(),
            Tips = dto.Tips?.Trim() ?? string.Empty,
            PersonalNotes = dto.PersonalNotes?.Trim() ?? string.Empty,
            IsThermomix = dto.IsThermomix,
            ImageUrl = storedImageUrl,
            SourceUrl = dto.SourceUrl,
            SourceType = dto.SourceType,
            TimesCooked = 0,
            LastCookedDate = null
        };

        int ingOrder = 0;
        foreach (var ing in dto.Ingredients)
        {
            string unitName = await ResolveCanonicalUnitAsync(ing.Unit, cancellationToken);
            recipe.Ingredients.Add(new RecipeIngredient
            {
                Name = ing.Name.Trim(),
                Quantity = ing.Quantity,
                Unit = unitName,
                IsOptional = ing.IsOptional,
                GroupName = ing.GroupName?.Trim() ?? string.Empty,
                SortOrder = ingOrder++
            });
        }

        if (dto.Steps is { Count: > 0 })
        {
            int stepNumber = 1;
            foreach (var step in dto.Steps)
            {
                if (string.IsNullOrWhiteSpace(step.Instruction))
                {
                    continue;
                }

                recipe.Steps.Add(new RecipeStep
                {
                    StepNumber = step.StepNumber > 0 ? step.StepNumber : stepNumber,
                    GroupName = step.GroupName?.Trim() ?? string.Empty,
                    Instruction = step.Instruction.Trim(),
                    ThermomixSettings = string.IsNullOrWhiteSpace(step.ThermomixSettings) ? null : step.ThermomixSettings.Trim()
                });
                stepNumber++;
            }

            if (string.IsNullOrWhiteSpace(recipe.Instructions) && recipe.Steps.Count > 0)
            {
                recipe.Instructions = string.Join("\n\n", recipe.Steps.Select(s => $"{s.StepNumber}. {s.Instruction}"));
            }
        }

        if (dto.RecipeListIds is { Count: > 0 })
        {
            List<Guid> validListIds = await _db.RecipeLists
                .Where(l => l.FamilyGroupId == groupId && dto.RecipeListIds.Contains(l.Id))
                .Select(l => l.Id)
                .ToListAsync(cancellationToken);

            foreach (Guid listId in validListIds.Distinct())
            {
                recipe.ListEntries.Add(new RecipeListEntry { RecipeListId = listId });
            }
        }

        if (dto.LinkedRecipeIds is { Count: > 0 })
        {
            List<Guid> validChildIds = await _db.Recipes
                .Where(r => r.FamilyGroupId == groupId && dto.LinkedRecipeIds.Contains(r.Id))
                .Select(r => r.Id)
                .ToListAsync(cancellationToken);

            int linkOrder = 0;
            foreach (Guid childId in dto.LinkedRecipeIds.Distinct().Where(id => validChildIds.Contains(id)))
            {
                recipe.LinkedSubRecipes.Add(new RecipeLink
                {
                    ChildRecipeId = childId,
                    SortOrder = linkOrder++
                });
            }
        }

        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezept '{Title}' erfolgreich mit ID {Id} gespeichert.", recipe.Title, recipe.Id);

        return await GetByIdAsync(recipe.Id, cancellationToken) ?? MapToDto(recipe);
    }

    public async Task<RecipeDto?> UpdateAsync(Guid id, UpdateRecipeDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .Include(r => r.Steps)
            .Include(r => r.ListEntries)
            .Include(r => r.LinkedSubRecipes)
            .FirstOrDefaultAsync(r => r.Id == id && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            _logger.LogWarning("Rezept mit ID {Id} nicht gefunden.", id);
            return null;
        }

        string? storedImageUrl = _imageStorage is not null
            ? await _imageStorage.EnsureLocalImageAsync(dto.ImageUrl, cancellationToken)
            : dto.ImageUrl;

        recipe.Title = dto.Title.Trim();
        recipe.Description = dto.Description.Trim();
        recipe.Category = dto.Category;
        recipe.Servings = dto.Servings > 0 ? dto.Servings : 4;
        recipe.PreparationTimeMinutes = dto.PreparationTimeMinutes;
        recipe.CookingTimeMinutes = dto.CookingTimeMinutes;
        recipe.Instructions = dto.Instructions.Trim();
        recipe.Tips = dto.Tips?.Trim() ?? string.Empty;
        recipe.PersonalNotes = dto.PersonalNotes?.Trim() ?? string.Empty;
        recipe.IsThermomix = dto.IsThermomix;
        recipe.ImageUrl = storedImageUrl;
        recipe.SourceUrl = dto.SourceUrl;
        recipe.UpdatedAt = DateTime.UtcNow;

        // Zutaten aktualisieren: Alte entfernen und neue hinzufügen
        recipe.Ingredients.Clear();
        int ingOrder = 0;
        foreach (var ing in dto.Ingredients)
        {
            string unitName = await ResolveCanonicalUnitAsync(ing.Unit, cancellationToken);
            recipe.Ingredients.Add(new RecipeIngredient
            {
                RecipeId = recipe.Id,
                Name = ing.Name.Trim(),
                Quantity = ing.Quantity,
                Unit = unitName,
                IsOptional = ing.IsOptional,
                GroupName = ing.GroupName?.Trim() ?? string.Empty,
                SortOrder = ingOrder++
            });
        }

        if (dto.Steps is not null)
        {
            recipe.Steps.Clear();
            int stepNumber = 1;
            foreach (var step in dto.Steps)
            {
                if (string.IsNullOrWhiteSpace(step.Instruction))
                {
                    continue;
                }

                recipe.Steps.Add(new RecipeStep
                {
                    RecipeId = recipe.Id,
                    StepNumber = step.StepNumber > 0 ? step.StepNumber : stepNumber,
                    GroupName = step.GroupName?.Trim() ?? string.Empty,
                    Instruction = step.Instruction.Trim(),
                    ThermomixSettings = string.IsNullOrWhiteSpace(step.ThermomixSettings) ? null : step.ThermomixSettings.Trim()
                });
                stepNumber++;
            }

            if (string.IsNullOrWhiteSpace(recipe.Instructions) && recipe.Steps.Count > 0)
            {
                recipe.Instructions = string.Join("\n\n", recipe.Steps.Select(s => $"{s.StepNumber}. {s.Instruction}"));
            }
        }

        if (dto.RecipeListIds is not null)
        {
            recipe.ListEntries.Clear();
            List<Guid> validListIds = await _db.RecipeLists
                .Where(l => l.FamilyGroupId == groupId && dto.RecipeListIds.Contains(l.Id))
                .Select(l => l.Id)
                .ToListAsync(cancellationToken);

            foreach (Guid listId in validListIds.Distinct())
            {
                recipe.ListEntries.Add(new RecipeListEntry
                {
                    RecipeId = recipe.Id,
                    RecipeListId = listId
                });
            }
        }

        if (dto.LinkedRecipeIds is not null)
        {
            recipe.LinkedSubRecipes.Clear();
            List<Guid> requestedIds = dto.LinkedRecipeIds
                .Where(childId => childId != recipe.Id)
                .Distinct()
                .ToList();

            if (requestedIds.Count > 0)
            {
                List<Guid> validChildIds = await _db.Recipes
                    .Where(r => r.FamilyGroupId == groupId && requestedIds.Contains(r.Id))
                    .Select(r => r.Id)
                    .ToListAsync(cancellationToken);

                // Direkte Rückverknüpfungen verhindern (Zyklusschutz)
                List<Guid> reverseLinkedIds = await _db.RecipeLinks
                    .Where(rl => rl.ChildRecipeId == recipe.Id && validChildIds.Contains(rl.ParentRecipeId))
                    .Select(rl => rl.ParentRecipeId)
                    .ToListAsync(cancellationToken);

                int linkOrder = 0;
                foreach (Guid childId in requestedIds.Where(cid => validChildIds.Contains(cid) && !reverseLinkedIds.Contains(cid)))
                {
                    recipe.LinkedSubRecipes.Add(new RecipeLink
                    {
                        ParentRecipeId = recipe.Id,
                        ChildRecipeId = childId,
                        SortOrder = linkOrder++
                    });
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(recipe.Id, cancellationToken);
    }

    public async Task<RecipeDto?> UpdatePersonalNotesAsync(Guid id, string personalNotes, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var recipe = await _db.Recipes
            .FirstOrDefaultAsync(r => r.Id == id && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            return null;
        }

        recipe.PersonalNotes = personalNotes?.Trim() ?? string.Empty;
        recipe.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(recipe.Id, cancellationToken);
    }

    public async Task<RecipeDto?> SetRatingAsync(Guid recipeId, SetRecipeRatingDto dto, CancellationToken cancellationToken = default)
    {
        if (dto.Stars < 0 || dto.Stars > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(dto.Stars), "Bewertung muss zwischen 0 und 5 Sternen liegen.");
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        bool recipeExists = await _db.Recipes
            .AnyAsync(r => r.Id == recipeId && r.FamilyGroupId == groupId, cancellationToken);

        if (!recipeExists)
        {
            return null;
        }

        bool memberExists = await _db.FamilyMembers
            .AnyAsync(m => m.Id == dto.FamilyMemberId && m.FamilyGroupId == groupId, cancellationToken);

        if (!memberExists)
        {
            throw new InvalidOperationException("Das ausgewählte Familienmitglied wurde nicht gefunden.");
        }

        RecipeRating? existing = await _db.RecipeRatings
            .FirstOrDefaultAsync(rt => rt.RecipeId == recipeId && rt.FamilyMemberId == dto.FamilyMemberId, cancellationToken);

        if (existing is null)
        {
            _db.RecipeRatings.Add(new RecipeRating
            {
                RecipeId = recipeId,
                FamilyMemberId = dto.FamilyMemberId,
                Stars = dto.Stars
            });
        }
        else
        {
            existing.Stars = dto.Stars;
            existing.UpdatedAt = DateTime.UtcNow;
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(recipeId, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .Include(r => r.Steps)
            .Include(r => r.ListEntries)
            .Include(r => r.LinkedSubRecipes)
            .FirstOrDefaultAsync(r => r.Id == id && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            return false;
        }

        _db.Recipes.Remove(recipe);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezept mit ID {Id} gelöscht.", id);
        return true;
    }

    public async Task<CookRecipeResultDto> CookRecipeAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .Include(r => r.LinkedSubRecipes)
                .ThenInclude(rl => rl.ChildRecipe)
                    .ThenInclude(c => c.Ingredients)
            .FirstOrDefaultAsync(r => r.Id == recipeId && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            throw new InvalidOperationException($"Das Rezept mit ID {recipeId} wurde nicht gefunden.");
        }

        _logger.LogInformation("Rezept '{Title}' wird gekocht für {Servings} Portionen.", recipe.Title, servings);

        decimal ratio = recipe.Servings > 0 ? (decimal)servings / recipe.Servings : 1.0m;

        List<RecipeIngredientDto> ingDtos = [];
        foreach (var ing in recipe.Ingredients)
        {
            ingDtos.Add(new RecipeIngredientDto(ing.Id, ing.Name, ing.Quantity, ing.Unit, ing.IsOptional));
        }

        foreach (var link in recipe.LinkedSubRecipes)
        {
            if (link.ChildRecipe is null)
            {
                continue;
            }

            decimal childBaseServings = link.ChildRecipe.Servings > 0 ? link.ChildRecipe.Servings : 4m;
            decimal childToParentFactor = ratio * ((recipe.Servings > 0 ? recipe.Servings : 4m) / childBaseServings);
            foreach (var ing in link.ChildRecipe.Ingredients)
            {
                ingDtos.Add(new RecipeIngredientDto(ing.Id, ing.Name, ing.Quantity * childToParentFactor, ing.Unit, ing.IsOptional));
            }
        }

        // Zutaten aus Vorratskammer abbuchen
        List<string> warnings = await _pantryService.DeductIngredientsAsync(ingDtos, ratio, cancellationToken);

        // Historie & Statistik aktualisieren
        recipe.TimesCooked++;
        recipe.LastCookedDate = DateTime.UtcNow;
        recipe.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Rezept '{Title}' erfolgreich gekocht. Gesamtanzahl: {TimesCooked}.", recipe.Title, recipe.TimesCooked);

        return new CookRecipeResultDto(
            true,
            recipe.Title,
            DateTime.UtcNow,
            warnings
        );
    }

    public async Task<int> AddMissingIngredientsToShoppingListAsync(Guid recipeId, int servings = 4, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .Include(r => r.LinkedSubRecipes)
                .ThenInclude(rl => rl.ChildRecipe)
                    .ThenInclude(c => c.Ingredients)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == recipeId && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            return 0;
        }

        decimal ratio = recipe.Servings > 0 ? (decimal)servings / recipe.Servings : 1.0m;
        int addedCount = 0;
        string recipeNote = $"Für Rezept '{recipe.Title}'";

        List<(string Name, decimal Needed, string Unit)> allIngredients = recipe.Ingredients
            .Select(i => (i.Name, i.Quantity * ratio, i.Unit))
            .ToList();

        foreach (var link in recipe.LinkedSubRecipes)
        {
            if (link.ChildRecipe is null)
            {
                continue;
            }

            decimal childRatio = link.ChildRecipe.Servings > 0 ? (decimal)servings / link.ChildRecipe.Servings : 1.0m;
            foreach (var ing in link.ChildRecipe.Ingredients)
            {
                allIngredients.Add((ing.Name, ing.Quantity * childRatio, ing.Unit));
            }
        }

        foreach (var ing in allIngredients)
        {
            decimal needed = ing.Needed;
            string trimmedName = ing.Name.Trim();
            string ingUnit = ing.Unit.Trim();

            // Aktuellen freien (nicht reservierten) Vorrat über alle Chargen hinweg (ältestes MHD zuerst) prüfen & reservieren
            List<PantryItem> matchingPantry = await _db.PantryItems
                .Where(p => p.FamilyGroupId == groupId && !p.IsPendingPutAway && p.Name.ToLower() == trimmedName.ToLower())
                .OrderBy(p => p.ExpirationDate == null ? 1 : 0)
                .ThenBy(p => p.ExpirationDate)
                .ToListAsync(cancellationToken);

            decimal remainingNeeded = needed;
            string compareUnit = ingUnit;
            if (UnitConverter.TryConvertToBase(needed, ingUnit, out decimal neededBase, out string neededBaseUnit))
            {
                remainingNeeded = neededBase;
                compareUnit = neededBaseUnit;
            }

            foreach (var p in matchingPantry)
            {
                if (remainingNeeded <= 0m)
                {
                    break;
                }

                if (!UnitConverter.AreCompatible(p.Unit, ingUnit))
                {
                    continue;
                }

                decimal freeInPantryUnit = Math.Max(0m, p.Quantity - p.ReservedQuantity);
                if (freeInPantryUnit <= 0m)
                {
                    continue;
                }

                decimal freeInCompare = UnitConverter.ConvertUnit(freeInPantryUnit, p.Unit, compareUnit);
                if (freeInCompare <= 0m)
                {
                    continue;
                }

                decimal reserveInCompare = Math.Min(remainingNeeded, freeInCompare);
                decimal reserveInPantryUnit = UnitConverter.ConvertUnit(reserveInCompare, compareUnit, p.Unit);

                p.ReservedQuantity = Math.Min(p.Quantity, p.ReservedQuantity + reserveInPantryUnit);
                p.UpdatedAt = DateTime.UtcNow;
                remainingNeeded -= reserveInCompare;
            }

            if (remainingNeeded > 0m)
            {
                (decimal buyQuantity, string buyUnit) = UnitConverter.NormalizeDisplay(remainingNeeded, compareUnit);

                _db.ShoppingListItems.Add(new ShoppingListItem
                {
                    FamilyGroupId = groupId,
                    Name = trimmedName,
                    Quantity = buyQuantity,
                    Unit = buyUnit,
                    Category = "Zutaten",
                    Note = recipeNote,
                    IsPurchased = false
                });

                addedCount++;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        _logger.LogInformation("{Count} fehlende Zutaten für Rezept '{Title}' zur Einkaufsliste hinzugefügt.", addedCount, recipe.Title);

        return addedCount;
    }

    public Task<string?> UploadImageAsync(Stream fileStream, string fileName, string contentType, CancellationToken cancellationToken = default)
    {
        return Task.FromResult<string?>(null);
    }

    private static RecipeDto MapToDto(Recipe r)
    {
        List<RecipeIngredientDto> ingDtos = r.Ingredients
            .OrderBy(i => i.SortOrder)
            .Select(ing => new RecipeIngredientDto(
                ing.Id,
                ing.Name,
                ing.Quantity,
                ing.Unit,
                ing.IsOptional,
                ing.GroupName))
            .ToList();

        List<RecipeStepDto> stepDtos = r.Steps
            .OrderBy(s => s.StepNumber)
            .Select(s => new RecipeStepDto(
                s.Id,
                s.StepNumber,
                s.GroupName,
                s.Instruction,
                s.ThermomixSettings))
            .ToList();

        List<RecipeListSummaryDto> listDtos = r.ListEntries
            .Where(le => le.RecipeList is not null)
            .OrderBy(le => le.RecipeList!.Name)
            .Select(le => new RecipeListSummaryDto(
                le.RecipeList!.Id,
                le.RecipeList.Name,
                le.RecipeList.ColorHex))
            .ToList();

        List<LinkedRecipeDto> linkedDtos = r.LinkedSubRecipes
            .Where(rl => rl.ChildRecipe is not null)
            .OrderBy(rl => rl.SortOrder)
            .Select(rl =>
            {
                var child = rl.ChildRecipe!;
                return new LinkedRecipeDto(
                    child.Id,
                    child.Title,
                    child.ImageUrl,
                    child.Servings,
                    child.PreparationTimeMinutes,
                    child.CookingTimeMinutes,
                    child.Ingredients
                        .OrderBy(i => i.SortOrder)
                        .Select(i => new RecipeIngredientDto(i.Id, i.Name, i.Quantity, i.Unit, i.IsOptional, i.GroupName))
                        .ToList(),
                    child.Steps
                        .OrderBy(s => s.StepNumber)
                        .Select(s => new RecipeStepDto(s.Id, s.StepNumber, s.GroupName, s.Instruction, s.ThermomixSettings))
                        .ToList());
            })
            .ToList();

        List<RecipeRatingDto> ratingDtos = r.Ratings
            .Where(rt => rt.FamilyMember is not null)
            .OrderBy(rt => rt.FamilyMember!.Name)
            .Select(rt => new RecipeRatingDto(
                rt.FamilyMemberId,
                rt.FamilyMember!.Name,
                rt.FamilyMember.ColorHex,
                rt.Stars))
            .ToList();

        double averageRating = ratingDtos.Count > 0
            ? Math.Round(ratingDtos.Average(rt => rt.Stars), 1)
            : 0;

        return new RecipeDto(
            r.Id,
            r.Title,
            r.Description,
            r.Category,
            r.Servings,
            r.PreparationTimeMinutes,
            r.CookingTimeMinutes,
            r.Instructions,
            r.ImageUrl,
            r.SourceUrl,
            r.SourceType,
            r.LastCookedDate,
            r.TimesCooked,
            ingDtos,
            stepDtos,
            listDtos,
            r.Tips,
            r.PersonalNotes,
            r.IsThermomix,
            linkedDtos,
            averageRating,
            ratingDtos.Count,
            ratingDtos
        );
    }

    private async Task<string> ResolveCanonicalUnitAsync(string rawUnit, CancellationToken cancellationToken)
    {
        string trimmed = string.IsNullOrWhiteSpace(rawUnit) ? "Stk" : rawUnit.Trim();
        if (_unitService is null)
        {
            return trimmed;
        }

        var ensured = await _unitService.EnsureUnitAsync(trimmed, cancellationToken);
        return ensured.Name;
    }
}
