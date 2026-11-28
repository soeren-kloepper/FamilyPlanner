using FamilyPlanner.Application.DTOs;

namespace FamilyPlanner.Application.Services;

public interface IRecipeImportService
{
    Task<CreateRecipeDto> ImportFromUrlAsync(string url, CancellationToken cancellationToken = default);

    CreateRecipeDto ImportFromHtml(string html, string? sourceUrl = null);
}
