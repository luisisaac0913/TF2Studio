using TF2Studio.Core.Enums;
using TF2Studio.Models.Entities;

namespace TF2Studio.Models.Catalog;

/// <summary>
/// Catálogo base de clases y armas principales de Team Fortress 2 + detección de modelos locales.
/// </summary>
public static class Tf2ModelCatalog
{
    private static readonly IReadOnlyList<Tf2ModelCatalogItem> Characters =
    [
        CreateCharacter("scout", "Scout", "models/player/scout.mdl", "Clase rápida de ataque (125 HP).", 1.2, 3.0, 0.9),
        CreateCharacter("soldier", "Soldier", "models/player/soldier.mdl", "Clase versátil con lanzacohetes (200 HP).", 1.4, 3.2, 1.0),
        CreateCharacter("pyro", "Pyro", "models/player/pyro.mdl", "Especialista en combate cercano y fuego (175 HP).", 1.35, 3.1, 1.0),
        CreateCharacter("demoman", "Demoman", "models/player/demo.mdl", "Especialista en explosivos (175 HP).", 1.4, 3.15, 1.05),
        CreateCharacter("heavy", "Heavy", "models/player/heavy.mdl", "Tanque pesado con ametralladora (300 HP).", 1.85, 3.45, 1.25),
        CreateCharacter("engineer", "Engineer", "models/player/engineer.mdl", "Constructor de centinelas y dispensadores (125 HP).", 1.3, 2.95, 0.95),
        CreateCharacter("medic", "Medic", "models/player/medic.mdl", "Soporte y curación del equipo (150 HP).", 1.35, 3.2, 1.0),
        CreateCharacter("sniper", "Sniper", "models/player/sniper.mdl", "Tirador de larga distancia (125 HP).", 1.3, 3.2, 0.95),
        CreateCharacter("spy", "Spy", "models/player/spy.mdl", "Infiltración y apuñalamiento por la espalda (125 HP).", 1.25, 3.15, 0.9)
    ];

    private static readonly IReadOnlyList<Tf2ModelCatalogItem> Weapons =
    [
        CreateWeapon("scattergun", "Recortada (Scattergun)", "models/weapons/c_models/c_scattergun.mdl", ModelSilhouetteType.Shotgun, "Arma primaria de Scout.", 2.4, 0.85, 0.45),
        CreateWeapon("rocketlauncher", "Lanzacohetes (Rocket Launcher)", "models/weapons/c_models/c_rocketlauncher/c_rocketlauncher.mdl", ModelSilhouetteType.Launcher, "Arma primaria de Soldier.", 3.2, 0.95, 0.65),
        CreateWeapon("flamethrower", "Lanzallamas (Flame Thrower)", "models/weapons/c_models/c_flamethrower/c_flamethrower.mdl", ModelSilhouetteType.Launcher, "Arma primaria de Pyro.", 3.0, 1.0, 0.65),
        CreateWeapon("grenadelauncher", "Lanzagranadas (Grenade Launcher)", "models/weapons/c_models/c_grenadelauncher/c_grenadelauncher.mdl", ModelSilhouetteType.Launcher, "Arma primaria de Demoman.", 2.6, 1.05, 0.65),
        CreateWeapon("stickybomb", "Lanzabombas Lapa (Stickybomb)", "models/weapons/c_models/c_stickybomb_launcher/c_stickybomb_launcher.mdl", ModelSilhouetteType.Launcher, "Arma secundaria de Demoman.", 2.5, 0.95, 0.6),
        CreateWeapon("minigun", "Ametralladora (Minigun)", "models/weapons/c_models/c_minigun/c_minigun.mdl", ModelSilhouetteType.Minigun, "Arma primaria de Heavy.", 3.4, 1.25, 1.15),
        CreateWeapon("shotgun", "Escopeta (Shotgun)", "models/weapons/c_models/c_shotgun/c_shotgun.mdl", ModelSilhouetteType.Shotgun, "Escopeta multiclase.", 2.5, 0.75, 0.4),
        CreateWeapon("wrench", "Llave Inglesa (Wrench)", "models/weapons/c_models/c_wrench/c_wrench.mdl", ModelSilhouetteType.Melee, "Cuerpo a cuerpo de Engineer.", 0.6, 2.2, 0.4),
        CreateWeapon("medigun", "Pistola Médica (Medi Gun)", "models/weapons/c_models/c_medigun/c_medigun.mdl", ModelSilhouetteType.Medigun, "Arma secundaria de Medic.", 2.7, 1.0, 0.7),
        CreateWeapon("sniperrifle", "Rifle de Francotirador (Sniper Rifle)", "models/weapons/c_models/c_sniperrifle/c_sniperrifle.mdl", ModelSilhouetteType.Rifle, "Arma primaria de Sniper.", 3.5, 0.85, 0.4),
        CreateWeapon("smg", "Subfusil (SMG)", "models/weapons/c_models/c_smg/c_smg.mdl", ModelSilhouetteType.Shotgun, "Arma secundaria de Sniper.", 2.0, 0.9, 0.4),
        CreateWeapon("revolver", "Revólver (Revolver)", "models/weapons/c_models/c_revolver/c_revolver.mdl", ModelSilhouetteType.Pistol, "Arma primaria de Spy.", 1.5, 0.95, 0.35),
        CreateWeapon("knife", "Cuchillo Mariposa (Knife)", "models/weapons/c_models/c_knife/c_knife.mdl", ModelSilhouetteType.Melee, "Cuerpo a cuerpo de Spy.", 0.35, 1.85, 0.25),
        CreateWeapon("pistol", "Pistola (Pistol)", "models/weapons/c_models/c_pistol/c_pistol.mdl", ModelSilhouetteType.Pistol, "Arma secundaria de Scout y Engineer.", 1.35, 0.9, 0.35),
        CreateWeapon("bat", "Bate (Bat)", "models/weapons/c_models/c_bat/c_bat.mdl", ModelSilhouetteType.Melee, "Cuerpo a cuerpo de Scout.", 0.38, 2.5, 0.38)
    ];

