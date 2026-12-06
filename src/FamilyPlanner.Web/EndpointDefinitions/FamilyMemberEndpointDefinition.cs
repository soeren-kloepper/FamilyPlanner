using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für Familienmitglieder.
/// </summary>
public sealed class FamilyMemberEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/family-members")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapGet("{id:guid}", GetByIdAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
    }

    private static async Task<IResult> GetAllAsync(
        IFamilyMemberService memberSrv,
        bool activeOnly = true,
        CancellationToken cancellationToken = default)
    {
        var members = await memberSrv.GetAllAsync(activeOnly, cancellationToken);
        return Results.Ok(members);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        IFamilyMemberService memberSrv,
        CancellationToken cancellationToken)
    {
        var member = await memberSrv.GetByIdAsync(id, cancellationToken);
        return member is not null ? Results.Ok(member) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(
        CreateFamilyMemberDto dto,
        IFamilyMemberService memberSrv,
        CancellationToken cancellationToken)
    {
        var created = await memberSrv.CreateAsync(dto, cancellationToken);
        return Results.Created($"/api/family-members/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateFamilyMemberDto dto,
        IFamilyMemberService memberSrv,
        CancellationToken cancellationToken)
    {
        var updated = await memberSrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IFamilyMemberService memberSrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await memberSrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }
}
