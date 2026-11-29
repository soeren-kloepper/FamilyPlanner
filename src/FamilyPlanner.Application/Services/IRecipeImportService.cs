using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IRecipeImportService
{
    Task<CreateRecipeDto> ImportFromUrlAsync(string url, CancellationToken cancellationToken = default);

    Task<CreateRecipeDto> ImportFromHtmlAsync(string html, string? sourceUrl = null, CancellationToken cancellationToken = default);
}
