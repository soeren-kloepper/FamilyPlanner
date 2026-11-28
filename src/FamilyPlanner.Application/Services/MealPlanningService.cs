using System.Globalization;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class MealPlanningService : IMealPlanningService
{
    private readonly IAppDbContext _db;
    private readonly IRecipeService _recipeService;
    private readonly ILogger<MealPlanningService> _logger;

    public MealPlanningService(
        IAppDbContext db,
        IRecipeService recipeService,
        ILogger<MealPlanningService> logger)
    {
        _db = db;
        _recipeService = recipeService;
        _logger = logger;
    }

    public async Task<MealPlanDto?> GetPlanForWeekAsync(int year, int calendarWeek, CancellationToken cancellationToken = default)
    {
        var plan = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.Year == year && p.CalendarWeek == calendarWeek, cancellationToken);

        if (plan is null)
        {
            return null;
        }

        return MapToDto(plan);
    }

    public async Task<List<MealPlanDto>> GetRecentPlansAsync(int count = 4, CancellationToken cancellationToken = default)
    {
        var plans = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe)
            .AsNoTracking()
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
            .FirstOrDefaultAsync(p => p.Year == request.Year && p.CalendarWeek == request.CalendarWeek, cancellationToken);

        MealPlan plan;
        if (existingPlan is not null)
        {
            plan = existingPlan;
            // Vorhandene automatisch generierte Einträge löschen, die noch nicht gekocht wurden
            var unmadeItems = plan.Items.Where(i => !i.IsCooked).ToList();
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
                Year = request.Year,
                CalendarWeek = request.CalendarWeek,
                StartDate = monday,
                EndDate = sunday,
                Notes = $"Automatisch generierter Essensplan für KW {request.CalendarWeek}/{request.Year}"
            };
            _db.MealPlans.Add(plan);
        }

        #region Gewichtete Zufallsauswahl der Rezepte
        // Alle Rezepte laden
        var allRecipes = await _db.Recipes
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        if (allRecipes.Count == 0)
        {
            throw new InvalidOperationException("Es sind noch keine Rezepte hinterlegt. Bitte legen Sie zuerst Rezepte an.");
        }

        // Hauptgerichte bevorzugen, falls weniger Hauptgerichte als gewünscht da sind, alle Rezepte verwenden
        var candidatePool = allRecipes.Where(r => r.Category == RecipeCategory.MainDish).ToList();
        if (candidatePool.Count < request.MainDishCount)
        {
            candidatePool = allRecipes;
        }

        // Wähle n Rezepte gewichtet nach "am längsten nicht gekocht"
        var selectedRecipes = SelectRecipesWeighted(candidatePool, request.MainDishCount);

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

        for (int i = 0; i < selectedRecipes.Count; i++)
        {
            var recipe = selectedRecipes[i];
            DayOfWeek day = targetDays[i % targetDays.Count];
            int dayOffset = ((int)day - (int)DayOfWeek.Monday + 7) % 7;
            DateTime targetDate = monday.AddDays(dayOffset);

            MealPlanItem planItem = new()
            {
                MealPlanId = plan.Id,
                Date = targetDate,
                DayOfWeek = day,
                MealType = MealType.Dinner,
                RecipeId = recipe.Id,
                CustomTitle = recipe.Title,
                Servings = recipe.Servings,
                Notes = $"Vorschlag aus Rezeptpool ({recipe.Category})",
                IsCooked = false
            };

            plan.Items.Add(planItem);
        }
        #endregion

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Essensplan für KW {Week}/{Year} erfolgreich generiert mit {Count} Mahlzeiten.",
            plan.CalendarWeek, plan.Year, plan.Items.Count);

        return await GetPlanForWeekAsync(plan.Year, plan.CalendarWeek, cancellationToken) ?? MapToDto(plan);
    }

    public async Task<MealPlanItemDto> AddPlanItemAsync(Guid mealPlanId, AddMealPlanItemDto dto, CancellationToken cancellationToken = default)
    {
        var plan = await _db.MealPlans.FirstOrDefaultAsync(p => p.Id == mealPlanId, cancellationToken);
        if (plan is null)
        {
            throw new InvalidOperationException($"Der Essensplan mit ID {mealPlanId} wurde nicht gefunden.");
        }

        string title = dto.CustomTitle;
        if (string.IsNullOrWhiteSpace(title) && dto.RecipeId.HasValue)
        {
            var recipe = await _db.Recipes.AsNoTracking().FirstOrDefaultAsync(r => r.Id == dto.RecipeId.Value, cancellationToken);
            title = recipe?.Title ?? "Mahlzeit";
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

    public async Task<bool> RemovePlanItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var item = await _db.MealPlanItems.FirstOrDefaultAsync(i => i.Id == itemId, cancellationToken);
        if (item is null)
        {
            return false;
        }

        _db.MealPlanItems.Remove(item);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<CookRecipeResultDto> CookMealPlanItemAsync(Guid itemId, CancellationToken cancellationToken = default)
    {
        var item = await _db.MealPlanItems
            .Include(i => i.Recipe)
            .FirstOrDefaultAsync(i => i.Id == itemId, cancellationToken);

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

        return new MealPlanDto(
            p.Id,
            p.Year,
            p.CalendarWeek,
            p.StartDate,
            p.EndDate,
            p.Notes,
            items
        );
    }
}
