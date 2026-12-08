using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase34SchemeBordersTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase34SchemeBordersTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase34Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveRepoFile(params string[] segments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{Path.Combine(segments)}' en el repositorio.");
    }

    private StudioProject CreateProjectWithFiles(params (string RelPath, string Content)[] files)
    {
        var projectDir = Path.Combine(_tempRoot, $"Hud_{Guid.NewGuid():N}");
        Directory.CreateDirectory(projectDir);

        foreach (var (rel, content) in files)
        {
            var dst = Path.Combine(projectDir, rel.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            File.WriteAllText(dst, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        }

        return new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "Phase34Hud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json"),
            CopiedFromDefaultTemplate = true
        };
    }

    private static HudScreenService CreateServices(out VdfParser parser, out ClientSchemeService schemeService)
    {
        parser = new VdfParser();
        var serializer = new VdfSerializer();
        var screenParser = new HudScreenParser(parser, new VguiLayoutResolver());
        schemeService = new ClientSchemeService();
        return new HudScreenService(parser, serializer, screenParser);
    }

    [Fact]
    public async Task LoadClientScheme_ReadsModularBaseBordersAndResolvesSymbolicColors()
    {
        var screenService = CreateServices(out _, out var schemeService);
        var project = CreateProjectWithFiles(
            ("resource/clientscheme.res", """
                #base "clientscheme_colors.res"
                #base "clientscheme_borders.res"
                """),
            ("resource/clientscheme_colors.res", """
                Scheme
                {
                    Colors
                    {
                        "ModularAccent" "120 200 255 255"
                        "ModularDark"   "20 22 28 240"
                    }
                }
                """),
            ("resource/clientscheme_borders.res", """
                Scheme
                {
                    Borders
                    {
                        "RankBorder"
                        {
                            "bordertype"        "scalable_image"
                            "backgroundtype"    "2"
                            "image"             "White"
                            "color"             "ModularDark"
                            "src_corner_height" "23"
                            "src_corner_width"  "23"
                            "draw_corner_height" "8"
                            "draw_corner_width" "8"
                            "inset"             "2 2 2 2"
                        }
                        "CustomThinLine"
                        {
                            "inset" "0 0 0 0"
                            "Left"
                            {
                                "1" { "color" "ModularAccent" "offset" "0 0" }
                            }
                            "Right"
                            {
                                "1" { "color" "ModularAccent" "offset" "0 0" }
                            }
                            "Top"
                            {
                                "1" { "color" "ModularAccent" "offset" "0 0" }
                            }
                            "Bottom"
                            {
                                "1" { "color" "ModularAccent" "offset" "0 0" }
                            }
                        }
                    }
                }
                """));

        var loaded = await screenService.LoadClientSchemeAsync(project);
        Assert.True(loaded.IsSuccess);
        var doc = loaded.Value!;

        var borders = schemeService.ListBorders(doc);
        Assert.Contains(borders, b => b.Name == "RankBorder" && b.StyleKind == SchemeBorderStyleKind.ScalableImage && b.ImageName == "White");
        Assert.Contains(borders, b => b.Name == "CustomThinLine" && b.StyleKind == SchemeBorderStyleKind.LineSides);

        var rankPreview = schemeService.ResolveBorderPreview(doc, "RankBorder");
        Assert.True(rankPreview.HasBorder);
        Assert.False(rankPreview.IsScalableImage); // "White" se resuelve como relleno tintado directo
        Assert.Null(rankPreview.ImageName);
        Assert.Equal(0, rankPreview.Thickness);
        Assert.NotNull(rankPreview.BackgroundColor);
        Assert.Equal(new HudColor(20, 22, 28, 240), rankPreview.BackgroundColor!.Value);
        Assert.Equal(23, rankPreview.SrcCornerWidth);
        Assert.Equal(8, rankPreview.DrawCornerWidth);

        var linePreview = schemeService.ResolveBorderPreview(doc, "CustomThinLine");
        Assert.True(linePreview.HasBorder);
        Assert.Equal(new HudColor(120, 200, 255, 255), linePreview.BorderColor);
        Assert.Equal(1, linePreview.Thickness);
    }

    [Fact]
    public async Task UpdateBorder_PreservesBaseDirectivesAndCommentsLosslessly()
    {
        var screenService = CreateServices(out _, out var schemeService);
        var project = CreateProjectWithFiles(
            ("resource/clientscheme.res", """
                // Comentario superior del usuario
                #base "clientscheme_borders.res"

                Scheme
                {
                    Colors
                    {
                        "PanelBgTint" "40 44 52 220"
                    }
                    // Comentario junto a Borders
                    Borders
                    {
                        "KeepMeBorder"
                        {
                            "backgroundtype" "0"
                            "color" "10 20 30 255"
                        }
                    }
                }
                """),
            ("resource/clientscheme_borders.res", """
                Scheme
                {
                    Borders
                    {
                        "BasePanelBorder"
                        {
                            "backgroundtype" "0"
                            "color" "15 15 15 200"
                        }
                    }
                }
                """));

        var loaded = await screenService.LoadClientSchemeAsync(project);
        Assert.True(loaded.IsSuccess);
        var doc = loaded.Value!;

        var created = schemeService.CreateOrDuplicateBorder(doc, "StudioRoundedCard", "BasePanelBorder");
        Assert.True(created.IsSuccess);

        var updated = schemeService.UpdateBorder(doc, "StudioRoundedCard", new SchemeBorderUpdateRequest(
            StyleKind: SchemeBorderStyleKind.SolidOrRounded,
            RoundedCorners: true,
            FillOrTintColorRaw: "PanelBgTint",
            OutlineColorRaw: null,
            Thickness: 0,
            InsetRaw: "4 4 4 4",
            ImageName: null));
        Assert.True(updated);

        var saved = await screenService.SaveClientSchemeAsync(project, doc);
        Assert.True(saved.IsSuccess);

        var savedText = File.ReadAllText(Path.Combine(project.RootDirectory, "resource", "clientscheme.res"));
        Assert.Contains("#base \"clientscheme_borders.res\"", savedText);
        Assert.Contains("// Comentario superior del usuario", savedText);
        Assert.Contains("// Comentario junto a Borders", savedText);
        Assert.Contains("\"KeepMeBorder\"", savedText);
        Assert.Contains("\"StudioRoundedCard\"", savedText);
        Assert.Contains("\"backgroundtype\"", savedText);

        var reloaded = await screenService.LoadClientSchemeAsync(project);
        Assert.True(reloaded.IsSuccess);
        var preview = schemeService.ResolveBorderPreview(reloaded.Value!, "StudioRoundedCard");
        Assert.True(preview.HasBorder);
        Assert.True(preview.IsRounded);
        Assert.Equal(new HudColor(40, 44, 52, 220), preview.BackgroundColor);
    }

    [Fact]
    public async Task CreateOrDuplicateBorder_SupportsLineSidesAndScalableImageAndAutoSuffixesCollisions()
    {
        var screenService = CreateServices(out _, out var schemeService);
        var defaultScheme = File.ReadAllText(ResolveRepoFile("Templates", "DefaultTF2", "resource", "clientscheme.res"));
        var project = CreateProjectWithFiles(("resource/clientscheme.res", defaultScheme));

        var loaded = await screenService.LoadClientSchemeAsync(project);
        Assert.True(loaded.IsSuccess);
        var doc = loaded.Value!;

        var blank = schemeService.CreateOrDuplicateBorder(doc);
        Assert.True(blank.IsSuccess);
        Assert.Equal("TF2StudioBorder_1", blank.Value!.Name);

        var dup = schemeService.CreateOrDuplicateBorder(doc, "FatCopy", "TFFatLineBorder");
        Assert.True(dup.IsSuccess);
        Assert.Equal(SchemeBorderStyleKind.ScalableImage, dup.Value!.StyleKind);

        var dupCollision = schemeService.CreateOrDuplicateBorder(doc, "FatCopy");
        Assert.True(dupCollision.IsSuccess);
        Assert.Equal("FatCopy_2", dupCollision.Value!.Name);

        var lineUpdate = schemeService.UpdateBorder(doc, "TF2StudioBorder_1", new SchemeBorderUpdateRequest(
            StyleKind: SchemeBorderStyleKind.LineSides,
            RoundedCorners: false,
            FillOrTintColorRaw: "20 20 25 180",
            OutlineColorRaw: "255 180 60 255",
            Thickness: 3,
            InsetRaw: "1 1 1 1",
            ImageName: null));
        Assert.True(lineUpdate);

        var linePreview = schemeService.ResolveBorderPreview(doc, "TF2StudioBorder_1");
        Assert.True(linePreview.HasBorder);
        Assert.Equal(new HudColor(255, 180, 60, 255), linePreview.BorderColor);
        Assert.Equal(new HudColor(20, 20, 25, 180), linePreview.BackgroundColor);
        Assert.Equal(3, linePreview.Thickness);

        var imgUpdate = schemeService.UpdateBorder(doc, "FatCopy", new SchemeBorderUpdateRequest(
            StyleKind: SchemeBorderStyleKind.ScalableImage,
            RoundedCorners: true,
            FillOrTintColorRaw: "200 120 80 255",
            OutlineColorRaw: null,
            Thickness: 0,
            InsetRaw: "0 0 0 0",
            ImageName: "tf2studio/rounded_box",
            SrcCornerSize: 16,
            DrawCornerSize: 6));
        Assert.True(imgUpdate);

        var imgPreview = schemeService.ResolveBorderPreview(doc, "FatCopy");
        Assert.True(imgPreview.IsScalableImage);
        Assert.Equal("tf2studio/rounded_box", imgPreview.ImageName);
        Assert.Equal("200 120 80 255", imgPreview.ImageDrawColorRaw);
        Assert.Equal(16, imgPreview.SrcCornerWidth);
        Assert.Equal(6, imgPreview.DrawCornerWidth);
    }

    [Fact]
    public async Task HudScreenSave_PersistsAssignedSchemeBorderAndButtonBorders()
    {
        var screenService = CreateServices(out _, out _);
        var defaultMainMenu = File.ReadAllText(ResolveRepoFile("Templates", "DefaultTF2", "resource", "ui", "mainmenuoverride.res"));
        var project = CreateProjectWithFiles(("resource/ui/mainmenuoverride.res", defaultMainMenu));

        var mainMenuSpec = TF2Studio.HUD.Screens.HudScreenCatalog.All.First(s => s.Id == "main_menu");
        var loaded = await screenService.LoadScreenAsync(project, mainMenuSpec);
        Assert.True(loaded.IsSuccess);
        var doc = loaded.Value!;

        var settingsBtn = doc.Elements.FirstOrDefault(e =>
            e.Id.Contains("Settings", StringComparison.OrdinalIgnoreCase) &&
            e.GetCapabilities().SupportsButtonStates)
            ?? doc.Elements.First(e => e.GetCapabilities().SupportsButtonStates);

        settingsBtn.BorderName = "TFFatLineBorderOpaque";
        settingsBtn.BorderDefaultName = "TFThinLineBorder";
        settingsBtn.BorderArmedName = "TFFatLineBorder";
        settingsBtn.PaintBorder = true;
        settingsBtn.BorderModifiedByUser = true;
        settingsBtn.ButtonStatesModifiedByUser = true;

        var saveResult = await screenService.SaveScreenAsync(doc);
        Assert.True(saveResult.IsSuccess);

        var reloaded = await screenService.LoadScreenAsync(project, mainMenuSpec);
        Assert.True(reloaded.IsSuccess);
        var reloadedBtn = reloaded.Value!.Elements.First(e => string.Equals(e.Id, settingsBtn.Id, StringComparison.OrdinalIgnoreCase));
        Assert.Equal("TFFatLineBorderOpaque", reloadedBtn.BorderName);
        Assert.Equal("TFThinLineBorder", reloadedBtn.BorderDefaultName);
        Assert.Equal("TFFatLineBorder", reloadedBtn.BorderArmedName);
        Assert.True(reloadedBtn.PaintBorder);
    }

    [Fact]
    public void Phase3EditedXamlFiles_HaveUtf8Bom()
    {
        var files = new[]
        {
            ResolveRepoFile("TF2Studio.App", "Views", "ClientSchemeEditorWindow.xaml"),
            ResolveRepoFile("TF2Studio.App", "Views", "HudWorkspaceView.xaml"),
            ResolveRepoFile("TF2Studio.App", "Views", "ElementDetailWindow.xaml")
        };

        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 3, $"{Path.GetFileName(path)} demasiado corto.");
            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);
        }
    }
}
