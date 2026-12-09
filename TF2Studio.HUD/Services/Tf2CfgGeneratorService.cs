using System.Globalization;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Models;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Genera archivos cfg/ no destructivos:
/// - cfg/tf2studio_base.cfg (CVars base + sensibilidad global)
/// - cfg/tf2studio_autoexec.cfg (carga tf2studio_base)
/// - cfg/autoexec.cfg y cfg/&lt;clase&gt;.cfg con bloques delimitados para respetar binds previos del usuario.
/// </summary>
public sealed class Tf2CfgGeneratorService
{
    public const string MarkerStart = "// >>> TF2Studio Start";
    public const string MarkerEnd = "// <<< TF2Studio End";

    public string BuildBaseCfg(ProjectExtrasConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var sb = new StringBuilder();
        sb.AppendLine("// Generado por TF2 Studio — Base global (no editar manualmente entre marcadores)");
        sb.AppendLine();

        sb.AppendLine("// Sensibilidad y ratón");
        sb.AppendLine($"sensitivity \"{config.Controls.GlobalSensitivity.ToString("0.###", CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"zoom_sensitivity_ratio \"{config.Controls.ZoomSensitivityRatio.ToString("0.###", CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"m_rawinput \"{(config.Controls.RawInput ? "1" : "0")}\"");
        sb.AppendLine($"m_customaccel \"{Math.Max(0, config.Controls.MouseAcceleration).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine();

        sb.AppendLine("// Viewmodels y visual");
        sb.AppendLine($"viewmodel_fov \"{Math.Clamp(config.Visual.ViewmodelFov, 54, 180).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"tf_use_min_viewmodels \"{(config.Visual.UseMinimalViewmodels ? "1" : "0")}\"");
        sb.AppendLine($"r_drawviewmodel \"{(config.Visual.DrawViewmodel ? "1" : "0")}\"");
        sb.AppendLine($"fov_desired \"{Math.Clamp(config.Visual.DesiredFov, 75, 90).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"cl_hud_minmode \"{(config.Visual.HudMinmode ? "1" : "0")}\"");
        sb.AppendLine($"cl_hud_playerclass_use_playermodel \"{(config.Visual.UsePlayerModelPortrait ? "1" : "0")}\"");

        if (config.Visual.TransparentViewmodelsEnabled)
        {
            sb.AppendLine("mat_motion_blur_enabled \"1\"");
            sb.AppendLine("mat_motion_blur_strength \"0\"");
            sb.AppendLine("mat_disable_bloom \"1\"");
            sb.AppendLine("mat_hdr_level \"0\"");
            sb.AppendLine("mat_colcorrection_disableentities \"1\"");
            sb.AppendLine("mat_colorcorrection \"0\"");
        }

        sb.AppendLine();
        sb.AppendLine("// Hitsound y Killsound");
        sb.AppendLine($"tf_dingalingaling \"{(config.Audio.HitsoundEnabled ? "1" : "0")}\"");
        sb.AppendLine($"tf_dingaling_volume \"{Math.Clamp(config.Audio.HitsoundVolume, 0.0, 1.0).ToString("0.##", CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"tf_dingaling_pitchmindmg \"{Math.Clamp(config.Audio.HitsoundPitchMin, 1, 255).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"tf_dingaling_pitchmaxdmg \"{Math.Clamp(config.Audio.HitsoundPitchMax, 1, 255).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"tf_dingalingaling_lasthit \"{(config.Audio.KillsoundEnabled ? "1" : "0")}\"");
        sb.AppendLine($"tf_dingaling_lasthit_volume \"{Math.Clamp(config.Audio.KillsoundVolume, 0.0, 1.0).ToString("0.##", CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"tf_dingaling_lasthit_pitchmindmg \"{Math.Clamp(config.Audio.KillsoundPitchMin, 1, 255).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine($"tf_dingaling_lasthit_pitchmaxdmg \"{Math.Clamp(config.Audio.KillsoundPitchMax, 1, 255).ToString(CultureInfo.InvariantCulture)}\"");
        sb.AppendLine();

        sb.AppendLine("// Combate y HUD rápido");
        sb.AppendLine($"hud_combattext \"{(config.Gameplay.DamageNumbersEnabled ? "1" : "0")}\"");
        sb.AppendLine($"hud_combattext_batching \"{(config.Gameplay.DamageBatching ? "1" : "0")}\"");
        sb.AppendLine($"hud_fastswitch \"{(config.Gameplay.FastWeaponSwitch ? "1" : "0")}\"");
        sb.AppendLine($"cl_autoreload \"{(config.Gameplay.AutoReload ? "1" : "0")}\"");
        sb.AppendLine();

        sb.AppendLine("// Mira");
        var crosshair = config.Crosshair ?? new CrosshairSettings();
        if (crosshair.UseHudCrosshair && crosshair.HideGameCrosshairWhenHudActive)
        {
            sb.AppendLine("crosshair \"0\"");
        }
        else
        {
            sb.AppendLine("crosshair \"1\"");
            sb.AppendLine($"cl_crosshair_scale \"{Math.Clamp(crosshair.GameCrosshairScale, 8.0, 96.0).ToString("0.#", CultureInfo.InvariantCulture)}\"");
            sb.AppendLine($"cl_crosshair_file \"{crosshair.GameCrosshairFile?.Trim() ?? string.Empty}\"");
            var gameColor = HudColor.TryParseRgba(crosshair.GameCrosshairColor, out var parsedCrosshairColor)
                ? parsedCrosshairColor
                : new HudColor(0, 255, 0, 255);
            sb.AppendLine($"cl_crosshair_red \"{gameColor.R.ToString(CultureInfo.InvariantCulture)}\"");
            sb.AppendLine($"cl_crosshair_green \"{gameColor.G.ToString(CultureInfo.InvariantCulture)}\"");
            sb.AppendLine($"cl_crosshair_blue \"{gameColor.B.ToString(CultureInfo.InvariantCulture)}\"");
            sb.AppendLine($"cl_crosshairalpha \"{gameColor.A.ToString(CultureInfo.InvariantCulture)}\"");
        }

        return sb.ToString();
    }

    public string BuildTf2StudioAutoexecCfg(ProjectExtrasConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        var sb = new StringBuilder();
        sb.AppendLine("// Generado por TF2 Studio");
        sb.AppendLine("exec tf2studio_base");
        return sb.ToString();
    }

    public string BuildClassCfgManagedBody(string classKey, ProjectExtrasConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Controls.EnsureAllClassesPresent();

        var overrides = config.Controls.Classes.TryGetValue(classKey, out var found)
            ? found
            : new ClassOverrideSettings();

        var sb = new StringBuilder();
        sb.AppendLine("exec tf2studio_base");

        if (overrides.OverrideSensitivity)
        {
            sb.AppendLine($"sensitivity \"{Math.Clamp(overrides.Sensitivity, 0.1, 20.0).ToString("0.###", CultureInfo.InvariantCulture)}\"");
        }

        if (overrides.OverrideZoomSensitivityRatio)
        {
            sb.AppendLine($"zoom_sensitivity_ratio \"{Math.Clamp(overrides.ZoomSensitivityRatio, 0.1, 5.0).ToString("0.###", CultureInfo.InvariantCulture)}\"");
        }

        if (overrides.OverrideViewmodelFov)
        {
            sb.AppendLine($"viewmodel_fov \"{Math.Clamp(overrides.ViewmodelFov, 54, 180).ToString(CultureInfo.InvariantCulture)}\"");
        }

        if (overrides.OverrideDrawViewmodel)
        {
            sb.AppendLine($"r_drawviewmodel \"{(overrides.DrawViewmodel ? "1" : "0")}\"");
        }

        if (string.Equals(classKey, "medic", StringComparison.OrdinalIgnoreCase) && overrides.AutoHeal is { } autoHeal)
        {
            sb.AppendLine($"tf_medigun_autoheal \"{(autoHeal ? "1" : "0")}\"");
        }

        if (overrides.AutoReload is { } autoReload)
        {
            sb.AppendLine($"cl_autoreload \"{(autoReload ? "1" : "0")}\"");
        }

        return sb.ToString().TrimEnd();
    }

    public IReadOnlyDictionary<string, string> BuildPreviewFiles(ProjectExtrasConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Controls.EnsureAllClassesPresent();

        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["cfg/tf2studio_autoexec.cfg"] = BuildTf2StudioAutoexecCfg(config),
            ["cfg/tf2studio_base.cfg"] = BuildBaseCfg(config),
            ["cfg/autoexec.cfg"] = MergeMarkedSection(null, "exec tf2studio_autoexec")
        };

        foreach (var classKey in ClassConfigSettings.AllTf2Classes)
        {
            var body = BuildClassCfgManagedBody(classKey, config);
            result[$"cfg/{classKey}.cfg"] = MergeMarkedSection(null, body);
        }

        return result;
    }

    public static string MergeMarkedSection(string? existingContent, string managedBody)
    {
        var normalizedManaged = $"{MarkerStart}{Environment.NewLine}{managedBody.TrimEnd()}{Environment.NewLine}{MarkerEnd}";
        if (string.IsNullOrWhiteSpace(existingContent))
        {
            return normalizedManaged + Environment.NewLine;
        }

        var startIdx = existingContent.IndexOf(MarkerStart, StringComparison.Ordinal);
        if (startIdx >= 0)
        {
            var endIdx = existingContent.IndexOf(MarkerEnd, startIdx + MarkerStart.Length, StringComparison.Ordinal);
            if (endIdx >= 0)
            {
                var afterEnd = endIdx + MarkerEnd.Length;
                var before = existingContent[..startIdx];
                var after = existingContent[afterEnd..];
                var combined = before + normalizedManaged + after;
                return combined.EndsWith('\n') ? combined : combined + Environment.NewLine;
            }
        }

        var trimmed = existingContent.TrimEnd('\r', '\n');
        return $"{trimmed}{Environment.NewLine}{Environment.NewLine}{normalizedManaged}{Environment.NewLine}";
    }

    public async Task<Result> GenerateAllAsync(
        StudioProject project,
        ProjectExtrasConfig config,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(config);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result.Failure("Cfg.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        try
        {
            config.Controls.EnsureAllClassesPresent();

            var cfgDir = Path.Combine(project.RootDirectory, "cfg");
            Directory.CreateDirectory(cfgDir);

            await WriteTextUtf8NoBomAsync(Path.Combine(cfgDir, "tf2studio_base.cfg"), BuildBaseCfg(config), cancellationToken);
            await WriteTextUtf8NoBomAsync(Path.Combine(cfgDir, "tf2studio_autoexec.cfg"), BuildTf2StudioAutoexecCfg(config), cancellationToken);

            var autoexecPath = Path.Combine(cfgDir, "autoexec.cfg");
            var existingAutoexec = File.Exists(autoexecPath)
                ? await File.ReadAllTextAsync(autoexecPath, cancellationToken)
                : null;
            await WriteTextUtf8NoBomAsync(
                autoexecPath,
                MergeMarkedSection(existingAutoexec, "exec tf2studio_autoexec"),
                cancellationToken);

            foreach (var classKey in ClassConfigSettings.AllTf2Classes)
            {
                var classCfgPath = Path.Combine(cfgDir, $"{classKey}.cfg");
                var existingClassCfg = File.Exists(classCfgPath)
                    ? await File.ReadAllTextAsync(classCfgPath, cancellationToken)
                    : null;
                var body = BuildClassCfgManagedBody(classKey, config);
                await WriteTextUtf8NoBomAsync(
                    classCfgPath,
                    MergeMarkedSection(existingClassCfg, body),
                    cancellationToken);
            }

            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("Cfg.GenerateFailed", $"No se pudieron generar los archivos .cfg: {ex.Message}");
        }
    }

    private static async Task WriteTextUtf8NoBomAsync(string path, string content, CancellationToken cancellationToken)
    {
        var tmp = path + ".tmp";
        await File.WriteAllTextAsync(tmp, content, new UTF8Encoding(false), cancellationToken);
        File.Move(tmp, path, overwrite: true);
    }
}

