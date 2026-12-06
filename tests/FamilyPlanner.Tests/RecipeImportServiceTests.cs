using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;
using Microsoft.Extensions.Logging.Abstractions;

namespace FamilyPlanner.Tests;

public sealed class RecipeImportServiceTests
{
    private readonly RecipeImportService _importService;

    public RecipeImportServiceTests()
    {
        List<IRecipeExtractor> extractors =
        [
            new HeuristicMetaRecipeExtractor(),
            new JsonLdRecipeExtractor(NullLogger<JsonLdRecipeExtractor>.Instance)
        ];

        _importService = new RecipeImportService(
            new HttpClient(),
            extractors,
            NullLogger<RecipeImportService>.Instance);
    }

    [Fact]
    public async Task ImportFromHtmlAsync_WithSchemaOrgJsonLd_ShouldParseAllFieldsAndOriginalUrl()
    {
        // Arrange: Sample Recipe JSON-LD embedded in HTML
        string html = """
            <!DOCTYPE html>
            <html>
            <head>
                <title>Linseneintopf Rezept</title>
                <script type="application/ld+json">
                {
                    "@context": "https://schema.org/",
                    "@type": "Recipe",
                    "name": "Klassischer Linseneintopf mit Würstchen",
                    "description": "Deftiger Eintopf nach Großmutters Art.",
                    "recipeYield": 4,
                    "prepTime": "PT20M",
                    "cookTime": "PT45M",
                    "recipeCategory": "Suppen",
                    "recipeIngredient": [
                        "250g Tellerlinsen",
                        "4 Wiener Würstchen",
                        "2 Karotten",
                        "1 Liter Gemüsebrühe"
                    ],
                    "recipeInstructions": [
                        { "@type": "HowToStep", "text": "Linsen waschen und in Brühe ansetzen." },
                        { "@type": "HowToStep", "text": "Karotten würfeln und dazugeben." },
                        { "@type": "HowToStep", "text": "45 Minuten köcheln lassen und Würstchen heiß machen." }
                    ]
                }
                </script>
            </head>
            <body>Content</body>
            </html>
            """;

        string sourceUrl = "https://example-recipes.de/linseneintopf";

        // Act
        var result = await _importService.ImportFromHtmlAsync(html, sourceUrl);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Klassischer Linseneintopf mit Würstchen", result.Title);
        Assert.Equal("Deftiger Eintopf nach Großmutters Art.", result.Description);
        Assert.Equal(4, result.Servings);
        Assert.Equal(20, result.PreparationTimeMinutes);
        Assert.Equal(45, result.CookingTimeMinutes);
        Assert.Equal(sourceUrl, result.SourceUrl);
        Assert.Equal(RecipeSourceType.UrlImport, result.SourceType);
        Assert.Equal(4, result.Ingredients.Count);
        Assert.Contains(result.Ingredients, i => i.Name == "Tellerlinsen" && i.Quantity == 250 && i.Unit == "g");
        Assert.Contains(result.Ingredients, i => i.Name.Contains("Würstchen") && i.Quantity == 4);
        Assert.Contains("Linsen waschen", result.Instructions);
    }

    [Fact]
    public async Task ImportFromHtmlAsync_WithFallbackMetaTags_ShouldExtractBasics()
    {
        // Arrange
        string html = """
            <!DOCTYPE html>
            <html>
            <head>
                <meta property="og:title" content="Omas Apfelkuchen" />
                <meta property="og:description" content="Schneller gedeckter Apfelkuchen." />
            </head>
            <body>
                <h1>Omas Apfelkuchen</h1>
            </body>
            </html>
            """;

        // Act
        var result = await _importService.ImportFromHtmlAsync(html, null);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Omas Apfelkuchen", result.Title);
        Assert.Equal("Schneller gedeckter Apfelkuchen.", result.Description);
        Assert.Equal(RecipeSourceType.HtmlImport, result.SourceType);
    }
}
