using System.Security.Claims;
using FamilyPlanner.Application.Common.Interfaces;

namespace FamilyPlanner.Web.Services;

/// <summary>
/// Liest den aktuell angemeldeten Benutzer und dessen Familiengruppe aus dem HttpContext.
/// </summary>
public sealed class CurrentUserContext : ICurrentUserContext
{
    private readonly IHttpContextAccessor _httpContextAccessor;

    public CurrentUserContext(IHttpContextAccessor httpContextAccessor)
    {
        _httpContextAccessor = httpContextAccessor;
    }

    private ClaimsPrincipal? User => _httpContextAccessor.HttpContext?.User;

    public bool IsAuthenticated => User?.Identity?.IsAuthenticated == true;

    public Guid? UserId => TryParseGuid(User?.FindFirstValue(ClaimTypes.NameIdentifier));

    public Guid? FamilyGroupId => TryParseGuid(User?.FindFirstValue("FamilyGroupId"));

    public Guid? FamilyMemberId => TryParseGuid(User?.FindFirstValue("FamilyMemberId"));

    public string? Email => User?.FindFirstValue(ClaimTypes.Email);

    public string? Name => User?.FindFirstValue(ClaimTypes.Name);

    public Guid GetRequiredFamilyGroupId()
    {
        return FamilyGroupId ?? throw new UnauthorizedAccessException("Dem aktuellen Benutzer ist keine Familiengruppe zugewiesen.");
    }

    private static Guid? TryParseGuid(string? value)
    {
        return Guid.TryParse(value, out Guid parsed) ? parsed : null;
    }
}
