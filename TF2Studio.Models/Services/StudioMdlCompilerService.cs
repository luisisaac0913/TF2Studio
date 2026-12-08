using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using TF2Studio.Core.Results;

namespace TF2Studio.Models.Services;

public sealed partial class StudioMdlCompilerService : IStudioMdlCompilerService
{
    private static readonly string[] CompiledModelExtensions =
    [
        ".mdl",
        ".vvd",
        ".dx90.vtx",
        ".dx80.vtx",
        ".sw.vtx",
        ".phy"
    ];

    [GeneratedRegex(@"\$modelname\s+""?([^""\r\n]+)""?", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ModelNameDirectiveRegex();

    [GeneratedRegex(@"""([^""\r\n]+\.(?:smd|dmx))""|\b([^\s""\r\n]+\.(?:smd|dmx))\b", RegexOptions.IgnoreCase | RegexOptions.Compiled)]
    private static partial Regex ReferencedMeshFileRegex();

    public StudioMdlDetectionResult DetectCompiler(string? tfOrGameDirectory)
    {
        if (string.IsNullOrWhiteSpace(tfOrGameDirectory) || !Directory.Exists(tfOrGameDirectory))
        {
            return new StudioMdlDetectionResult(
                false,
                null,
                null,
                "Configura la carpeta de Team Fortress 2 o selecciona studiomdl.exe manualmente (bin/studiomdl.exe o bin/x64/studiomdl.exe).");
        }

        var fullInput = Path.GetFullPath(tfOrGameDirectory.Trim());
        var resolvedGameDir = ResolveGameDirectory(fullInput);
        var searchBases = new List<string>();

        if (!string.IsNullOrWhiteSpace(resolvedGameDir))
        {
            var gameRoot = Directory.GetParent(resolvedGameDir)?.FullName;
            if (!string.IsNullOrWhiteSpace(gameRoot))
            {
                searchBases.Add(gameRoot);
            }
        }

        var inputParent = Directory.GetParent(fullInput)?.FullName;
        if (!string.IsNullOrWhiteSpace(inputParent) &&
            !searchBases.Contains(inputParent, StringComparer.OrdinalIgnoreCase))
        {
            searchBases.Add(inputParent);
        }

        if (!searchBases.Contains(fullInput, StringComparer.OrdinalIgnoreCase))
        {
            searchBases.Add(fullInput);
        }

        foreach (var baseRoot in searchBases)
        {
            var candidates = new[]
            {
                Path.Combine(baseRoot, "bin", "x64", "studiomdl.exe"),
                Path.Combine(baseRoot, "bin", "studiomdl.exe")
            };

            foreach (var candidate in candidates)
            {
                if (File.Exists(candidate))
                {
                    var effectiveGame = resolvedGameDir ?? ResolveGameDirectory(candidate);
                    return new StudioMdlDetectionResult(
                        true,
                        Path.GetFullPath(candidate),
                        effectiveGame,
                        $"studiomdl.exe detectado en '{candidate}'.");
                }
            }
        }

        return new StudioMdlDetectionResult(
            false,
            null,
            resolvedGameDir,
            "No se encontró studiomdl.exe en bin/studiomdl.exe ni bin/x64/studiomdl.exe. Puedes seleccionarlo manualmente si tienes Source SDK / TF2 instalado.");
    }

    public string? ResolveGameDirectory(string? tfDirectoryOrExecutablePath)
    {
        if (string.IsNullOrWhiteSpace(tfDirectoryOrExecutablePath))
        {
            return null;
        }

        try
        {
            var fullPath = Path.GetFullPath(tfDirectoryOrExecutablePath.Trim());
            if (Directory.Exists(fullPath))
            {
                if (string.Equals(Path.GetFileName(fullPath), "tf", StringComparison.OrdinalIgnoreCase) &&
                    File.Exists(Path.Combine(fullPath, "gameinfo.txt")))
                {
                    return fullPath;
                }

                var nestedTf = Path.Combine(fullPath, "tf");
                if (Directory.Exists(nestedTf) && File.Exists(Path.Combine(nestedTf, "gameinfo.txt")))
                {
                    return nestedTf;
                }

                if (Directory.Exists(nestedTf))
                {
                    return nestedTf;
                }

                if (string.Equals(Path.GetFileName(fullPath), "tf", StringComparison.OrdinalIgnoreCase))
                {
                    return fullPath;
                }
            }

            var current = File.Exists(fullPath)
                ? new DirectoryInfo(Path.GetDirectoryName(fullPath)!)
                : Directory.Exists(fullPath)
                    ? new DirectoryInfo(fullPath)
                    : null;

            for (var depth = 0; current is not null && depth < 6; depth++)
            {
                var candidateTf = Path.Combine(current.FullName, "tf");
                if (File.Exists(Path.Combine(candidateTf, "gameinfo.txt")))
                {
                    return candidateTf;
                }

                if (File.Exists(Path.Combine(current.FullName, "gameinfo.txt")))
                {
                    return current.FullName;
                }

                current = current.Parent;
            }
        }
        catch
        {
            return null;
        }

        return null;
    }

    public IReadOnlyList<string> BuildArguments(StudioMdlCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var args = new List<string>();
        if (request.NoPerforce)
        {
            args.Add("-nop4");
        }

        if (!string.IsNullOrWhiteSpace(request.GameDirectory))
        {
            args.Add("-game");
            args.Add(Path.GetFullPath(request.GameDirectory.Trim()));
        }

        args.Add(Path.GetFullPath(request.QcFilePath.Trim()));
        return args;
    }

    public string BuildCommandLinePreview(StudioMdlCompileRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var args = BuildArguments(request)
            .Select(arg => arg.Contains(' ') ? $"\"{arg}\"" : arg);
        var exe = string.IsNullOrWhiteSpace(request.StudioMdlPath)
            ? "studiomdl.exe"
            : (request.StudioMdlPath.Contains(' ') ? $"\"{request.StudioMdlPath}\"" : request.StudioMdlPath);
        return $"{exe} {string.Join(' ', args)}".Trim();
    }

    public Result<IReadOnlyList<string>> ValidateRequest(StudioMdlCompileRequest request)
    {
        if (request is null)
        {
            return Result<IReadOnlyList<string>>.Failure("StudioMdl.NullRequest", "Solicitud de compilación inválida.");
        }

        if (string.IsNullOrWhiteSpace(request.StudioMdlPath) || !File.Exists(request.StudioMdlPath))
        {
            return Result<IReadOnlyList<string>>.Failure(
                "StudioMdl.ExecutableNotFound",
                "studiomdl.exe no está instalado o no se encontró en la ruta indicada. Selecciona 'bin/studiomdl.exe' o 'bin/x64/studiomdl.exe'.");
        }

        if (!string.Equals(Path.GetExtension(request.StudioMdlPath), ".exe", StringComparison.OrdinalIgnoreCase))
        {
            return Result<IReadOnlyList<string>>.Failure(
                "StudioMdl.InvalidExecutable",
                "El compilador seleccionado debe ser un ejecutable válido (studiomdl.exe).");
        }

        if (string.IsNullOrWhiteSpace(request.QcFilePath) || !File.Exists(request.QcFilePath))
        {
            return Result<IReadOnlyList<string>>.Failure(
                "StudioMdl.QcNotFound",
                "Selecciona un archivo .qc válido para compilar el modelo.");
        }

        if (!string.Equals(Path.GetExtension(request.QcFilePath), ".qc", StringComparison.OrdinalIgnoreCase))
        {
            return Result<IReadOnlyList<string>>.Failure(
                "StudioMdl.InvalidQcExtension",
                "El archivo de definición debe tener extensión .qc.");
        }

        if (string.IsNullOrWhiteSpace(request.GameDirectory) || !Directory.Exists(request.GameDirectory))
        {
            return Result<IReadOnlyList<string>>.Failure(
                "StudioMdl.GameDirectoryNotFound",
                "No se encontró la carpeta '-game' de Team Fortress 2 (tf/). Configúrala antes de compilar.");
        }

        var warnings = new List<string>();
        try
        {
            var qcText = File.ReadAllText(request.QcFilePath);
            var qcDir = Path.GetDirectoryName(Path.GetFullPath(request.QcFilePath))!;

            if (string.IsNullOrWhiteSpace(ExtractModelNameFromQc(qcText)))
            {
                warnings.Add("El archivo .qc no declara '$modelname'; verifica dónde escribirá studiomdl.exe el .mdl.");
            }

            foreach (var meshRef in ExtractReferencedMeshFiles(qcText))
            {
                var candidateMesh = Path.GetFullPath(Path.Combine(qcDir, meshRef.Replace('/', Path.DirectorySeparatorChar)));
                if (!File.Exists(candidateMesh))
                {
                    warnings.Add($"No se encontró la malla referenciada '{meshRef}' junto al .qc.");
                }
            }
        }
        catch (Exception ex)
        {
            warnings.Add($"No se pudo pre-inspeccionar el contenido del .qc: {ex.Message}");
        }

        return Result<IReadOnlyList<string>>.Success(warnings);
    }

    public async Task<Result<StudioMdlCompileResult>> CompileAsync(
        StudioMdlCompileRequest request,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default)
    {
        var validation = ValidateRequest(request);
        if (validation.IsFailure)
        {
            return Result<StudioMdlCompileResult>.Failure(validation.ErrorCode!, validation.ErrorMessage!);
        }

        var warnings = validation.Value!.ToList();
        var fullQcPath = Path.GetFullPath(request.QcFilePath.Trim());
        var fullExePath = Path.GetFullPath(request.StudioMdlPath.Trim());
        var fullGameDir = Path.GetFullPath(request.GameDirectory.Trim());
        var qcContent = await File.ReadAllTextAsync(fullQcPath, cancellationToken);
        var modelNameRel = ExtractModelNameFromQc(qcContent);

        var logBuilder = new StringBuilder();
        var logLock = new object();

        void AppendLine(string line)
        {
            lock (logLock)
            {
                logBuilder.AppendLine(line);
            }

            onOutputLine?.Invoke(line);
        }

        AppendLine($"> {BuildCommandLinePreview(request)}");
        foreach (var warning in warnings)
        {
            AppendLine($"[AVISO] {warning}");
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = fullExePath,
            WorkingDirectory = Path.GetDirectoryName(fullQcPath)!,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };

        foreach (var arg in BuildArguments(request))
        {
            startInfo.ArgumentList.Add(arg);
        }

        try
        {
            using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
            var stdoutDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var stderrDone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            process.OutputDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    stdoutDone.TrySetResult();
                }
                else
                {
                    AppendLine(e.Data);
                }
            };

            process.ErrorDataReceived += (_, e) =>
            {
                if (e.Data is null)
                {
                    stderrDone.TrySetResult();
                }
                else
                {
                    AppendLine($"[stderr] {e.Data}");
                }
            };

            if (!process.Start())
            {
                return Result<StudioMdlCompileResult>.Failure(
                    "StudioMdl.StartFailed",
                    $"No se pudo iniciar '{fullExePath}'.");
            }

            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            try
            {
                await process.WaitForExitAsync(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                try
                {
                    if (!process.HasExited)
                    {
                        process.Kill(entireProcessTree: true);
                    }
                }
                catch
                {
                    // Ignorar fallo al terminar proceso cancelado.
                }

                throw;
            }

            await Task.WhenAll(stdoutDone.Task, stderrDone.Task);

            var exitCode = process.ExitCode;
            var copiedFiles = new List<string>();
            if (exitCode == 0 &&
                !string.IsNullOrWhiteSpace(request.OutputCopyProjectDirectory) &&
                !string.IsNullOrWhiteSpace(modelNameRel))
            {
                copiedFiles.AddRange(CopyCompiledOutputsToProject(
                    fullGameDir,
                    modelNameRel,
                    request.OutputCopyProjectDirectory,
                    AppendLine));
            }

            string fullLog;
            lock (logLock)
            {
                fullLog = logBuilder.ToString().TrimEnd();
            }

            if (exitCode != 0)
            {
                return Result<StudioMdlCompileResult>.Failure(
                    "StudioMdl.CompileError",
                    $"studiomdl.exe finalizó con código {exitCode}. Revisa la salida de consola para ver el detalle.");
            }

            return Result<StudioMdlCompileResult>.Success(
                new StudioMdlCompileResult(
                    exitCode,
                    fullLog,
                    modelNameRel,
                    copiedFiles,
                    warnings));
        }
        catch (OperationCanceledException)
        {
            return Result<StudioMdlCompileResult>.Failure("StudioMdl.Cancelled", "Compilación cancelada por el usuario.");
        }
        catch (Exception ex)
        {
            return Result<StudioMdlCompileResult>.Failure(
                "StudioMdl.ExecutionFailed",
                $"Error al ejecutar studiomdl.exe: {ex.Message}");
        }
    }

    public static string? ExtractModelNameFromQc(string qcContent)
    {
        if (string.IsNullOrWhiteSpace(qcContent))
        {
            return null;
        }

        var match = ModelNameDirectiveRegex().Match(qcContent);
        if (!match.Success)
        {
            return null;
        }

        var normalized = match.Groups[1].Value.Trim().Replace('\\', '/').TrimStart('/');
        return string.IsNullOrWhiteSpace(normalized) ? null : normalized;
    }

    public static IReadOnlyList<string> ExtractReferencedMeshFiles(string qcContent)
    {
        if (string.IsNullOrWhiteSpace(qcContent))
        {
            return [];
        }

        var files = new List<string>();
        foreach (var line in qcContent.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries))
        {
            var commentIdx = line.IndexOf("//", StringComparison.Ordinal);
            var cleanLine = commentIdx >= 0 ? line[..commentIdx] : line;
            if (string.IsNullOrWhiteSpace(cleanLine))
            {
                continue;
            }

            foreach (Match match in ReferencedMeshFileRegex().Matches(cleanLine))
            {
                var path = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                if (!string.IsNullOrWhiteSpace(path) &&
                    !files.Contains(path, StringComparer.OrdinalIgnoreCase))
                {
                    files.Add(path.Trim());
                }
            }
        }

        return files;
    }

    private static List<string> CopyCompiledOutputsToProject(
        string gameDirectory,
        string modelNameRel,
        string projectRootDirectory,
        Action<string> appendLine)
    {
        var copied = new List<string>();
        var normalizedModel = modelNameRel.Replace('/', Path.DirectorySeparatorChar);
        if (normalizedModel.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
        {
            normalizedModel = normalizedModel[..^4];
        }

        if (normalizedModel.StartsWith("models" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            normalizedModel = normalizedModel[7..];
        }

        var sourceModelsBase = Path.Combine(gameDirectory, "models", normalizedModel);
        var destModelsBase = Path.Combine(Path.GetFullPath(projectRootDirectory), "models", normalizedModel);
        var destDir = Path.GetDirectoryName(destModelsBase);
        if (!string.IsNullOrWhiteSpace(destDir))
        {
            Directory.CreateDirectory(destDir);
        }

        foreach (var ext in CompiledModelExtensions)
        {
            var srcFile = sourceModelsBase + ext;
            if (!File.Exists(srcFile))
            {
                continue;
            }

            var dstFile = destModelsBase + ext;
            File.Copy(srcFile, dstFile, overwrite: true);
            var rel = Path.GetRelativePath(projectRootDirectory, dstFile).Replace('\\', '/');
            copied.Add(rel);
            appendLine($"[OK] Copiado al proyecto: {rel}");
        }

        return copied;
    }
}

