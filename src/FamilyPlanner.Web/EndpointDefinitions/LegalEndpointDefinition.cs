using System.Net;
using System.Text;
using FamilyPlanner.Web.Services;
using Microsoft.Extensions.Options;

namespace FamilyPlanner.Web.EndpointDefinitions;

/// <summary>
/// Stellt öffentliche, serverseitig gerenderte HTML-Seiten für Datenschutz, Nutzungsbedingungen und Impressum bereit
/// (erforderlich u. a. für die Google OAuth-Verifizierung).
/// </summary>
public sealed class LegalEndpointDefinition : IEndpointDefinition
{
    public void DefineServices(IServiceCollection services)
    {
    }

    public void DefineEndpoints(WebApplication app)
    {
        app.MapGet("/datenschutz", (IOptions<ImprintConfig> options) =>
                Results.Content(BuildPrivacyHtml(options.Value.Enabled), "text/html; charset=utf-8"))
            .AllowAnonymous();

        app.MapGet("/nutzungsbedingungen", (IOptions<ImprintConfig> options) =>
                Results.Content(BuildTermsHtml(options.Value.Enabled), "text/html; charset=utf-8"))
            .AllowAnonymous();

        app.MapGet("/impressum", (IOptions<ImprintConfig> options) =>
            {
                if (!options.Value.Enabled)
                {
                    return Results.NotFound();
                }

                return Results.Content(BuildImprintHtml(options.Value), "text/html; charset=utf-8");
            })
            .AllowAnonymous();
    }

    private static string BuildPrivacyHtml(bool showImprint)
    {
        const string content = """
            <h1>Datenschutzerklärung</h1>
            <p class="subtitle">FamilyPlanner &middot; Stand: Dezember 2026</p>

            <h2>1. Überblick &amp; Verantwortlichkeit</h2>
            <p>
                <strong>FamilyPlanner</strong> ist eine privat betriebene, selbst gehostete Webanwendung zur
                Familienorganisation (Termine, Einkaufslisten, Rezepte, Vorratskammer, Essensplanung und Stundenpläne).
                Alle Daten werden ausschließlich auf dem eigenen Server gespeichert.
            </p>

            <h2>2. Welche Daten verarbeitet werden</h2>
            <ul>
                <li><strong>Kontodaten:</strong> Name, E-Mail-Adresse und ein kryptografisch gehashtes Passwort zur Anmeldung.</li>
                <li><strong>Planungsdaten:</strong> Von dir und deiner Familie eingetragene Termine, Rezepte, Einkaufslisten, Vorräte und Stundenpläne.</li>
                <li><strong>Technische Sitzungsdaten:</strong> JWT-Zugriffs- und Refresh-Tokens sowie technisch notwendige Cookies für den OAuth-Verbindungsaufbau.</li>
            </ul>

            <h2>3. Nutzung der Google Kalender API (Google OAuth 2.0)</h2>
            <p>
                Sofern du dein Benutzerkonto freiwillig mit deinem Google-Konto verknüpfst, fragt FamilyPlanner folgende
                Berechtigungen (Scopes) ab:
            </p>
            <ul>
                <li><code>openid</code>, <code>profile</code>, <code>email</code>: Zur eindeutigen Zuordnung deines Google-Kontos.</li>
                <li><code>https://www.googleapis.com/auth/calendar</code>: Zum Lesen, Erstellen, Aktualisieren und Löschen von Terminen in deinen ausgewählten Google-Kalendern.</li>
            </ul>
            <p>
                <strong>Verwendung &amp; Speicherung:</strong> Die erhaltenen OAuth-Tokens (Access- und Refresh-Token) werden
                ausschließlich in der lokalen Datenbank dieser Server-Instanz gespeichert, um Kalendertermine zwischen
                Google Kalender und FamilyPlanner zu synchronisieren.
            </p>
            <p>
                <strong>Google API Services User Data Policy (Limited Use):</strong> Die Nutzung und Weitergabe von
                Informationen, die über Google APIs empfangen werden, erfolgt ausschließlich zur Bereitstellung der
                Kalender-Synchronisationsfunktion in FamilyPlanner. Es findet kein Verkauf, keine Weitergabe an Dritte
                und keine Nutzung zu Werbe- oder Analysezwecken statt.
            </p>

            <h2>4. Widerruf &amp; Löschung</h2>
            <p>
                Du kannst die Verknüpfung mit deinem Google-Konto jederzeit in FamilyPlanner aufheben oder den Zugriff
                direkt in den Sicherheitseinstellungen deines Google-Kontos unter
                <a href="https://myaccount.google.com/permissions" target="_blank" rel="noopener">myaccount.google.com/permissions</a>
                widerrufen.
            </p>
            """;

        return WrapPage("Datenschutzerklärung – FamilyPlanner", content, showImprint);
    }

