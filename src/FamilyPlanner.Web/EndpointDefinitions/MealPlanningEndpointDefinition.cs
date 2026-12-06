using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Web.Hubs;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für die Essensplanung.
/// </summary>
public sealed class MealPlanningEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/meal-plans")
            .RequireAuthorization();

        group.MapGet("week", GetPlanForWeekAsync);
        group.MapPost("week/ensure", GetOrCreatePlanForWeekAsync);
        group.MapGet("recent", GetRecentPlansAsync);
        group.MapPost("generate", GenerateWeeklyPlanAsync);
        group.MapPost("{mealPlanId:guid}/items", AddPlanItemAsync);
        group.MapPut("{mealPlanId:guid}/participation", SetDayParticipationAsync);
        group.MapPatch("items/{itemId:guid}/move", MovePlanItemAsync);
        group.MapDelete("items/{itemId:guid}", RemovePlanItemAsync);
        group.MapPost("items/{itemId:guid}/cook", CookMealPlanItemAsync);
        group.MapGet("{mealPlanId:guid}/shopping-preview", GetShoppingPreviewAsync);
        group.MapPost("{mealPlanId:guid}/add-missing-to-shopping-list", AddMissingToShoppingListAsync);
    }

    private static async Task<IResult> GetPlanForWeekAsync(
        int year,
        int calendarWeek,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var plan = await mealPlanSrv.GetPlanForWeekAsync(year, calendarWeek, cancellationToken);
        return plan is not null ? Results.Ok(plan) : Results.NotFound();
    }

    private static async Task<IResult> GetOrCreatePlanForWeekAsync(
        EnsureMealPlanWeekDto dto,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var plan = await mealPlanSrv.GetOrCreatePlanForWeekAsync(dto.Year, dto.CalendarWeek, cancellationToken);
        return Results.Ok(plan);
    }

    private static async Task<IResult> GetRecentPlansAsync(
        IMealPlanningService mealPlanSrv,
        int count = 4,
        CancellationToken cancellationToken = default)
    {
        var plans = await mealPlanSrv.GetRecentPlansAsync(count, cancellationToken);
        return Results.Ok(plans);
    }

    private static async Task<IResult> GenerateWeeklyPlanAsync(
        GenerateMealPlanRequestDto request,
        IMealPlanningService mealPlanSrv,
        IPushNotificationService pushSrv,
        CancellationToken cancellationToken)
    {
        var plan = await mealPlanSrv.GenerateWeeklyPlanAsync(request, cancellationToken);
        await pushSrv.SendAsync("Essensplan", $"Wochenplan für KW {plan.CalendarWeek}/{plan.Year} erstellt.", "mealplan", cancellationToken);
        return Results.Ok(plan);
    }

    private static async Task<IResult> AddPlanItemAsync(
        Guid mealPlanId,
        AddMealPlanItemDto dto,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var item = await mealPlanSrv.AddPlanItemAsync(mealPlanId, dto, cancellationToken);
        return Results.Ok(item);
    }

    private static async Task<IResult> SetDayParticipationAsync(
        Guid mealPlanId,
        SetMealPlanDayParticipationDto dto,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var plan = await mealPlanSrv.SetDayParticipationAsync(mealPlanId, dto, cancellationToken);
        return plan is not null ? Results.Ok(plan) : Results.NotFound();
    }

    private static async Task<IResult> MovePlanItemAsync(
        Guid itemId,
        MoveMealPlanItemDto dto,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var item = await mealPlanSrv.MovePlanItemAsync(itemId, dto, cancellationToken);
        return item is not null ? Results.Ok(item) : Results.NotFound();
    }

    private static async Task<IResult> RemovePlanItemAsync(
        Guid itemId,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        bool removed = await mealPlanSrv.RemovePlanItemAsync(itemId, cancellationToken);
        return removed ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> CookMealPlanItemAsync(
        Guid itemId,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var result = await mealPlanSrv.CookMealPlanItemAsync(itemId, cancellationToken);
        return Results.Ok(result);
    }

    private static async Task<IResult> GetShoppingPreviewAsync(
        Guid mealPlanId,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        var preview = await mealPlanSrv.GetShoppingPreviewAsync(mealPlanId, cancellationToken);
        return Results.Ok(preview);
    }

    private static async Task<IResult> AddMissingToShoppingListAsync(
        Guid mealPlanId,
        AddMealPlanToShoppingListRequestDto? request,
        IMealPlanningService mealPlanSrv,
        CancellationToken cancellationToken)
    {
        int addedCount = await mealPlanSrv.AddMissingToShoppingListAsync(mealPlanId, request, cancellationToken);
        return Results.Ok(addedCount);
    }
}
