using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Json;
using FamilyPlanner.Application;
using FamilyPlanner.Application.Common.Interfaces;
using FamilyPlanner.Domain.Entities;
using FamilyPlanner.Infrastructure;
using FamilyPlanner.Infrastructure.Persistence;
using FamilyPlanner.Shared.Hubs;
using FamilyPlanner.Web.Components;
using FamilyPlanner.Web.EndpointDefinitions;
using FamilyPlanner.Web.Hubs;
using FamilyPlanner.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// Layer Abhängigkeiten registrieren (Clean Architecture)
builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

// Blazor WebAssembly Host
builder.Services.AddRazorComponents()
    .AddInteractiveWebAssemblyComponents();

// SignalR ausschließlich für Push-Nachrichten
builder.Services.AddSignalR();
builder.Services.AddSingleton<IPushNotificationService, PushNotificationService>();
builder.Services.AddHttpClient<IRecipeImageStorageService, RecipeImageStorageService>();

// Aktueller Benutzer, Mandantenkontext & JWT Bearer Token Service
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserContext, CurrentUserContext>();
builder.Services.AddSingleton<JwtTokenService>();
builder.Services.Configure<ImprintConfig>(builder.Configuration.GetSection(ImprintConfig.SectionName));

// JWT Bearer Authentifizierung für die App + Google OAuth 2.0 ausschließlich für Kalender-Sync
string googleClientId = builder.Configuration["GoogleCalendar:ClientId"] ?? string.Empty;
string googleClientSecret = builder.Configuration["GoogleCalendar:ClientSecret"] ?? string.Empty;

builder.Services.AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerAuthenticationHandler.SchemeName;
        options.DefaultChallengeScheme = JwtBearerAuthenticationHandler.SchemeName;
    })
    .AddScheme<AuthenticationSchemeOptions, JwtBearerAuthenticationHandler>(JwtBearerAuthenticationHandler.SchemeName, _ => { })
    .AddCookie("GoogleTempCookie", options =>
    {
        options.ExpireTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddOAuth("Google", options =>
    {
        options.SignInScheme = "GoogleTempCookie";
        options.ClientId = string.IsNullOrWhiteSpace(googleClientId) ? "not-configured" : googleClientId;
        options.ClientSecret = string.IsNullOrWhiteSpace(googleClientSecret) ? "not-configured" : googleClientSecret;
        options.CallbackPath = "/signin-google";
        options.AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
        options.TokenEndpoint = "https://oauth2.googleapis.com/token";
        options.UserInformationEndpoint = "https://www.googleapis.com/oauth2/v2/userinfo";
        options.SaveTokens = true;

        options.Scope.Clear();
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.Scope.Add("https://www.googleapis.com/auth/calendar");

        options.Events.OnRedirectToAuthorizationEndpoint = context =>
        {
            string separator = context.RedirectUri.Contains('?') ? "&" : "?";
            context.Response.Redirect($"{context.RedirectUri}{separator}access_type=offline&prompt=consent");
            return Task.CompletedTask;
        };

        options.Events.OnCreatingTicket = async context =>
        {
            if (!context.Properties.Items.TryGetValue("fp_user_id", out string? userIdStr) ||
                !Guid.TryParse(userIdStr, out Guid userId))
            {
                throw new InvalidOperationException("Fehlende Benutzer-Zuordnung für Google Kalender Verknüpfung.");
            }

            using HttpRequestMessage request = new(HttpMethod.Get, context.Options.UserInformationEndpoint);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", context.AccessToken);

            using HttpResponseMessage response = await context.Backchannel.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, context.HttpContext.RequestAborted);
            response.EnsureSuccessStatusCode();

            using JsonDocument userJson = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(context.HttpContext.RequestAborted));
            JsonElement root = userJson.RootElement;

            string googleId = root.TryGetProperty("id", out var idProp) ? idProp.GetString() ?? string.Empty : string.Empty;
            string googleEmail = (root.TryGetProperty("email", out var emailProp) ? emailProp.GetString() ?? string.Empty : string.Empty).Trim().ToLowerInvariant();

            AppDbContext db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            User? user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId, context.HttpContext.RequestAborted);
            if (user is null)
            {
                throw new InvalidOperationException("Benutzer für Google Kalender Verknüpfung nicht gefunden.");
            }

            user.GoogleSubjectId = string.IsNullOrWhiteSpace(googleId) ? user.GoogleSubjectId : googleId;
            user.GoogleAccessToken = context.AccessToken;
            if (!string.IsNullOrWhiteSpace(context.RefreshToken))
            {
                user.GoogleRefreshToken = context.RefreshToken;
            }

            user.GoogleTokenExpiresAt = context.ExpiresIn.HasValue
                ? DateTime.UtcNow.Add(context.ExpiresIn.Value)
                : DateTime.UtcNow.AddHours(1);

            await db.SaveChangesAsync(context.HttpContext.RequestAborted);

            // Primären persönlichen Google Kalender automatisch verknüpfen
            if (user.FamilyGroupId.HasValue)
            {
                Guid groupId = user.FamilyGroupId.Value;
                bool hasPrimary = await db.LinkedCalendars.AnyAsync(
                    c => c.FamilyGroupId == groupId && c.OwnerUserId == user.Id && c.GoogleCalendarId == "primary",
                    context.HttpContext.RequestAborted);

                if (!hasPrimary)
                {
                    FamilyMember? member = user.FamilyMemberId.HasValue
                        ? await db.FamilyMembers.FirstOrDefaultAsync(m => m.Id == user.FamilyMemberId.Value, context.HttpContext.RequestAborted)
                        : null;

                    db.LinkedCalendars.Add(new LinkedCalendar
                    {
                        FamilyGroupId = groupId,
                        OwnerUserId = user.Id,
                        FamilyMemberId = user.FamilyMemberId,
                        GoogleCalendarId = "primary",
                        Name = $"{(string.IsNullOrWhiteSpace(user.FirstName) ? googleEmail : user.FirstName)} (Persönlich)",
                        ColorHex = member?.ColorHex ?? "#4CAF50",
                        IsShared = false,
                        IsReadOnly = false,
                        IsEnabled = true
                    });
                    await db.SaveChangesAsync(context.HttpContext.RequestAborted);
                }
            }

            ClaimsIdentity identity = context.Identity!;
            identity.AddClaim(new Claim(ClaimTypes.NameIdentifier, user.Id.ToString()));
        };
    });

