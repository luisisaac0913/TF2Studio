using System.Buffers.Binary;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Results;

namespace TF2Studio.HUD.Services;

public sealed record WavInspectionResult(
    bool IsValidWave,
    bool IsTf2Compatible,
    int AudioFormat,
    int Channels,
    int SampleRate,
    int BitsPerSample,
    int DataBytes,
    TimeSpan Duration,
    string FormatSummary,
    string? IssueMessage);

public enum Tf2AudioSlot
{
    Hitsound = 0,
    Killsound = 1,
    ButtonHover = 2,
    ButtonClick = 3
}

/// <summary>
/// Valida, convierte a WAV PCM 16-bit compatible con Source Engine e importa sonidos de UI de TF2
/// (hitsound.wav, killsound.wav, buttonrollover.wav, buttonclick.wav).
/// También genera buffers WAV en memoria con volumen y tono aplicados para vista previa en el editor.
/// </summary>
public sealed class Tf2AudioAssetService
{
    public const string HitsoundRelativePath = "sound/ui/hitsound.wav";
    public const string KillsoundRelativePath = "sound/ui/killsound.wav";
    public const string ButtonHoverRelativePath = "sound/ui/buttonrollover.wav";
    public const string ButtonClickRelativePath = "sound/ui/buttonclick.wav";
    public const string SoundMiscVpkFileName = "tf2_sound_misc_dir.vpk";
    public const int TargetSampleRate = 44100;

    public static string GetRelativePath(Tf2AudioSlot slot) => slot switch
    {
        Tf2AudioSlot.Hitsound => HitsoundRelativePath,
        Tf2AudioSlot.Killsound => KillsoundRelativePath,
        Tf2AudioSlot.ButtonHover => ButtonHoverRelativePath,
        Tf2AudioSlot.ButtonClick => ButtonClickRelativePath,
        _ => throw new ArgumentOutOfRangeException(nameof(slot), slot, "Tipo de sonido TF2 no soportado.")
    };

