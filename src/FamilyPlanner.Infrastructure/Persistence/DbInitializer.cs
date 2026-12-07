using System.Globalization;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Infrastructure.Persistence;

public static class DbInitializer
{
    public static async Task InitializeAsync(AppDbContext context, ILogger logger)
    {
        // Sicherstellen, dass die Datenbank existiert
        await context.Database.EnsureCreatedAsync();

        // Bestehende SQLite-Datenbank bei Schema-Erweiterungen nachziehen
        await EnsureSchemaUpgradedAsync(context, logger);

        if (await context.Users.AnyAsync())
        {
            logger.LogInformation("Datenbank enthält bereits Daten. Initialisierung übersprungen.");
            return;
        }

        logger.LogInformation("Datenbank ist leer. Initiales Admin-Konto wird angelegt.");

        FamilyGroup defaultGroup = new()
        {
            Name = "Meine Familie"
        };
        context.FamilyGroups.Add(defaultGroup);
        await context.SaveChangesAsync();

        User adminUser = new()
        {
            Email = "admin@familyplanner.local",
            PasswordHash = UserService.HashPassword("Admin123!"),
            FirstName = "Admin",
            LastName = "FamilyPlanner",
            Role = "admin",
            IsActive = true,
            FamilyGroupId = defaultGroup.Id
        };

        defaultGroup.CreatedByUserId = adminUser.Id;
        context.Users.Add(adminUser);
        await context.SaveChangesAsync();

        logger.LogInformation("Initiales Admin-Konto (admin@familyplanner.local) erfolgreich angelegt.");
    }

