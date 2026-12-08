using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.Results;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.App.Services;

/// <summary>
/// Carga fuentes reales .ttf/.otf de TF2 desde el proyecto, tf/resource/ o tf2_misc_dir.vpk (vía caché local)
/// y las resuelve como System.Windows.Media.FontFamily para WPF.
/// </summary>
public sealed class Tf2FontRegistryService
{
    private readonly ClientSchemeService _schemeService;
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly ILogPathProvider _logPathProvider;
    private readonly ILogger<Tf2FontRegistryService> _logger;

    private readonly ConcurrentDictionary<string, FontFamily> _familiesByAlias = new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, FontFamily> _familiesByNormalized = new(StringComparer.OrdinalIgnoreCase);
    private readonly SemaphoreSlim _loadGate = new(1, 1);

    public Tf2FontRegistryService(
        ClientSchemeService schemeService,
        ITf2InstallationService tf2InstallationService,
        ILogPathProvider logPathProvider,
        ILogger<Tf2FontRegistryService> logger)
    {
        _schemeService = schemeService;
        _tf2InstallationService = tf2InstallationService;
        _logPathProvider = logPathProvider;
        _logger = logger;
    }

    public void InvalidateCache()
    {
        _familiesByAlias.Clear();
        _familiesByNormalized.Clear();
    }

