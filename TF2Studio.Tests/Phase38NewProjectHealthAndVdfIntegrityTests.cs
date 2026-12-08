using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase38NewProjectHealthAndVdfIntegrityTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase38NewProjectHealthAndVdfIntegrityTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase38Tests_{Guid.NewGuid():N}");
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

    private StudioProject CreateFullTemplateProject(string name = "PPRRVerifyHud")
    {
        var projectDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(projectDir);

        var files = new[]
        {
            "info.vdf",
            "resource/clientscheme.res",
            "scripts/hudlayout.res",
            "resource/ui/hudplayerhealth.res",
            "resource/ui/hudammoweapons.res",
            "resource/ui/mainmenuoverride.res",
            "resource/ui/matchmakingdashboard.res"
        };

        foreach (var rel in files)
        {
            var normalizedRel = rel.Replace('/', Path.DirectorySeparatorChar);
            var src = ResolveTemplateFile(normalizedRel);
            var dst = Path.Combine(projectDir, normalizedRel);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.Copy(src, dst, overwrite: true);
        }

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, $"{name}.tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    [Fact]
    public async Task NewProject_EndToEndEditAndInstall_WritesValidVdf_AndKeepsBoundedHealthAmmoChildrenVisibleInTf2()
    {
        var project = CreateFullTemplateProject("PPRRVerify");
        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var resolver = new VguiLayoutResolver();
        var screenParser = new HudScreenParser(vdfParser, resolver);
        var screenService = new HudScreenService(vdfParser, vdfSerializer, screenParser);
        var schemeService = new ClientSchemeService();
        var crosshairService = new HudCrosshairService(vdfParser, vdfSerializer, schemeService);

        // 1. Registrar fuente personalizada y aplicar ajustes globales + crosshair + borde
        var customTtfPath = Path.Combine(project.RootDirectory, "resource", "fonts", "CustomPixel.ttf");
        Directory.CreateDirectory(Path.GetDirectoryName(customTtfPath)!);
        await File.WriteAllBytesAsync(customTtfPath, [0x00, 0x01, 0x00, 0x00]);

        var schemeResult = await screenService.LoadClientSchemeAsync(project);
        Assert.True(schemeResult.IsSuccess);
        var schemeDoc = schemeResult.Value!;

        var reg = schemeService.RegisterCustomFontFile(schemeDoc, "resource/fonts/CustomPixel.ttf", "CustomPixel");
        Assert.Equal("18", reg.AssignedKey);
        schemeService.ApplyGlobalSettings(schemeDoc, "255 255 255 255", "CustomPixel");
        schemeService.UpdateBorder(schemeDoc, "TFFatLineBorder", new SchemeBorderUpdateRequest(
            SchemeBorderStyleKind.SolidOrRounded,
            RoundedCorners: true,
            FillOrTintColorRaw: "38 35 34 220",
            OutlineColorRaw: string.Empty,
            Thickness: 0,
            InsetRaw: "0 0 0 0",
            ImageName: string.Empty,
            SrcCornerSize: 23,
            DrawCornerSize: 5));

        var saveScheme = await screenService.SaveClientSchemeAsync(project, schemeDoc);
        Assert.True(saveScheme.IsSuccess);

        var applyCrosshair = await crosshairService.ApplyAsync(project, new CrosshairSettings
        {
            UseHudCrosshair = true,
            CrosshairGlyph = "+",
            FontName = "HudFontMediumBold",
            Size = 28,
            ColorRgba = "0 255 128 255",
            OpacityPercent = 100
        });
        Assert.True(applyCrosshair.IsSuccess);

        // 2. Cargar hudplayerhealth.res y hudammoweapons.res, simular arrastre hacia bordes y presencia previa de tokens c-/r
        var healthSpec = HudScreenCatalog.FindById("health")!;
        var healthLoad = await screenService.LoadScreenAsync(project, healthSpec);
        Assert.True(healthLoad.IsSuccess);
        var healthDoc = healthLoad.Value!;

        var ammoSpec = HudScreenCatalog.FindById("ammo")!;
        var ammoLoad = await screenService.LoadScreenAsync(project, ammoSpec);
        Assert.True(ammoLoad.IsSuccess);
        var ammoDoc = ammoLoad.Value!;
        var ammoContainer = ammoDoc.HudLayoutContainer!;
        var ammoClip = ammoDoc.Elements.Single(e => string.Equals(e.Id, "AmmoInClip", StringComparison.OrdinalIgnoreCase));
        Assert.False(HudAnchorCalculator.CanChildUseRelativeAnchors(ammoClip, resolver.CanvasWidth, resolver.CanvasHeight));
        ammoClip.CanvasX = ammoContainer.CanvasX + 20;
        ammoClip.CanvasY = ammoContainer.CanvasY + 12;
        ammoClip.XPosRaw = "c-10";
        ammoClip.YPosRaw = "r20";
        ammoClip.BoundsModifiedByUser = true;
        Assert.True((await screenService.SaveScreenAsync(ammoDoc)).IsSuccess);

        var healthContainer = healthDoc.Elements.Single(e => string.Equals(e.Id, "HudPlayerHealth", StringComparison.OrdinalIgnoreCase));
        var healthValue = healthDoc.Elements.Single(e => string.Equals(e.Id, "PlayerStatusHealthValue", StringComparison.OrdinalIgnoreCase));

        // Simular que ToVguiCoordinate intenta autoAnchorByZone sobre un hijo sin proportionaltoparent
        Assert.False(HudAnchorCalculator.CanChildUseRelativeAnchors(healthValue, resolver.CanvasWidth, resolver.CanvasHeight));
        healthValue.CanvasX = healthContainer.CanvasX + 120;
        healthValue.CanvasY = healthContainer.CanvasY + 95;
        healthValue.XPosRaw = "r138"; // token relativo inválido heredado/previo
        healthValue.YPosRaw = "r47";
        healthValue.BoundsModifiedByUser = true;

        var customHeart = new HudVisualElement
        {
            Id = "TF2Studio_ImagenPng_1",
            ControlName = "ImagePanel",
            FieldName = "TF2Studio_ImagenPng_1",
            Kind = HudElementKind.Image,
            ParentContainerId = healthContainer.Id,
            ParentContainerElement = healthContainer,
            ParentOffsetX = healthContainer.CanvasX,
            ParentOffsetY = healthContainer.CanvasY,
            ParentContainerWidth = healthContainer.CanvasWidth,
            ParentContainerHeight = healthContainer.CanvasHeight,
            CanvasX = healthContainer.CanvasX + 95,
            CanvasY = healthContainer.CanvasY + 60,
            CanvasWidth = 66,
            CanvasHeight = 66,
            XPosRaw = resolver.ToVguiCoordinate(95, healthContainer.CanvasWidth, 66, null, autoAnchorByZone: true, isHorizontal: true, allowRelativeTokens: false),
            YPosRaw = resolver.ToVguiCoordinate(60, healthContainer.CanvasHeight, 66, null, autoAnchorByZone: true, isHorizontal: false, allowRelativeTokens: false),
            WideRaw = "66",
            TallRaw = "66",
            Visible = true,
            Enabled = true,
            ZPos = 20,
            Image = "replay/thumbnails/custom_heart",
            ScaleImage = true,
            Alpha = 255,
            IsAddedByEditor = true,
            BoundsModifiedByUser = true
        };
        healthDoc.Elements.Add(customHeart);

        var saveHealth = await screenService.SaveScreenAsync(healthDoc);
        Assert.True(saveHealth.IsSuccess);

        // 3. Instalar en carpeta tf/custom simulada
        var tfCustomRoot = Path.Combine(_tempRoot, "tf", "custom");
        var installResult = await screenService.InstallToCustomAsync(project, tfCustomRoot);
        Assert.True(installResult.IsSuccess);

        var installedRoot = Path.Combine(tfCustomRoot, "PPRRVerify");
        var filesToValidate = new[]
        {
            "info.vdf",
            Path.Combine("resource", "clientscheme.res"),
            Path.Combine("scripts", "hudlayout.res"),
            Path.Combine("resource", "ui", "hudplayerhealth.res"),
            Path.Combine("resource", "ui", "hudammoweapons.res")
        };

        foreach (var rel in filesToValidate)
        {
            var fullPath = Path.Combine(installedRoot, rel);
            Assert.True(File.Exists(fullPath), $"Falta archivo instalado: {rel}");
            var rawBytes = await File.ReadAllBytesAsync(fullPath);
            Assert.False(
                rawBytes.Length >= 3 && rawBytes[0] == 0xEF && rawBytes[1] == 0xBB && rawBytes[2] == 0xBF,
                $"{rel} no debe incluir BOM UTF-8.");

            var content = Encoding.UTF8.GetString(rawBytes);
            AssertStrictVdfSyntaxAndFormatting(content, rel);
        }

        // 4. Verificar contenido instalado en clientscheme.res y hudplayerhealth.res
        var installedScheme = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(installedRoot, "resource", "clientscheme.res")));
        var schemeFonts = installedScheme.FirstRootBlock!.FindBlock("Fonts")!;
        var bitmapSubBlocks = schemeFonts.Blocks
            .SelectMany(f => f.Blocks)
            .Where(sub => string.Equals(sub.GetPropertyValue("bitmap"), "1", StringComparison.Ordinal))
            .ToList();
        Assert.NotEmpty(bitmapSubBlocks);
        Assert.All(bitmapSubBlocks, sub => Assert.NotEqual("CustomPixel", sub.GetPropertyValue("name")));
        var crosshairFont = schemeFonts.FindBlock("TF2StudioCrosshairFont")!.FindBlock("1")!;
        Assert.Equal("Verdana", crosshairFont.GetPropertyValue("name"));
        var questMapHugeSub = schemeFonts.FindBlock("QuestMap_Huge")!.FindBlock("1")!;
        Assert.DoesNotContain(
            questMapHugeSub.Properties.Where(p => string.Equals(p.Key, "name", StringComparison.OrdinalIgnoreCase)),
            p => !string.Equals(p.Value, "CustomPixel", StringComparison.Ordinal));

        var installedHealth = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(installedRoot, "resource", "ui", "hudplayerhealth.res")));
        var healthRoot = installedHealth.FirstRootBlock!;
        var savedHealthVal = healthRoot.FindBlock("PlayerStatusHealthValue")!;
        Assert.False(HudAnchorCalculator.UsesRelativeVguiToken(savedHealthVal.GetPropertyValue("xpos")));
        Assert.False(HudAnchorCalculator.UsesRelativeVguiToken(savedHealthVal.GetPropertyValue("ypos")));
        Assert.Equal("120", savedHealthVal.GetPropertyValue("xpos"));
        Assert.Equal("95", savedHealthVal.GetPropertyValue("ypos"));

        var savedHeart = healthRoot.FindBlock("TF2Studio_ImagenPng_1")!;
        Assert.Equal("95", savedHeart.GetPropertyValue("xpos"));
        Assert.Equal("60", savedHeart.GetPropertyValue("ypos"));

        // Contenedor padre sigue conservando anclaje r en pantalla
        var savedParent = healthRoot.FindBlock("HudPlayerHealth")!;
        Assert.StartsWith("r", savedParent.GetPropertyValue("ypos")!, StringComparison.OrdinalIgnoreCase);

        // Hijo de HudWeaponAmmo saneado a coordenadas locales enteras
        var installedAmmo = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(installedRoot, "resource", "ui", "hudammoweapons.res")));
        var savedAmmoClip = installedAmmo.FirstRootBlock!.FindBlock("AmmoInClip")!;
        Assert.Equal("20", savedAmmoClip.GetPropertyValue("xpos"));
        Assert.Equal("12", savedAmmoClip.GetPropertyValue("ypos"));

        // Verificar que hijos CON proportionaltoparent siguen admitiendo anclajes relativos
        var propChild = new HudVisualElement
        {
            Id = "FindAGameButton",
            ParentContainerId = "TopBar",
            ParentOffsetX = 0,
            ParentOffsetY = 0,
            ParentContainerWidth = 854,
            ParentContainerHeight = 35,
            ProportionalToParent = true
        };
        Assert.True(HudAnchorCalculator.CanChildUseRelativeAnchors(propChild, 854, 480));
    }

    private static void AssertStrictVdfSyntaxAndFormatting(string content, string relativePath)
    {
        var depth = 0;
        var inQuotes = false;
        var line = 1;

        for (var i = 0; i < content.Length; i++)
        {
            var ch = content[i];
            if (ch == '\n')
            {
                line++;
                continue;
            }

            if (inQuotes)
            {
                if (ch == '\\' && i + 1 < content.Length)
                {
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inQuotes = false;
                }

                continue;
            }

            if (ch == '/' && i + 1 < content.Length && content[i + 1] == '/')
            {
                while (i < content.Length && content[i] != '\n')
                {
                    i++;
                }

                line++;
                continue;
            }

            if (ch == '"')
            {
                inQuotes = true;
                continue;
            }

            if (ch == '{')
            {
                depth++;
                // Verificar que no quede '{' pegado a una clave en la misma línea
                var j = i + 1;
                while (j < content.Length && (content[j] == ' ' || content[j] == '\t' || content[j] == '\r'))
                {
                    j++;
                }

                Assert.True(
                    j >= content.Length || content[j] == '\n' || (content[j] == '/' && j + 1 < content.Length && content[j + 1] == '/'),
                    $"{relativePath}:{line} tiene contenido en la misma línea después de '{{'.");
                continue;
            }

            if (ch == '}')
            {
                depth--;
                Assert.True(depth >= 0, $"{relativePath}:{line} tiene '}}' de cierre sin apertura.");
            }
        }

        Assert.False(inQuotes, $"{relativePath} tiene comillas sin cerrar.");
        Assert.Equal(0, depth);
    }
}