    private static async Task EnsureSchemaUpgradedAsync(AppDbContext context, ILogger logger)
    {
        var connection = context.Database.GetDbConnection();
        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type='table' AND name='FamilyGroups';";
        long tableExists = Convert.ToInt64(await checkCmd.ExecuteScalarAsync());
        if (tableExists > 0)
        {
            await EnsureColumnExistsAsync(connection, "CalendarEvents", "ColorHex", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "CalendarEvents", "MealPlanItemId", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "FamilyGroups", "BreakfastTime", "TEXT NOT NULL DEFAULT '08:00:00'");
            await EnsureColumnExistsAsync(connection, "FamilyGroups", "LunchTime", "TEXT NOT NULL DEFAULT '12:00:00'");
            await EnsureColumnExistsAsync(connection, "FamilyGroups", "DinnerTime", "TEXT NOT NULL DEFAULT '18:00:00'");
            await EnsureColumnExistsAsync(connection, "FamilyGroups", "MealPlanCalendarId", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "FamilyGroups", "PostalCode", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "ShoppingListItems", "BestOfferMarket", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "ShoppingListItems", "BestOfferTitle", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "ShoppingListItems", "BestOfferPrice", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "ShoppingListItems", "BestOfferUrl", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "ShoppingListItems", "BestOfferCheckedAt", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "Users", "AppRefreshToken", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "Users", "AppRefreshTokenExpiresAt", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "Users", "LastLoginAt", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "FamilyMembers", "IsStudent", "INTEGER NOT NULL DEFAULT 0");
            await EnsureColumnExistsAsync(connection, "PantryItems", "ReservedQuantity", "TEXT NOT NULL DEFAULT '0'");
            await EnsureColumnExistsAsync(connection, "PantryItems", "IsPendingPutAway", "INTEGER NOT NULL DEFAULT 0");
            await EnsureColumnExistsAsync(connection, "PantryItems", "SourceShoppingListItemId", "TEXT NULL");
            await EnsureColumnExistsAsync(connection, "RecipeIngredients", "GroupName", "TEXT NOT NULL DEFAULT ''");
            await EnsureColumnExistsAsync(connection, "RecipeIngredients", "SortOrder", "INTEGER NOT NULL DEFAULT 0");
            await EnsureColumnExistsAsync(connection, "Recipes", "Tips", "TEXT NOT NULL DEFAULT ''");
            await EnsureColumnExistsAsync(connection, "Recipes", "PersonalNotes", "TEXT NOT NULL DEFAULT ''");
            await EnsureColumnExistsAsync(connection, "Recipes", "IsThermomix", "INTEGER NOT NULL DEFAULT 0");
            await EnsureColumnExistsAsync(connection, "RecipeLists", "ForBreakfast", "INTEGER NOT NULL DEFAULT 0");
            await EnsureColumnExistsAsync(connection, "RecipeLists", "ForLunch", "INTEGER NOT NULL DEFAULT 0");
            await EnsureColumnExistsAsync(connection, "RecipeLists", "ForDinner", "INTEGER NOT NULL DEFAULT 0");
            await EnsureShoppingSettingsTablesExistAsync(connection);
            await EnsureRecipeExtensionsTablesExistAsync(connection);
            return;
        }

        logger.LogInformation("Bestehende SQLite-Datenbank wird auf Familiengruppen- und OAuth-Schema aktualisiert.");

        string defaultGroupId = Guid.NewGuid().ToString();
        string[] statements =
        [
            """
            CREATE TABLE IF NOT EXISTS "FamilyGroups" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FamilyGroups" PRIMARY KEY,
                "Name" TEXT NOT NULL,
                "CreatedByUserId" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS "FamilyInvitations" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_FamilyInvitations" PRIMARY KEY,
                "FamilyGroupId" TEXT NOT NULL,
                "Email" TEXT NOT NULL,
                "InvitedByUserId" TEXT NOT NULL,
                "Token" TEXT NOT NULL,
                "IsAccepted" INTEGER NOT NULL,
                "AcceptedAt" TEXT NULL,
                "ExpiresAt" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_FamilyInvitations_FamilyGroups_FamilyGroupId" FOREIGN KEY ("FamilyGroupId") REFERENCES "FamilyGroups" ("Id") ON DELETE CASCADE
            );
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_FamilyInvitations_Token" ON "FamilyInvitations" ("Token");
            """,
            """
            CREATE TABLE IF NOT EXISTS "LinkedCalendars" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_LinkedCalendars" PRIMARY KEY,
                "FamilyGroupId" TEXT NOT NULL,
                "OwnerUserId" TEXT NOT NULL,
                "FamilyMemberId" TEXT NULL,
                "GoogleCalendarId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "ColorHex" TEXT NOT NULL,
                "IsShared" INTEGER NOT NULL,
                "IsReadOnly" INTEGER NOT NULL,
                "IsEnabled" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_LinkedCalendars_FamilyGroups_FamilyGroupId" FOREIGN KEY ("FamilyGroupId") REFERENCES "FamilyGroups" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_LinkedCalendars_Users_OwnerUserId" FOREIGN KEY ("OwnerUserId") REFERENCES "Users" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_LinkedCalendars_FamilyMembers_FamilyMemberId" FOREIGN KEY ("FamilyMemberId") REFERENCES "FamilyMembers" ("Id") ON DELETE SET NULL
            );
            """,
            $"INSERT INTO \"FamilyGroups\" (\"Id\", \"Name\", \"CreatedByUserId\", \"CreatedAt\") VALUES ('{defaultGroupId}', 'Meine Familie', '00000000-0000-0000-0000-000000000000', '{DateTime.UtcNow:O}');",
            $"ALTER TABLE \"Users\" ADD COLUMN \"FamilyGroupId\" TEXT NULL;",
            $"ALTER TABLE \"Users\" ADD COLUMN \"GoogleSubjectId\" TEXT NULL;",
            $"ALTER TABLE \"Users\" ADD COLUMN \"GoogleAccessToken\" TEXT NULL;",
            $"ALTER TABLE \"Users\" ADD COLUMN \"GoogleRefreshToken\" TEXT NULL;",
            $"ALTER TABLE \"Users\" ADD COLUMN \"GoogleTokenExpiresAt\" TEXT NULL;",
            $"UPDATE \"Users\" SET \"FamilyGroupId\" = '{defaultGroupId}' WHERE \"FamilyGroupId\" IS NULL;",
            $"ALTER TABLE \"FamilyMembers\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';",
            $"ALTER TABLE \"CalendarEvents\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';",
            $"ALTER TABLE \"CalendarEvents\" ADD COLUMN \"LinkedCalendarId\" TEXT NULL;",
            $"ALTER TABLE \"CalendarEvents\" ADD COLUMN \"ColorHex\" TEXT NULL;",
            $"ALTER TABLE \"ShoppingListItems\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';",
            $"ALTER TABLE \"PantryItems\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';",
            $"ALTER TABLE \"Recipes\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';",
            $"ALTER TABLE \"MealPlans\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';",
            $"ALTER TABLE \"TimetableEntries\" ADD COLUMN \"FamilyGroupId\" TEXT NOT NULL DEFAULT '{defaultGroupId}';"
        ];

        foreach (string sql in statements)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static async Task EnsureColumnExistsAsync(
        System.Data.Common.DbConnection connection,
        string tableName,
        string columnName,
        string columnDefinition)
    {
        using var checkCmd = connection.CreateCommand();
        checkCmd.CommandText = $"SELECT COUNT(*) FROM pragma_table_info('{tableName}') WHERE name='{columnName}';";
        long exists = Convert.ToInt64(await checkCmd.ExecuteScalarAsync());
        if (exists > 0)
        {
            return;
        }

        using var alterCmd = connection.CreateCommand();
        alterCmd.CommandText = $"ALTER TABLE \"{tableName}\" ADD COLUMN \"{columnName}\" {columnDefinition};";
        await alterCmd.ExecuteNonQueryAsync();
    }

    private static async Task EnsureShoppingSettingsTablesExistAsync(System.Data.Common.DbConnection connection)
    {
        string[] statements =
        [
            """
            CREATE TABLE IF NOT EXISTS "ShoppingCategories" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_ShoppingCategories" PRIMARY KEY,
                "FamilyGroupId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "DefaultSortOrder" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS "Supermarkets" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_Supermarkets" PRIMARY KEY,
                "FamilyGroupId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS "SupermarketCategoryOrders" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_SupermarketCategoryOrders" PRIMARY KEY,
                "SupermarketId" TEXT NOT NULL,
                "CategoryId" TEXT NOT NULL,
                "SortOrder" INTEGER NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_SupermarketCategoryOrders_Supermarkets_SupermarketId" FOREIGN KEY ("SupermarketId") REFERENCES "Supermarkets" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_SupermarketCategoryOrders_ShoppingCategories_CategoryId" FOREIGN KEY ("CategoryId") REFERENCES "ShoppingCategories" ("Id") ON DELETE CASCADE
            );
            """
        ];

        foreach (string sql in statements)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }
    }

