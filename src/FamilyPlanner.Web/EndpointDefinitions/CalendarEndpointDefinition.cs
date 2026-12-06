using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Web.Hubs;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// REST-Endpunkte für den Familienkalender und Google-Kalender-Verknüpfungen.
/// </summary>
public sealed class CalendarEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        var group = app.MapGroup("api/calendar")
            .RequireAuthorization();

        group.MapGet("", GetEventsAsync);
        group.MapGet("{id:guid}", GetByIdAsync);
        group.MapPost("", CreateAsync);
        group.MapPut("{id:guid}", UpdateAsync);
        group.MapDelete("{id:guid}", DeleteAsync);
        group.MapPost("sync", SyncWithGoogleCalendarAsync);

        group.MapGet("linked", GetLinkedCalendarsAsync);
        group.MapGet("google-available", GetAvailableGoogleCalendarsAsync);
        group.MapPost("linked", LinkGoogleCalendarAsync);
        group.MapPatch("linked/{id:guid}", ToggleLinkedCalendarAsync);
        group.MapDelete("linked/{id:guid}", UnlinkGoogleCalendarAsync);
    }

    private static async Task<IResult> GetEventsAsync(
        DateTime? from,
        DateTime? to,
        Guid? familyMemberId,
        ICalendarService calendarSrv,
        CancellationToken cancellationToken)
    {
        var events = await calendarSrv.GetEventsAsync(from, to, familyMemberId, cancellationToken);
        return Results.Ok(events);
    }

    private static async Task<IResult> GetByIdAsync(
        Guid id,
        ICalendarService calendarSrv,
        CancellationToken cancellationToken)
    {
        var ev = await calendarSrv.GetByIdAsync(id, cancellationToken);
        return ev is not null ? Results.Ok(ev) : Results.NotFound();
    }

    private static async Task<IResult> CreateAsync(
        CreateCalendarEventDto dto,
        ICalendarService calendarSrv,
        IPushNotificationService pushSrv,
        CancellationToken cancellationToken)
    {
        var created = await calendarSrv.CreateAsync(dto, cancellationToken);
        await pushSrv.SendAsync("Neuer Termin", $"Termin '{created.Title}' wurde erstellt.", "calendar", cancellationToken);
        return Results.Created($"/api/calendar/{created.Id}", created);
    }

    private static async Task<IResult> UpdateAsync(
        Guid id,
        UpdateCalendarEventDto dto,
        ICalendarService calendarSrv,
        CancellationToken cancellationToken)
    {
        var updated = await calendarSrv.UpdateAsync(id, dto, cancellationToken);
        return updated is not null ? Results.Ok(updated) : Results.NotFound();
    }

    private static async Task<IResult> DeleteAsync(
        Guid id,
        ICalendarService calendarSrv,
        CancellationToken cancellationToken)
    {
        bool deleted = await calendarSrv.DeleteAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> SyncWithGoogleCalendarAsync(
        Guid? familyMemberId,
        DateTime? from,
        DateTime? to,
        ICalendarService calendarSrv,
        CancellationToken cancellationToken)
    {
        int count = await calendarSrv.SyncWithGoogleCalendarAsync(familyMemberId, from, to, cancellationToken);
        return Results.Ok(count);
    }

    private static async Task<IResult> GetLinkedCalendarsAsync(ICalendarService calendarSrv, CancellationToken cancellationToken)
    {
        return Results.Ok(await calendarSrv.GetLinkedCalendarsAsync(cancellationToken));
    }

    private static async Task<IResult> GetAvailableGoogleCalendarsAsync(ICalendarService calendarSrv, CancellationToken cancellationToken)
    {
        return Results.Ok(await calendarSrv.GetAvailableGoogleCalendarsAsync(cancellationToken));
    }

    private static async Task<IResult> LinkGoogleCalendarAsync(LinkGoogleCalendarDto dto, ICalendarService calendarSrv, CancellationToken cancellationToken)
    {
        var linked = await calendarSrv.LinkGoogleCalendarAsync(dto, cancellationToken);
        return Results.Ok(linked);
    }

    private static async Task<IResult> ToggleLinkedCalendarAsync(Guid id, bool isEnabled, ICalendarService calendarSrv, CancellationToken cancellationToken)
    {
        bool updated = await calendarSrv.ToggleLinkedCalendarAsync(id, isEnabled, cancellationToken);
        return updated ? Results.NoContent() : Results.NotFound();
    }

    private static async Task<IResult> UnlinkGoogleCalendarAsync(Guid id, ICalendarService calendarSrv, CancellationToken cancellationToken)
    {
        bool deleted = await calendarSrv.UnlinkGoogleCalendarAsync(id, cancellationToken);
        return deleted ? Results.NoContent() : Results.NotFound();
    }
}
