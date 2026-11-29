using FamilyPlanner.Application.DTOs;
using Microsoft.Extensions.Logging;

namespace FamilyPlanner.Application.Services;

public sealed class RecipeImportService : IRecipeImportService
{
    private readonly HttpClient _httpClient;
    private readonly IEnumerable<IRecipeExtractor> _extractors;
    private readonly ILogger<RecipeImportService> _logger;

    public RecipeImportService(
        HttpClient httpClient,
        IEnumerable<IRecipeExtractor> extractors,
        ILogger<RecipeImportService> logger)
    {
        _httpClient = httpClient;
        _extractors = extractors;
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
        return await ImportFromHtmlAsync(html, url, cancellationToken);
    }

    public async Task<CreateRecipeDto> ImportFromHtmlAsync(string html, string? sourceUrl = null, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(html))
        {
            throw new ArgumentException("Das HTML darf nicht leer sein.", nameof(html));
        }

        var orderedExtractors = _extractors.OrderBy(e => e.Priority);

        foreach (var extractor in orderedExtractors)
        {
            if (!extractor.CanHandle(html))
            {
                continue;
            }

            string extractorName = extractor.GetType().Name;
            try
            {
                var result = await extractor.ExtractAsync(html, sourceUrl, cancellationToken);
                if (result is not null)
                {
                    _logger.LogInformation("Rezept erfolgreich mit {ExtractorName} (Priorität {Priority}) extrahiert.",
                        extractorName, extractor.Priority);
                    return result;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Extractor {ExtractorName} ist fehlgeschlagen. Nächster Fallback wird versucht.", extractorName);
            }
        }

        throw new InvalidOperationException("Aus dem HTML-Inhalt konnte kein Rezept extrahiert werden.");
    }
}
