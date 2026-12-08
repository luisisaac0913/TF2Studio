using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase32CustomFontsTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase32CustomFontsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase32FontsTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private const string SampleClientScheme = """
        Scheme
        {
        	// Comentario preservado
        	Fonts
        	{
        		"Default"
        		{
        			"1"
        			{
        				"name"		"Verdana"
        				"tall"		"16"
        				"weight"	"500"
        			}
        		}
        		"HudFontMediumBold"
        		{
        			"1"
        			{
        				"name"		"TF2 Build"
        				"tall"		"24"
        				"weight"	"700"
        				"antialias"	"1"
        			}
        		}
        	}
        	CustomFontFiles
        	{
        		"1" "resource/tf.ttf"
        		"6"
        		{
        			"font" "resource/TF2Build.ttf"
        			"name" "TF2 Build"
        		}
        		"17" "resource/linux_fonts/FiraSans-Regular.ttf"
        	}
        }
        """;

    [Fact]
    public void ImportCustomFont_RegistersLosslesslyInCustomFontFiles_AndAvoidsDuplicates()
    {
        var projectDir = Path.Combine(_tempRoot, "CustomHud");
        Directory.CreateDirectory(projectDir);

        var externalFontDir = Path.Combine(_tempRoot, "ExternalFonts");
        Directory.CreateDirectory(externalFontDir);
        var sourceTtf = Path.Combine(externalFontDir, "Montserrat SemiBold!.ttf");
        File.WriteAllBytes(sourceTtf, [0x00, 0x01, 0x00, 0x00, 0x41, 0x42, 0x43]);

        var parser = new VdfParser();
        var schemeDoc = parser.Parse(SampleClientScheme);
        var service = new ClientSchemeService();

        // Inicialmente sin fuentes personalizadas del proyecto (excluye TF2 nativas)
        Assert.Empty(service.GetProjectCustomFonts(projectDir, schemeDoc));

        var firstImport = service.ImportCustomFont(
            projectDir,
            sourceTtf,
            schemeDoc,
            _ => "Montserrat");

        Assert.True(firstImport.IsSuccess);
        Assert.NotNull(firstImport.Value);
        Assert.False(firstImport.Value!.WasAlreadyRegistered);
        Assert.Equal("Montserrat", firstImport.Value.CustomFont.FamilyName);
        Assert.Equal("resource/fonts/Montserrat_SemiBold.ttf", firstImport.Value.CustomFont.RelativeFontPath);
        Assert.True(File.Exists(Path.Combine(projectDir, "resource", "fonts", "Montserrat_SemiBold.ttf")));

        var secondImport = service.ImportCustomFont(
            projectDir,
            sourceTtf,
            schemeDoc,
            _ => "Montserrat");

        Assert.True(secondImport.IsSuccess);
        Assert.True(secondImport.Value!.WasAlreadyRegistered);
        Assert.Single(Directory.GetFiles(Path.Combine(projectDir, "resource", "fonts")));

        var serialized = new VdfSerializer().Serialize(schemeDoc);
        Assert.Contains("// Comentario preservado", serialized);
        Assert.Contains("\"18\"", serialized);
        Assert.Contains("resource/fonts/Montserrat_SemiBold.ttf", serialized);
        Assert.Contains("\"Montserrat\"", serialized);

        var customBlock = schemeDoc.FirstRootBlock!.FindBlock("CustomFontFiles")!;
        var registeredBlock = Assert.Single(customBlock.Blocks, b => b.GetPropertyValue("font") == "resource/fonts/Montserrat_SemiBold.ttf");
        Assert.Equal("Montserrat", registeredBlock.GetPropertyValue("name"));
    }

    [Fact]
    public void EnsureCustomSchemeFontStyle_AndApplyGlobalSettings_CreateAndReuseFontEntries()
    {
        var schemeDoc = new VdfParser().Parse(SampleClientScheme);
        var service = new ClientSchemeService();
        service.RegisterCustomFontFile(schemeDoc, "resource/fonts/Gobold_Regular.otf", "Gobold");

        var firstStyle = service.EnsureCustomSchemeFontStyle(schemeDoc, "Gobold", "HudFontMediumBold");
        Assert.Equal("TF2StudioCustom_Gobold_24", firstStyle);

        var reusedStyle = service.EnsureCustomSchemeFontStyle(schemeDoc, "Gobold", "HudFontMediumBold");
        Assert.Equal(firstStyle, reusedStyle);

        var fontsBlock = schemeDoc.FirstRootBlock!.FindBlock("Fonts")!;
        Assert.Single(fontsBlock.Blocks, b => b.Key == "TF2StudioCustom_Gobold_24");

        var meta = service.ResolveFontMetadata(schemeDoc, firstStyle);
        Assert.Equal("Gobold", meta.FamilyName);
        Assert.Equal(24, meta.ApproximatePixelSize);

        var weight = fontsBlock.FindBlock(firstStyle)!.FindBlock("1")!.GetPropertyValue("weight");
        Assert.Equal("700", weight);

        service.ApplyGlobalSettings(schemeDoc, "255 255 255 255", "Gobold");
        Assert.NotNull(fontsBlock.FindBlock("TF2StudioCustom_Gobold_16"));
        Assert.Equal("Gobold", fontsBlock.FindBlock("Default")!.FindBlock("1")!.GetPropertyValue("name"));
    }

    [Theory]
    [InlineData(FontPickerTargetMode.SchemeStyleKey)]
    [InlineData(FontPickerTargetMode.FontFamilyName)]
    public void CustomFontSelectorState_PlacesPersonalizadaFirst_AndTogglesSecondaryVisibility(FontPickerTargetMode mode)
    {
        var projectDir = Path.Combine(_tempRoot, $"SelectorHud_{mode}");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "fonts"));
        var otfPath = Path.Combine(projectDir, "resource", "fonts", "CustomFont.otf");
        File.WriteAllBytes(otfPath, [0x4F, 0x54, 0x54, 0x4F, 0x01, 0x02]);

        var schemeDoc = new VdfParser().Parse(SampleClientScheme);
        var service = new ClientSchemeService();
        service.RegisterCustomFontFile(schemeDoc, "resource/fonts/CustomFont.otf", "Custom Display");

        var currentUnderlying = mode == FontPickerTargetMode.SchemeStyleKey ? "HudFontMediumBold" : "Verdana";
        var schemeModifiedCount = 0;

        var selector = new CustomFontSelectorState(
            mode,
            service,
            () => schemeDoc,
            () => currentUnderlying,
            val => currentUnderlying = val,
            modified =>
            {
                if (modified)
                {
                    schemeModifiedCount++;
                }
            });

        selector.LoadOptions(projectDir, schemeDoc, _ => "Custom Display");
        selector.SyncFromUnderlying(currentUnderlying, schemeDoc);

        // "Personalizada" siempre primero, antes de opciones TF2
        Assert.Equal("Personalizada", selector.PrimaryOptions[0]);
        Assert.False(selector.IsCustomSectionVisible);

        // Seleccionar "Personalizada" muestra el bloque secundario sin corromper la fuente real
        selector.PrimaryText = "Personalizada";
        Assert.True(selector.IsCustomSectionVisible);
        Assert.NotEqual("Personalizada", currentUnderlying);

        // Elegir una fuente personalizada desde el combo secundario crea/aplica estilo o familia real
        var customFont = Assert.Single(selector.CustomFonts);
        selector.SelectedCustomFont = customFont;

        if (mode == FontPickerTargetMode.SchemeStyleKey)
        {
            Assert.Equal("TF2StudioCustom_Custom_Display_24", currentUnderlying);
            Assert.Equal(1, schemeModifiedCount);
        }
        else
        {
            Assert.Equal("Custom Display", currentUnderlying);
        }

        // Resincronizar cuando el elemento/estilo ya usa fuente personalizada mantiene visible el selector
        selector.SyncFromUnderlying(currentUnderlying, schemeDoc);
        Assert.True(selector.IsCustomSectionVisible);
        Assert.Equal("Personalizada", selector.PrimaryText);
        Assert.Equal("Custom Display", selector.SelectedCustomFont?.FamilyName);

        // Cambiar a una opción estándar de TF2 oculta nuevamente el bloque secundario
        var tf2Preset = selector.PrimaryOptions[1];
        selector.PrimaryText = tf2Preset;
        Assert.False(selector.IsCustomSectionVisible);
        Assert.Equal(tf2Preset, currentUnderlying);
    }

    [Fact]
    public async Task ExportAndInstallHud_CopiesResourceFontsCompletely()
    {
        var projectDir = Path.Combine(_tempRoot, "ExportHudProj");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "fonts"));
        await File.WriteAllTextAsync(Path.Combine(projectDir, "info.vdf"), "\"ExportHudProj\"\n{\n\t\"ui_version\" \"3\"\n}\n");
        await File.WriteAllTextAsync(Path.Combine(projectDir, "resource", "clientscheme.res"), SampleClientScheme);
        await File.WriteAllBytesAsync(Path.Combine(projectDir, "resource", "fonts", "brand_font.ttf"), [0x00, 0x01, 0x00, 0x00, 0x10]);
        await File.WriteAllBytesAsync(Path.Combine(projectDir, "resource", "fonts", "brand_bold.otf"), [0x4F, 0x54, 0x54, 0x4F, 0x20]);

        var project = new StudioProject
        {
            Name = "ExportHudProj",
            RootDirectory = projectDir,
            Type = ProjectType.Hud
        };

        var vdfParser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        var hudScreenService = new HudScreenService(vdfParser, new VdfSerializer(), new HudScreenParser(vdfParser, resolver));
        var exportParent = Path.Combine(_tempRoot, "ExportTarget");
        var exportResult = await hudScreenService.ExportHudAsync(project, exportParent);

        Assert.True(exportResult.IsSuccess);
        Assert.True(File.Exists(Path.Combine(exportParent, "ExportHudProj", "resource", "fonts", "brand_font.ttf")));
        Assert.True(File.Exists(Path.Combine(exportParent, "ExportHudProj", "resource", "fonts", "brand_bold.otf")));

        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        var installResult = await hudScreenService.InstallToCustomAsync(project, customDir);

        Assert.True(installResult.IsSuccess);
        Assert.True(File.Exists(Path.Combine(customDir, "ExportHudProj", "resource", "fonts", "brand_font.ttf")));
        Assert.True(File.Exists(Path.Combine(customDir, "ExportHudProj", "resource", "fonts", "brand_bold.otf")));
    }

    [Fact]
    public void AllFourFontEditors_WireCustomFontSectionControlAndPrimaryOptions()
    {
        var repoRoot = FindRepoRoot();
        string[] editorViews =
        [
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "ElementDetailWindow.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "GlobalSettingsWindow.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "ClientSchemeEditorWindow.xaml")
        ];

        foreach (var path in editorViews)
        {
            var xaml = File.ReadAllText(path);
            Assert.Contains("CustomFontSectionControl", xaml);
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                $"{Path.GetFileName(path)} debe conservar UTF-8 con BOM.");
        }

        var controlXaml = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "Controls", "CustomFontSectionControl.xaml"));
        Assert.Contains("Cargar fuente (.ttf / .otf)...", controlXaml);
        Assert.Contains("CustomFontsEmptyHint", controlXaml);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TF2Studio.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("No se encontró TF2Studio.slnx.");
    }
}

