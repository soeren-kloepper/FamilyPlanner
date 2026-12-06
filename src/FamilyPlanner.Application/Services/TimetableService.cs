using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class TimetableService : ITimetableService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<TimetableService> _logger;

    public TimetableService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        ILogger<TimetableService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<List<TimetableEntryDto>> GetByMemberAsync(Guid familyMemberId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var entries = await _db.TimetableEntries
            .Include(t => t.FamilyMember)
            .Where(t => t.FamilyGroupId == groupId && t.FamilyMemberId == familyMemberId)
            .OrderBy(t => t.DayOfWeek)
            .ThenBy(t => t.PeriodNumber)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<TimetableEntryDto> result = [];
        foreach (var e in entries)
        {
            result.Add(MapToDto(e));
        }

        return result;
    }

    public async Task<List<TimetableEntryDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var entries = await _db.TimetableEntries
            .Include(t => t.FamilyMember)
            .Where(t => t.FamilyGroupId == groupId)
            .OrderBy(t => t.FamilyMemberId)
            .ThenBy(t => t.DayOfWeek)
            .ThenBy(t => t.PeriodNumber)
            .AsNoTracking()
            .ToListAsync(cancellationToken);

        List<TimetableEntryDto> result = [];
        foreach (var e in entries)
        {
            result.Add(MapToDto(e));
        }

        return result;
    }

    public async Task<TimetableEntryDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var entry = await _db.TimetableEntries
            .Include(t => t.FamilyMember)
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id && t.FamilyGroupId == groupId, cancellationToken);

        if (entry is null)
        {
            return null;
        }

        return MapToDto(entry);
    }

    public async Task<TimetableEntryDto> CreateAsync(CreateTimetableEntryDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Neuer Stundenplaneintrag '{Subject}' (Stunde {Period}) wird angelegt.", dto.Subject, dto.PeriodNumber);

        TimetableEntry entry = new()
        {
            FamilyGroupId = groupId,
            FamilyMemberId = dto.FamilyMemberId,
            DayOfWeek = dto.DayOfWeek,
            PeriodNumber = dto.PeriodNumber,
            StartTime = dto.StartTime,
            EndTime = dto.EndTime,
            Subject = dto.Subject.Trim(),
            Room = dto.Room.Trim(),
            Teacher = dto.Teacher.Trim(),
            ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#4CAF50" : dto.ColorHex.Trim(),
            Notes = dto.Notes.Trim()
        };

        _db.TimetableEntries.Add(entry);
        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(entry.Id, cancellationToken) ?? MapToDto(entry);
    }

    public async Task<TimetableEntryDto?> UpdateAsync(Guid id, UpdateTimetableEntryDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var entry = await _db.TimetableEntries
            .Include(t => t.FamilyMember)
            .FirstOrDefaultAsync(t => t.Id == id && t.FamilyGroupId == groupId, cancellationToken);

        if (entry is null)
        {
            return null;
        }

        entry.DayOfWeek = dto.DayOfWeek;
        entry.PeriodNumber = dto.PeriodNumber;
        entry.StartTime = dto.StartTime;
        entry.EndTime = dto.EndTime;
        entry.Subject = dto.Subject.Trim();
        entry.Room = dto.Room.Trim();
        entry.Teacher = dto.Teacher.Trim();
        entry.ColorHex = dto.ColorHex.Trim();
        entry.Notes = dto.Notes.Trim();
        entry.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        return await GetByIdAsync(entry.Id, cancellationToken);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var entry = await _db.TimetableEntries.FirstOrDefaultAsync(t => t.Id == id && t.FamilyGroupId == groupId, cancellationToken);
        if (entry is null)
        {
            return false;
        }

        _db.TimetableEntries.Remove(entry);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private static TimetableEntryDto MapToDto(TimetableEntry t)
    {
        return new TimetableEntryDto(
            t.Id,
            t.FamilyMemberId,
            t.FamilyMember?.Name ?? "Unbekannt",
            t.DayOfWeek,
            t.PeriodNumber,
            t.StartTime,
            t.EndTime,
            t.Subject,
            t.Room,
            t.Teacher,
            t.ColorHex,
            t.Notes
        );
    }
}
