using System.Net.Http.Json;
using System.Text.Json;
using FamilyPlanner.Application.DTOs;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Domain.Enums;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FamilyPlanner.Infrastructure.External.Gemini;

/// <summary>
/// Extrahiert strukturierte Rezeptdaten aus unstrukturiertem HTML mithilfe der Google Gemini API.
/// </summary>
public sealed class GeminiRecipeExtractor : IRecipeExtractor
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly GeminiConfig _config;
    private readonly ILogger<GeminiRecipeExtractor> _logger;

    public GeminiRecipeExtractor(
        HttpClient httpClient,
        IOptions<GeminiConfig> config,
        ILogger<GeminiRecipeExtractor> logger)
    {
        _httpClient = httpClient;
        _config = config.Value;
        _logger = logger;
    }

    public int Priority => 2;

    public bool CanHandle(string html)
    {
        return _config.Enabled
            && !string.IsNullOrWhiteSpace(_config.ApiKey)
            && !string.IsNullOrWhiteSpace(html);
    }

    public async Task<CreateRecipeDto?> ExtractAsync(string html, string? sourceUrl, CancellationToken cancellationToken = default)
    {
        if (!CanHandle(html))
        {
            return null;
        }

        string cleanText = HtmlPreprocessor.ExtractCleanText(html, _config.MaxInputCharacters);
        if (string.IsNullOrWhiteSpace(cleanText))
        {
            _logger.LogDebug("Bereinigter HTML-Text für Gemini ist leer.");
            return null;
        }

        string? ogImageUrl = HtmlPreprocessor.ExtractOgImageUrl(html);
        string endpoint = $"{_config.BaseUrl.TrimEnd('/')}/models/{_config.Model}:generateContent";

        var requestBody = BuildRequestPayload(cleanText);

        try
        {
            using var timeoutCts = _config.TimeoutSeconds > 0
                ? CancellationTokenSource.CreateLinkedTokenSource(cancellationToken)
                : null;

            if (timeoutCts is not null)
            {
                timeoutCts.CancelAfter(TimeSpan.FromSeconds(_config.TimeoutSeconds));
            }

            CancellationToken effectiveToken = timeoutCts?.Token ?? cancellationToken;

            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(requestBody)
            };
            request.Headers.Add("x-goog-api-key", _config.ApiKey);

            _logger.LogInformation("Sende bereinigten Rezepttext ({Length} Zeichen) an Google Gemini ({Model}).",
                cleanText.Length, _config.Model);

            using var response = await _httpClient.SendAsync(request, effectiveToken);
            if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync(effectiveToken);
                _logger.LogWarning("Google Gemini API antwortete mit Statuscode {StatusCode}: {ErrorBody}",
                    response.StatusCode, errorBody);
                return null;
            }

            var jsonResponse = await response.Content.ReadFromJsonAsync<JsonElement>(effectiveToken);
            string? modelText = ExtractModelText(jsonResponse);
            if (string.IsNullOrWhiteSpace(modelText))
            {
                _logger.LogWarning("Google Gemini lieferte keinen verwertbaren Textinhalt zurück.");
                return null;
            }

            var payload = JsonSerializer.Deserialize<GeminiRecipePayload>(modelText, JsonOptions);
            if (payload is null || string.IsNullOrWhiteSpace(payload.Title))
            {
                _logger.LogWarning("Google Gemini JSON-Antwort enthielt kein gültiges Rezept.");
                return null;
            }

            return MapToCreateRecipeDto(payload, ogImageUrl, sourceUrl);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Fehler bei der Rezept-Extraktion über Google Gemini.");
            return null;
        }
    }

    private static object BuildRequestPayload(string cleanText)
    {
        const string systemPrompt =
            "Du bist ein präziser Assistent zur Extraktion von Kochrezepten aus Webseiten-Text. " +
            "Extrahiere Titel, Beschreibung, Kategorie, Portionen, Vorbereitungs- und Kochzeit in Minuten, " +
            "alle Zutaten (mit numerischer Menge, Einheit, Name und optionalem groupName wie 'Für den Teig' oder 'Für die Soße') " +
            "sowie strukturierte Zubereitungsschritte (steps mit groupName, instruction und optionalen thermomixSettings wie '5 Sek. / Stufe 5' oder '10 Min. / 100°C / Linkslauf / Stufe 1'). " +
            "Antworte ausschließlich im vorgegebenen JSON-Schema auf Deutsch.";

        return new
        {
            systemInstruction = new
            {
                parts = new[]
                {
                    new { text = systemPrompt }
                }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = $"Extrahiere das Rezept aus folgendem Text:\n\n{cleanText}" }
                    }
                }
            },
            generationConfig = new
            {
                temperature = 0.1,
                responseMimeType = "application/json",
                responseSchema = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        title = new { type = "STRING" },
                        description = new { type = "STRING" },
                        category = new
                        {
                            type = "STRING",
                            @enum = new[] { "MainDish", "Soup", "Salad", "Breakfast", "Dessert", "Snack" }
                        },
                        servings = new { type = "INTEGER" },
                        preparationTimeMinutes = new { type = "INTEGER" },
                        cookingTimeMinutes = new { type = "INTEGER" },
                        instructions = new { type = "STRING" },
                        imageUrl = new { type = "STRING", nullable = true },
                        ingredients = new
                        {
                            type = "ARRAY",
                            items = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    name = new { type = "STRING" },
                                    quantity = new { type = "NUMBER" },
                                    unit = new { type = "STRING" },
                                    isOptional = new { type = "BOOLEAN" },
                                    groupName = new { type = "STRING" }
                                },
                                required = new[] { "name", "quantity", "unit", "isOptional", "groupName" }
                            }
                        },
                        steps = new
                        {
                            type = "ARRAY",
                            items = new
                            {
                                type = "OBJECT",
                                properties = new
                                {
                                    groupName = new { type = "STRING" },
                                    instruction = new { type = "STRING" },
                                    thermomixSettings = new { type = "STRING", nullable = true }
                                },
                                required = new[] { "groupName", "instruction" }
                            }
                        }
                    },
                    required = new[]
                    {
                        "title",
                        "description",
                        "category",
                        "servings",
                        "preparationTimeMinutes",
                        "cookingTimeMinutes",
                        "instructions",
                        "ingredients",
                        "steps"
                    }
                }
            }
        };
    }

    private static string? ExtractModelText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates)
            || candidates.ValueKind != JsonValueKind.Array
            || candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var content)
            || !content.TryGetProperty("parts", out var parts)
            || parts.ValueKind != JsonValueKind.Array
            || parts.GetArrayLength() == 0)
        {
            return null;
        }

        foreach (var part in parts.EnumerateArray())
        {
            if (part.TryGetProperty("thought", out var thoughtProp) && thoughtProp.ValueKind == JsonValueKind.True)
            {
                continue;
            }

            if (part.TryGetProperty("text", out var textProp))
            {
                string? text = textProp.GetString();
                if (!string.IsNullOrWhiteSpace(text))
                {
                    return text;
                }
            }
        }

        return null;
    }

    private static CreateRecipeDto MapToCreateRecipeDto(
        GeminiRecipePayload payload,
        string? ogImageUrl,
        string? sourceUrl)
    {
        RecipeCategory category = Enum.TryParse<RecipeCategory>(payload.Category, ignoreCase: true, out var parsedCategory)
            ? parsedCategory
            : RecipeCategory.MainDish;

        int servings = payload.Servings > 0 ? payload.Servings : 4;
        int prepTime = payload.PreparationTimeMinutes >= 0 ? payload.PreparationTimeMinutes : 15;
        int cookTime = payload.CookingTimeMinutes >= 0 ? payload.CookingTimeMinutes : 30;

        string? imageUrl = !string.IsNullOrWhiteSpace(payload.ImageUrl)
            ? payload.ImageUrl.Trim()
            : ogImageUrl;

        List<RecipeIngredientDto> ingredients = [];
        if (payload.Ingredients is not null)
        {
            foreach (var ing in payload.Ingredients)
            {
                if (string.IsNullOrWhiteSpace(ing.Name))
                {
                    continue;
                }

                decimal quantity = ing.Quantity > 0 ? ing.Quantity : 1;
                string unit = string.IsNullOrWhiteSpace(ing.Unit) ? "Stk" : ing.Unit.Trim();
                string groupName = ing.GroupName?.Trim() ?? string.Empty;
                ingredients.Add(new RecipeIngredientDto(Guid.NewGuid(), ing.Name.Trim(), quantity, unit, ing.IsOptional, groupName));
            }
        }

        List<RecipeStepDto> steps = [];
        if (payload.Steps is not null)
        {
            int stepNumber = 1;
            foreach (var step in payload.Steps)
            {
                if (string.IsNullOrWhiteSpace(step.Instruction))
                {
                    continue;
                }

                steps.Add(new RecipeStepDto(
                    Guid.NewGuid(),
                    stepNumber++,
                    step.GroupName?.Trim() ?? string.Empty,
                    step.Instruction.Trim(),
                    string.IsNullOrWhiteSpace(step.ThermomixSettings) ? null : step.ThermomixSettings.Trim()));
            }
        }

        string instructions = !string.IsNullOrWhiteSpace(payload.Instructions)
            ? payload.Instructions.Trim()
            : string.Join("\n\n", steps.Select(s => $"{s.StepNumber}. {s.Instruction}"));

        return new CreateRecipeDto(
            payload.Title.Trim(),
            payload.Description?.Trim() ?? string.Empty,
            category,
            servings,
            prepTime,
            cookTime,
            instructions,
            imageUrl,
            sourceUrl,
            !string.IsNullOrWhiteSpace(sourceUrl) ? RecipeSourceType.UrlImport : RecipeSourceType.HtmlImport,
            ingredients,
            steps
        );
    }

    private sealed class GeminiRecipePayload
    {
        public string Title { get; set; } = string.Empty;

        public string? Description { get; set; }

        public string? Category { get; set; }

        public int Servings { get; set; } = 4;

        public int PreparationTimeMinutes { get; set; } = 15;

        public int CookingTimeMinutes { get; set; } = 30;

        public string? Instructions { get; set; }

        public string? ImageUrl { get; set; }

        public List<GeminiIngredientPayload>? Ingredients { get; set; }

        public List<GeminiStepPayload>? Steps { get; set; }
    }

    private sealed class GeminiIngredientPayload
    {
        public string Name { get; set; } = string.Empty;

        public decimal Quantity { get; set; } = 1;

        public string? Unit { get; set; }

        public bool IsOptional { get; set; }

        public string? GroupName { get; set; }
    }

    private sealed class GeminiStepPayload
    {
        public string? GroupName { get; set; }

        public string Instruction { get; set; } = string.Empty;

        public string? ThermomixSettings { get; set; }
    }
}
