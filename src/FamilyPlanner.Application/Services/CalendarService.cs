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
    private readonly ILogger<CalendarService> _logger;

    public CalendarService(
        IAppDbContext db,
        IGoogleCalendarClient googleCalendarClient,
        ILogger<CalendarService> logger)
    {
        _db = db;
        _googleCalendarClient = googleCalendarClient;
        _logger = logger;
    }

    public async Task<List<CalendarEventDto>> GetEventsAsync(
        DateTime? from = null,
        DateTime? to = null,
        Guid? familyMemberId = null,
        CancellationToken cancellationToken = default)
    {
        IQueryable<CalendarEvent> query = _db.CalendarEvents
            .Include(e => e.FamilyMember)
            .AsNoTracking();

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

        List<CalendarEventDto> result = [];
        foreach (var ev in events)
        {
            result.Add(MapToDto(ev));
        }

        return result;
    }

    public async Task<CalendarEventDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ev = await _db.CalendarEvents
            .Include(e => e.FamilyMember)
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (ev is null)
        {
            return null;
        }

        return MapToDto(ev);
    }

    public async Task<CalendarEventDto> CreateAsync(CreateCalendarEventDto dto, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Neuer Kalendertermin '{Title}' wird angelegt.", dto.Title);

        CalendarEvent ev = new()
        {
            Title = dto.Title.Trim(),
            Description = dto.Description.Trim(),
            Location = dto.Location.Trim(),
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            IsAllDay = dto.IsAllDay,
            FamilyMemberId = dto.FamilyMemberId,
            SyncStatus = GoogleSyncStatus.Pending
        };

        _db.CalendarEvents.Add(ev);
        await _db.SaveChangesAsync(cancellationToken);

        // Falls dem Termin ein Familienmitglied mit Google-Kalender zugewiesen ist, direkt zu Google pushen
        if (ev.FamilyMemberId.HasValue)
        {
            var member = await _db.FamilyMembers.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == ev.FamilyMemberId.Value, cancellationToken);

            if (member is not null && !string.IsNullOrWhiteSpace(member.GoogleCalendarId))
            {
                try
                {
                    string? googleId = await _googleCalendarClient.PushEventAsync(member.GoogleCalendarId, ev, cancellationToken);
                    if (!string.IsNullOrWhiteSpace(googleId))
                    {
                        ev.GoogleEventId = googleId;
                        ev.SyncStatus = GoogleSyncStatus.Synced;
                        ev.LastSyncedAt = DateTime.UtcNow;
                        await _db.SaveChangesAsync(cancellationToken);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Fehler beim Synchronisieren des Termins '{Title}' mit Google Kalender.", ev.Title);
                }
            }
        }

        // Neu laden für Navigation Properties
        return await GetByIdAsync(ev.Id, cancellationToken) ?? MapToDto(ev);
    }

    public async Task<CalendarEventDto?> UpdateAsync(Guid id, UpdateCalendarEventDto dto, CancellationToken cancellationToken = default)
    {
        var ev = await _db.CalendarEvents
            .Include(e => e.FamilyMember)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (ev is null)
        {
            _logger.LogWarning("Termin mit ID {Id} wurde nicht gefunden.", id);
            return null;
        }

        ev.Title = dto.Title.Trim();
        ev.Description = dto.Description.Trim();
        ev.Location = dto.Location.Trim();
        ev.StartTime = dto.StartTime;
        ev.EndTime = dto.EndTime;
        ev.IsAllDay = dto.IsAllDay;
        ev.FamilyMemberId = dto.FamilyMemberId;
        ev.UpdatedAt = DateTime.UtcNow;
        ev.SyncStatus = GoogleSyncStatus.Pending;

        await _db.SaveChangesAsync(cancellationToken);

        // Google Kalender aktualisieren
        if (ev.FamilyMemberId.HasValue && !string.IsNullOrWhiteSpace(ev.GoogleEventId))
        {
            var member = await _db.FamilyMembers.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == ev.FamilyMemberId.Value, cancellationToken);

            if (member is not null && !string.IsNullOrWhiteSpace(member.GoogleCalendarId))
            {
                try
                {
                    await _googleCalendarClient.PushEventAsync(member.GoogleCalendarId, ev, cancellationToken);
                    ev.SyncStatus = GoogleSyncStatus.Synced;
                    ev.LastSyncedAt = DateTime.UtcNow;
                    await _db.SaveChangesAsync(cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Fehler beim Aktualisieren des Termins {Id} in Google Kalender.", id);
                }
            }
        }

        return await GetByIdAsync(ev.Id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var ev = await _db.CalendarEvents
            .Include(e => e.FamilyMember)
            .FirstOrDefaultAsync(e => e.Id == id, cancellationToken);

        if (ev is null)
        {
            return false;
        }

        if (ev.FamilyMemberId.HasValue && !string.IsNullOrWhiteSpace(ev.GoogleEventId))
        {
            var member = await _db.FamilyMembers.AsNoTracking()
                .FirstOrDefaultAsync(m => m.Id == ev.FamilyMemberId.Value, cancellationToken);

            if (member is not null && !string.IsNullOrWhiteSpace(member.GoogleCalendarId))
            {
                try
                {
                    await _googleCalendarClient.DeleteEventAsync(member.GoogleCalendarId, ev.GoogleEventId, cancellationToken);
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Termin konnte in Google Kalender nicht gelöscht werden.");
                }
            }
        }

        _db.CalendarEvents.Remove(ev);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Termin mit ID {Id} wurde gelöscht.", id);
        return true;
    }

    public async Task<int> SyncWithGoogleCalendarAsync(Guid? familyMemberId = null, CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Google Kalender Synchronisation wird gestartet (Mitgliedsfilter: {MemberId}).", familyMemberId);

        IQueryable<FamilyMember> memberQuery = _db.FamilyMembers
            .Where(m => m.IsActive && !string.IsNullOrWhiteSpace(m.GoogleCalendarId));

        if (familyMemberId.HasValue)
        {
            memberQuery = memberQuery.Where(m => m.Id == familyMemberId.Value);
        }

        var members = await memberQuery.ToListAsync(cancellationToken);
        int syncedCount = 0;

        DateTime now = DateTime.UtcNow;
        DateTime from = now.AddDays(-30);
        DateTime to = now.AddDays(90);

        foreach (var member in members)
        {
            if (string.IsNullOrWhiteSpace(member.GoogleCalendarId))
            {
                continue;
            }

            try
            {
                var remoteEvents = await _googleCalendarClient.FetchEventsAsync(
                    member.GoogleCalendarId,
                    from,
                    to,
                    cancellationToken);

                foreach (var remote in remoteEvents)
                {
                    var existing = await _db.CalendarEvents
                        .FirstOrDefaultAsync(e => e.GoogleEventId == remote.GoogleEventId, cancellationToken);

                    if (existing is null)
                    {
                        remote.FamilyMemberId = member.Id;
                        remote.SyncStatus = GoogleSyncStatus.Synced;
                        remote.LastSyncedAt = DateTime.UtcNow;
                        _db.CalendarEvents.Add(remote);
                        syncedCount++;
                    }
                    else
                    {
                        existing.Title = remote.Title;
                        existing.Description = remote.Description;
                        existing.Location = remote.Location;
                        existing.StartTime = remote.StartTime;
                        existing.EndTime = remote.EndTime;
                        existing.IsAllDay = remote.IsAllDay;
                        existing.SyncStatus = GoogleSyncStatus.Synced;
                        existing.LastSyncedAt = DateTime.UtcNow;
                        existing.UpdatedAt = DateTime.UtcNow;
                        syncedCount++;
                    }
                }

                await _db.SaveChangesAsync(cancellationToken);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Fehler bei der Synchronisation mit Google Kalender für {MemberName}.", member.Name);
            }
        }

        _logger.LogInformation("Google Kalender Synchronisation abgeschlossen. {Count} Termine synchronisiert.", syncedCount);
        return syncedCount;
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
            ev.FamilyMember?.ColorHex,
            ev.GoogleEventId,
            ev.SyncStatus,
            ev.LastSyncedAt
        );
    }
}
