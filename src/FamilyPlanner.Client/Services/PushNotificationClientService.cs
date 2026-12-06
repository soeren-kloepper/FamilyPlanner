using FamilyPlanner.Shared.Hubs;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.SignalR.Client;

namespace FamilyPlanner.Client.Services;

/// <summary>
/// SignalR-Client ausschließlich für den Empfang von serverseitigen Push-Nachrichten.
/// </summary>
public sealed class PushNotificationClientService : IAsyncDisposable
{
    private readonly NavigationManager _navigationManager;
    private readonly ClientAuthService _authService;
    private HubConnection? _hubConnection;

    public event Action<PushNotificationDto>? OnNotificationReceived;

    public PushNotificationClientService(NavigationManager navigationManager, ClientAuthService authService)
    {
        _navigationManager = navigationManager;
        _authService = authService;
    }

    public async Task StartAsync()
    {
        if (_hubConnection is not null)
        {
            return;
        }

        _hubConnection = new HubConnectionBuilder()
            .WithUrl(_navigationManager.ToAbsoluteUri(NotificationHubConstants.HubRoute), options =>
            {
                options.AccessTokenProvider = () => _authService.GetValidAccessTokenAsync();
            })
            .WithAutomaticReconnect()
            .Build();

        _hubConnection.On<PushNotificationDto>(
            NotificationHubConstants.ReceiveNotificationMethod,
            notification => OnNotificationReceived?.Invoke(notification));

        try
        {
            await _hubConnection.StartAsync();
        }
        catch
        {
            // Nicht-kritisch: Verbindung wird bei Bedarf automatisch neu aufgebaut
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_hubConnection is not null)
        {
            await _hubConnection.DisposeAsync();
            _hubConnection = null;
        }
    }
}
