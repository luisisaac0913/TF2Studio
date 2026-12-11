using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase43NestedDragAndMatchmakingGuidesTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase43NestedDragAndMatchmakingGuidesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase43Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveTemplateDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            var candidate = Path.Combine(dir.FullName, "Templates", "DefaultTF2");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("No se encontró Templates/DefaultTF2.");
    }

    private StudioProject CreateProjectWithFiles(params string[] relativePaths)
    {
        var projectDir = Path.Combine(_tempRoot, $"Hud_{Guid.NewGuid():N}");
        Directory.CreateDirectory(projectDir);

        var templateRoot = ResolveTemplateDirectory();
        foreach (var rel in relativePaths)
        {
            var src = Path.Combine(templateRoot, rel.Replace('/', Path.DirectorySeparatorChar));
            var dst = Path.Combine(projectDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(src, dst, overwrite: true);
        }

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "Phase43TestHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateScreenService(out VdfParser parser, out VguiLayoutResolver resolver)
    {
        parser = new VdfParser();
        resolver = new VguiLayoutResolver();
        var screenParser = new HudScreenParser(parser, resolver);
        return new HudScreenService(parser, new VdfSerializer(), screenParser);
    }

    [Fact]
    public async Task NestedChild_DragAndCoordinateConversion_OverlaysAndPersistsWithoutParentOffsetDrift()
    {
        var project = CreateProjectWithFiles("resource/ui/mainmenuoverride.res");
        var screenService = CreateScreenService(out var parser, out var resolver);
        var mainMenuSpec = HudScreenCatalog.FindById("main_menu")!;
        var doc = (await screenService.LoadScreenAsync(project, mainMenuSpec)).Value!;

        var vrButton = doc.Elements.First(e => string.Equals(e.Id, "VRModeButton", StringComparison.OrdinalIgnoreCase));
        var subButton = vrButton.NestedChildren.First(c => string.Equals(c.Id, "SubButton", StringComparison.OrdinalIgnoreCase));
        var subImage = subButton.NestedChildren.First(c => string.Equals(c.Id, "SubImage", StringComparison.OrdinalIgnoreCase));

        var initialVrX = vrButton.CanvasX;
        var initialVrY = vrButton.CanvasY;
        Assert.Equal(initialVrX, subImage.ParentOffsetX, 1);
        Assert.Equal(initialVrY, subImage.ParentOffsetY, 1);
        Assert.Equal(initialVrX + 6.0, subImage.CanvasX, 1);
        Assert.Equal(initialVrY + 6.0, subImage.CanvasY, 1);

        // Simular arrastre / edición en lienzo desplazando local (6, 6) -> (18, 8)
        subImage.CanvasX = subImage.ParentOffsetX + 18.0;
        subImage.CanvasY = subImage.ParentOffsetY + 8.0;
        subImage.XPosRaw = resolver.ToVguiCoordinate(
            subImage.CanvasX - subImage.ParentOffsetX,
            subImage.ParentContainerWidth ?? vrButton.CanvasWidth,
            subImage.CanvasWidth,
            subImage.XPosRaw,
            autoAnchorByZone: false,
            isHorizontal: true,
            allowRelativeTokens: false);
        subImage.YPosRaw = resolver.ToVguiCoordinate(
            subImage.CanvasY - subImage.ParentOffsetY,
            subImage.ParentContainerHeight ?? vrButton.CanvasHeight,
            subImage.CanvasHeight,
            subImage.YPosRaw,
            autoAnchorByZone: false,
            isHorizontal: false,
            allowRelativeTokens: false);
        subImage.BoundsModifiedByUser = true;

        // El overlay absoluto y SubElements de nivel 2 deben reflejar (parentX + 18, parentY + 8) sin irse a x=0
        var abs = HudOverlayGeometry.ResolveAbsoluteBounds(subImage);
        Assert.Equal(initialVrX + 18.0, abs.X, 1);
        Assert.Equal(initialVrY + 8.0, abs.Y, 1);

        HudScreenParser.PopulateSubElements(resolver, vrButton, vrButton.SourceBlock!, vrButton.CanvasWidth, vrButton.CanvasHeight);
        var renderedSubImage = vrButton.SubElements.First(s => string.Equals(s.Id, "SubImage", StringComparison.OrdinalIgnoreCase));
        Assert.Equal(18.0, renderedSubImage.X, 1);
        Assert.Equal(8.0, renderedSubImage.Y, 1);

        Assert.True((await screenService.SaveScreenAsync(doc)).IsSuccess);
        var savedVdf = parser.Parse(await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "resource", "ui", "mainmenuoverride.res")));
        var savedVr = savedVdf.FirstRootBlock!.FindBlock("VRModeButton")!;
        var savedSubImg = savedVr.FindBlock("SubButton")!.FindBlock("SubImage")!;
        Assert.Equal("18", savedSubImg.GetPropertyValue("xpos"));
        Assert.Equal("8", savedSubImg.GetPropertyValue("ypos"));
        Assert.Equal("c-285", savedVr.GetPropertyValue("xpos"));
        Assert.Equal("379", savedVr.GetPropertyValue("ypos"));
    }

    [Fact]
    public async Task BuildMainMenuGhostOutlines_ReturnsVisibleMenuControls_ExcludingRootAndFullscreenBackground()
    {
        var project = CreateProjectWithFiles("resource/ui/mainmenuoverride.res");
        var screenService = CreateScreenService(out _, out _);
        var mainMenuSpec = HudScreenCatalog.FindById("main_menu")!;
        var mainMenuDoc = (await screenService.LoadScreenAsync(project, mainMenuSpec)).Value!;
        screenService.ResolveLayoutForMode(mainMenuDoc, useMinmode: false);

        var outlines = HudOverlayGeometry.BuildMainMenuGhostOutlines(mainMenuDoc, 854, 480);
        Assert.NotEmpty(outlines);
        Assert.DoesNotContain(outlines, o => string.Equals(o.Id, "MainMenuOverride", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(outlines, o => string.Equals(o.Id, "Background", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(outlines, o => string.Equals(o.Id, "FriendsContainer", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task MatchmakingDashboard_DynamicControls_AreUnlocked_SyncNoticesExist_AndPersistWithTopBarBlockMove()
    {
        var project = CreateProjectWithFiles("resource/ui/matchmakingdashboard.res", "resource/ui/mainmenuoverride.res");
        var screenService = CreateScreenService(out var parser, out var resolver);
        var modeSpec = HudScreenCatalog.FindById("mode_selector")!;
        var dashDoc = (await screenService.LoadScreenAsync(project, modeSpec)).Value!;

        var topBar = dashDoc.Elements.Single(e => string.Equals(e.Id, "TopBar", StringComparison.OrdinalIgnoreCase));
        var queue = dashDoc.Elements.Single(e => string.Equals(e.Id, "QueueContainer", StringComparison.OrdinalIgnoreCase));
        var party0 = dashDoc.Elements.Single(e => string.Equals(e.Id, "PartySlot0", StringComparison.OrdinalIgnoreCase));
        var disconnect = dashDoc.Elements.Single(e => string.Equals(e.Id, "DisconnectButton", StringComparison.OrdinalIgnoreCase));
        var resume = dashDoc.Elements.Single(e => string.Equals(e.Id, "ResumeButton", StringComparison.OrdinalIgnoreCase));

        foreach (var el in new[] { queue, party0, disconnect, resume })
        {
            Assert.False(el.IsPositionLocked);
            Assert.False(string.IsNullOrWhiteSpace(MatchmakingTopBarSync.GetSyncNotice(el)));
        }

        // Editar posiciones locales en QueueContainer, PartySlot0, DisconnectButton y ResumeButton
        queue.XPosRaw = "120";
        queue.YPosRaw = "4";
        queue.BoundsModifiedByUser = true;
        party0.XPosRaw = "56";
        party0.BoundsModifiedByUser = true;
        disconnect.XPosRaw = "rs1-16";
        disconnect.WideRaw = "125";
        disconnect.BoundsModifiedByUser = true;
        resume.XPosRaw = "42";
        resume.BoundsModifiedByUser = true;

        // Mover bloque TopBar/FindAGameButton abajo a Y=160 y verificar sincronía coherente
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(dashDoc, resolver, targetX: 200, targetY: 160));
        Assert.Equal(160, topBar.CanvasY, 1);
        Assert.Equal(164, queue.CanvasY, 1);
        Assert.Equal(topBar.CanvasX + 56, party0.CanvasX, 1);
        Assert.Equal(topBar.CanvasX + 42, resume.CanvasX, 1);

        Assert.True((await screenService.SaveScreenAsync(dashDoc)).IsSuccess);
        var savedVdf = parser.Parse(await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "resource", "ui", "matchmakingdashboard.res")));
        var savedRoot = savedVdf.FirstRootBlock!;
        var savedTopBar = savedRoot.FindBlock("TopBar")!;
        Assert.Equal("-1", savedRoot.FindBlock("MMDashboard")!.GetPropertyValue("zpos"));
        Assert.Equal("160", savedRoot.FindBlock("MMDashboard")!.GetPropertyValue("ypos"));
        Assert.Equal("120", savedTopBar.FindBlock("QueueContainer")!.GetPropertyValue("xpos"));
        Assert.Equal("4", savedTopBar.FindBlock("QueueContainer")!.GetPropertyValue("ypos"));
        Assert.Equal("56", savedTopBar.FindBlock("PartySlot0")!.GetPropertyValue("xpos"));
        Assert.Equal("125", savedTopBar.FindBlock("DisconnectButton")!.GetPropertyValue("wide"));
        Assert.Equal("42", savedTopBar.FindBlock("ResumeButton")!.GetPropertyValue("xpos"));
    }
}

