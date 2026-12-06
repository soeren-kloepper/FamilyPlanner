using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

public sealed class UnitEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/units")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapPost("ensure", EnsureUnitAsync);
    }

    private static async Task<IResult> GetAllAsync(
        IUnitService unitService,
        CancellationToken cancellationToken)
    {
        var units = await unitService.GetAllAsync(cancellationToken);
        return Results.Ok(units);
    }

    private static async Task<IResult> EnsureUnitAsync(
        EnsureMeasurementUnitDto dto,
        IUnitService unitService,
        CancellationToken cancellationToken)
    {
        var unit = await unitService.EnsureUnitAsync(dto.Name, cancellationToken);
        return Results.Ok(unit);
    }
}
