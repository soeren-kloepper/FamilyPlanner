using FamilyPlanner.Application.Common.Interfaces;

namespace FamilyPlanner.Tests;

internal sealed class TestCurrentUserContext(Guid familyGroupId) : ICurrentUserContext
{
    public static readonly Guid DefaultGroupId = Guid.Parse("11111111-1111-1111-1111-111111111111");
    public static TestCurrentUserContext Default { get; } = new(DefaultGroupId);

    public Guid? UserId { get; } = Guid.NewGuid();
    public Guid? FamilyGroupId { get; } = familyGroupId;
    public Guid? FamilyMemberId => null;
    public string? Email => "test@familyplanner.local";
    public string? Name => "Test User";
    public bool IsAuthenticated => true;
    public Guid GetRequiredFamilyGroupId() => familyGroupId;
}
