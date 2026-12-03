using TF2Studio.Application.Interfaces;

namespace TF2Studio.Infrastructure.Logging;

/// <summary>
/// Provee las rutas base en %LocalAppData%\TF2Studio para logs, recientes y preferencias.
/// </summary>
public sealed class AppDataPathProvider : ILogPathProvider
{
    public AppDataPathProvider(string? appDataRootOverride = null)
    {
        AppDataDirectory = string.IsNullOrWhiteSpace(appDataRootOverride)
            ? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "TF2Studio")
            : Path.GetFullPath(appDataRootOverride);

        LogDirectory = Path.Combine(AppDataDirectory, "Logs");
    }

    public string AppDataDirectory { get; }
    public string LogDirectory { get; }
}

