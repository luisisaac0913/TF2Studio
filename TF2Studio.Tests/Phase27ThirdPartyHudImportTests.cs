using System.Text;
using TF2Studio.Application.UseCases;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;

namespace TF2Studio.Tests;

public sealed class Phase27ThirdPartyHudImportTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase27ThirdPartyHudImportTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase27_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private StudioProject CreateHudProject(string name, out string rootDir)
    {
        rootDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(rootDir);
        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = rootDir,
            ProjectFilePath = Path.Combine(rootDir, $"{name}.tf2studio.json")
        };
    }

    private static (HudScreenService HudService, HudScreenParser Parser, VdfParser VdfParser) CreatePipeline()
    {
        var vdfParser = new VdfParser();
        var layoutResolver = new VguiLayoutResolver();
        var parser = new HudScreenParser(vdfParser, layoutResolver);
        var hudService = new HudScreenService(vdfParser, new VdfSerializer(), parser);
        return (hudService, parser, vdfParser);
    }

    [Fact]
    public async Task BaseChain_RelativeParentAndCustomSubfolders_WithHudRootFallback_ResolvesAllLevels()
    {
        var project = CreateHudProject("ToonHudMultiBase", out var rootDir);
        var uiDir = Path.Combine(rootDir, "resource", "ui");
        var customDir = Path.Combine(uiDir, "custom");
        var overridesDir = Path.Combine(uiDir, "custom_overrides");
        var deepDir = Path.Combine(uiDir, "econ", "sub");
        Directory.CreateDirectory(customDir);
        Directory.CreateDirectory(overridesDir);
        Directory.CreateDirectory(deepDir);
        await File.WriteAllTextAsync(Path.Combine(rootDir, "info.vdf"), "\"toonhud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        // Nivel 5 (desde raíz del HUD via respaldo)
        await File.WriteAllTextAsync(Path.Combine(customDir, "level5_root.res"), """
            "Resource/UI/Level5.res"
            {
                "Level5Banner"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "Level5Banner"
                    "xpos"          "c-90"
                    "ypos"          "40"
                    "wide"          "180"
                    "tall"          "24"
                    "labelText"     "TOONHUD CORE"
                    "fgcolor"       "255 255 255 255"
                }
            }
            """);

        // Nivel 4 incluye a nivel 5 usando ruta desde raíz del HUD (#base "resource/ui/custom/level5_root.res")
        await File.WriteAllTextAsync(Path.Combine(deepDir, "level4.res"), """
            #base "resource/ui/custom/level5_root.res"
            "Resource/UI/Level4.res"
            {
                "Level4Badge"
                {
                    "ControlName"   "Panel"
                    "fieldName"     "Level4Badge"
                    "xpos"          "20"
                    "ypos"          "20"
                    "wide"          "64"
                    "tall"          "16"
                    "bgcolor_override" "40 40 40 255"
                }
            }
            """);

        // Nivel 3 en custom/ incluye a nivel 4 con ../econ/sub/
        await File.WriteAllTextAsync(Path.Combine(customDir, "level3.res"), """
            #base "../econ/sub/level4.res"
            "Resource/UI/Level3.res" {}
            """);

        // Nivel 2 en custom_overrides/ incluye a nivel 3 con ../custom/
        await File.WriteAllTextAsync(Path.Combine(overridesDir, "health_base.res"), """
            #base "../custom/level3.res"
            "Resource/UI/HudPlayerHealth.res"
            {
                "PlayerStatusHealthValue"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "PlayerStatusHealthValue"
                    "xpos"          "75"
                    "ypos"          "35"
                    "wide"          "110"
                    "tall"          "40"
                    "font"          "HudFontGiantBold"
                    "fgcolor"       "235 226 202 255"
                    "labelText"     "%Health%"
                }
            }
            """);

        // Archivo final resource/ui/hudplayerhealth.res incluye #base "custom_overrides/health_base.res"
        // y #base "../../resource/ui/custom/level5_root.res" (resolución con ../../)
        await File.WriteAllTextAsync(Path.Combine(uiDir, "hudplayerhealth.res"), """
            #base "custom_overrides/health_base.res"
            #base "../../resource/ui/custom/level5_root.res"

            "Resource/UI/HudPlayerHealth.res"
            {
                "CustomHealthAccent"
                {
                    "ControlName"   "ImagePanel"
                    "fieldName"     "CustomHealthAccent"
                    "xpos"          "10"
                    "ypos"          "10"
                    "wide"          "8"
                    "tall"          "30"
                    "fillcolor"     "255 128 0 255"
                }
            }
            """);

        var (hudService, _, _) = CreatePipeline();
        var healthDef = HudScreenCatalog.FindById("health")!;
        var loadResult = await hudService.LoadScreenAsync(project, healthDef);

        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;
        Assert.Empty(doc.Warnings);

        var healthVal = doc.Elements.Single(e => e.Id == "PlayerStatusHealthValue");
        var level5Banner = doc.Elements.Single(e => e.Id == "Level5Banner");
        var level4Badge = doc.Elements.Single(e => e.Id == "Level4Badge");
        var localAccent = doc.Elements.Single(e => e.Id == "CustomHealthAccent");

        Assert.True(healthVal.IsInheritedFromBase);
        Assert.True(level5Banner.IsInheritedFromBase);
        Assert.True(level4Badge.IsInheritedFromBase);
        Assert.False(localAccent.IsInheritedFromBase);
        Assert.Equal("TOONHUD CORE", level5Banner.LabelText);
        Assert.Equal("HudFontGiantBold", healthVal.Font);
    }

    [Fact]
    public async Task BaseChain_CycleDetection_PreventsInfiniteLoopAndEmitsWarning()
    {
        var project = CreateHudProject("CyclicBaseHud", out var rootDir);
        var uiDir = Path.Combine(rootDir, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        await File.WriteAllTextAsync(Path.Combine(rootDir, "info.vdf"), "\"CyclicHud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        // Ciclo A -> B -> A + referencia común DAG válida (no debe fallar ni colgarse)
        await File.WriteAllTextAsync(Path.Combine(uiDir, "hudplayerhealth.res"), """
            #base "health_cycle_b.res"
            "Resource/UI/HudPlayerHealth.res"
            {
                "LocalHealthLabel"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "LocalHealthLabel"
                    "xpos"          "20"
                    "ypos"          "20"
                    "wide"          "90"
                    "tall"          "28"
                    "labelText"     "%Health%"
                }
            }
            """);

        await File.WriteAllTextAsync(Path.Combine(uiDir, "health_cycle_b.res"), """
            #base "hudplayerhealth.res"
            #base "hudplayerhealth.res"
            "Resource/UI/HudPlayerHealth_B.res"
            {
                "InheritedFromB"
                {
                    "ControlName"   "Panel"
                    "fieldName"     "InheritedFromB"
                    "xpos"          "5"
                    "ypos"          "5"
                    "wide"          "40"
                    "tall"          "20"
                }
            }
            """);

        var (hudService, _, _) = CreatePipeline();
        var result = await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("health")!);

        Assert.True(result.IsSuccess);
        var doc = result.Value!;
        Assert.Contains(doc.Elements, e => e.Id == "LocalHealthLabel");
        Assert.Contains(doc.Elements, e => e.Id == "InheritedFromB");
        Assert.Contains(doc.Warnings, w => w.Contains("Ciclo #base", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MultipleBase_PrecedenceAndLosslessSave_PreservesBaseDirectivesCommentsAndInheritance()
    {
        var project = CreateHudProject("PrecedenceAndLosslessHud", out var rootDir);
        var uiDir = Path.Combine(rootDir, "resource", "ui");
        var customDir = Path.Combine(uiDir, "custom");
        var overridesDir = Path.Combine(uiDir, "custom_overrides");
        Directory.CreateDirectory(customDir);
        Directory.CreateDirectory(overridesDir);
        await File.WriteAllTextAsync(Path.Combine(rootDir, "info.vdf"), "\"PrecedenceHud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        await File.WriteAllTextAsync(Path.Combine(overridesDir, "first_base.res"), """
            "Resource/UI/MainMenuOverride.res"
            {
                "PlayButtonPanel"
                {
                    "ControlName"               "EditablePanel"
                    "fieldName"                 "PlayButtonPanel"
                    "xpos"                      "40"
                    "ypos"                      "100"
                    "wide"                      "160"
                    "tall"                      "30"
                    "visible"                   "1"
                    "SubButton"
                    {
                        "ControlName"           "CExButton"
                        "fieldName"             "SubButton"
                        "xpos"                  "0"
                        "ypos"                  "0"
                        "wide"                  "160"
                        "tall"                  "30"
                        "labelText"             "PRIMER BASE"
                        "defaultBgColor_override" "20 20 20 255"
                    }
                }
                "UntouchedBaseBanner"
                {
                    "ControlName"               "CExLabel"
                    "fieldName"                 "UntouchedBaseBanner"
                    "xpos"                      "20"
                    "ypos"                      "20"
                    "wide"                      "120"
                    "tall"                      "24"
                    "labelText"                 "SOLO EN BASE"
                }
            }
            """);

        await File.WriteAllTextAsync(Path.Combine(customDir, "second_base.res"), """
            "Resource/UI/MainMenuOverride.res"
            {
                "PlayButtonPanel"
                {
                    "ypos"                      "140"
                    "wide"                      "220"
                    "SubButton"
                    {
                        "labelText"             "SEGUNDO BASE"
                        "defaultBgColor_override" "60 60 60 255"
                    }
                }
            }
            """);

        var mainMenuPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(mainMenuPath, """
            // Comentario comunitario arriba (debe quedar intacto)
            #base "custom_overrides/first_base.res"
            #base "../../resource/ui/custom/second_base.res"
            #base "custom/osx_only.res" [$OSX]

            "Resource/UI/MainMenuOverride.res"
            {
                // Comentario interno preservado
                "PlayButtonPanel"
                {
                    "xpos"                      "80"
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;

        var playPanel = doc.Elements.Single(e => e.Id == "PlayButtonPanel");
        var untouchedBase = doc.Elements.Single(e => e.Id == "UntouchedBaseBanner");

        // Precedencia: hijo (xpos=80) > segundo #base (ypos=140, wide=220) > primer #base (ControlName=EditablePanel, tall=30)
        Assert.Equal("80", playPanel.XPosRaw);
        Assert.Equal("140", playPanel.YPosRaw);
        Assert.Equal("220", playPanel.WideRaw);
        Assert.Equal("30", playPanel.TallRaw);
        Assert.Equal("EditablePanel", playPanel.ControlName);

        var subButton = playPanel.NestedChildren.Single(c => c.Id == "SubButton");
        Assert.Equal("SEGUNDO BASE", subButton.LabelText);
        Assert.Equal("60 60 60 255", subButton.DefaultBgColorRaw);
        Assert.True(subButton.IsInheritedFromBase);
        Assert.True(untouchedBase.IsInheritedFromBase);

        // Editar solo xpos en PlayButtonPanel y guardar -> no debe aplanar herencia ni borrar #base ni comentarios
        playPanel.XPosRaw = "95";
        playPanel.BoundsModifiedByUser = true;
        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);

        var savedText = await File.ReadAllTextAsync(mainMenuPath);
        Assert.Contains("// Comentario comunitario arriba (debe quedar intacto)", savedText);
        Assert.Contains("// Comentario interno preservado", savedText);
        Assert.Contains("#base \"custom_overrides/first_base.res\"", savedText);
        Assert.Contains("#base \"../../resource/ui/custom/second_base.res\"", savedText);
        Assert.Contains("#base \"custom/osx_only.res\" [$OSX]", savedText);

        var savedVdf = vdfParser.Parse(savedText);
        var root = savedVdf.FirstRootBlock!;
        Assert.Null(root.FindBlock("UntouchedBaseBanner"));

        var savedPlayPanel = root.FindBlock("PlayButtonPanel")!;
        Assert.Equal("95", savedPlayPanel.GetPropertyValue("xpos"));
        Assert.Null(savedPlayPanel.GetPropertyValue("ypos"));
        Assert.Null(savedPlayPanel.GetPropertyValue("wide"));
        Assert.Null(savedPlayPanel.GetPropertyValue("tall"));
        Assert.Null(savedPlayPanel.GetPropertyValue("ControlName"));
        Assert.Null(savedPlayPanel.FindBlock("SubButton"));
    }

    [Fact]
    public async Task ThirdPartyHud_BudhudStyleImport_ToleratesCommunityInfoVdfAnimationsAndVariantFolders()
    {
        var archiveWrapper = Path.Combine(_tempRoot, "budhud-main");
        var budhudDir = Path.Combine(archiveWrapper, "budhud");
        var customUiDir = Path.Combine(budhudDir, "resource", "ui", "custom");
        var storeV1Dir = Path.Combine(budhudDir, "resource", "ui", "econ", "store", "v1");
        var scriptsDir = Path.Combine(budhudDir, "scripts");
        var customizationsDir = Path.Combine(budhudDir, "customizations", "centered_health");
        Directory.CreateDirectory(customUiDir);
        Directory.CreateDirectory(storeV1Dir);
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(customizationsDir);

        // info.vdf comunitario con BOM, comentarios y ui_version "2" (no bloqueante al importar/editar)
        await File.WriteAllTextAsync(
            Path.Combine(budhudDir, "info.vdf"),
            "// budhud community metadata\n\"budhud\"\n{\n\t\"ui_version\" 2\n\t\"author\" \"community\"\n}\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));

        // Animaciones personalizadas estilo budhud
        const string animScript = """
            event HudHealthBonusPulse
            {
                Animate PlayerStatusHealthValue FgColor "0 255 128 255" Linear 0.0 0.1
            }
            """;
        var customAnimPath = Path.Combine(scriptsDir, "hudanimations_budhud.txt");
        await File.WriteAllTextAsync(customAnimPath, animScript);
        await File.WriteAllTextAsync(
            Path.Combine(scriptsDir, "hudanimations_manifest.txt"),
            "\"hudanimations_manifest\"\n{\n\t\"file\"\t\"scripts/hudanimations_budhud.txt\"\n\t\"file\"\t\"scripts/hudanimations_tf.txt\"\n}\n");

        // Archivo health en subcarpeta custom (sin resource/ui/hudplayerhealth.res directo)
        await File.WriteAllTextAsync(Path.Combine(customUiDir, "hudplayerhealth.res"), """
            "Resource/UI/HudPlayerHealth.res"
            {
                "HudPlayerHealth"
                {
                    "ControlName"   "EditablePanel"
                    "fieldName"     "HudPlayerHealth"
                    "xpos"          "c-220"
                    "ypos"          "r140"
                    "wide"          "200"
                    "tall"          "100"
                    "visible"       "1"
                }
                "PlayerStatusHealthValue"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "PlayerStatusHealthValue"
                    "xpos"          "40"
                    "ypos"          "20"
                    "wide"          "120"
                    "tall"          "48"
                    "labelText"     "%Health%"
                    "fgcolor"       "255 255 255 255"
                }
            }
            """);

        // Tienda v1 en lugar de v2
        await File.WriteAllTextAsync(Path.Combine(storeV1Dir, "storepanel.res"), """
            "Resource/UI/Econ/Store/V1/StorePanel.res"
            {
                "StoreTitle"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "StoreTitle"
                    "xpos"          "20"
                    "ypos"          "12"
                    "wide"          "160"
                    "tall"          "28"
                    "labelText"     "STORE"
                }
            }
            """);

        // Importar usando LoadProjectUseCase apuntando a la carpeta envolvente (budhud-main)
        var appData = new AppDataPathProvider(Path.Combine(_tempRoot, "AppData"));
        var writer = new AtomicFileWriter();
        var repo = new JsonProjectRepository(writer);
        var recents = new JsonRecentProjectsStore(appData, writer);
        var loadUseCase = new LoadProjectUseCase(repo, recents);

        var importResult = await loadUseCase.ExecuteAsync(archiveWrapper);
        Assert.True(importResult.IsSuccess);
        Assert.True(importResult.Value!.WasImportedFromHudFolder);
        var project = importResult.Value.Project;
        Assert.Equal(Path.GetFullPath(budhudDir), project.RootDirectory);

        var (hudService, _, _) = CreatePipeline();
        var diagnostics = hudService.InspectProjectDiagnostics(project);
        Assert.True(diagnostics.HasInfoVdf);
        Assert.Equal("2", diagnostics.InfoVdfUiVersion);
        Assert.Contains("scripts/hudanimations_budhud.txt", diagnostics.CustomAnimationFiles);
        Assert.Contains("customizations/", diagnostics.CustomSubfolders);
        Assert.Contains("resource/ui/custom/", diagnostics.CustomSubfolders);
        Assert.Contains("HudHealthBonusPulse", diagnostics.ReferencedAnimationEvents);
        Assert.Contains(diagnostics.Notices, n => n.Code == "Import.InfoVdfLegacyVersion");
        Assert.Contains(diagnostics.Notices, n => n.Code == "Import.CustomAnimations");

        // Cargar pantalla "health" resuelta en subcarpeta equivalente y verificar avisos no bloqueantes
        var healthDef = HudScreenCatalog.FindById("health")!;
        var resolvedHealthPath = hudService.ResolveScreenFilePath(project, healthDef);
        Assert.NotNull(resolvedHealthPath);

        var healthResult = await hudService.LoadScreenAsync(project, healthDef);
        Assert.True(healthResult.IsSuccess);
        var healthDoc = healthResult.Value!;
        Assert.Equal("resource/ui/custom/hudplayerhealth.res", healthDoc.RelativePath);
        Assert.Contains(healthDoc.Warnings, w => w.Contains("archivo equivalente", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(healthDoc.Warnings, w => w.Contains("hudanimations_budhud.txt", StringComparison.OrdinalIgnoreCase));

        // Editar y guardar debe escribir en el archivo equivalente sin dañar animaciones personalizadas
        var healthValue = healthDoc.Elements.Single(e => e.Id == "PlayerStatusHealthValue");
        healthValue.XPosRaw = "55";
        healthValue.BoundsModifiedByUser = true;
        Assert.True((await hudService.SaveScreenAsync(healthDoc)).IsSuccess);
        Assert.Equal(animScript, await File.ReadAllTextAsync(customAnimPath));

        // También debe resolver la variante store v1 sin excepciones
        var storeResult = await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("store")!);
        Assert.True(storeResult.IsSuccess);
        Assert.Contains(storeResult.Value!.Elements, e => e.Id == "StoreTitle");
    }

    [Fact]
    public async Task LoadProjectUseCase_WhenInfoVdfSelectedDirectly_UsesParentDirectoryAsHudRoot()
    {
        var hudDir = Path.Combine(_tempRoot, "jullxhud");
        Directory.CreateDirectory(Path.Combine(hudDir, "resource", "ui"));
        var infoPath = Path.Combine(hudDir, "info.vdf");
        await File.WriteAllTextAsync(infoPath, "\"jullxhud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        var appData = new AppDataPathProvider(Path.Combine(_tempRoot, "AppDataInfoVdf"));
        var writer = new AtomicFileWriter();
        var loadUseCase = new LoadProjectUseCase(new JsonProjectRepository(writer), new JsonRecentProjectsStore(appData, writer));

        var result = await loadUseCase.ExecuteAsync(infoPath);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value!.WasImportedFromHudFolder);
        Assert.Equal("jullxhud", result.Value.Project.Name);
        Assert.Equal(Path.GetFullPath(hudDir), result.Value.Project.RootDirectory);
    }

    [Fact]
    public async Task HudLayout_OffscreenAndZeroSizedContainer_PrevisualizesChildrenCenteredWithoutMutatingHudLayout()
    {
        var project = CreateHudProject("JullxDisguiseHud", out var rootDir);
        var scriptsDir = Path.Combine(rootDir, "scripts");
        var disguiseDir = Path.Combine(rootDir, "resource", "ui", "disguise_menu");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(disguiseDir);
        await File.WriteAllTextAsync(Path.Combine(rootDir, "info.vdf"), "\"jullxhud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        var hudLayoutPath = Path.Combine(scriptsDir, "hudlayout.res");
        await File.WriteAllTextAsync(hudLayoutPath, """
            "Scripts/HudLayout.res"
            {
                "HudMenuSpyDisguise"
                {
                    "fieldName"   "HudMenuSpyDisguise"
                    "visible"     "0"
                    "enabled"     "0"
                    "xpos"        "99999"
                    "ypos"        "99999"
                    "wide"        "0"
                    "tall"        "0"
                }
            }
            """);

        await File.WriteAllTextAsync(Path.Combine(disguiseDir, "scout_red.res"), """
            "Resource/UI/Disguise_Menu/Scout_Red.res"
            {
                "ItemNameLabel"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "ItemNameLabel"
                    "xpos"          "2"
                    "ypos"          "15"
                    "wide"          "50"
                    "tall"          "10"
                    "visible"       "1"
                    "labelText"     "#TF_Class_Name_Scout"
                }
            }
            """);

        await File.WriteAllTextAsync(Path.Combine(disguiseDir, "hudmenuspydisguise.res"), """
            "Resource/UI/Disguise_Menu/HudMenuSpyDisguise.res"
            {
                "Background"
                {
                    "ControlName"   "Panel"
                    "fieldName"     "Background"
                    "xpos"          "0"
                    "ypos"          "0"
                    "zpos"          "-1"
                    "wide"          "f0"
                    "tall"          "f0"
                    "visible"       "1"
                    "bgcolor_override" "0 0 0 180"
                }
                "TitleLabel"
                {
                    "ControlName"   "CExLabel"
                    "fieldName"     "TitleLabel"
                    "xpos"          "3"
                    "ypos"          "0"
                    "wide"          "f0"
                    "tall"          "12"
                    "visible"       "1"
                    "labelText"     "DISGUISE"
                }
                "Class_Item_Red_1"
                {
                    "ControlName"   "EditablePanel"
                    "fieldName"     "Class_Item_Red_1"
                    "xpos"          "0"
                    "ypos"          "0"
                    "wide"          "f0"
                    "tall"          "27"
                    "visible"       "1"
                }
                "Class_Item_Red_2"
                {
                    "ControlName"   "EditablePanel"
                    "fieldName"     "Class_Item_Red_2"
                    "xpos"          "0"
                    "ypos"          "0"
                    "wide"          "f0"
                    "tall"          "12"
                    "visible"       "1"
                    "pin_to_sibling"        "Class_Item_Red_1"
                    "pin_corner_to_sibling" "PIN_TOPLEFT"
                    "pin_to_sibling_corner" "PIN_BOTTOMLEFT"
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("spy_disguise")!)).Value!;

        var container = doc.HudLayoutContainer!;
        Assert.True(container.IsPreviewingOffscreenContainer);
        Assert.True(container.IsExplicitlyOffscreenCoordinate);
        Assert.True(container.IsExplicitlyZeroSized);
        Assert.Equal(192.0, container.CanvasX, precision: 1);
        Assert.Equal(188.0, container.CanvasY, precision: 1);
        Assert.Equal(470.0, container.CanvasWidth, precision: 1);
        Assert.Equal(200.0, container.CanvasHeight, precision: 1);
        Assert.Contains(doc.Warnings, w => w.Contains("HudMenuSpyDisguise", StringComparison.Ordinal));

        var bg = doc.Elements.Single(e => e.Id == "Background");
        var red1 = doc.Elements.Single(e => e.Id == "Class_Item_Red_1");
        var red2 = doc.Elements.Single(e => e.Id == "Class_Item_Red_2");
        Assert.Equal(470.0, bg.CanvasWidth, precision: 1);
        Assert.Equal(200.0, bg.CanvasHeight, precision: 1);
        Assert.InRange(red1.CanvasX, 0, 854);
        Assert.InRange(red1.CanvasY, 0, 480);
        Assert.Equal(red1.CanvasY + 27.0, red2.CanvasY, precision: 1);
        Assert.Contains(red1.SubElements, s => s.Id == "ItemNameLabel");

        // Cambiar minmode no debe mandar los controles de vuelta a 99999
        hudService.ResolveLayoutForMode(doc, useMinmode: true);
        Assert.InRange(bg.CanvasX, 0, 854);
        Assert.Equal(470.0, bg.CanvasWidth, precision: 1);

        // Guardar sin mover el contenedor debe preservar intacto scripts/hudlayout.res (99999 / 0)
        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);
        var savedContainerBlock = vdfParser.Parse(await File.ReadAllTextAsync(hudLayoutPath))
            .FirstRootBlock!.FindBlock("HudMenuSpyDisguise")!;
        Assert.Equal("99999", savedContainerBlock.GetPropertyValue("xpos"));
        Assert.Equal("0", savedContainerBlock.GetPropertyValue("wide"));
        Assert.Equal("0", savedContainerBlock.GetPropertyValue("visible"));
    }

    [Fact]
    public async Task MainMenuOverride_CommunityGameMenuAndOffscreenItems_SynthesizesButtonsAndBadgesLosslessly()
    {
        var project = CreateHudProject("JullxMainMenuHud", out var rootDir);
        var resourceDir = Path.Combine(rootDir, "resource");
        var uiDir = Path.Combine(resourceDir, "ui");
        Directory.CreateDirectory(uiDir);
        await File.WriteAllTextAsync(Path.Combine(rootDir, "info.vdf"), "\"jullxhud\"\n{\n\t\"ui_version\" \"3\"\n}\n");

        await File.WriteAllTextAsync(Path.Combine(resourceDir, "gamemenu.res"), """
            "Resource/GameMenu.res"
            {
                "Console"
                {
                    "label"     "console"
                    "command"   "engine showconsole"
                }
                "Items"
                {
                    "label"     "items"
                    "command"   "engine open_charinfo"
                }
                "Quit"
                {
                    "label"     "quit"
                    "command"   "engine replay_confirmquit"
                }
            }
            """);

        var mainMenuPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(mainMenuPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "MainMenuOverride"
                {
                    "fieldName"         "MainMenuOverride"
                    "visible"           "1"
                    "xpos"              "0"
                    "ypos"              "0"
                    "wide"              "f0"
                    "tall"              "f0"
                    "button_x_offset"   "-315"
                    "button_y"          "210"
                    "button_y_delta"    "2"

                    "Button_KV"
                    {
                        "xpos"          "0"
                        "ypos"          "0"
                        "wide"          "150"
                        "tall"          "18"
                        "visible"       "1"

                        "SubButton"
                        {
                            "ControlName"               "CExImageButton"
                            "fieldName"                 "SubButton"
                            "wide"                      "f0"
                            "tall"                      "f0"
                            "AllCaps"                   "1"
                            "font"                      "MenuMainTitle"
                            "defaultFgColor_override"   "White"
                        }
                    }
                }
                "Notifications_ShowButtonPanel"
                {
                    "ControlName"   "EditablePanel"
                    "fieldName"     "Notifications_ShowButtonPanel"
                    "xpos"          "r220"
                    "ypos"          "180"
                    "wide"          "150"
                    "tall"          "18"
                    "visible"       "1"
                }
                "MenuThumbMissingFix"
                {
                    "ControlName"   "ImagePanel"
                    "fieldName"     "MenuThumbMissingFix"
                    "xpos"          "9999"
                    "visible"       "1"
                    "image"         "../vgui/maps/menu_thumb_missing"
                }
                "TooltipPanel"
                {
                    "ControlName"   "EditablePanel"
                    "fieldName"     "TooltipPanel"
                    "xpos"          "9999"
                    "ypos"          "9999"
                    "wide"          "0"
                    "tall"          "0"
                    "visible"       "0"
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var doc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("main_menu")!)).Value!;

        var consoleBtn = doc.Elements.Single(e => e.Id == "Console");
        var itemsBtn = doc.Elements.Single(e => e.Id == "Items");
        var quitBtn = doc.Elements.Single(e => e.Id == "Quit");

        Assert.True(consoleBtn.IsGameMenuPreviewButton);
        Assert.Equal("CONSOLE", consoleBtn.LabelText);
        Assert.Equal(112.0, consoleBtn.CanvasX, precision: 1);
        Assert.Equal(210.0, consoleBtn.CanvasY, precision: 1);
        Assert.Equal(230.0, itemsBtn.CanvasY, precision: 1);
        Assert.Equal(250.0, quitBtn.CanvasY, precision: 1);

        var thumbFix = doc.Elements.Single(e => e.Id == "MenuThumbMissingFix");
        var tooltip = doc.Elements.Single(e => e.Id == "TooltipPanel");
        Assert.True(thumbFix.IsExplicitlyOffscreenCoordinate);
        Assert.False(thumbFix.IsExplicitlyZeroSized);
        Assert.True(tooltip.IsExplicitlyOffscreenCoordinate);
        Assert.True(tooltip.IsExplicitlyZeroSized);

        // Guardar mainmenuoverride.res no debe materializar los botones sintéticos de gamemenu.res dentro del .res
        Assert.True((await hudService.SaveScreenAsync(doc)).IsSuccess);
        var savedRoot = vdfParser.Parse(await File.ReadAllTextAsync(mainMenuPath)).FirstRootBlock!;
        Assert.Null(savedRoot.FindBlock("Console"));
        Assert.Null(savedRoot.FindBlock("Items"));
        Assert.Null(savedRoot.FindBlock("Quit"));
        Assert.NotNull(savedRoot.FindBlock("Notifications_ShowButtonPanel"));
    }
}

