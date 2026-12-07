using System.Windows;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using Wpf.Ui.Appearance;
using Wpf.Ui.Markup;

namespace TF2Studio.App.Services;

/// <summary>
/// Administra el cambio en tiempo real entre Tema Oscuro y Tema Claro conservando los overrides de alto contraste.
/// </summary>
public sealed class ThemeService : IThemeService
{
    private const string DarkThemeSource = "Themes/DarkTheme.xaml";
    private const string LightThemeSource = "Themes/LightTheme.xaml";

    private readonly IUserPreferencesStore _preferencesStore;
    private readonly ILogger<ThemeService> _logger;

    public ThemeService(IUserPreferencesStore preferencesStore, ILogger<ThemeService> logger)
    {
        _preferencesStore = preferencesStore;
        _logger = logger;
    }

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Dark;

    public event EventHandler<AppTheme>? ThemeChanged;

    public void ApplyTheme(AppTheme theme, bool persistPreference = true)
    {
        CurrentTheme = theme;

        var app = System.Windows.Application.Current;
        if (app is not null)
        {
            var wpfUiTheme = theme == AppTheme.Dark ? ApplicationTheme.Dark : ApplicationTheme.Light;
            ApplicationThemeManager.Apply(wpfUiTheme);

            SwapCustomThemeDictionary(app.Resources.MergedDictionaries, theme);

            if (app.Resources["BackgroundBrush"] is System.Windows.Media.Brush bgBrush)
            {
                app.Resources["ApplicationBackgroundBrush"] = bgBrush;
                if (app.MainWindow is { } mainWindow)
                {
                    mainWindow.SetResourceReference(System.Windows.Controls.Control.BackgroundProperty, "BackgroundBrush");
                }
            }
        }

        if (persistPreference)
        {
            _ = PersistThemeAsync(theme);
        }

        ThemeChanged?.Invoke(this, theme);
    }

    public void ToggleTheme() =>
        ApplyTheme(CurrentTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark);

    private static void SwapCustomThemeDictionary(
        IList<ResourceDictionary> mergedDictionaries,
        AppTheme theme)
    {
        var targetSource = theme == AppTheme.Dark ? DarkThemeSource : LightThemeSource;

        var existingIndex = -1;
        for (var i = 0; i < mergedDictionaries.Count; i++)
        {
            var source = mergedDictionaries[i].Source?.OriginalString;
            if (source is not null &&
                (source.EndsWith(DarkThemeSource, StringComparison.OrdinalIgnoreCase) ||
                 source.EndsWith(LightThemeSource, StringComparison.OrdinalIgnoreCase)))
            {
                existingIndex = i;
                break;
            }
        }

        if (existingIndex >= 0)
        {
            mergedDictionaries.RemoveAt(existingIndex);
        }

        // Insertar siempre nuestro diccionario personalizado justo después de los diccionarios internos de WPF-UI
        // (y antes de Controls.xaml) para que WorkspaceDottedBackgroundBrush y los overrides cálidos tengan prioridad.
        var wpfUiLastIndex = -1;
        for (var i = 0; i < mergedDictionaries.Count; i++)
        {
            var dict = mergedDictionaries[i];
            var source = dict.Source?.OriginalString ?? string.Empty;
            if (dict is ThemesDictionary ||
                dict is ControlsDictionary ||
                source.Contains("Wpf.Ui", StringComparison.OrdinalIgnoreCase))
            {
                wpfUiLastIndex = i;
            }
        }

        var newDictionary = new ResourceDictionary
        {
            Source = new Uri(targetSource, UriKind.Relative)
        };

        var insertIndex = wpfUiLastIndex >= 0
            ? Math.Min(wpfUiLastIndex + 1, mergedDictionaries.Count)
            : 0;

        mergedDictionaries.Insert(insertIndex, newDictionary);
    }

    private async Task PersistThemeAsync(AppTheme theme)
    {
        try
        {
            var existingResult = await _preferencesStore.LoadAsync();
            var preferences = existingResult.IsSuccess && existingResult.Value is not null
                ? existingResult.Value
                : new UserPreferences();

            preferences.Theme = theme;
            await _preferencesStore.SaveAsync(preferences);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "No se pudo guardar la preferencia de tema {Theme}", theme);
        }
    }
}

