using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für die Vorratskammer.
/// </summary>
public sealed class PantryEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/pantry")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapGet("pending", GetPendingPutAwayAsync);
        group.MapGet("{id:guid}", GetByIdAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapPost("{id:guid}/put-away", PutAwayAsync);
        group.MapPost("put-away-batch", PutAwayBatchAsync);
        group.MapPatch("{id:guid}/adjust-stock", AdjustStockAsync);
        group.MapPatch("{id:guid}/clear-reservation", ClearReservationAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
        group.MapPost("deduct-ingredients", DeductIngredientsAsync);
    }

    private static async Task<IResult> GetAllAsync(
        string? category,
        StorageLocation? location,
        bool? lowStockOnly,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var items = await pantrySrv.GetAllAsync(category, location, lowStockOnly, cancellationToken);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetPendingPutAwayAsync(
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var items = await pantrySrv.GetPendingPutAwayAsync(cancellationToken);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var item = await pantrySrv.GetByIdAsync(id, cancellationToken);
        return item is not null ? Results.Ok(item) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(
        CreatePantryItemDto dto,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var created = await pantrySrv.CreateAsync(dto, cancellationToken);
        return Results.Created($"/api/pantry/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdatePantryItemDto dto,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var updated = await pantrySrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> PutAwayAsync(
        Guid id,
        PutAwayPantryItemDto dto,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var updated = await pantrySrv.PutAwayAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> PutAwayBatchAsync(
        List<PutAwayBatchItemDto> items,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var updated = await pantrySrv.PutAwayBatchAsync(items, cancellationToken);
        return Results.Ok(updated);
    }

    private static async Task<IResult> AdjustStockAsync(
        Guid id,
        AdjustStockRequestDto request,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var updated = await pantrySrv.AdjustStockAsync(id, request.Amount, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> ClearReservationAsync(
        Guid id,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var updated = await pantrySrv.ClearReservationAsync(id, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await pantrySrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> DeductIngredientsAsync(
        DeductIngredientsRequestDto request,
        IPantryService pantrySrv,
        CancellationToken cancellationToken)
    {
        var warnings = await pantrySrv.DeductIngredientsAsync(
            request.Ingredients,
            request.ServingsRatio,
            cancellationToken);
        return Results.Ok(warnings);
    }
}