    private static string BuildTermsHtml(bool showImprint)
    {
        const string content = """
            <h1>Nutzungsbedingungen</h1>
            <p class="subtitle">FamilyPlanner &middot; Stand: Dezember 2026</p>

            <h2>1. Geltungsbereich</h2>
            <p>
                Diese Nutzungsbedingungen gelten für die Nutzung der privat betriebenen Webanwendung
                <strong>FamilyPlanner</strong> unter dieser Domain. Die Anwendung richtet sich ausschließlich an
                eingeladene bzw. autorisierte Mitglieder der jeweiligen Familiengruppe.
            </p>

            <h2>2. Zugangsdaten &amp; Pflichten</h2>
            <ul>
                <li>Jeder Benutzer ist verpflichtet, seine Zugangsdaten (Passwort) vertraulich zu behandeln.</li>
                <li>Die Nutzung ist nur mit einem gültigen Benutzerkonto zulässig.</li>
                <li>Die Verknüpfung eines Google-Kontos für die Kalendersynchronisation erfolgt freiwillig durch den jeweiligen Benutzer.</li>
            </ul>

            <h2>3. Verfügbarkeit &amp; Haftung</h2>
            <p>
                FamilyPlanner wird als private, selbst gehostete Anwendung „wie besehen“ (<em>as is</em>) ohne Anspruch auf
                ständige Verfügbarkeit betrieben. Eine Haftung für Datenverlust, Ausfälle oder Fehlfunktionen –
                einschließlich externer Schnittstellen wie Google Kalender – ist, soweit gesetzlich zulässig, ausgeschlossen.
            </p>

            <h2>4. Änderungen &amp; Beendigung</h2>
            <p>
                Der Betreiber dieser Instanz kann Funktionen jederzeit anpassen, einschränken oder Benutzerkonten
                beenden. Bei Fragen oder zur Löschung deines Kontos wende dich direkt an den Administrator dieser Instanz.
            </p>
            """;

        return WrapPage("Nutzungsbedingungen – FamilyPlanner", content, showImprint);
    }

    private static string BuildImprintHtml(ImprintConfig config)
    {
        StringBuilder sb = new();
        sb.AppendLine("<h1>Impressum</h1>");
        sb.AppendLine("<p class=\"subtitle\">FamilyPlanner &middot; Angaben gemäß &sect; 5 DDG</p>");

        bool hasAddress = !string.IsNullOrWhiteSpace(config.Name) ||
                          !string.IsNullOrWhiteSpace(config.Street) ||
                          !string.IsNullOrWhiteSpace(config.PostalCodeCity);

        sb.AppendLine("<h2>Verantwortlich für diese Instanz</h2>");
        if (hasAddress)
        {
            sb.Append("<p>");
            if (!string.IsNullOrWhiteSpace(config.Name))
            {
                sb.Append($"<strong>{WebUtility.HtmlEncode(config.Name)}</strong><br />");
            }
            if (!string.IsNullOrWhiteSpace(config.Street))
            {
                sb.Append($"{WebUtility.HtmlEncode(config.Street)}<br />");
            }
            if (!string.IsNullOrWhiteSpace(config.PostalCodeCity))
            {
                sb.Append($"{WebUtility.HtmlEncode(config.PostalCodeCity)}<br />");
            }
            if (!string.IsNullOrWhiteSpace(config.Country))
            {
                sb.Append($"{WebUtility.HtmlEncode(config.Country)}");
            }
            sb.AppendLine("</p>");
        }
        else
        {
            sb.AppendLine("<p>Es wurden noch keine Betreiberdaten hinterlegt (konfigurierbar über <code>Imprint__Name</code>, <code>Imprint__Street</code>, <code>Imprint__PostalCodeCity</code>).</p>");
        }

        if (!string.IsNullOrWhiteSpace(config.Email) || !string.IsNullOrWhiteSpace(config.Phone))
        {
            sb.AppendLine("<h2>Kontakt</h2>");
            sb.AppendLine("<p>");
            if (!string.IsNullOrWhiteSpace(config.Email))
            {
                string encodedEmail = WebUtility.HtmlEncode(config.Email);
                sb.Append($"E-Mail: <a href=\"mailto:{encodedEmail}\">{encodedEmail}</a><br />");
            }
            if (!string.IsNullOrWhiteSpace(config.Phone))
            {
                sb.Append($"Telefon: {WebUtility.HtmlEncode(config.Phone)}");
            }
            sb.AppendLine("</p>");
        }

        if (!string.IsNullOrWhiteSpace(config.Note))
        {
            sb.AppendLine("<h2>Hinweis</h2>");
            sb.AppendLine($"<p>{WebUtility.HtmlEncode(config.Note)}</p>");
        }

        return WrapPage("Impressum – FamilyPlanner", sb.ToString(), true);
    }

