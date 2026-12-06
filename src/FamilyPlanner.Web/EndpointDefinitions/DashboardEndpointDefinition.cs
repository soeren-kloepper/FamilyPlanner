using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für das Dashboard.
/// </summary>
public sealed class DashboardEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/dashboard")
            .RequireAuthorization();

        group.MapGet("summary", GetSummaryAsync);
    }

    private static async Task<IResult> GetSummaryAsync(
        IDashboardService dashboardSrv,
        CancellationToken cancellationToken)
    {
        var summary = await dashboardSrv.GetSummaryAsync(cancellationToken);
        return Results.Ok(summary);
    }
}
