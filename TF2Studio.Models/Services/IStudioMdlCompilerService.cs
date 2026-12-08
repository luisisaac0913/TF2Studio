using TF2Studio.Core.Results;

namespace TF2Studio.Models.Services;

public sealed record StudioMdlDetectionResult(
    bool IsFound,
    string? ExecutablePath,
    string? GameDirectory,
    string Message);

public sealed record StudioMdlCompileRequest(
    string QcFilePath,
    string StudioMdlPath,
    string GameDirectory,
    string? OutputCopyProjectDirectory = null,
    bool NoPerforce = true);

public sealed record StudioMdlCompileResult(
    int ExitCode,
    string OutputLog,
    string? ModelNameRelativePath,
    IReadOnlyList<string> CopiedOutputFiles,
    IReadOnlyList<string> Warnings);

/// <summary>
/// Detecta studiomdl.exe en Team Fortress 2, valida archivos .qc y compila modelos .mdl/.vvd/.vtx de forma asíncrona.
/// </summary>
public interface IStudioMdlCompilerService
{
    StudioMdlDetectionResult DetectCompiler(string? tfOrGameDirectory);
    string? ResolveGameDirectory(string? tfDirectoryOrExecutablePath);
    IReadOnlyList<string> BuildArguments(StudioMdlCompileRequest request);
    string BuildCommandLinePreview(StudioMdlCompileRequest request);
    Result<IReadOnlyList<string>> ValidateRequest(StudioMdlCompileRequest request);
    Task<Result<StudioMdlCompileResult>> CompileAsync(
        StudioMdlCompileRequest request,
        Action<string>? onOutputLine = null,
        CancellationToken cancellationToken = default);
}

