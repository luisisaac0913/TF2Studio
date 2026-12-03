using TF2Studio.Core.Enums;

namespace TF2Studio.Application.Interfaces;

public interface IThemeService
{
    AppTheme CurrentTheme { get; }
    event EventHandler<AppTheme>? ThemeChanged;
    void ApplyTheme(AppTheme theme, bool persistPreference = true);
    void ToggleTheme();
}