    private static string WrapPage(string title, string bodyContent, bool showImprint)
    {
        string imprintLink = showImprint ? "<a href=\"/impressum\">Impressum</a>" : string.Empty;
        return $$"""
            <!DOCTYPE html>
            <html lang="de">
            <head>
                <meta charset="utf-8" />
                <meta name="viewport" content="width=device-width, initial-scale=1.0" />
                <meta name="theme-color" content="#558B2F" />
                <title>{{title}}</title>
                <link rel="icon" type="image/svg+xml" href="/favicon.svg" />
                <style>
                    :root {
                        color-scheme: light dark;
                        --bg: #f6f8f5;
                        --card: #ffffff;
                        --text: #1f2937;
                        --muted: #6b7280;
                        --border: #e5e7eb;
                        --accent: #558B2F;
                    }
                    @media (prefers-color-scheme: dark) {
                        :root {
                            --bg: #121212;
                            --card: #1e1e1e;
                            --text: #f3f4f6;
                            --muted: #9ca3af;
                            --border: #2e2e2e;
                            --accent: #8BC34A;
                        }
                    }
                    * { box-sizing: border-box; }
                    body {
                        margin: 0;
                        padding: 2rem 1rem;
                        font-family: -apple-system, BlinkMacSystemFont, "Segoe UI", Roboto, sans-serif;
                        background: var(--bg);
                        color: var(--text);
                        line-height: 1.65;
                    }
                    main {
                        max-width: 760px;
                        margin: 0 auto;
                        background: var(--card);
                        border: 1px solid var(--border);
                        border-radius: 16px;
                        padding: 2rem;
                    }
                    h1 { margin: 0 0 0.25rem; font-size: 1.75rem; }
                    h2 { margin: 1.75rem 0 0.5rem; font-size: 1.15rem; color: var(--accent); }
                    .subtitle { margin: 0 0 1.5rem; color: var(--muted); font-size: 0.9rem; }
                    ul { padding-left: 1.25rem; }
                    li { margin-bottom: 0.4rem; }
                    a { color: var(--accent); }
                    code {
                        font-family: ui-monospace, SFMono-Regular, Menlo, monospace;
                        font-size: 0.88em;
                        padding: 0.1rem 0.35rem;
                        border-radius: 4px;
                        background: rgba(128, 128, 128, 0.15);
                    }
                    footer {
                        margin-top: 2rem;
                        padding-top: 1rem;
                        border-top: 1px solid var(--border);
                        display: flex;
                        gap: 1.25rem;
                        flex-wrap: wrap;
                        font-size: 0.9rem;
                    }
                </style>
            </head>
            <body>
                <main>
                    {{bodyContent}}
                    <footer>
                        <a href="/">Zurück zu FamilyPlanner</a>
                        <a href="/datenschutz">Datenschutzerklärung</a>
                        <a href="/nutzungsbedingungen">Nutzungsbedingungen</a>
                        {{imprintLink}}
                    </footer>
                </main>
            </body>
            </html>
            """;
    }
}
