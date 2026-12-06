namespace FamilyPlanner.Application.DTOs;

public sealed record FamilyGroupDto(
    Guid Id,
    string Name,
    List<FamilyInvitationDto> Invitations,
    TimeSpan BreakfastTime = default,
    TimeSpan LunchTime = default,
    TimeSpan DinnerTime = default,
    Guid? MealPlanCalendarId = null,
    string? PostalCode = null
);

public sealed record FamilyInvitationDto(
    Guid Id,
    string Email,
    string Token,
    bool IsAccepted,
    DateTime CreatedAt,
    DateTime ExpiresAt
);

public sealed record CreateFamilyInvitationDto(string Email);

public sealed record UpdateFamilyGroupDto(string Name);

public sealed record UpdateMealSettingsDto(
    TimeSpan BreakfastTime,
    TimeSpan LunchTime,
    TimeSpan DinnerTime,
    Guid? MealPlanCalendarId,
    string? PostalCode = null
);
