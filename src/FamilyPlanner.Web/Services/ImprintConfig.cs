namespace FamilyPlanner.Web.Services;

/// <summary>
/// Konfiguration für die dynamische Impressumsseite (überschreibbar über Environment-Variablen wie Imprint__Name).
/// </summary>
public sealed class ImprintConfig
{
    public const string SectionName = "Imprint";

    public bool Enabled { get; set; }

    public string Name { get; set; } = string.Empty;

    public string Street { get; set; } = string.Empty;

    public string PostalCodeCity { get; set; } = string.Empty;

    public string Country { get; set; } = "Deutschland";

    public string Email { get; set; } = string.Empty;

    public string Phone { get; set; } = string.Empty;

    public string Note { get; set; } = "Privat betriebene, nicht-kommerzielle Anwendung zur Familienorganisation.";
}
