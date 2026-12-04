using TF2Studio.Core.Results;

namespace TF2Studio.Core.Validation;

/// <summary>
/// Valida nombres, ubicaciones y rutas de proyectos de TF2 Studio.
/// </summary>
public static class ProjectValidator
{
    private const int MaxProjectNameLength = 80;

    private static readonly HashSet<string> ReservedWindowsNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string GetDefaultProjectsDirectory()
    {
        var docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        if (string.IsNullOrWhiteSpace(docs))
        {
            docs = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        }

        return Path.Combine(docs, "TF2Studio");
    }

    public static bool IsTemporaryDirectory(string? candidatePath)
    {
        if (string.IsNullOrWhiteSpace(candidatePath))
        {
            return false;
        }

        try
        {
            var fullCandidate = Path.GetFullPath(candidatePath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            var fullTemp = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return string.Equals(fullCandidate, fullTemp, StringComparison.OrdinalIgnoreCase) ||
                   fullCandidate.StartsWith(fullTemp + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static string ResolveSafeProjectsDirectory(string? candidatePath)
    {
        if (string.IsNullOrWhiteSpace(candidatePath) || IsTemporaryDirectory(candidatePath))
        {
            return GetDefaultProjectsDirectory();
        }

        try
        {
            return Path.GetFullPath(candidatePath.Trim());
        }
        catch
        {
            return GetDefaultProjectsDirectory();
        }
    }

    public static Result<string> ValidateProjectName(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return Result<string>.Failure("Project.EmptyName", "Ingresa un nombre para el proyecto.");
        }

        var trimmed = name.Trim();
        if (trimmed.Length > MaxProjectNameLength)
        {
            return Result<string>.Failure(
                "Project.NameTooLong",
                $"El nombre del proyecto no puede superar {MaxProjectNameLength} caracteres.");
        }

        if (trimmed.EndsWith('.') || trimmed is "." or "..")
        {
            return Result<string>.Failure(
                "Project.InvalidName",
                "El nombre del proyecto no puede ser '.' ni terminar en punto.");
        }

        var invalidChars = Path.GetInvalidFileNameChars();
        if (trimmed.IndexOfAny(invalidChars) >= 0)
        {
            return Result<string>.Failure(
                "Project.InvalidChars",
                "El nombre contiene caracteres no permitidos para carpetas de Windows.");
        }

        if (ReservedWindowsNames.Contains(trimmed))
        {
            return Result<string>.Failure(
                "Project.ReservedName",
                $"'{trimmed}' es un nombre reservado del sistema y no puede usarse.");
        }

        return Result<string>.Success(trimmed);
    }

    public static Result<string> ValidateParentDirectory(string? parentDirectory)
    {
        if (string.IsNullOrWhiteSpace(parentDirectory))
        {
            return Result<string>.Failure(
                "Project.EmptyLocation",
                "Selecciona una ubicación para guardar el proyecto.");
        }

        var trimmed = parentDirectory.Trim();
        if (trimmed.IndexOfAny(Path.GetInvalidPathChars()) >= 0)
        {
            return Result<string>.Failure(
                "Project.InvalidLocation",
                "La ruta seleccionada contiene caracteres no válidos.");
        }

        if (!Path.IsPathFullyQualified(trimmed))
        {
            return Result<string>.Failure(
                "Project.RelativeLocation",
                "La ubicación del proyecto debe ser una ruta absoluta.");
        }

        try
        {
            var fullPath = Path.GetFullPath(trimmed);
            return Result<string>.Success(fullPath);
        }
        catch (Exception ex)
        {
            return Result<string>.Failure(
                "Project.InvalidLocation",
                $"La ubicación del proyecto no es válida: {ex.Message}");
        }
    }

    public static string BuildProjectFilePath(string projectRootDirectory, string projectName) =>
        Path.Combine(projectRootDirectory, $"{projectName}.tf2studio.json");
}
