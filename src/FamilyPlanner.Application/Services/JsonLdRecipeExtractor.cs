using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

/// <summary>
/// Extrahiert strukturierte Rezeptdaten aus Schema.org JSON-LD Script-Blöcken.
/// </summary>
public sealed class JsonLdRecipeExtractor : IRecipeExtractor
{
    private const string JsonLdPattern = @"<script[^>]*type=[""']application\/ld\+json[""'][^>]*>(.*?)<\/script>";

    private readonly ILogger<JsonLdRecipeExtractor> _logger;

    public JsonLdRecipeExtractor(ILogger<JsonLdRecipeExtractor> logger)
    {
        _logger = logger;
    }

    public int Priority => 1;

    public bool CanHandle(string html)
    {
        return !string.IsNullOrWhiteSpace(html)
            && Regex.IsMatch(html, JsonLdPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);
    }

    public Task<CreateRecipeDto?> ExtractAsync(string html, string? sourceUrl, CancellationToken cancellationToken = default)
    {
        var jsonLdMatches = Regex.Matches(html, JsonLdPattern, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        foreach (Match match in jsonLdMatches)
        {
            string jsonText = match.Groups[1].Value.Trim();
            var parsed = TryParseJsonLd(jsonText, sourceUrl);
            if (parsed is not null)
            {
                return Task.FromResult<CreateRecipeDto?>(parsed);
            }
        }

        return Task.FromResult<CreateRecipeDto?>(null);
    }

    private CreateRecipeDto? TryParseJsonLd(string jsonText, string? sourceUrl)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonText);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in root.EnumerateArray())
                {
                    var res = ExtractFromRecipeElement(element, sourceUrl);
                    if (res is not null) return res;
                }
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("@graph", out var graph) && graph.ValueKind == JsonValueKind.Array)
                {
                    foreach (var element in graph.EnumerateArray())
                    {
                        var res = ExtractFromRecipeElement(element, sourceUrl);
                        if (res is not null) return res;
                    }
                }

                var single = ExtractFromRecipeElement(root, sourceUrl);
                if (single is not null) return single;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "JSON-LD Block konnte nicht als Rezept geparst werden.");
        }

        return null;
    }

    private CreateRecipeDto? ExtractFromRecipeElement(JsonElement el, string? sourceUrl)
    {
        bool isRecipe = false;
        if (el.TryGetProperty("@type", out var typeProp))
        {
            if (typeProp.ValueKind == JsonValueKind.String && typeProp.GetString()?.Equals("Recipe", StringComparison.OrdinalIgnoreCase) == true)
            {
                isRecipe = true;
            }
            else if (typeProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var t in typeProp.EnumerateArray())
                {
                    if (t.GetString()?.Equals("Recipe", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        isRecipe = true;
                        break;
                    }
                }
            }
        }

        if (!isRecipe)
        {
            return null;
        }

        string title = el.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? "Importiertes Rezept" : "Importiertes Rezept";
        string description = el.TryGetProperty("description", out var descProp) ? descProp.GetString() ?? string.Empty : string.Empty;

        int servings = 4;
        if (el.TryGetProperty("recipeYield", out var yieldProp))
        {
            if (yieldProp.ValueKind == JsonValueKind.Number)
            {
                servings = yieldProp.GetInt32();
            }
            else if (yieldProp.ValueKind == JsonValueKind.String)
            {
                var match = Regex.Match(yieldProp.GetString() ?? "", @"\d+");
                if (match.Success && int.TryParse(match.Value, out int s))
                {
                    servings = s;
                }
            }
        }

        int prepTime = 15;
        if (el.TryGetProperty("prepTime", out var ptProp))
        {
            prepTime = ParseIsoDuration(ptProp.GetString()) ?? 15;
        }

        int cookTime = 30;
        if (el.TryGetProperty("cookTime", out var ctProp))
        {
            cookTime = ParseIsoDuration(ctProp.GetString()) ?? 30;
        }

        string? imageUrl = null;
        if (el.TryGetProperty("image", out var imgProp))
        {
            if (imgProp.ValueKind == JsonValueKind.String)
            {
                imageUrl = imgProp.GetString();
            }
            else if (imgProp.ValueKind == JsonValueKind.Array && imgProp.GetArrayLength() > 0)
            {
                imageUrl = imgProp[0].GetString();
            }
            else if (imgProp.ValueKind == JsonValueKind.Object && imgProp.TryGetProperty("url", out var urlProp))
            {
                imageUrl = urlProp.GetString();
            }
        }

        List<RecipeIngredientDto> ingredients = [];
        if (el.TryGetProperty("recipeIngredient", out var ingProp) && ingProp.ValueKind == JsonValueKind.Array)
        {
            foreach (var ing in ingProp.EnumerateArray())
            {
                string? text = ing.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    ingredients.Add(ParseIngredientLine(text));
                }
            }
        }

        string instructions = string.Empty;
        if (el.TryGetProperty("recipeInstructions", out var instProp))
        {
            if (instProp.ValueKind == JsonValueKind.String)
            {
                instructions = instProp.GetString() ?? string.Empty;
            }
            else if (instProp.ValueKind == JsonValueKind.Array)
            {
                List<string> steps = [];
                foreach (var step in instProp.EnumerateArray())
                {
                    if (step.ValueKind == JsonValueKind.String)
                    {
                        steps.Add(step.GetString() ?? string.Empty);
                    }
                    else if (step.ValueKind == JsonValueKind.Object && step.TryGetProperty("text", out var stepText))
                    {
                        steps.Add(stepText.GetString() ?? string.Empty);
                    }
                }
                instructions = string.Join("\n\n", steps);
            }
        }

        return new CreateRecipeDto(
            title.Trim(),
            description.Trim(),
            RecipeCategory.MainDish,
            servings,
            prepTime,
            cookTime,
            instructions.Trim(),
            imageUrl,
            sourceUrl,
            !string.IsNullOrWhiteSpace(sourceUrl) ? RecipeSourceType.UrlImport : RecipeSourceType.HtmlImport,
            ingredients
        );
    }

    /// <summary>
    /// Zerlegt eine einzelne Zutatenzeile heuristisch in Menge, Einheit und Zutatennamen.
    /// </summary>
    public static RecipeIngredientDto ParseIngredientLine(string text)
    {
        text = text.Trim();

        // Muster: "500 g Hackfleisch" oder "2 EL Olivenöl" oder "1 Prise Salz"
        var match = Regex.Match(text, @"^([\d\.,\/\s]+)\s*([a-zA-ZäöüÄÖÜß]+)?\s+(.+)$");
        if (match.Success)
        {
            string rawAmount = match.Groups[1].Value.Trim();
            string rawUnit = match.Groups[2].Success ? match.Groups[2].Value.Trim() : "Stk";
            string name = match.Groups[3].Value.Trim();

            decimal quantity = 1;
            if (decimal.TryParse(rawAmount.Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out decimal parsedQty))
            {
                quantity = parsedQty;
            }
            else if (rawAmount.Contains('/'))
            {
                var parts = rawAmount.Split('/');
                if (parts.Length == 2 && decimal.TryParse(parts[0], out decimal num) && decimal.TryParse(parts[1], out decimal den) && den != 0)
                {
                    quantity = num / den;
                }
            }

            return new RecipeIngredientDto(Guid.NewGuid(), name, quantity, rawUnit, false);
        }

        // Falls kein klares Mengenmuster erkannt wurde, ganze Zeile als Zutat
        return new RecipeIngredientDto(Guid.NewGuid(), text, 1, "Stk", false);
    }

    private static int? ParseIsoDuration(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso)) return null;
        try
        {
            var span = XmlConvert.ToTimeSpan(iso);
            return (int)span.TotalMinutes;
        }
        catch
        {
            return null;
        }
    }
}
