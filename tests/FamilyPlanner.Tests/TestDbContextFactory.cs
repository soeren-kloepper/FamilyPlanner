using FamilyPlanner.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Tests;

public static class TestDbContextFactory
{
    public static AppDbContext Create()
    {
        var connection = new SqliteConnection("DataSource=:memory:");
        connection.Open();

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connection)
            .Options;

        var context = new AppDbContext(options);
        context.Database.EnsureCreated();

        if (!context.FamilyGroups.Any(g => g.Id == TestCurrentUserContext.DefaultGroupId))
        {
            context.FamilyGroups.Add(new Domain.Entities.FamilyGroup
            {
                Id = TestCurrentUserContext.DefaultGroupId,
                Name = "Test Familie"
            });
            context.SaveChanges();
        }

        return context;
    }
}
