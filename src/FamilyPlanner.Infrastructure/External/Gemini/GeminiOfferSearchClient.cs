using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Domain.Entities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FamilyPlanner.Infrastructure.External.Gemini;

/// <summary>
/// Nutzt die Google Gemini API mit Google Search Grounding, um aktuelle Supermarkt-Angebote für Einkaufslisten-Artikel zu finden.
/// </summary>
public sealed class GeminiOfferSearchClient : IGeminiOfferSearchClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;
    private readonly GeminiConfig _config;
    private readonly ILogger<GeminiOfferSearchClient> _logger;

    public GeminiOfferSearchClient(
        HttpClient httpClient,
        IOptions<GeminiConfig> config,
        ILogger<GeminiOfferSearchClient> logger)
    {
        _httpClient = httpClient;
        _config = config.Value;
        _logger = logger;
    }

    public bool IsConfigured => _config.Enabled && !string.IsNullOrWhiteSpace(_config.ApiKey);

    public async Task<List<ShoppingOfferMatch>> FindBestOffersAsync(
        IReadOnlyList<ShoppingListItem> items,
        IReadOnlyList<string> supermarkets,
        string? postalCode,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured || items.Count == 0 || supermarkets.Count == 0)
        {
            return [];
        }

        // Nach Artikelnamen gruppieren, damit doppelte Einträge aus der Wochenplanung nicht mehrfach gesucht werden
        var uniqueByName = items
            .GroupBy(i => i.Name.Trim(), StringComparer.OrdinalIgnoreCase)
            .Select(g => new { Representative = g.First(), AllIds = g.Select(x => x.Id).ToList() })
            .ToList();

        var chunks = uniqueByName.Chunk(8).ToList();
        using var concurrency = new SemaphoreSlim(3);

        var chunkTasks = chunks.Select(async chunk =>
        {
            await concurrency.WaitAsync(cancellationToken);
            try
            {
                var repItems = chunk.Select(c => c.Representative).ToList();
                var repMatches = await FindOffersForChunkAsync(repItems, supermarkets, postalCode, cancellationToken);

                List<ShoppingOfferMatch> expanded = [];
                foreach (var match in repMatches)
                {
                    var group = chunk.FirstOrDefault(c => c.Representative.Id == match.ShoppingListItemId);
                    if (group is null)
                    {
                        continue;
                    }

                    foreach (Guid id in group.AllIds)
                    {
                        expanded.Add(match with { ShoppingListItemId = id });
                    }
                }

                return expanded;
            }
            finally
            {
                concurrency.Release();
            }
        });

        var results = await Task.WhenAll(chunkTasks);
        return results.SelectMany(r => r).ToList();
    }

    private async Task<List<ShoppingOfferMatch>> FindOffersForChunkAsync(
        IReadOnlyList<ShoppingListItem> items,
        IReadOnlyList<string> supermarkets,
        string? postalCode,
        CancellationToken cancellationToken)
    {
        string endpoint = $"{_config.BaseUrl.TrimEnd('/')}/models/{_config.Model}:generateContent";
        string prompt = BuildPrompt(items, supermarkets, postalCode);

        var requestBody = new
        {
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[]
                    {
                        new { text = prompt }
                    }
                }
            },
            tools = new object[]
            {
                new { google_search = new { } }
            },
            generationConfig = new
            {
                temperature = 0.1
            }
        };

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Max(90, _config.TimeoutSeconds)));

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint)
            {
                Content = JsonContent.Create(requestBody)
            };
            request.Headers.Add("x-goog-api-key", _config.ApiKey);

            _logger.LogInformation("Suche aktuelle Angebote über Google Gemini ({Model}) für {ItemCount} Artikel in {MarketCount} Märkten.",
                _config.Model, items.Count, supermarkets.Count);

            using var response = await _httpClient.SendAsync(request, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                string errorBody = await response.Content.ReadAsStringAsync(timeoutCts.Token);
                _logger.LogWarning("Google Gemini Offer-Search antwortete mit Statuscode {StatusCode}: {ErrorBody}",
                    response.StatusCode, errorBody);
                return [];
            }

            JsonElement jsonResponse = await response.Content.ReadFromJsonAsync<JsonElement>(timeoutCts.Token);
            string? modelText = ExtractModelText(jsonResponse);
            if (string.IsNullOrWhiteSpace(modelText))
            {
                _logger.LogWarning("Google Gemini Offer-Search lieferte keinen verwertbaren Text zurück.");
                return [];
            }

            List<string> groundingUrls = ExtractGroundingUrls(jsonResponse);
            string jsonPayload = StripCodeFences(modelText);

            var parsed = JsonSerializer.Deserialize<List<GeminiOfferResultItem>>(jsonPayload, JsonOptions);
            if (parsed is null || parsed.Count == 0)
            {
                return [];
            }

            HashSet<Guid> validItemIds = items.Select(i => i.Id).ToHashSet();
            List<ShoppingOfferMatch> matches = [];

            foreach (var entry in parsed)
            {
                if (!Guid.TryParse(entry.ItemId, out Guid itemId) || !validItemIds.Contains(itemId))
                {
                    continue;
                }

                if (string.IsNullOrWhiteSpace(entry.Market) || string.IsNullOrWhiteSpace(entry.Price))
                {
                    continue;
                }

                string? offerUrl = NormalizeUrl(entry.OfferUrl);
                if (string.IsNullOrWhiteSpace(offerUrl) && groundingUrls.Count > 0)
                {
                    offerUrl = groundingUrls.FirstOrDefault(u =>
                        u.Contains(entry.Market.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? entry.Market, StringComparison.OrdinalIgnoreCase))
                        ?? groundingUrls[0];
                }

                matches.Add(new ShoppingOfferMatch(
                    itemId,
                    entry.Market.Trim(),
                    string.IsNullOrWhiteSpace(entry.OfferTitle) ? entry.Market.Trim() : entry.OfferTitle.Trim(),
                    entry.Price.Trim(),
                    offerUrl));
            }

            return matches;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning("Google Gemini Offer-Search hat das Zeitlimit überschritten.");
            return [];
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogError(ex, "Fehler bei der Angebotssuche über Google Gemini.");
            return [];
        }
    }

    private static string BuildPrompt(
        IReadOnlyList<ShoppingListItem> items,
        IReadOnlyList<string> supermarkets,
        string? postalCode)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"Heute ist der {DateTime.Today:dd.MM.yyyy}.");
        sb.AppendLine("Suche online nach aktuell gültigen Wochenangeboten (diese Woche) für folgende Supermärkte in Deutschland:");
        sb.AppendLine($"Supermärkte: {string.Join(", ", supermarkets)}");
        if (!string.IsNullOrWhiteSpace(postalCode))
        {
            sb.AppendLine($"Region / Postleitzahl: {postalCode.Trim()}");
        }

        sb.AppendLine();
        sb.AppendLine("Prüfe für jeden der folgenden Einkaufslisten-Artikel, ob es ein aktuelles Angebot in einem der genannten Märkte gibt, und wähle pro Artikel das beste (günstigste) Angebot:");
        foreach (var item in items)
        {
            sb.AppendLine($"- itemId: \"{item.Id}\", Artikel: \"{item.Name}\" ({item.Quantity} {item.Unit})");
        }

        sb.AppendLine();
        sb.AppendLine("Antworte AUSSCHLIESSLICH mit einem gültigen JSON-Array (ohne Markdown-Erklärung davor oder danach).");
        sb.AppendLine("Nimm nur Artikel in das Array auf, für die du tatsächlich ein aktuelles Angebot gefunden hast:");
        sb.AppendLine("[");
        sb.AppendLine("  {");
        sb.AppendLine("    \"itemId\": \"<die exakte itemId aus der Liste>\",");
        sb.AppendLine("    \"market\": \"<Name des Supermarkts>\",");
        sb.AppendLine("    \"offerTitle\": \"<konkreter Angebotsname / Produktbezeichnung inkl. Menge>\",");
        sb.AppendLine("    \"price\": \"<Preis z.B. 1,99 €>\",");
        sb.AppendLine("    \"offerUrl\": \"<direkte https-URL zur Angebots-/Prospektseite>\"");
        sb.AppendLine("  }");
        sb.AppendLine("]");

        return sb.ToString();
    }

    private static string? ExtractModelText(JsonElement root)
    {
        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return null;
        }

        var firstCandidate = candidates[0];
        if (!firstCandidate.TryGetProperty("content", out var content) ||
            !content.TryGetProperty("parts", out var parts) ||
            parts.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var part in parts.EnumerateArray())
        {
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

    private static List<string> ExtractGroundingUrls(JsonElement root)
    {
        List<string> urls = [];
        if (!root.TryGetProperty("candidates", out var candidates) ||
            candidates.ValueKind != JsonValueKind.Array ||
            candidates.GetArrayLength() == 0)
        {
            return urls;
        }

        if (!candidates[0].TryGetProperty("groundingMetadata", out var metadata) ||
            !metadata.TryGetProperty("groundingChunks", out var chunks) ||
            chunks.ValueKind != JsonValueKind.Array)
        {
            return urls;
        }

        foreach (var chunk in chunks.EnumerateArray())
        {
            if (chunk.TryGetProperty("web", out var web) &&
                web.TryGetProperty("uri", out var uriProp))
            {
                string? uri = NormalizeUrl(uriProp.GetString());
                if (!string.IsNullOrWhiteSpace(uri))
                {
                    urls.Add(uri);
                }
            }
        }

        return urls;
    }

    private static string StripCodeFences(string raw)
    {
        string trimmed = raw.Trim();
        if (trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            int firstNewline = trimmed.IndexOf('\n');
            if (firstNewline >= 0)
            {
                trimmed = trimmed[(firstNewline + 1)..];
            }

            if (trimmed.EndsWith("```", StringComparison.Ordinal))
            {
                trimmed = trimmed[..^3];
            }
        }

        int arrayStart = trimmed.IndexOf('[');
        int arrayEnd = trimmed.LastIndexOf(']');
        if (arrayStart >= 0 && arrayEnd > arrayStart)
        {
            return trimmed[arrayStart..(arrayEnd + 1)];
        }

        return trimmed.Trim();
    }

    private static string? NormalizeUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        string trimmed = url.Trim();
        return Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) &&
               (parsed.Scheme == Uri.UriSchemeHttp || parsed.Scheme == Uri.UriSchemeHttps)
            ? parsed.ToString()
            : null;
    }

    private sealed class GeminiOfferResultItem
    {
        [JsonPropertyName("itemId")]
        public string? ItemId { get; set; }

        [JsonPropertyName("market")]
        public string? Market { get; set; }

        [JsonPropertyName("offerTitle")]
        public string? OfferTitle { get; set; }

        [JsonPropertyName("price")]
        public string? Price { get; set; }

        [JsonPropertyName("offerUrl")]
        public string? OfferUrl { get; set; }
    }
}