    private static async Task EnsureRecipeExtensionsTablesExistAsync(System.Data.Common.DbConnection connection)
    {
        string[] statements =
        [
            """
            CREATE TABLE IF NOT EXISTS "RecipeSteps" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_RecipeSteps" PRIMARY KEY,
                "RecipeId" TEXT NOT NULL,
                "StepNumber" INTEGER NOT NULL,
                "GroupName" TEXT NOT NULL DEFAULT '',
                "Instruction" TEXT NOT NULL,
                "ThermomixSettings" TEXT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_RecipeSteps_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES "Recipes" ("Id") ON DELETE CASCADE
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS "RecipeLists" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_RecipeLists" PRIMARY KEY,
                "FamilyGroupId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "ColorHex" TEXT NOT NULL DEFAULT '#4CAF50',
                "Description" TEXT NOT NULL DEFAULT '',
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL
            );
            """,
            """
            CREATE TABLE IF NOT EXISTS "RecipeListEntries" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_RecipeListEntries" PRIMARY KEY,
                "RecipeListId" TEXT NOT NULL,
                "RecipeId" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_RecipeListEntries_RecipeLists_RecipeListId" FOREIGN KEY ("RecipeListId") REFERENCES "RecipeLists" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_RecipeListEntries_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES "Recipes" ("Id") ON DELETE CASCADE
            );
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_RecipeListEntries_RecipeListId_RecipeId"
                ON "RecipeListEntries" ("RecipeListId", "RecipeId");
            """,
            """
            CREATE TABLE IF NOT EXISTS "RecipeLinks" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_RecipeLinks" PRIMARY KEY,
                "ParentRecipeId" TEXT NOT NULL,
                "ChildRecipeId" TEXT NOT NULL,
                "SortOrder" INTEGER NOT NULL DEFAULT 0,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_RecipeLinks_Recipes_ParentRecipeId" FOREIGN KEY ("ParentRecipeId") REFERENCES "Recipes" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_RecipeLinks_Recipes_ChildRecipeId" FOREIGN KEY ("ChildRecipeId") REFERENCES "Recipes" ("Id") ON DELETE CASCADE
            );
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_RecipeLinks_ParentRecipeId_ChildRecipeId"
                ON "RecipeLinks" ("ParentRecipeId", "ChildRecipeId");
            """,
            """
            CREATE TABLE IF NOT EXISTS "MeasurementUnits" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_MeasurementUnits" PRIMARY KEY,
                "FamilyGroupId" TEXT NOT NULL,
                "Name" TEXT NOT NULL,
                "SortOrder" INTEGER NOT NULL DEFAULT 0,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL
            );
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MeasurementUnits_FamilyGroupId_Name"
                ON "MeasurementUnits" ("FamilyGroupId", "Name");
            """,
            """
            CREATE TABLE IF NOT EXISTS "RecipeRatings" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_RecipeRatings" PRIMARY KEY,
                "RecipeId" TEXT NOT NULL,
                "FamilyMemberId" TEXT NOT NULL,
                "Stars" INTEGER NOT NULL DEFAULT 0,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_RecipeRatings_Recipes_RecipeId" FOREIGN KEY ("RecipeId") REFERENCES "Recipes" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_RecipeRatings_FamilyMembers_FamilyMemberId" FOREIGN KEY ("FamilyMemberId") REFERENCES "FamilyMembers" ("Id") ON DELETE CASCADE
            );
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_RecipeRatings_RecipeId_FamilyMemberId"
                ON "RecipeRatings" ("RecipeId", "FamilyMemberId");
            """,
            """
            CREATE TABLE IF NOT EXISTS "MealPlanDayAbsences" (
                "Id" TEXT NOT NULL CONSTRAINT "PK_MealPlanDayAbsences" PRIMARY KEY,
                "MealPlanId" TEXT NOT NULL,
                "DayOfWeek" INTEGER NOT NULL,
                "FamilyMemberId" TEXT NOT NULL,
                "CreatedAt" TEXT NOT NULL,
                "UpdatedAt" TEXT NULL,
                CONSTRAINT "FK_MealPlanDayAbsences_MealPlans_MealPlanId" FOREIGN KEY ("MealPlanId") REFERENCES "MealPlans" ("Id") ON DELETE CASCADE,
                CONSTRAINT "FK_MealPlanDayAbsences_FamilyMembers_FamilyMemberId" FOREIGN KEY ("FamilyMemberId") REFERENCES "FamilyMembers" ("Id") ON DELETE CASCADE
            );
            """,
            """
            CREATE UNIQUE INDEX IF NOT EXISTS "IX_MealPlanDayAbsences_MealPlanId_DayOfWeek_FamilyMemberId"
                ON "MealPlanDayAbsences" ("MealPlanId", "DayOfWeek", "FamilyMemberId");
            """
        ];

        foreach (string sql in statements)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = sql;
            await cmd.ExecuteNonQueryAsync();
        }
    }
}
