using System.Text.RegularExpressions;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Domain.Enums;

namespace FamilyPlanner.Application.Services;

/// <summary>
/// Heuristischer Fallback-Extractor auf Basis von OpenGraph- und HTML-Standard-Tags.
/// </summary>
public sealed class HeuristicMetaRecipeExtractor : IRecipeExtractor
{
    public int Priority => 3;

    public bool CanHandle(string html)
    {
        return !string.IsNullOrWhiteSpace(html);
    }

    public Task<CreateRecipeDto?> ExtractAsync(string html, string? sourceUrl, CancellationToken cancellationToken = default)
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
        string? imageUrl = HtmlPreprocessor.ExtractOgImageUrl(html);

        var recipe = new CreateRecipeDto(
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

        return Task.FromResult<CreateRecipeDto?>(recipe);
    }
}
