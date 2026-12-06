namespace FamilyPlanner.Application.DTOs;

public sealed record TimetableEntryDto(
    Guid Id,
    Guid FamilyMemberId,
    string FamilyMemberName,
    DayOfWeek DayOfWeek,
    int PeriodNumber,
    TimeSpan StartTime,
    TimeSpan EndTime,
    string Subject,
    string Room,
    string Teacher,
    string ColorHex,
    string Notes
);

public sealed record CreateTimetableEntryDto(
    Guid FamilyMemberId,
    DayOfWeek DayOfWeek,
    int PeriodNumber,
    TimeSpan StartTime,
    TimeSpan EndTime,
    string Subject,
    string Room,
    string Teacher,
    string ColorHex,
    string Notes
);

public sealed record UpdateTimetableEntryDto(
    DayOfWeek DayOfWeek,
    int PeriodNumber,
    TimeSpan StartTime,
    TimeSpan EndTime,
    string Subject,
    string Room,
    string Teacher,
    string ColorHex,
    string Notes
);
