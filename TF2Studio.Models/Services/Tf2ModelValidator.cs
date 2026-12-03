using TF2Studio.Models.Entities;
using TF2Studio.Models.Parsing;

namespace TF2Studio.Models.Services;

/// <summary>
/// Valida si un proyecto o archivo 3D cumple los requisitos reales de Source Engine / Team Fortress 2.
/// </summary>
public static class Tf2ModelValidator
{
    public static ModelValidationResult ValidateProjectDirectory(string projectDirectory)
    {
        if (string.IsNullOrWhiteSpace(projectDirectory) || !Directory.Exists(projectDirectory))
        {
            return new ModelValidationResult(
                ModelValidationSeverity.Incomplete,
                false,
                "Ninguno",
                "La carpeta del proyecto no existe todavía.",
                [],
                [],
                ["Importa un archivo .mdl, .zip de mod o modelo 3D (.obj/.fbx/.glb)."],
                []);
        }

        var allFiles = Directory.EnumerateFiles(projectDirectory, "*.*", SearchOption.AllDirectories)
            .Select(f => new
            {
                FullPath = f,
                RelativePath = Path.GetRelativePath(projectDirectory, f).Replace('\\', '/')
            })
            .Where(x =>
                !x.RelativePath.StartsWith("Backups/", StringComparison.OrdinalIgnoreCase) &&
                !x.RelativePath.EndsWith(".tf2studio.json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(x => x.RelativePath, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var foundRelativePaths = allFiles.Select(x => x.RelativePath).ToList();
        var mdlFiles = allFiles
            .Where(x => x.FullPath.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(x => x.RelativePath.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var details = new List<string>();
        var warnings = new List<string>();
        var missing = new List<string>();

        var hasVmt = allFiles.Any(x =>
            x.RelativePath.StartsWith("materials/", StringComparison.OrdinalIgnoreCase) &&
            x.FullPath.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase));
        var hasVtf = allFiles.Any(x =>
            x.RelativePath.StartsWith("materials/", StringComparison.OrdinalIgnoreCase) &&
            x.FullPath.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase));

        if (mdlFiles.Count > 0)
        {
            var primaryMdl = mdlFiles[0];
            var header = MdlHeaderReader.Read(primaryMdl.FullPath);

            if (!header.IsValid)
            {
                missing.Add($"Cabecera binaria inválida en '{primaryMdl.RelativePath}' (se esperaba 'IDST' versión 44-53).");
            }
            else
            {
                details.Add($"MDL válido: '{header.InternalName}' (IDST v{header.Version}, {header.BodyPartCount} bodyparts, {header.TextureCount} texturas).");
            }

            if (!primaryMdl.RelativePath.StartsWith("models/", StringComparison.OrdinalIgnoreCase))
            {
                missing.Add("El archivo .mdl debe estar dentro de la carpeta 'models/'.");
            }
            else
            {
                details.Add($"Ubicación válida en TF2: {primaryMdl.RelativePath}");
            }

            var mdlDir = Path.GetDirectoryName(primaryMdl.FullPath)!;
            var baseName = Path.GetFileNameWithoutExtension(primaryMdl.FullPath);

            var hasDx90Vtx = File.Exists(Path.Combine(mdlDir, $"{baseName}.dx90.vtx"));
            var hasAnyVtx = hasDx90Vtx || File.Exists(Path.Combine(mdlDir, $"{baseName}.vtx"));
            var hasVvd = File.Exists(Path.Combine(mdlDir, $"{baseName}.vvd"));

            if (hasDx90Vtx)
            {
                details.Add($"Archivo de vértices DirectX 9 encontrado: {baseName}.dx90.vtx");
            }
            else if (hasAnyVtx)
            {
                warnings.Add($"Solo se encontró {baseName}.vtx; TF2 en DX9 requiere '{baseName}.dx90.vtx'.");
            }
            else
            {
                missing.Add($"Falta '{baseName}.dx90.vtx' junto al .mdl.");
            }

            if (hasVvd)
            {
                details.Add($"Archivo de datos de vértices encontrado: {baseName}.vvd");
            }
            else
            {
                missing.Add($"Falta '{baseName}.vvd' junto al .mdl.");
            }

            if (hasVmt && hasVtf)
            {
                details.Add("Carpeta 'materials/' contiene archivos .vmt y .vtf.");
            }
            else if (hasVmt || hasVtf)
            {
                warnings.Add(hasVmt
                    ? "Hay archivos .vmt en materials/, pero faltan las texturas .vtf."
                    : "Hay texturas .vtf en materials/, pero faltan los materiales .vmt.");
            }
            else
            {
                missing.Add("Falta carpeta 'materials/' con archivos .vmt y .vtf para el modelo.");
            }

            var isReady = missing.Count == 0 && warnings.Count == 0 && header.IsValid;
            var severity = missing.Count > 0
                ? ModelValidationSeverity.Incomplete
                : warnings.Count > 0
                    ? ModelValidationSeverity.Warning
                    : ModelValidationSeverity.Ready;

            var headline = severity switch
            {
                ModelValidationSeverity.Ready => "Modelo compilado listo para empaquetar e incrustar en Team Fortress 2.",
                ModelValidationSeverity.Warning => "Modelo .mdl detectado con advertencias menores de compatibilidad.",
                _ => "Faltan archivos obligatorios de Source Engine para cargar en TF2."
            };

            return new ModelValidationResult(
                severity,
                missing.Count == 0 && header.IsValid,
                ".mdl (Source Engine)",
                headline,
                details,
                warnings,
                missing,
                foundRelativePaths,
                header);
        }

        var sourceMeshes = allFiles
            .Where(x => IsSourceMeshExtension(Path.GetExtension(x.FullPath)))
            .ToList();

        if (sourceMeshes.Count > 0)
        {
            var primary = sourceMeshes[0];
            var ext = Path.GetExtension(primary.FullPath).ToLowerInvariant();
            var info = new FileInfo(primary.FullPath);

            if (info.Length == 0)
            {
                missing.Add($"El archivo '{primary.RelativePath}' está vacío.");
                return new ModelValidationResult(
                    ModelValidationSeverity.Incomplete,
                    false,
                    ext,
                    "Archivo de modelo vacío.",
                    details,
                    warnings,
                    missing,
                    foundRelativePaths);
            }

            if (ext == ".obj")
            {
                var objData = ObjMeshLoader.Load(primary.FullPath);
                if (objData is null)
                {
                    missing.Add($"No se encontraron vértices o caras válidas en '{primary.RelativePath}'.");
                }
                else
                {
                    details.Add($"Malla .obj leída correctamente: {objData.Positions.Count} vértices, {objData.TriangleCount} triángulos.");
                }
            }
            else
            {
                details.Add($"Archivo 3D '{Path.GetFileName(primary.FullPath)}' ({Math.Max(1, info.Length / 1024)} KB) importado para vista previa.");
            }

            missing.Add("Falta compilar a formato nativo TF2 (.mdl, .dx90.vtx y .vvd) mediante .qc + StudioMDL.");
            if (!hasVmt || !hasVtf)
            {
                warnings.Add("Para TF2 también se requerirán materiales .vmt y texturas .vtf bajo 'materials/'.");
            }

            return new ModelValidationResult(
                missing.Count == 1 && details.Count > 0 ? ModelValidationSeverity.Warning : ModelValidationSeverity.Incomplete,
                false,
                ext,
                "Modelo fuente válido en visor; requiere compilación a .mdl para usarse dentro de TF2.",
                details,
                warnings,
                missing,
                foundRelativePaths);
        }

        return new ModelValidationResult(
            ModelValidationSeverity.Incomplete,
            false,
            "Ninguno",
            "Aún no se ha importado ningún modelo propio en este proyecto.",
            details,
            warnings,
            ["Usa el botón IMPORTAR para cargar un archivo .mdl, .zip de mod, .obj, .fbx o .glb."],
            foundRelativePaths);
    }

    private static bool IsSourceMeshExtension(string ext) =>
        ext.Equals(".obj", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".glb", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".gltf", StringComparison.OrdinalIgnoreCase);
}

