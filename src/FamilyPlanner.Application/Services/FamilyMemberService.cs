using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class FamilyMemberService : IFamilyMemberService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;
    private readonly ILogger<FamilyMemberService> _logger;

    public FamilyMemberService(
        IAppDbContext db,
        ICurrentUserContext currentUser,
        ILogger<FamilyMemberService> logger)
    {
        _db = db;
        _currentUser = currentUser;
        _logger = logger;
    }

    public async Task<List<FamilyMemberDto>> GetAllAsync(bool activeOnly = true, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        IQueryable<FamilyMember> query = _db.FamilyMembers
            .AsNoTracking()
            .Where(m => m.FamilyGroupId == groupId);

        if (activeOnly)
        {
            query = query.Where(m => m.IsActive);
        }

        var members = await query
            .OrderBy(m => m.Name)
            .ToListAsync(cancellationToken);

        List<FamilyMemberDto> dtos = [];
        foreach (var m in members)
        {
            dtos.Add(MapToDto(m));
        }

        return dtos;
    }

    public async Task<FamilyMemberDto?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var member = await _db.FamilyMembers.AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == id && m.FamilyGroupId == groupId, cancellationToken);

        if (member is null)
        {
            return null;
        }

        return MapToDto(member);
    }

    public async Task<FamilyMemberDto> CreateAsync(CreateFamilyMemberDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        _logger.LogInformation("Neues Familienmitglied '{Name}' wird angelegt.", dto.Name);

        FamilyMember member = new()
        {
            FamilyGroupId = groupId,
            Name = dto.Name.Trim(),
            Role = dto.Role.Trim(),
            ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#4CAF50" : dto.ColorHex.Trim(),
            Icon = string.IsNullOrWhiteSpace(dto.Icon) ? "Person" : dto.Icon.Trim(),
            Email = dto.Email?.Trim(),
            GoogleCalendarId = dto.GoogleCalendarId?.Trim(),
            BirthDate = dto.BirthDate,
            IsStudent = dto.IsStudent,
            IsActive = true
        };

        _db.FamilyMembers.Add(member);
        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Familienmitglied '{Name}' erfolgreich erstellt mit ID {Id}.", member.Name, member.Id);

        return MapToDto(member);
    }

    public async Task<FamilyMemberDto?> UpdateAsync(Guid id, UpdateFamilyMemberDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var member = await _db.FamilyMembers
            .FirstOrDefaultAsync(m => m.Id == id && m.FamilyGroupId == groupId, cancellationToken);

        if (member is null)
        {
            _logger.LogWarning("Familienmitglied mit ID {Id} wurde für die Aktualisierung nicht gefunden.", id);
            return null;
        }

        member.Name = dto.Name.Trim();
        member.Role = dto.Role.Trim();
        member.ColorHex = dto.ColorHex.Trim();
        member.Icon = dto.Icon.Trim();
        member.Email = dto.Email?.Trim();
        member.GoogleCalendarId = dto.GoogleCalendarId?.Trim();
        member.BirthDate = dto.BirthDate;
        member.IsStudent = dto.IsStudent;
        member.IsActive = dto.IsActive;
        member.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Familienmitglied {Id} ('{Name}') wurde aktualisiert.", id, member.Name);

        return MapToDto(member);
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        var member = await _db.FamilyMembers
            .FirstOrDefaultAsync(m => m.Id == id && m.FamilyGroupId == groupId, cancellationToken);

        if (member is null)
        {
            return false;
        }

        // Soft-Delete durch Deaktivierung
        member.IsActive = false;
        member.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);

        _logger.LogInformation("Familienmitglied {Id} ('{Name}') wurde deaktiviert.", id, member.Name);

        return true;
    }

    private static FamilyMemberDto MapToDto(FamilyMember m)
    {
        return new FamilyMemberDto(
            m.Id,
            m.Name,
            m.Role,
            m.ColorHex,
            m.Icon,
            m.Email,
            m.GoogleCalendarId,
            m.BirthDate,
            m.IsActive,
            m.IsStudent
        );
    }
}
