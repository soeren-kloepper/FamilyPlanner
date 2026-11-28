using FamilyPlanner.Domain.Entities;

namespace FamilyPlanner.Application.Common.Interfaces;

/// <summary>
/// Schnittstelle für die Google Kalender API Integration.
/// </summary>
public interface IGoogleCalendarClient
{
    Task<List<CalendarEvent>> FetchEventsAsync(
        string calendarId,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default);

    Task<string?> PushEventAsync(
        string calendarId,
        CalendarEvent calendarEvent,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteEventAsync(
        string calendarId,
        string googleEventId,
        CancellationToken cancellationToken = default);
}
