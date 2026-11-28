namespace FamilyPlanner.Infrastructure.External.GoogleCalendar;

public sealed class GoogleCalendarConfig
{
    public const string SectionName = "GoogleCalendar";

    public string ClientId { get; set; } = string.Empty;

    public string ClientSecret { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;

    public bool EnableSimulation { get; set; } = true;
}
