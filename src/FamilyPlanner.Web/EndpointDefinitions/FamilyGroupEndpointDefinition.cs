using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

public sealed class FamilyGroupEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/family-group").RequireAuthorization();

        group.MapGet("", (Delegate)GetCurrentGroupAsync);
        group.MapPut("", (Delegate)RenameGroupAsync);
        group.MapPut("meal-settings", (Delegate)UpdateMealSettingsAsync);
        group.MapPost("invitations", (Delegate)CreateInvitationAsync);
        group.MapDelete("invitations/{id:guid}", (Delegate)RevokeInvitationAsync);
    }

    private static async Task<IResult> GetCurrentGroupAsync(IFamilyGroupService groupSrv, CancellationToken ct)
    {
        var result = await groupSrv.GetCurrentGroupAsync(ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> RenameGroupAsync(UpdateFamilyGroupDto dto, IFamilyGroupService groupSrv, CancellationToken ct)
    {
        var result = await groupSrv.RenameGroupAsync(dto.Name, ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> UpdateMealSettingsAsync(UpdateMealSettingsDto dto, IFamilyGroupService groupSrv, CancellationToken ct)
    {
        var result = await groupSrv.UpdateMealSettingsAsync(dto, ct);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }

    private static async Task<IResult> CreateInvitationAsync(CreateFamilyInvitationDto dto, IFamilyGroupService groupSrv, CancellationToken ct)
    {
        var result = await groupSrv.CreateInvitationAsync(dto.Email, ct);
        return Results.Ok(result);
    }

    private static async Task<IResult> RevokeInvitationAsync(Guid id, IFamilyGroupService groupSrv, CancellationToken ct)
    {
        bool deleted = await groupSrv.RevokeInvitationAsync(id, ct);
        return deleted ? Results.NoContent() : Results.NotFound();
    }
}
