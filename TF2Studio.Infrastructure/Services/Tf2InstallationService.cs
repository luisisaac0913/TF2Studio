using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.Infrastructure.Services;

/// <summary>
/// Detecta la ruta estándar de Steam / TF2 (y libraryfolders.vdf) o usa la carpeta seleccionada por el usuario.
/// </summary>
public sealed partial class Tf2InstallationService : ITf2InstallationService
{
    private readonly IUserPreferencesStore _preferencesStore;
    private readonly IReadOnlyList<string> _steamRoots;

    public Tf2InstallationService(IUserPreferencesStore preferencesStore)
        : this(preferencesStore, GetDefaultSteamRoots(), fromOverride: false)
    {
    }

    private Tf2InstallationService(
        IUserPreferencesStore preferencesStore,
        IEnumerable<string> steamRootsOverride,
        bool fromOverride)
    {
        _preferencesStore = preferencesStore;
        _steamRoots = steamRootsOverride
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Select(Path.GetFullPath)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
    }

    public static Tf2InstallationService CreateWithSteamRoots(
        IUserPreferencesStore preferencesStore,
        IEnumerable<string> steamRootsOverride) =>
        new(preferencesStore, steamRootsOverride, fromOverride: true);

    public async Task<Tf2InstallationInfo> DetectAsync(CancellationToken cancellationToken = default)
    {
        var prefsResult = await _preferencesStore.LoadAsync(cancellationToken);
        if (prefsResult.IsSuccess &&
            prefsResult.Value is not null &&
            !string.IsNullOrWhiteSpace(prefsResult.Value.Tf2Directory))
        {
            var savedResolved = ResolveFromSelectedPath(prefsResult.Value.Tf2Directory);
            if (savedResolved.IsSuccess)
            {
                return savedResolved.Value! with { DetectionSource = "Preferencia guardada" };
            }
        }

        foreach (var candidateTf in EnumerateSteamTfCandidates())
        {
            if (Directory.Exists(candidateTf))
            {
                var resolved = ResolveFromSelectedPath(candidateTf);
                if (resolved.IsSuccess)
                {
                    return resolved.Value! with { DetectionSource = "Detección automática de Steam" };
                }
            }
        }

        return new Tf2InstallationInfo(string.Empty, string.Empty, IsValid: false, "No detectado");
    }

