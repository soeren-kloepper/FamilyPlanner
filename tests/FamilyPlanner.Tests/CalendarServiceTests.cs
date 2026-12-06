using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class CalendarServiceTests
{
    private readonly AppDbContext _db;
    private readonly CalendarService _calendarService;

    public CalendarServiceTests()
    {
        _db = TestDbContextFactory.Create();
        _calendarService = new CalendarService(
            _db,
            new FakeGoogleCalendarClient(),
            TestCurrentUserContext.Default,
            NullLogger<CalendarService>.Instance
        );
    }

    [Fact]
    public async Task CreateAsync_ShouldAssignToFamilyMember_AndSave()
    {
        // Arrange
        var member = new FamilyMember
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Name = "Mia Muster",
            ColorHex = "#E91E63"
        };
        _db.FamilyMembers.Add(member);
        await _db.SaveChangesAsync();

        var startTime = DateTime.UtcNow.AddHours(2);
        var endTime = startTime.AddHours(1);

        var dto = new CreateCalendarEventDto(
            "Kinderturnen",
            "Turnbeutel nicht vergessen!",
            "Sporthalle Grundschule",
            startTime,
            endTime,
            false,
            member.Id
        );

        // Act
        var created = await _calendarService.CreateAsync(dto);

        // Assert
        Assert.NotNull(created);
        Assert.Equal("Kinderturnen", created.Title);
        Assert.Equal(member.Id, created.FamilyMemberId);
        Assert.Equal("Mia Muster", created.FamilyMemberName);
        Assert.Equal(member.ColorHex, created.FamilyMemberColorHex);

        var events = await _calendarService.GetEventsAsync(familyMemberId: member.Id);
        Assert.Single(events);
    }

    private sealed class FakeGoogleCalendarClient : IGoogleCalendarClient
    {
        public Task<(string? AccessToken, DateTime? ExpiresAt)> RefreshAccessTokenAsync(
            string refreshToken,
            CancellationToken cancellationToken = default) => Task.FromResult<(string?, DateTime?)>((null, null));

        public Task<List<GoogleCalendarListItemDto>> ListUserCalendarsAsync(
            string accessToken,
            CancellationToken cancellationToken = default) => Task.FromResult(new List<GoogleCalendarListItemDto>());

        public Task<List<CalendarEvent>> FetchEventsAsync(
            string calendarId,
            DateTime from,
            DateTime to,
            string? accessToken = null,
            CancellationToken cancellationToken = default) => Task.FromResult(new List<CalendarEvent>());

        public Task<string?> PushEventAsync(
            string calendarId,
            CalendarEvent calendarEvent,
            string? accessToken = null,
            CancellationToken cancellationToken = default) => Task.FromResult<string?>("google-evt-12345");

        public Task<bool> DeleteEventAsync(
            string calendarId,
            string googleEventId,
            string? accessToken = null,
            CancellationToken cancellationToken = default) => Task.FromResult(true);
    }
}
