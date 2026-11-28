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

        if (await context.Users.AnyAsync())
        {
            logger.LogInformation("Datenbank enthält bereits Daten. Initialisierung übersprungen.");
            return;
        }

        logger.LogInformation("Datenbank ist leer. Beispieldaten für FamilyPlanner werden initialisiert.");

        #region 1. Familienmitglieder
        FamilyMember soeren = new()
        {
            Name = "Sören",
            Role = "Vater",
            ColorHex = "#4CAF50",
            Icon = "Face",
            Email = "soeren@familyplanner.local",
            GoogleCalendarId = "soeren.kloepper@gmail.com",
            BirthDate = new DateTime(1988, 5, 12),
            IsActive = true
        };

        FamilyMember janina = new()
        {
            Name = "Janina",
            Role = "Mutter",
            ColorHex = "#E91E63",
            Icon = "Face",
            Email = "janina@familyplanner.local",
            GoogleCalendarId = "janina.kloepper@gmail.com",
            BirthDate = new DateTime(1990, 8, 24),
            IsActive = true
        };

        FamilyMember leon = new()
        {
            Name = "Leon",
            Role = "Sohn (Schüler)",
            ColorHex = "#2196F3",
            Icon = "Face",
            Email = "leon@familyplanner.local",
            GoogleCalendarId = null,
            BirthDate = new DateTime(2015, 3, 10),
            IsActive = true
        };

        FamilyMember mia = new()
        {
            Name = "Mia",
            Role = "Tochter (Schülerin)",
            ColorHex = "#FF9800",
            Icon = "Face",
            Email = "mia@familyplanner.local",
            GoogleCalendarId = null,
            BirthDate = new DateTime(2018, 11, 4),
            IsActive = true
        };

        context.FamilyMembers.AddRange(soeren, janina, leon, mia);
        await context.SaveChangesAsync();
        #endregion

        #region 2. Benutzer
        User adminUser = new()
        {
            Email = "admin@familyplanner.local",
            PasswordHash = UserService.HashPassword("Admin123!"),
            FirstName = "Sören",
            LastName = "Klöpper",
            Role = "admin",
            IsActive = true,
            FamilyMemberId = soeren.Id
        };

        context.Users.Add(adminUser);
        await context.SaveChangesAsync();
        #endregion

        #region 3. Rezepte
        Recipe recipeSpaghetti = new()
        {
            Title = "Klassische Spaghetti Bolognese",
            Description = "Herzhafte italienische Hackfleischsauce mit frischen Kräutern und Pasta.",
            Category = RecipeCategory.MainDish,
            Servings = 4,
            PreparationTimeMinutes = 20,
            CookingTimeMinutes = 45,
            Instructions = "1. Zwiebeln und Knoblauch fein hacken.\n2. In Olivenöl anbraten, dann Hackfleisch hinzugeben und krümelig braten.\n3. Tomatenmark und passierte Tomaten unterrühren.\n4. Mit Salz, Pfeffer und Oregano abschmecken und 30 Minuten köcheln lassen.\n5. Spaghetti al dente kochen und mit Sauce servieren.",
            SourceUrl = "https://www.chefkoch.de/rezepte/spaghetti-bolognese",
            SourceType = RecipeSourceType.Manual,
            TimesCooked = 5,
            LastCookedDate = DateTime.UtcNow.AddDays(-14)
        };
        recipeSpaghetti.Ingredients.AddRange([
            new RecipeIngredient { Name = "Spaghetti", Quantity = 500, Unit = "g" },
            new RecipeIngredient { Name = "Hackfleisch", Quantity = 500, Unit = "g" },
            new RecipeIngredient { Name = "Passierte Tomaten", Quantity = 800, Unit = "g" },
            new RecipeIngredient { Name = "Zwiebeln", Quantity = 2, Unit = "Stk" },
            new RecipeIngredient { Name = "Olivenöl", Quantity = 30, Unit = "ml" }
        ]);

        Recipe recipeCurry = new()
        {
            Title = "Cremiges Hähnchen-Curry",
            Description = "Mildes und aromatisches Hühnercurry mit Kokosmilch, Gemüse und Duftreis.",
            Category = RecipeCategory.MainDish,
            Servings = 4,
            PreparationTimeMinutes = 15,
            CookingTimeMinutes = 25,
            Instructions = "1. Hähnchenbrust in mundgerechte Stücke schneiden.\n2. In Öl anbraten und mit Currypulver bestäuben.\n3. Gemüse hinzufügen und kurz mitbraten.\n4. Mit Kokosmilch ablöschen und 15 Minuten köcheln lassen.\n5. Mit Reis servieren.",
            SourceUrl = "https://www.essen-und-trinken.de/rezepte/haehnchen-curry",
            SourceType = RecipeSourceType.Manual,
            TimesCooked = 2,
            LastCookedDate = DateTime.UtcNow.AddDays(-28)
        };
        recipeCurry.Ingredients.AddRange([
            new RecipeIngredient { Name = "Hähnchenbrust", Quantity = 500, Unit = "g" },
            new RecipeIngredient { Name = "Kokosmilch", Quantity = 400, Unit = "ml" },
            new RecipeIngredient { Name = "Basmatireis", Quantity = 300, Unit = "g" },
            new RecipeIngredient { Name = "Currypulver", Quantity = 2, Unit = "EL" }
        ]);

        Recipe recipePancakes = new()
        {
            Title = "Fluffige Pfannkuchen",
            Description = "Goldgelbe Pfannkuchen nach Omas Rezept – perfekt für das Familien-Wochenende.",
            Category = RecipeCategory.MainDish,
            Servings = 4,
            PreparationTimeMinutes = 10,
            CookingTimeMinutes = 20,
            Instructions = "1. Mehl, Milch, Eier und eine Prise Salz zu einem glatten Teig verrühren.\n2. Den Teig 10 Minuten ruhen lassen.\n3. In einer Pfanne mit etwas Butter portionsweise goldbraun backen.",
            SourceUrl = "https://www.lecker.de/pfannkuchen-grundrezept",
            SourceType = RecipeSourceType.Manual,
            TimesCooked = 8,
            LastCookedDate = DateTime.UtcNow.AddDays(-7)
        };
        recipePancakes.Ingredients.AddRange([
            new RecipeIngredient { Name = "Mehl", Quantity = 400, Unit = "g" },
            new RecipeIngredient { Name = "Milch", Quantity = 500, Unit = "ml" },
            new RecipeIngredient { Name = "Eier", Quantity = 4, Unit = "Stk" }
        ]);

        Recipe recipeLasagne = new()
        {
            Title = "Gemüse-Lasagne",
            Description = "Überbackener Auflauf mit Zucchini, Möhren, Tomaten und Béchamelsauce.",
            Category = RecipeCategory.MainDish,
            Servings = 6,
            PreparationTimeMinutes = 30,
            CookingTimeMinutes = 40,
            Instructions = "1. Gemüse in dünne Scheiben schneiden und anbraten.\n2. Béchamelsauce zubereiten.\n3. Abwechselnd Lasagneplatten, Gemüse, Tomatensauce und Béchamel schichten.\n4. Mit Käse bestreuen und bei 180°C 35-40 Minuten backen.",
            SourceUrl = "https://www.chefkoch.de/rezepte/gemuese-lasagne",
            SourceType = RecipeSourceType.Manual,
            TimesCooked = 1,
            LastCookedDate = DateTime.UtcNow.AddDays(-45)
        };
        recipeLasagne.Ingredients.AddRange([
            new RecipeIngredient { Name = "Lasagneplatten", Quantity = 250, Unit = "g" },
            new RecipeIngredient { Name = "Passierte Tomaten", Quantity = 500, Unit = "g" },
            new RecipeIngredient { Name = "Zucchini", Quantity = 2, Unit = "Stk" },
            new RecipeIngredient { Name = "Käse gerieben", Quantity = 200, Unit = "g" }
        ]);

        Recipe recipeSalmon = new()
        {
            Title = "Lachsfilet mit Ofengemüse",
            Description = "Saftiger Lachs auf mediterranem Blechgemüse mit Kräutern und Zitrone.",
            Category = RecipeCategory.MainDish,
            Servings = 4,
            PreparationTimeMinutes = 15,
            CookingTimeMinutes = 25,
            Instructions = "1. Paprika, Zucchini und Kartoffeln würfeln und auf dem Blech verteilen.\n2. Mit Olivenöl und Meersalz marinieren und 15 Minuten vorbacken.\n3. Lachsfilets auf das Gemüse legen und weitere 12 Minuten garen.",
            SourceUrl = "https://www.chefkoch.de/rezepte/lachs-ofengemuese",
            SourceType = RecipeSourceType.Manual,
            TimesCooked = 0,
            LastCookedDate = null // Nie gekocht -> Höchste Priorität in Essensplanung!
        };
        recipeSalmon.Ingredients.AddRange([
            new RecipeIngredient { Name = "Lachsfilet", Quantity = 600, Unit = "g" },
            new RecipeIngredient { Name = "Kartoffeln", Quantity = 600, Unit = "g" },
            new RecipeIngredient { Name = "Olivenöl", Quantity = 40, Unit = "ml" }
        ]);

        context.Recipes.AddRange(recipeSpaghetti, recipeCurry, recipePancakes, recipeLasagne, recipeSalmon);
        await context.SaveChangesAsync();
        #endregion

        #region 4. Vorratskammer
        context.PantryItems.AddRange([
            new PantryItem { Name = "Spaghetti", Quantity = 1000, Unit = "g", Category = "Nudeln & Getreide", Location = StorageLocation.Pantry, MinimumQuantity = 500 },
            new PantryItem { Name = "Hackfleisch", Quantity = 0, Unit = "g", Category = "Fleisch", Location = StorageLocation.Fridge, MinimumQuantity = 500 },
            new PantryItem { Name = "Passierte Tomaten", Quantity = 1200, Unit = "g", Category = "Konserven", Location = StorageLocation.Pantry, MinimumQuantity = 400 },
            new PantryItem { Name = "Olivenöl", Quantity = 750, Unit = "ml", Category = "Öle & Essig", Location = StorageLocation.Pantry, MinimumQuantity = 200 },
            new PantryItem { Name = "Zwiebeln", Quantity = 5, Unit = "Stk", Category = "Gemüse", Location = StorageLocation.Pantry, MinimumQuantity = 2 },
            new PantryItem { Name = "Mehl", Quantity = 1500, Unit = "g", Category = "Backzutaten", Location = StorageLocation.Pantry, MinimumQuantity = 500 },
            new PantryItem { Name = "Milch", Quantity = 2000, Unit = "ml", Category = "Milchprodukte", Location = StorageLocation.Fridge, MinimumQuantity = 1000 },
            new PantryItem { Name = "Eier", Quantity = 8, Unit = "Stk", Category = "Milchprodukte", Location = StorageLocation.Fridge, MinimumQuantity = 4 },
            new PantryItem { Name = "Basmatireis", Quantity = 150, Unit = "g", Category = "Nudeln & Getreide", Location = StorageLocation.Pantry, MinimumQuantity = 500 }, // Low stock!
            new PantryItem { Name = "Kokosmilch", Quantity = 800, Unit = "ml", Category = "Konserven", Location = StorageLocation.Pantry, MinimumQuantity = 400 }
        ]);
        await context.SaveChangesAsync();
        #endregion

        #region 5. Einkaufsliste
        context.ShoppingListItems.AddRange([
            new ShoppingListItem { Name = "Frische Petersilie", Quantity = 1, Unit = "Bund", Category = "Kräuter", IsPurchased = false, AssignedFamilyMemberId = soeren.Id },
            new ShoppingListItem { Name = "Parmesan", Quantity = 200, Unit = "g", Category = "Milchprodukte", IsPurchased = false, AssignedFamilyMemberId = janina.Id },
            new ShoppingListItem { Name = "Hähnchenbrust", Quantity = 500, Unit = "g", Category = "Fleisch", IsPurchased = false, AssignedFamilyMemberId = soeren.Id },
            new ShoppingListItem { Name = "Äpfel", Quantity = 1.5m, Unit = "kg", Category = "Obst", IsPurchased = false, AssignedFamilyMemberId = janina.Id },
            new ShoppingListItem { Name = "Butter", Quantity = 250, Unit = "g", Category = "Milchprodukte", IsPurchased = true, PurchasedAt = DateTime.UtcNow.AddHours(-2) }
        ]);
        await context.SaveChangesAsync();
        #endregion

        #region 6. Terminkalender
        DateTime today = DateTime.UtcNow.Date;

        context.CalendarEvents.AddRange([
            new CalendarEvent
            {
                Title = "Elternabend Grundschule",
                Description = "Klassenpflegschaftssitzung 3b",
                Location = "Grundschule Sonnenschein, Raum 12",
                StartTime = today.AddHours(19),
                EndTime = today.AddHours(21),
                IsAllDay = false,
                FamilyMemberId = janina.Id,
                SyncStatus = GoogleSyncStatus.Synced
            },
            new CalendarEvent
            {
                Title = "Fußballtraining Leon",
                Description = "D-Jugend Training Kunstrasen",
                Location = "Sportplatz Waldstraße",
                StartTime = today.AddDays(1).AddHours(16).AddMinutes(30),
                EndTime = today.AddDays(1).AddHours(18),
                IsAllDay = false,
                FamilyMemberId = leon.Id,
                SyncStatus = GoogleSyncStatus.Synced
            },
            new CalendarEvent
            {
                Title = "Klavierunterricht Mia",
                Description = "Wöchentliche Unterrichtsstunde",
                Location = "Musikschule Klangart",
                StartTime = today.AddDays(2).AddHours(15),
                EndTime = today.AddDays(2).AddHours(16),
                IsAllDay = false,
                FamilyMemberId = mia.Id,
                SyncStatus = GoogleSyncStatus.Synced
            },
            new CalendarEvent
            {
                Title = "Wocheneinkauf & Vorräte auffüllen",
                Description = "Großeinkauf für die Woche",
                Location = "Supermarkt",
                StartTime = today.AddDays(3).AddHours(9),
                EndTime = today.AddDays(3).AddHours(11),
                IsAllDay = false,
                FamilyMemberId = soeren.Id,
                SyncStatus = GoogleSyncStatus.Synced
            }
        ]);
        await context.SaveChangesAsync();
        #endregion

        #region 7. Stundenplan
        context.TimetableEntries.AddRange([
            // Leon (Montag)
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Monday, PeriodNumber = 1, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(8, 45, 0), Subject = "Mathematik", Room = "R102", Teacher = "Fr. Schmidt", ColorHex = "#2196F3" },
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Monday, PeriodNumber = 2, StartTime = new TimeSpan(8, 50, 0), EndTime = new TimeSpan(9, 35, 0), Subject = "Deutsch", Room = "R102", Teacher = "Hr. Weber", ColorHex = "#4CAF50" },
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Monday, PeriodNumber = 3, StartTime = new TimeSpan(9, 55, 0), EndTime = new TimeSpan(10, 40, 0), Subject = "Sachunterricht", Room = "R102", Teacher = "Fr. Schmidt", ColorHex = "#FF9800" },
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Monday, PeriodNumber = 4, StartTime = new TimeSpan(10, 45, 0), EndTime = new TimeSpan(11, 30, 0), Subject = "Sport", Room = "Turnhalle", Teacher = "Hr. Fischer", ColorHex = "#E91E63" },
            // Leon (Dienstag)
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Tuesday, PeriodNumber = 1, StartTime = new TimeSpan(8, 0, 0), EndTime = new TimeSpan(8, 45, 0), Subject = "Englisch", Room = "R102", Teacher = "Fr. Miller", ColorHex = "#9C27B0" },
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Tuesday, PeriodNumber = 2, StartTime = new TimeSpan(8, 50, 0), EndTime = new TimeSpan(9, 35, 0), Subject = "Mathematik", Room = "R102", Teacher = "Fr. Schmidt", ColorHex = "#2196F3" },
            new TimetableEntry { FamilyMemberId = leon.Id, DayOfWeek = DayOfWeek.Tuesday, PeriodNumber = 3, StartTime = new TimeSpan(9, 55, 0), EndTime = new TimeSpan(10, 40, 0), Subject = "Kunst", Room = "Kunstraum", Teacher = "Fr. Braun", ColorHex = "#00BCD4" },
            // Mia (Montag)
            new TimetableEntry { FamilyMemberId = mia.Id, DayOfWeek = DayOfWeek.Monday, PeriodNumber = 1, StartTime = new TimeSpan(8, 15, 0), EndTime = new TimeSpan(9, 0, 0), Subject = "Deutsch", Room = "R005", Teacher = "Fr. Sommer", ColorHex = "#4CAF50" },
            new TimetableEntry { FamilyMemberId = mia.Id, DayOfWeek = DayOfWeek.Monday, PeriodNumber = 2, StartTime = new TimeSpan(9, 5, 0), EndTime = new TimeSpan(9, 50, 0), Subject = "Musik", Room = "Musikraum", Teacher = "Hr. Ton", ColorHex = "#E91E63" }
        ]);
        await context.SaveChangesAsync();
        #endregion

        #region 8. Essensplan der aktuellen Woche
        int currentYear = today.Year;
        int currentWeek = CultureInfo.CurrentCulture.Calendar.GetWeekOfYear(today, CalendarWeekRule.FirstFourDayWeek, DayOfWeek.Monday);

        MealPlan currentPlan = new()
        {
            Year = currentYear,
            CalendarWeek = currentWeek,
            StartDate = today.AddDays(-((int)today.DayOfWeek - 1)),
            EndDate = today.AddDays(7 - (int)today.DayOfWeek),
            Notes = $"Wochenplan KW {currentWeek}"
        };

        currentPlan.Items.AddRange([
            new MealPlanItem { Date = today, DayOfWeek = today.DayOfWeek, MealType = MealType.Dinner, RecipeId = recipeSpaghetti.Id, CustomTitle = recipeSpaghetti.Title, Servings = 4, IsCooked = false },
            new MealPlanItem { Date = today.AddDays(1), DayOfWeek = today.AddDays(1).DayOfWeek, MealType = MealType.Dinner, RecipeId = recipeCurry.Id, CustomTitle = recipeCurry.Title, Servings = 4, IsCooked = false },
            new MealPlanItem { Date = today.AddDays(2), DayOfWeek = today.AddDays(2).DayOfWeek, MealType = MealType.Dinner, RecipeId = recipePancakes.Id, CustomTitle = recipePancakes.Title, Servings = 4, IsCooked = false }
        ]);

        context.MealPlans.Add(currentPlan);
        await context.SaveChangesAsync();
        #endregion

        logger.LogInformation("Beispieldaten erfolgreich initialisiert.");
    }
}