    public Result<Tf2InstallationInfo> ResolveFromSelectedPath(string? selectedPath)
    {
        if (string.IsNullOrWhiteSpace(selectedPath))
        {
            return Result<Tf2InstallationInfo>.Failure(
                "Tf2.EmptyPath",
                "Selecciona la carpeta 'tf' o 'tf/custom' de Team Fortress 2.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(selectedPath.Trim());
        }
        catch (Exception ex)
        {
            return Result<Tf2InstallationInfo>.Failure("Tf2.InvalidPath", $"Ruta no válida: {ex.Message}");
        }

        if (!Directory.Exists(fullPath))
        {
            return Result<Tf2InstallationInfo>.Failure(
                "Tf2.DirectoryNotFound",
                $"La carpeta '{fullPath}' no existe.");
        }

        var dirInfo = new DirectoryInfo(fullPath);

        // Caso 1: El usuario eligió directamente ".../tf/custom"
        if (string.Equals(dirInfo.Name, "custom", StringComparison.OrdinalIgnoreCase) &&
            dirInfo.Parent is not null &&
            LooksLikeTfDirectory(dirInfo.Parent.FullName))
        {
            return Result<Tf2InstallationInfo>.Success(
                new Tf2InstallationInfo(dirInfo.Parent.FullName, fullPath, IsValid: true, "Carpeta tf/custom seleccionada"));
        }

        // Caso 2: El usuario eligió ".../tf"
        if (LooksLikeTfDirectory(fullPath))
        {
            var customDir = Path.Combine(fullPath, "custom");
            return Result<Tf2InstallationInfo>.Success(
                new Tf2InstallationInfo(fullPath, customDir, IsValid: true, "Carpeta tf seleccionada"));
        }

        // Caso 3: El usuario eligió la raíz ".../Team Fortress 2"
        var nestedTf = Path.Combine(fullPath, "tf");
        if (Directory.Exists(nestedTf) && LooksLikeTfDirectory(nestedTf))
        {
            return Result<Tf2InstallationInfo>.Success(
                new Tf2InstallationInfo(nestedTf, Path.Combine(nestedTf, "custom"), IsValid: true, "Carpeta Team Fortress 2 seleccionada"));
        }

        // Caso 4: Carpeta personalizada llamada "custom"
        if (string.Equals(dirInfo.Name, "custom", StringComparison.OrdinalIgnoreCase) && dirInfo.Parent is not null)
        {
            return Result<Tf2InstallationInfo>.Success(
                new Tf2InstallationInfo(dirInfo.Parent.FullName, fullPath, IsValid: true, "Carpeta custom seleccionada"));
        }

        return Result<Tf2InstallationInfo>.Failure(
            "Tf2.InvalidDirectory",
            "La carpeta seleccionada no parece ser 'tf' ni 'tf/custom' de Team Fortress 2.");
    }

    public async Task<Result<Tf2InstallationInfo>> SaveManualDirectoryAsync(
        string selectedPath,
        CancellationToken cancellationToken = default)
    {
        var resolved = ResolveFromSelectedPath(selectedPath);
        if (resolved.IsFailure)
        {
            return resolved;
        }

        var prefsResult = await _preferencesStore.LoadAsync(cancellationToken);
        var prefs = prefsResult.IsSuccess && prefsResult.Value is not null
            ? prefsResult.Value
            : new UserPreferences();

        prefs.Tf2Directory = resolved.Value!.TfDirectory;
        var saveResult = await _preferencesStore.SaveAsync(prefs, cancellationToken);
        if (saveResult.IsFailure)
        {
            return Result<Tf2InstallationInfo>.Failure(saveResult.ErrorCode!, saveResult.ErrorMessage!);
        }

        return Result<Tf2InstallationInfo>.Success(
            resolved.Value with { DetectionSource = "Seleccionada manualmente" });
    }

    private IEnumerable<string> EnumerateSteamTfCandidates()
    {
        var candidates = new List<string>();
        foreach (var steamRoot in _steamRoots)
        {
            candidates.Add(Path.Combine(steamRoot, "steamapps", "common", "Team Fortress 2", "tf"));

            var libraryVdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
            if (File.Exists(libraryVdf))
            {
                foreach (var libPath in ParseLibraryPaths(libraryVdf))
                {
                    candidates.Add(Path.Combine(libPath, "steamapps", "common", "Team Fortress 2", "tf"));
                }
            }
        }

        return candidates.Distinct(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<string> ParseLibraryPaths(string libraryFoldersVdfPath)
    {
        string text;
        try
        {
            text = File.ReadAllText(libraryFoldersVdfPath);
        }
        catch
        {
            yield break;
        }

        foreach (Match match in LibraryPathRegex().Matches(text))
        {
            var raw = match.Groups["path"].Value.Replace("\\\\", "\\", StringComparison.Ordinal);
            if (!string.IsNullOrWhiteSpace(raw))
            {
                yield return raw;
            }
        }
    }

    private static bool LooksLikeTfDirectory(string path) =>
        string.Equals(new DirectoryInfo(path).Name, "tf", StringComparison.OrdinalIgnoreCase) ||
        File.Exists(Path.Combine(path, "gameinfo.txt")) ||
        Directory.Exists(Path.Combine(path, "custom"));

    private static IReadOnlyList<string> GetDefaultSteamRoots()
    {
        var roots = new List<string>();
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        if (!string.IsNullOrWhiteSpace(pf86))
        {
            roots.Add(Path.Combine(pf86, "Steam"));
        }

        var envPf86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
        if (!string.IsNullOrWhiteSpace(envPf86))
        {
            roots.Add(Path.Combine(envPf86, "Steam"));
        }

        var pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
        if (!string.IsNullOrWhiteSpace(pf))
        {
            roots.Add(Path.Combine(pf, "Steam"));
        }

        roots.Add(@"C:\Program Files (x86)\Steam");
        roots.Add(@"C:\Program Files\Steam");
        return roots.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
    }

    [GeneratedRegex("\"path\"\\s+\"(?<path>[^\"]+)\"", RegexOptions.IgnoreCase)]
    private static partial Regex LibraryPathRegex();
}

