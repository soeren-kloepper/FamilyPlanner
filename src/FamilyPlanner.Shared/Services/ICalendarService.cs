using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface ICalendarService
{
    Task<List<CalendarEventDto>> GetEventsAsync(
        DateTime? from = null,
        DateTime? to = null,
        Guid? familyMemberId = null,
        CancellationToken cancellationToken = default);

    Task<CalendarEventDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<CalendarEventDto> CreateAsync(CreateCalendarEventDto dto, CancellationToken cancellationToken = default);

    Task<CalendarEventDto?> UpdateAsync(Guid id, UpdateCalendarEventDto dto, CancellationToken cancellationToken = default);

    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default);

    Task<int> SyncWithGoogleCalendarAsync(
        Guid? familyMemberId = null,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default);

    Task<List<LinkedCalendarDto>> GetLinkedCalendarsAsync(CancellationToken cancellationToken = default);

    Task<List<GoogleCalendarListItemDto>> GetAvailableGoogleCalendarsAsync(CancellationToken cancellationToken = default);

    Task<LinkedCalendarDto> LinkGoogleCalendarAsync(LinkGoogleCalendarDto dto, CancellationToken cancellationToken = default);

    Task<bool> ToggleLinkedCalendarAsync(Guid linkedCalendarId, bool isEnabled, CancellationToken cancellationToken = default);

    Task<bool> UnlinkGoogleCalendarAsync(Guid linkedCalendarId, CancellationToken cancellationToken = default);
}
