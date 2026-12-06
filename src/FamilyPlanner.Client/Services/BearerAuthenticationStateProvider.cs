using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Components.Authorization;

namespace FamilyPlanner.Client.Services;

/// <summary>
/// Authentifizierungs-Provider für den WebAssembly-Client auf Basis von JWT-Bearer-Tokens.
/// </summary>
public sealed class BearerAuthenticationStateProvider : AuthenticationStateProvider
{
    private readonly ClientAuthService _authService;

    public BearerAuthenticationStateProvider(ClientAuthService authService)
    {
        _authService = authService;
        _authService.OnAuthStateChanged += NotifyStateChanged;
    }

    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            string? token = await _authService.GetValidAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
            }

            List<Claim> claims = ParseClaimsFromJwt(token);
            if (claims.Count == 0)
            {
                return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
            }

            ClaimsIdentity identity = new(claims, "Bearer");
            return new AuthenticationState(new ClaimsPrincipal(identity));
        }
        catch
        {
            return new AuthenticationState(new ClaimsPrincipal(new ClaimsIdentity()));
        }
    }

    private static List<Claim> ParseClaimsFromJwt(string jwt)
    {
        List<Claim> claims = [];
        string[] parts = jwt.Split('.');
        if (parts.Length != 3)
        {
            return claims;
        }

        string padded = parts[1].Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        byte[] bytes = Convert.FromBase64String(padded);
        using JsonDocument doc = JsonDocument.Parse(bytes);
        JsonElement root = doc.RootElement;

        AddClaim(root, "sub", ClaimTypes.NameIdentifier, claims);
        AddClaim(root, "email", ClaimTypes.Email, claims);
        AddClaim(root, "name", ClaimTypes.Name, claims);
        AddClaim(root, "role", ClaimTypes.Role, claims);
        AddClaim(root, "FamilyGroupId", "FamilyGroupId", claims);
        AddClaim(root, "FamilyMemberId", "FamilyMemberId", claims);

        return claims;
    }

    private static void AddClaim(JsonElement root, string jsonName, string claimType, List<Claim> claims)
    {
        if (root.TryGetProperty(jsonName, out var prop) && prop.ValueKind == JsonValueKind.String)
        {
            string? val = prop.GetString();
            if (!string.IsNullOrWhiteSpace(val))
            {
                claims.Add(new Claim(claimType, val));
            }
        }
    }

    private void NotifyStateChanged()
    {
        NotifyAuthenticationStateChanged(GetAuthenticationStateAsync());
    }
}
