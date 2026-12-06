using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Application.Common.Interfaces;

/// <summary>
/// Abstraktion des Datenbankkontexts für den Application-Layer.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<FamilyGroup> FamilyGroups { get; }

    DbSet<FamilyInvitation> FamilyInvitations { get; }

    DbSet<LinkedCalendar> LinkedCalendars { get; }

    DbSet<FamilyMember> FamilyMembers { get; }

    DbSet<CalendarEvent> CalendarEvents { get; }

    DbSet<ShoppingListItem> ShoppingListItems { get; }

    DbSet<ShoppingCategory> ShoppingCategories { get; }

    DbSet<Supermarket> Supermarkets { get; }

    DbSet<SupermarketCategoryOrder> SupermarketCategoryOrders { get; }

    DbSet<PantryItem> PantryItems { get; }

    DbSet<Recipe> Recipes { get; }

    DbSet<RecipeIngredient> RecipeIngredients { get; }

    DbSet<RecipeStep> RecipeSteps { get; }

    DbSet<RecipeList> RecipeLists { get; }

    DbSet<RecipeListEntry> RecipeListEntries { get; }

    DbSet<RecipeLink> RecipeLinks { get; }

    DbSet<RecipeRating> RecipeRatings { get; }

    DbSet<MeasurementUnit> MeasurementUnits { get; }

    DbSet<MealPlan> MealPlans { get; }

    DbSet<MealPlanItem> MealPlanItems { get; }

    DbSet<MealPlanDayAbsence> MealPlanDayAbsences { get; }

    DbSet<TimetableEntry> TimetableEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
