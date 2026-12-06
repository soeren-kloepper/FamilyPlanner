using FamilyPlanner.Shared.Hubs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace FamilyPlanner.Web.Hubs;

/// <summary>
/// SignalR-Hub ausschließlich für serverseitige Push-Nachrichten an verbundene Clients.
/// </summary>
[Authorize]
public sealed class NotificationHub : Hub
{
}

/// <summary>
/// Dienst zum Versenden von Push-Nachrichten über den SignalR-Hub.
/// </summary>
public interface IPushNotificationService
{
    Task SendAsync(string title, string message, string category = "info", CancellationToken cancellationToken = default);
}

/// <summary>
/// Implementierung des Push-Benachrichtigungsdienstes über <see cref="IHubContext{NotificationHub}"/>.
/// </summary>
public sealed class PushNotificationService : IPushNotificationService
{
    private readonly IHubContext<NotificationHub> _hubContext;
    private readonly ILogger<PushNotificationService> _logger;

    public PushNotificationService(
        IHubContext<NotificationHub> hubContext,
        ILogger<PushNotificationService> logger)
    {
        _hubContext = hubContext;
        _logger = logger;
    }

    public async Task SendAsync(
        string title,
        string message,
        string category = "info",
        CancellationToken cancellationToken = default)
    {
        try
        {
            PushNotificationDto payload = new(title, message, category, DateTime.UtcNow);
            await _hubContext.Clients.All.SendAsync(
                NotificationHubConstants.ReceiveNotificationMethod,
                payload,
                cancellationToken);
        }
        catch (Exception ex)
        {
            // Nicht-kritische Nebenwirkung: Fehler loggen, aber Hauptprozess nicht abbrechen
            _logger.LogWarning(ex, "Push-Nachricht '{title}' konnte nicht über SignalR gesendet werden.", title);
        }
    }
}
