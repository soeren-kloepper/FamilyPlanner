using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class TimetableServiceTests
{
    private readonly AppDbContext _db;
    private readonly TimetableService _timetableService;

    public TimetableServiceTests()
    {
        _db = TestDbContextFactory.Create();
        _timetableService = new TimetableService(_db, TestCurrentUserContext.Default, NullLogger<TimetableService>.Instance);
    }

    [Fact]
    public async Task CreateAsync_ShouldAddScheduleForFamilyMember()
    {
        // Arrange
        var member = new FamilyMember
        {
            Id = Guid.NewGuid(),
            FamilyGroupId = TestCurrentUserContext.DefaultGroupId,
            Name = "Leon Muster",
            ColorHex = "#4CAF50"
        };
        _db.FamilyMembers.Add(member);
        await _db.SaveChangesAsync();

        var dto = new CreateTimetableEntryDto(
            member.Id,
            DayOfWeek.Monday,
            1,
            new TimeSpan(8, 0, 0),
            new TimeSpan(8, 45, 0),
            "Mathematik",
            "Raum 102",
            "Herr Schmidt",
            "#4CAF50",
            string.Empty
        );

        // Act
        var created = await _timetableService.CreateAsync(dto);

        // Assert
        Assert.NotNull(created);
        Assert.Equal("Mathematik", created.Subject);
        Assert.Equal("Leon Muster", created.FamilyMemberName);
        Assert.Equal(DayOfWeek.Monday, created.DayOfWeek);
        Assert.Equal(1, created.PeriodNumber);

        var list = await _timetableService.GetByMemberAsync(member.Id);
        Assert.Single(list);
    }
}
