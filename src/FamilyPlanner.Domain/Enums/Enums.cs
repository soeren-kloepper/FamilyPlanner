namespace FamilyPlanner.Domain.Enums;

/// <summary>
/// Status der Google Kalender Synchronisation.
/// </summary>
public enum GoogleSyncStatus
{
    LocalOnly = 0,
    Pending = 1,
    Synced = 2,
    Failed = 3
}

/// <summary>
/// Art des Rezepts / Mahlzeitenkategorie.
/// </summary>
public enum RecipeCategory
{
    MainDish = 0,
    Soup = 1,
    Salad = 2,
    Breakfast = 3,
    Dessert = 4,
    Snack = 5
}

/// <summary>
/// Herkunftsquelle des Rezepts.
/// </summary>
public enum RecipeSourceType
{
    Manual = 0,
    UrlImport = 1,
    HtmlImport = 2
}

/// <summary>
/// Art der Mahlzeit bei der Tagesplanung.
/// </summary>
public enum MealType
{
    Breakfast = 0,
    Lunch = 1,
    Dinner = 2,
    Snack = 3
}

/// <summary>
/// Lagerort in der Vorratskammer.
/// </summary>
public enum StorageLocation
{
    Pantry = 0,
    Fridge = 1,
    Freezer = 2,
    SpiceRack = 3,
    Cellar = 4
}
