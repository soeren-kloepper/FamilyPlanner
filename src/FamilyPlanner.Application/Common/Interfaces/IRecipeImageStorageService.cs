namespace FamilyPlanner.Application.Common.Interfaces;

/// <summary>
/// Lädt externe Rezeptbilder herunter und speichert sie lokal, damit Rezepte dauerhaft unabhängig von externen URLs bleiben.
/// </summary>
public interface IRecipeImageStorageService
{
    Task<string?> EnsureLocalImageAsync(string? imageUrl, CancellationToken cancellationToken = default);
}
