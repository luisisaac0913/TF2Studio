using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase26MultiResAnchorsAndUxTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase26MultiResAnchorsAndUxTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase26Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveTemplateFile(string relativePath)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativePath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativePath}' en Templates/DefaultTF2.");
    }

    private StudioProject CreateHudProject(string name)
    {
        var dir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(dir);
        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            RootDirectory = dir,
            Type = ProjectType.Hud,
            ProjectFilePath = Path.Combine(dir, $"{name}.tf2studio.json")
        };
    }

    private static (IHudScreenService HudService, VguiLayoutResolver LayoutResolver, VdfParser VdfParser) CreatePipeline()
    {
        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var layoutResolver = new VguiLayoutResolver();
        var screenParser = new HudScreenParser(vdfParser, layoutResolver);
        var hudService = new HudScreenService(vdfParser, vdfSerializer, screenParser);
        return (hudService, layoutResolver, vdfParser);
    }

    [Fact]
    public void AnchorCalculator_ParsesFormatsConvertsAndPreservesAnchors_AcrossAspectRatios()
    {
        Assert.Equal(HudHorizontalAnchor.Center, HudAnchorCalculator.ParseHorizontalAnchor("c-120"));
        Assert.Equal(HudHorizontalAnchor.Right, HudAnchorCalculator.ParseHorizontalAnchor("r85"));
        Assert.Equal(HudHorizontalAnchor.Left, HudAnchorCalculator.ParseHorizontalAnchor("40"));
        Assert.Equal(HudVerticalAnchor.Bottom, HudAnchorCalculator.ParseVerticalAnchor("r40"));
        Assert.True(HudAnchorCalculator.IsFullFillSize("f0"));
        Assert.False(HudAnchorCalculator.IsFullFillSize("200"));

        // Conversión desde coordenada de lienzo en 16:9 (854) a c- y r
        var centerExpr = HudAnchorCalculator.ConvertCoordinateToAnchor(307, 854, HudHorizontalAnchor.Center);
        Assert.Equal("c-120", centerExpr);

        var rightExpr = HudAnchorCalculator.ConvertCoordinateToAnchor(769, 854, HudHorizontalAnchor.Right);
        Assert.Equal("r85", rightExpr);

        // Conservación inteligente al arrastrar (offset recalculado respecto al formato activo 4:3 = 640)
        var resolver = new VguiLayoutResolver();
        resolver.SetAspectRatio(HudAspectRatio.Ratio4x3);

        var draggedCenter = resolver.ToVguiCoordinate(200, 640, 100, "c-120");
        Assert.Equal("c-120", draggedCenter);

        var draggedRight = resolver.ToVguiCoordinate(555, 640, 80, "r85");
        Assert.Equal("r85", draggedRight);

        var fullSize = HudAnchorCalculator.FormatSize(isFullFill: true, canvasSize: 640);
        Assert.Equal("f0", fullSize);
    }

    [Fact]
    public void AutoAnchorByZone_SuggestsCenterAndRightOrBottom_WhenEnabledForUnanchoredElements()
    {
        var resolver = new VguiLayoutResolver();

        // Tercio central en 854x480 -> c-
        var centralX = resolver.ToVguiCoordinate(377, 854, 100, "377", autoAnchorByZone: true, isHorizontal: true);
        Assert.Equal("c-50", centralX);

        // Cerca del borde derecho -> r
        var rightEdgeX = resolver.ToVguiCoordinate(760, 854, 80, "760", autoAnchorByZone: true, isHorizontal: true);
        Assert.Equal("r94", rightEdgeX);

        // Cerca del borde inferior -> r
        var bottomEdgeY = resolver.ToVguiCoordinate(430, 480, 32, "430", autoAnchorByZone: true, isHorizontal: false);
        Assert.Equal("r50", bottomEdgeY);

        // Con autoAnchorByZone desactivado conserva coordenada fija
        var fixedX = resolver.ToVguiCoordinate(760, 854, 80, "760", autoAnchorByZone: false, isHorizontal: true);
        Assert.Equal("760", fixedX);
    }

    [Fact]
    public async Task MultiResolutionAspectSwitch_RecalculatesAnchoredElementsAndDetectsOutOfBoundsIn4x3()
    {
        var project = CreateHudProject("MultiAspectOutOfBoundsHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "MainMenuOverride"
                {
                    "ControlName"    "EditablePanel"
                    "fieldName"      "MainMenuOverride"
                    "xpos"           "0"
                    "ypos"           "0"
                    "wide"           "f0"
                    "tall"           "480"
                    "visible"        "1"
                    "RightAnchoredBtn"
                    {
                        "ControlName"    "CExButton"
                        "fieldName"      "RightAnchoredBtn"
                        "xpos"           "r100"
                        "ypos"           "20"
                        "wide"           "80"
                        "tall"           "28"
                        "visible"        "1"
                        "enabled"        "1"
                    }
                    "FixedFarRightPanel"
                    {
                        "ControlName"    "Panel"
                        "fieldName"      "FixedFarRightPanel"
                        "xpos"           "740"
                        "ypos"           "40"
                        "wide"           "90"
                        "tall"           "30"
                        "visible"        "1"
                        "enabled"        "1"
                    }
                }
            }
            """);

        var (hudService, layoutResolver, _) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var anchored = screen.Elements.Single(e => e.Id == "RightAnchoredBtn");
        var fixedFar = screen.Elements.Single(e => e.Id == "FixedFarRightPanel");

        // En 16:9 (854), ambos caben dentro
        Assert.Equal(754.0, anchored.CanvasX);
        Assert.Equal(HudOutOfBoundsKind.Inside,
            HudAnchorCalculator.EvaluateOutOfBounds(
                HudOverlayGeometry.ResolveAbsoluteBounds(fixedFar), 854, 480, true, false, "16:9").Kind);

        // Cambiar a 4:3 (640) y recalcular
        layoutResolver.SetAspectRatio(HudAspectRatio.Ratio4x3);
        hudService.ResolveLayoutForMode(screen, useMinmode: false);

        // r100 se adapta a 640 - 100 = 540 (dentro de 640!)
        Assert.Equal(540.0, anchored.CanvasX);
        Assert.Equal(HudOutOfBoundsKind.Inside,
            HudAnchorCalculator.EvaluateOutOfBounds(
                HudOverlayGeometry.ResolveAbsoluteBounds(anchored), 640, 480, true, false, "4:3").Kind);

        // xpos 740 fijo queda completamente fuera en 4:3 (640)
        var fixedCheck = HudAnchorCalculator.EvaluateOutOfBounds(
            HudOverlayGeometry.ResolveAbsoluteBounds(fixedFar), 640, 480, true, false, "4:3");
        Assert.Equal(HudOutOfBoundsKind.CompletelyOutOfBounds, fixedCheck.Kind);
        Assert.Equal("fuera 4:3", fixedCheck.BadgeText);
    }

    [Fact]
    public async Task PinToSiblingAndDuplicateElement_SaveLosslesslyAndPreserveRelativeAnchors()
    {
        var project = CreateHudProject("PinAndDuplicateHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "MainMenuOverride"
                {
                    "ControlName"    "EditablePanel"
                    "fieldName"      "MainMenuOverride"
                    "xpos"           "0"
                    "ypos"           "0"
                    "wide"           "f0"
                    "tall"           "480"
                    "visible"        "1"
                    "BaseBanner"
                    {
                        "ControlName"    "Panel"
                        "fieldName"      "BaseBanner"
                        "xpos"           "c-100"
                        "ypos"           "60"
                        "wide"           "200"
                        "tall"           "40"
                        "visible"        "1"
                        "enabled"        "1"
                    }
                    "FollowerLabel"
                    {
                        "ControlName"    "CExLabel"
                        "fieldName"      "FollowerLabel"
                        "xpos"           "8"
                        "ypos"           "0"
                        "wide"           "120"
                        "tall"           "24"
                        "visible"        "1"
                        "enabled"        "1"
                    }
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var banner = screen.Elements.Single(e => e.Id == "BaseBanner");
        var follower = screen.Elements.Single(e => e.Id == "FollowerLabel");

        // Configurar pin_to_sibling explícito hacia BaseBanner (esquina superior derecha = "1")
        follower.PinToSibling = "BaseBanner";
        follower.PinToSiblingCorner = "1";
        follower.PinCornerToSibling = "0";
        follower.PinToSiblingModifiedByUser = true;
        follower.BoundsModifiedByUser = true;
        hudService.ResolveLayoutForMode(screen, useMinmode: false);

        // BaseBanner en 854: c-100 = 327, wide=200 => esquina 1 está en X=527, Y=60. +8 px => 535
        Assert.Equal(535.0, follower.CanvasX);
        Assert.Equal(60.0, follower.CanvasY);

        // Duplicar BaseBanner con desplazamiento +10,+10 conservando anclaje c-
        Assert.True(HudScreenParser.CanDuplicateElement(banner));
        var dup = hudService.CloneElementForDuplicate(banner, "BaseBanner_Copy", offsetX: 10, offsetY: 10);
        screen.Elements.Add(dup);

        Assert.Equal("c-90", dup.XPosRaw);
        Assert.Equal("70", dup.YPosRaw);
        Assert.True(dup.IsAddedByEditor);

        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);

        var root = vdfParser.Parse(await File.ReadAllTextAsync(resPath)).FirstRootBlock!.FindBlock("MainMenuOverride")!;
        var savedFollower = root.FindBlock("FollowerLabel")!;
        Assert.Equal("BaseBanner", savedFollower.GetPropertyValue("pin_to_sibling"));
        Assert.Equal("1", savedFollower.GetPropertyValue("pin_to_sibling_corner"));
        Assert.Equal("0", savedFollower.GetPropertyValue("pin_corner_to_sibling"));

        var savedDup = root.FindBlock("BaseBanner_Copy")!;
        Assert.Equal("c-90", savedDup.GetPropertyValue("xpos"));
        Assert.Equal("70", savedDup.GetPropertyValue("ypos"));
        Assert.Equal("BaseBanner_Copy", savedDup.GetPropertyValue("fieldName"));
    }

    [Fact]
    public async Task PinToSibling_AssignThenClear_RemovesAllPinKeysFromVdfAndRecalculatesBounds()
    {
        var project = CreateHudProject("ClearPinSiblingHud");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "MainMenuOverride"
                {
                    "ControlName"    "EditablePanel"
                    "fieldName"      "MainMenuOverride"
                    "xpos"           "0"
                    "ypos"           "0"
                    "wide"           "f0"
                    "tall"           "480"
                    "visible"        "1"
                    "AnchorBase"
                    {
                        "ControlName"    "Panel"
                        "fieldName"      "AnchorBase"
                        "xpos"           "200"
                        "ypos"           "100"
                        "wide"           "160"
                        "tall"           "40"
                        "visible"        "1"
                        "enabled"        "1"
                    }
                    "PinnedLabel"
                    {
                        "ControlName"    "CExLabel"
                        "fieldName"      "PinnedLabel"
                        "xpos"           "10"
                        "ypos"           "5"
                        "wide"           "90"
                        "tall"           "20"
                        "visible"        "1"
                        "enabled"        "1"
                        "pin_corner"     "0"
                    }
                }
            }
            """);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;
        var pinned = screen.Elements.Single(e => e.Id == "PinnedLabel");

        // 1. Asignar pin_to_sibling hacia AnchorBase
        pinned.PinToSibling = "AnchorBase";
        pinned.PinToSiblingCorner = "1";
        pinned.PinCornerToSibling = "0";
        pinned.PinToSiblingModifiedByUser = true;
        hudService.ResolveLayoutForMode(screen, useMinmode: false);

        Assert.Equal(370.0, pinned.CanvasX);
        Assert.Equal(105.0, pinned.CanvasY);
        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);

        var savedWithPin = vdfParser.Parse(await File.ReadAllTextAsync(resPath))
            .FirstRootBlock!.FindBlock("MainMenuOverride")!.FindBlock("PinnedLabel")!;
        Assert.Equal("AnchorBase", savedWithPin.GetPropertyValue("pin_to_sibling"));
        Assert.Equal("1", savedWithPin.GetPropertyValue("pin_to_sibling_corner"));
        Assert.Equal("0", savedWithPin.GetPropertyValue("pin_corner_to_sibling"));

        // 2. Limpiar pin_to_sibling (simulando "(Ninguno)" / botón Quitar) y guardar
        pinned.PinToSibling = null;
        pinned.PinToSiblingCorner = null;
        pinned.PinCornerToSibling = null;
        pinned.PinToSiblingModifiedByUser = true;
        hudService.ResolveLayoutForMode(screen, useMinmode: false);

        // Recalcula sin hermano -> xpos "10", ypos "5"
        Assert.Equal(10.0, pinned.CanvasX);
        Assert.Equal(5.0, pinned.CanvasY);
        Assert.Null(pinned.PinToSibling);

        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);

        var savedCleared = vdfParser.Parse(await File.ReadAllTextAsync(resPath))
            .FirstRootBlock!.FindBlock("MainMenuOverride")!.FindBlock("PinnedLabel")!;
        Assert.Null(savedCleared.GetPropertyValue("pin_to_sibling"));
        Assert.Null(savedCleared.GetPropertyValue("pin_to_sibling_corner"));
        Assert.Null(savedCleared.GetPropertyValue("pin_corner_to_sibling"));
        Assert.Null(savedCleared.GetPropertyValue("pin_corner"));
    }

    [Fact]
    public async Task BackpackClassLabel_DetachPinToSibling_PreservesCompactSizeAndVisualBoundsWithoutExpandingTo480()
    {
        var project = CreateHudProject("BackpackDetachPinHud");
        var econDir = Path.Combine(project.RootDirectory, "resource", "ui", "econ");
        Directory.CreateDirectory(econDir);
        var resPath = Path.Combine(econDir, "backpackpanel.res");
        File.Copy(ResolveTemplateFile("resource/ui/econ/backpackpanel.res"), resPath, overwrite: true);

        var (hudService, _, vdfParser) = CreatePipeline();
        var def = HudScreenCatalog.FindById("inventory")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var carat = screen.Elements.Single(e => e.Id.Equals("CaratLabel", StringComparison.OrdinalIgnoreCase));
        var classLabel = screen.Elements.Single(e => e.Id.Equals("ClassLabel", StringComparison.OrdinalIgnoreCase));
        var toolIcon = screen.Elements.Single(e => e.Id.Equals("tool_icon", StringComparison.OrdinalIgnoreCase));

        // Vincular ClassLabel -> CaratLabel (esquina superior derecha = "1") y tool_icon -> ClassLabel
        classLabel.PinToSibling = carat.Id;
        classLabel.PinToSiblingCorner = "1";
        classLabel.PinCornerToSibling = "0";
        classLabel.PinToSiblingModifiedByUser = true;

        toolIcon.PinToSibling = classLabel.Id;
        toolIcon.PinToSiblingCorner = "1";
        toolIcon.PinCornerToSibling = "0";
        toolIcon.PinToSiblingModifiedByUser = true;

        hudService.ResolveLayoutForMode(screen, useMinmode: false);

        var expectedX = classLabel.CanvasX;
        var expectedY = classLabel.CanvasY;
        Assert.Equal(210.0, classLabel.CanvasWidth);
        Assert.Equal(25.0, classLabel.CanvasHeight);

        // Simular estado crudo/heredado f0 en TallRaw antes de desvincular para validar congelación segura
        classLabel.TallRaw = "f0";
        hudService.DetachPinToSiblingPreservingBounds(
            screen,
            classLabel,
            useMinmode: false,
            liveX: expectedX,
            liveY: expectedY,
            liveWidth: 210.0,
            liveHeight: 25.0);

        Assert.Null(classLabel.PinToSibling);
        Assert.Equal("210", classLabel.WideRaw);
        Assert.Equal("25", classLabel.TallRaw);
        Assert.False(HudAnchorCalculator.IsFullFillSize(classLabel.TallRaw));
        Assert.Equal(210.0, classLabel.CanvasWidth);
        Assert.Equal(25.0, classLabel.CanvasHeight);
        Assert.Equal(expectedX, classLabel.CanvasX);
        Assert.Equal(expectedY, classLabel.CanvasY);

        // El hermano tool_icon que seguía apuntando a ClassLabel conserva su alineación contra 210x25
        Assert.Equal(expectedX + 210.0 + 10.0, toolIcon.CanvasX);
        Assert.Equal(expectedY + 10.0, toolIcon.CanvasY);

        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);
        var savedClassLabel = vdfParser.Parse(await File.ReadAllTextAsync(resPath))
            .FirstRootBlock!.FindBlock("ClassLabel")!;
        Assert.Null(savedClassLabel.GetPropertyValue("pin_to_sibling"));
        Assert.Equal("210", savedClassLabel.GetPropertyValue("wide"));
        Assert.Equal("25", savedClassLabel.GetPropertyValue("tall"));
    }
}

