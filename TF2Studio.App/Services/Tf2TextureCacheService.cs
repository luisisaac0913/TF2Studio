using System.Collections.Concurrent;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Extensions.Logging;
using TF2Studio.Application.Interfaces;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.App.Services;

/// <summary>
/// Resuelve, decodifica y cachea texturas reales .vmt/.vtf desde el proyecto, carpeta tf/materials/
/// o archivos VPK (tf2_misc_dir.vpk y tf2_textures_dir.vpk) como BitmapSource congelado para WPF.
/// </summary>
public sealed class Tf2TextureCacheService
{
    private readonly ITf2InstallationService _tf2InstallationService;
    private readonly VdfParser _vdfParser;
    private readonly ILogPathProvider _logPathProvider;
    private readonly ILogger<Tf2TextureCacheService> _logger;

    private readonly SemaphoreSlim _initGate = new(1, 1);
    private readonly ConcurrentDictionary<string, Dictionary<string, VpkArchiveEntry>> _vpkIndices =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, VmtMaterialInfo?> _vmtCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, RgbaImage?> _rgbaCache =
        new(StringComparer.OrdinalIgnoreCase);
    private readonly ConcurrentDictionary<string, BitmapSource?> _bitmapCache =
        new(StringComparer.OrdinalIgnoreCase);

    private string? _configuredTfDirectory;

    public Tf2TextureCacheService(
        ITf2InstallationService tf2InstallationService,
        VdfParser vdfParser,
        ILogPathProvider logPathProvider,
        ILogger<Tf2TextureCacheService> logger)
    {
        _tf2InstallationService = tf2InstallationService;
        _vdfParser = vdfParser;
        _logPathProvider = logPathProvider;
        _logger = logger;
    }

    public async Task EnsureInitializedAsync(CancellationToken cancellationToken = default)
    {
        await _initGate.WaitAsync(cancellationToken);
        try
        {
            var info = await _tf2InstallationService.DetectAsync(cancellationToken);
            var nextTfDir = info.IsValid && !string.IsNullOrWhiteSpace(info.TfDirectory)
                ? info.TfDirectory
                : null;

            if (!string.Equals(_configuredTfDirectory, nextTfDir, StringComparison.OrdinalIgnoreCase))
            {
                _configuredTfDirectory = nextTfDir;
                _vpkIndices.Clear();
                _vmtCache.Clear();
                _rgbaCache.Clear();
                _bitmapCache.Clear();
            }

            if (_configuredTfDirectory is null)
            {
                return;
            }

            var miscVpk = Path.Combine(_configuredTfDirectory, "tf2_misc_dir.vpk");
            var texturesVpk = Path.Combine(_configuredTfDirectory, "tf2_textures_dir.vpk");

            await Task.Run(() =>
            {
                cancellationToken.ThrowIfCancellationRequested();
                EnsureVpkIndexed(miscVpk);
                cancellationToken.ThrowIfCancellationRequested();
                EnsureVpkIndexed(texturesVpk);
            }, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "No se pudieron indexar los archivos VPK de texturas de TF2.");
        }
        finally
        {
            _initGate.Release();
        }
    }

