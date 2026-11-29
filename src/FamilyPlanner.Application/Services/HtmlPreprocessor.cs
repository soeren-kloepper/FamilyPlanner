using System.Net;
using System.Text.RegularExpressions;

namespace FamilyPlanner.Application.Services;

/// <summary>
/// Hilfsklasse zur Bereinigung von HTML-Dokumenten vor der Verarbeitung durch ein LLM.
/// </summary>
public static class HtmlPreprocessor
{
    private const int DefaultMaxLength = 30000;

    /// <summary>
    /// Entfernt Skripte, Styles, Navigationsbereiche sowie HTML-Tags und liefert bereinigten Klartext.
    /// </summary>
    public static string ExtractCleanText(string html, int maxLength = DefaultMaxLength)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return string.Empty;
        }

        string cleaned = html;

        // 1. Nicht-inhaltliche Blöcke vollständig entfernen
        cleaned = Regex.Replace(cleaned, @"<script[^>]*>.*?</script>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<style[^>]*>.*?</style>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<noscript[^>]*>.*?</noscript>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<svg[^>]*>.*?</svg>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<nav[^>]*>.*?</nav>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<footer[^>]*>.*?</footer>", " ", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        cleaned = Regex.Replace(cleaned, @"<!--.*?-->", " ", RegexOptions.Singleline);

        // 2. Block-Elemente durch Zeilenumbrüche ersetzen, damit Struktur erhalten bleibt
        cleaned = Regex.Replace(cleaned, @"</?(?:p|div|li|tr|br|h[1-6]|section|article)[^>]*>", "\n", RegexOptions.IgnoreCase);

        // 3. Verbleibende HTML-Tags entfernen und Entities dekodieren
        cleaned = Regex.Replace(cleaned, @"<[^>]+>", " ");
        cleaned = WebUtility.HtmlDecode(cleaned);

        // 4. Mehrfache Leerzeichen und Leerzeilen normalisieren
        cleaned = Regex.Replace(cleaned, @"[ \t]+", " ");
        cleaned = Regex.Replace(cleaned, @"\n\s*\n+", "\n");
        cleaned = cleaned.Trim();

        if (maxLength > 0 && cleaned.Length > maxLength)
        {
            cleaned = cleaned[..maxLength];
        }

        return cleaned;
    }

    /// <summary>
    /// Extrahiert eine OpenGraph-Bild-URL aus dem HTML-Header, falls vorhanden.
    /// </summary>
    public static string? ExtractOgImageUrl(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            return null;
        }

        var imgMatch = Regex.Match(
            html,
            @"<meta[^>]*property=[""']og:image[""'][^>]*content=[""']([^""']+)[""']",
            RegexOptions.IgnoreCase);

        if (imgMatch.Success)
        {
            return imgMatch.Groups[1].Value.Trim();
        }

        return null;
    }
}
