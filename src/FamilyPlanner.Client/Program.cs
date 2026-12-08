using System.Globalization;
using Blazored.LocalStorage;
using FamilyPlanner.Application.Services;
using FamilyPlanner.Client.Services;
using FamilyPlanner.Client.Services.Api;
using FamilyPlanner.Web.Services;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor;
using MudBlazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

CultureInfo deCulture = new("de-DE");
CultureInfo.DefaultThreadCurrentCulture = deCulture;
CultureInfo.DefaultThreadCurrentUICulture = deCulture;

// Authentifizierung über JWT Bearer + Refresh Token
builder.Services.AddBlazoredLocalStorage();
builder.Services.AddScoped<ClientAuthService>();
builder.Services.AddScoped<BearerTokenHandler>();

// HttpClient mit automatischem Bearer-Token & Refresh-Handler
builder.Services.AddScoped(sp =>
{
    var handler = sp.GetRequiredService<BearerTokenHandler>();
    handler.InnerHandler = new HttpClientHandler();
    return new HttpClient(handler)
    {
        BaseAddress = new Uri(builder.HostEnvironment.BaseAddress)
    };
});

builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<BearerAuthenticationStateProvider>();
builder.Services.AddScoped<AuthenticationStateProvider>(sp =>
    sp.GetRequiredService<BearerAuthenticationStateProvider>());

// REST API Client-Services
builder.Services.AddScoped<IDashboardService, ApiDashboardService>();
builder.Services.AddScoped<ICalendarService, ApiCalendarService>();
builder.Services.AddScoped<IFamilyGroupService, ApiFamilyGroupService>();
builder.Services.AddScoped<IFamilyMemberService, ApiFamilyMemberService>();
builder.Services.AddScoped<IShoppingListService, ApiShoppingListService>();
builder.Services.AddScoped<IShoppingSettingsService, ApiShoppingSettingsService>();
builder.Services.AddScoped<IPantryService, ApiPantryService>();
builder.Services.AddScoped<IUnitService, ApiUnitService>();
builder.Services.AddScoped<IRecipeService, ApiRecipeService>();
builder.Services.AddScoped<IRecipeListService, ApiRecipeListService>();
builder.Services.AddScoped<IRecipeImportService, ApiRecipeImportService>();
builder.Services.AddScoped<IMealPlanningService, ApiMealPlanningService>();
builder.Services.AddScoped<ITimetableService, ApiTimetableService>();

// SignalR-Client nur für Push-Nachrichten
builder.Services.AddScoped<PushNotificationClientService>();

// MudBlazor & Theme
builder.Services.AddSingleton<AppColors>();
builder.Services.AddScoped<ThemeService>();

builder.Services.AddMudServices(config =>
{
    config.SnackbarConfiguration.PositionClass = Defaults.Classes.Position.BottomRight;
    config.SnackbarConfiguration.PreventDuplicates = false;
    config.SnackbarConfiguration.NewestOnTop = true;
    config.SnackbarConfiguration.ShowCloseIcon = true;
    config.SnackbarConfiguration.VisibleStateDuration = 4000;
});

WebAssemblyHost host = builder.Build();

// Gespeichertes Theme vor dem ersten Rendern aus dem LocalStorage laden
ThemeService themeService = host.Services.GetRequiredService<ThemeService>();
await themeService.InitializeAsync();

await host.RunAsync();
