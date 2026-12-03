using TF2Studio.Core.Enums;

namespace TF2Studio.Core.Entities;

/// <summary>
/// Preferencias persistentes del usuario en TF2 Studio.
/// </summary>
public sealed class UserPreferences
{
    public AppTheme Theme { get; set; } = AppTheme.Dark;
    public string? DefaultProjectsDirectory { get; set; }
    public string? Tf2Directory { get; set; }
}

