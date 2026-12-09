using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Services;

/// <summary>
/// Gestiona sin pérdidas las animaciones de estado del HUD en scripts/hudanimations_custom.txt
/// y su registro ordenado en scripts/hudanimations_manifest.txt sin modificar hudanimations_tf.txt.
/// </summary>
public sealed partial class HudAnimationsService
{
    public const string CustomScriptRelativePath = "scripts/hudanimations_custom.txt";
    public const string ManifestRelativePath = "scripts/hudanimations_manifest.txt";
    public const string DefaultBaseScriptRelativePath = "scripts/hudanimations.txt";
    public const string DefaultTfScriptRelativePath = "scripts/hudanimations_tf.txt";

    private const string ManagedCommentPrefix = "// [TF2Studio:HudAnimation:";

    private readonly VdfParser _vdfParser;
    private readonly VdfSerializer _vdfSerializer;
    private readonly ClientSchemeService _schemeService;

    public HudAnimationsService(
        VdfParser? vdfParser = null,
        VdfSerializer? vdfSerializer = null,
        ClientSchemeService? schemeService = null)
    {
        _vdfParser = vdfParser ?? new VdfParser();
        _vdfSerializer = vdfSerializer ?? new VdfSerializer();
        _schemeService = schemeService ?? new ClientSchemeService();
    }

    public sealed record AnimationStateDescriptor(
        HudAnimationStateKind Kind,
        string PrimaryEventName,
        string LoopEventName,
        string StopEventName,
        string PrimaryControlName,
        IReadOnlyList<string> FgAndBgTargetControls,
        IReadOnlyList<string> OverlayPulseImageControls);

    public static IReadOnlyList<AnimationStateDescriptor> Descriptors { get; } =
    [
        new(
            HudAnimationStateKind.LowHealth,
            "HudHealthDyingPulse",
            "HudHealthDyingPulseLoop",
            "HudHealthDyingPulseStop",
            "PlayerStatusHealthValue",
            ["PlayerStatusHealthValue"],
            ["PlayerStatusHealthBonusImage"]),
        new(
            HudAnimationStateKind.Overheal,
            "HudHealthBonusPulse",
            "HudHealthBonusPulseLoop",
            "HudHealthBonusPulseStop",
            "PlayerStatusHealthValue",
            ["PlayerStatusHealthValue"],
            ["PlayerStatusHealthBonusImage"]),
        new(
            HudAnimationStateKind.LowAmmo,
            "HudLowAmmoPulse",
            "HudLowAmmoPulseLoop",
            "HudLowAmmoPulseStop",
            "AmmoInClip",
            ["AmmoInClip", "AmmoInReserve", "AmmoNoClip"],
            ["HudWeaponLowAmmoImage"]),
        new(
            HudAnimationStateKind.MedicCharged,
            "HudMedicCharged",
            "HudMedicChargedLoop",
            "HudMedicChargedStop",
            "ChargeLabel",
            ["ChargeLabel", "IndividualChargesLabel", "ChargeMeter"],
            [])
    ];

    private static readonly HashSet<string> ManagedEventNames = BuildManagedEventNameSet();

