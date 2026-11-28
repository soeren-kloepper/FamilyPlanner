namespace FamilyPlanner.Application.DTOs;

public sealed record FamilyMemberDto(
    Guid Id,
    string Name,
    string Role,
    string ColorHex,
    string Icon,
    string? Email,
    string? GoogleCalendarId,
    DateTime? BirthDate,
    bool IsActive
);

public sealed record CreateFamilyMemberDto(
    string Name,
    string Role,
    string ColorHex,
    string Icon,
    string? Email,
    string? GoogleCalendarId,
    DateTime? BirthDate
);

public sealed record UpdateFamilyMemberDto(
    string Name,
    string Role,
    string ColorHex,
    string Icon,
    string? Email,
    string? GoogleCalendarId,
    DateTime? BirthDate,
    bool IsActive
);
