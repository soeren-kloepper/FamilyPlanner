using System.Net.Http.Headers;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Enums;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class RecipeImportService : IRecipeImportService
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<RecipeImportService> _logger;

    public RecipeImportService(
        HttpClient httpClient,
        ILogger<RecipeImportService> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<CreateRecipeDto> ImportFromUrlAsync(string url, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            throw new ArgumentException("Die URL darf nicht leer sein.", nameof(url));
        }

        _logger.LogInformation("Rezept wird von URL '{Url}' heruntergeladen.", url);

        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) FamilyPlannerBot/1.0");

        var response = await _httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();

        string html = await response.Content.ReadAsStringAsync(cancellationToken);
        return ImportFromHtml(html, url);
    }

    public CreateRecipeDto ImportFromHtml(string html, string? sourceUrl = null)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            throw new ArgumentException("Das HTML darf nicht leer sein.", nameof(html));
        }

        #region 1. Versuch: Schema.org Recipe aus JSON-LD extrahieren
        var jsonLdMatches = Regex.Matches(html, @"<script[^>]*type=[""']application\/ld\+json[""'][^>]*>(.*?)<\/script>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

        foreach (Match match in jsonLdMatches)
        {
            string jsonText = match.Groups[1].Value.Trim();
            var parsed = TryParseJsonLd(jsonText, sourceUrl);
            if (parsed is not null)
            {
                return parsed;
            }
        }
        #endregion

        #region 2. Fallback: Heuristische HTML-Extraktion
        return FallbackHtmlExtraction(html, sourceUrl);
        #endregion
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

    private static CreateRecipeDto FallbackHtmlExtraction(string html, string? sourceUrl)
    {
        // 1. Titel aus <title> oder <h1> oder og:title
        string title = "Importiertes Rezept";
        var ogTitleMatch = Regex.Match(html, @"<meta[^>]*property=[""']og:title[""'][^>]*content=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
        if (ogTitleMatch.Success)
        {
            title = ogTitleMatch.Groups[1].Value;
        }
        else
        {
            var h1Match = Regex.Match(html, @"<h1[^>]*>(.*?)<\/h1>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (h1Match.Success)
            {
                title = Regex.Replace(h1Match.Groups[1].Value, @"<[^>]+>", "").Trim();
            }
            else
            {
                var titleMatch = Regex.Match(html, @"<title[^>]*>(.*?)<\/title>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
                if (titleMatch.Success)
                {
                    title = Regex.Replace(titleMatch.Groups[1].Value, @"<[^>]+>", "").Trim();
                }
            }
        }

        // 2. Beschreibung aus meta description oder og:description
        string description = string.Empty;
        var descMatch = Regex.Match(html, @"<meta[^>]*(?:name|property)=[""'](?:og:)?description[""'][^>]*content=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
        if (descMatch.Success)
        {
            description = descMatch.Groups[1].Value.Trim();
        }

        // 3. Bild aus og:image
        string? imageUrl = null;
        var imgMatch = Regex.Match(html, @"<meta[^>]*property=[""']og:image[""'][^>]*content=[""']([^""']+)[""']", RegexOptions.IgnoreCase);
        if (imgMatch.Success)
        {
            imageUrl = imgMatch.Groups[1].Value.Trim();
        }

        return new CreateRecipeDto(
            title.Trim(),
            description,
            RecipeCategory.MainDish,
            4,
            15,
            30,
            "Kochanleitung aus Originalquelle entnehmen.",
            imageUrl,
            sourceUrl,
            !string.IsNullOrWhiteSpace(sourceUrl) ? RecipeSourceType.UrlImport : RecipeSourceType.HtmlImport,
            []
        );
    }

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
            if (decimal.TryParse(rawAmount.Replace(",", "."), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out decimal parsedQty))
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
