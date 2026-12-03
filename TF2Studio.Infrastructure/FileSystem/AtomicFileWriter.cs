using System.Text;
using System.Text.Json;
using TF2Studio.Core.Results;

namespace TF2Studio.Infrastructure.FileSystem;

/// <summary>
/// Escribe archivos de forma atómica validando el contenido antes de reemplazar el destino.
/// </summary>
public sealed class AtomicFileWriter
{
    public async Task<Result> WriteJsonAtomicallyAsync(
        string destinationPath,
        string jsonContent,
        bool createBackup = false,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(destinationPath))
        {
            return Result.Failure("Storage.EmptyPath", "La ruta destino no puede estar vacía.");
        }

        try
        {
            using var _ = JsonDocument.Parse(jsonContent);
        }
        catch (JsonException ex)
        {
            return Result.Failure("Storage.InvalidJson", $"El contenido JSON generado no es válido: {ex.Message}");
        }

        string fullPath;
        string? directory;
        try
        {
            fullPath = Path.GetFullPath(destinationPath);
            directory = Path.GetDirectoryName(fullPath);
            if (string.IsNullOrEmpty(directory))
            {
                return Result.Failure("Storage.InvalidPath", "No se pudo determinar la carpeta destino.");
            }

            Directory.CreateDirectory(directory);
        }
        catch (Exception ex)
        {
            return Result.Failure("Storage.InvalidPath", $"La ruta destino no es válida: {ex.Message}");
        }

        var tempPath = Path.Combine(directory, $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            await File.WriteAllTextAsync(tempPath, jsonContent, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), cancellationToken);

            if (createBackup && File.Exists(fullPath))
            {
                var backupPath = $"{fullPath}.bak";
                File.Copy(fullPath, backupPath, overwrite: true);
            }

            File.Move(tempPath, fullPath, overwrite: true);
            return Result.Success();
        }
        catch (Exception ex)
        {
            if (File.Exists(tempPath))
            {
                try
                {
                    File.Delete(tempPath);
                }
                catch
                {
                    // Ignorar fallo de limpieza del archivo temporal.
                }
            }

            return Result.Failure("Storage.WriteFailed", $"Error al escribir '{fullPath}': {ex.Message}");
        }
    }
}

