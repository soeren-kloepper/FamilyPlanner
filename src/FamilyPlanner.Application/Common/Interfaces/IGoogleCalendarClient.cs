using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;

namespace FamilyPlanner.Application.Common.Interfaces;

/// <summary>
/// Schnittstelle für die Google Kalender API Integration (OAuth 2.0 &amp; API-Key).
/// </summary>
public interface IGoogleCalendarClient
{
    Task<(string? AccessToken, DateTime? ExpiresAt)> RefreshAccessTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken = default);

    Task<List<GoogleCalendarListItemDto>> ListUserCalendarsAsync(
        string accessToken,
        CancellationToken cancellationToken = default);

    Task<List<CalendarEvent>> FetchEventsAsync(
        string calendarId,
        DateTime from,
        DateTime to,
        string? accessToken = null,
        CancellationToken cancellationToken = default);

    Task<string?> PushEventAsync(
        string calendarId,
        CalendarEvent calendarEvent,
        string? accessToken = null,
        CancellationToken cancellationToken = default);

    Task<bool> DeleteEventAsync(
        string calendarId,
        string googleEventId,
        string? accessToken = null,
        CancellationToken cancellationToken = default);
}
