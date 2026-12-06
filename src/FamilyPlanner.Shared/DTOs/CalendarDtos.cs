using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.DTOs;

public sealed record CalendarEventDto(
    Guid Id,
    string Title,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    bool IsAllDay,
    Guid? FamilyMemberId,
    string? FamilyMemberName,
    string? FamilyMemberColorHex,
    string? GoogleEventId,
    GoogleSyncStatus SyncStatus,
    DateTime? LastSyncedAt,
    Guid? LinkedCalendarId = null,
    string? LinkedCalendarName = null,
    string? LinkedCalendarColorHex = null,
    string? ColorHex = null
);

public sealed record CreateCalendarEventDto(
    string Title,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    bool IsAllDay,
    Guid? FamilyMemberId,
    Guid? LinkedCalendarId = null
);

public sealed record UpdateCalendarEventDto(
    string Title,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    bool IsAllDay,
    Guid? FamilyMemberId,
    Guid? LinkedCalendarId = null
);

public sealed record LinkedCalendarDto(
    Guid Id,
    string GoogleCalendarId,
    string Name,
    string ColorHex,
    bool IsShared,
    bool IsReadOnly,
    bool IsEnabled,
    Guid? FamilyMemberId,
    string? FamilyMemberName,
    Guid OwnerUserId
);

public sealed record GoogleCalendarListItemDto(
    string GoogleCalendarId,
    string Name,
    string ColorHex,
    bool IsPrimary,
    bool IsReadOnly,
    bool IsAlreadyLinked
);

public sealed record LinkGoogleCalendarDto(
    string GoogleCalendarId,
    string Name,
    string ColorHex,
    bool IsShared,
    bool IsReadOnly,
    Guid? FamilyMemberId = null
);
