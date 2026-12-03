using System.IO.Compression;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase65EditorPolishTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase65EditorPolishTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase65Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static (HudScreenService Service, HudScreenParser Parser, VguiLayoutResolver Resolver, VdfSerializer Serializer) CreateHudPipeline()
    {
        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var resolver = new VguiLayoutResolver();
        var screenParser = new HudScreenParser(vdfParser, resolver);
        var service = new HudScreenService(vdfParser, vdfSerializer, screenParser);
        return (service, screenParser, resolver, vdfSerializer);
    }

    private StudioProject CreateTempHudProject(string name)
    {
        var projectDir = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = name,
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, $"{name}.tf2studio.json")
        };
    }

    [Fact]
    public async Task MovingNativeCExImageButton_DoesNotInjectBlueBackgroundOrPanelControlName()
    {
        var project = CreateTempHudProject("MainMenuCleanHud");
        var resPath = Path.Combine(project.RootDirectory, "resource", "ui", "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "SettingsButton"
                {
                    "ControlName"    "CExImageButton"
                    "fieldName"      "SettingsButton"
                    "xpos"           "c-208"
                    "ypos"           "437"
                    "wide"           "25"
                    "tall"           "25"
                    "visible"        "1"
                    "enabled"        "1"
                    "border_default" "MainMenuSubButtonBorder"
                    "SubImage"
                    {
                        "ControlName" "ImagePanel"
                        "xpos"        "4"
                        "ypos"        "4"
                        "wide"        "17"
                        "tall"        "17"
                        "image"       "glyph_options"
                    }
                }
            }
            """);

        var (hudService, _, resolver, _) = CreateHudPipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;

        var loadResult = await hudService.LoadScreenAsync(project, def);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);

        var screen = loadResult.Value!;
        var button = Assert.Single(screen.Elements);
        Assert.Equal(HudElementKind.Control, button.Kind);
        Assert.False(button.BgColorModifiedByUser);
        Assert.Equal("Opciones", button.FriendlyName);
        Assert.Single(button.SubElements);
        Assert.Equal("MainMenuSubButtonBorder", button.BorderDefaultName);

        button.XPosRaw = resolver.ToVguiCoordinate(button.CanvasX + 20, 854, button.CanvasWidth, button.XPosRaw);
        button.YPosRaw = resolver.ToVguiCoordinate(button.CanvasY + 10, 480, button.CanvasHeight, button.YPosRaw);

        var saveResult = await hudService.SaveScreenAsync(screen);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var serialized = await File.ReadAllTextAsync(resPath);
        Assert.Contains("\"ControlName\"", serialized);
        Assert.Contains("\"CExImageButton\"", serialized);
        Assert.DoesNotContain("bgcolor_override", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("fillcolor", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("paintbackground", serialized, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("59 130 246", serialized, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ChainedPinToSiblingAndArithmeticExpressions_ResolveWithoutStacking()
    {
        var project = CreateTempHudProject("PinnedMenuHud");
        var resPath = Path.Combine(project.RootDirectory, "resource", "ui", "mainmenuoverride.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/MainMenuOverride.res"
            {
                "NewUserForumsButton"
                {
                    "ControlName"           "CExImageButton"
                    "fieldName"             "NewUserForumsButton"
                    "xpos"                  "c-208+273"
                    "ypos"                  "437"
                    "wide"                  "25"
                    "tall"                  "25"
                    "visible"               "1"
                }
                "AchievementsButton"
                {
                    "ControlName"           "CExImageButton"
                    "fieldName"             "AchievementsButton"
                    "xpos"                  "2"
                    "ypos"                  "0"
                    "wide"                  "25"
                    "tall"                  "25"
                    "visible"               "1"
                    "pin_to_sibling"        "NewUserForumsButton"
                    "pin_corner_to_sibling" "PIN_TOPLEFT"
                    "pin_to_sibling_corner" "PIN_TOPRIGHT"
                }
                "ReplayBrowserButton"
                {
                    "ControlName"           "CExImageButton"
                    "fieldName"             "ReplayBrowserButton"
                    "xpos"                  "2"
                    "ypos"                  "0"
                    "wide"                  "25"
                    "tall"                  "25"
                    "visible"               "1"
                    "pin_to_sibling"        "AchievementsButton"
                    "pin_corner_to_sibling" "PIN_TOPLEFT"
                    "pin_to_sibling_corner" "PIN_TOPRIGHT"
                }
            }
            """);

        var (hudService, _, _, _) = CreateHudPipeline();
        var def = HudScreenCatalog.FindById("main_menu")!;
        var loadResult = await hudService.LoadScreenAsync(project, def);
        Assert.True(loadResult.IsSuccess, loadResult.ErrorMessage);

        var elements = loadResult.Value!.Elements;
        var first = elements.Single(e => e.Id == "NewUserForumsButton");
        var second = elements.Single(e => e.Id == "AchievementsButton");
        var third = elements.Single(e => e.Id == "ReplayBrowserButton");

        Assert.Equal(492, first.CanvasX, 1);
        Assert.True(second.CanvasX > first.CanvasX + 20, $"Expected second ({second.CanvasX}) to be right of first ({first.CanvasX}).");
        Assert.True(third.CanvasX > second.CanvasX + 20, $"Expected third ({third.CanvasX}) to be right of second ({second.CanvasX}).");
    }

    [Fact]
    public async Task FriendlyNames_AndRemovingOrHidingElements_SyncCorrectlyToVdf()
    {
        Assert.Equal("Logo de TF2", HudControlDisplayNames.GetFriendlyName("TFLogoImage", "TFLogoImage"));
        Assert.Equal("Número de salud", HudControlDisplayNames.GetFriendlyName("PlayerStatusHealthValue", "PlayerStatusHealthValue"));

        var project = CreateTempHudProject("DeleteHideHud");
        var resPath = Path.Combine(project.RootDirectory, "resource", "ui", "hudobjectivetimepanel.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/HudObjectiveTimePanel.res"
            {
                "TimePanelValue"
                {
                    "ControlName" "CExLabel"
                    "fieldName"   "TimePanelValue"
                    "xpos"        "23"
                    "ypos"        "11"
                    "wide"        "45"
                    "tall"        "31"
                    "visible"     "1"
                }
            }
            """);

        var (hudService, _, _, _) = CreateHudPipeline();
        var def = HudScreenCatalog.FindById("match_timer")!;
        var screen = (await hudService.LoadScreenAsync(project, def)).Value!;

        var nativeEl = Assert.Single(screen.Elements);
        var addedEl = new HudVisualElement
        {
            Id = "TF2Studio_Text_1",
            ControlName = "Label",
            FieldName = "TF2Studio_Text_1",
            Kind = HudElementKind.Text,
            XPosRaw = "c-50",
            YPosRaw = "c-15",
            WideRaw = "100",
            TallRaw = "30",
            Visible = true,
            Enabled = true,
            ZPos = 20,
            LabelText = "Temp",
            IsAddedByEditor = true
        };

        screen.Elements.Add(addedEl);
        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);
        Assert.Contains("\"TF2Studio_Text_1\"", await File.ReadAllTextAsync(resPath));

        // Eliminar elemento añadido + ocultar elemento nativo (reversible)
        nativeEl.Visible = false;
        screen.Elements.Remove(addedEl);
        var addedNode = screen.RootBlock!.FindBlock(addedEl.Id);
        Assert.NotNull(addedNode);
        screen.RootBlock.Children.Remove(addedNode!);

        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);
        var updated = await File.ReadAllTextAsync(resPath);
        Assert.DoesNotContain("TF2Studio_Text_1", updated);
        Assert.Contains("\"visible\"", updated);
        Assert.Contains("\"0\"", updated);

        // Deshacer ocultado de elemento nativo
        nativeEl.Visible = true;
        Assert.True((await hudService.SaveScreenAsync(screen)).IsSuccess);
        var restored = await File.ReadAllTextAsync(resPath);
        Assert.Contains("\"1\"", restored);
    }

    [Fact]
    public async Task Borders_RemoveOriginal_AndCustomPngBorderGeneratesVtfAndClientSchemeEntry()
    {
        var project = CreateTempHudProject("BorderHud");
        var schemePath = Path.Combine(project.RootDirectory, "resource", "clientscheme.res");
        await File.WriteAllTextAsync(schemePath, """
            Scheme
            {
                Borders
                {
                    NoBorder
                    {
                        "inset" "0 0 0 0"
                    }
                }
            }
            """);

        var resPath = Path.Combine(project.RootDirectory, "resource", "ui", "hudplayerhealth.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/HudPlayerHealth.res"
            {
                "TestBtn"
                {
                    "ControlName"    "CExButton"
                    "fieldName"      "TestBtn"
                    "xpos"           "10"
                    "ypos"           "10"
                    "wide"           "80"
                    "tall"           "30"
                    "border_default" "MainMenuSubButtonBorder"
                    "paintborder"    "1"
                }
            }
            """);

        var pngSource = Path.Combine(_tempRoot, "frame_border.png");
        await File.WriteAllBytesAsync(pngSource, CreateMinimalValidPngBytes(4, 4, 255, 160, 0, 255));

        var (hudService, _, _, _) = CreateHudPipeline();

        var imported = await hudService.ImportMediaAssetAsync(project, pngSource);
        Assert.True(imported.IsSuccess, imported.ErrorMessage);

        var frameRel = imported.Value!.VguiImageValue.StartsWith("vgui/", StringComparison.OrdinalIgnoreCase)
            ? imported.Value.VguiImageValue[5..]
            : imported.Value.VguiImageValue;

        var schemeLoad = await hudService.LoadClientSchemeAsync(project);
        Assert.True(schemeLoad.IsSuccess, schemeLoad.ErrorMessage);
        var schemeDoc = schemeLoad.Value!;

        var schemeService = new ClientSchemeService();
        schemeService.ApplyCustomBorder(schemeDoc, "TF2StudioBorder_TestBtn", "255 160 0 255", 3, rounded: true, vguiBorderImage: frameRel);

        var saveScheme = await hudService.SaveClientSchemeAsync(project, schemeDoc);
        Assert.True(saveScheme.IsSuccess, saveScheme.ErrorMessage);

        var savedSchemeText = await File.ReadAllTextAsync(schemePath);
        Assert.Contains("TF2StudioBorder_TestBtn", savedSchemeText);
        Assert.Contains("scalable_image", savedSchemeText);
        Assert.Contains(frameRel, savedSchemeText);

        var vtfPath = Path.Combine(project.RootDirectory, "materials", "vgui", "replay", "thumbnails", "frame_border.vtf");
        var vmtPath = Path.Combine(project.RootDirectory, "materials", "vgui", "replay", "thumbnails", "frame_border.vmt");
        Assert.True(File.Exists(vtfPath));
        Assert.True(File.Exists(vmtPath));

        var def = HudScreenCatalog.FindById("health")!;
        var screenDoc = (await hudService.LoadScreenAsync(project, def)).Value!;
        var el = Assert.Single(screenDoc.Elements);
        el.BorderModifiedByUser = true;
        el.PaintBorder = false;
        el.BorderName = "NoBorder";
        el.BorderDefaultName = "NoBorder";
        el.BorderArmedName = "NoBorder";
        el.ZPos = 42;

        Assert.True((await hudService.SaveScreenAsync(screenDoc)).IsSuccess);
        var serializedScreen = await File.ReadAllTextAsync(resPath);
        Assert.Contains("paintborder", serializedScreen);
        Assert.Contains("\"NoBorder\"", serializedScreen);
        Assert.Contains("\"zpos\"", serializedScreen);
        Assert.Contains("\"42\"", serializedScreen);
    }

    private static byte[] CreateMinimalValidPngBytes(int width, int height, byte r, byte g, byte b, byte a)
    {
        using var ms = new MemoryStream();
        ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        using (var ihdr = new MemoryStream())
        {
            WriteBigEndian(ihdr, width);
            WriteBigEndian(ihdr, height);
            ihdr.WriteByte(8);
            ihdr.WriteByte(6);
            ihdr.WriteByte(0);
            ihdr.WriteByte(0);
            ihdr.WriteByte(0);
            WriteChunk(ms, "IHDR", ihdr.ToArray());
        }

        byte[] compressed;
        using (var raw = new MemoryStream())
        {
            for (var y = 0; y < height; y++)
            {
                raw.WriteByte(0);
                for (var x = 0; x < width; x++)
                {
                    raw.WriteByte(r);
                    raw.WriteByte(g);
                    raw.WriteByte(b);
                    raw.WriteByte(a);
                }
            }

            using var idat = new MemoryStream();
            using (var zlib = new ZLibStream(idat, CompressionLevel.Optimal, leaveOpen: true))
            {
                var buf = raw.ToArray();
                zlib.Write(buf, 0, buf.Length);
            }

            compressed = idat.ToArray();
        }

        WriteChunk(ms, "IDAT", compressed);
        WriteChunk(ms, "IEND", []);
        return ms.ToArray();
    }

    private static void WriteBigEndian(Stream stream, int value)
    {
        stream.WriteByte((byte)((value >> 24) & 0xFF));
        stream.WriteByte((byte)((value >> 16) & 0xFF));
        stream.WriteByte((byte)((value >> 8) & 0xFF));
        stream.WriteByte((byte)(value & 0xFF));
    }

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        WriteBigEndian(stream, data.Length);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes, 0, 4);
        stream.Write(data, 0, data.Length);
        var crc = ComputeCrc32(typeBytes, data);
        WriteBigEndian(stream, unchecked((int)crc));
    }

    private static uint ComputeCrc32(byte[] typeBytes, byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in typeBytes.Concat(data))
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return crc ^ 0xFFFFFFFFu;
    }
}
