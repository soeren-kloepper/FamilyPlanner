using System.Net.Http.Headers;
using System.Net.Http.Json;
using Blazored.LocalStorage;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Shared.Helpers;
using Microsoft.AspNetCore.Components;

namespace FamilyPlanner.Client.Services;

/// <summary>
/// Verwaltet JWT-Bearer- und Refresh-Tokens im LocalStorage inklusive automatischem Refresh.
/// </summary>
public sealed class ClientAuthService
{
    private const string AccessTokenKey = "fp_access_token";
    private const string RefreshTokenKey = "fp_refresh_token";
    private const string AccessExpiresKey = "fp_access_expires_at";
    private const string RefreshExpiresKey = "fp_refresh_expires_at";

    private readonly ILocalStorageService _localStorage;
    private readonly NavigationManager _navigationManager;
    private readonly HttpClient _rawHttp;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    public event Action? OnAuthStateChanged;

    public ClientAuthService(ILocalStorageService localStorage, NavigationManager navigationManager)
    {
        _localStorage = localStorage;
        _navigationManager = navigationManager;
        _rawHttp = new HttpClient { BaseAddress = new Uri(navigationManager.BaseUri) };
    }

    public async Task<bool> LoginAsync(string email, string password, bool keepLoggedIn)
    {
        var response = await _rawHttp.PostAsJsonAsync("api/auth/login", new LoginRequestDto(email, password, keepLoggedIn));
        if (!response.IsSuccessStatusCode)
        {
            return false;
        }

        AuthTokenResponseDto? tokens = await response.Content.ReadFromJsonAsync<AuthTokenResponseDto>();
        if (tokens is null)
        {
            return false;
        }

        await SaveTokensAsync(tokens);
        OnAuthStateChanged?.Invoke();
        return true;
    }

    public async Task<LoginHintStatusDto> GetLoginHintStatusAsync()
    {
        try
        {
            return await _rawHttp.GetFromJsonAsync<LoginHintStatusDto>("api/auth/login-hint")
                ?? new LoginHintStatusDto(false, false);
        }
        catch
        {
            return new LoginHintStatusDto(false, false);
        }
    }

    public async Task<InvitationInfoDto> GetInvitationInfoAsync(string token)
    {
        return await _rawHttp.GetFromJsonAsync<InvitationInfoDto>($"api/auth/invitation/{Uri.EscapeDataString(token)}")
            ?? new InvitationInfoDto(false);
    }

    public async Task<(bool Success, string? Error)> AcceptInvitationAsync(
        string token,
        string password,
        string? firstName,
        string? lastName)
    {
        var response = await _rawHttp.PostAsJsonAsync(
            "api/auth/accept-invitation",
            new AcceptInvitationRequestDto(token, password, firstName, lastName));

        if (!response.IsSuccessStatusCode)
        {
            string msg = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(msg) ? "Einladung konnte nicht angenommen werden." : msg.Trim('"'));
        }

        AuthTokenResponseDto? tokens = await response.Content.ReadFromJsonAsync<AuthTokenResponseDto>();
        if (tokens is null)
        {
            return (false, "Ungültige Antwort vom Server.");
        }

