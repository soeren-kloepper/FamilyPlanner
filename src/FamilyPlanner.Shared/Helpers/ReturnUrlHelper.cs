namespace FamilyPlanner.Shared.Helpers;

/// <summary>
/// Hilfsklasse zur sicheren Verarbeitung von Rücksprung-URLs (ReturnUrl) bei Authentifizierung und Seiten-Neuladen.
/// </summary>
public static class ReturnUrlHelper
{
    public const string LoginPath = "/anmelden";
    public const string DefaultPath = "/";

    /// <summary>
    /// Prüft, ob ein relativer oder absoluter Pfad (optional mit Query/Fragment) die Anmeldeseite darstellt.
    /// </summary>
    public static bool IsLoginRoute(string? path)
    {
        return MatchesRoute(path, "anmelden");
    }

    /// <summary>
    /// Prüft, ob ein relativer oder absoluter Pfad die Einladungsseite darstellt.
    /// </summary>
    public static bool IsInvitationRoute(string? path)
    {
        return MatchesRoute(path, "einladung");
    }

    /// <summary>
    /// Validiert eine ReturnUrl, sodass ausschließlich lokale relative Pfade ohne Open-Redirect-Risiko
    /// und ohne Weiterleitungsschleife auf die Anmeldeseite zurückgegeben werden.
    /// </summary>
    public static string SanitizeReturnUrl(string? returnUrl)
    {
        if (string.IsNullOrWhiteSpace(returnUrl))
        {
            return DefaultPath;
        }

        string candidate = returnUrl.Trim();

        // Nur lokale relative Pfade zulassen (Schutz vor Open Redirects und Header-Injection)
        if (!candidate.StartsWith('/') ||
            candidate.StartsWith("//") ||
            candidate.StartsWith("/\\") ||
            candidate.Contains('\r') ||
            candidate.Contains('\n'))
        {
            return DefaultPath;
        }

        // Endlosschleife auf die Anmeldeseite verhindern
        if (IsLoginRoute(candidate))
        {
            return DefaultPath;
        }

        return candidate;
    }

    /// <summary>
    /// Liest den Query-Parameter <c>returnUrl</c> aus einer URI aus und gibt einen sicheren lokalen Zielpfad zurück.
    /// </summary>
    public static string ExtractReturnUrlFromUri(string? uri)
    {
        if (string.IsNullOrWhiteSpace(uri))
        {
            return DefaultPath;
        }

        int queryStart = uri.IndexOf('?');
        if (queryStart < 0)
        {
            return DefaultPath;
        }

        int fragmentStart = uri.IndexOf('#', queryStart);
        string query = fragmentStart >= 0
            ? uri[(queryStart + 1)..fragmentStart]
            : uri[(queryStart + 1)..];

        foreach (string segment in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            int equalsIndex = segment.IndexOf('=');
            string key = equalsIndex >= 0 ? segment[..equalsIndex] : segment;
            if (!string.Equals(Uri.UnescapeDataString(key), "returnUrl", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string rawValue = equalsIndex >= 0 ? segment[(equalsIndex + 1)..] : string.Empty;
            string decodedValue = Uri.UnescapeDataString(rawValue.Replace('+', ' '));
            return SanitizeReturnUrl(decodedValue);
        }

        return DefaultPath;
    }

    /// <summary>
    /// Erzeugt die Ziel-URL für die Anmeldeseite und hängt optional eine sichere ReturnUrl an.
    /// </summary>
    public static string BuildLoginUrl(string? currentPathAndQuery, bool preserveReturnUrl = true)
    {
        if (!preserveReturnUrl || string.IsNullOrWhiteSpace(currentPathAndQuery))
        {
            return LoginPath;
        }

        string normalized = currentPathAndQuery.Trim();
        if (!normalized.StartsWith('/'))
        {
            normalized = "/" + normalized;
        }

        string safeReturnUrl = SanitizeReturnUrl(normalized);
        if (safeReturnUrl == DefaultPath)
        {
            return LoginPath;
        }

        return $"{LoginPath}?returnUrl={Uri.EscapeDataString(safeReturnUrl)}";
    }

    private static bool MatchesRoute(string? path, string routeSegment)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        string trimmed = path.Trim();
        int separatorIndex = trimmed.IndexOfAny(['?', '#']);
        string pathOnly = separatorIndex >= 0 ? trimmed[..separatorIndex] : trimmed;
        return string.Equals(pathOnly.Trim('/'), routeSegment, StringComparison.OrdinalIgnoreCase);
    }
}
