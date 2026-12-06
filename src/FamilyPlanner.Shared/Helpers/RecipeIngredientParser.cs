using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Shared.Helpers;

/// <summary>
/// Hilfsklasse zum Zerlegen von Zutatenzeilen in strukturierte DTOs.
/// </summary>
public static class RecipeIngredientParser
{
    private static readonly Dictionary<char, string> UnicodeFractions = new()
    {
        ['½'] = "0.5",
        ['¼'] = "0.25",
        ['¾'] = "0.75",
        ['⅓'] = "0.33",
        ['⅔'] = "0.67",
        ['⅛'] = "0.125",
        ['⅜'] = "0.375",
        ['⅝'] = "0.625",
        ['⅞'] = "0.875"
    };

    /// <summary>
    /// Zerlegt eine einzelne Zutatenzeile heuristisch in Menge, Einheit und Zutatennamen.
    /// </summary>
    public static RecipeIngredientDto ParseLine(string text)
    {
        text = NormalizeText(text);
        if (string.IsNullOrWhiteSpace(text))
        {
            return new RecipeIngredientDto(Guid.NewGuid(), string.Empty, 1, "Stk", false);
        }

        // Muster: "500 g Hackfleisch", "1 geh. TL Gewürzpaste", "0.5 - 1 TL Salz", "2 EL Olivenöl"
        var match = Regex.Match(
            text,
            @"^([\d\.,\/\s\-–]+?)\s*((?:(?:geh\.|gestr\.|kl\.|gr\.|mittl\.)\s+)?[a-zA-ZäöüÄÖÜß\.]+)?\s+(.+)$");

        if (match.Success)
        {
            string rawAmount = match.Groups[1].Value.Trim();
            string rawUnit = match.Groups[2].Success ? match.Groups[2].Value.Trim() : string.Empty;
            string name = match.Groups[3].Value.Trim();

            if (!string.IsNullOrWhiteSpace(rawUnit) && !IsKnownUnit(rawUnit))
            {
                // Kein bekanntes Einheitenkürzel -> gehört zum Zutatennamen (z.B. "2 Schalotten", "5 Lorbeerblätter, getrocknet")
                name = $"{rawUnit} {name}".Trim();
                rawUnit = "Stk";
            }
            else if (string.IsNullOrWhiteSpace(rawUnit))
            {
                rawUnit = "Stk";
            }

            decimal quantity = ParseQuantity(rawAmount);
            return new RecipeIngredientDto(Guid.NewGuid(), name, quantity, rawUnit, false);
        }

        // Falls kein klares Mengenmuster erkannt wurde, ganze Zeile als Zutat
        return new RecipeIngredientDto(Guid.NewGuid(), text, 1, "Stk", false);
    }

    private static string NormalizeText(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return string.Empty;
        }

        string decoded = WebUtility.HtmlDecode(text).Trim();
        foreach (var (fractionChar, decimalStr) in UnicodeFractions)
        {
            decoded = decoded.Replace(fractionChar.ToString(), decimalStr, StringComparison.Ordinal);
        }

        return Regex.Replace(decoded, @"\s+", " ").Trim();
    }

    private static decimal ParseQuantity(string rawAmount)
    {
        if (string.IsNullOrWhiteSpace(rawAmount))
        {
            return 1;
        }

        // Bei Bereichen wie "0.5 - 1" oder "1-2" den ersten/unteren Wert (oder Einzelwert) nehmen
        string firstPart = Regex.Split(rawAmount, @"\s*[-–]\s*")[0].Trim();

        if (decimal.TryParse(firstPart.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsedQty) && parsedQty > 0)
        {
            return parsedQty;
        }

        if (firstPart.Contains('/'))
        {
            var parts = firstPart.Split('/');
            if (parts.Length == 2 &&
                decimal.TryParse(parts[0].Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal num) &&
                decimal.TryParse(parts[1].Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal den) &&
                den != 0)
            {
                return Math.Round(num / den, 2);
            }
        }

        return 1;
    }

    private static bool IsKnownUnit(string unit)
    {
        string normalized = unit.Trim().TrimEnd('.').ToLowerInvariant();
        if (normalized.StartsWith("geh.") || normalized.StartsWith("gestr.") ||
            normalized.StartsWith("kl.") || normalized.StartsWith("gr.") ||
            normalized.StartsWith("mittl."))
        {
            return true;
        }

        return normalized is
            "g" or "kg" or "mg" or "ml" or "l" or "liter" or "dl" or "cl" or
            "el" or "tl" or "msp" or "prise" or "prisen" or "tropfen" or
            "stk" or "stück" or "stck" or "bund" or "zehe" or "zehen" or
            "pck" or "pkg" or "packung" or "packungen" or "päckchen" or
            "dose" or "dosen" or "glas" or "gläser" or "flasche" or "flaschen" or
            "becher" or "tasse" or "tassen" or "scheibe" or "scheiben" or
            "würfel" or "zweig" or "zweige" or "blatt" or "blätter" or
            "handvoll" or "kugel" or "kugeln" or "stange" or "stangen" or
            "kopf" or "köpfe" or "knolle" or "knollen" or "sack" or "säcke";
    }
}
