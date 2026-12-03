using Serilog;
using Serilog.Core;
using Serilog.Events;
using TF2Studio.Application.Interfaces;

namespace TF2Studio.Infrastructure.Logging;

/// <summary>
/// Configura Serilog con archivo rotativo diario en %LocalAppData%\TF2Studio\Logs\.
/// </summary>
public static class SerilogConfiguration
{
    public static Logger CreateLogger(ILogPathProvider pathProvider)
    {
        Directory.CreateDirectory(pathProvider.LogDirectory);
        var logFileTemplate = Path.Combine(pathProvider.LogDirectory, "tf2studio-.log");

        return new LoggerConfiguration()
            .MinimumLevel.Information()
            .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
            .Enrich.FromLogContext()
            .WriteTo.File(
                path: logFileTemplate,
                rollingInterval: RollingInterval.Day,
                retainedFileCountLimit: 14,
                shared: true,
                outputTemplate: "{Timestamp:yyyy-MM-dd HH:mm:ss.fff zzz} [{Level:u3}] {SourceContext}: {Message:lj}{NewLine}{Exception}")
            .CreateLogger();
    }
}

