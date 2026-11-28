using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Application.Common.Interfaces;

/// <summary>
/// Abstraktion des Datenbankkontexts für den Application-Layer.
/// </summary>
public interface IAppDbContext
{
    DbSet<User> Users { get; }

    DbSet<FamilyMember> FamilyMembers { get; }

    DbSet<CalendarEvent> CalendarEvents { get; }

    DbSet<ShoppingListItem> ShoppingListItems { get; }

    DbSet<PantryItem> PantryItems { get; }

    DbSet<Recipe> Recipes { get; }

    DbSet<RecipeIngredient> RecipeIngredients { get; }

    DbSet<MealPlan> MealPlans { get; }

    DbSet<MealPlanItem> MealPlanItems { get; }

    DbSet<TimetableEntry> TimetableEntries { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
