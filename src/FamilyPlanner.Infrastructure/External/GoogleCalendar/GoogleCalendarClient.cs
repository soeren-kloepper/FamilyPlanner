using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Application.DTOs;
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

    public async Task<(string? AccessToken, DateTime? ExpiresAt)> RefreshAccessTokenAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken) ||
            string.IsNullOrWhiteSpace(_config.ClientId) ||
            string.IsNullOrWhiteSpace(_config.ClientSecret))
        {
            return (null, null);
        }

        try
        {
            FormUrlEncodedContent form = new(
            [
                new KeyValuePair<string, string>("client_id", _config.ClientId),
                new KeyValuePair<string, string>("client_secret", _config.ClientSecret),
                new KeyValuePair<string, string>("refresh_token", refreshToken),
                new KeyValuePair<string, string>("grant_type", "refresh_token")
            ]);

            using HttpResponseMessage response = await _httpClient.PostAsync("https://oauth2.googleapis.com/token", form, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google Token-Refresh fehlgeschlagen: Statuscode {StatusCode}.", response.StatusCode);
                return (null, null);
            }

            JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            string? accessToken = json.TryGetProperty("access_token", out var atProp) ? atProp.GetString() : null;
            int expiresIn = json.TryGetProperty("expires_in", out var expProp) ? expProp.GetInt32() : 3600;

            return (accessToken, DateTime.UtcNow.AddSeconds(expiresIn - 60));
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Aktualisieren des Google Access Tokens.");
            return (null, null);
        }
    }

    public async Task<List<GoogleCalendarListItemDto>> ListUserCalendarsAsync(
        string accessToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return [];
        }

        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, "https://www.googleapis.com/calendar/v3/users/me/calendarList");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google CalendarList antwortete mit Statuscode {StatusCode}.", response.StatusCode);
                return [];
            }

            JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            List<GoogleCalendarListItemDto> calendars = [];

            if (json.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in items.EnumerateArray())
                {
                    string id = item.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
                    if (string.IsNullOrWhiteSpace(id))
                    {
                        continue;
                    }

                    string summary = item.TryGetProperty("summaryOverride", out var soProp) && !string.IsNullOrWhiteSpace(soProp.GetString())
                        ? soProp.GetString()!
                        : (item.TryGetProperty("summary", out var sumProp) ? sumProp.GetString() ?? id : id);

                    string color = item.TryGetProperty("backgroundColor", out var colProp)
                        ? colProp.GetString() ?? "#4CAF50"
                        : "#4CAF50";

                    bool isPrimary = item.TryGetProperty("primary", out var priProp) && priProp.ValueKind == JsonValueKind.True;
                    string accessRole = item.TryGetProperty("accessRole", out var roleProp) ? roleProp.GetString() ?? "reader" : "reader";
                    bool isReadOnly = accessRole is not ("owner" or "writer");

                    calendars.Add(new GoogleCalendarListItemDto(id, summary, color, isPrimary, isReadOnly, false));
                }
            }

            return calendars;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Abrufen der Google Kalenderliste.");
            return [];
        }
    }

    public async Task<List<CalendarEvent>> FetchEventsAsync(
        string calendarId,
        DateTime from,
        DateTime to,
        string? accessToken = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Termine werden von Google Kalender '{CalendarId}' abgerufen (Bereich: {From:dd.MM.yyyy} bis {To:dd.MM.yyyy}).",
            calendarId, from, to);

        bool hasOAuth = !string.IsNullOrWhiteSpace(accessToken);
        bool hasApiKey = !_config.EnableSimulation && !string.IsNullOrWhiteSpace(_config.ApiKey);

        if (!hasOAuth && !hasApiKey)
        {
            _logger.LogInformation("Keine Google-Zugangsdaten aktiv. Simulation für '{CalendarId}'.", calendarId);
            return [];
        }

        try
        {
            string url = $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events" +
                         $"?timeMin={from.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}" +
                         $"&timeMax={to.ToUniversalTime():yyyy-MM-ddTHH:mm:ssZ}" +
                         $"&singleEvents=true&orderBy=startTime&maxResults=250";

            if (!hasOAuth)
            {
                url += $"&key={Uri.EscapeDataString(_config.ApiKey)}";
            }

            using HttpRequestMessage request = new(HttpMethod.Get, url);
            if (hasOAuth)
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            }

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Google Kalender API antwortete mit Statuscode {StatusCode} für '{CalendarId}'.", response.StatusCode, calendarId);
                return [];
            }

            JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
            List<CalendarEvent> events = [];

            if (json.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in items.EnumerateArray())
                {
                    if (item.TryGetProperty("status", out var statusProp) && statusProp.GetString() == "cancelled")
                    {
                        continue;
                    }

                    string id = item.GetProperty("id").GetString() ?? Guid.NewGuid().ToString();
                    string summary = item.TryGetProperty("summary", out var sum) ? sum.GetString() ?? "Termin" : "Termin";
                    string desc = item.TryGetProperty("description", out var d) ? d.GetString() ?? "" : "";
                    string loc = item.TryGetProperty("location", out var l) ? l.GetString() ?? "" : "";
                    string? colorId = item.TryGetProperty("colorId", out var cId) ? cId.GetString() : null;
                    string? colorHex = MapGoogleEventColorIdToHex(colorId);

                    DateTime start = DateTime.UtcNow;
                    bool isAllDay = false;
                    if (item.TryGetProperty("start", out var startProp))
                    {
                        if (startProp.TryGetProperty("dateTime", out var dt))
                        {
                            start = dt.GetDateTime().ToLocalTime();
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
                            end = dt.GetDateTime().ToLocalTime();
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
                        ColorHex = colorHex,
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
        string? accessToken = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Termin '{Title}' wird zu Google Kalender '{CalendarId}' übertragen.",
            calendarEvent.Title, calendarId);

        bool hasOAuth = !string.IsNullOrWhiteSpace(accessToken);
        if (!hasOAuth)
        {
            return null;
        }

        try
        {
            object startObj = calendarEvent.IsAllDay
                ? new { date = calendarEvent.StartTime.ToString("yyyy-MM-dd") }
                : new { dateTime = calendarEvent.StartTime.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ") };

            object endObj = calendarEvent.IsAllDay
                ? new { date = (calendarEvent.EndTime.Date <= calendarEvent.StartTime.Date ? calendarEvent.StartTime.Date.AddDays(1) : calendarEvent.EndTime.Date).ToString("yyyy-MM-dd") }
                : new { dateTime = calendarEvent.EndTime.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ") };

            var payload = new
            {
                summary = calendarEvent.Title,
                description = calendarEvent.Description,
                location = calendarEvent.Location,
                start = startObj,
                end = endObj
            };

            bool isUpdate = !string.IsNullOrWhiteSpace(calendarEvent.GoogleEventId);
            string url = isUpdate
                ? $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events/{Uri.EscapeDataString(calendarEvent.GoogleEventId!)}"
                : $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events";

            using HttpRequestMessage request = new(isUpdate ? HttpMethod.Patch : HttpMethod.Post, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                JsonElement json = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
                return json.GetProperty("id").GetString();
            }

            _logger.LogWarning("Fehler beim Übertragen des Termins an Google Kalender: Statuscode {Status}", response.StatusCode);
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
        string? accessToken = null,
        CancellationToken cancellationToken = default)
    {
        _logger.LogInformation("Termin {GoogleEventId} wird aus Google Kalender '{CalendarId}' gelöscht.",
            googleEventId, calendarId);

        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return false;
        }

        try
        {
            string url = $"https://www.googleapis.com/calendar/v3/calendars/{Uri.EscapeDataString(calendarId)}/events/{Uri.EscapeDataString(googleEventId)}";
            using HttpRequestMessage request = new(HttpMethod.Delete, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            using HttpResponseMessage response = await _httpClient.SendAsync(request, cancellationToken);
            return response.IsSuccessStatusCode;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler beim Löschen des Termins {GoogleEventId} in Google Kalender.", googleEventId);
            return false;
        }
    }

    private static string? MapGoogleEventColorIdToHex(string? colorId)
    {
        return colorId switch
        {
            "1" => "#a4bdfc",  // Lavendel
            "2" => "#7ae7bf",  // Salbei
            "3" => "#dbadff",  // Traube
            "4" => "#ff887c",  // Flamingo
            "5" => "#fbd75b",  // Banane (Gelb)
            "6" => "#ffb878",  // Mandarine (Orange)
            "7" => "#46d6db",  // Pfau (Türkis)
            "8" => "#e1e1e1",  // Graphit (Grau)
            "9" => "#5484ed",  // Blaubeere (Blau)
            "10" => "#51b749", // Basilikum (Grün)
            "11" => "#dc2127", // Tomate (Rot)
            _ => null
        };
    }
}
