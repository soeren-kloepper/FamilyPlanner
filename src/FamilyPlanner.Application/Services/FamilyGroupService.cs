using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Application.Services;

public sealed class FamilyGroupService : IFamilyGroupService
{
    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;

    public FamilyGroupService(IAppDbContext db, ICurrentUserContext currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<FamilyGroupDto?> GetCurrentGroupAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        FamilyGroup? group = await _db.FamilyGroups
            .AsNoTracking()
            .Include(g => g.Invitations.OrderByDescending(i => i.CreatedAt))
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);

        if (group is null)
        {
            group = await EnsureGroupExistsAsync(groupId, cancellationToken);
        }

        return MapToDto(group);
    }

    public async Task<FamilyGroupDto?> RenameGroupAsync(string name, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Der Name der Familiengruppe darf nicht leer sein.");
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        FamilyGroup? group = await _db.FamilyGroups
            .Include(g => g.Invitations.OrderByDescending(i => i.CreatedAt))
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);

        if (group is null)
        {
            return null;
        }

        group.Name = name.Trim();
        group.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(group);
    }

    public async Task<FamilyGroupDto?> UpdateMealSettingsAsync(UpdateMealSettingsDto dto, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        FamilyGroup? group = await _db.FamilyGroups
            .Include(g => g.Invitations.OrderByDescending(i => i.CreatedAt))
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);

        if (group is null)
        {
            return null;
        }

        group.BreakfastTime = dto.BreakfastTime;
        group.LunchTime = dto.LunchTime;
        group.DinnerTime = dto.DinnerTime;
        group.MealPlanCalendarId = dto.MealPlanCalendarId;
        group.PostalCode = string.IsNullOrWhiteSpace(dto.PostalCode) ? null : dto.PostalCode.Trim();
        group.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync(cancellationToken);
        return MapToDto(group);
    }

    public async Task<FamilyInvitationDto> CreateInvitationAsync(string email, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            throw new ArgumentException("Bitte geben Sie eine gültige E-Mail-Adresse ein.");
        }

        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        Guid userId = _currentUser.UserId ?? Guid.Empty;
        string normalizedEmail = email.Trim().ToLowerInvariant();

        await EnsureGroupExistsAsync(groupId, cancellationToken);

        FamilyInvitation? existing = await _db.FamilyInvitations
            .FirstOrDefaultAsync(
                i => i.FamilyGroupId == groupId && i.Email.ToLower() == normalizedEmail && !i.IsAccepted && i.ExpiresAt > DateTime.UtcNow,
                cancellationToken);

        if (existing is not null)
        {
            return MapToDto(existing);
        }

        FamilyInvitation invitation = new()
        {
            FamilyGroupId = groupId,
            Email = normalizedEmail,
            InvitedByUserId = userId,
            Token = Guid.NewGuid().ToString("N"),
            ExpiresAt = DateTime.UtcNow.AddDays(14)
        };

        _db.FamilyInvitations.Add(invitation);
        await _db.SaveChangesAsync(cancellationToken);

        return MapToDto(invitation);
    }

    public async Task<bool> RevokeInvitationAsync(Guid invitationId, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();

        FamilyInvitation? invitation = await _db.FamilyInvitations
            .FirstOrDefaultAsync(i => i.Id == invitationId && i.FamilyGroupId == groupId, cancellationToken);

        if (invitation is null)
        {
            return false;
        }

        _db.FamilyInvitations.Remove(invitation);
        await _db.SaveChangesAsync(cancellationToken);
        return true;
    }

    private async Task<FamilyGroup> EnsureGroupExistsAsync(Guid groupId, CancellationToken cancellationToken)
    {
        FamilyGroup? existing = await _db.FamilyGroups
            .Include(g => g.Invitations.OrderByDescending(i => i.CreatedAt))
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);

        if (existing is not null)
        {
            return existing;
        }

        FamilyGroup created = new()
        {
            Id = groupId,
            Name = "Meine Familie",
            CreatedByUserId = _currentUser.UserId ?? Guid.Empty
        };

        _db.FamilyGroups.Add(created);
        await _db.SaveChangesAsync(cancellationToken);
        return created;
    }

    private static FamilyGroupDto MapToDto(FamilyGroup group)
    {
        List<FamilyInvitationDto> invitations = group.Invitations
            .Select(MapToDto)
            .ToList();

        return new FamilyGroupDto(
            group.Id,
            group.Name,
            invitations,
            group.BreakfastTime,
            group.LunchTime,
            group.DinnerTime,
            group.MealPlanCalendarId,
            group.PostalCode);
    }

    private static FamilyInvitationDto MapToDto(FamilyInvitation invitation)
    {
        return new FamilyInvitationDto(
            invitation.Id,
            invitation.Email,
            invitation.Token,
            invitation.IsAccepted,
            invitation.CreatedAt,
            invitation.ExpiresAt);
    }
}
