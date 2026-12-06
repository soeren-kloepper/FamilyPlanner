namespace FamilyPlanner.Shared.Hubs;

/// <summary>
/// Gemeinsame Konstanten und DTOs für den SignalR-Push-Hub.
/// </summary>
public static class NotificationHubConstants
{
    public const string HubRoute = "/hubs/notifications";
    public const string ReceiveNotificationMethod = "ReceiveNotification";
}

/// <summary>
/// Push-Nachricht, die vom Server über SignalR an verbundene Clients gesendet wird.
/// </summary>
public sealed record PushNotificationDto(
    string Title,
    string Message,
    string Category,
    DateTime TimestampUtc
);
