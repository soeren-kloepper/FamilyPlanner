using Blazored.LocalStorage;
using Microsoft.Extensions.Logging;
using MudBlazor;
using MudBlazor.Utilities;

namespace FamilyPlanner.Web.Services;

/// <summary>
/// Verwaltet das App-Theme sowie die Persistierung der Dark-/Light-Mode-Auswahl im LocalStorage.
/// </summary>
public sealed class ThemeService
{
    public const string DarkModeStorageKey = "fp_dark_mode";

    private readonly AppColors _colors;
    private readonly ILocalStorageService _localStorage;
    private readonly ILogger<ThemeService>? _logger;
    private bool _isInitialized;

    public event Action? OnThemeChanged;

    public bool IsDarkMode => _colors.IsDarkMode;

    public MudTheme Theme { get; }

    public ThemeService(
        AppColors colors,
        ILocalStorageService localStorage,
        ILogger<ThemeService>? logger = null)
    {
        _colors = colors;
        _localStorage = localStorage;
        _logger = logger;

        Theme = new MudTheme
        {
            PaletteDark = new PaletteDark
            {
                Primary = new MudColor(AppColors.Primary),
                Secondary = new MudColor(AppColors.PrimaryLight),
                Tertiary = new MudColor("#00BCD4"),
                AppbarBackground = new MudColor(AppColors.BackgroundDark),
                AppbarText = new MudColor("#FFFFFF"),
                Background = new MudColor(AppColors.BackgroundDark),
                Surface = new MudColor(AppColors.SurfaceDark),
                DrawerBackground = new MudColor(AppColors.DrawerDark),
                DrawerText = new MudColor("#E0E0E0"),
                DrawerIcon = new MudColor("#9E9E9E"),
                TextPrimary = new MudColor("#F5F5F5"),
                TextSecondary = new MudColor("#BDBDBD"),
                ActionDefault = new MudColor("#9E9E9E"),
                Success = new MudColor(AppColors.Success),
                Info = new MudColor(AppColors.Info),
                Warning = new MudColor(AppColors.Warning),
                Error = new MudColor(AppColors.Error)
            },
            PaletteLight = new PaletteLight
            {
                Primary = new MudColor(AppColors.Primary),
                Secondary = new MudColor(AppColors.PrimaryLight),
                Tertiary = new MudColor("#00BCD4"),
                AppbarBackground = new MudColor(AppColors.SurfaceLight),
                AppbarText = new MudColor("#212121"),
                Background = new MudColor(AppColors.BackgroundLight),
                Surface = new MudColor(AppColors.SurfaceLight),
                DrawerBackground = new MudColor(AppColors.DrawerLight),
                DrawerText = new MudColor("#424242"),
                DrawerIcon = new MudColor("#616161"),
                TextPrimary = new MudColor("#212121"),
                TextSecondary = new MudColor("#757575"),
                ActionDefault = new MudColor("#616161"),
                Success = new MudColor(AppColors.Success),
                Info = new MudColor(AppColors.Info),
                Warning = new MudColor(AppColors.Warning),
                Error = new MudColor(AppColors.Error)
            },
            LayoutProperties = new LayoutProperties
            {
                DefaultBorderRadius = "12px",
                DrawerWidthLeft = "260px"
            },
            Typography = new Typography
            {
                Default = new DefaultTypography
                {
                    FontFamily = ["Roboto", "Helvetica", "Arial", "sans-serif"]
                },
                H4 = new H4Typography
                {
                    FontSize = "22px",
                    FontWeight = "600"
                },
                H5 = new H5Typography
                {
                    FontSize = "18px",
                    FontWeight = "600"
                },
                H6 = new H6Typography
                {
                    FontSize = "15px",
                    FontWeight = "500"
                },
                Body1 = new Body1Typography
                {
                    FontSize = "14px"
                },
                Body2 = new Body2Typography
                {
                    FontSize = "12px"
                },
                Button = new ButtonTypography
                {
                    FontSize = "13px",
                    TextTransform = "none"
                }
            }
        };
    }

    /// <summary>
    /// Lädt die gespeicherte Dark-/Light-Mode-Einstellung einmalig aus dem LocalStorage.
    /// </summary>
    public async Task InitializeAsync()
    {
        if (_isInitialized)
        {
            return;
        }

        try
        {
            bool? storedDarkMode = await _localStorage.GetItemAsync<bool?>(DarkModeStorageKey);
            _isInitialized = true;

            if (!storedDarkMode.HasValue)
            {
                _logger?.LogDebug("Keine gespeicherte Theme-Einstellung im LocalStorage vorhanden. Standardmodus bleibt aktiv.");
                return;
            }

            if (_colors.IsDarkMode != storedDarkMode.Value)
            {
                _colors.IsDarkMode = storedDarkMode.Value;
                OnThemeChanged?.Invoke();
            }

            _logger?.LogDebug("Theme-Einstellung aus dem LocalStorage geladen: DarkMode={isDarkMode}.", _colors.IsDarkMode);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Theme-Einstellung konnte nicht aus dem LocalStorage gelesen werden.");
        }
    }

    /// <summary>
    /// Setzt den gewünschten Darstellungsmodus und speichert die Einstellung dauerhaft im LocalStorage.
    /// </summary>
    public async Task SetDarkModeAsync(bool isDarkMode)
    {
        bool hasChanged = _colors.IsDarkMode != isDarkMode;
        _colors.IsDarkMode = isDarkMode;
        _isInitialized = true;

        await SaveDarkModeAsync(isDarkMode);

        if (hasChanged)
        {
            OnThemeChanged?.Invoke();
        }
    }

    /// <summary>
    /// Wechselt zwischen Dark Mode und Light Mode und speichert die neue Einstellung im LocalStorage.
    /// </summary>
    public Task ToggleDarkModeAsync()
    {
        return SetDarkModeAsync(!_colors.IsDarkMode);
    }

    private async Task SaveDarkModeAsync(bool isDarkMode)
    {
        try
        {
            await _localStorage.SetItemAsync(DarkModeStorageKey, isDarkMode);
            _logger?.LogDebug("Theme-Einstellung im LocalStorage gespeichert: DarkMode={isDarkMode}.", isDarkMode);
        }
        catch (Exception ex)
        {
            _logger?.LogWarning(ex, "Theme-Einstellung konnte nicht im LocalStorage gespeichert werden.");
        }
    }
}
