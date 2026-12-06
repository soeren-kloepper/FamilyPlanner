using System.Globalization;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class DashboardService : IDashboardService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly IShoppingListService _shoppingListService;
    private readonly ICalendarService _calendarService;
    private readonly IPantryService _pantryService;
    private readonly ILogger<DashboardService> _logger;

    public DashboardService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        IShoppingListService shoppingListService,
        ICalendarService calendarService,
        IPantryService pantryService,
        ILogger<DashboardService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _shoppingListService = shoppingListService;
        _calendarService = calendarService;
        _pantryService = pantryService;
        _logger = logger;
    }

    public async Task<DashboardSummaryDto> GetSummaryAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Dashboard-Zusammenfassung wird geladen.");

        DateTime now = DateTime.UtcNow;
        DateTime todayStart = now.Date;
        DateTime todayEnd = todayStart.AddDays(1).AddTicks(-1);
        DateTime weekEnd = todayStart.AddDays(7);

        int currentYear = now.Year;
        int currentWeek = CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(now, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);

        // Offene Einkaufsartikel
        var openShoppingItems = await _shoppingListService.GetAllAsync(purchasedFilter: false, cancellationToken);
        int openShoppingCount = openShoppingItems.Count;

        // Vorratsartikel mit niedrigem Bestand oder abgelaufen
        var lowStockPantry = await _pantryService.GetAllAsync(lowStockOnly: true, cancellationToken: cancellationToken);
        int criticalPantryCount = lowStockPantry.Count;

        // Termine heute und anstehende Termine
        var upcomingEvents = await _calendarService.GetEventsAsync(from: todayStart, to: weekEnd, cancellationToken: cancellationToken);
        int eventsTodayCount = upcomingEvents.Count(e => e.StartTime >= todayStart && e.StartTime <= todayEnd);

        // Geplante Mahlzeiten diese Woche
        var currentMealPlan = await _db.MealPlans
            .Include(p => p.Items)
                .ThenInclude(i => i.Recipe)
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.FamilyGroupId == groupId && p.Year == currentYear && p.CalendarWeek == currentWeek, cancellationToken);

        int plannedMealsCount = currentMealPlan?.Items.Count ?? 0;
        List<MealPlanItemDto> upcomingMeals = [];
        if (currentMealPlan is not null)
        {
            foreach (var item in currentMealPlan.Items.Where(i => i.Date >= todayStart).OrderBy(i => i.Date).Take(5))
            {
                upcomingMeals.Add(new MealPlanItemDto(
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
                ));
            }
        }

        int totalRecipes = await _db.Recipes.CountAsync(r => r.FamilyGroupId == groupId, cancellationToken);
        int activeMembers = await _db.FamilyMembers.CountAsync(m => m.FamilyGroupId == groupId && m.IsActive, cancellationToken);

        return new DashboardSummaryDto(
            OpenShoppingItemsCount: openShoppingCount,
            CriticalPantryItemsCount: criticalPantryCount,
            EventsTodayCount: eventsTodayCount,
            PlannedMealsThisWeekCount: plannedMealsCount,
            TotalRecipesCount: totalRecipes,
            ActiveFamilyMembersCount: activeMembers,
            RecentShoppingItems: openShoppingItems.Take(6).ToList(),
            UpcomingEvents: upcomingEvents.Take(6).ToList(),
            UpcomingMeals: upcomingMeals,
            LowStockPantryItems: lowStockPantry.Take(6).ToList()
        );
    }
}
