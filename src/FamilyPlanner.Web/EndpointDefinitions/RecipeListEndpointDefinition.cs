using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für Rezeptlisten und Rezept-Tags.
/// </summary>
public sealed class RecipeListEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/recipe-lists")
            .RequireAuthorization();

        group.MapGet("", GetAllAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
        group.MapPost("{listId:guid}/recipes/{recipeId:guid}", AddRecipeToListAsync);
        group.MapDelete("{listId:guid}/recipes/{recipeId:guid}", RemoveRecipeFromListAsync);
    }

    private static async Task<IResult> GetAllAsync(
        IRecipeListService listSrv,
        CancellationToken cancellationToken)
    {
        var lists = await listSrv.GetAllAsync(cancellationToken);
        return Results.Ok(lists);
    }

    private static async Task<IResult> CreateAsync(
        CreateRecipeListDto dto,
        IRecipeListService listSrv,
        CancellationToken cancellationToken)
    {
        var created = await listSrv.CreateAsync(dto, cancellationToken);
        return Results.Created($"/api/recipe-lists/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateRecipeListDto dto,
        IRecipeListService listSrv,
        CancellationToken cancellationToken)
    {
        var updated = await listSrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        IRecipeListService listSrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await listSrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> AddRecipeToListAsync(
        Guid listId,
        Guid recipeId,
        IRecipeListService listSrv,
        CancellationToken cancellationToken)
    {
        bool ok = await listSrv.AddRecipeToListAsync(listId, recipeId, cancellationToken);
        return ok ? Results.Ok() : Results.NotFound();
    }

    private static async Task<IResult> RemoveRecipeFromListAsync(
        Guid listId,
        Guid recipeId,
        IRecipeListService listSrv,
        CancellationToken cancellationToken)
    {
        bool ok = await listSrv.RemoveRecipeFromListAsync(listId, recipeId, cancellationToken);
        return ok ? Results.NoContent() : Results.NotFound();
    }
}