        await SaveTokensAsync(tokens);
        OnAuthStateChanged?.Invoke();
        return (true, null);
    }

    public async Task<string?> GetValidAccessTokenAsync()
    {
        string? accessToken = await _localStorage.GetItemAsStringAsync(AccessTokenKey);
        string? refreshToken = await _localStorage.GetItemAsStringAsync(RefreshTokenKey);

        if (string.IsNullOrWhiteSpace(accessToken) || string.IsNullOrWhiteSpace(refreshToken))
        {
            return null;
        }

        DateTime? accessExpiresAt = await _localStorage.GetItemAsync<DateTime?>(AccessExpiresKey);
        if (accessExpiresAt.HasValue && accessExpiresAt.Value > DateTime.UtcNow.AddMinutes(1))
        {
            return accessToken;
        }

        return await RefreshTokenInternalAsync(forceRefresh: false);
    }

    public Task<string?> ForceRefreshAsync()
    {
        return RefreshTokenInternalAsync(forceRefresh: true);
    }

    private async Task<string?> RefreshTokenInternalAsync(bool forceRefresh)
    {
        await _refreshLock.WaitAsync();
        try
        {
            // Bei parallelen Aufrufen (z. B. beim Seiten-Neuladen) bereits erneuertes Token direkt weiterverwenden
            if (!forceRefresh)
            {
                string? currentAccessToken = await _localStorage.GetItemAsStringAsync(AccessTokenKey);
                DateTime? currentAccessExpiresAt = await _localStorage.GetItemAsync<DateTime?>(AccessExpiresKey);
                if (!string.IsNullOrWhiteSpace(currentAccessToken) &&
                    currentAccessExpiresAt.HasValue &&
                    currentAccessExpiresAt.Value > DateTime.UtcNow.AddMinutes(1))
                {
                    return currentAccessToken;
                }
            }

            string? refreshToken = await _localStorage.GetItemAsStringAsync(RefreshTokenKey);
            DateTime? refreshExpiresAt = await _localStorage.GetItemAsync<DateTime?>(RefreshExpiresKey);

            if (string.IsNullOrWhiteSpace(refreshToken) ||
                (refreshExpiresAt.HasValue && refreshExpiresAt.Value <= DateTime.UtcNow))
            {
                await ClearTokensInternalAsync();
                return null;
            }

            var response = await _rawHttp.PostAsJsonAsync("api/auth/refresh", new RefreshTokenRequestDto(refreshToken));
            if (!response.IsSuccessStatusCode)
            {
                await ClearTokensInternalAsync();
                return null;
            }

            AuthTokenResponseDto? tokens = await response.Content.ReadFromJsonAsync<AuthTokenResponseDto>();
            if (tokens is null)
            {
                await ClearTokensInternalAsync();
                return null;
            }

            await SaveTokensAsync(tokens);
            return tokens.AccessToken;
        }
        catch
        {
            await ClearTokensInternalAsync();
            return null;
        }
        finally
        {
            _refreshLock.Release();
        }
    }

    public async Task LogoutAsync()
    {
        try
        {
            string? accessToken = await _localStorage.GetItemAsStringAsync(AccessTokenKey);
            if (!string.IsNullOrWhiteSpace(accessToken))
            {
                using HttpRequestMessage req = new(HttpMethod.Post, "api/auth/logout");
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                await _rawHttp.SendAsync(req);
            }
        }
        catch
        {
            // Ignorieren, lokale Tokens werden in jedem Fall gelöscht
        }

        await HandleSessionExpiredAsync(preserveReturnUrl: false);
    }

    public async Task<(bool Success, string? Error)> ChangePasswordAsync(string currentPassword, string newPassword)
    {
        string? accessToken = await GetValidAccessTokenAsync();
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return (false, "Deine Sitzung ist abgelaufen. Bitte melde dich erneut an.");
        }

        using HttpRequestMessage req = new(HttpMethod.Post, "api/auth/change-password")
        {
            Content = JsonContent.Create(new ChangePasswordRequestDto(currentPassword, newPassword))
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response = await _rawHttp.SendAsync(req);
        if (!response.IsSuccessStatusCode)
        {
            string msg = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(msg) ? "Passwort konnte nicht geändert werden." : msg.Trim('"'));
        }

        return (true, null);
    }

    public async Task<(bool Success, string? Error)> ChangeEmailAsync(string currentPassword, string newEmail)
    {
        string? accessToken = await GetValidAccessTokenAsync();
        if (string.IsNullOrWhiteSpace(accessToken))
        {
            return (false, "Deine Sitzung ist abgelaufen. Bitte melde dich erneut an.");
        }

        using HttpRequestMessage req = new(HttpMethod.Post, "api/auth/change-email")
        {
            Content = JsonContent.Create(new ChangeEmailRequestDto(currentPassword, newEmail))
        };
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        HttpResponseMessage response = await _rawHttp.SendAsync(req);
        if (!response.IsSuccessStatusCode)
        {
            string msg = await response.Content.ReadAsStringAsync();
            return (false, string.IsNullOrWhiteSpace(msg) ? "E-Mail-Adresse konnte nicht geändert werden." : msg.Trim('"'));
        }

        AuthTokenResponseDto? tokens = await response.Content.ReadFromJsonAsync<AuthTokenResponseDto>();
        if (tokens is not null)
        {
            await SaveTokensAsync(tokens);
            OnAuthStateChanged?.Invoke();
        }

        return (true, null);
    }

    public async Task HandleSessionExpiredAsync(bool preserveReturnUrl = true)
    {
        await ClearTokensInternalAsync();
        OnAuthStateChanged?.Invoke();

        string currentRelativeUri = _navigationManager.ToBaseRelativePath(_navigationManager.Uri);
        if (!ReturnUrlHelper.IsLoginRoute(currentRelativeUri) &&
            !ReturnUrlHelper.IsInvitationRoute(currentRelativeUri))
        {
            string targetUrl = ReturnUrlHelper.BuildLoginUrl(currentRelativeUri, preserveReturnUrl);
            _navigationManager.NavigateTo(targetUrl, forceLoad: false);
        }
    }

    private async Task SaveTokensAsync(AuthTokenResponseDto tokens)
    {
        await _localStorage.SetItemAsStringAsync(AccessTokenKey, tokens.AccessToken);
        await _localStorage.SetItemAsStringAsync(RefreshTokenKey, tokens.RefreshToken);
        await _localStorage.SetItemAsync(AccessExpiresKey, tokens.AccessTokenExpiresAt);
        await _localStorage.SetItemAsync(RefreshExpiresKey, tokens.RefreshTokenExpiresAt);
    }

    private async Task ClearTokensInternalAsync()
    {
        await _localStorage.RemoveItemAsync(AccessTokenKey);
        await _localStorage.RemoveItemAsync(RefreshTokenKey);
        await _localStorage.RemoveItemAsync(AccessExpiresKey);
        await _localStorage.RemoveItemAsync(RefreshExpiresKey);
    }
}
