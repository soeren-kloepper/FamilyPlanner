using FamilyPlanner.Application.Common.Interfaces;

namespace FamilyPlanner.Web.Services;

/// <summary>
/// Lädt externe Rezeptbilder via HTTP herunter und legt sie lokal unter wwwroot/uploads/recipes ab.
/// </summary>
public sealed class RecipeImageStorageService : IRecipeImageStorageService
{
    private const long MaxImageBytes = 10 * 1024 * 1024;
    private static readonly HashSet<string> AllowedExtensions = [".jpg", ".jpeg", ".png", ".webp", ".gif"];

    private readonly HttpClient _httpClient;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<RecipeImageStorageService> _logger;

    public RecipeImageStorageService(
        HttpClient httpClient,
        IWebHostEnvironment env,
        ILogger<RecipeImageStorageService> logger)
    {
        _httpClient = httpClient;
        _httpClient.Timeout = TimeSpan.FromSeconds(15);
        _env = env;
        _logger = logger;
    }

    public async Task<string?> EnsureLocalImageAsync(string? imageUrl, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
        {
            return null;
        }

        string trimmed = imageUrl.Trim();
        if (trimmed.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return trimmed;
        }

        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            return trimmed;
        }

        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64) FamilyPlannerBot/1.0");

            using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Rezeptbild konnte nicht heruntergeladen werden ({StatusCode}): {Url}", response.StatusCode, trimmed);
                return trimmed;
            }

            if (response.Content.Headers.ContentLength is > MaxImageBytes)
            {
                _logger.LogWarning("Rezeptbild überschreitet die maximale Größe von 10 MB: {Url}", trimmed);
                return trimmed;
            }

            string? mediaType = response.Content.Headers.ContentType?.MediaType;
            string extension = ResolveExtension(mediaType, uri);

            byte[] bytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            if (bytes.Length == 0 || bytes.Length > MaxImageBytes)
            {
                return trimmed;
            }

            string webRoot = string.IsNullOrWhiteSpace(_env.WebRootPath)
                ? Path.Combine(_env.ContentRootPath, "wwwroot")
                : _env.WebRootPath;

            string uploadDir = Path.Combine(webRoot, "uploads", "recipes");
            Directory.CreateDirectory(uploadDir);

            string safeFileName = $"{Guid.NewGuid():N}{extension}";
            string fullPath = Path.Combine(uploadDir, safeFileName);
            await File.WriteAllBytesAsync(fullPath, bytes, cancellationToken);

            string localPath = $"/uploads/recipes/{safeFileName}";
            _logger.LogInformation("Rezeptbild lokal gespeichert: {Url} -> {LocalPath}", trimmed, localPath);
            return localPath;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Fehler beim lokalen Speichern des Rezeptbildes von {Url}", trimmed);
            return trimmed;
        }
    }

    private static string ResolveExtension(string? mediaType, Uri uri)
    {
        if (!string.IsNullOrWhiteSpace(mediaType))
        {
            string normalized = mediaType.ToLowerInvariant();
            if (normalized.Contains("png")) return ".png";
            if (normalized.Contains("webp")) return ".webp";
            if (normalized.Contains("gif")) return ".gif";
            if (normalized.Contains("jpeg") || normalized.Contains("jpg")) return ".jpg";
        }

        string urlExt = Path.GetExtension(uri.AbsolutePath).ToLowerInvariant();
        return AllowedExtensions.Contains(urlExt) ? urlExt : ".jpg";
    }
}