    public async Task EnsureFontsLoadedAsync(
        string projectRootDirectory,
        VdfDocument? schemeDocument,
        CancellationToken cancellationToken = default)
    {
        await _loadGate.WaitAsync(cancellationToken);
        try
        {
            var customEntries = _schemeService.GetCustomFontFiles(schemeDocument);
            var candidateFiles = new List<string>();

            // 1. Fuentes dentro del proyecto (resource/ y resource/fonts/)
            CollectDiskFontFiles(Path.Combine(projectRootDirectory, "resource"), candidateFiles);

            // 2. Fuentes desde instalación real de TF2 (tf/resource/ o tf2_misc_dir.vpk -> FontCache/)
            var tf2Info = await _tf2InstallationService.DetectAsync(cancellationToken);
            if (tf2Info.IsValid && !string.IsNullOrWhiteSpace(tf2Info.TfDirectory))
            {
                CollectDiskFontFiles(Path.Combine(tf2Info.TfDirectory, "resource"), candidateFiles);

                var vpkPath = Path.Combine(tf2Info.TfDirectory, "tf2_misc_dir.vpk");
                if (File.Exists(vpkPath))
                {
                    await ExtractVpkFontsToCacheAsync(vpkPath, customEntries, candidateFiles, cancellationToken);
                }
            }

            foreach (var fontFile in candidateFiles.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                cancellationToken.ThrowIfCancellationRequested();
                RegisterFontFile(fontFile, customEntries);
            }

            // Alias comunes en HUDs de TF2
            if (!_familiesByAlias.ContainsKey("TF2Icons") &&
                _familiesByAlias.TryGetValue("tf", out var tfIconFamily))
            {
                RegisterAlias("TF2Icons", tfIconFamily);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudieron cargar todas las fuentes personalizadas de TF2.");
        }
        finally
        {
            _loadGate.Release();
        }
    }

    public FontFamily ResolveWpfFontFamily(VdfDocument? schemeDocument, string? fontKeyOrFamily)
    {
        var metadata = _schemeService.ResolveFontMetadata(schemeDocument, fontKeyOrFamily);

        if (TryLookupFont(metadata.FamilyName, out var loaded))
        {
            return loaded;
        }

        if (!string.IsNullOrWhiteSpace(fontKeyOrFamily) &&
            TryLookupFont(fontKeyOrFamily.Trim(), out loaded))
        {
            return loaded;
        }

        return new FontFamily(metadata.FamilyName);
    }

    public double ResolveFontSize(VdfDocument? schemeDocument, string? fontKeyOrFamily) =>
        _schemeService.ResolveFontMetadata(schemeDocument, fontKeyOrFamily).ApproximatePixelSize;

    public string? ReadFontFamilyName(string fontFilePath)
    {
        if (string.IsNullOrWhiteSpace(fontFilePath) || !File.Exists(fontFilePath))
        {
            return null;
        }

        try
        {
            var fullPath = Path.GetFullPath(fontFilePath);
            var glyph = new GlyphTypeface(new Uri(fullPath, UriKind.Absolute));
            var enUs = CultureInfo.GetCultureInfo("en-US");

            if (glyph.FamilyNames.TryGetValue(enUs, out var enFamily) &&
                !string.IsNullOrWhiteSpace(enFamily))
            {
                return enFamily.Trim();
            }

            var firstFamily = glyph.FamilyNames.Values.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            if (!string.IsNullOrWhiteSpace(firstFamily))
            {
                return firstFamily.Trim();
            }

            if (glyph.Win32FamilyNames.TryGetValue(enUs, out var win32En) &&
                !string.IsNullOrWhiteSpace(win32En))
            {
                return win32En.Trim();
            }

            var firstWin32 = glyph.Win32FamilyNames.Values.FirstOrDefault(n => !string.IsNullOrWhiteSpace(n));
            if (!string.IsNullOrWhiteSpace(firstWin32))
            {
                return firstWin32.Trim();
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "No se pudo extraer FamilyName con GlyphTypeface para {FontPath}", fontFilePath);
        }

        return Path.GetFileNameWithoutExtension(fontFilePath);
    }

    public async Task<Result<ProjectCustomFont>> ImportAndRegisterCustomFontAsync(
        StudioProject project,
        string sourceFontPath,
        VdfDocument? schemeDocument,
        IHudScreenService hudScreenService,
        Func<ProjectCustomFont, VdfDocument?, string?>? prepareSchemeBeforeSave = null,
        CancellationToken cancellationToken = default)
    {
        var importResult = _schemeService.ImportCustomFont(
            project.RootDirectory,
            sourceFontPath,
            schemeDocument,
            ReadFontFamilyName);
        if (importResult.IsFailure || importResult.Value is null)
        {
            return Result<ProjectCustomFont>.Failure(
                importResult.ErrorCode ?? "Font.ImportFailed",
                importResult.ErrorMessage ?? "No se pudo importar la fuente personalizada.");
        }

        var imported = importResult.Value.CustomFont;
        prepareSchemeBeforeSave?.Invoke(imported, schemeDocument);

        if (schemeDocument is not null)
        {
            var saveResult = await hudScreenService.SaveClientSchemeAsync(project, schemeDocument, cancellationToken);
            if (saveResult.IsFailure)
            {
                return Result<ProjectCustomFont>.Failure(
                    saveResult.ErrorCode ?? "Hud.ClientSchemeSaveFailed",
                    saveResult.ErrorMessage ?? "No se pudo guardar resource/clientscheme.res tras importar la fuente.");
            }
        }

        InvalidateCache();
        await EnsureFontsLoadedAsync(project.RootDirectory, schemeDocument, cancellationToken);
        return Result<ProjectCustomFont>.Success(imported);
    }

    private bool TryLookupFont(string key, out FontFamily family)
    {
        if (_familiesByAlias.TryGetValue(key, out family!))
        {
            return true;
        }

        var normalized = NormalizeKey(key);
        return _familiesByNormalized.TryGetValue(normalized, out family!);
    }

    private void RegisterFontFile(string fontFilePath, IReadOnlyList<CustomFontFileEntry> customEntries)
    {
        try
        {
            var fullPath = Path.GetFullPath(fontFilePath);
            if (!File.Exists(fullPath))
            {
                return;
            }

            var fileUri = new Uri(fullPath, UriKind.Absolute);
            var loadedFamilies = Fonts.GetFontFamilies(fileUri);
            FontFamily? primaryFamily = null;

            foreach (var fam in loadedFamilies)
            {
                primaryFamily ??= fam;
                foreach (var famName in fam.FamilyNames.Values)
                {
                    if (!string.IsNullOrWhiteSpace(famName))
                    {
                        RegisterAlias(famName, fam);
                    }
                }
            }

            if (primaryFamily is null)
            {
                return;
            }

            var fileName = Path.GetFileName(fullPath);
            var baseName = Path.GetFileNameWithoutExtension(fullPath);
            RegisterAlias(baseName, primaryFamily);

            try
            {
                var glyph = new GlyphTypeface(fileUri);
                foreach (var name in glyph.FamilyNames.Values.Concat(glyph.Win32FamilyNames.Values))
                {
                    if (!string.IsNullOrWhiteSpace(name))
                    {
                        RegisterAlias(name, primaryFamily);
                    }
                }
            }
            catch
            {
                // Ignorar fuentes cuyos metadatos GlyphTypeface no se puedan leer adicionalmente
            }

            foreach (var entry in customEntries)
            {
                if (string.Equals(Path.GetFileName(entry.RelativeFontPath), fileName, StringComparison.OrdinalIgnoreCase))
                {
                    if (!string.IsNullOrWhiteSpace(entry.DeclaredName))
                    {
                        RegisterAlias(entry.DeclaredName, primaryFamily);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Omitiendo fuente no compatible en WPF: {FontPath}", fontFilePath);
        }
    }

    private void RegisterAlias(string alias, FontFamily family)
    {
        if (string.IsNullOrWhiteSpace(alias))
        {
            return;
        }

        _familiesByAlias.TryAdd(alias.Trim(), family);
        _familiesByNormalized.TryAdd(NormalizeKey(alias), family);
    }

    private async Task ExtractVpkFontsToCacheAsync(
        string vpkPath,
        IReadOnlyList<CustomFontFileEntry> customEntries,
        List<string> candidateFiles,
        CancellationToken cancellationToken)
    {
        var cacheDir = ResolveWritableFontCacheDirectory();
        var existingNames = new HashSet<string>(
            candidateFiles.Select(Path.GetFileName).Where(n => n is not null)!,
            StringComparer.OrdinalIgnoreCase);

        var vpkPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in customEntries)
        {
            var rel = entry.RelativeFontPath.TrimStart('/');
            if (rel.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) ||
                rel.EndsWith(".otf", StringComparison.OrdinalIgnoreCase))
            {
                vpkPaths.Add(rel);
            }
        }

        foreach (var ext in new[] { "ttf", "otf" })
        {
            foreach (var found in VpkDirectoryReader.ReadEntriesByExtension(vpkPath, ext, "resource/"))
            {
                vpkPaths.Add(found);
            }
        }

        foreach (var relPath in vpkPaths)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var fileName = Path.GetFileName(relPath);
            if (string.IsNullOrWhiteSpace(fileName) || existingNames.Contains(fileName))
            {
                continue;
            }

            var cachedFilePath = Path.Combine(cacheDir, fileName);
            if (!File.Exists(cachedFilePath) || new FileInfo(cachedFilePath).Length == 0)
            {
                var bytes = VpkDirectoryReader.ReadEntryBytes(vpkPath, relPath);
                if (bytes is { Length: > 0 })
                {
                    await File.WriteAllBytesAsync(cachedFilePath, bytes, cancellationToken);
                }
            }

            if (File.Exists(cachedFilePath))
            {
                candidateFiles.Add(cachedFilePath);
                existingNames.Add(fileName);
            }
        }
    }

    private string ResolveWritableFontCacheDirectory()
    {
        var preferred = Path.Combine(_logPathProvider.AppDataDirectory, "FontCache");
        try
        {
            Directory.CreateDirectory(preferred);
            var probe = Path.Combine(preferred, ".write_test");
            File.WriteAllBytes(probe, [1]);
            File.Delete(probe);
            return preferred;
        }
        catch
        {
            var fallback = Path.Combine(Path.GetTempPath(), "TF2Studio", "FontCache");
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }

    private static void CollectDiskFontFiles(string directory, List<string> target)
    {
        if (!Directory.Exists(directory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(directory, "*.*", SearchOption.AllDirectories))
        {
            var ext = Path.GetExtension(file);
            if (ext.Equals(".ttf", StringComparison.OrdinalIgnoreCase) ||
                ext.Equals(".otf", StringComparison.OrdinalIgnoreCase))
            {
                target.Add(file);
            }
        }
    }

    private static string NormalizeKey(string text) =>
        new(text.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
}

