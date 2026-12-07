using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.HUD.Services;

public sealed record Mp3InspectionResult(
    bool IsValidMp3,
    int SampleRate,
    bool IsTf2Compatible,
    string? WarningMessage);

public sealed record MenuMusicImportResult(
    string PrimaryRelativePath,
    int ImportedSlotsCount,
    int? SampleRate,
    string? WarningMessage);

/// <summary>
/// Gestiona el video de inicio (media/startupvids.txt + *.bik) y la música del menú principal
/// (todos los slots gamestartup1..29 y holiday/gamestartup_* en sound/ui/) de forma segura y reversible.
/// </summary>
public sealed class StartupAndMusicService
{
    public const string StartupVidsRelativePath = "media/startupvids.txt";
    public const string MediaRelativeDir = "media";
    public const string GameStartupMp3RelativePath = "sound/ui/gamestartup1.mp3";
    public const string GameStartupWavRelativePath = "sound/ui/gamestartup1.wav";
    public const int RequiredTf2Mp3SampleRate = 44100;
    public const int StandardMenuMusicSlotCount = 29;

    public static readonly IReadOnlyList<string> HolidayMenuMusicBasePaths =
    [
        "sound/ui/holiday/gamestartup_soldier",
        "sound/ui/holiday/gamestartup_saxxy",
        "sound/ui/holiday/gamestartup_halloween",
        "sound/ui/holiday/gamestartup_halloween1"
    ];

    public static readonly IReadOnlyList<string> AllMenuMusicBasePaths = BuildAllMenuMusicBasePaths();

    private static readonly int[] Mpeg1SampleRates = [44100, 48000, 32000];
    private static readonly int[] Mpeg2SampleRates = [22050, 24000, 16000];
    private static readonly int[] Mpeg25SampleRates = [11025, 12000, 8000];

    private readonly Tf2AudioAssetService _audioAssetService;

    public StartupAndMusicService(Tf2AudioAssetService audioAssetService)
    {
        _audioAssetService = audioAssetService;
    }

    private static IReadOnlyList<string> BuildAllMenuMusicBasePaths()
    {
        var list = new List<string>(StandardMenuMusicSlotCount + HolidayMenuMusicBasePaths.Count);
        for (var i = 1; i <= StandardMenuMusicSlotCount; i++)
        {
            list.Add($"sound/ui/gamestartup{i}");
        }

        list.AddRange(HolidayMenuMusicBasePaths);
        return list;
    }