    public BitmapSource? ResolveTexture(
        string projectRootDirectory,
        string? rawImageValue,
        HudColor? explicitTint = null)
    {
        if (string.IsNullOrWhiteSpace(rawImageValue))
        {
            return null;
        }

        // Los GIF animados locales los maneja AnimatedGifImage vía SourcePath.
        if (rawImageValue.Trim().EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var tintKey = explicitTint is { } t ? $"{t.R},{t.G},{t.B},{t.A}" : "none";
        var cacheKey = $"{projectRootDirectory}|{rawImageValue.Trim()}|{_configuredTfDirectory ?? ""}|{tintKey}";

        return _bitmapCache.GetOrAdd(cacheKey, _ =>
            LoadAndTintTextureCore(projectRootDirectory, rawImageValue.Trim(), explicitTint));
    }

    private BitmapSource? LoadAndTintTextureCore(
        string projectRootDirectory,
        string rawImageValue,
        HudColor? explicitTint)
    {
        try
        {
            // 1. Archivo local .png en el proyecto (manteniendo prioridad del HUD del usuario)
            var localPng = ResolveLocalDiskImage(projectRootDirectory, rawImageValue, ".png");
            if (localPng is not null)
            {
                var pngBytes = File.ReadAllBytes(localPng);
                var rgba = PngDecoder.Decode(pngBytes);
                return CreateFrozenBitmap(rgba, explicitTint);
            }

            // 2. Resolver .vmt / .vtf
            var candidates = VmtMaterialResolver.GetCandidateMaterialPaths(rawImageValue);
            HudColor? effectiveTint = explicitTint;

            foreach (var candidate in candidates)
            {
                var vmtRel = $"{candidate}.vmt";
                var vmtInfo = ResolveVmtInfo(projectRootDirectory, vmtRel);
                if (vmtInfo is not null)
                {
                    if (vmtInfo.ColorTint is { } vmtTint)
                    {
                        effectiveTint = CombineTints(explicitTint, vmtTint);
                    }

                    var rgbaFromVmt = ResolveVtfRgba(projectRootDirectory, vmtInfo.BaseTextureVtfPath);
                    if (rgbaFromVmt is not null)
                    {
                        return CreateFrozenBitmap(rgbaFromVmt, effectiveTint);
                    }
                }
            }

            // 3. Intentar .vtf directo si no hubo .vmt o faltó $basetexture
            foreach (var candidate in candidates)
            {
                var directVtfRel = $"{candidate}.vtf";
                var directRgba = ResolveVtfRgba(projectRootDirectory, directVtfRel);
                if (directRgba is not null)
                {
                    return CreateFrozenBitmap(directRgba, effectiveTint);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "No se pudo decodificar textura '{Image}'.", rawImageValue);
        }

        return null;
    }

    private VmtMaterialInfo? ResolveVmtInfo(string projectRootDirectory, string vmtRelativePath)
    {
        var cacheKey = $"{projectRootDirectory}|{vmtRelativePath}|{_configuredTfDirectory ?? ""}";
        return _vmtCache.GetOrAdd(cacheKey, _ =>
        {
            var bytes = ReadAssetBytes(projectRootDirectory, vmtRelativePath, checkTexturesVpkFirst: false);
            if (bytes is null || bytes.Length == 0)
            {
                return null;
            }

            var content = Encoding.UTF8.GetString(bytes);
            return VmtMaterialResolver.ParseVmt(content, _vdfParser);
        });
    }

    private RgbaImage? ResolveVtfRgba(string projectRootDirectory, string vtfRelativePath)
    {
        var cacheKey = $"{projectRootDirectory}|{vtfRelativePath}|{_configuredTfDirectory ?? ""}";
        return _rgbaCache.GetOrAdd(cacheKey, _ =>
        {
            // Primero buscar en el proyecto del usuario o disco suelto de TF2
            var localBytes = ReadDiskAssetBytes(projectRootDirectory, vtfRelativePath);
            if (localBytes is not null)
            {
                return VtfDecoder.Decode(localBytes);
            }

            // Luego caché de disco para VTFs extraídos de VPK
            var diskCacheFile = GetTextureCacheFilePath(vtfRelativePath);
            if (File.Exists(diskCacheFile))
            {
                try
                {
                    var cachedBytes = File.ReadAllBytes(diskCacheFile);
                    return VtfDecoder.Decode(cachedBytes);
                }
                catch
                {
                    // Si el archivo cacheado estuviera dañado, se vuelve a extraer del VPK.
                }
            }

            var vpkBytes = ReadVpkAssetBytes(vtfRelativePath, checkTexturesVpkFirst: false);
            if (vpkBytes is null || vpkBytes.Length == 0)
            {
                return null;
            }

            TryWriteDiskCache(diskCacheFile, vpkBytes);
            return VtfDecoder.Decode(vpkBytes);
        });
    }

    private byte[]? ReadAssetBytes(string projectRootDirectory, string relativePath, bool checkTexturesVpkFirst) =>
        ReadDiskAssetBytes(projectRootDirectory, relativePath)
        ?? ReadVpkAssetBytes(relativePath, checkTexturesVpkFirst);

    private byte[]? ReadDiskAssetBytes(string projectRootDirectory, string relativePath)
    {
        var osRelative = relativePath.Replace('/', Path.DirectorySeparatorChar);
        var projectFile = Path.Combine(projectRootDirectory, osRelative);
        if (File.Exists(projectFile))
        {
            return File.ReadAllBytes(projectFile);
        }

        if (!string.IsNullOrWhiteSpace(_configuredTfDirectory))
        {
            var tfFile = Path.Combine(_configuredTfDirectory, osRelative);
            if (File.Exists(tfFile))
            {
                return File.ReadAllBytes(tfFile);
            }
        }

        return null;
    }

    private byte[]? ReadVpkAssetBytes(string relativePath, bool checkTexturesVpkFirst)
    {
        if (string.IsNullOrWhiteSpace(_configuredTfDirectory))
        {
            return null;
        }

        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        var miscVpk = Path.Combine(_configuredTfDirectory, "tf2_misc_dir.vpk");
        var texturesVpk = Path.Combine(_configuredTfDirectory, "tf2_textures_dir.vpk");

        string[] order = checkTexturesVpkFirst
            ? [texturesVpk, miscVpk]
            : [miscVpk, texturesVpk];

        foreach (var vpkPath in order)
        {
            if (!File.Exists(vpkPath))
            {
                continue;
            }

            var index = EnsureVpkIndexed(vpkPath);
            if (index.TryGetValue(normalized, out var entry))
            {
                return VpkDirectoryReader.ReadIndexedEntryBytes(vpkPath, entry);
            }
        }

        return null;
    }

    private Dictionary<string, VpkArchiveEntry> EnsureVpkIndexed(string vpkPath)
    {
        if (!File.Exists(vpkPath))
        {
            return [];
        }

        return _vpkIndices.GetOrAdd(vpkPath, VpkDirectoryReader.BuildIndex);
    }

    private static string? ResolveLocalDiskImage(string projectRootDirectory, string imageValue, string extension)
    {
        var normalized = imageValue.Trim().Replace('/', Path.DirectorySeparatorChar);
        var cleanRel = normalized.TrimStart('.', Path.DirectorySeparatorChar);
        if (cleanRel.StartsWith($"vgui{Path.DirectorySeparatorChar}", StringComparison.OrdinalIgnoreCase))
        {
            cleanRel = cleanRel[5..];
        }

        string[] candidates =
        [
            Path.Combine(projectRootDirectory, "materials", "vgui", normalized),
            Path.Combine(projectRootDirectory, "materials", "vgui", $"{cleanRel}{extension}"),
            Path.Combine(projectRootDirectory, "materials", cleanRel),
            Path.Combine(projectRootDirectory, normalized)
        ];

        return candidates.FirstOrDefault(p =>
            File.Exists(p) && p.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
    }

    private string GetTextureCacheFilePath(string vtfRelativePath)
    {
        var cacheRoot = ResolveCacheDirectory();
        var hashBytes = SHA256.HashData(Encoding.UTF8.GetBytes(vtfRelativePath.ToLowerInvariant()));
        var hashPrefix = Convert.ToHexString(hashBytes)[..16];
        var safeFileName = Path.GetFileNameWithoutExtension(vtfRelativePath);
        return Path.Combine(cacheRoot, $"{safeFileName}_{hashPrefix}.vtf");
    }

    private string ResolveCacheDirectory()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (!string.IsNullOrWhiteSpace(localAppData))
        {
            var preferred = Path.Combine(localAppData, "TF2Studio", "TextureCache");
            try
            {
                Directory.CreateDirectory(preferred);
                return preferred;
            }
            catch
            {
                // Fallback por si el entorno restringe LocalAppData
            }
        }

        var fallback = Path.Combine(Path.GetDirectoryName(_logPathProvider.LogDirectory) ?? Path.GetTempPath(), "TextureCache");
        Directory.CreateDirectory(fallback);
        return fallback;
    }

    private static void TryWriteDiskCache(string path, byte[] data)
    {
        try
        {
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrWhiteSpace(dir))
            {
                Directory.CreateDirectory(dir);
            }

            if (!File.Exists(path))
            {
                File.WriteAllBytes(path, data);
            }
        }
        catch
        {
            // Caché opcional; si falla no bloquea el renderizado en memoria.
        }
    }

    private static HudColor? CombineTints(HudColor? explicitTint, HudColor vmtTint)
    {
        if (explicitTint is not { } exp)
        {
            return vmtTint;
        }

        return new HudColor(
            (byte)((exp.R * vmtTint.R) / 255),
            (byte)((exp.G * vmtTint.G) / 255),
            (byte)((exp.B * vmtTint.B) / 255),
            (byte)((exp.A * vmtTint.A) / 255));
    }

    private static BitmapSource CreateFrozenBitmap(RgbaImage rgba, HudColor? tint)
    {
        var bgra = new byte[rgba.Pixels.Length];
        var applyTint = tint is { } t && (t.R != 255 || t.G != 255 || t.B != 255 || t.A != 255);

        if (applyTint && tint is { } c)
        {
            for (var i = 0; i < rgba.Pixels.Length; i += 4)
            {
                bgra[i] = (byte)((rgba.Pixels[i + 2] * c.B) / 255);
                bgra[i + 1] = (byte)((rgba.Pixels[i + 1] * c.G) / 255);
                bgra[i + 2] = (byte)((rgba.Pixels[i] * c.R) / 255);
                bgra[i + 3] = (byte)((rgba.Pixels[i + 3] * c.A) / 255);
            }
        }
        else
        {
            for (var i = 0; i < rgba.Pixels.Length; i += 4)
            {
                bgra[i] = rgba.Pixels[i + 2];
                bgra[i + 1] = rgba.Pixels[i + 1];
                bgra[i + 2] = rgba.Pixels[i];
                bgra[i + 3] = rgba.Pixels[i + 3];
            }
        }

        var bitmap = BitmapSource.Create(
            rgba.Width,
            rgba.Height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            bgra,
            rgba.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }
}

