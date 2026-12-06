using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

public sealed class ShoppingSettingsEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/shopping-settings").RequireAuthorization();

        group.MapGet("categories", (Delegate)GetCategoriesAsync);
        group.MapPost("categories", (Delegate)CreateCategoryAsync);
        group.MapPut("categories/{id:guid}", (Delegate)UpdateCategoryAsync);
        group.MapDelete("categories/{id:guid}", (Delegate)DeleteCategoryAsync);

        group.MapGet("supermarkets", (Delegate)GetSupermarketsAsync);
        group.MapPost("supermarkets", (Delegate)CreateSupermarketAsync);
        group.MapDelete("supermarkets/{id:guid}", (Delegate)DeleteSupermarketAsync);
        group.MapPut("supermarkets/{id:guid}/order", (Delegate)UpdateSupermarketOrderAsync);
    }

    private static async Task<IResult> GetCategoriesAsync(IShoppingSettingsService srv, CancellationToken ct)
    {
        return Results.Ok(await srv.GetCategoriesAsync(ct));
    }

    private static async Task<IResult> CreateCategoryAsync(CreateShoppingCategoryDto dto, IShoppingSettingsService srv, CancellationToken ct)
    {
        return Results.Ok(await srv.CreateCategoryAsync(dto.Name, ct));
    }

    private static async Task<IResult> UpdateCategoryAsync(Guid id, UpdateShoppingCategoryDto dto, IShoppingSettingsService srv, CancellationToken ct)
    {
        var updated = await srv.UpdateCategoryAsync(id, dto.Name, ct);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }

    private static async Task<IResult> DeleteCategoryAsync(Guid id, IShoppingSettingsService srv, CancellationToken ct)
    {
        bool deleted = await srv.DeleteCategoryAsync(id, ct);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> GetSupermarketsAsync(IShoppingSettingsService srv, CancellationToken ct)
    {
        return Results.Ok(await srv.GetSupermarketsAsync(ct));
    }

    private static async Task<IResult> CreateSupermarketAsync(CreateSupermarketDto dto, IShoppingSettingsService srv, CancellationToken ct)
    {
        return Results.Ok(await srv.CreateSupermarketAsync(dto.Name, ct));
    }

    private static async Task<IResult> DeleteSupermarketAsync(Guid id, IShoppingSettingsService srv, CancellationToken ct)
    {
        bool deleted = await srv.DeleteSupermarketAsync(id, ct);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> UpdateSupermarketOrderAsync(
        Guid id,
        UpdateSupermarketCategoryOrderDto dto,
        IShoppingSettingsService srv,
        CancellationToken ct)
    {
        var updated = await srv.UpdateSupermarketCategoryOrderAsync(id, dto.OrderedCategoryIds, ct);
        return updated is null ? Results.NotFound() : Results.Ok(updated);
    }
}
