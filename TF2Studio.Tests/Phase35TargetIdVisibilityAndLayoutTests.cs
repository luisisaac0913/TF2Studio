using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase35TargetIdVisibilityAndLayoutTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase35TargetIdVisibilityAndLayoutTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase35TargetIdTests_{Guid.NewGuid():N}");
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
            var candidate = Path.Combine(current.FullName, "Templates", "DefaultTF2", relativePath);
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{relativePath}' en Templates/DefaultTF2.");
    }

    private StudioProject CreateProjectWithTargetIdTemplates()
    {
        var projectDir = Path.Combine(_tempRoot, $"Hud_{Guid.NewGuid():N}");
        Directory.CreateDirectory(projectDir);

        foreach (var rel in new[] { "resource/ui/targetid.res", "scripts/hudlayout.res" })
        {
            var src = ResolveTemplateFile(rel.Replace('/', Path.DirectorySeparatorChar));
            var dst = Path.Combine(projectDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(src, dst, overwrite: true);
        }

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "TargetIdVerifyHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateServices(out VdfParser parser, out VguiLayoutResolver layoutResolver)
    {
        parser = new VdfParser();
        layoutResolver = new VguiLayoutResolver();
        var screenParser = new HudScreenParser(parser, layoutResolver);
        return new HudScreenService(parser, new VdfSerializer(), screenParser);
    }

    [Fact]
    public async Task EditingTargetId_KeepsFactoryHiddenControlsEnabled_AndExpandsCMainTargetIdToAvoidClipping()
    {
        var project = CreateProjectWithTargetIdTemplates();
        var service = CreateServices(out var parser, out var resolver);
        var spec = HudScreenCatalog.FindById("target_id")!;

        var loadResult = await service.LoadScreenAsync(project, spec);
        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;

        var mainContainer = doc.HudLayoutContainer!;
        Assert.Equal("CMainTargetID", mainContainer.Id);

        // Mover TargetNameLabel hacia arriba/izquierda y TargetDataLabel hacia abajo fuera del 252x35 original
        var nameLabel = doc.Elements.Single(e => string.Equals(e.Id, "TargetNameLabel", StringComparison.OrdinalIgnoreCase));
        nameLabel.CanvasX -= 20;
        nameLabel.CanvasY -= 22;
        nameLabel.XPosRaw = resolver.ToVguiCoordinate(nameLabel.CanvasX - mainContainer.CanvasX, mainContainer.CanvasWidth, nameLabel.CanvasWidth, nameLabel.XPosRaw);
        nameLabel.YPosRaw = resolver.ToVguiCoordinate(nameLabel.CanvasY - mainContainer.CanvasY, mainContainer.CanvasHeight, nameLabel.CanvasHeight, nameLabel.YPosRaw);
        nameLabel.BoundsModifiedByUser = true;

        var dataLabel = doc.Elements.Single(e => string.Equals(e.Id, "TargetDataLabel", StringComparison.OrdinalIgnoreCase));
        dataLabel.CanvasY += 28;
        dataLabel.YPosRaw = resolver.ToVguiCoordinate(dataLabel.CanvasY - mainContainer.CanvasY, mainContainer.CanvasHeight, dataLabel.CanvasHeight, dataLabel.YPosRaw);
        dataLabel.BoundsModifiedByUser = true;

        // Ocultar explícitamente solo TargetIDBG_Spec_Red; el resto de controles con visible "0" de fábrica siguen intactos
        var specRed = doc.Elements.Single(e => string.Equals(e.Id, "TargetIDBG_Spec_Red", StringComparison.OrdinalIgnoreCase));
        specRed.Visible = false;
        specRed.IsHiddenByUser = true;

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var savedTargetDoc = parser.Parse(await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "resource", "ui", "targetid.res")));
        var savedTargetRoot = savedTargetDoc.FirstRootBlock!;

        var savedLayoutDoc = parser.Parse(await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "scripts", "hudlayout.res")));
        var savedLayoutRoot = savedLayoutDoc.FirstRootBlock!;

        // 1. CMainTargetID conserva estado habilitado, alpha 255, visible "0" de fábrica y tamaño expandido válido
        var mainBlock = savedLayoutRoot.FindBlock("CMainTargetID")!;
        Assert.Equal("0", mainBlock.GetPropertyValue("visible"));
        Assert.Equal("1", mainBlock.GetPropertyValue("enabled"));
        Assert.Equal("255", mainBlock.GetPropertyValue("alpha"));
        Assert.Null(mainBlock.FindProperty("tf2studio_hidden"));

        var mainRect = resolver.ResolveElement(
            mainBlock.GetPropertyValue("xpos"),
            mainBlock.GetPropertyValue("ypos"),
            mainBlock.GetPropertyValue("wide"),
            mainBlock.GetPropertyValue("tall"));
        Assert.True(mainRect.Width is >= 252 and < 500, $"CMainTargetID.wide inesperado: {mainRect.Width}");
        Assert.True(mainRect.Height >= 60, $"CMainTargetID.tall debería haberse expandido para evitar recorte, fue {mainRect.Height}");

        // Conservar CSpectatorTargetID y CSecondaryTargetID sin pérdida
        Assert.NotNull(savedLayoutRoot.FindBlock("CSpectatorTargetID"));
        Assert.NotNull(savedLayoutRoot.FindBlock("CSecondaryTargetID"));

        // 2. Controles nativos con visible "0" NO ocultados por el usuario NO reciben enabled/alpha/wide/tall 0 ni xpos 9999
        foreach (var stockZeroId in new[] { "TargetIDBG_Spec_Blue", "AmmoIcon", "KillStreakIcon" })
        {
            var block = savedTargetRoot.FindBlock(stockZeroId)!;
            Assert.Equal("0", block.GetPropertyValue("visible"));
            Assert.Equal("1", block.GetPropertyValue("enabled"));
            Assert.NotEqual("9999", block.GetPropertyValue("xpos"));
            Assert.NotEqual("0", block.GetPropertyValue("wide"));
            Assert.NotEqual("0", block.GetPropertyValue("tall"));
            Assert.NotEqual("0", block.GetPropertyValue("alpha"));
            Assert.Null(block.FindProperty("tf2studio_hidden"));
        }

        // Control explícitamente ocultado por el usuario sí se marca como oculto
        var savedSpecRed = savedTargetRoot.FindBlock("TargetIDBG_Spec_Red")!;
        Assert.Equal("1", savedSpecRed.GetPropertyValue("tf2studio_hidden"));
        Assert.Equal("0", savedSpecRed.GetPropertyValue("enabled"));

        // 3. Todos los hijos clave quedan dentro de [0..wide, 0..tall] sin recortarse fuera de CMainTargetID
        foreach (var childId in new[] { "TargetIDBG", "TargetNameLabel", "TargetDataLabel", "MoveableSubPanel", "KillStreakIcon" })
        {
            var block = savedTargetRoot.FindBlock(childId)!;
            var localX = resolver.ResolveCoordinate(block.GetPropertyValue("xpos"), mainRect.Width, 32);
            var localY = resolver.ResolveCoordinate(block.GetPropertyValue("ypos"), mainRect.Height, 15);
            var childH = resolver.ResolveSize(block.GetPropertyValue("tall"), mainRect.Height, 15);
            Assert.True(localX >= -0.01, $"{childId}.xpos local negativo ({localX}) fuera de CMainTargetID");
            Assert.True(localY >= -0.01, $"{childId}.ypos local negativo ({localY}) fuera de CMainTargetID");
            Assert.True(localY + childH <= mainRect.Height + 0.5, $"{childId} se recorta debajo de CMainTargetID ({localY + childH} > {mainRect.Height})");
        }
    }

    [Fact]
    public async Task ReSavingShiftedTargetIdLayout_RebasesClippedChildrenBackInsideCMainTargetId()
    {
        var project = CreateProjectWithTargetIdTemplates();
        var service = CreateServices(out var parser, out var resolver);

        // Simular el estado roto tipo 'lolo': hijos con coordenadas negativas / fuera del contenedor 340x58
        var targetIdPath = Path.Combine(project.RootDirectory, "resource", "ui", "targetid.res");
        var layoutPath = Path.Combine(project.RootDirectory, "scripts", "hudlayout.res");

        var brokenLayout = parser.Parse(await File.ReadAllTextAsync(layoutPath));
        var cMain = brokenLayout.FirstRootBlock!.FindBlock("CMainTargetID")!;
        cMain.SetProperty("xpos", "c-81");
        cMain.SetProperty("ypos", "326");
        cMain.SetProperty("wide", "340");
        cMain.SetProperty("tall", "58");
        await File.WriteAllTextAsync(layoutPath, new VdfSerializer().Serialize(brokenLayout));

        var brokenTarget = parser.Parse(await File.ReadAllTextAsync(targetIdPath));
        brokenTarget.FirstRootBlock!.FindBlock("TargetIDBG")!.SetProperty("xpos", "-39");
        brokenTarget.FirstRootBlock!.FindBlock("TargetIDBG")!.SetProperty("ypos", "-59");
        brokenTarget.FirstRootBlock!.FindBlock("TargetNameLabel")!.SetProperty("xpos", "-132");
        brokenTarget.FirstRootBlock!.FindBlock("TargetNameLabel")!.SetProperty("ypos", "-83");
        brokenTarget.FirstRootBlock!.FindBlock("TargetDataLabel")!.SetProperty("xpos", "2");
        brokenTarget.FirstRootBlock!.FindBlock("TargetDataLabel")!.SetProperty("ypos", "67");
        brokenTarget.FirstRootBlock!.FindBlock("TargetDataLabel")!.SetProperty("tall", "32");
        await File.WriteAllTextAsync(targetIdPath, new VdfSerializer().Serialize(brokenTarget));

        var loadResult = await service.LoadScreenAsync(project, HudScreenCatalog.FindById("target_id")!);
        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;

        // Editar ligeramente cualquier control y guardar: debe sanear CMainTargetID y rebasar los hijos dentro
        var targetBg = doc.Elements.Single(e => string.Equals(e.Id, "TargetIDBG", StringComparison.OrdinalIgnoreCase));
        targetBg.CanvasX += 1;
        targetBg.BoundsModifiedByUser = true;

        var saveResult = await service.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var repairedLayout = parser.Parse(await File.ReadAllTextAsync(layoutPath));
        var repairedMain = repairedLayout.FirstRootBlock!.FindBlock("CMainTargetID")!;
        Assert.Equal("1", repairedMain.GetPropertyValue("enabled"));
        Assert.Equal("255", repairedMain.GetPropertyValue("alpha"));
        var mainRect = resolver.ResolveElement(
            repairedMain.GetPropertyValue("xpos"),
            repairedMain.GetPropertyValue("ypos"),
            repairedMain.GetPropertyValue("wide"),
            repairedMain.GetPropertyValue("tall"));

        var repairedTarget = parser.Parse(await File.ReadAllTextAsync(targetIdPath));
        foreach (var id in new[] { "TargetIDBG", "TargetNameLabel", "TargetDataLabel" })
        {
            var blk = repairedTarget.FirstRootBlock!.FindBlock(id)!;
            var lx = resolver.ResolveCoordinate(blk.GetPropertyValue("xpos"), mainRect.Width, 32);
            var ly = resolver.ResolveCoordinate(blk.GetPropertyValue("ypos"), mainRect.Height, 15);
            var lh = resolver.ResolveSize(blk.GetPropertyValue("tall"), mainRect.Height, 15);
            Assert.True(lx >= -0.01, $"{id}.xpos siguió negativo ({lx})");
            Assert.True(ly >= -0.01, $"{id}.ypos siguió negativo ({ly})");
            Assert.True(ly + lh <= mainRect.Height + 0.5, $"{id} siguió fuera de altura ({ly + lh} > {mainRect.Height})");
        }
    }

    [Fact]
    public async Task TargetIdPreview_AutoShowsHealthAndKillstreak_ResolvesTeamBorder_AndShrinksBloatedContainer()
    {
        var project = CreateProjectWithTargetIdTemplates();
        Directory.CreateDirectory(Path.Combine(project.RootDirectory, "resource"));
        File.Copy(
            ResolveTemplateFile(Path.Combine("resource", "clientscheme.res")),
            Path.Combine(project.RootDirectory, "resource", "clientscheme.res"),
            overwrite: true);

        var service = CreateServices(out var parser, out var resolver);
        var layoutPath = Path.Combine(project.RootDirectory, "scripts", "hudlayout.res");

        // Simular CMainTargetID inflado como en lolo (662x183)
        var bloatedLayout = parser.Parse(await File.ReadAllTextAsync(layoutPath));
        var cMain = bloatedLayout.FirstRootBlock!.FindBlock("CMainTargetID")!;
        cMain.SetProperty("xpos", "c-235");
        cMain.SetProperty("ypos", "162");
        cMain.SetProperty("wide", "662");
        cMain.SetProperty("tall", "183");
        await File.WriteAllTextAsync(layoutPath, new VdfSerializer().Serialize(bloatedLayout));

        var loadResult = await service.LoadScreenAsync(project, HudScreenCatalog.FindById("target_id")!);
        Assert.True(loadResult.IsSuccess);
        var doc = loadResult.Value!;

        // 1. Auto-preview activa SpectatorGUIHealth y KillStreakIcon, manteniendo TargetIDBG_Spec_* contextuales
        var health = doc.Elements.Single(e => string.Equals(e.Id, "SpectatorGUIHealth", StringComparison.OrdinalIgnoreCase));
        var streak = doc.Elements.Single(e => string.Equals(e.Id, "KillStreakIcon", StringComparison.OrdinalIgnoreCase));
        var specBlue = doc.Elements.Single(e => string.Equals(e.Id, "TargetIDBG_Spec_Blue", StringComparison.OrdinalIgnoreCase));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, health));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, streak));
        Assert.True(HudPreviewVisibilityPolicy.IsContextualOverlay(specBlue));

        // 2. Borde real TFFatLineBorderBlueBG / TFFatLineBorderRedBG en ClientScheme.res
        var schemeService = new TF2Studio.HUD.Scheme.ClientSchemeService();
        var schemeDoc = (await service.LoadClientSchemeAsync(project)).Value!;
        var blueBorder = schemeService.ResolveBorderPreview(schemeDoc, "TFFatLineBorderBlueBG");
        var redBorder = schemeService.ResolveBorderPreview(schemeDoc, "TFFatLineBorderRedBG");
        Assert.True(blueBorder.HasBorder && blueBorder.IsScalableImage);
        Assert.Contains("color_panel_blu", blueBorder.ImageName, StringComparison.OrdinalIgnoreCase);
        Assert.True(redBorder.HasBorder && redBorder.IsScalableImage);
        Assert.Contains("color_panel_red", redBorder.ImageName, StringComparison.OrdinalIgnoreCase);

        // 3. Guardar re-compacta CMainTargetID por debajo de 400 px en lugar de conservar 662 px inflados
        var targetBg = doc.Elements.Single(e => string.Equals(e.Id, "TargetIDBG", StringComparison.OrdinalIgnoreCase));
        targetBg.CanvasX += 1;
        targetBg.BoundsModifiedByUser = true;
        Assert.True((await service.SaveScreenAsync(doc)).IsSuccess);

        var compactLayout = parser.Parse(await File.ReadAllTextAsync(layoutPath));
        var compactMain = compactLayout.FirstRootBlock!.FindBlock("CMainTargetID")!;
        var compactRect = resolver.ResolveElement(
            compactMain.GetPropertyValue("xpos"),
            compactMain.GetPropertyValue("ypos"),
            compactMain.GetPropertyValue("wide"),
            compactMain.GetPropertyValue("tall"));
        Assert.True(compactRect.Width is >= 252 and < 400, $"CMainTargetID debería contraerse desde 662 px, fue {compactRect.Width}");
    }
}

