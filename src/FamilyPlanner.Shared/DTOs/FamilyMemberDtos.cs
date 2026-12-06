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
    bool IsActive,
    bool IsStudent = false
);

public sealed record CreateFamilyMemberDto(
    string Name,
    string Role,
    string ColorHex,
    string Icon,
    string? Email,
    string? GoogleCalendarId,
    DateTime? BirthDate,
    bool IsStudent = false
);

public sealed record UpdateFamilyMemberDto(
    string Name,
    string Role,
    string ColorHex,
    string Icon,
    string? Email,
    string? GoogleCalendarId,
    DateTime? BirthDate,
    bool IsActive,
    bool IsStudent = false
);
