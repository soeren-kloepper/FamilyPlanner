using System.Net;
using System.Net.Http.Headers;

namespace FamilyPlanner.Client.Services;

/// <summary>
/// Hängt bei jedem API-Aufruf den aktuellen Bearer-Token an, erneuert ihn automatisch bei Ablauf
/// und meldet den Benutzer ab, wenn auch der Refresh-Token abgelaufen ist.
/// </summary>
public sealed class BearerTokenHandler : DelegatingHandler
{
    private readonly ClientAuthService _authService;

    public BearerTokenHandler(ClientAuthService authService)
    {
        _authService = authService;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        string? path = request.RequestUri?.PathAndQuery;
        if (path is not null &&
            (path.Contains("api/auth/login", StringComparison.OrdinalIgnoreCase) ||
             path.Contains("api/auth/refresh", StringComparison.OrdinalIgnoreCase) ||
             path.Contains("api/auth/invitation", StringComparison.OrdinalIgnoreCase) ||
             path.Contains("api/auth/accept-invitation", StringComparison.OrdinalIgnoreCase)))
        {
            return await base.SendAsync(request, cancellationToken);
        }

        string? token = await _authService.GetValidAccessTokenAsync();
        if (!string.IsNullOrWhiteSpace(token))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken);

        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            string? refreshedToken = await _authService.ForceRefreshAsync();
            if (!string.IsNullOrWhiteSpace(refreshedToken))
            {
                response.Dispose();
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", refreshedToken);
                response = await base.SendAsync(request, cancellationToken);
            }

            if (response.StatusCode == HttpStatusCode.Unauthorized)
            {
                await _authService.HandleSessionExpiredAsync();
            }
        }

        return response;
    }
}