builder.Services.AddAuthorization();

// Reverse-Proxy-Header (X-Forwarded-Proto / X-Forwarded-Host) für HTTPS-OAuth-Redirects auswerten
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto | ForwardedHeaders.XForwardedHost;
    options.KnownIPNetworks.Clear();
    options.KnownProxies.Clear();
});

// Endpoint Definitions für REST-API & Auth
builder.Services.AddEndpointDefinitions(typeof(AuthenticationEndpointDefinition));

var app = builder.Build();

// Datenbank initialisieren und Beispieldaten laden
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    try
    {
        var dbContext = services.GetRequiredService<AppDbContext>();
        await DbInitializer.InitializeAsync(dbContext, logger);
    }
    catch (Exception ex)
    {
        logger.LogError(ex, "Fehler bei der Datenbankinitialisierung.");
    }
}

// Pipeline konfigurieren
app.UseForwardedHeaders();

if (app.Environment.IsDevelopment())
{
    // Deaktiviert, da der .NET-10-WASM-Debug-Proxy beim F5-Start in Edge/Chrome zu STATUS_ACCESS_VIOLATION/Freezes führt
    // app.UseWebAssemblyDebugging();
}
else
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseAntiforgery();

app.UseAuthentication();
app.UseAuthorization();

app.MapStaticAssets();
// Blazor-WASM-Shell (prerender: false) anonym ausliefern, da JWT-Tokens im Browser-LocalStorage liegen.
// Clientseitige Routen-Autorisierung erfolgt über AuthorizeRouteView, serverseitige Daten sind über API/Hubs geschützt.
app.MapRazorComponents<App>()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(FamilyPlanner.Client._Imports).Assembly)
    .AllowAnonymous();

app.MapHub<NotificationHub>("/hubs/notifications");
app.UseEndpointDefinitions();

app.Run();
