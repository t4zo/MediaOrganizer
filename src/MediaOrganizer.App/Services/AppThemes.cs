using Avalonia;
using Avalonia.Styling;
using MediaOrganizer.Core.State;

namespace MediaOrganizer.App.Services;

internal static class AppThemes
{
    public static void Apply(AppTheme theme) => Application.Current!.RequestedThemeVariant = theme switch
    {
        AppTheme.Light => ThemeVariant.Light,
        AppTheme.Dark => ThemeVariant.Dark,
        _ => ThemeVariant.Default,
    };
}
