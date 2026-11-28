namespace FamilyPlanner.Web.Services;

public sealed class AppColors
{
    public bool IsDarkMode { get; set; } = true;

    public const string Primary = "#558B2F";
    public const string PrimaryLight = "#8BC34A";
    public const string PrimaryDark = "#33691E";

    public const string BackgroundDark = "#121212";
    public const string SurfaceDark = "#1E1E1E";
    public const string SurfaceContainerDark = "#252525";
    public const string DrawerDark = "#1A1A1A";

    public const string BackgroundLight = "#F5F5F5";
    public const string SurfaceLight = "#FFFFFF";
    public const string SurfaceContainerLight = "#F0F0F0";
    public const string DrawerLight = "#FAFAFA";

    public const string Success = "#4CAF50";
    public const string Info = "#2196F3";
    public const string Warning = "#FF9800";
    public const string Error = "#F44336";

    public string CurrentBackground => IsDarkMode ? BackgroundDark : BackgroundLight;
    public string CurrentSurface => IsDarkMode ? SurfaceDark : SurfaceLight;
    public string CurrentSurfaceContainer => IsDarkMode ? SurfaceContainerDark : SurfaceContainerLight;
    public string CurrentDrawer => IsDarkMode ? DrawerDark : DrawerLight;
}