    public bool HasCustomProjectAudio(StudioProject project, Tf2AudioSlot slot)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            return false;
        }

        var fullPath = Path.Combine(
            project.RootDirectory,
            GetRelativePath(slot).Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(fullPath);
    }

    public bool CanPlayPreview(
        StudioProject project,
        Tf2AudioSlot slot,
        string? tfDirectory,
        Func<string, string, byte[]?>? vpkEntryReader = null)
    {
        if (HasCustomProjectAudio(project, slot))
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(tfDirectory))
        {
            return false;
        }

        var relativePath = GetRelativePath(slot);
        var relOs = relativePath.Replace('/', Path.DirectorySeparatorChar);
        if (File.Exists(Path.Combine(tfDirectory, relOs)))
        {
            return true;
        }

        var soundVpkPath = Path.Combine(tfDirectory, SoundMiscVpkFileName);
        if (!File.Exists(soundVpkPath))
        {
            return false;
        }

        return vpkEntryReader is null || vpkEntryReader(soundVpkPath, relativePath) is { Length: > 0 };
    }

    public byte[]? ResolveAudioBytesForPreview(
        StudioProject project,
        Tf2AudioSlot slot,
        string? tfDirectory,
        Func<string, string, byte[]?>? vpkEntryReader = null)
    {
        ArgumentNullException.ThrowIfNull(project);

        var relativePath = GetRelativePath(slot);
        var relOs = relativePath.Replace('/', Path.DirectorySeparatorChar);

        if (!string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            var projectPath = Path.Combine(project.RootDirectory, relOs);
            if (File.Exists(projectPath))
            {
                return File.ReadAllBytes(projectPath);
            }
        }

        if (string.IsNullOrWhiteSpace(tfDirectory))
        {
            return null;
        }

        var tfDiskPath = Path.Combine(tfDirectory, relOs);
        if (File.Exists(tfDiskPath))
        {
            return File.ReadAllBytes(tfDiskPath);
        }

        var soundVpkPath = Path.Combine(tfDirectory, SoundMiscVpkFileName);
        if (File.Exists(soundVpkPath) && vpkEntryReader is not null)
        {
            return vpkEntryReader(soundVpkPath, relativePath);
        }

        return null;
    }

    public bool DeleteProjectAudio(StudioProject project, bool isKillsound) =>
        DeleteProjectAudio(project, isKillsound ? Tf2AudioSlot.Killsound : Tf2AudioSlot.Hitsound);

    public bool DeleteProjectAudio(StudioProject project, Tf2AudioSlot slot)
    {
        ArgumentNullException.ThrowIfNull(project);
        if (string.IsNullOrWhiteSpace(project.RootDirectory))
        {
            return false;
        }

        var relativePath = GetRelativePath(slot);
        var fullPath = Path.Combine(project.RootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            return false;
        }

        File.Delete(fullPath);

        var uiDir = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(uiDir) &&
            Directory.Exists(uiDir) &&
            !Directory.EnumerateFileSystemEntries(uiDir).Any())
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

        return true;
    }

    public WavInspectionResult InspectFile(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return new WavInspectionResult(
                false, false, 0, 0, 0, 0, 0, TimeSpan.Zero,
                "Archivo no encontrado", "El archivo de audio seleccionado no existe.");
        }

        var bytes = File.ReadAllBytes(filePath);
        return InspectBytes(bytes);
    }

    public WavInspectionResult InspectBytes(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length < 44)
        {
            return new WavInspectionResult(
                false, false, 0, 0, 0, 0, 0, TimeSpan.Zero,
                "Archivo inválido", "El archivo es demasiado pequeño para ser un WAV válido.");
        }

        // Detectar formatos comprimidos comunes (p. ej. MP3 renombrado a .wav)
        if ((bytes[0] == 'I' && bytes[1] == 'D' && bytes[2] == '3') ||
            (bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0))
        {
            return new WavInspectionResult(
                false, false, 0, 0, 0, 0, 0, TimeSpan.Zero,
                "MP3 detectado (incompatible con TF2)",
                "TF2 no reproduce archivos MP3 aunque terminen en .wav. Convierte el audio a WAV PCM 16-bit (44100 o 22050 Hz).");
        }

        if (bytes[0] == 'O' && bytes[1] == 'g' && bytes[2] == 'g' && bytes[3] == 'S')
        {
            return new WavInspectionResult(
                false, false, 0, 0, 0, 0, 0, TimeSpan.Zero,
                "OGG detectado (incompatible con TF2)",
                "TF2 exige WAV PCM sin comprimir de 16 bits, no archivos OGG.");
        }

        if (bytes[0] == 'f' && bytes[1] == 'L' && bytes[2] == 'a' && bytes[3] == 'C')
        {
            return new WavInspectionResult(
                false, false, 0, 0, 0, 0, 0, TimeSpan.Zero,
                "FLAC detectado (incompatible con TF2)",
                "TF2 exige WAV PCM sin comprimir de 16 bits, no archivos FLAC.");
        }

        if (!(bytes[0] == 'R' && bytes[1] == 'I' && bytes[2] == 'F' && bytes[3] == 'F') ||
            !(bytes[8] == 'W' && bytes[9] == 'A' && bytes[10] == 'V' && bytes[11] == 'E'))
        {
            return new WavInspectionResult(
                false, false, 0, 0, 0, 0, 0, TimeSpan.Zero,
                "Cabecera RIFF/WAVE inválida",
                "El archivo no tiene una cabecera RIFF/WAVE válida.");
        }

        var foundFmt = false;
        var foundData = false;
        var audioFormat = 0;
        var channels = 0;
        var sampleRate = 0;
        var bitsPerSample = 0;
        var dataBytes = 0;

        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunkId = Encoding.ASCII.GetString(bytes.Slice(offset, 4));
            var chunkSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(offset + 4, 4));
            if (chunkSize < 0)
            {
                break;
            }

            var payloadStart = offset + 8;
            var available = Math.Max(0, Math.Min(chunkSize, bytes.Length - payloadStart));

            if (chunkId == "fmt " && available >= 16)
            {
                foundFmt = true;
                audioFormat = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(payloadStart, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(payloadStart + 2, 2));
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(payloadStart + 4, 4));
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(payloadStart + 14, 2));
            }
            else if (chunkId == "data")
            {
                foundData = true;
                dataBytes = available;
            }

            // Los chunks RIFF se alinean a palabra de 2 bytes
            offset = payloadStart + chunkSize + (chunkSize % 2);
        }

        if (!foundFmt || !foundData || channels <= 0 || sampleRate <= 0 || bitsPerSample <= 0)
        {
            return new WavInspectionResult(
                false, false, audioFormat, channels, sampleRate, bitsPerSample, dataBytes, TimeSpan.Zero,
                "Chunks WAV incompletos",
                "No se encontraron los bloques 'fmt ' y 'data' válidos dentro del WAV.");
        }

        var byteRate = sampleRate * channels * (bitsPerSample / 8.0);
        var duration = byteRate > 0 ? TimeSpan.FromSeconds(dataBytes / byteRate) : TimeSpan.Zero;
        var channelText = channels == 1 ? "Mono" : channels == 2 ? "Estéreo" : $"{channels} ch";
        var summary = $"WAV {(audioFormat == 1 ? "PCM" : $"Fmt {audioFormat}")} {bitsPerSample}-bit · {sampleRate} Hz · {channelText}";

        var isTf2Pcm = audioFormat == 1 &&
                       bitsPerSample == 16 &&
                       (channels == 1 || channels == 2) &&
                       (sampleRate is 44100 or 22050 or 11025);

        string? issue = null;
        if (audioFormat is not 1 and not 3)
        {
            issue = $"Códec WAV comprimido ({audioFormat}) no soportado por Source Engine; se requiere PCM sin comprimir.";
        }
        else if (!isTf2Pcm)
        {
            issue = $"TF2 requiere WAV PCM 16-bit a 44100/22050/11025 Hz (mono o estéreo). Detectado: {summary}.";
        }

        return new WavInspectionResult(
            IsValidWave: true,
            IsTf2Compatible: isTf2Pcm,
            AudioFormat: audioFormat,
            Channels: channels,
            SampleRate: sampleRate,
            BitsPerSample: bitsPerSample,
            DataBytes: dataBytes,
            Duration: duration,
            FormatSummary: summary,
            IssueMessage: issue);
    }

    public Result<byte[]> ConvertToTf2Pcm16(byte[] wavBytes)
    {
        var inspection = InspectBytes(wavBytes);
        if (!inspection.IsValidWave)
        {
            return Result<byte[]>.Failure("Audio.InvalidWave", inspection.IssueMessage ?? "Archivo WAV inválido.");
        }

        if (inspection.AudioFormat is not 1 and not 3)
        {
            return Result<byte[]>.Failure(
                "Audio.UnsupportedCodec",
                inspection.IssueMessage ?? "El códec WAV comprimido no puede convertirse automáticamente.");
        }

        if (!TryExtractDataChunk(wavBytes, out var srcSamplesSpan, out var srcChannels, out var srcRate, out var srcBits, out var srcFormat))
        {
            return Result<byte[]>.Failure("Audio.DataMissing", "No se pudieron extraer las muestras PCM del WAV.");
        }

        var targetChannels = srcChannels >= 2 ? 2 : 1;
        var bytesPerSrcSample = srcBits / 8;
        if (bytesPerSrcSample <= 0 || srcChannels <= 0)
        {
            return Result<byte[]>.Failure("Audio.InvalidChannels", "Formato de canales o profundidad inválido.");
        }

        var srcFrameCount = srcSamplesSpan.Length / (bytesPerSrcSample * srcChannels);
        if (srcFrameCount <= 0)
        {
            return Result<byte[]>.Failure("Audio.EmptyData", "El archivo WAV no contiene muestras de audio.");
        }

        var srcFloats = new float[srcFrameCount * targetChannels];
        for (var frame = 0; frame < srcFrameCount; frame++)
        {
            for (var ch = 0; ch < targetChannels; ch++)
            {
                var readCh = Math.Min(ch, srcChannels - 1);
                var byteIndex = (frame * srcChannels + readCh) * bytesPerSrcSample;
                srcFloats[frame * targetChannels + ch] = ReadNormalizedSample(srcSamplesSpan[byteIndex..], srcBits, srcFormat);
            }
        }

        var targetRate = TargetSampleRate;
        var dstFrameCount = Math.Max(1, (int)Math.Round((double)srcFrameCount * targetRate / srcRate));
        var dstPcm = new short[dstFrameCount * targetChannels];

        for (var dstFrame = 0; dstFrame < dstFrameCount; dstFrame++)
        {
            var srcPos = (double)dstFrame * srcRate / targetRate;
            var i0 = Math.Clamp((int)Math.Floor(srcPos), 0, srcFrameCount - 1);
            var i1 = Math.Clamp(i0 + 1, 0, srcFrameCount - 1);
            var frac = (float)(srcPos - i0);

            for (var ch = 0; ch < targetChannels; ch++)
            {
                var s0 = srcFloats[i0 * targetChannels + ch];
                var s1 = srcFloats[i1 * targetChannels + ch];
                var interpolated = Math.Clamp(s0 + (s1 - s0) * frac, -1.0f, 1.0f);
                dstPcm[dstFrame * targetChannels + ch] = (short)Math.Round(interpolated * short.MaxValue);
            }
        }

        return Result<byte[]>.Success(BuildPcm16WavBytes(dstPcm, targetChannels, targetRate));
    }

    public Task<Result<WavInspectionResult>> ImportAudioAsync(
        StudioProject project,
        string sourceFilePath,
        bool isKillsound,
        bool autoConvertIncompatibleWav = true,
        CancellationToken cancellationToken = default) =>
        ImportAudioAsync(
            project,
            sourceFilePath,
            isKillsound ? Tf2AudioSlot.Killsound : Tf2AudioSlot.Hitsound,
            autoConvertIncompatibleWav,
            cancellationToken);

    public async Task<Result<WavInspectionResult>> ImportAudioAsync(
        StudioProject project,
        string sourceFilePath,
        Tf2AudioSlot slot,
        bool autoConvertIncompatibleWav = true,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(sourceFilePath) || !File.Exists(sourceFilePath))
        {
            return Result<WavInspectionResult>.Failure("Audio.NotFound", "No se encontró el archivo de sonido seleccionado.");
        }

        try
        {
            var rawBytes = await File.ReadAllBytesAsync(sourceFilePath, cancellationToken);
            var inspection = InspectBytes(rawBytes);

            if (!inspection.IsValidWave)
            {
                return Result<WavInspectionResult>.Failure(
                    "Audio.InvalidFormat",
                    inspection.IssueMessage ?? "Formato de audio no compatible con Team Fortress 2.");
            }

            byte[] outputBytes;
            if (inspection.IsTf2Compatible)
            {
                outputBytes = rawBytes;
            }
            else if (autoConvertIncompatibleWav)
            {
                var converted = ConvertToTf2Pcm16(rawBytes);
                if (converted.IsFailure)
                {
                    return Result<WavInspectionResult>.Failure(converted.ErrorCode!, converted.ErrorMessage!);
                }

                outputBytes = converted.Value!;
            }
            else
            {
                return Result<WavInspectionResult>.Failure(
                    "Audio.IncompatibleWave",
                    inspection.IssueMessage ?? "El archivo WAV no cumple PCM 16-bit (44100/22050 Hz).");
            }

            var relativePath = GetRelativePath(slot);
            var destinationPath = Path.Combine(project.RootDirectory, relativePath.Replace('/', Path.DirectorySeparatorChar));
            var dir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            await File.WriteAllBytesAsync(destinationPath, outputBytes, cancellationToken);

            var finalInspection = InspectBytes(outputBytes);
            return Result<WavInspectionResult>.Success(finalInspection);
        }
        catch (Exception ex)
        {
            return Result<WavInspectionResult>.Failure("Audio.ImportFailed", $"No se pudo importar el audio: {ex.Message}");
        }
    }

    /// <summary>
    /// Construye en memoria un WAV PCM 16-bit con el volumen (0.0-1.0) y pitch (100 = normal) aplicados para SoundPlayer.
    /// </summary>
    public byte[] BuildPreviewWavBytes(byte[] wavBytes, double volume = 1.0, int pitch = 100)
    {
        var inspection = InspectBytes(wavBytes);
        if (!inspection.IsValidWave)
        {
            return [];
        }

        var normalizedBytes = inspection.IsTf2Compatible
            ? wavBytes
            : ConvertToTf2Pcm16(wavBytes).Value ?? [];

        if (normalizedBytes.Length < 44 ||
            !TryExtractDataChunk(normalizedBytes, out var srcData, out var channels, out var rate, out var bits, out _) ||
            bits != 16 || channels <= 0)
        {
            return [];
        }

        var clampedVolume = Math.Clamp(volume, 0.0, 1.0);
        var pitchRatio = Math.Clamp(pitch, 20, 255) / 100.0;

        var srcFrameCount = srcData.Length / (2 * channels);
        if (srcFrameCount <= 0)
        {
            return [];
        }

        var dstFrameCount = Math.Max(1, (int)Math.Round(srcFrameCount / pitchRatio));
        var dstSamples = new short[dstFrameCount * channels];

        for (var dstFrame = 0; dstFrame < dstFrameCount; dstFrame++)
        {
            var srcPos = dstFrame * pitchRatio;
            var i0 = Math.Clamp((int)Math.Floor(srcPos), 0, srcFrameCount - 1);
            var i1 = Math.Clamp(i0 + 1, 0, srcFrameCount - 1);
            var frac = srcPos - i0;

            for (var ch = 0; ch < channels; ch++)
            {
                var s0 = BinaryPrimitives.ReadInt16LittleEndian(srcData.Slice((i0 * channels + ch) * 2, 2));
                var s1 = BinaryPrimitives.ReadInt16LittleEndian(srcData.Slice((i1 * channels + ch) * 2, 2));
                var mixed = (s0 + (s1 - s0) * frac) * clampedVolume;
                dstSamples[dstFrame * channels + ch] = (short)Math.Clamp(Math.Round(mixed), short.MinValue, short.MaxValue);
            }
        }

        return BuildPcm16WavBytes(dstSamples, channels, rate);
    }

    public static byte[] BuildPcm16WavBytes(short[] samples, int channels, int sampleRate)
    {
        var dataSize = samples.Length * 2;
        var output = new byte[44 + dataSize];
        var span = output.AsSpan();

        Encoding.ASCII.GetBytes("RIFF", span[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..8], 36 + dataSize);
        Encoding.ASCII.GetBytes("WAVE", span[8..12]);

        Encoding.ASCII.GetBytes("fmt ", span[12..16]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..20], 16); // fmt chunk size
        BinaryPrimitives.WriteUInt16LittleEndian(span[20..22], 1); // PCM
        BinaryPrimitives.WriteUInt16LittleEndian(span[22..24], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..28], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..32], sampleRate * channels * 2);
        BinaryPrimitives.WriteUInt16LittleEndian(span[32..34], (ushort)(channels * 2));
        BinaryPrimitives.WriteUInt16LittleEndian(span[34..36], 16);

        Encoding.ASCII.GetBytes("data", span[36..40]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..44], dataSize);

        for (var i = 0; i < samples.Length; i++)
        {
            BinaryPrimitives.WriteInt16LittleEndian(span.Slice(44 + i * 2, 2), samples[i]);
        }

        return output;
    }

    private static bool TryExtractDataChunk(
        ReadOnlySpan<byte> bytes,
        out ReadOnlySpan<byte> dataChunk,
        out int channels,
        out int sampleRate,
        out int bitsPerSample,
        out int audioFormat)
    {
        dataChunk = default;
        channels = 0;
        sampleRate = 0;
        bitsPerSample = 0;
        audioFormat = 0;
        var hasFmt = false;
        var hasData = false;

        var offset = 12;
        while (offset + 8 <= bytes.Length)
        {
            var chunkId = Encoding.ASCII.GetString(bytes.Slice(offset, 4));
            var chunkSize = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(offset + 4, 4));
            if (chunkSize < 0)
            {
                break;
            }

            var start = offset + 8;
            var available = Math.Max(0, Math.Min(chunkSize, bytes.Length - start));

            if (chunkId == "fmt " && available >= 16)
            {
                hasFmt = true;
                audioFormat = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(start, 2));
                channels = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(start + 2, 2));
                sampleRate = BinaryPrimitives.ReadInt32LittleEndian(bytes.Slice(start + 4, 4));
                bitsPerSample = BinaryPrimitives.ReadUInt16LittleEndian(bytes.Slice(start + 14, 2));
            }
            else if (chunkId == "data")
            {
                hasData = true;
                dataChunk = bytes.Slice(start, available);
            }

            offset = start + chunkSize + (chunkSize % 2);
        }

        return hasFmt && hasData;
    }

    private static float ReadNormalizedSample(ReadOnlySpan<byte> span, int bitsPerSample, int audioFormat)
    {
        if (audioFormat == 3 && bitsPerSample == 32 && span.Length >= 4)
        {
            return Math.Clamp(BinaryPrimitives.ReadSingleLittleEndian(span), -1.0f, 1.0f);
        }

        return bitsPerSample switch
        {
            8 when span.Length >= 1 => (span[0] - 128) / 128.0f,
            16 when span.Length >= 2 => BinaryPrimitives.ReadInt16LittleEndian(span) / 32768.0f,
            24 when span.Length >= 3 => DecodeInt24(span) / 8388608.0f,
            32 when span.Length >= 4 => BinaryPrimitives.ReadInt32LittleEndian(span) / 2147483648.0f,
            _ => 0.0f
        };
    }

    private static int DecodeInt24(ReadOnlySpan<byte> span)
    {
        var value = span[0] | (span[1] << 8) | (span[2] << 16);
        if ((value & 0x800000) != 0)
        {
            value |= unchecked((int)0xFF000000);
        }

        return value;
    }
}

