using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class MealPlanningCalendarSyncTests
{
    private sealed class FakeGoogleCalendarClient : IGoogleCalendarClient
    {
        public int PushCount { get; private set; }
        public int DeleteCount { get; private set; }
        public string? LastCalendarId { get; private set; }
        public CalendarEvent? LastPushedEvent { get; private set; }

        public Task<(string? AccessToken, DateTime? ExpiresAt)> RefreshAccessTokenAsync(
            string refreshToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<(string?, DateTime?)>(("fake-access-token", DateTime.UtcNow.AddHours(1)));

        public Task<List<GoogleCalendarListItemDto>> ListUserCalendarsAsync(
            string accessToken,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<GoogleCalendarListItemDto>());

        public Task<List<CalendarEvent>> FetchEventsAsync(
            string calendarId,
            DateTime from,
            DateTime to,
            string? accessToken = null,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(new List<CalendarEvent>());

        public Task<string?> PushEventAsync(
            string calendarId,
            CalendarEvent calendarEvent,
            string? accessToken = null,
            CancellationToken cancellationToken = default)
        {
            PushCount++;
            LastCalendarId = calendarId;
            LastPushedEvent = calendarEvent;
            return Task.FromResult<string?>(calendarEvent.GoogleEventId ?? $"google-evt-{PushCount}");
        }

        public Task<bool> DeleteEventAsync(
            string calendarId,
            string googleEventId,
            string? accessToken = null,
            CancellationToken cancellationToken = default)
        {
            DeleteCount++;
            return Task.FromResult(true);
        }
    }

    private readonly AppDbContext _db;
    private readonly FakeGoogleCalendarClient _googleClient;
    private readonly MealPlanningService _mealPlanningService;

    public MealPlanningCalendarSyncTests()
    {
        _db = TestDbContextFactory.Create();
        _googleClient = new FakeGoogleCalendarClient();
        var pantryService = new PantryService(_db, TestCurrentUserContext.Default, NullLogger<PantryService>.Instance);
        var recipeService = new RecipeService(_db, TestCurrentUserContext.Default, pantryService, NullLogger<RecipeService>.Instance);
        _mealPlanningService = new MealPlanningService(
            _db,
            TestCurrentUserContext.Default,
            recipeService,
            NullLogger<MealPlanningService>.Instance,
            _googleClient);
    }

    [Fact]
    public async Task AddMoveAndRemoveMeal_ShouldManageLocalCookingCalendarEvent_WithoutGoogleCalendar()
    {
        // Arrange: Gruppe ohne extra Google-Kalender, Abendessen um 18:00, Rezept benötigt 45 Minuten
        var group = await _db.FamilyGroups.FirstAsync(g => g.Id == TestCurrentUserContext.DefaultGroupId);
        group.BreakfastTime = new TimeSpan(7, 30, 0);
        group.LunchTime = new TimeSpan(12, 30, 0);
        group.DinnerTime = new TimeSpan(18, 0, 0);
        group.MealPlanCalendarId = null;

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Title = "Spaghetti Bolognese",
            PreparationTimeMinutes = 15,
            CookingTimeMinutes = 30
        };
        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync();

        var plan = await _mealPlanningService.GetOrCreatePlanForWeekAsync(2026, 50);
        DateTime monday = plan.StartDate.Date;

        // Act 1: Mahlzeit am Montagabend hinzufügen
        var item = await _mealPlanningService.AddPlanItemAsync(
            plan.Id,
            new AddMealPlanItemDto(monday, DayOfWeek.Monday, MealType.Dinner, recipe.Id, recipe.Title, 4, ""));

        var ev = await _db.CalendarEvents.FirstOrDefaultAsync(e => e.MealPlanItemId == item.Id);
        Assert.NotNull(ev);
        Assert.Equal("Essen kochen: Spaghetti Bolognese", ev.Title);
        Assert.Contains($"/rezepte/{recipe.Id}", ev.Description);
        Assert.Equal(monday.AddHours(17).AddMinutes(15), ev.StartTime);
        Assert.Equal(monday.AddHours(18), ev.EndTime);
        Assert.Equal(GoogleSyncStatus.LocalOnly, ev.SyncStatus);
        Assert.Equal(0, _googleClient.PushCount);

        // Act 2: Mahlzeit auf Dienstag Mittag (12:30 -> Start 11:45) verschieben
        DateTime tuesday = monday.AddDays(1);
        await _mealPlanningService.MovePlanItemAsync(item.Id, new MoveMealPlanItemDto(tuesday, DayOfWeek.Tuesday, MealType.Lunch));

        var movedEv = await _db.CalendarEvents.FirstOrDefaultAsync(e => e.MealPlanItemId == item.Id);
        Assert.NotNull(movedEv);
        Assert.Equal(tuesday.AddHours(11).AddMinutes(45), movedEv.StartTime);
        Assert.Equal(tuesday.AddHours(12).AddMinutes(30), movedEv.EndTime);
        Assert.Equal(0, _googleClient.PushCount);

        // Act 3: Mahlzeit entfernen -> Kalendereintrag wird gelöscht
        bool removed = await _mealPlanningService.RemovePlanItemAsync(item.Id);
        Assert.True(removed);
        Assert.Null(await _db.CalendarEvents.FirstOrDefaultAsync(e => e.MealPlanItemId == item.Id));
    }

    [Fact]
    public async Task AddMoveAndRemoveMeal_WithConfiguredGoogleCalendar_ShouldSyncWithGoogle()
    {
        // Arrange: Benutzer mit Google-Token und verknüpftem Koch-Kalender
        Guid ownerId = Guid.NewGuid();
        _db.Users.Add(new User
        {
            Id = ownerId,
            Email = "owner@test.local",
            PasswordHash = "hash",
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            GoogleAccessToken = "valid-token",
            GoogleTokenExpiresAt = DateTime.UtcNow.AddHours(1)
        });

        var cookingCalendar = new LinkedCalendar
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            OwnerUserId = ownerId,
            GoogleCalendarId = "cooking-cal@group.calendar.google.com",
            Name = "Kochkalender",
            IsReadOnly = false,
            IsEnabled = true
        };
        _db.LinkedCalendars.Add(cookingCalendar);

        var group = await _db.FamilyGroups.FirstAsync(g => g.Id == TestCurrentUserContext.DefaultGroupId);
        group.BreakfastTime = new TimeSpan(8, 0, 0);
        group.LunchTime = new TimeSpan(12, 0, 0);
        group.DinnerTime = new TimeSpan(18, 0, 0);
        group.MealPlanCalendarId = cookingCalendar.Id;

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Title = "Ofengemüse",
            PreparationTimeMinutes = 20,
            CookingTimeMinutes = 25
        };
        _db.Recipes.Add(recipe);
        await _db.SaveChangesAsync();

        var plan = await _mealPlanningService.GetOrCreatePlanForWeekAsync(2026, 50);
        DateTime wednesday = plan.StartDate.Date.AddDays(2);

        // Act 1: Hinzufügen -> Sync zu Google
        var item = await _mealPlanningService.AddPlanItemAsync(
            plan.Id,
            new AddMealPlanItemDto(wednesday, DayOfWeek.Wednesday, MealType.Dinner, recipe.Id, recipe.Title, 4, ""));

        var ev = await _db.CalendarEvents.FirstOrDefaultAsync(e => e.MealPlanItemId == item.Id);
        Assert.NotNull(ev);
        Assert.Equal(cookingCalendar.Id, ev.LinkedCalendarId);
        Assert.Equal(GoogleSyncStatus.Synced, ev.SyncStatus);
        Assert.Equal("google-evt-1", ev.GoogleEventId);
        Assert.Equal(1, _googleClient.PushCount);
        Assert.Equal("cooking-cal@group.calendar.google.com", _googleClient.LastCalendarId);

        // Act 2: Verschieben -> Google-Event aktualisieren
        DateTime thursday = wednesday.AddDays(1);
        await _mealPlanningService.MovePlanItemAsync(item.Id, new MoveMealPlanItemDto(thursday, DayOfWeek.Thursday, MealType.Dinner));
        Assert.Equal(2, _googleClient.PushCount);

        // Act 3: Entfernen -> Google-Event löschen
        await _mealPlanningService.RemovePlanItemAsync(item.Id);
        Assert.Equal(1, _googleClient.DeleteCount);
    }

    [Fact]
    public async Task MovePlanItem_WhenPantryIngredientExpiresBeforeNewDate_ShouldReturnWarning()
    {
        var plan = await _mealPlanningService.GetOrCreatePlanForWeekAsync(2026, 50);
        DateTime wednesday = plan.StartDate.Date.AddDays(2);
        DateTime thursday = plan.StartDate.Date.AddDays(3);

        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Title = "Rindergeschnetzeltes",
            Ingredients =
            [
                new RecipeIngredient { Name = "Rinderfilet", Quantity = 500, Unit = "g" },
                new RecipeIngredient { Name = "Erbsen", Quantity = 200, Unit = "g" }
            ]
        };
        _db.Recipes.Add(recipe);

        _db.PantryItems.AddRange(
            new PantryItem
            {
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Name = "Rinderfilet",
                Quantity = 500,
                Unit = "g",
                Location = StorageLocation.Fridge,
                ExpirationDate = wednesday
            },
            new PantryItem
            {
                FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
                Name = "Erbsen",
                Quantity = 500,
                Unit = "g",
                Location = StorageLocation.Freezer,
                ExpirationDate = wednesday
            });
        await _db.SaveChangesAsync();

        var item = await _mealPlanningService.AddPlanItemAsync(
            plan.Id,
            new AddMealPlanItemDto(wednesday, DayOfWeek.Wednesday, MealType.Dinner, recipe.Id, recipe.Title, 4, ""));

        // Act: Von Mittwoch auf Donnerstag verschieben
        var moved = await _mealPlanningService.MovePlanItemAsync(
            item.Id,
            new MoveMealPlanItemDto(thursday, DayOfWeek.Thursday, MealType.Dinner));

        // Assert: Warnung für Rinderfilet (Kühlschrank), aber nicht für Erbsen (Gefrierschrank)
        Assert.NotNull(moved);
        Assert.NotNull(moved.Warnings);
        Assert.Single(moved.Warnings);
        Assert.Contains("Rinderfilet", moved.Warnings[0]);
        Assert.Contains("einfrieren", moved.Warnings[0]);
        Assert.DoesNotContain("Erbsen", moved.Warnings[0]);
    }
}
