namespace FamilyPlanner.Infrastructure.External.Gemini;

/// <summary>
/// Konfigurationsoptionen für die Google Gemini LLM-Anbindung.
/// </summary>
public sealed class GeminiConfig
{
    public const string SectionName = "Gemini";

    public string ApiKey { get; set; } = string.Empty;

    public string Model { get; set; } = "gemini-2.5-flash";

    public string BaseUrl { get; set; } = "https://generativelanguage.googleapis.com/v1beta";

    public bool Enabled { get; set; } = true;

    public int MaxInputCharacters { get; set; } = 30000;

    public int TimeoutSeconds { get; set; } = 30;
}
