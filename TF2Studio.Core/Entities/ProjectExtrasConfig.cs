using System.Text.Json.Serialization;

namespace TF2Studio.Core.Entities;

/// <summary>
/// Configuración persistida en .tf2studio.json para extras fuera del HUD:
/// hitsounds/killsounds, viewmodels transparentes, CVars por clase y combate.
/// </summary>
public sealed class ProjectExtrasConfig
{
    public HitsoundSettings Audio { get; set; } = new();
    public ViewmodelExtrasSettings Visual { get; set; } = new();
    public ClassConfigSettings Controls { get; set; } = new();
    public GameplayExtrasSettings Gameplay { get; set; } = new();
    public CrosshairSettings Crosshair { get; set; } = new();
    public MenuMediaSettings MenuMedia { get; set; } = new();

    public ProjectExtrasConfig Clone() => new()
    {
        Audio = Audio.Clone(),
        Visual = Visual.Clone(),
        Controls = Controls.Clone(),
        Gameplay = Gameplay.Clone(),
        Crosshair = Crosshair.Clone(),
        MenuMedia = MenuMedia.Clone()
    };
}

public sealed class HitsoundSettings
{
    public string? HitsoundWavPath { get; set; }
    public string? KillsoundWavPath { get; set; }
    public string? ButtonHoverWavPath { get; set; }
    public string? ButtonClickWavPath { get; set; }
    public bool HitsoundEnabled { get; set; } = true;
    public double HitsoundVolume { get; set; } = 0.75;
    public int HitsoundPitchMin { get; set; } = 100;
    public int HitsoundPitchMax { get; set; } = 100;
    public bool KillsoundEnabled { get; set; } = true;
    public double KillsoundVolume { get; set; } = 0.85;
    public int KillsoundPitchMin { get; set; } = 100;
    public int KillsoundPitchMax { get; set; } = 100;

    public HitsoundSettings Clone() => new()
    {
        HitsoundWavPath = HitsoundWavPath,
        KillsoundWavPath = KillsoundWavPath,
        ButtonHoverWavPath = ButtonHoverWavPath,
        ButtonClickWavPath = ButtonClickWavPath,
        HitsoundEnabled = HitsoundEnabled,
        HitsoundVolume = HitsoundVolume,
        HitsoundPitchMin = HitsoundPitchMin,
        HitsoundPitchMax = HitsoundPitchMax,
        KillsoundEnabled = KillsoundEnabled,
        KillsoundVolume = KillsoundVolume,
        KillsoundPitchMin = KillsoundPitchMin,
        KillsoundPitchMax = KillsoundPitchMax
    };
}

public sealed class ViewmodelExtrasSettings
{
    public bool TransparentViewmodelsEnabled { get; set; }
    public double TransparentViewmodelOpacity { get; set; } = 0.65;
    public int ViewmodelFov { get; set; } = 70;
    public bool UseMinimalViewmodels { get; set; }
    public bool DrawViewmodel { get; set; } = true;
    public int DesiredFov { get; set; } = 90;
    public bool HudMinmode { get; set; }

    public ViewmodelExtrasSettings Clone() => new()
    {
        TransparentViewmodelsEnabled = TransparentViewmodelsEnabled,
        TransparentViewmodelOpacity = TransparentViewmodelOpacity,
        ViewmodelFov = ViewmodelFov,
        UseMinimalViewmodels = UseMinimalViewmodels,
        DrawViewmodel = DrawViewmodel,
        DesiredFov = DesiredFov,
        HudMinmode = HudMinmode
    };
}

public sealed class ClassConfigSettings
{
    [JsonIgnore]
    public static readonly IReadOnlyList<string> AllTf2Classes =
    [
        "scout",
        "soldier",
        "pyro",
        "demoman",
        "heavyweapons",
        "engineer",
        "medic",
        "sniper",
        "spy"
    ];

    public double GlobalSensitivity { get; set; } = 2.5;
    public double ZoomSensitivityRatio { get; set; } = 1.0;
    public bool RawInput { get; set; } = true;
    public int MouseAcceleration { get; set; }

    public Dictionary<string, ClassOverrideSettings> Classes { get; set; } = CreateDefaultClasses();

