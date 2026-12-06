namespace FamilyPlanner.Application.DTOs;

/// <summary>
/// Aggregierte Kennzahlen für die Dashboard-Startseite entsprechend des Screenshots.
/// </summary>
public sealed record DashboardSummaryDto(
    int OpenShoppingItemsCount,
    int CriticalPantryItemsCount,
    int EventsTodayCount,
    int PlannedMealsThisWeekCount,
    int TotalRecipesCount,
    int ActiveFamilyMembersCount,
    List<ShoppingListItemDto> RecentShoppingItems,
    List<CalendarEventDto> UpcomingEvents,
    List<MealPlanItemDto> UpcomingMeals,
    List<PantryItemDto> LowStockPantryItems
);
