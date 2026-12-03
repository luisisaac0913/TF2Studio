using System.Text.Json;
using System.Text.Json.Serialization;
using TF2Studio.Core.Results;
using TF2Studio.Infrastructure.FileSystem;

namespace TF2Studio.Infrastructure.Persistence;

internal static class JsonPersistenceHelper
{
    public static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) }
    };

    public static async Task<Result<T>> ReadAsync<T>(
        string filePath,
        string errorCodePrefix,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(filePath))
        {
            return Result<T>.Failure($"{errorCodePrefix}.EmptyPath", "La ruta del archivo está vacía.");
        }

        var fullPath = Path.GetFullPath(filePath);
        if (!File.Exists(fullPath))
        {
            return Result<T>.Failure($"{errorCodePrefix}.NotFound", $"No se encontró el archivo '{fullPath}'.");
        }

        try
        {
            var json = await File.ReadAllTextAsync(fullPath, cancellationToken);
            var deserialized = JsonSerializer.Deserialize<T>(json, SerializerOptions);
            if (deserialized is null)
            {
                return Result<T>.Failure(
                    $"{errorCodePrefix}.InvalidContent",
                    $"El archivo '{fullPath}' no contiene datos válidos.");
            }

            return Result<T>.Success(deserialized);
        }
        catch (JsonException ex)
        {
            return Result<T>.Failure(
                $"{errorCodePrefix}.CorruptJson",
                $"El archivo '{fullPath}' tiene formato JSON inválido: {ex.Message}");
        }
        catch (Exception ex)
        {
            return Result<T>.Failure(
                $"{errorCodePrefix}.ReadFailed",
                $"No se pudo leer '{fullPath}': {ex.Message}");
        }
    }

    public static Task<Result> WriteAsync<T>(
        AtomicFileWriter writer,
        string filePath,
        T value,
        bool createBackup,
        CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(value, SerializerOptions);
        return writer.WriteJsonAtomicallyAsync(filePath, json, createBackup, cancellationToken);
    }
}