    public void EnsureAllClassesPresent()
    {
        Classes ??= new Dictionary<string, ClassOverrideSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var classKey in AllTf2Classes)
        {
            if (!Classes.ContainsKey(classKey))
            {
                Classes[classKey] = new ClassOverrideSettings
                {
                    Sensitivity = GlobalSensitivity,
                    ZoomSensitivityRatio = ZoomSensitivityRatio
                };
            }
        }
    }

    public static Dictionary<string, ClassOverrideSettings> CreateDefaultClasses()
    {
        var map = new Dictionary<string, ClassOverrideSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var classKey in AllTf2Classes)
        {
            map[classKey] = new ClassOverrideSettings();
        }

        return map;
    }

    public ClassConfigSettings Clone()
    {
        EnsureAllClassesPresent();
        var clonedMap = new Dictionary<string, ClassOverrideSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var kvp in Classes)
        {
            clonedMap[kvp.Key] = kvp.Value.Clone();
        }

        return new ClassConfigSettings
        {
            GlobalSensitivity = GlobalSensitivity,
            ZoomSensitivityRatio = ZoomSensitivityRatio,
            RawInput = RawInput,
            MouseAcceleration = MouseAcceleration,
            Classes = clonedMap
        };
    }
}

public sealed class ClassOverrideSettings
{
    public bool OverrideSensitivity { get; set; }
    public double Sensitivity { get; set; } = 2.5;
    public bool OverrideZoomSensitivityRatio { get; set; }
    public double ZoomSensitivityRatio { get; set; } = 1.0;
    public bool OverrideViewmodelFov { get; set; }
    public int ViewmodelFov { get; set; } = 70;
    public bool OverrideDrawViewmodel { get; set; }
    public bool DrawViewmodel { get; set; } = true;
    public bool? AutoHeal { get; set; }
    public bool? AutoReload { get; set; }

    public ClassOverrideSettings Clone() => new()
    {
        OverrideSensitivity = OverrideSensitivity,
        Sensitivity = Sensitivity,
        OverrideZoomSensitivityRatio = OverrideZoomSensitivityRatio,
        ZoomSensitivityRatio = ZoomSensitivityRatio,
        OverrideViewmodelFov = OverrideViewmodelFov,
        ViewmodelFov = ViewmodelFov,
        OverrideDrawViewmodel = OverrideDrawViewmodel,
        DrawViewmodel = DrawViewmodel,
        AutoHeal = AutoHeal,
        AutoReload = AutoReload
    };
}

public sealed class CrosshairSettings
{
    public bool UseHudCrosshair { get; set; }
    public bool HideGameCrosshairWhenHudActive { get; set; } = true;
    public string CrosshairGlyph { get; set; } = "+";
    public string FontName { get; set; } = "HudFontMediumBold";
    public int Size { get; set; } = 28;
    public string ColorRgba { get; set; } = "0 255 128 255";
    public int OpacityPercent { get; set; } = 100;
    public double GameCrosshairScale { get; set; } = 32.0;
    public string GameCrosshairFile { get; set; } = "";
    public string GameCrosshairColor { get; set; } = "0 255 0 255";

    public CrosshairSettings Clone() => new()
    {
        UseHudCrosshair = UseHudCrosshair,
        HideGameCrosshairWhenHudActive = HideGameCrosshairWhenHudActive,
        CrosshairGlyph = CrosshairGlyph,
        FontName = FontName,
        Size = Size,
        ColorRgba = ColorRgba,
        OpacityPercent = OpacityPercent,
        GameCrosshairScale = GameCrosshairScale,
        GameCrosshairFile = GameCrosshairFile,
        GameCrosshairColor = GameCrosshairColor
    };
}

public sealed class GameplayExtrasSettings
{
    public bool DamageNumbersEnabled { get; set; } = true;
    public bool DamageBatching { get; set; } = true;
    public bool FastWeaponSwitch { get; set; } = true;
    public bool AutoReload { get; set; } = true;

    public GameplayExtrasSettings Clone() => new()
    {
        DamageNumbersEnabled = DamageNumbersEnabled,
        DamageBatching = DamageBatching,
        FastWeaponSwitch = FastWeaponSwitch,
        AutoReload = AutoReload
    };
}

public sealed class MenuMediaSettings
{
    public string? CustomBackgroundImagePath { get; set; }
    public bool OverrideSeasonalBackgrounds { get; set; } = true;
    public bool SkipStartupVideo { get; set; }
    public string? CustomStartupVideoPath { get; set; }
    public string? CustomMenuMusicPath { get; set; }

    public MenuMediaSettings Clone() => new()
    {
        CustomBackgroundImagePath = CustomBackgroundImagePath,
        OverrideSeasonalBackgrounds = OverrideSeasonalBackgrounds,
        SkipStartupVideo = SkipStartupVideo,
        CustomStartupVideoPath = CustomStartupVideoPath,
        CustomMenuMusicPath = CustomMenuMusicPath
    };
}

