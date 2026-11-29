using System.Net;
using System.Text;
using System.Text.Json;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;
using FamilyPlanner.Infrastructure.External.Gemini;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace FamilyPlanner.Tests;

public sealed class GeminiRecipeExtractorTests
{
    [Fact]
    public void CanHandle_WhenApiKeyMissingOrDisabled_ShouldReturnFalse()
    {
        var noKeyExtractor = CreateExtractor(new GeminiConfig { ApiKey = "", Enabled = true }, HttpStatusCode.OK, "{}");
        var disabledExtractor = CreateExtractor(new GeminiConfig { ApiKey = "test-key", Enabled = false }, HttpStatusCode.OK, "{}");

        Assert.False(noKeyExtractor.CanHandle("<html><body>Rezept</body></html>"));
        Assert.False(disabledExtractor.CanHandle("<html><body>Rezept</body></html>"));
    }

    [Fact]
    public async Task ExtractAsync_WithValidGeminiResponse_ShouldReturnStructuredRecipe()
    {
        // Arrange
        string structuredRecipeJson = JsonSerializer.Serialize(new
        {
            title = "Kürbissuppe mit Ingwer",
            description = "Cremige Herbstsuppe.",
            category = "Soup",
            servings = 4,
            preparationTimeMinutes = 15,
            cookingTimeMinutes = 25,
            instructions = "1. Kürbis würfeln.\n2. Kochen und pürieren.",
            imageUrl = (string?)null,
            ingredients = new[]
            {
                new { name = "Hokkaido-Kürbis", quantity = 800m, unit = "g", isOptional = false },
                new { name = "Frischer Ingwer", quantity = 1m, unit = "Stück", isOptional = true }
            }
        });

        string geminiApiResponse = JsonSerializer.Serialize(new
        {
            candidates = new[]
            {
                new
                {
                    content = new
                    {
                        parts = new[]
                        {
                            new { text = structuredRecipeJson }
                        }
                    }
                }
            }
        });

        var handler = new StubHttpMessageHandler(HttpStatusCode.OK, geminiApiResponse);
        var extractor = CreateExtractor(
            new GeminiConfig { ApiKey = "test-api-key", Model = "gemini-2.5-flash", Enabled = true },
            handler);

        string html = """
            <html>
            <head><meta property="og:image" content="https://example.com/suppe.jpg" /></head>
            <body>
                <nav>Navigation</nav>
                <article><h1>Kürbissuppe</h1><p>800g Hokkaido-Kürbis, Ingwer, kochen.</p></article>
                <script>console.log('tracking');</script>
            </body>
            </html>
            """;

        // Act
        var result = await extractor.ExtractAsync(html, "https://example.com/kuerbissuppe");

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Kürbissuppe mit Ingwer", result.Title);
        Assert.Equal(RecipeCategory.Soup, result.Category);
        Assert.Equal(4, result.Servings);
        Assert.Equal(15, result.PreparationTimeMinutes);
        Assert.Equal(25, result.CookingTimeMinutes);
        Assert.Equal("https://example.com/suppe.jpg", result.ImageUrl);
        Assert.Equal(RecipeSourceType.UrlImport, result.SourceType);
        Assert.Equal(2, result.Ingredients.Count);
        Assert.Contains(result.Ingredients, i => i.Name == "Hokkaido-Kürbis" && i.Quantity == 800m && i.Unit == "g" && !i.IsOptional);
        Assert.Contains(result.Ingredients, i => i.Name == "Frischer Ingwer" && i.IsOptional);
        Assert.NotNull(handler.LastRequest);
        Assert.Equal("test-api-key", handler.LastRequest.Headers.GetValues("x-goog-api-key").Single());
    }

    [Fact]
    public async Task ImportFromHtmlAsync_WhenGeminiFails_ShouldFallbackToHeuristicExtractor()
    {
        // Arrange
        var geminiExtractor = CreateExtractor(
            new GeminiConfig { ApiKey = "test-key", Enabled = true },
            HttpStatusCode.InternalServerError,
            "{\"error\": \"Server error\"}");

        List<IRecipeExtractor> extractors =
        [
            new JsonLdRecipeExtractor(NullLogger<JsonLdRecipeExtractor>.Instance),
            geminiExtractor,
            new HeuristicMetaRecipeExtractor()
        ];

        var service = new RecipeImportService(
            new HttpClient(),
            extractors,
            NullLogger<RecipeImportService>.Instance);

        string html = """
            <html>
            <head>
                <meta property="og:title" content="Fallback Pfannkuchen" />
                <meta property="og:description" content="Einfache Pfannkuchen." />
            </head>
            <body><p>Mehl, Milch, Eier verrühren.</p></body>
            </html>
            """;

        // Act
        var result = await service.ImportFromHtmlAsync(html);

        // Assert
        Assert.NotNull(result);
        Assert.Equal("Fallback Pfannkuchen", result.Title);
        Assert.Equal("Einfache Pfannkuchen.", result.Description);
    }

    [Fact]
    public void HtmlPreprocessor_ShouldStripScriptsNavAndDecodeEntities()
    {
        string html = """
            <html>
            <head><style>.a { color: red; }</style></head>
            <body>
                <nav>Menü &amp; Links</nav>
                <main><h1>K&auml;sekuchen</h1><p>500 g Quark &amp; 2 Eier</p></main>
                <script>alert('x');</script>
                <footer>Impressum</footer>
            </body>
            </html>
            """;

        string cleanText = HtmlPreprocessor.ExtractCleanText(html);

        Assert.DoesNotContain("alert", cleanText);
        Assert.DoesNotContain("Menü", cleanText);
        Assert.DoesNotContain("Impressum", cleanText);
        Assert.DoesNotContain("color: red", cleanText);
        Assert.Contains("Käsekuchen", cleanText);
        Assert.Contains("500 g Quark & 2 Eier", cleanText);
    }

    private static GeminiRecipeExtractor CreateExtractor(GeminiConfig config, HttpStatusCode statusCode, string responseContent)
    {
        return CreateExtractor(config, new StubHttpMessageHandler(statusCode, responseContent));
    }

    private static GeminiRecipeExtractor CreateExtractor(GeminiConfig config, StubHttpMessageHandler handler)
    {
        return new GeminiRecipeExtractor(
            new HttpClient(handler),
            Options.Create(config),
            NullLogger<GeminiRecipeExtractor>.Instance);
    }

    private sealed class StubHttpMessageHandler : HttpMessageHandler
    {
        private readonly HttpStatusCode _statusCode;
        private readonly string _responseContent;

        public StubHttpMessageHandler(HttpStatusCode statusCode, string responseContent)
        {
            _statusCode = statusCode;
            _responseContent = responseContent;
        }

        public HttpRequestMessage? LastRequest { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            var response = new HttpResponseMessage(_statusCode)
            {
                Content = new StringContent(_responseContent, Encoding.UTF8, "application/json")
            };
            return Task.FromResult(response);
        }
    }
}
