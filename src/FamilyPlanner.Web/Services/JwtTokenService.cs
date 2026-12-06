using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using FamilyPlanner.Domain.Entities;

namespace FamilyPlanner.Web.Services;

/// <summary>
/// Erstellt und validiert HS256-JWT-Bearer-Tokens sowie kryptografische Refresh-Tokens.
/// </summary>
public sealed class JwtTokenService
{
    private const string Issuer = "FamilyPlanner";
    private const string Audience = "FamilyPlanner.Client";
    private readonly byte[] _signingKey;

    public JwtTokenService(IConfiguration configuration)
    {
        string configuredKey = configuration["Jwt:SigningKey"]
            ?? "FamilyPlanner-Default-Dev-SigningKey-Change-In-Production-2026!";
        _signingKey = SHA256.HashData(Encoding.UTF8.GetBytes(configuredKey));
    }

    public (string Token, DateTime ExpiresAt) CreateAccessToken(User user)
    {
        DateTime now = DateTime.UtcNow;
        DateTime expiresAt = now.AddHours(1);

        var header = new { alg = "HS256", typ = "JWT" };
        Dictionary<string, object> payload = new()
        {
            ["sub"] = user.Id.ToString(),
            ["email"] = user.Email,
            ["name"] = $"{user.FirstName} {user.LastName}".Trim(),
            ["role"] = user.Role,
            ["iss"] = Issuer,
            ["aud"] = Audience,
            ["iat"] = new DateTimeOffset(now).ToUnixTimeSeconds(),
            ["exp"] = new DateTimeOffset(expiresAt).ToUnixTimeSeconds()
        };

        if (user.FamilyGroupId.HasValue)
        {
            payload["FamilyGroupId"] = user.FamilyGroupId.Value.ToString();
        }

        if (user.FamilyMemberId.HasValue)
        {
            payload["FamilyMemberId"] = user.FamilyMemberId.Value.ToString();
        }

        string headerEncoded = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(header));
        string payloadEncoded = Base64UrlEncode(JsonSerializer.SerializeToUtf8Bytes(payload));
        string signingInput = $"{headerEncoded}.{payloadEncoded}";

        byte[] signatureBytes = HMACSHA256.HashData(_signingKey, Encoding.UTF8.GetBytes(signingInput));
        string signatureEncoded = Base64UrlEncode(signatureBytes);

        return ($"{signingInput}.{signatureEncoded}", expiresAt);
    }

    public string CreateRefreshToken()
    {
        return Base64UrlEncode(RandomNumberGenerator.GetBytes(48));
    }

    public ClaimsPrincipal? ValidateAccessToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        string[] parts = token.Split('.');
        if (parts.Length != 3)
        {
            return null;
        }

        string signingInput = $"{parts[0]}.{parts[1]}";
        byte[] expectedSignature = HMACSHA256.HashData(_signingKey, Encoding.UTF8.GetBytes(signingInput));
        byte[] actualSignature;
        try
        {
            actualSignature = Base64UrlDecode(parts[2]);
        }
        catch
        {
            return null;
        }

        if (!CryptographicOperations.FixedTimeEquals(expectedSignature, actualSignature))
        {
            return null;
        }

        try
        {
            byte[] payloadBytes = Base64UrlDecode(parts[1]);
            using JsonDocument doc = JsonDocument.Parse(payloadBytes);
            JsonElement root = doc.RootElement;

            if (!root.TryGetProperty("exp", out var expProp))
            {
                return null;
            }

            long expSeconds = expProp.GetInt64();
            if (DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= expSeconds)
            {
                return null;
            }

            List<Claim> claims = [];
            AddClaimIfPresent(root, "sub", ClaimTypes.NameIdentifier, claims);
            AddClaimIfPresent(root, "email", ClaimTypes.Email, claims);
            AddClaimIfPresent(root, "name", ClaimTypes.Name, claims);
            AddClaimIfPresent(root, "role", ClaimTypes.Role, claims);
            AddClaimIfPresent(root, "FamilyGroupId", "FamilyGroupId", claims);
            AddClaimIfPresent(root, "FamilyMemberId", "FamilyMemberId", claims);

            ClaimsIdentity identity = new(claims, "Bearer");
            return new ClaimsPrincipal(identity);
        }
        catch
        {
            return null;
        }
    }

    private static void AddClaimIfPresent(JsonElement root, string jsonName, string claimType, List<Claim> claims)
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

    private static string Base64UrlEncode(byte[] data)
    {
        return Convert.ToBase64String(data)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    private static byte[] Base64UrlDecode(string input)
    {
        string padded = input.Replace('-', '+').Replace('_', '/');
        switch (padded.Length % 4)
        {
            case 2: padded += "=="; break;
            case 3: padded += "="; break;
        }

        return Convert.FromBase64String(padded);
    }
}
