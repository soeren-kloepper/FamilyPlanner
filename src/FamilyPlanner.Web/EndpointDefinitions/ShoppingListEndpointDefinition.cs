using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Web.Hubs;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für die Einkaufsliste.
/// </summary>
public sealed class ShoppingListEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/shopping-list")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapGet("{id:guid}", GetByIdAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
        group.MapPatch("{id:guid}/purchased", SetPurchasedStatusAsync);
        group.MapPost("clear-purchased", ClearPurchasedItemsAsync);
        group.MapPost("check-offers", CheckOffersAsync);
    }

    private static async Task<IResult> GetAllAsync(
        bool? purchasedFilter,
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        var items = await shoppingListSrv.GetAllAsync(purchasedFilter, cancellationToken);
        return Results.Ok(items);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        var item = await shoppingListSrv.GetByIdAsync(id, cancellationToken);
        return item is not null ? Results.Ok(item) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(
        CreateShoppingListItemDto dto,
        IShoppingListService shoppingListSrv,
        IPushNotificationService pushSrv,
        CancellationToken cancellationToken)
    {
        var created = await shoppingListSrv.CreateAsync(dto, cancellationToken);
        await pushSrv.SendAsync("Einkaufsliste", $"'{created.Name}' wurde hinzugefügt.", "shopping", cancellationToken);
        return Results.Created($"/api/shopping-list/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateShoppingListItemDto dto,
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        var updated = await shoppingListSrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await shoppingListSrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> SetPurchasedStatusAsync(
        Guid id,
        SetPurchasedStatusRequestDto request,
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        var updated = await shoppingListSrv.SetPurchasedStatusAsync(id, request.IsPurchased, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> ClearPurchasedItemsAsync(
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        int removed = await shoppingListSrv.ClearPurchasedItemsAsync(cancellationToken);
        return Results.Ok(removed);
    }

    private static async Task<IResult> CheckOffersAsync(
        IShoppingListService shoppingListSrv,
        CancellationToken cancellationToken)
    {
        var result = await shoppingListSrv.CheckOffersAsync(cancellationToken);
        return Results.Ok(result);
    }
}
