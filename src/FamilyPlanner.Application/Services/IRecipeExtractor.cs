using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

/// <summary>
/// Strategie-Schnittstelle zur Extraktion von Rezeptdaten aus HTML-Inhalten.
/// </summary>
public interface IRecipeExtractor
{
    int Priority { get; }

    bool CanHandle(string html);

    Task<CreateRecipeDto?> ExtractAsync(string html, string? sourceUrl, CancellationToken cancellationToken = default);
}
