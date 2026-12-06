using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Shared.Helpers;
using Microsoft.EntityFrameworkCore;

namespace FamilyPlanner.Application.Services;

public sealed class UnitService : IUnitService
{
    private static readonly string[] DefaultUnitNames =
    [
        "Stk", "g", "kg", "ml", "l", "EL", "TL", "geh. TL", "gestr. EL",
        "Prise", "Msp.", "Bund", "Packung", "Päckchen", "Dose", "Becher", "Glas",
        "Flasche", "Sack", "Würfel", "Scheibe", "Zehe", "Blatt", "Tasse"
    ];

    private readonly IAppDbContext _db;
    private readonly ICurrentUserContext _currentUser;

    public UnitService(IAppDbContext db, ICurrentUserContext currentUser)
    {
        _db = db;
        _currentUser = currentUser;
    }

    public async Task<List<MeasurementUnitDto>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        await EnsureDefaultsSeededAsync(groupId, cancellationToken);

        var units = await _db.MeasurementUnits
            .AsNoTracking()
            .Where(u => u.FamilyGroupId == groupId)
            .OrderBy(u => u.SortOrder)
            .ThenBy(u => u.Name)
            .ToListAsync(cancellationToken);

        return units.Select(u => new MeasurementUnitDto(u.Id, u.Name, u.SortOrder)).ToList();
    }

    public async Task<MeasurementUnitDto> EnsureUnitAsync(string name, CancellationToken cancellationToken = default)
    {
        Guid groupId = _currentUser.GetRequiredFamilyGroupId();
        await EnsureDefaultsSeededAsync(groupId, cancellationToken);

        string trimmed = UnitConverter.ToCanonicalSingular(name);
        if (trimmed.Length > 50)
        {
            trimmed = trimmed[..50];
        }

        string normalizedLower = trimmed.ToLowerInvariant();
        var existing = await _db.MeasurementUnits
            .FirstOrDefaultAsync(
                u => u.FamilyGroupId == groupId && u.Name.ToLower() == normalizedLower,
                cancellationToken);

        if (existing is not null)
        {
            return new MeasurementUnitDto(existing.Id, existing.Name, existing.SortOrder);
        }

        int maxSort = await _db.MeasurementUnits
            .Where(u => u.FamilyGroupId == groupId)
            .Select(u => (int?)u.SortOrder)
            .MaxAsync(cancellationToken) ?? 0;

        MeasurementUnit created = new()
        {
            FamilyGroupId = groupId,
            Name = trimmed,
            SortOrder = maxSort + 1
        };

        _db.MeasurementUnits.Add(created);
        await _db.SaveChangesAsync(cancellationToken);

        return new MeasurementUnitDto(created.Id, created.Name, created.SortOrder);
    }

    private async Task EnsureDefaultsSeededAsync(Guid groupId, CancellationToken cancellationToken)
    {
        bool hasAny = await _db.MeasurementUnits.AnyAsync(u => u.FamilyGroupId == groupId, cancellationToken);
        if (hasAny)
        {
            return;
        }

        for (int i = 0; i < DefaultUnitNames.Length; i++)
        {
            _db.MeasurementUnits.Add(new MeasurementUnit
            {
                FamilyGroupId = groupId,
                Name = DefaultUnitNames[i],
                SortOrder = i + 1
            });
        }

        await _db.SaveChangesAsync(cancellationToken);
    }
}
