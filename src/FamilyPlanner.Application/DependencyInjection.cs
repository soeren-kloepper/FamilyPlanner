using FamilyPlanner.Application.Services;
using Microsoft.Extensions.DependencyInjection;

namespace FamilyPlanner.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddHttpClient<IRecipeImportService, RecipeImportService>();
        services.AddScoped<IRecipeExtractor, JsonLdRecipeExtractor>();
        services.AddScoped<IRecipeExtractor, HeuristicMetaRecipeExtractor>();

        services.AddScoped<IFamilyGroupService, FamilyGroupService>();
        services.AddScoped<IFamilyMemberService, FamilyMemberService>();
        services.AddScoped<ICalendarService, CalendarService>();
        services.AddScoped<IShoppingListService, ShoppingListService>();
        services.AddScoped<IShoppingSettingsService, ShoppingSettingsService>();
        services.AddScoped<IPantryService, PantryService>();
        services.AddScoped<IUnitService, UnitService>();
        services.AddScoped<IRecipeService, RecipeService>();
        services.AddScoped<IRecipeListService, RecipeListService>();
        services.AddScoped<IMealPlanningService, MealPlanningService>();
        services.AddScoped<ITimetableService, TimetableService>();
        services.AddScoped<IUserService, UserService>();
        services.AddScoped<IDashboardService, DashboardService>();

        return services;
    }
}
