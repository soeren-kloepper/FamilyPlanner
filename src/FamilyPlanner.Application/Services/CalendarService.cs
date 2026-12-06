using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class CalendarService : ICalendarService
{
    private readonly IAppDbContext _db;
    private readonly IGoogleCalendarClient _googleCalendarClient;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<CalendarService> _logger;

    public CalendarService(
        IAppDbContext db,
        IGoogleCalendarClient googleCalendarClient,
        ICurrentUserContext currentUser,
        ILogger<CalendarService> logger)
    {
        _db = db;
        _googleCalendarClient = googleCalendarClient;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<List<CalendarEventDto>> GetEventsAsync(
        DateTime? from = null,
        DateTime? to = null,
        Guid? familyMemberId = null,
        CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        IQueryable<CalendarEvent> query = _db.CalendarEvents
            .Include(e => e.FamilyMember)
            .Include(e => e.LinkedCalendar)
            .AsNoTracking()
            .Where(e => e.FamilyGroupId == groupId);

        if (from.HasValue)
        {
            query = query.Where(e => e.EndTime >= from.Value);
        }

        if (to.HasValue)
        {
            query = query.Where(e => e.StartTime <= to.Value);
        }

        if (familyMemberId.HasValue)
        {
            query = query.Where(e => e.FamilyMemberId == familyMemberId.Value);
        }

        var events = await query
            .OrderBy(e => e.StartTime)
            .ToListAsync(cancellationToken);

        return events.Select(MapToDto).ToList();
    }

    public async Task<CalendarEventDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        var ev = await _db.CalendarEvents
            .Include(e => e.FamilyMember)
            .Include(e => e.LinkedCalendar)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id && e.FamilyGroupId == groupId, cancellationToken);

        return ev is null ? null : MapToDto(ev);
    }

    public async Task<CalendarEventDto> CreateAsync(CreateCalendarEventDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        LinkedCalendar? targetCalendar = await ResolveTargetCalendarAsync(groupId, dto.LinkedCalendarId, dto.FamilyMemberId, cancellationToken);

        CalendarEvent ev = new()
        {
            FamilyGroupId = groupId,
            LinkedCalendarId = targetCalendar?.Id,
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            Location = dto.Location.Trim(),
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            IsAllDay = dto.IsAllDay,
            FamilyMemberId = dto.FamilyMemberId ?? targetCalendar?.FamilyMemberId,
            SyncStatus = GoogleSyncStatus.LocalOnly
        };

        // 2-Wege-Sync: Wenn ein beschreibbarer Google-Kalender verknüpft ist, direkt zu Google übertragen
        if (targetCalendar is not null && !targetCalendar.IsReadOnly)
        {
            string? token = await GetValidAccessTokenAsync(targetCalendar.OwnerUserId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
            {
                string? googleEventId = await _googleCalendarClient.PushEventAsync(targetCalendar.GoogleCalendarId, ev, token, cancellationToken);
                if (!string.IsNullOrWhiteSpace(googleEventId))
                {
                    ev.GoogleEventId = googleEventId;
                    ev.SyncStatus = GoogleSyncStatus.Synced;
                    ev.LastSyncedAt = DateTime.UtcNow;
                }
                else
                {
                    ev.SyncStatus = GoogleSyncStatus.Pending;
                }
            }
        }

        _db.CalendarEvents.Add(ev);
        await _db.SaveChangesAsync(cancellationToken);

        return (await GetByIdAsync(ev.Id, cancellationToken))!;
    }

    public async Task<CalendarEventDto?> UpdateAsync(Guid id, UpdateCalendarEventDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        var ev = await _db.CalendarEvents
            .Include(e => e.LinkedCalendar)
            .FirstOrDefaultAsync(e => e.Id == id && e.FamilyGroupId == groupId, cancellationToken);

        if (ev is null)
        {
            return null;
        }

        ev.Title = dto.Title.Trim();
        ev.Description = dto.Description.Trim();
        ev.Location = dto.Location.Trim();
        ev.StartTime = dto.StartTime;
        ev.EndTime = dto.EndTime;
        ev.IsAllDay = dto.IsAllDay;
        ev.FamilyMemberId = dto.FamilyMemberId;
        if (dto.LinkedCalendarId.HasValue)
        {
            ev.LinkedCalendarId = dto.LinkedCalendarId;
        }

        ev.UpdatedAt = DateTime.UtcNow;

        LinkedCalendar? targetCalendar = ev.LinkedCalendar;
        if (targetCalendar is null && ev.LinkedCalendarId.HasValue)
        {
            targetCalendar = await _db.LinkedCalendars
                .FirstOrDefaultAsync(c => c.Id == ev.LinkedCalendarId.Value && c.FamilyGroupId == groupId, cancellationToken);
        }

        if (targetCalendar is not null && !targetCalendar.IsReadOnly)
        {
            string? token = await GetValidAccessTokenAsync(targetCalendar.OwnerUserId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
            {
                string? googleId = await _googleCalendarClient.PushEventAsync(targetCalendar.GoogleCalendarId, ev, token, cancellationToken);
                if (!string.IsNullOrWhiteSpace(googleId))
                {
                    ev.GoogleEventId = googleId;
                    ev.SyncStatus = GoogleSyncStatus.Synced;
                    ev.LastSyncedAt = DateTime.UtcNow;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return await GetByIdAsync(id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        var ev = await _db.CalendarEvents
            .Include(e => e.LinkedCalendar)
            .FirstOrDefaultAsync(e => e.Id == id && e.FamilyGroupId == groupId, cancellationToken);

        if (ev is null)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(ev.GoogleEventId) && ev.LinkedCalendar is not null && !ev.LinkedCalendar.IsReadOnly)
        {
            string? token = await GetValidAccessTokenAsync(ev.LinkedCalendar.OwnerUserId, cancellationToken);
            if (!string.IsNullOrWhiteSpace(token))
            {
                await _googleCalendarClient.DeleteEventAsync(ev.LinkedCalendar.GoogleCalendarId, ev.GoogleEventId, token, cancellationToken);
            }
        }

        _db.CalendarEvents.Remove(ev);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<int> SyncWithGoogleCalendarAsync(
        Guid? familyMemberId = null,
        DateTime? from = null,
        DateTime? to = null,
        CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        int totalSynced = 0;

        DateTime syncFrom = (from ?? DateTime.UtcNow.AddDays(-30)).ToUniversalTime();
        DateTime syncTo = (to ?? DateTime.UtcNow.AddDays(90)).ToUniversalTime();

        // 1. Alle aktivierten verknüpften Google Kalender der Familiengruppe laden
        IQueryable<LinkedCalendar> calQuery = _db.LinkedCalendars
            .Where(c => c.FamilyGroupId == groupId && c.IsEnabled);

        if (familyMemberId.HasValue)
        {
            calQuery = calQuery.Where(c => c.FamilyMemberId == familyMemberId.Value || c.IsShared);
        }

        List<LinkedCalendar> calendars = await calQuery.ToListAsync(cancellationToken);

        foreach (LinkedCalendar calendar in calendars)
        {
            string? accessToken = await GetValidAccessTokenAsync(calendar.OwnerUserId, cancellationToken);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                _logger.LogWarning("Kein gültiges Google-Token für Kalender '{CalendarName}' (Owner: {OwnerId}).", calendar.Name, calendar.OwnerUserId);
                continue;
            }

            // 1a. Ausstehende lokale Events in Google hochladen (2-Wege-Sync)
            if (!calendar.IsReadOnly)
            {
                List<CalendarEvent> pendingLocalEvents = await _db.CalendarEvents
                    .Where(e => e.FamilyGroupId == groupId &&
                                e.LinkedCalendarId == calendar.Id &&
                                (e.SyncStatus == GoogleSyncStatus.Pending || (e.SyncStatus == GoogleSyncStatus.LocalOnly && e.GoogleEventId == null)))
                    .ToListAsync(cancellationToken);

                foreach (CalendarEvent localEv in pendingLocalEvents)
                {
                    string? pushedId = await _googleCalendarClient.PushEventAsync(calendar.GoogleCalendarId, localEv, accessToken, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(pushedId))
                    {
                        localEv.GoogleEventId = pushedId;
                        localEv.SyncStatus = GoogleSyncStatus.Synced;
                        localEv.LastSyncedAt = DateTime.UtcNow;
                        totalSynced++;
                    }
                }
            }

            // 1b. Termine aus Google abrufen & lokal anlegen oder aktualisieren
            List<CalendarEvent> remoteEvents = await _googleCalendarClient.FetchEventsAsync(
                calendar.GoogleCalendarId, syncFrom, syncTo, accessToken, cancellationToken);

            foreach (CalendarEvent remote in remoteEvents)
            {
                CalendarEvent? existing = await _db.CalendarEvents.FirstOrDefaultAsync(
                    e => e.FamilyGroupId == groupId &&
                         e.LinkedCalendarId == calendar.Id &&
                         e.GoogleEventId == remote.GoogleEventId,
                    cancellationToken);

                if (existing is null)
                {
                    remote.FamilyGroupId = groupId;
                    remote.LinkedCalendarId = calendar.Id;
                    remote.FamilyMemberId = calendar.FamilyMemberId;
                    remote.SyncStatus = GoogleSyncStatus.Synced;
                    remote.LastSyncedAt = DateTime.UtcNow;
                    _db.CalendarEvents.Add(remote);
                    totalSynced++;
                }
                else
                {
                    existing.Title = remote.Title;
                    existing.Description = remote.Description;
                    existing.Location = remote.Location;
                    existing.StartTime = remote.StartTime;
                    existing.EndTime = remote.EndTime;
                    existing.IsAllDay = remote.IsAllDay;
                    existing.ColorHex = remote.ColorHex;
                    existing.SyncStatus = GoogleSyncStatus.Synced;
                    existing.LastSyncedAt = DateTime.UtcNow;
                    totalSynced++;
                }
            }
        }

        await _db.SaveChangesAsync(cancellationToken);
        return totalSynced;
    }

    public async Task<List<LinkedCalendarDto>> GetLinkedCalendarsAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        return await _db.LinkedCalendars
            .AsNoTracking()
            .Include(c => c.FamilyMember)
            .Where(c => c.FamilyGroupId == groupId)
            .OrderBy(c => c.IsShared)
            .ThenBy(c => c.Name)
            .Select(c => new LinkedCalendarDto(
                c.Id,
                c.GoogleCalendarId,
                c.Name,
                c.ColorHex,
                c.IsShared,
                c.IsReadOnly,
                c.IsEnabled,
                c.FamilyMemberId,
                c.FamilyMember != null ? c.FamilyMember.Name : null,
                c.OwnerUserId))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<GoogleCalendarListItemDto>> GetAvailableGoogleCalendarsAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        Guid userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Nicht angemeldet.");

        string? token = await GetValidAccessTokenAsync(userId, cancellationToken);
        if (string.IsNullOrWhiteSpace(token))
        {
            return [];
        }

        List<GoogleCalendarListItemDto> googleCalendars = await _googleCalendarClient.ListUserCalendarsAsync(token, cancellationToken);
        HashSet<string> linkedIds = (await _db.LinkedCalendars
            .AsNoTracking()
            .Where(c => c.FamilyGroupId == groupId)
            .Select(c => c.GoogleCalendarId)
            .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        return googleCalendars
            .Select(c => c with { IsAlreadyLinked = linkedIds.Contains(c.GoogleCalendarId) || (c.IsPrimary && linkedIds.Contains("primary")) })
            .ToList();
    }

    public async Task<LinkedCalendarDto> LinkGoogleCalendarAsync(LinkGoogleCalendarDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        Guid userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Nicht angemeldet.");

        LinkedCalendar? existing = await _db.LinkedCalendars
            .Include(c => c.FamilyMember)
            .FirstOrDefaultAsync(c => c.FamilyGroupId == groupId && c.GoogleCalendarId == dto.GoogleCalendarId, cancellationToken);

        if (existing is not null)
        {
            existing.Name = dto.Name.Trim();
            existing.ColorHex = dto.ColorHex;
            existing.IsShared = dto.IsShared;
            existing.IsReadOnly = dto.IsReadOnly;
            existing.FamilyMemberId = dto.FamilyMemberId;
            existing.IsEnabled = true;
            await _db.SaveChangesAsync(cancellationToken);
        }
        else
        {
            existing = new LinkedCalendar
            {
                FamilyGroupId = groupId,
                OwnerUserId = userId,
                FamilyMemberId = dto.FamilyMemberId,
                GoogleCalendarId = dto.GoogleCalendarId,
                Name = dto.Name.Trim(),
                ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#4CAF50" : dto.ColorHex,
                IsShared = dto.IsShared,
                IsReadOnly = dto.IsReadOnly,
                IsEnabled = true
            };

            _db.LinkedCalendars.Add(existing);
            await _db.SaveChangesAsync(cancellationToken);
        }

        string? memberName = existing.FamilyMemberId.HasValue
            ? await _db.FamilyMembers.Where(m => m.Id == existing.FamilyMemberId.Value).Select(m => m.Name).FirstOrDefaultAsync(cancellationToken)
            : null;

        return new LinkedCalendarDto(
            existing.Id,
            existing.GoogleCalendarId,
            existing.Name,
            existing.ColorHex,
            existing.IsShared,
            existing.IsReadOnly,
            existing.IsEnabled,
            existing.FamilyMemberId,
            memberName,
            existing.OwnerUserId);
    }

    public async Task<bool> ToggleLinkedCalendarAsync(Guid linkedCalendarId, bool isEnabled, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        LinkedCalendar? calendar = await _db.LinkedCalendars
            .FirstOrDefaultAsync(c => c.Id == linkedCalendarId && c.FamilyGroupId == groupId, cancellationToken);

        if (calendar is null)
        {
            return false;
        }

        calendar.IsEnabled = isEnabled;
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> UnlinkGoogleCalendarAsync(Guid linkedCalendarId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        LinkedCalendar? calendar = await _db.LinkedCalendars
            .FirstOrDefaultAsync(c => c.Id == linkedCalendarId && c.FamilyGroupId == groupId, cancellationToken);

        if (calendar is null)
        {
            return false;
        }

        List<CalendarEvent> linkedEvents = await _db.CalendarEvents
            .Where(e => e.FamilyGroupId == groupId && e.LinkedCalendarId == linkedCalendarId)
            .ToListAsync(cancellationToken);

        _db.CalendarEvents.RemoveRange(linkedEvents);
        _db.LinkedCalendars.Remove(calendar);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<LinkedCalendar?> ResolveTargetCalendarAsync(
        Guid groupId,
        Guid? explicitCalendarId,
        Guid? familyMemberId,
        CancellationToken cancellationToken)
    {
        if (explicitCalendarId.HasValue)
        {
            return await _db.LinkedCalendars
                .FirstOrDefaultAsync(c => c.Id == explicitCalendarId.Value && c.FamilyGroupId == groupId, cancellationToken);
        }

        if (familyMemberId.HasValue)
        {
            return await _db.LinkedCalendars
                .FirstOrDefaultAsync(c => c.FamilyGroupId == groupId && c.FamilyMemberId == familyMemberId.Value && !c.IsReadOnly && c.IsEnabled, cancellationToken);
        }

        return null;
    }

    private async Task<string?> GetValidAccessTokenAsync(Guid userId, CancellationToken cancellationToken)
    {
        User? user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);
        if (user is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(user.GoogleAccessToken) &&
            user.GoogleTokenExpiresAt.HasValue &&
            user.GoogleTokenExpiresAt.Value > DateTime.UtcNow.AddMinutes(2))
        {
            return user.GoogleAccessToken;
        }

        if (string.IsNullOrWhiteSpace(user.GoogleRefreshToken))
        {
            return user.GoogleAccessToken;
        }

        (string? newAccessToken, DateTime? newExpiresAt) = await _googleCalendarClient.RefreshAccessTokenAsync(user.GoogleRefreshToken, cancellationToken);
        if (string.IsNullOrWhiteSpace(newAccessToken))
        {
            return null;
        }

        user.GoogleAccessToken = newAccessToken;
        user.GoogleTokenExpiresAt = newExpiresAt;
        await _db.SaveChangesAsync(cancellationToken);
        return newAccessToken;
    }

    private static CalendarEventDto MapToDto(CalendarEvent ev)
    {
        return new CalendarEventDto(
            ev.Id,
            ev.Title,
            ev.Description,
            ev.Location,
            ev.StartTime,
            ev.EndTime,
            ev.IsAllDay,
            ev.FamilyMemberId,
            ev.FamilyMember?.Name,
            ev.FamilyMember?.ColorHex ?? ev.LinkedCalendar?.ColorHex,
            ev.GoogleEventId,
            ev.SyncStatus,
            ev.LastSyncedAt,
            ev.LinkedCalendarId,
            ev.LinkedCalendar?.Name,
            ev.LinkedCalendar?.ColorHex,
            ev.ColorHex);
    }
}
