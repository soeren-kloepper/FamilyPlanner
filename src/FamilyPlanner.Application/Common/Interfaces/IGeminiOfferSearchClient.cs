using FamilyPlanner.Domain.Entities;

namespace FamilyPlanner.Application.Common.Interfaces;

public sealed record ShoppingOfferMatch(
    Guid ShoppingListItemId,
    string Market,
    string OfferTitle,
    string Price,
    string? OfferUrl
);

/// <summary>
/// Sucht über Google Gemini (inkl. Google Search Grounding) nach aktuellen Supermarkt-Angeboten für Einkaufslisten-Artikel.
/// </summary>
public interface IGeminiOfferSearchClient
{
    bool IsConfigured { get; }

    Task<List<ShoppingOfferMatch>> FindBestOffersAsync(
        IReadOnlyList<ShoppingListItem> items,
        IReadOnlyList<string> supermarkets,
        string? postalCode,
        CancellationToken cancellationToken = default);
}
