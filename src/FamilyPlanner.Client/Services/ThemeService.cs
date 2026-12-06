using MudBlazor;
using MudBlazor.Utilities;

namespace FamilyPlanner.Web.Services;

public sealed class ThemeService
{
    private readonly AppColors _colors;

    public event Action? OnThemeChanged;

    public bool IsDarkMode
    {
        get => _colors.IsDarkMode;
        set
        {
            if (_colors.IsDarkMode != value)
            {
                _colors.IsDarkMode = value;
                OnThemeChanged?.Invoke();
            }
        }
    }

    public MudTheme Theme { get; }

    public ThemeService(AppColors colors)
    {
        _colors = colors;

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
}