    public static IReadOnlyList<Tf2ModelCatalogItem> GetBaseCatalog(ModelCategory category) =>
        category == ModelCategory.Character ? Characters : Weapons;

    public static IReadOnlyList<Tf2ModelCatalogItem> DiscoverProjectAndLocalModels(
        string projectDirectory,
        string? tfDirectory,
        ModelCategory category)
    {
        var items = new List<Tf2ModelCatalogItem>();
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (Directory.Exists(projectDirectory))
        {
            var projectFiles = Directory.EnumerateFiles(projectDirectory, "*.*", SearchOption.AllDirectories)
                .Where(f => IsSupportedModelExtension(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase);

            foreach (var file in projectFiles)
            {
                var rel = Path.GetRelativePath(projectDirectory, file).Replace('\\', '/');
                if (seenPaths.Add(rel))
                {
                    items.Add(new Tf2ModelCatalogItem
                    {
                        Id = $"project:{rel}",
                        DisplayName = $"{Path.GetFileNameWithoutExtension(file)} (Proyecto)",
                        Category = category,
                        RelativeMdlPath = rel,
                        Description = $"Modelo en proyecto: {rel}",
                        IsImported = true,
                        LocalFilePath = file,
                        Silhouette = category == ModelCategory.Character ? ModelSilhouetteType.Character : ModelSilhouetteType.Default
                    });
                }
            }
        }

        // Indexar .mdl sueltos en tf/models o tf/custom si el usuario ya tiene archivos extraídos
        var baseList = GetBaseCatalog(category);
        foreach (var item in baseList)
        {
            string? matchedLocalFile = null;
            if (!string.IsNullOrWhiteSpace(tfDirectory) && Directory.Exists(tfDirectory))
            {
                var directPath = Path.Combine(tfDirectory, item.RelativeMdlPath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(directPath))
                {
                    matchedLocalFile = directPath;
                }
            }

            items.Add(new Tf2ModelCatalogItem
            {
                Id = item.Id,
                DisplayName = item.DisplayName,
                Category = item.Category,
                RelativeMdlPath = item.RelativeMdlPath,
                Description = item.Description,
                IsImported = false,
                LocalFilePath = matchedLocalFile,
                Silhouette = item.Silhouette,
                ApproxWidth = item.ApproxWidth,
                ApproxHeight = item.ApproxHeight,
                ApproxDepth = item.ApproxDepth
            });
        }

        return items;
    }

    private static bool IsSupportedModelExtension(string ext) =>
        ext.Equals(".mdl", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".obj", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".glb", StringComparison.OrdinalIgnoreCase) ||
        ext.Equals(".gltf", StringComparison.OrdinalIgnoreCase);

    private static Tf2ModelCatalogItem CreateCharacter(
        string id,
        string name,
        string relativeMdl,
        string description,
        double width,
        double height,
        double depth) => new()
        {
            Id = id,
            DisplayName = name,
            Category = ModelCategory.Character,
            RelativeMdlPath = relativeMdl,
            Description = description,
            Silhouette = ModelSilhouetteType.Character,
            ApproxWidth = width,
            ApproxHeight = height,
            ApproxDepth = depth
        };

    private static Tf2ModelCatalogItem CreateWeapon(
        string id,
        string name,
        string relativeMdl,
        ModelSilhouetteType silhouette,
        string description,
        double width,
        double height,
        double depth) => new()
        {
            Id = id,
            DisplayName = name,
            Category = ModelCategory.Weapon,
            RelativeMdlPath = relativeMdl,
            Description = description,
            Silhouette = silhouette,
            ApproxWidth = width,
            ApproxHeight = height,
            ApproxDepth = depth
        };
}

