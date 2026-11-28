using System.Net.Http.Json;
using System.Text.Json;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FamilyPlanner.Infrastructure.External.GoogleCalendar;

public sealed class GoogleCalendarClient : IGoogleCalendarClient
{
    private readonly HttpClient _httpClient;
    private readonly GoogleCalendarConfig _config;
    private readonly ILogger<GoogleCalendarClient> _logger;

    public GoogleCalendarClient(
        HttpClient httpClient,
        IOptions<GoogleCalendarConfig> config,
        ILogger<GoogleCalendarClient> logger)
    {
        _httpClient = httpClient;
        _config = config.Value;
        _logger = logger;
    }

    public async Task<List<CalendarEvent>> FetchEventsAsync(
        string calendarId,
        DateTime from,
        DateTime to,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Termine werden von Google Kalender '{CalendarId}' abgerufen (Bereich: {From:dd.MM.yyyy} bis {To:dd.MM.yyyy}).",
            calendarId, from, to);

        // Falls keine API-Keys hinterlegt sind oder Simulationsmodus aktiv ist:
        if (_config.EnableSimulation || string.IsNullOrWhiteSpace(_config.ApiKey))
        {
            _logger.LogInformation("Google Kalender Simulation ist aktiv für Kalender '{CalendarId}'.", calendarId);

            return [
                new CalendarEvent
                {
                    Title = "Google Kalender: Familienausflug am Wochenende",
                    Description = "Automatisch synchronisierter Termin aus Google Kalender.",
                    Location = "Naturpark",
                    StartTime = DateTime.UtcNow.Date.AddDays(2).AddHours(10),
                    EndTime = DateTime.UtcNow.Date.AddDays(2).AddHours(16),
                    IsAllDay = false,
                    GoogleEventId = $"gcal_sim_{calendarId}_{DateTime.UtcNow.Ticks}",
                    SyncStatus = GoogleSyncStatus.Synced,
                    LastSyncedAt = DateTime.UtcNow
                }
            ];
        }

        try
        {
            string url = $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events" +
                         $"?timeMin={from:yyyy-MM-ddTHH:mm:ssZ}&timeMax={to:yyyy-MM-ddTHH:mm:ssZ}&key={_config.ApiKey}";

            var response = await _httpClient.GetAsync(url, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google Kalender API antwortete mit Statuscode {StatusCode}.", response.StatusCode);
                return [];
            }

            var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            List<CalendarEvent> events = [];

            if (json.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in items.EnumerateArray())
                {
                    string id = item.GetProperty("id").GetString() ?? Guid.NewGuid().ToString();
                    string summary = item.TryGetProperty("summary", out var sum) ? sum.GetString() ?? "Termin" : "Termin";
                    string desc = item.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
                    string loc = item.TryGetProperty("location", out var l) ? l.GetString() ?? "" : "";

                    DateTime start = DateTime.UtcNow;
                    bool isAllDay = false;
                    if (item.TryGetProperty("start", out var startProp))
                    {
                        if (startProp.TryGetProperty("dateTime", out var dt))
                        {
                            start = dt.GetDateTime();
                        }
                        else if (startProp.TryGetProperty("date", out var dOnly))
                        {
                            start = DateTime.Parse(dOnly.GetString() ?? DateTime.UtcNow.ToString("yyyy-MM-dd"));
                            isAllDay = true;
                        }
                    }

                    DateTime end = start.AddHours(1);
                    if (item.TryGetProperty("end", out var endProp))
                    {
                        if (endProp.TryGetProperty("dateTime", out var dt))
                        {
                            end = dt.GetDateTime();
                        }
                        else if (endProp.TryGetProperty("date", out var dOnly))
                        {
                            end = DateTime.Parse(dOnly.GetString() ?? start.ToString("yyyy-MM-dd"));
                        }
                    }

                    events.Add(new CalendarEvent
                    {
                        Title = summary,
                        Description = desc,
                        Location = loc,
                        StartTime = start,
                        EndTime = end,
                        IsAllDay = isAllDay,
                        GoogleEventId = id,
                        SyncStatus = GoogleSyncStatus.Synced,
                        LastSyncedAt = DateTime.UtcNow
                    });
                }
            }

            return events;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Abrufen der Google Kalender Events für {CalendarId}.", calendarId);
            return [];
        }
    }

    public async Task<string?> PushEventAsync(
        string calendarId,
        CalendarEvent calendarEvent,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Termin '{Title}' wird zu Google Kalender '{CalendarId}' übertragen.",
            calendarEvent.Title, calendarId);

        if (_config.EnableSimulation || string.IsNullOrWhiteSpace(_config.ApiKey))
        {
            string simulatedId = calendarEvent.GoogleEventId ?? $"gcal_sim_{Guid.NewGuid():N}";
            _logger.LogInformation("Termin '{Title}' in Google Kalender simuliert (ID: {SimId}).", calendarEvent.Title, simulatedId);
            return await Task.FromResult(simulatedId);
        }

        try
        {
            object startObj = calendarEvent.IsAllDay
                ? new { date = calendarEvent.StartTime.ToString("yyyy-MM-dd") }
                : new { dateTime = calendarEvent.StartTime.ToString("yyyy-MM-ddTHH:mm:ssZ") };

            object endObj = calendarEvent.IsAllDay
                ? new { date = calendarEvent.EndTime.ToString("yyyy-MM-dd") }
                : new { dateTime = calendarEvent.EndTime.ToString("yyyy-MM-ddTHH:mm:ssZ") };

            var payload = new
            {
                summary = calendarEvent.Title,
                description = calendarEvent.Description,
                location = calendarEvent.Location,
                start = startObj,
                end = endObj
            };

            string url = $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events?key={_config.ApiKey}";
            var response = await _httpClient.PostAsJsonAsync(url, payload, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                var json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                return json.GetProperty("id").GetString();
            }

            _logger.LogWarning("Fehler beim Erstellen des Termins in Google Kalender: Statuscode {Status}", response.StatusCode);
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Senden des Termins zu Google Kalender.");
            return null;
        }
    }

    public async Task<bool> DeleteEventAsync(
        string calendarId,
        string googleEventId,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Termin {GoogleEventId} wird aus Google Kalender '{CalendarId}' gelöscht.",
            googleEventId, calendarId);

        if (_config.EnableSimulation || string.IsNullOrWhiteSpace(_config.ApiKey))
        {
            return await Task.FromResult(true);
        }

        try
        {
            string url = $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events/{googleEventId}?key={_config.ApiKey}";
            var response = await _httpClient.DeleteAsync(url, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Löschen des Termins {GoogleEventId} in Google Kalender.", googleEventId);
            return false;
        }
    }
}