    public async Task<Result> ApplyStartupVideoAsync(
        StudioProject project,
        MenuMediaSettings settings,
        string? pendingSourceBikPath = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentNullException.ThrowIfNull(settings);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result.Failure("StartupVideo.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        try
        {
            var mediaDir = Path.Combine(project.RootDirectory, MediaRelativeDir);
            var startupVidsPath = Path.Combine(mediaDir, "startupvids.txt");
            var utf8NoBom = new UTF8Encoding(false);

            if (settings.SkipStartupVideo)
            {
                DeleteCustomBikFiles(mediaDir, keepRelativePath: null);
                Directory.CreateDirectory(mediaDir);
                await File.WriteAllTextAsync(startupVidsPath, string.Empty, utf8NoBom, cancellationToken);
                settings.CustomStartupVideoPath = null;
                return Result.Success();
            }

            if (!string.IsNullOrWhiteSpace(pendingSourceBikPath))
            {
                if (!File.Exists(pendingSourceBikPath))
                {
                    return Result.Failure("StartupVideo.FileNotFound", "No se encontró el archivo de video .bik seleccionado.");
                }

                if (!string.Equals(Path.GetExtension(pendingSourceBikPath), ".bik", StringComparison.OrdinalIgnoreCase))
                {
                    return Result.Failure("StartupVideo.InvalidExtension", "El video de inicio de TF2 debe estar en formato Bink (.bik).");
                }

                Directory.CreateDirectory(mediaDir);
                var safeStem = SanitizeStem(Path.GetFileNameWithoutExtension(pendingSourceBikPath), "intro");
                var destFileName = $"{safeStem}.bik";
                var destRelative = $"{MediaRelativeDir}/{destFileName}";
                var destFull = Path.Combine(mediaDir, destFileName);

                DeleteCustomBikFiles(mediaDir, keepRelativePath: destRelative);
                if (!string.Equals(Path.GetFullPath(pendingSourceBikPath), Path.GetFullPath(destFull), StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(pendingSourceBikPath, destFull, overwrite: true);
                }

                settings.CustomStartupVideoPath = destRelative;
                await File.WriteAllTextAsync(startupVidsPath, destRelative + "\r\n", utf8NoBom, cancellationToken);
                return Result.Success();
            }

            if (!string.IsNullOrWhiteSpace(settings.CustomStartupVideoPath))
            {
                var relNorm = settings.CustomStartupVideoPath.Replace('\\', '/').TrimStart('/');
                var fullVideo = Path.Combine(project.RootDirectory, relNorm.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(fullVideo))
                {
                    Directory.CreateDirectory(mediaDir);
                    await File.WriteAllTextAsync(startupVidsPath, relNorm + "\r\n", utf8NoBom, cancellationToken);
                    return Result.Success();
                }

                settings.CustomStartupVideoPath = null;
            }

            DeleteStartupVideoFiles(project.RootDirectory);
            return Result.Success();
        }
        catch (Exception ex)
        {
            return Result.Failure("StartupVideo.ApplyFailed", $"No se pudo guardar la configuración de video de inicio: {ex.Message}");
        }
    }

    public async Task<Result<MenuMusicImportResult>> ImportMenuMusicAsync(
        StudioProject project,
        string sourceFilePath,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);

        if (string.IsNullOrWhiteSpace(project.RootDirectory) || !Directory.Exists(project.RootDirectory))
        {
            return Result<MenuMusicImportResult>.Failure("MenuMusic.ProjectNotFound", "La carpeta del proyecto no existe.");
        }

        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            return Result<MenuMusicImportResult>.Failure("MenuMusic.FileNotFound", "No se encontró el archivo de música seleccionado.");
        }

        var ext = Path.GetExtension(sourceFilePath).ToLowerInvariant();
        if (ext is not ".mp3" and not ".wav")
        {
            return Result<MenuMusicImportResult>.Failure("MenuMusic.UnsupportedFormat", "La música del menú debe estar en formato .mp3 o .wav.");
        }

        try
        {
            var rawBytes = await File.ReadAllBytesAsync(sourceFilePath, cancellationToken);
            string targetExt;
            string primaryRelativePath;
            byte[] bytesToWrite;
            int? sampleRate;
            string? warningMessage = null;

            if (ext == ".mp3")
            {
                var mp3Inspection = InspectMp3Bytes(rawBytes);
                if (!mp3Inspection.IsValidMp3)
                {
                    return Result<MenuMusicImportResult>.Failure(
                        "MenuMusic.InvalidMp3",
                        "El archivo .mp3 no contiene una cabecera MP3/ID3 válida.");
                }

                targetExt = ".mp3";
                primaryRelativePath = GameStartupMp3RelativePath;
                if (mp3Inspection.SampleRate > 0 &&
                    mp3Inspection.SampleRate != RequiredTf2Mp3SampleRate &&
                    OperatingSystem.IsWindows() &&
                    WindowsMediaFoundationMp3Converter.TryTranscodeTo44100Mp3Bytes(sourceFilePath, out var resampledMp3))
                {
                    bytesToWrite = resampledMp3;
                    sampleRate = RequiredTf2Mp3SampleRate;
                    warningMessage = null;
                }
                else
                {
                    bytesToWrite = rawBytes;
                    sampleRate = mp3Inspection.SampleRate > 0 ? mp3Inspection.SampleRate : null;
                    warningMessage = mp3Inspection.WarningMessage;
                }
            }
            else
            {
                var inspection = _audioAssetService.InspectBytes(rawBytes);
                if (!inspection.IsValidWave)
                {
                    return Result<MenuMusicImportResult>.Failure(
                        "MenuMusic.InvalidWave",
                        inspection.IssueMessage ?? "El archivo .wav no es válido.");
                }

                if (OperatingSystem.IsWindows() &&
                    WindowsMediaFoundationMp3Converter.TryTranscodeTo44100Mp3Bytes(sourceFilePath, out var mp3FromWav))
                {
                    targetExt = ".mp3";
                    primaryRelativePath = GameStartupMp3RelativePath;
                    bytesToWrite = mp3FromWav;
                    sampleRate = RequiredTf2Mp3SampleRate;
                }
                else
                {
                    if (inspection.IsTf2Compatible)
                    {
                        bytesToWrite = rawBytes;
                        sampleRate = inspection.SampleRate;
                    }
                    else
                    {
                        var converted = _audioAssetService.ConvertToTf2Pcm16(rawBytes);
                        if (converted.IsFailure)
                        {
                            return Result<MenuMusicImportResult>.Failure(converted.ErrorCode!, converted.ErrorMessage!);
                        }

                        bytesToWrite = converted.Value!;
                        sampleRate = Tf2AudioAssetService.TargetSampleRate;
                    }

                    targetExt = ".wav";
                    primaryRelativePath = GameStartupWavRelativePath;
                    warningMessage =
                        "No se pudo convertir el .wav a MP3 44100 Hz; TF2 reproduce por defecto gamestartup*.mp3 en el menú principal.";
                }
            }

            DeleteMenuMusicFiles(project.RootDirectory);

            var writtenCount = 0;
            foreach (var baseRelPath in AllMenuMusicBasePaths)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var destFull = Path.Combine(
                    project.RootDirectory,
                    (baseRelPath + targetExt).Replace('/', Path.DirectorySeparatorChar));
                var dir = Path.GetDirectoryName(destFull);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                await File.WriteAllBytesAsync(destFull, bytesToWrite, cancellationToken);
                writtenCount++;
            }

            return Result<MenuMusicImportResult>.Success(
                new MenuMusicImportResult(primaryRelativePath, writtenCount, sampleRate, warningMessage));
        }
        catch (Exception ex)
        {
            return Result<MenuMusicImportResult>.Failure("MenuMusic.ImportFailed", $"No se pudo importar la música del menú: {ex.Message}");
        }
    }

    public bool DeleteMenuMusicFiles(StudioProject project)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            return false;
        }

        return DeleteMenuMusicFiles(project.RootDirectory);
    }

    public static Mp3InspectionResult InspectMp3File(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new Mp3InspectionResult(false, 0, false, "Archivo MP3 no encontrado.");
        }

        return InspectMp3Bytes(File.ReadAllBytes(filePath));
    }

    public static Mp3InspectionResult InspectMp3Bytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 4)
        {
            return new Mp3InspectionResult(false, 0, false, "El archivo .mp3 es demasiado pequeño.");
        }

        var hasId3 = bytes.Length >= 10 && bytes[0] == 'I' && bytes[1] == 'D' && bytes[2] == '3';
        var scanStart = 0;
        if (hasId3)
        {
            var tagSize = ((bytes[6] & 0x7F) << 21)
                        | ((bytes[7] & 0x7F) << 14)
                        | ((bytes[8] & 0x7F) << 7)
                        | (bytes[9] & 0x7F);
            scanStart = Math.Min(bytes.Length, 10 + tagSize);
        }

        var scanLimit = Math.Min(bytes.Length - 4, scanStart + 131072);
        var detectedSampleRate = 0;
        for (var i = scanStart; i <= scanLimit; i++)
        {
            if (TryParseMpegFrameSampleRate(bytes[i..], out var sr))
            {
                detectedSampleRate = sr;
                break;
            }
        }

        if (detectedSampleRate == 0 && !hasId3 && scanStart > 0)
        {
            for (var i = 0; i <= Math.Min(bytes.Length - 4, 4096); i++)
            {
                if (TryParseMpegFrameSampleRate(bytes[i..], out var sr))
                {
                    detectedSampleRate = sr;
                    break;
                }
            }
        }

        var hasRawFrameSync = detectedSampleRate > 0 || (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0);
        if (!hasId3 && !hasRawFrameSync)
        {
            return new Mp3InspectionResult(false, 0, false, "El archivo .mp3 no contiene una cabecera MP3/ID3 válida.");
        }

        if (detectedSampleRate > 0 && detectedSampleRate != RequiredTf2Mp3SampleRate)
        {
            var warning =
                $"El archivo .mp3 está codificado a {detectedSampleRate} Hz. Team Fortress 2 (Source Engine) requiere 44100 Hz para reproducir MP3 en el menú; conviértelo a 44100 Hz o usa formato .wav si no suena dentro del juego.";
            return new Mp3InspectionResult(true, detectedSampleRate, false, warning);
        }

        return new Mp3InspectionResult(true, detectedSampleRate, true, null);
    }

    public static bool IsValidMp3Bytes(ReadOnlySpan<byte> bytes) => InspectMp3Bytes(bytes).IsValidMp3;

    private static bool TryParseMpegFrameSampleRate(ReadOnlySpan<byte> frame, out int sampleRate)
    {
        sampleRate = 0;
        if (frame.Length < 4 || frame[0] != 0xFF || (frame[1] & 0xE0) != 0xE0)
        {
            return false;
        }

        var versionBits = (frame[1] >> 3) & 0x03;
        var layerBits = (frame[1] >> 1) & 0x03;
        var bitrateIndex = (frame[2] >> 4) & 0x0F;
        var sampleRateIndex = (frame[2] >> 2) & 0x03;

        if (versionBits == 1 || layerBits == 0 || bitrateIndex is 0 or 15 || sampleRateIndex == 3)
        {
            return false;
        }

        sampleRate = versionBits switch
        {
            3 => Mpeg1SampleRates[sampleRateIndex],
            2 => Mpeg2SampleRates[sampleRateIndex],
            0 => Mpeg25SampleRates[sampleRateIndex],
            _ => 0
        };

        return sampleRate > 0;
    }

    private static bool DeleteMenuMusicFiles(string projectRoot)
    {
        var deletedAny = false;
        foreach (var baseRelPath in AllMenuMusicBasePaths)
        {
            foreach (var ext in new[] { ".mp3", ".wav" })
            {
                var fullPath = Path.Combine(
                    projectRoot,
                    (baseRelPath + ext).Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(fullPath))
                {
                    File.Delete(fullPath);
                    deletedAny = true;
                }
            }
        }

        foreach (var subDir in new[] { Path.Combine(projectRoot, "sound", "ui"), Path.Combine(projectRoot, "sound", "ui", "holiday") })
        {
            if (!Directory.Exists(subDir))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(subDir, "gamestartup*.*", SearchOption.TopDirectoryOnly))
            {
                var ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext is ".mp3" or ".wav")
                {
                    File.Delete(file);
                    deletedAny = true;
                }
            }
        }

        CleanupEmptyUiSoundDirs(projectRoot);
        return deletedAny;
    }

    private static void DeleteStartupVideoFiles(string projectRoot)
    {
        var mediaDir = Path.Combine(projectRoot, MediaRelativeDir);
        if (!Directory.Exists(mediaDir))
        {
            return;
        }

        var startupVidsPath = Path.Combine(mediaDir, "startupvids.txt");
        if (File.Exists(startupVidsPath))
        {
            File.Delete(startupVidsPath);
        }

        DeleteCustomBikFiles(mediaDir, keepRelativePath: null);

        if (!Directory.EnumerateFileSystemEntries(mediaDir).Any())
        {
            Directory.Delete(mediaDir);
        }
    }

    private static void DeleteCustomBikFiles(string mediaDir, string? keepRelativePath)
    {
        if (!Directory.Exists(mediaDir))
        {
            return;
        }

        var keepFileName = string.IsNullOrWhiteSpace(keepRelativePath)
            ? null
            : Path.GetFileName(keepRelativePath);

        foreach (var bik in Directory.EnumerateFiles(mediaDir, "*.bik", SearchOption.TopDirectoryOnly))
        {
            if (keepFileName is not null &&
                string.Equals(Path.GetFileName(bik), keepFileName, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            File.Delete(bik);
        }
    }

    private static void CleanupEmptyUiSoundDirs(string projectRoot)
    {
        var holidayDir = Path.Combine(projectRoot, "sound", "ui", "holiday");
        if (Directory.Exists(holidayDir) && !Directory.EnumerateFileSystemEntries(holidayDir).Any())
        {
            Directory.Delete(holidayDir);
        }

        var uiDir = Path.Combine(projectRoot, "sound", "ui");
        if (Directory.Exists(uiDir) && !Directory.EnumerateFileSystemEntries(uiDir).Any())
        {
            Directory.Delete(uiDir);
            var soundDir = Path.GetDirectoryName(uiDir);
            if (!string.IsNullOrEmpty(soundDir) &&
                Directory.Exists(soundDir) &&
                !Directory.EnumerateFileSystemEntries(soundDir).Any())
            {
                Directory.Delete(soundDir);
            }
        }
    }

    private static string SanitizeStem(string name, string fallback)
    {
        var sb = new StringBuilder(name.Length);
        foreach (var ch in name)
        {
            if ((ch >= 'a' && ch <= 'z') ||
                (ch >= 'A' && ch <= 'Z') ||
                (ch >= '0' && ch <= '9') ||
                ch == '-' ||
                ch == '_')
            {
                sb.Append(char.ToLowerInvariant(ch));
            }
            else if (sb.Length > 0 && sb[sb.Length - 1] != '_')
            {
                sb.Append('_');
            }
        }

        var cleaned = sb.ToString().Trim('_');
        return string.IsNullOrEmpty(cleaned) ? fallback : cleaned;
    }
}
