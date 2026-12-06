using System.Net.Http.Json;
using System.Security.Claims;
using FamilyPlanner.Application.DTOs;
using Microsoft.AspNetCore.Components.Authorization;

namespace FamilyPlanner.Client.Services;

/// <summary>
/// Authentifizierungs-Provider für den WebAssembly-Client, der den Anmeldestatus über den REST-Endpunkt abruft.
/// </summary>
public sealed class CookieAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly HttpClient _http;

    public CookieAuthenticationStateProvider(HttpClient http)
    {
        _http = http;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            var user = await _http.GetFromJsonAsync<AuthUserDto>("api/auth/me");
            if (user is null || !user.IsAuthenticated)
            {
                return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
            }

            List<Claim> claims = [];
            if (!string.IsNullOrWhiteSpace(user.UserId))
            {
                claims.Add(new Claim(ClaimTypes.NameIdentifier, user.UserId));
            }

            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                claims.Add(new Claim(ClaimTypes.Email, user.Email));
            }

            if (!string.IsNullOrWhiteSpace(user.Name))
            {
                claims.Add(new Claim(ClaimTypes.Name, user.Name));
            }

            if (!string.IsNullOrWhiteSpace(user.Role))
            {
                claims.Add(new Claim(ClaimTypes.Role, user.Role));
            }

            if (!string.IsNullOrWhiteSpace(user.FamilyMemberId))
            {
                claims.Add(new Claim("FamilyMemberId", user.FamilyMemberId));
            }

            ClaimsIdentity identity = new(claims, "CookieAuth");
            return new AuthenticationState(new ClaimsPrincipal(identity));
        }
        catch
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }

    public void NotifyAuthenticationStateChanged()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }
}
