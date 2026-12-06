using System.Globalization;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Shared.Helpers;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class MealPlanningService : IMealPlanningService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly IRecipeService _recipeService;
    private readonly ILogger<MealPlanningService> _logger;
    private readonly IGoogleCalendarClient? _googleCalendarClient;

    public MealPlanningService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        IRecipeService recipeService,
        ILogger<MealPlanningService> logger,
        IGoogleCalendarClient? googleCalendarClient = null)
    {
        _db = db;
        _currentUser = currentUser;
        _recipeService = recipeService;
        _logger = logger;
        _googleCalendarClient = googleCalendarClient;
    }

    public async Task<MealPlanDto?> GetPlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var plan = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe)
            .Include(p => p.DayAbsences)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.FamilyGroupId == groupId && p.Year == year && p.CalendarWeek == calendarWeek, cancellationToken);

        if (plan is null)
        {
            return null;
        }

        return MapToDto(plan);
    }

    public async Task<MealPlanDto> GetOrCreatePlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var existing = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe)
            .Include(p => p.DayAbsences)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.FamilyGroupId == groupId && p.Year == year && p.CalendarWeek == calendarWeek, cancellationToken);

        if (existing is not null)
        {
            return MapToDto(existing);
        }

        DateTime monday = GetFirstDateOfWeek(year, calendarWeek);
        DateTime sunday = monday.AddDays(6);

        var plan = new MealPlan
        {
            FamilyGroupId = groupId,
            Year = year,
            CalendarWeek = calendarWeek,
            StartDate = monday,
            EndDate = sunday
        };

        _db.MealPlans.Add(plan);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(plan);
    }

    public async Task<List<MealPlanDto>> GetRecentPlansAsync(int count = 4, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var plans = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe)
            .Include(p => p.DayAbsences)
            .AsNoTracking()
            .Where(p => p.FamilyGroupId == groupId)
            .OrderByDescending(p => p.Year)
            .ThenByDescending(p => p.CalendarWeek)
            .Take(count)
            .ToListAsync(cancellationToken);

        List<MealPlanDto> result = [];
        foreach (var p in plans)
        {
            result.Add(MapToDto(p));
        }

        return result;
    }

    public async Task<MealPlanDto> GenerateWeeklyPlanAsync(GenerateMealPlanRequestDto request, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Wochenessensplan wird generiert für Jahr {Year}, KW {Week} mit {Count} Hauptgerichten.",
            request.Year, request.CalendarWeek, request.MainDishCount);

        if (request.MainDishCount <= 0)
        {
            throw new ArgumentException("Die Anzahl der Hauptgerichte muss größer als 0 sein.", nameof(request.MainDishCount));
        }

        // Berechne Start- und Enddatum der Kalenderwoche (Montag bis Sonntag)
        DateTime monday = GetFirstDateOfWeek(request.Year, request.CalendarWeek);
        DateTime sunday = monday.AddDays(6);

        // Prüfe ob bereits ein Plan für diese Woche existiert
        var existingPlan = await _db.MealPlans
            .Include(p => p.Items)
            .Include(p => p.DayAbsences)
            .FirstOrDefaultAsync(p => p.FamilyGroupId == groupId && p.Year == request.Year && p.CalendarWeek == request.CalendarWeek, cancellationToken);

        MealPlan plan;
        if (existingPlan is not null)
        {
            plan = existingPlan;
            // Vorhandene automatisch generierte Einträge löschen, die noch nicht gekocht wurden
            var unmadeItems = plan.Items.Where(i => !i.IsCooked).ToList();
            if (unmadeItems.Count > 0)
            {
                await DeleteCookingCalendarEventsAsync(groupId, unmadeItems.Select(i => i.Id), cancellationToken);
            }

            foreach (var item in unmadeItems)
            {
                plan.Items.Remove(item);
                _db.MealPlanItems.Remove(item);
            }
        }
        else
        {
            plan = new MealPlan
            {
                FamilyGroupId = groupId,
                Year = request.Year,
                CalendarWeek = request.CalendarWeek,
                StartDate = monday,
                EndDate = sunday,
                Notes = $"Automatisch generierter Essensplan für KW {request.CalendarWeek}/{request.Year}"
            };
            _db.MealPlans.Add(plan);
        }

        #region Gewichtete Zufallsauswahl der Rezepte
        // Alle Rezepte inkl. zugeordneter Rezeptlisten und Bewertungen laden
        var allRecipes = await _db.Recipes
            .Include(r => r.ListEntries)
                .ThenInclude(le => le.RecipeList)
            .Include(r => r.Ratings)
            .AsNoTracking()
            .Where(r => r.FamilyGroupId == groupId)
            .ToListAsync(cancellationToken);

        if (allRecipes.Count == 0)
        {
            throw new InvalidOperationException("Es sind noch keine Rezepte hinterlegt. Bitte legen Sie zuerst Rezepte an.");
        }

        // Rezeptlisten-Zuordnung zur gewünschten Mahlzeit (Frühstück, Mittagessen, Abendbrot) auswerten
        List<Recipe> candidatePool = request.MealType switch
        {
            MealType.Breakfast => allRecipes.Where(r => r.ListEntries.Any(le => le.RecipeList != null && le.RecipeList.ForBreakfast)).ToList(),
            MealType.Lunch => allRecipes.Where(r => r.ListEntries.Any(le => le.RecipeList != null && le.RecipeList.ForLunch)).ToList(),
            MealType.Dinner => allRecipes.Where(r => r.ListEntries.Any(le => le.RecipeList != null && le.RecipeList.ForDinner)).ToList(),
            _ => []
        };

        if (candidatePool.Count == 0)
        {
            candidatePool = allRecipes;
        }

        // Ziel-Tage bestimmen (Standard: Montag bis Freitag/Sonntag je nach Anzahl)
        List<DayOfWeek> targetDays = request.TargetDays ?? [
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday,
            DayOfWeek.Saturday,
            DayOfWeek.Sunday
        ];

        List<Guid> activeMemberIds = await _db.FamilyMembers
            .AsNoTracking()
            .Where(m => m.FamilyGroupId == groupId && m.IsActive)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

        Dictionary<DayOfWeek, HashSet<Guid>> absentByDay = plan.DayAbsences
            .GroupBy(a => a.DayOfWeek)
            .ToDictionary(g => g.Key, g => g.Select(a => a.FamilyMemberId).ToHashSet());

        HashSet<Guid> alreadyUsedRecipeIds = plan.Items
            .Where(i => i.RecipeId.HasValue)
            .Select(i => i.RecipeId!.Value)
            .ToHashSet();

        // Wähle n Rezepte gewichtet nach "am längsten nicht gekocht" + Bewertung (ohne abwesende Mitglieder am jeweiligen Tag)
        var selectedAssignments = SelectRecipesWeightedForDays(
            candidatePool,
            request.MainDishCount,
            targetDays,
            activeMemberIds,
            absentByDay,
            alreadyUsedRecipeIds);

        foreach (var (recipe, day) in selectedAssignments)
        {
            int dayOffset = ((int)day - (int)DayOfWeek.Monday + 7) % 7;
            DateTime targetDate = monday.AddDays(dayOffset);

            int attendingCount = GetAttendingCountForDay(activeMemberIds, absentByDay, day);

            MealPlanItem planItem = new()
            {
                MealPlanId = plan.Id,
                Date = targetDate,
                DayOfWeek = day,
                MealType = request.MealType,
                RecipeId = recipe.Id,
                CustomTitle = recipe.Title,
                Servings = attendingCount > 0 ? attendingCount : recipe.Servings,
                Notes = $"Vorschlag aus Rezeptpool ({recipe.Category})",
                IsCooked = false
            };

            plan.Items.Add(planItem);
        }
        #endregion

        await _db.SaveChangesAsync(cancellationToken);

        foreach (var createdItem in plan.Items.Where(i => !i.IsCooked))
        {
            Recipe? itemRecipe = createdItem.RecipeId.HasValue
                ? allRecipes.FirstOrDefault(r => r.Id == createdItem.RecipeId.Value)
                : null;
            await UpsertCookingCalendarEventAsync(groupId, createdItem, itemRecipe, cancellationToken);
        }

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Essensplan für KW {Week}/{Year} erfolgreich generiert mit {Count} Mahlzeiten.",
            plan.CalendarWeek, plan.Year, plan.Items.Count);

        return await GetPlanForWeekAsync(plan.Year, plan.CalendarWeek, cancellationToken) ?? MapToDto(plan);
    }

    public async Task<MealPlanItemDto> AddPlanItemAsync(Guid mealPlanId, AddMealPlanItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var plan = await _db.MealPlans.FirstOrDefaultAsync(p => p.Id == mealPlanId && p.FamilyGroupId == groupId, cancellationToken);
        if (plan is null)
        {
            throw new InvalidOperationException($"Der Essensplan mit ID {mealPlanId} wurde nicht gefunden.");
        }

        Recipe? recipe = null;
        string title = dto.CustomTitle;
        if (dto.RecipeId.HasValue)
        {
            recipe = await _db.Recipes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == dto.RecipeId.Value && r.FamilyGroupId == groupId, cancellationToken);
            if (string.IsNullOrWhiteSpace(title))
            {
                title = recipe?.Title ?? "Mahlzeit";
            }
        }

        MealPlanItem item = new()
        {
            MealPlanId = mealPlanId,
            Date = dto.Date,
            DayOfWeek = dto.DayOfWeek,
            MealType = dto.MealType,
            RecipeId = dto.RecipeId,
            CustomTitle = string.IsNullOrWhiteSpace(title) ? "Mahlzeit" : title.Trim(),
            Servings = dto.Servings > 0 ? dto.Servings : 4,
            Notes = dto.Notes.Trim(),
            IsCooked = false
        };

        _db.MealPlanItems.Add(item);
        await _db.SaveChangesAsync(cancellationToken);

        await UpsertCookingCalendarEventAsync(groupId, item, recipe, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        return new MealPlanItemDto(
            item.Id,
            item.MealPlanId,
            item.Date,
            item.DayOfWeek,
            item.MealType,
            item.RecipeId,
            item.Recipe?.Title,
            item.CustomTitle,
            item.Servings,
            item.Notes,
            item.IsCooked,
            item.CookedAt
        );
    }

    public async Task<MealPlanDto?> SetDayParticipationAsync(Guid mealPlanId, SetMealPlanDayParticipationDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var plan = await _db.MealPlans
            .Include(p => p.Items)
            .Include(p => p.DayAbsences)
            .FirstOrDefaultAsync(p => p.Id == mealPlanId && p.FamilyGroupId == groupId, cancellationToken);

        if (plan is null)
        {
            return null;
        }

        var existingAbsence = plan.DayAbsences
            .FirstOrDefault(a => a.DayOfWeek == dto.DayOfWeek && a.FamilyMemberId == dto.FamilyMemberId);

        if (dto.IsAttending)
        {
            if (existingAbsence is not null)
            {
                plan.DayAbsences.Remove(existingAbsence);
                _db.MealPlanDayAbsences.Remove(existingAbsence);
            }
        }
        else if (existingAbsence is null)
        {
            var absence = new MealPlanDayAbsence
            {
                MealPlanId = plan.Id,
                DayOfWeek = dto.DayOfWeek,
                FamilyMemberId = dto.FamilyMemberId
            };
            plan.DayAbsences.Add(absence);
            _db.MealPlanDayAbsences.Add(absence);
        }

        List<Guid> activeMemberIds = await _db.FamilyMembers
            .AsNoTracking()
            .Where(m => m.FamilyGroupId == groupId && m.IsActive)
            .Select(m => m.Id)
            .ToListAsync(cancellationToken);

        if (activeMemberIds.Count > 0)
        {
            HashSet<Guid> absentIds = plan.DayAbsences
                .Where(a => a.DayOfWeek == dto.DayOfWeek)
                .Select(a => a.FamilyMemberId)
                .ToHashSet();

            int attendingCount = Math.Max(1, activeMemberIds.Count(id => !absentIds.Contains(id)));
            foreach (var item in plan.Items.Where(i => i.DayOfWeek == dto.DayOfWeek && !i.IsCooked))
            {
                item.Servings = attendingCount;
                item.UpdatedAt = DateTime.UtcNow;
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetPlanForWeekAsync(plan.Year, plan.CalendarWeek, cancellationToken);
    }

    public async Task<MealPlanItemDto?> MovePlanItemAsync(Guid itemId, MoveMealPlanItemDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.MealPlanItems
            .Include(i => i.MealPlan)
                .ThenInclude(p => p!.DayAbsences)
            .Include(i => i.Recipe)
            .FirstOrDefaultAsync(i => i.Id == itemId && i.MealPlan != null && i.MealPlan.FamilyGroupId == groupId, cancellationToken);

        if (item is null)
        {
            return null;
        }

        item.Date = dto.Date.Date;
        item.DayOfWeek = dto.DayOfWeek;
        item.MealType = dto.MealType;

        if (!item.IsCooked && item.MealPlan is not null)
        {
            List<Guid> activeMemberIds = await _db.FamilyMembers
                .AsNoTracking()
                .Where(m => m.FamilyGroupId == groupId && m.IsActive)
                .Select(m => m.Id)
                .ToListAsync(cancellationToken);

            if (activeMemberIds.Count > 0)
            {
                HashSet<Guid> absentIds = item.MealPlan.DayAbsences
                    .Where(a => a.DayOfWeek == dto.DayOfWeek)
                    .Select(a => a.FamilyMemberId)
                    .ToHashSet();
                item.Servings = Math.Max(1, activeMemberIds.Count(id => !absentIds.Contains(id)));
            }
        }

        await UpsertCookingCalendarEventAsync(groupId, item, item.Recipe, cancellationToken);
        await _db.SaveChangesAsync(cancellationToken);

        List<string> warnings = await CheckExpirationWarningsAsync(groupId, item, dto.Date.Date, cancellationToken);

        return new MealPlanItemDto(
            item.Id,
            item.MealPlanId,
            item.Date,
            item.DayOfWeek,
            item.MealType,
            item.RecipeId,
            item.Recipe?.Title,
            item.CustomTitle,
            item.Servings,
            item.Notes,
            item.IsCooked,
            item.CookedAt,
            warnings.Count > 0 ? warnings : null
        );
    }

    public async Task<bool> RemovePlanItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.MealPlanItems
            .Include(i => i.MealPlan)
            .FirstOrDefaultAsync(i => i.Id == itemId && i.MealPlan != null && i.MealPlan.FamilyGroupId == groupId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        await DeleteCookingCalendarEventsAsync(groupId, [item.Id], cancellationToken);
        _db.MealPlanItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CookRecipeResultDto> CookMealPlanItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var item = await _db.MealPlanItems
            .Include(i => i.Recipe)
            .Include(i => i.MealPlan)
            .FirstOrDefaultAsync(i => i.Id == itemId && i.MealPlan != null && i.MealPlan.FamilyGroupId == groupId, cancellationToken);

        if (item is null)
        {
            throw new InvalidOperationException($"Mahlzeit mit ID {itemId} nicht gefunden.");
        }

        CookRecipeResultDto cookResult;
        if (item.RecipeId.HasValue)
        {
            cookResult = await _recipeService.CookRecipeAsync(item.RecipeId.Value, item.Servings, cancellationToken);
        }
        else
        {
            cookResult = new CookRecipeResultDto(true, item.CustomTitle, DateTime.UtcNow, []);
        }

        item.IsCooked = true;
        item.CookedAt = DateTime.UtcNow;
        item.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return cookResult;
    }

    public async Task<MealPlanShoppingPreviewDto> GetShoppingPreviewAsync(Guid mealPlanId, CancellationToken cancellationToken = default)
    {
        var (groups, _) = await BuildShoppingPreviewInternalAsync(mealPlanId, excludedKeys: null, commitReservations: false, cancellationToken);
        return new MealPlanShoppingPreviewDto(mealPlanId, groups);
    }

    public async Task<int> AddMissingToShoppingListAsync(
        Guid mealPlanId,
        AddMealPlanToShoppingListRequestDto? request = null,
        CancellationToken cancellationToken = default)
    {
        HashSet<string>? excluded = request?.ExcludedKeys is { Count: > 0 }
            ? new HashSet<string>(request.ExcludedKeys, StringComparer.OrdinalIgnoreCase)
            : null;

        var (_, addedCount) = await BuildShoppingPreviewInternalAsync(mealPlanId, excluded, commitReservations: true, cancellationToken);
        return addedCount;
    }

    private async Task<(List<MealPlanShoppingPreviewGroupDto> Groups, int AddedCount)> BuildShoppingPreviewInternalAsync(
        Guid mealPlanId,
        HashSet<string>? excludedKeys,
        bool commitReservations,
        CancellationToken cancellationToken)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var plan = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe!)
                    .ThenInclude(r => r.Ingredients.OrderBy(ing => ing.SortOrder))
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe!)
                    .ThenInclude(r => r.LinkedSubRecipes.OrderBy(rl => rl.SortOrder))
                        .ThenInclude(rl => rl.ChildRecipe)
                            .ThenInclude(c => c.Ingredients.OrderBy(ing => ing.SortOrder))
            .FirstOrDefaultAsync(p => p.Id == mealPlanId && p.FamilyGroupId == groupId, cancellationToken);

        if (plan is null)
        {
            return ([], 0);
        }

        List<PantryItem> pantryItems = await _db.PantryItems
            .Where(p => p.FamilyGroupId == groupId && !p.IsPendingPutAway)
            .OrderBy(p => p.ExpirationDate == null ? 1 : 0)
            .ThenBy(p => p.ExpirationDate)
            .ToListAsync(cancellationToken);

        // Virtueller freier Bestand je Vorratscharge, damit mehrfache Verwendung (z. B. 2x Reis) kumulativ abgezogen wird
        Dictionary<Guid, decimal> remainingFreeByPantryId = pantryItems.ToDictionary(
            p => p.Id,
            p => Math.Max(0m, p.Quantity - p.ReservedQuantity));

        List<MealPlanShoppingPreviewGroupDto> groups = [];
        int addedCount = 0;

        foreach (var item in plan.Items.Where(i => !i.IsCooked && i.Recipe is not null).OrderBy(i => i.Date).ThenBy(i => i.MealType))
        {
            Recipe recipe = item.Recipe!;
            decimal ratio = recipe.Servings > 0 ? (decimal)item.Servings / recipe.Servings : 1m;

            List<(string Name, decimal Needed, string Unit)> itemIngredients = recipe.Ingredients
                .Select(i => (i.Name, i.Quantity * ratio, i.Unit))
                .ToList();

            foreach (var link in recipe.LinkedSubRecipes)
            {
                if (link.ChildRecipe is null)
                {
                    continue;
                }

                decimal childRatio = link.ChildRecipe.Servings > 0 ? (decimal)item.Servings / link.ChildRecipe.Servings : 1m;
                foreach (var childIng in link.ChildRecipe.Ingredients)
                {
                    itemIngredients.Add((childIng.Name, childIng.Quantity * childRatio, childIng.Unit));
                }
            }

            List<MealPlanShoppingPreviewIngredientDto> previewIngredients = [];
            int index = 0;

            foreach (var ing in itemIngredients)
            {
                string key = $"{item.Id}:{index++}";
                string trimmedName = ing.Name.Trim();
                string ingUnit = string.IsNullOrWhiteSpace(ing.Unit) ? "Stk" : ing.Unit.Trim();
                decimal neededOriginal = Math.Round(ing.Needed, 2);

                if (excludedKeys is not null && excludedKeys.Contains(key))
                {
                    continue;
                }

                decimal remainingNeeded = ing.Needed;
                string compareUnit = ingUnit;
                if (UnitConverter.TryConvertToBase(ing.Needed, ingUnit, out decimal neededBase, out string neededBaseUnit))
                {
                    remainingNeeded = neededBase;
                    compareUnit = neededBaseUnit;
                }

                foreach (var p in pantryItems)
                {
                    if (remainingNeeded <= 0m)
                    {
                        break;
                    }

                    if (!string.Equals(p.Name.Trim(), trimmedName, StringComparison.OrdinalIgnoreCase) ||
                        !UnitConverter.AreCompatible(p.Unit, ingUnit))
                    {
                        continue;
                    }

                    decimal freeInPantryUnit = remainingFreeByPantryId[p.Id];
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

                    remainingFreeByPantryId[p.Id] = Math.Max(0m, freeInPantryUnit - reserveInPantryUnit);
                    remainingNeeded -= reserveInCompare;

                    if (commitReservations && reserveInPantryUnit > 0m)
                    {
                        p.ReservedQuantity += reserveInPantryUnit;
                        p.UpdatedAt = DateTime.UtcNow;
                    }
                }

                decimal missing = remainingNeeded > 0m
                    ? Math.Round(UnitConverter.ConvertUnit(remainingNeeded, compareUnit, ingUnit), 2)
                    : 0m;
                decimal covered = Math.Max(0m, Math.Round(neededOriginal - missing, 2));

                previewIngredients.Add(new MealPlanShoppingPreviewIngredientDto(
                    key,
                    trimmedName,
                    neededOriginal,
                    ingUnit,
                    covered,
                    missing));

                if (commitReservations && missing > 0m)
                {
                    _db.ShoppingListItems.Add(new ShoppingListItem
                    {
                        FamilyGroupId = groupId,
                        Name = trimmedName,
                        Quantity = missing,
                        Unit = ingUnit,
                        Category = "Rezeptzutaten",
                        Note = $"Für Rezept '{recipe.Title}' ({item.Date:dd.MM.})"
                    });
                    addedCount++;
                }
            }

            if (previewIngredients.Count > 0)
            {
                groups.Add(new MealPlanShoppingPreviewGroupDto(
                    item.Id,
                    recipe.Title,
                    item.Date,
                    item.Servings,
                    previewIngredients));
            }
        }

        if (commitReservations)
        {
            await _db.SaveChangesAsync(cancellationToken);
        }

        return (groups, addedCount);
    }

    #region Gewichteter Algorithmus
    /// <summary>
    /// Wählt Rezepte gewichtet per Zufall aus.
    /// Gerichte, die länger nicht gekocht wurden, haben ein höheres Gewicht.
    /// Noch nie gekochte Rezepte erhalten das höchste Maximalgewicht.
    /// </summary>
    public static List<Recipe> SelectRecipesWeighted(List<Recipe> pool, int count)
    {
        if (pool.Count == 0 || count <= 0)
        {
            return [];
        }

        var available = new List<Recipe>(pool);
        List<Recipe> selected = [];
        Random rnd = new();

        DateTime now = DateTime.UtcNow;

        while (selected.Count < count && pool.Count > 0)
        {
            if (available.Count == 0)
            {
                // Pool wieder auffüllen, falls mehr Mahlzeiten geplant werden als eindeutige Rezepte vorhanden sind
                available = new List<Recipe>(pool);
            }

            // Berechne Gewichte für alle aktuell verfügbaren Rezepte
            List<(Recipe recipe, double weight)> weightedCandidates = [];
            double totalWeight = 0;

            foreach (var r in available)
            {
                double weight;
                if (!r.LastCookedDate.HasValue)
                {
                    // Noch nie gekocht: Hohes Basisgewicht
                    weight = 120.0;
                }
                else
                {
                    // Je mehr Tage seit dem letzten Kochen vergangen sind, desto höher das Gewicht
                    double daysSinceCooked = (now - r.LastCookedDate.Value).TotalDays;
                    weight = Math.Max(1.0, daysSinceCooked);
                }

                weightedCandidates.Add((r, weight));
                totalWeight += weight;
            }

            // Zufallswert im Bereich [0, totalWeight) ziehen
            double randomVal = rnd.NextDouble() * totalWeight;
            double currentSum = 0;
            Recipe? picked = null;

            foreach (var (cand, weight) in weightedCandidates)
            {
                currentSum += weight;
                if (randomVal <= currentSum)
                {
                    picked = cand;
                    break;
                }
            }

            picked ??= weightedCandidates.Last().recipe;

            selected.Add(picked);
            available.Remove(picked);
        }

        return selected;
    }

    public static List<(Recipe Recipe, DayOfWeek Day)> SelectRecipesWeightedForDays(
        List<Recipe> pool,
        int count,
        List<DayOfWeek> targetDays,
        List<Guid> activeMemberIds,
        Dictionary<DayOfWeek, HashSet<Guid>> absentByDay,
        HashSet<Guid>? alreadyUsedRecipeIds = null,
        Random? random = null)
    {
        if (pool.Count == 0 || count <= 0 || targetDays.Count == 0)
        {
            return [];
        }

        List<Recipe> distinctPool = pool
            .GroupBy(r => r.Id)
            .Select(g => g.First())
            .ToList();

        List<Recipe> available = alreadyUsedRecipeIds is { Count: > 0 }
            ? distinctPool.Where(r => !alreadyUsedRecipeIds.Contains(r.Id)).ToList()
            : new List<Recipe>(distinctPool);

        if (available.Count == 0)
        {
            available = new List<Recipe>(distinctPool);
        }

        List<(Recipe Recipe, DayOfWeek Day)> selected = [];
        Random rnd = random ?? new Random();
        DateTime now = DateTime.UtcNow;

        for (int i = 0; i < count; i++)
        {
            DayOfWeek day = targetDays[i % targetDays.Count];

            if (available.Count == 0)
            {
                // Nur wieder auffüllen, wenn mehr Gerichte angefordert als unterschiedliche Rezepte vorhanden sind
                available = new List<Recipe>(distinctPool);
            }

            HashSet<Guid> absentOnDay = absentByDay.TryGetValue(day, out var set) ? set : [];
            HashSet<Guid> attendingIds = activeMemberIds
                .Where(id => !absentOnDay.Contains(id))
                .ToHashSet();

            List<(Recipe recipe, double weight)> weightedCandidates = [];
            double totalWeight = 0;

            foreach (var r in available)
            {
                double weight = ComputeRecipeDayWeight(r, attendingIds, activeMemberIds.Count > 0, now);
                weightedCandidates.Add((r, weight));
                totalWeight += weight;
            }

            double randomVal = rnd.NextDouble() * totalWeight;
            double currentSum = 0;
            Recipe? picked = null;

            foreach (var (cand, weight) in weightedCandidates)
            {
                currentSum += weight;
                if (randomVal <= currentSum)
                {
                    picked = cand;
                    break;
                }
            }

            picked ??= weightedCandidates[^1].recipe;

            selected.Add((picked, day));
            available.Remove(picked);
        }

        return selected;
    }

    public static double ComputeRecipeDayWeight(
        Recipe recipe,
        HashSet<Guid> attendingMemberIds,
        bool hasActiveFamilyMembers,
        DateTime nowUtc)
    {
        double daysScore = !recipe.LastCookedDate.HasValue
            ? 120.0
            : Math.Max(1.0, (nowUtc - recipe.LastCookedDate.Value).TotalDays);

        List<RecipeRating> relevantRatings = hasActiveFamilyMembers
            ? recipe.Ratings.Where(rt => attendingMemberIds.Contains(rt.FamilyMemberId)).ToList()
            : recipe.Ratings;

        double ratingMultiplier = relevantRatings.Count > 0
            ? 0.25 + (relevantRatings.Average(rt => rt.Stars) / 5.0) * 1.75
            : 1.0;

        return daysScore * ratingMultiplier;
    }

    private static int GetAttendingCountForDay(
        List<Guid> activeMemberIds,
        Dictionary<DayOfWeek, HashSet<Guid>> absentByDay,
        DayOfWeek day)
    {
        if (activeMemberIds.Count == 0)
        {
            return 0;
        }

        HashSet<Guid> absent = absentByDay.TryGetValue(day, out var set) ? set : [];
        return Math.Max(1, activeMemberIds.Count(id => !absent.Contains(id)));
    }

    private static DateTime GetFirstDateOfWeek(int year, int weekOfYear)
    {
        DateTime jan1 = new(year, 1, 1);
        int daysOffset = DayOfWeek.Thursday - jan1.DayOfWeek;

        DateTime firstThursday = jan1.AddDays(daysOffset);
        var cal = CultureInfo.CurrentCulture.Calendar;
        int firstWeek = cal.GetWeekOfYear(firstThursday, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);

        var weekNum = weekOfYear;
        if (firstWeek <= 1)
        {
            weekNum -= 1;
        }

        var result = firstThursday.AddDays(weekNum * 7);
        return result.AddDays(-3);
    }
    #endregion

    private static MealPlanDto MapToDto(MealPlan p)
    {
        List<MealPlanItemDto> items = [];
        foreach (var it in p.Items.OrderBy(i => i.Date).ThenBy(i => i.MealType))
        {
            items.Add(new MealPlanItemDto(
                it.Id,
                it.MealPlanId,
                it.Date,
                it.DayOfWeek,
                it.MealType,
                it.RecipeId,
                it.Recipe?.Title,
                it.CustomTitle,
                it.Servings,
                it.Notes,
                it.IsCooked,
                it.CookedAt
            ));
        }

        List<MealPlanDayAbsenceDto> absences = p.DayAbsences
            .Select(a => new MealPlanDayAbsenceDto(a.DayOfWeek, a.FamilyMemberId))
            .ToList();

        return new MealPlanDto(
            p.Id,
            p.Year,
            p.CalendarWeek,
            p.StartDate,
            p.EndDate,
            p.Notes,
            items,
            absences
        );
    }

    private async Task UpsertCookingCalendarEventAsync(
        Guid groupId,
        MealPlanItem item,
        Recipe? recipe,
        CancellationToken cancellationToken)
    {
        FamilyGroup? group = await _db.FamilyGroups
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);

        LinkedCalendar? targetCalendar = null;
        if (group?.MealPlanCalendarId is Guid calId)
        {
            targetCalendar = await _db.LinkedCalendars
                .FirstOrDefaultAsync(c => c.Id == calId && c.FamilyGroupId == groupId, cancellationToken);
        }

        (DateTime startTime, DateTime endTime) = ResolveCookingEventTimes(item, recipe, group);

        string dishTitle = !string.IsNullOrWhiteSpace(item.CustomTitle)
            ? item.CustomTitle
            : recipe?.Title ?? "Mahlzeit";
        string eventTitle = $"Essen kochen: {dishTitle}";
        string description = item.RecipeId.HasValue
            ? $"Gericht: {dishTitle}\nRezept-Link: /rezepte/{item.RecipeId.Value}"
            : $"Gericht: {dishTitle}";

        CalendarEvent? ev = await _db.CalendarEvents
            .Include(e => e.LinkedCalendar)
            .FirstOrDefaultAsync(e => e.FamilyGroupId == groupId && e.MealPlanItemId == item.Id, cancellationToken);

        if (ev is null)
        {
            ev = new CalendarEvent
            {
                FamilyGroupId = groupId,
                MealPlanItemId = item.Id,
                LinkedCalendarId = targetCalendar?.Id,
                Title = eventTitle,
                Description = description,
                StartTime = startTime,
                EndTime = endTime,
                IsAllDay = false,
                ColorHex = targetCalendar?.ColorHex ?? "#4CAF50",
                SyncStatus = GoogleSyncStatus.LocalOnly
            };
            _db.CalendarEvents.Add(ev);
        }
        else
        {
            ev.Title = eventTitle;
            ev.Description = description;
            ev.StartTime = startTime;
            ev.EndTime = endTime;
            ev.UpdatedAt = DateTime.UtcNow;

            if (ev.LinkedCalendarId != targetCalendar?.Id)
            {
                if (!string.IsNullOrWhiteSpace(ev.GoogleEventId) && ev.LinkedCalendar is not null && !ev.LinkedCalendar.IsReadOnly && _googleCalendarClient is not null)
                {
                    string? oldToken = await GetValidAccessTokenAsync(ev.LinkedCalendar.OwnerUserId, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(oldToken))
                    {
                        await _googleCalendarClient.DeleteEventAsync(ev.LinkedCalendar.GoogleCalendarId, ev.GoogleEventId, oldToken, cancellationToken);
                    }
                }

                ev.LinkedCalendarId = targetCalendar?.Id;
                ev.GoogleEventId = null;
                ev.SyncStatus = GoogleSyncStatus.LocalOnly;
            }
        }

        if (targetCalendar is not null && !targetCalendar.IsReadOnly && _googleCalendarClient is not null)
        {
            string? token = await GetValidAccessTokenAsync(targetCalendar.OwnerUserId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
            {
                string? googleEventId = await _googleCalendarClient.PushEventAsync(targetCalendar.GoogleCalendarId, ev, token, cancellationToken);
                if (!string.IsNullOrWhiteSpace(googleEventId))
                {
                    ev.GoogleEventId = googleEventId;
                    ev.SyncStatus = GoogleSyncStatus.Synced;
                    ev.LastSyncedAt = DateTime.UtcNow;
                }
                else
                {
                    ev.SyncStatus = GoogleSyncStatus.Pending;
                }
            }
        }
    }

    private async Task DeleteCookingCalendarEventsAsync(
        Guid groupId,
        IEnumerable<Guid> mealPlanItemIds,
        CancellationToken cancellationToken)
    {
        List<Guid> ids = mealPlanItemIds.ToList();
        if (ids.Count == 0)
        {
            return;
        }

        List<CalendarEvent> events = await _db.CalendarEvents
            .Include(e => e.LinkedCalendar)
            .Where(e => e.FamilyGroupId == groupId && e.MealPlanItemId.HasValue && ids.Contains(e.MealPlanItemId.Value))
            .ToListAsync(cancellationToken);

        foreach (CalendarEvent ev in events)
        {
            if (!string.IsNullOrWhiteSpace(ev.GoogleEventId) && ev.LinkedCalendar is not null && !ev.LinkedCalendar.IsReadOnly && _googleCalendarClient is not null)
            {
                string? token = await GetValidAccessTokenAsync(ev.LinkedCalendar.OwnerUserId, cancellationToken);
                if (!string.IsNullOrWhiteSpace(token))
                {
                    await _googleCalendarClient.DeleteEventAsync(ev.LinkedCalendar.GoogleCalendarId, ev.GoogleEventId, token, cancellationToken);
                }
            }
        }

        _db.CalendarEvents.RemoveRange(events);
    }

    private static (DateTime StartTime, DateTime EndTime) ResolveCookingEventTimes(
        MealPlanItem item,
        Recipe? recipe,
        FamilyGroup? group)
    {
        TimeSpan mealTime = item.MealType switch
        {
            MealType.Breakfast => group is not null && group.BreakfastTime != TimeSpan.Zero ? group.BreakfastTime : new TimeSpan(8, 0, 0),
            MealType.Lunch => group is not null && group.LunchTime != TimeSpan.Zero ? group.LunchTime : new TimeSpan(12, 0, 0),
            MealType.Dinner => group is not null && group.DinnerTime != TimeSpan.Zero ? group.DinnerTime : new TimeSpan(18, 0, 0),
            MealType.Snack => new TimeSpan(15, 0, 0),
            _ => new TimeSpan(18, 0, 0)
        };

        DateTime endTime = item.Date.Date.Add(mealTime);
        int totalMinutes = recipe is not null ? recipe.PreparationTimeMinutes + recipe.CookingTimeMinutes : 0;
        int durationMinutes = totalMinutes > 0 ? totalMinutes : 30;
        DateTime startTime = endTime.AddMinutes(-durationMinutes);

        return (startTime, endTime);
    }

    private async Task<string?> GetValidAccessTokenAsync(Guid userId, CancellationToken cancellationToken)
    {
        User? user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(user.GoogleAccessToken) &&
            user.GoogleTokenExpiresAt.HasValue &&
            user.GoogleTokenExpiresAt.Value > DateTime.UtcNow.AddMinutes(2))
        {
            return user.GoogleAccessToken;
        }

        if (string.IsNullOrWhiteSpace(user.GoogleRefreshToken) || _googleCalendarClient is null)
        {
            return user.GoogleAccessToken;
        }

        (string? newAccessToken, DateTime? newExpiresAt) = await _googleCalendarClient.RefreshAccessTokenAsync(user.GoogleRefreshToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(newAccessToken))
        {
            return null;
        }

        user.GoogleAccessToken = newAccessToken;
        user.GoogleTokenExpiresAt = newExpiresAt;
        return newAccessToken;
    }

    private async Task<List<string>> CheckExpirationWarningsAsync(
        Guid groupId,
        MealPlanItem item,
        DateTime targetDate,
        CancellationToken cancellationToken)
    {
        if (!item.RecipeId.HasValue)
        {
            return [];
        }

        Recipe? recipe = await _db.Recipes
            .Include(r => r.Ingredients)
            .Include(r => r.LinkedSubRecipes)
                .ThenInclude(l => l.ChildRecipe)
                    .ThenInclude(c => c!.Ingredients)
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == item.RecipeId.Value && r.FamilyGroupId == groupId, cancellationToken);

        if (recipe is null)
        {
            return [];
        }

        HashSet<string> ingredientNames = recipe.Ingredients
            .Select(i => i.Name.Trim())
            .Where(n => !string.IsNullOrWhiteSpace(n))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var link in recipe.LinkedSubRecipes)
        {
            if (link.ChildRecipe is null)
            {
                continue;
            }

            foreach (var childIng in link.ChildRecipe.Ingredients)
            {
                if (!string.IsNullOrWhiteSpace(childIng.Name))
                {
                    ingredientNames.Add(childIng.Name.Trim());
                }
            }
        }

        if (ingredientNames.Count == 0)
        {
            return [];
        }

        List<PantryItem> expiringItems = await _db.PantryItems
            .AsNoTracking()
            .Where(p => p.FamilyGroupId == groupId
                        && p.Quantity > 0
                        && p.Location != StorageLocation.Freezer
                        && p.ExpirationDate.HasValue
                        && p.ExpirationDate.Value.Date < targetDate.Date)
            .ToListAsync(cancellationToken);

        List<PantryItem> affected = expiringItems
            .Where(p => ingredientNames.Contains(p.Name.Trim()))
            .OrderBy(p => p.ExpirationDate)
            .ToList();

        if (affected.Count == 0)
        {
            return [];
        }

        string details = string.Join(", ", affected.Select(p => $"{p.Name} (MHD {p.ExpirationDate!.Value:dd.MM.yyyy})"));
        return [$"Nicht mehr alle Zutaten sind bis zum {targetDate:dd.MM.yyyy} haltbar ({details}) – bitte prüfen und ggf. einfrieren!"];
    }
}
