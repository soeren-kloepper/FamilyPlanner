using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IAppDbContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();

    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();

    public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();

    public DbSet<PantryItem> PantryItems => Set<PantryItem>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();

    public DbSet<MealPlan> MealPlans => Set<MealPlan>();

    public DbSet<MealPlanItem> MealPlanItems => Set<MealPlanItem>();

    public DbSet<TimetableEntry> TimetableEntries => Set<TimetableEntry>();

    public AppDbContext(DbContextOptions<AppDbContext> options)
        : base(options)
    {
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        #region User
        modelBuilder.Entity<User>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Email).IsUnique();
            entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
            entity.Property(e => e.FirstName).HasMaxLength(100);
            entity.Property(e => e.LastName).HasMaxLength(100);

            entity.HasOne(e => e.FamilyMember)
                .WithMany()
                .HasForeignKey(e => e.FamilyMemberId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        #endregion

        #region FamilyMember
        modelBuilder.Entity<FamilyMember>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Role).HasMaxLength(50);
            entity.Property(e => e.ColorHex).HasMaxLength(20);
        });
        #endregion

        #region CalendarEvent
        modelBuilder.Entity<CalendarEvent>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);
            entity.Property(e => e.Location).HasMaxLength(200);

            entity.HasOne(e => e.FamilyMember)
                .WithMany(m => m.Events)
                .HasForeignKey(e => e.FamilyMemberId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        #endregion

        #region ShoppingListItem
        modelBuilder.Entity<ShoppingListItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Unit).HasMaxLength(50);
            entity.Property(e => e.Category).HasMaxLength(100);
            entity.Property(e => e.Quantity).HasPrecision(18, 2);

            entity.HasOne(e => e.AssignedFamilyMember)
                .WithMany()
                .HasForeignKey(e => e.AssignedFamilyMemberId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        #endregion

        #region PantryItem
        modelBuilder.Entity<PantryItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Unit).HasMaxLength(50);
            entity.Property(e => e.Category).HasMaxLength(100);
            entity.Property(e => e.Quantity).HasPrecision(18, 2);
            entity.Property(e => e.MinimumQuantity).HasPrecision(18, 2);
        });
        #endregion

        #region Recipe & Ingredients
        modelBuilder.Entity<Recipe>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Title).IsRequired().HasMaxLength(200);

            entity.HasMany(e => e.Ingredients)
                .WithOne(i => i.Recipe)
                .HasForeignKey(i => i.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeIngredient>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Unit).HasMaxLength(50);
            entity.Property(e => e.Quantity).HasPrecision(18, 2);
        });
        #endregion

        #region MealPlan & Items
        modelBuilder.Entity<MealPlan>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.Year, e.CalendarWeek }).IsUnique();

            entity.HasMany(e => e.Items)
                .WithOne(i => i.MealPlan)
                .HasForeignKey(i => i.MealPlanId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<MealPlanItem>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.CustomTitle).HasMaxLength(200);

            entity.HasOne(e => e.Recipe)
                .WithMany()
                .HasForeignKey(e => e.RecipeId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        #endregion

        #region TimetableEntry
        modelBuilder.Entity<TimetableEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Subject).IsRequired().HasMaxLength(100);
            entity.Property(e => e.Room).HasMaxLength(50);
            entity.Property(e => e.Teacher).HasMaxLength(100);
            entity.Property(e => e.ColorHex).HasMaxLength(20);

            entity.HasOne(e => e.FamilyMember)
                .WithMany(m => m.TimetableEntries)
                .HasForeignKey(e => e.FamilyMemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        #endregion
    }
}
