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
    DateTime? LastSyncedAt
);

public sealed record CreateCalendarEventDto(
    string Title,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    bool IsAllDay,
    Guid? FamilyMemberId
);

public sealed record UpdateCalendarEventDto(
    string Title,
    string Description,
    string Location,
    DateTime StartTime,
    DateTime EndTime,
    bool IsAllDay,
    Guid? FamilyMemberId
);
