using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für den Stundenplan.
/// </summary>
public sealed class TimetableEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/timetable")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapGet("member/{familyMemberId:guid}", GetByMemberAsync);
        group.MapGet("{id:guid}", GetByIdAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
    }

    private static async Task<IResult> GetAllAsync(
        ITimetableService timetableSrv,
        CancellationToken cancellationToken)
    {
        var entries = await timetableSrv.GetAllAsync(cancellationToken);
        return Results.Ok(entries);
    }

    private static async Task<IResult> GetByMemberAsync(
        Guid familyMemberId,
        ITimetableService timetableSrv,
        CancellationToken cancellationToken)
    {
        var entries = await timetableSrv.GetByMemberAsync(familyMemberId, cancellationToken);
        return Results.Ok(entries);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        ITimetableService timetableSrv,
        CancellationToken cancellationToken)
    {
        var entry = await timetableSrv.GetByIdAsync(id, cancellationToken);
        return entry is not null ? Results.Ok(entry) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(
        CreateTimetableEntryDto dto,
        ITimetableService timetableSrv,
        CancellationToken cancellationToken)
    {
        var created = await timetableSrv.CreateAsync(dto, cancellationToken);
        return Results.Created($"/api/timetable/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateTimetableEntryDto dto,
        ITimetableService timetableSrv,
        CancellationToken cancellationToken)
    {
        var updated = await timetableSrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        ITimetableService timetableSrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await timetableSrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }
}
