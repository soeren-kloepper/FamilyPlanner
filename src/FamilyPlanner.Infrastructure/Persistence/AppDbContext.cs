using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Infrastructure.Persistence;

public sealed class AppDbContext : DbContext, IAppDbContext
{
    public DbSet<User> Users => Set<User>();

    public DbSet<FamilyGroup> FamilyGroups => Set<FamilyGroup>();

    public DbSet<FamilyInvitation> FamilyInvitations => Set<FamilyInvitation>();

    public DbSet<LinkedCalendar> LinkedCalendars => Set<LinkedCalendar>();

    public DbSet<FamilyMember> FamilyMembers => Set<FamilyMember>();

    public DbSet<CalendarEvent> CalendarEvents => Set<CalendarEvent>();

    public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();

    public DbSet<ShoppingCategory> ShoppingCategories => Set<ShoppingCategory>();

    public DbSet<Supermarket> Supermarkets => Set<Supermarket>();

    public DbSet<SupermarketCategoryOrder> SupermarketCategoryOrders => Set<SupermarketCategoryOrder>();

    public DbSet<PantryItem> PantryItems => Set<PantryItem>();

    public DbSet<Recipe> Recipes => Set<Recipe>();

    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();

    public DbSet<RecipeStep> RecipeSteps => Set<RecipeStep>();

    public DbSet<RecipeList> RecipeLists => Set<RecipeList>();

    public DbSet<RecipeListEntry> RecipeListEntries => Set<RecipeListEntry>();

    public DbSet<RecipeLink> RecipeLinks => Set<RecipeLink>();

    public DbSet<RecipeRating> RecipeRatings => Set<RecipeRating>();

    public DbSet<MeasurementUnit> MeasurementUnits => Set<MeasurementUnit>();

    public DbSet<MealPlan> MealPlans => Set<MealPlan>();

    public DbSet<MealPlanItem> MealPlanItems => Set<MealPlanItem>();

    public DbSet<MealPlanDayAbsence> MealPlanDayAbsences => Set<MealPlanDayAbsence>();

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
            entity.Property(e => e.GoogleSubjectId).HasMaxLength(200);

            entity.HasOne(e => e.FamilyMember)
                .WithMany()
                .HasForeignKey(e => e.FamilyMemberId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.FamilyGroup)
                .WithMany(g => g.Users)
                .HasForeignKey(e => e.FamilyGroupId)
                .OnDelete(DeleteBehavior.SetNull);
        });
        #endregion

        #region FamilyGroup
        modelBuilder.Entity<FamilyGroup>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(120);
        });
        #endregion

        #region FamilyInvitation
        modelBuilder.Entity<FamilyInvitation>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => e.Token).IsUnique();
            entity.Property(e => e.Email).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Token).IsRequired().HasMaxLength(64);

            entity.HasOne(e => e.FamilyGroup)
                .WithMany(g => g.Invitations)
                .HasForeignKey(e => e.FamilyGroupId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        #endregion

        #region LinkedCalendar
        modelBuilder.Entity<LinkedCalendar>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.GoogleCalendarId).IsRequired().HasMaxLength(256);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(200);
            entity.Property(e => e.ColorHex).HasMaxLength(20);

            entity.HasOne(e => e.FamilyGroup)
                .WithMany(g => g.LinkedCalendars)
                .HasForeignKey(e => e.FamilyGroupId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.OwnerUser)
                .WithMany()
                .HasForeignKey(e => e.OwnerUserId)
                .OnDelete(DeleteBehavior.Cascade);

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

            entity.HasOne(e => e.FamilyGroup)
                .WithMany(g => g.Members)
                .HasForeignKey(e => e.FamilyGroupId)
                .OnDelete(DeleteBehavior.Cascade);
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

            entity.HasOne(e => e.LinkedCalendar)
                .WithMany(c => c.Events)
                .HasForeignKey(e => e.LinkedCalendarId)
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

            entity.HasMany(e => e.Steps)
                .WithOne(s => s.Recipe)
                .HasForeignKey(s => s.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasMany(e => e.ListEntries)
                .WithOne(le => le.Recipe)
                .HasForeignKey(le => le.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeIngredient>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(150);
            entity.Property(e => e.Unit).HasMaxLength(50);
            entity.Property(e => e.GroupName).HasMaxLength(120);
            entity.Property(e => e.Quantity).HasPrecision(18, 2);
        });

        modelBuilder.Entity<RecipeStep>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.GroupName).HasMaxLength(120);
            entity.Property(e => e.Instruction).IsRequired();
            entity.Property(e => e.ThermomixSettings).HasMaxLength(200);
        });

        modelBuilder.Entity<RecipeList>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(120);
            entity.Property(e => e.ColorHex).HasMaxLength(20);
            entity.Property(e => e.Description).HasMaxLength(500);

            entity.HasMany(e => e.Entries)
                .WithOne(le => le.RecipeList)
                .HasForeignKey(le => le.RecipeListId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RecipeListEntry>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.RecipeListId, e.RecipeId }).IsUnique();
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

        #region RecipeLink
        modelBuilder.Entity<RecipeLink>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.ParentRecipeId, e.ChildRecipeId }).IsUnique();

            entity.HasOne(e => e.ParentRecipe)
                .WithMany(r => r.LinkedSubRecipes)
                .HasForeignKey(e => e.ParentRecipeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.ChildRecipe)
                .WithMany(r => r.LinkedInRecipes)
                .HasForeignKey(e => e.ChildRecipeId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        #endregion

        #region MeasurementUnit
        modelBuilder.Entity<MeasurementUnit>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Name).IsRequired().HasMaxLength(50);
            entity.HasIndex(e => new { e.FamilyGroupId, e.Name }).IsUnique();
        });
        #endregion

        #region RecipeRating
        modelBuilder.Entity<RecipeRating>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.RecipeId, e.FamilyMemberId }).IsUnique();

            entity.HasOne(e => e.Recipe)
                .WithMany(r => r.Ratings)
                .HasForeignKey(e => e.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.FamilyMember)
                .WithMany()
                .HasForeignKey(e => e.FamilyMemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        #endregion

        #region MealPlanDayAbsence
        modelBuilder.Entity<MealPlanDayAbsence>(entity =>
        {
            entity.HasKey(e => e.Id);
            entity.HasIndex(e => new { e.MealPlanId, e.DayOfWeek, e.FamilyMemberId }).IsUnique();

            entity.HasOne(e => e.MealPlan)
                .WithMany(p => p.DayAbsences)
                .HasForeignKey(e => e.MealPlanId)
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.FamilyMember)
                .WithMany()
                .HasForeignKey(e => e.FamilyMemberId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        #endregion
    }
}