    private static HashSet<string> BuildManagedEventNameSet()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var d in Descriptors)
        {
            set.Add(d.PrimaryEventName);
            set.Add(d.LoopEventName);
            set.Add(d.StopEventName);
        }

        return set;
    }

    public static AnimationStateDescriptor GetDescriptor(HudAnimationStateKind kind) =>
        Descriptors.First(d => d.Kind == kind);

    /// <summary>
    /// Construye la configuración predeterminada ("Original TF2") leyendo directamente
    /// los 4 eventos reales de Templates/DefaultTF2/scripts/hudanimations_tf.txt y su ClientScheme.res.
    /// </summary>
    public HudAnimationsSettings LoadDefaultsFromTemplate(string? templateRootDirectory = null)
    {
        var defaults = new HudAnimationsSettings();
        var root = ResolveDefaultTemplateRoot(templateRootDirectory);
        if (root is null)
        {
            return defaults;
        }

        var tfAnimPath = Path.Combine(root, "scripts", "hudanimations_tf.txt");
        if (!File.Exists(tfAnimPath))
        {
            return defaults;
        }

        try
        {
            VdfDocument? templateScheme = null;
            var schemePath = Path.Combine(root, "resource", "clientscheme.res");
            if (File.Exists(schemePath))
            {
                templateScheme = _vdfParser.Parse(File.ReadAllText(schemePath, Encoding.UTF8));
            }

            var rawTfAnimations = File.ReadAllText(tfAnimPath, Encoding.UTF8);
            ParseCustomScriptInto(
                rawTfAnimations,
                defaults,
                markMissingStatesDisabled: false,
                manifestHasCustomEntry: false,
                clientSchemeDocument: templateScheme);
        }
        catch
        {
            return new HudAnimationsSettings();
        }

        return defaults;
    }

    public HudAnimationStateSettings CreateDefaultState(
        HudAnimationStateKind kind,
        string? templateRootDirectory = null) =>
        LoadDefaultsFromTemplate(templateRootDirectory).GetState(kind).Clone();

    private static string? ResolveDefaultTemplateRoot(string? explicitRoot)
    {
        if (!string.IsNullOrWhiteSpace(explicitRoot) && Directory.Exists(explicitRoot))
        {
            return explicitRoot;
        }

        var candidate = Path.Combine(AppContext.BaseDirectory, "Templates", "DefaultTF2");
        if (Directory.Exists(candidate))
        {
            return candidate;
        }

        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var probe = Path.Combine(dir.FullName, "Templates", "DefaultTF2");
            if (Directory.Exists(probe))
            {
                return probe;
            }

            dir = dir.Parent;
        }

        return null;
    }

    /// <summary>
    /// Carga configuraciones existentes de scripts/hudanimations_custom.txt (si existe en el proyecto)
    /// sobre una instancia de <see cref="HudAnimationsSettings"/> preservando valores previos de estados inactivos.
    /// </summary>
    public Result<bool> LoadFromProject(
        string projectRootDirectory,
        HudAnimationsSettings target,
        VdfDocument? clientSchemeDocument = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        if (string.IsNullOrWhiteSpace(projectRootDirectory) || !Directory.Exists(projectRootDirectory))
        {
            return Result<bool>.Failure("Animations.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        var customPath = Path.Combine(projectRootDirectory, "scripts", "hudanimations_custom.txt");
        if (!File.Exists(customPath))
        {
            return Result<bool>.Success(false);
        }

        try
        {
            var raw = File.ReadAllText(customPath, Encoding.UTF8);
            var manifestPath = Path.Combine(projectRootDirectory, "scripts", "hudanimations_manifest.txt");
            bool? manifestHasCustom = File.Exists(manifestPath)
                ? IsCustomScriptRegisteredInManifest(projectRootDirectory)
                : null;
            var foundAny = ParseCustomScriptInto(
                raw,
                target,
                markMissingStatesDisabled: true,
                manifestHasCustomEntry: manifestHasCustom,
                clientSchemeDocument: clientSchemeDocument);
            return Result<bool>.Success(foundAny);
        }
        catch (Exception ex)
        {
            return Result<bool>.Failure("Animations.LoadFailed", $"No se pudieron leer las animaciones del HUD: {ex.Message}");
        }
    }

    /// <summary>
    /// Parsea el contenido de scripts/hudanimations_custom.txt hacia <paramref name="target"/>.
    /// </summary>
    public bool ParseCustomScriptInto(
        string scriptContent,
        HudAnimationsSettings target,
        bool markMissingStatesDisabled = true,
        bool? manifestHasCustomEntry = null,
        VdfDocument? clientSchemeDocument = null)
    {
        ArgumentNullException.ThrowIfNull(target);

        var segments = ParseTopLevelSegments(scriptContent ?? string.Empty);
        var eventsByName = new Dictionary<string, ParsedEventBlock>(StringComparer.OrdinalIgnoreCase);
        foreach (var seg in segments)
        {
            if (seg.IsEvent && !string.IsNullOrWhiteSpace(seg.EventName))
            {
                eventsByName[seg.EventName] = seg.ParsedEvent!;
            }
        }

        var anyFound = false;
        foreach (var desc in Descriptors)
        {
            if (!eventsByName.TryGetValue(desc.PrimaryEventName, out var primaryEvent))
            {
                if (markMissingStatesDisabled)
                {
                    target.GetState(desc.Kind).Enabled = false;
                }

                continue;
            }

            anyFound = true;
            eventsByName.TryGetValue(desc.StopEventName, out var stopEvent);

            var state = target.GetState(desc.Kind);
            state.Enabled = manifestHasCustomEntry ?? true;
            PopulateStateFromEvents(desc, primaryEvent, stopEvent, state, clientSchemeDocument);
        }

        return anyFound;
    }

    /// <summary>
    /// Escribe/actualiza scripts/hudanimations_custom.txt y scripts/hudanimations_manifest.txt.
    /// Nunca modifica ni sobreescribe scripts/hudanimations_tf.txt.
    /// </summary>
    public Task<Result> ApplyAsync(
        StudioProject project,
        HudAnimationsSettings settings,
        CancellationToken cancellationToken = default) =>
        ApplyAsync(project, settings, clientSchemeDocument: null, cancellationToken);

    public async Task<Result> ApplyAsync(
        StudioProject project,
        HudAnimationsSettings settings,
        VdfDocument? clientSchemeDocument,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(settings);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result.Failure("Animations.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        try
        {
            var scriptsDir = Path.Combine(project.RootDirectory, "scripts");
            var customPath = Path.Combine(scriptsDir, "hudanimations_custom.txt");
            var manifestPath = Path.Combine(scriptsDir, "hudanimations_manifest.txt");

            var existingCustomRaw = File.Exists(customPath)
                ? await File.ReadAllTextAsync(customPath, cancellationToken)
                : string.Empty;

            var unmanagedBody = ExtractPreservedUnmanagedContent(existingCustomRaw);
            var hasUnmanaged = !string.IsNullOrWhiteSpace(unmanagedBody);
            var hasAnyEnabled = settings.HasAnyEnabled;

            if (!hasAnyEnabled && !hasUnmanaged)
            {
                if (File.Exists(customPath))
                {
                    File.Delete(customPath);
                }

                await UpdateManifestAsync(manifestPath, includeCustomScript: false, cancellationToken);
                return Result.Success();
            }

            Directory.CreateDirectory(scriptsDir);

            var serializedCustom = BuildCustomScriptContent(unmanagedBody, settings, clientSchemeDocument);
            await WriteUtf8WithoutBomAtomicAsync(customPath, serializedCustom, cancellationToken);
            await UpdateManifestAsync(manifestPath, includeCustomScript: true, cancellationToken);

            return Result.Success();
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Result.Failure("Animations.ApplyFailed", $"No se pudieron guardar las animaciones del HUD: {ex.Message}");
        }
    }

    /// <summary>
    /// Construye el contenido completo de scripts/hudanimations_custom.txt preservando bloques no gestionados.
    /// </summary>
    public string BuildCustomScriptContent(
        string? existingScriptContent,
        HudAnimationsSettings settings,
        VdfDocument? clientSchemeDocument = null)
    {
        ArgumentNullException.ThrowIfNull(settings);

        var unmanaged = ExtractPreservedUnmanagedContent(existingScriptContent ?? string.Empty);
        var sb = new StringBuilder();

        if (!string.IsNullOrWhiteSpace(unmanaged))
        {
            sb.Append(unmanaged.TrimEnd());
            if (settings.HasAnyEnabled)
            {
                sb.AppendLine();
                sb.AppendLine();
            }
        }
        else if (settings.HasAnyEnabled)
        {
            sb.AppendLine("// Animaciones de estado del HUD generadas por TF2 Studio");
            sb.AppendLine();
        }

        var firstSection = true;
        foreach (var desc in Descriptors)
        {
            var state = settings.GetState(desc.Kind);
            if (!state.Enabled)
            {
                continue;
            }

            if (!firstSection)
            {
                sb.AppendLine();
            }

            firstSection = false;
            AppendManagedEventGroup(sb, desc, state, clientSchemeDocument);
        }

        var output = sb.ToString();
        if (!string.IsNullOrEmpty(output) && !output.EndsWith('\n'))
        {
            output += Environment.NewLine;
        }

        return output;
    }

    /// <summary>
    /// Actualiza el contenido de scripts/hudanimations_manifest.txt asegurando que
    /// "scripts/hudanimations_custom.txt" aparezca una única vez antes de "scripts/hudanimations_tf.txt",
    /// o se retire limpiamente cuando no hay animaciones personalizadas.
    /// </summary>
    public string BuildUpdatedManifestContent(string? existingManifestContent, bool includeCustomScript)
    {
        var source = existingManifestContent;
        if (string.IsNullOrWhiteSpace(source))
        {
            source = LoadDefaultManifestTemplate();
        }

        var doc = _vdfParser.Parse(source);
        var root = doc.FirstRootBlock;
        if (root is null)
        {
            doc = _vdfParser.Parse(LoadDefaultManifestTemplate());
            root = doc.FirstRootBlock!;
        }

        var newline = source.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

        // Eliminar entradas previas de hudanimations_custom.txt preservando saltos de línea limpios entre vecinos
        for (var i = root.Children.Count - 1; i >= 0; i--)
        {
            if (root.Children[i] is VdfPropertyNode prop &&
                string.Equals(prop.Key, "file", StringComparison.OrdinalIgnoreCase) &&
                IsNormalizedScriptPath(prop.Value, CustomScriptRelativePath))
            {
                var prev = i > 0 ? root.Children[i - 1] : null;
                var next = i + 1 < root.Children.Count ? root.Children[i + 1] : null;
                var removedHadNewline = prop.LeadingTrivia.Contains('\n') || prop.TrailingTrivia.Contains('\n');
                root.Children.RemoveAt(i);

                if (removedHadNewline && prev is not null && next is not null &&
                    !prev.TrailingTrivia.Contains('\n') && !next.LeadingTrivia.Contains('\n'))
                {
                    next.LeadingTrivia = newline + "\t";
                }
            }
        }

        // Reparar entradas de manifiesto previamente fusionadas en una misma línea (p. ej. trailing sin salto)
        for (var i = 0; i + 1 < root.Children.Count; i++)
        {
            var cur = root.Children[i];
            var nxt = root.Children[i + 1];
            if (cur is VdfPropertyNode && nxt is VdfPropertyNode &&
                !cur.TrailingTrivia.Contains('\n') && !nxt.LeadingTrivia.Contains('\n'))
            {
                cur.TrailingTrivia = newline + "\t";
            }
        }

        if (includeCustomScript)
        {
            var tfIndex = -1;
            for (var i = 0; i < root.Children.Count; i++)
            {
                if (root.Children[i] is VdfPropertyNode prop &&
                    string.Equals(prop.Key, "file", StringComparison.OrdinalIgnoreCase) &&
                    IsNormalizedScriptPath(prop.Value, DefaultTfScriptRelativePath))
                {
                    tfIndex = i;
                    break;
                }
            }

            var insertIdx = tfIndex >= 0 ? tfIndex : root.Children.Count;
            var prevChild = insertIdx > 0 ? root.Children[insertIdx - 1] : null;
            var nextChild = insertIdx < root.Children.Count ? root.Children[insertIdx] : null;

            // Si el nodo previo ya aporta salto de línea + tabulación al final, evitar duplicar saltos
            var prevEndsWithNewline = prevChild is not null && prevChild.TrailingTrivia.Contains('\n');
            var prevEndsWithIndent = prevEndsWithNewline && prevChild!.TrailingTrivia.EndsWith('\t');
            var leading = prevChild is null
                ? (root.HeaderToBraceTrivia.Contains('\n') ? "\t" : newline + "\t")
                : prevEndsWithIndent
                    ? string.Empty
                    : prevEndsWithNewline
                        ? "\t"
                        : newline + "\t";

            var nextStartsWithNewline = nextChild is not null && nextChild.LeadingTrivia.Contains('\n');
            var trailing = nextChild is null
                ? newline
                : nextStartsWithNewline
                    ? string.Empty
                    : newline + "\t";

            var customNode = new VdfPropertyNode("file", CustomScriptRelativePath)
            {
                KeyQuoted = true,
                ValueQuoted = true,
                IsModified = true,
                LeadingTrivia = leading,
                TrailingTrivia = trailing
            };

            root.Children.Insert(insertIdx, customNode);
        }

        return _vdfSerializer.Serialize(doc);
    }

    public static string NormalizeRgbaOrFallback(string? raw, string fallbackRgba)
    {
        if (!string.IsNullOrWhiteSpace(raw) && HudColor.TryParseRgba(raw, out var color))
        {
            return color.ToRgbaString();
        }

        return HudColor.TryParseRgba(fallbackRgba, out var fb)
            ? fb.ToRgbaString()
            : "255 255 255 255";
    }

    public static string FormatRgbaWithAlphaScale(string rgba, int alpha)
    {
        var clampedAlpha = Math.Clamp(alpha, 0, 255);
        if (HudColor.TryParseRgba(rgba, out var c))
        {
            return $"{c.R} {c.G} {c.B} {clampedAlpha}";
        }

        return $"255 255 255 {clampedAlpha}";
    }

    private async Task UpdateManifestAsync(
        string manifestPath,
        bool includeCustomScript,
        CancellationToken cancellationToken)
    {
        if (!File.Exists(manifestPath))
        {
            if (!includeCustomScript)
            {
                return;
            }

            var created = BuildUpdatedManifestContent(null, includeCustomScript: true);
            await WriteUtf8WithoutBomAtomicAsync(manifestPath, created, cancellationToken);
            return;
        }

        var existing = await File.ReadAllTextAsync(manifestPath, cancellationToken);
        var updated = BuildUpdatedManifestContent(existing, includeCustomScript);
        if (!string.Equals(existing, updated, StringComparison.Ordinal))
        {
            await WriteUtf8WithoutBomAtomicAsync(manifestPath, updated, cancellationToken);
        }
    }

    private bool IsCustomScriptRegisteredInManifest(string projectRootDirectory)
    {
        var manifestPath = Path.Combine(projectRootDirectory, "scripts", "hudanimations_manifest.txt");
        if (!File.Exists(manifestPath))
        {
            return false;
        }

        try
        {
            var doc = _vdfParser.Parse(File.ReadAllText(manifestPath));
            var root = doc.FirstRootBlock;
            if (root is null)
            {
                return false;
            }

            return root.Properties.Any(p =>
                string.Equals(p.Key, "file", StringComparison.OrdinalIgnoreCase) &&
                IsNormalizedScriptPath(p.Value, CustomScriptRelativePath));
        }
        catch
        {
            return false;
        }
    }

    private static string LoadDefaultManifestTemplate()
    {
        var templatePath = Path.Combine(
            AppContext.BaseDirectory,
            "Templates",
            "DefaultTF2",
            "scripts",
            "hudanimations_manifest.txt");

        if (File.Exists(templatePath))
        {
            return File.ReadAllText(templatePath, Encoding.UTF8);
        }

        return """
            hudanimations_manifest
            {
            	"file"		"scripts/hudanimations.txt"
            	"file"		"scripts/hudanimations_tf.txt"
            }
            """;
    }

    private static bool IsNormalizedScriptPath(string? value, string expected)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim().Replace('\\', '/');
        return string.Equals(normalized, expected, StringComparison.OrdinalIgnoreCase);
    }

    private void AppendManagedEventGroup(
        StringBuilder sb,
        AnimationStateDescriptor desc,
        HudAnimationStateSettings state,
        VdfDocument? clientSchemeDocument)
    {
        var defaults = HudAnimationStateSettings.CreateDefault(desc.Kind);
        var targetFg = NormalizeColorValue(state.TargetFgColorRgba, defaults.TargetFgColorRgba, clientSchemeDocument);
        var baseFg = NormalizeColorValue(state.BaseFgColorRgba, defaults.BaseFgColorRgba, clientSchemeDocument);
        var targetBg = NormalizeColorValue(state.TargetBgColorRgba, defaults.TargetBgColorRgba, clientSchemeDocument);
        var baseBg = NormalizeColorValue(state.BaseBgColorRgba, defaults.BaseBgColorRgba, clientSchemeDocument);

        var totalSeconds = Math.Clamp(
            double.IsFinite(state.PulseDurationSeconds) ? state.PulseDurationSeconds : defaults.PulseDurationSeconds,
            0.10,
            3.00);
        var halfSeconds = Math.Round(totalSeconds / 2.0, 4, MidpointRounding.AwayFromZero);
        var totalStr = FormatTime(totalSeconds);
        var halfStr = FormatTime(halfSeconds);

        var interp = FormatInterpolation(state.Interpolation);
        var minAlpha = Math.Clamp(state.MinAlpha, 0, 255);
        var maxAlpha = Math.Clamp(state.MaxAlpha, minAlpha, 255);

        sb.Append(ManagedCommentPrefix).Append(desc.Kind).AppendLine("]");

        // Evento principal
        sb.Append("event ").AppendLine(desc.PrimaryEventName);
        sb.AppendLine("{");

        foreach (var ctrl in desc.FgAndBgTargetControls)
        {
            sb.AppendLine($"\tAnimate\t{ctrl}\tFgColor\t\"{targetFg}\"\t{interp}\t0.0\t{halfStr}");
            sb.AppendLine($"\tAnimate\t{ctrl}\tFgColor\t\"{baseFg}\"\t{interp}\t{halfStr}\t{halfStr}");

            if (state.AnimateBgColor)
            {
                sb.AppendLine($"\tAnimate\t{ctrl}\tBgColor\t\"{targetBg}\"\t{interp}\t0.0\t{halfStr}");
                sb.AppendLine($"\tAnimate\t{ctrl}\tBgColor\t\"{baseBg}\"\t{interp}\t{halfStr}\t{halfStr}");
            }

            if (desc.OverlayPulseImageControls.Count == 0 && state.AnimateAlpha)
            {
                if (minAlpha == maxAlpha)
                {
                    sb.AppendLine($"\tAnimate\t{ctrl}\tAlpha\t\"{maxAlpha.ToString(CultureInfo.InvariantCulture)}\"\tLinear\t0.0\t0.0");
                }
                else
                {
                    sb.AppendLine($"\tAnimate\t{ctrl}\tAlpha\t\"{minAlpha.ToString(CultureInfo.InvariantCulture)}\"\t{interp}\t0.0\t{halfStr}");
                    sb.AppendLine($"\tAnimate\t{ctrl}\tAlpha\t\"{maxAlpha.ToString(CultureInfo.InvariantCulture)}\"\t{interp}\t{halfStr}\t{halfStr}");
                }
            }
        }

        foreach (var overlayCtrl in desc.OverlayPulseImageControls)
        {
            if (state.AnimateAlpha)
            {
                if (minAlpha == maxAlpha)
                {
                    sb.AppendLine($"\tAnimate\t{overlayCtrl}\tAlpha\t\"{maxAlpha.ToString(CultureInfo.InvariantCulture)}\"\tLinear\t0.0\t0.0");
                }
                else
                {
                    var overlayPeak = maxAlpha.ToString(CultureInfo.InvariantCulture);
                    var overlayLow = minAlpha.ToString(CultureInfo.InvariantCulture);
                    sb.AppendLine($"\tAnimate\t{overlayCtrl}\tAlpha\t\"{overlayPeak}\"\t{interp}\t0.0\t{halfStr}");
                    sb.AppendLine($"\tAnimate\t{overlayCtrl}\tAlpha\t\"{overlayLow}\"\t{interp}\t{halfStr}\t{halfStr}");
                }
            }
        }

        sb.AppendLine();
        sb.AppendLine($"\tRunEvent\t{desc.LoopEventName}\t{totalStr}");
        sb.AppendLine("}");
        sb.AppendLine();

        // Evento Loop
        sb.Append("event ").AppendLine(desc.LoopEventName);
        sb.AppendLine("{");
        sb.AppendLine($"\tRunEvent\t{desc.PrimaryEventName}\t0.0");
        sb.AppendLine("}");
        sb.AppendLine();

        // Evento Stop
        sb.Append("event ").AppendLine(desc.StopEventName);
        sb.AppendLine("{");
        sb.AppendLine($"\tStopEvent\t{desc.PrimaryEventName}\t0.0");
        sb.AppendLine($"\tStopEvent\t{desc.LoopEventName}\t0.0");

        if (desc.FgAndBgTargetControls.Count > 0 || desc.OverlayPulseImageControls.Count > 0)
        {
            sb.AppendLine();
            foreach (var ctrl in desc.FgAndBgTargetControls)
            {
                sb.AppendLine($"\tAnimate\t{ctrl}\tFgColor\t\"{baseFg}\"\tLinear\t0.0\t0.0001");
                if (state.AnimateBgColor)
                {
                    sb.AppendLine($"\tAnimate\t{ctrl}\tBgColor\t\"{baseBg}\"\tLinear\t0.0\t0.0001");
                }

                if (desc.OverlayPulseImageControls.Count == 0 && state.AnimateAlpha)
                {
                    sb.AppendLine($"\tAnimate\t{ctrl}\tAlpha\t\"255\"\tLinear\t0.0\t0.0001");
                }
            }

            foreach (var overlayCtrl in desc.OverlayPulseImageControls)
            {
                if (state.AnimateAlpha)
                {
                    sb.AppendLine($"\tAnimate\t{overlayCtrl}\tAlpha\t\"0\"\tLinear\t0.0\t0.0001");
                }
            }
        }

        sb.AppendLine("}");
    }

    private static string FormatTime(double seconds)
    {
        var formatted = seconds.ToString("0.####", CultureInfo.InvariantCulture);
        return formatted.Contains('.', StringComparison.Ordinal) ? formatted : formatted + ".0";
    }

    private static string FormatInterpolation(HudAnimationInterpolation interp) => interp switch
    {
        HudAnimationInterpolation.Accel => "Accel",
        HudAnimationInterpolation.Deaccel => "Deaccel",
        _ => "Linear"
    };

    private static HudAnimationInterpolation ParseInterpolation(string? token)
    {
        if (string.Equals(token, "Accel", StringComparison.OrdinalIgnoreCase))
        {
            return HudAnimationInterpolation.Accel;
        }

        if (string.Equals(token, "Deaccel", StringComparison.OrdinalIgnoreCase))
        {
            return HudAnimationInterpolation.Deaccel;
        }

        return HudAnimationInterpolation.Linear;
    }

    private string NormalizeColorValue(string? raw, string fallbackRgba, VdfDocument? clientSchemeDocument)
    {
        if (!string.IsNullOrWhiteSpace(raw))
        {
            if (HudColor.TryParseRgba(raw, out var color))
            {
                return color.ToRgbaString();
            }

            var resolved = _schemeService.ResolveColor(clientSchemeDocument, raw);
            if (resolved is not null)
            {
                return resolved.Value.ToRgbaString();
            }
        }

        return NormalizeRgbaOrFallback(raw, fallbackRgba);
    }

    private void PopulateStateFromEvents(
        AnimationStateDescriptor desc,
        ParsedEventBlock primaryEvent,
        ParsedEventBlock? stopEvent,
        HudAnimationStateSettings state,
        VdfDocument? clientSchemeDocument)
    {
        var defaults = HudAnimationStateSettings.CreateDefault(desc.Kind);
        var fgEntries = FindPropertyEntries(primaryEvent.AnimateCommands, desc.PrimaryControlName, "FgColor");
        if (fgEntries.Count == 0)
        {
            fgEntries = primaryEvent.AnimateCommands
                .Where(c => string.Equals(c.Property, "FgColor", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        string? resolvedStopFg = null;
        if (stopEvent is not null)
        {
            var stopFg = FindPropertyEntries(stopEvent.AnimateCommands, desc.PrimaryControlName, "FgColor").FirstOrDefault()
                ?? stopEvent.AnimateCommands.FirstOrDefault(c => string.Equals(c.Property, "FgColor", StringComparison.OrdinalIgnoreCase));
            if (stopFg is not null)
            {
                resolvedStopFg = NormalizeColorValue(stopFg.Value, defaults.BaseFgColorRgba, clientSchemeDocument);
            }
        }

        if (fgEntries.Count >= 1)
        {
            var normalizedEntries = fgEntries
                .Select(e => NormalizeColorValue(e.Value, defaults.TargetFgColorRgba, clientSchemeDocument))
                .ToList();

            state.Interpolation = ParseInterpolation(fgEntries[0].Interpolation);
            if (resolvedStopFg is not null && normalizedEntries.Count >= 2)
            {
                state.BaseFgColorRgba = resolvedStopFg;
                var nonStopTarget = normalizedEntries.FirstOrDefault(v =>
                    !string.Equals(v, resolvedStopFg, StringComparison.OrdinalIgnoreCase));
                state.TargetFgColorRgba = nonStopTarget ?? normalizedEntries[0];
            }
            else
            {
                state.TargetFgColorRgba = normalizedEntries[0];
                if (normalizedEntries.Count >= 2)
                {
                    state.BaseFgColorRgba = normalizedEntries[^1];
                }
                else if (resolvedStopFg is not null)
                {
                    state.BaseFgColorRgba = resolvedStopFg;
                }
            }
        }
        else if (resolvedStopFg is not null)
        {
            state.BaseFgColorRgba = resolvedStopFg;
        }

        var bgEntries = FindPropertyEntries(primaryEvent.AnimateCommands, desc.PrimaryControlName, "BgColor");
        if (bgEntries.Count > 0)
        {
            state.AnimateBgColor = true;
            state.TargetBgColorRgba = NormalizeColorValue(bgEntries[0].Value, defaults.TargetBgColorRgba, clientSchemeDocument);
            if (bgEntries.Count >= 2)
            {
                state.BaseBgColorRgba = NormalizeColorValue(bgEntries[^1].Value, defaults.BaseBgColorRgba, clientSchemeDocument);
            }
            else if (stopEvent is not null)
            {
                var stopBg = FindPropertyEntries(stopEvent.AnimateCommands, desc.PrimaryControlName, "BgColor").FirstOrDefault();
                if (stopBg is not null)
                {
                    state.BaseBgColorRgba = NormalizeColorValue(stopBg.Value, defaults.BaseBgColorRgba, clientSchemeDocument);
                }
            }
        }
        else
        {
            state.AnimateBgColor = false;
        }

        var alphaEntries = desc.OverlayPulseImageControls
            .SelectMany(ctrl => FindPropertyEntries(primaryEvent.AnimateCommands, ctrl, "Alpha"))
            .ToList();
        if (alphaEntries.Count == 0)
        {
            alphaEntries = FindPropertyEntries(primaryEvent.AnimateCommands, desc.PrimaryControlName, "Alpha");
        }

        if (alphaEntries.Count > 0)
        {
            state.AnimateAlpha = true;
            var alphaValues = alphaEntries
                .Select(e => int.TryParse(e.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? Math.Clamp(v, 0, 255) : -1)
                .Where(v => v >= 0)
                .ToList();
            if (alphaValues.Count > 0)
            {
                state.MinAlpha = alphaValues.Min();
                state.MaxAlpha = alphaValues.Max();
            }
        }
        else
        {
            state.AnimateAlpha = false;
        }

        // Si el primer Animate no fue FgColor (p. ej. solo Alpha/BgColor), tomar interpolación del primero disponible
        if (fgEntries.Count == 0 && primaryEvent.AnimateCommands.Count > 0)
        {
            state.Interpolation = ParseInterpolation(primaryEvent.AnimateCommands[0].Interpolation);
        }

        var loopCmd = primaryEvent.RunEvents.FirstOrDefault(r =>
            string.Equals(r.EventName, desc.LoopEventName, StringComparison.OrdinalIgnoreCase));
        if (loopCmd is not null && loopCmd.Delay > 0.0)
        {
            state.PulseDurationSeconds = Math.Clamp(loopCmd.Delay, 0.10, 3.00);
        }
        else if (primaryEvent.AnimateCommands.Count > 0)
        {
            var maxEnd = primaryEvent.AnimateCommands.Max(c => c.Delay + c.Duration);
            if (maxEnd > 0.0)
            {
                state.PulseDurationSeconds = Math.Clamp(maxEnd, 0.10, 3.00);
            }
        }
    }

    private static List<ParsedAnimateCommand> FindPropertyEntries(
        IReadOnlyList<ParsedAnimateCommand> commands,
        string controlName,
        string propertyName) =>
        commands.Where(c =>
            string.Equals(c.ControlName, controlName, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(c.Property, propertyName, StringComparison.OrdinalIgnoreCase))
            .ToList();

    private static string ExtractPreservedUnmanagedContent(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        var segments = ParseTopLevelSegments(raw);
        var sb = new StringBuilder();
        var skipDefaultGeneratedHeader = true;

        foreach (var seg in segments)
        {
            if (seg.IsEvent)
            {
                if (ManagedEventNames.Contains(seg.EventName!))
                {
                    continue;
                }

                sb.Append(seg.RawText);
                skipDefaultGeneratedHeader = false;
                continue;
            }

            // Conservar comentarios/texto que no sean marcadores autogenerados de TF2Studio
            var cleanedTrivia = StripManagedMarkerComments(
                seg.RawText,
                stripGeneratedHeaderBanner: skipDefaultGeneratedHeader);
            if (!string.IsNullOrWhiteSpace(cleanedTrivia))
            {
                sb.Append(cleanedTrivia);
                skipDefaultGeneratedHeader = false;
            }
        }

        return sb.ToString().Trim();
    }

    private static string StripManagedMarkerComments(string trivia, bool stripGeneratedHeaderBanner)
    {
        var lines = trivia.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        var kept = new List<string>(lines.Length);

        foreach (var line in lines)
        {
            var trimmed = line.Trim();
            if (trimmed.StartsWith(ManagedCommentPrefix, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (stripGeneratedHeaderBanner &&
                string.Equals(trimmed, "// Animaciones de estado del HUD generadas por TF2 Studio", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            kept.Add(line);
        }

        return string.Join(Environment.NewLine, kept);
    }

    private static List<TopLevelSegment> ParseTopLevelSegments(string input)
    {
        var segments = new List<TopLevelSegment>();
        var len = input.Length;
        var pos = 0;

        while (pos < len)
        {
            var eventMatch = FindNextTopLevelEvent(input, pos);
            if (eventMatch is null)
            {
                if (pos < len)
                {
                    segments.Add(TopLevelSegment.Trivia(input[pos..]));
                }

                break;
            }

            if (eventMatch.Value.StartIndex > pos)
            {
                segments.Add(TopLevelSegment.Trivia(input[pos..eventMatch.Value.StartIndex]));
            }

            var blockEnd = FindMatchingClosingBrace(input, eventMatch.Value.OpenBraceIndex);
            if (blockEnd < 0)
            {
                // Archivo malformado sin llave de cierre: conservar el resto como trivia
                segments.Add(TopLevelSegment.Trivia(input[eventMatch.Value.StartIndex..]));
                break;
            }

            var endInclusive = blockEnd + 1;
            var rawBlock = input[eventMatch.Value.StartIndex..endInclusive];
            var innerBody = input[(eventMatch.Value.OpenBraceIndex + 1)..blockEnd];
            var parsed = ParseEventBody(eventMatch.Value.EventName, innerBody);
            segments.Add(TopLevelSegment.Event(eventMatch.Value.EventName, rawBlock, parsed));
            pos = endInclusive;
        }

        return segments;
    }

    private static (int StartIndex, int OpenBraceIndex, string EventName)? FindNextTopLevelEvent(string input, int startIndex)
    {
        var len = input.Length;
        var i = startIndex;

        while (i < len)
        {
            // Saltar espacios en blanco al inicio
            while (i < len && char.IsWhiteSpace(input[i]))
            {
                i++;
            }

            if (i >= len)
            {
                return null;
            }

            // Saltar comentario de línea //
            if (i + 1 < len && input[i] == '/' && input[i + 1] == '/')
            {
                while (i < len && input[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            // ¿Empieza por "event" seguido de separador?
            if (i + 5 < len &&
                string.Compare(input, i, "event", 0, 5, StringComparison.OrdinalIgnoreCase) == 0 &&
                char.IsWhiteSpace(input[i + 5]))
            {
                var nameStart = i + 5;
                while (nameStart < len && char.IsWhiteSpace(input[nameStart]) && input[nameStart] != '\n')
                {
                    nameStart++;
                }

                var nameEnd = nameStart;
                while (nameEnd < len && !char.IsWhiteSpace(input[nameEnd]) && input[nameEnd] != '{')
                {
                    nameEnd++;
                }

                if (nameEnd > nameStart)
                {
                    var eventName = input[nameStart..nameEnd].Trim('"');
                    var braceScan = nameEnd;
                    while (braceScan < len)
                    {
                        if (braceScan + 1 < len && input[braceScan] == '/' && input[braceScan + 1] == '/')
                        {
                            while (braceScan < len && input[braceScan] != '\n')
                            {
                                braceScan++;
                            }

                            continue;
                        }

                        if (input[braceScan] == '{')
                        {
                            return (i, braceScan, eventName);
                        }

                        if (!char.IsWhiteSpace(input[braceScan]))
                        {
                            break;
                        }

                        braceScan++;
                    }
                }
            }

            // Avanzar al siguiente token o línea
            while (i < len && input[i] != '\n')
            {
                if (input[i] == '{')
                {
                    var end = FindMatchingClosingBrace(input, i);
                    i = end >= 0 ? end + 1 : len;
                    break;
                }

                i++;
            }
        }

        return null;
    }

    private static int FindMatchingClosingBrace(string input, int openBraceIndex)
    {
        var depth = 0;
        var inQuotes = false;

        for (var i = openBraceIndex; i < input.Length; i++)
        {
            var ch = input[i];
            if (!inQuotes && ch == '/' && i + 1 < input.Length && input[i + 1] == '/')
            {
                while (i < input.Length && input[i] != '\n')
                {
                    i++;
                }

                continue;
            }

            if (ch == '"')
            {
                inQuotes = !inQuotes;
                continue;
            }

            if (inQuotes)
            {
                continue;
            }

            if (ch == '{')
            {
                depth++;
            }
            else if (ch == '}')
            {
                depth--;
                if (depth == 0)
                {
                    return i;
                }
            }
        }

        return -1;
    }

    private static ParsedEventBlock ParseEventBody(string eventName, string innerBody)
    {
        var animates = new List<ParsedAnimateCommand>();
        var runs = new List<ParsedRunEventCommand>();

        var lines = innerBody.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
        foreach (var rawLine in lines)
        {
            var stripped = StripInlineComment(rawLine).Trim();
            if (string.IsNullOrWhiteSpace(stripped))
            {
                continue;
            }

            var tokens = TokenizeScriptLine(stripped);
            if (tokens.Count == 0)
            {
                continue;
            }

            if (string.Equals(tokens[0], "Animate", StringComparison.OrdinalIgnoreCase) && tokens.Count >= 7)
            {
                var delay = double.TryParse(tokens[5], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0.0;
                var duration = double.TryParse(tokens[6], NumberStyles.Float, CultureInfo.InvariantCulture, out var dur) ? dur : 0.0;
                animates.Add(new ParsedAnimateCommand(
                    tokens[1],
                    tokens[2],
                    tokens[3],
                    tokens[4],
                    delay,
                    duration));
            }
            else if (string.Equals(tokens[0], "RunEvent", StringComparison.OrdinalIgnoreCase) && tokens.Count >= 3)
            {
                var delay = double.TryParse(tokens[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : 0.0;
                runs.Add(new ParsedRunEventCommand(tokens[1], delay));
            }
        }

        return new ParsedEventBlock(eventName, animates, runs);
    }

    private static string StripInlineComment(string line)
    {
        var inQuotes = false;
        for (var i = 0; i + 1 < line.Length; i++)
        {
            if (line[i] == '"')
            {
                inQuotes = !inQuotes;
            }
            else if (!inQuotes && line[i] == '/' && line[i + 1] == '/')
            {
                return line[..i];
            }
        }

        return line;
    }

    private static List<string> TokenizeScriptLine(string line)
    {
        var tokens = new List<string>();
        var i = 0;
        var len = line.Length;

        while (i < len)
        {
            while (i < len && char.IsWhiteSpace(line[i]))
            {
                i++;
            }

            if (i >= len)
            {
                break;
            }

            if (line[i] == '"')
            {
                i++;
                var start = i;
                while (i < len && line[i] != '"')
                {
                    i++;
                }

                tokens.Add(line[start..i]);
                if (i < len && line[i] == '"')
                {
                    i++;
                }
            }
            else
            {
                var start = i;
                while (i < len && !char.IsWhiteSpace(line[i]))
                {
                    i++;
                }

                tokens.Add(line[start..i]);
            }
        }

        return tokens;
    }

    private static async Task WriteUtf8WithoutBomAtomicAsync(
        string path,
        string content,
        CancellationToken cancellationToken)
    {
        var tmpPath = path + ".tmp";
        await File.WriteAllTextAsync(tmpPath, content, new UTF8Encoding(false), cancellationToken);
        File.Move(tmpPath, path, overwrite: true);
    }

    private sealed record ParsedAnimateCommand(
        string ControlName,
        string Property,
        string Value,
        string Interpolation,
        double Delay,
        double Duration);

    private sealed record ParsedRunEventCommand(string EventName, double Delay);

    private sealed record ParsedEventBlock(
        string EventName,
        IReadOnlyList<ParsedAnimateCommand> AnimateCommands,
        IReadOnlyList<ParsedRunEventCommand> RunEvents);

    private sealed class TopLevelSegment
    {
        public bool IsEvent { get; private init; }
        public string? EventName { get; private init; }
        public string RawText { get; private init; } = string.Empty;
        public ParsedEventBlock? ParsedEvent { get; private init; }

        public static TopLevelSegment Trivia(string rawText) => new()
        {
            IsEvent = false,
            RawText = rawText
        };

        public static TopLevelSegment Event(string eventName, string rawText, ParsedEventBlock parsed) => new()
        {
            IsEvent = true,
            EventName = eventName,
            RawText = rawText,
            ParsedEvent = parsed
        };
    }
}
