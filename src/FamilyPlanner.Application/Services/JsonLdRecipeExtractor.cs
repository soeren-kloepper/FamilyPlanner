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
            var parsed = TryParseJsonLd(jsonText, html, sourceUrl);
            if (parsed is not null)
            {
                return Task.FromResult<CreateRecipeDto?>(parsed);
            }
        }

        return Task.FromResult<CreateRecipeDto?>(null);
    }

    private CreateRecipeDto? TryParseJsonLd(string jsonText, string html, string? sourceUrl)
    {
        try
        {
            using var doc = JsonDocument.Parse(jsonText);
            var root = doc.RootElement;

            if (root.ValueKind == JsonValueKind.Array)
            {
                foreach (var element in root.EnumerateArray())
                {
                    var res = ExtractFromRecipeElement(element, html, sourceUrl);
                    if (res is not null) return res;
                }
            }
            else if (root.ValueKind == JsonValueKind.Object)
            {
                if (root.TryGetProperty("@graph", out var graph) && graph.ValueKind == JsonValueKind.Array)
                {
                    foreach (var element in graph.EnumerateArray())
                    {
                        var res = ExtractFromRecipeElement(element, html, sourceUrl);
                        if (res is not null) return res;
                    }
                }

                var single = ExtractFromRecipeElement(root, html, sourceUrl);
                if (single is not null) return single;
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "JSON-LD Block konnte nicht als Rezept geparst werden.");
        }

        return null;
    }

    private CreateRecipeDto? ExtractFromRecipeElement(JsonElement el, string html, string? sourceUrl)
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

        string? imageUrl = ExtractImageUrl(el, html, sourceUrl);

        List<RecipeIngredientDto> ingredients = ExtractGroupedIngredientsFromHtml(html);
        if (ingredients.Count == 0 && el.TryGetProperty("recipeIngredient", out var ingProp) && ingProp.ValueKind == JsonValueKind.Array)
        {
            string currentGroup = string.Empty;
            foreach (var ing in ingProp.EnumerateArray())
            {
                string? text = ing.GetString();
                if (string.IsNullOrWhiteSpace(text))
                {
                    continue;
                }

                string trimmedIng = text.Trim();
                if (trimmedIng.EndsWith(':') && trimmedIng.Length <= 60)
                {
                    currentGroup = trimmedIng.TrimEnd(':').Trim();
                    continue;
                }

                var parsedIng = ParseIngredientLine(trimmedIng);
                ingredients.Add(parsedIng with { GroupName = currentGroup });
            }
        }

        List<RecipeStepDto> steps = [];
        if (el.TryGetProperty("recipeInstructions", out var instProp))
        {
            ExtractInstructionsRecursive(instProp, string.Empty, steps);
        }

        string instructions = steps.Count > 0
            ? string.Join("\n\n", steps.Select(s =>
                string.IsNullOrWhiteSpace(s.GroupName)
                    ? $"{s.StepNumber}. {s.Instruction}"
                    : $"{s.StepNumber}. [{s.GroupName}] {s.Instruction}"))
            : string.Empty;

        string tips = ExtractTipsFromHtml(html);
        bool isThermomix = DetectThermomix(html, sourceUrl, steps);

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
            ingredients,
            steps,
            null,
            tips,
            string.Empty,
            isThermomix
        );
    }

    private static string? ExtractImageUrl(JsonElement el, string html, string? sourceUrl)
    {
        string? rawUrl = null;
        if (el.TryGetProperty("image", out var imgProp))
        {
            rawUrl = ExtractImageFromJsonElement(imgProp);
        }

        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            Match ogMatch = Regex.Match(
                html,
                @"<meta[^>]+(?:property|name)=[""'](?:og:image|twitter:image)[""'][^>]+content=[""']([^""']+)[""']",
                RegexOptions.IgnoreCase);
            if (ogMatch.Success)
            {
                rawUrl = ogMatch.Groups[1].Value.Trim();
            }
        }

        if (string.IsNullOrWhiteSpace(rawUrl))
        {
            return null;
        }

        if (Uri.TryCreate(rawUrl, UriKind.Absolute, out _))
        {
            return rawUrl;
        }

        if (!string.IsNullOrWhiteSpace(sourceUrl) &&
            Uri.TryCreate(sourceUrl, UriKind.Absolute, out var baseUri) &&
            Uri.TryCreate(baseUri, rawUrl, out var resolvedUri))
        {
            return resolvedUri.ToString();
        }

        return rawUrl;
    }

    private static string? ExtractImageFromJsonElement(JsonElement imgProp)
    {
        if (imgProp.ValueKind == JsonValueKind.String)
        {
            return imgProp.GetString();
        }

        if (imgProp.ValueKind == JsonValueKind.Array && imgProp.GetArrayLength() > 0)
        {
            return ExtractImageFromJsonElement(imgProp[0]);
        }

        if (imgProp.ValueKind == JsonValueKind.Object)
        {
            if (imgProp.TryGetProperty("url", out var urlProp) && urlProp.ValueKind == JsonValueKind.String)
            {
                return urlProp.GetString();
            }

            if (imgProp.TryGetProperty("contentUrl", out var contentUrlProp) && contentUrlProp.ValueKind == JsonValueKind.String)
            {
                return contentUrlProp.GetString();
            }
        }

        return null;
    }

    private static void ExtractInstructionsRecursive(JsonElement node, string groupName, List<RecipeStepDto> steps)
    {
        if (node.ValueKind == JsonValueKind.String)
        {
            string? text = node.GetString();
            AddInstructionStepsFromText(text, groupName, steps);
            return;
        }

        if (node.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in node.EnumerateArray())
            {
                ExtractInstructionsRecursive(item, groupName, steps);
            }
            return;
        }

        if (node.ValueKind != JsonValueKind.Object)
        {
            return;
        }

        string currentGroup = groupName;
        if (node.TryGetProperty("@type", out var typeProp))
        {
            string? typeStr = typeProp.ValueKind == JsonValueKind.String ? typeProp.GetString() : null;
            if (string.Equals(typeStr, "HowToSection", StringComparison.OrdinalIgnoreCase) &&
                node.TryGetProperty("name", out var sectionNameProp))
            {
                currentGroup = sectionNameProp.GetString()?.Trim() ?? groupName;
            }
        }

        if (node.TryGetProperty("itemListElement", out var listProp))
        {
            ExtractInstructionsRecursive(listProp, currentGroup, steps);
            return;
        }

        if (node.TryGetProperty("text", out var textProp) && textProp.ValueKind == JsonValueKind.String)
        {
            AddInstructionStepsFromText(textProp.GetString(), currentGroup, steps);
            return;
        }

        if (node.TryGetProperty("name", out var nameProp) && nameProp.ValueKind == JsonValueKind.String)
        {
            AddInstructionStepsFromText(nameProp.GetString(), currentGroup, steps);
        }
    }

    private static List<RecipeIngredientDto> ExtractGroupedIngredientsFromHtml(string html)
    {
        List<RecipeIngredientDto> result = [];
        if (string.IsNullOrWhiteSpace(html) || !html.Contains("recipe-ingredient", StringComparison.OrdinalIgnoreCase))
        {
            return result;
        }

        // Cookidoo-Struktur: <div id="ingredients-section"> ... <div class="recipe-content__inner-section"><h5 class="recipe-content__inner-title...">Gruppe</h5>...<recipe-ingredient>...</recipe-ingredient>
        var sectionMatches = Regex.Matches(
            html,
            @"<div[^>]*class=[""'][^""']*recipe-content__inner-section[^""']*[""'][^>]*>(.*?)</ul>\s*</div>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        foreach (Match section in sectionMatches)
        {
            string sectionHtml = section.Groups[1].Value;
            if (!sectionHtml.Contains("recipe-ingredient", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string groupName = string.Empty;
            var titleMatch = Regex.Match(
                sectionHtml,
                @"<h\d[^>]*class=[""'][^""']*recipe-content__inner-title[^""']*[""'][^>]*>(.*?)</h\d>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);
            if (titleMatch.Success)
            {
                groupName = CleanHtmlText(titleMatch.Groups[1].Value);
            }

            var itemMatches = Regex.Matches(
                sectionHtml,
                @"<recipe-ingredient[^>]*>(.*?)</recipe-ingredient>",
                RegexOptions.Singleline | RegexOptions.IgnoreCase);

            foreach (Match item in itemMatches)
            {
                string itemHtml = item.Groups[1].Value;
                var nameMatch = Regex.Match(
                    itemHtml,
                    @"class=[""'][^""']*recipe-ingredient__name[^""']*[""'][^>]*>(.*?)</span>",
                    RegexOptions.Singleline | RegexOptions.IgnoreCase);
                var amountMatch = Regex.Match(
                    itemHtml,
                    @"class=[""'][^""']*recipe-ingredient__amount[^""']*[""'][^>]*>(.*?)</span>",
                    RegexOptions.Singleline | RegexOptions.IgnoreCase);

                if (!nameMatch.Success)
                {
                    continue;
                }

                string name = CleanHtmlText(nameMatch.Groups[1].Value);
                string amount = amountMatch.Success ? CleanHtmlText(amountMatch.Groups[1].Value) : string.Empty;
                string line = string.IsNullOrWhiteSpace(amount) ? name : $"{amount} {name}";

                var parsed = ParseIngredientLine(line);
                if (!string.IsNullOrWhiteSpace(parsed.Name))
                {
                    result.Add(parsed with { GroupName = groupName });
                }
            }
        }

        return result;
    }

    private static string ExtractTipsFromHtml(string html)
    {
        if (string.IsNullOrWhiteSpace(html) || !html.Contains("tips-section", StringComparison.OrdinalIgnoreCase))
        {
            return string.Empty;
        }

        // Cookidoo-Struktur: <rdp-tips id="tips-section" ...>...</rdp-tips> oder <div id="tips-section" ...>...</div>
        var sectionMatch = Regex.Match(
            html,
            @"<(rdp-tips|div|section)[^>]*id=[""']tips-section[""'][^>]*>(.*?)</\1>",
            RegexOptions.Singleline | RegexOptions.IgnoreCase);

        if (!sectionMatch.Success)
        {
            return string.Empty;
        }

        string sectionHtml = sectionMatch.Groups[2].Value;
        // Überschrift "Tipps" und leeren <core-transclude>-Block entfernen
        sectionHtml = Regex.Replace(sectionHtml, @"<h\d[^>]*>.*?</h\d>", string.Empty, RegexOptions.Singleline | RegexOptions.IgnoreCase);
        sectionHtml = Regex.Replace(sectionHtml, @"<core-transclude[^>]*>.*?</core-transclude>", string.Empty, RegexOptions.Singleline | RegexOptions.IgnoreCase);

        List<string> items = [];
        var liMatches = Regex.Matches(sectionHtml, @"<li[^>]*>(.*?)</li>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        foreach (Match li in liMatches)
        {
            string cleaned = CleanHtmlText(li.Groups[1].Value);
            if (!string.IsNullOrWhiteSpace(cleaned))
            {
                items.Add(cleaned);
            }
        }

        if (items.Count == 0)
        {
            var pMatches = Regex.Matches(sectionHtml, @"<p[^>]*>(.*?)</p>", RegexOptions.Singleline | RegexOptions.IgnoreCase);
            foreach (Match p in pMatches)
            {
                string cleaned = CleanHtmlText(p.Groups[1].Value);
                if (!string.IsNullOrWhiteSpace(cleaned))
                {
                    items.Add(cleaned);
                }
            }
        }

        return items.Count > 0 ? string.Join("\n", items) : string.Empty;
    }

    private static bool DetectThermomix(string html, string? sourceUrl, List<RecipeStepDto> steps)
    {
        if (!string.IsNullOrWhiteSpace(sourceUrl) &&
            sourceUrl.Contains("cookidoo", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        if (steps.Any(s => !string.IsNullOrWhiteSpace(s.ThermomixSettings) ||
                           s.Instruction.Contains("Mixtopf", StringComparison.OrdinalIgnoreCase) ||
                           s.Instruction.Contains("Varoma", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        return !string.IsNullOrWhiteSpace(html) &&
               (html.Contains("cookidoo", StringComparison.OrdinalIgnoreCase) ||
                html.Contains("Thermomix", StringComparison.OrdinalIgnoreCase));
    }

    private static string CleanHtmlText(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        string clean = System.Net.WebUtility.HtmlDecode(Regex.Replace(raw, "<[^>]+>", " "));
        clean = Regex.Replace(clean, @"[\uE000-\uF8FF]", string.Empty);
        return Regex.Replace(clean, @"\s+", " ").Trim();
    }

    private static void AddInstructionStepsFromText(string? rawText, string groupName, List<RecipeStepDto> steps)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return;
        }

        string clean = System.Net.WebUtility.HtmlDecode(Regex.Replace(rawText, "<[^>]+>", " ")).Trim();
        clean = Regex.Replace(clean, @"/\s*[\uE000-\uF8FF]+\s*/", "/↺/");
        clean = Regex.Replace(clean, @"[\uE000-\uF8FF]", string.Empty);
        clean = Regex.Replace(clean, @"(°C|Varoma)\s*//\s*(Stufe)", "$1/↺/$2", RegexOptions.IgnoreCase);
        clean = Regex.Replace(clean, @"\s+", " ").Trim();
        if (string.IsNullOrWhiteSpace(clean))
        {
            return;
        }

        string? thermomix = ExtractThermomixSettings(clean);
        steps.Add(new RecipeStepDto(Guid.NewGuid(), steps.Count + 1, groupName, clean, thermomix));
    }

    private static string? ExtractThermomixSettings(string text)
    {
        Match match = Regex.Match(
            text,
            @"(\d+(?:[.,]\d+)?\s*(?:Sek\.?|Min\.?|Std\.?)\s*/[^.;\n]+?(?:Stufe\s*\d+(?:[.,]\d+)?|Turbo|Teigknetstufe|Sanftrührstufe))",
            RegexOptions.IgnoreCase);

        if (!match.Success)
        {
            return null;
        }

        return Regex.Replace(match.Groups[1].Value.Trim(), @"(°C|Varoma)\s*//\s*(Stufe)", "$1/↺/$2", RegexOptions.IgnoreCase);
    }

    /// <summary>
    /// Zerlegt eine einzelne Zutatenzeile heuristisch in Menge, Einheit und Zutatennamen.
    /// </summary>
    public static RecipeIngredientDto ParseIngredientLine(string text)
    {
        return FamilyPlanner.Shared.Helpers.RecipeIngredientParser.ParseLine(text);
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
