using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase36PngAlphaCrosshairAndFontSizeTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase36PngAlphaCrosshairAndFontSizeTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase36Tests_{Guid.NewGuid():N}");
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

    [Fact]
    public async Task TransparentPngVariants_PreserveAlphaZero_HaveEightBitAlphaFlag_AndDisableImagePanelBackground()
    {
        // 1. PNG RGBA con esquina transparente (alpha = 0) y centro rojo opaco -> BGRA8888 (fmt=12) + EIGHTBITALPHA
        var rgbaPng = BuildMixedRgbaPng(4, 4);
        var vtfRgba = VtfGenerator.CreateVtfFromPngBytes(rgbaPng);
        var flags = BinaryPrimitives.ReadUInt32LittleEndian(vtfRgba.AsSpan(20, 4));
        var fmt = BinaryPrimitives.ReadUInt32LittleEndian(vtfRgba.AsSpan(52, 4));
        Assert.Equal(VtfGenerator.ImageFormatBgra8888, fmt);
        Assert.NotEqual(0u, flags & VtfGenerator.FlagEightBitAlpha);
        Assert.Equal((byte)0, vtfRgba[VtfGenerator.VtfHeaderSize + 3]); // píxel (0,0) alpha=0
        var centerOffset = VtfGenerator.VtfHeaderSize + (1 * 4 + 1) * 4;
        Assert.Equal((byte)255, vtfRgba[centerOffset + 3]); // centro opaco
        Assert.True(vtfRgba[centerOffset + 2] > 150 && vtfRgba[centerOffset + 1] < 80 && vtfRgba[centerOffset] < 80);

        var decodedRgba = VtfDecoder.Decode(vtfRgba);
        Assert.Equal((byte)0, decodedRgba.Pixels[3]);
        Assert.Equal((byte)255, decodedRgba.Pixels[(1 * 4 + 1) * 4 + 3]);
        Assert.True(decodedRgba.Pixels[(1 * 4 + 1) * 4] > 150);

        // 2. PNG RGB (colorType=2) + chunk tRNS transparente (clave negra 0,0,0 -> alpha=0)
        var rgbTrnsPng = BuildRgb24WithTrnsPng(4, 4, transparentR: 0, transparentG: 0, transparentB: 0);
        var vtfRgbTrns = VtfGenerator.CreateVtfFromPngBytes(rgbTrnsPng);
        var flagsTrns = BinaryPrimitives.ReadUInt32LittleEndian(vtfRgbTrns.AsSpan(20, 4));
        Assert.Equal(VtfGenerator.ImageFormatBgra8888, BinaryPrimitives.ReadUInt32LittleEndian(vtfRgbTrns.AsSpan(52, 4)));
        Assert.NotEqual(0u, flagsTrns & VtfGenerator.FlagEightBitAlpha);
        Assert.Equal((byte)0, vtfRgbTrns[VtfGenerator.VtfHeaderSize + 3]); // (0,0) transparente por tRNS
        Assert.Equal((byte)255, vtfRgbTrns[VtfGenerator.VtfHeaderSize + (1 * 4 + 1) * 4 + 3]); // (1,1) opaco

        // 3. VMT incluye $translucent, $vertexalpha, $vertexcolor, $ignorez y $nolod
        var vmt = VtfGenerator.BuildVmtContent("vgui/replay/thumbnails/heart");
        Assert.Contains("\"$translucent\"\t\t\"1\"", vmt);
        Assert.Contains("\"$vertexalpha\"\t\t\"1\"", vmt);
        Assert.Contains("\"$vertexcolor\"\t\t\"1\"", vmt);
        Assert.Contains("\"$ignorez\"\t\t\"1\"", vmt);
        Assert.Contains("\"$nolod\"\t\t\"1\"", vmt);

        // 4. Asignar PNG transparente a PlayerStatusHealthImage en hudplayerhealth.res no debe forzar paintbackground "0" (oculta ImagePanel en TF2)
        var projectDir = Path.Combine(_tempRoot, "AlphaHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "scripts", "hudlayout.res"), Path.Combine(projectDir, "scripts", "hudlayout.res"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "resource", "ui", "hudplayerhealth.res"), Path.Combine(projectDir, "resource", "ui", "hudplayerhealth.res"));

        var parser = new VdfParser();
        var serializer = new VdfSerializer();
        var screenService = new HudScreenService(parser, serializer, new HudScreenParser(parser, new VguiLayoutResolver()));
        var project = new StudioProject { Name = "AlphaHud", RootDirectory = projectDir, ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json") };

        var loaded = await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("health")!);
        Assert.True(loaded.IsSuccess);
        var healthImg = loaded.Value!.Elements.Single(e => string.Equals(e.Id, "PlayerStatusHealthImage", StringComparison.OrdinalIgnoreCase));
        healthImg.Image = "replay/thumbnails/heart";
        healthImg.ImageModifiedByUser = true;
        healthImg.ScaleImage = true;

        var save = await screenService.SaveScreenAsync(loaded.Value);
        Assert.True(save.IsSuccess);

        var savedHealth = parser.Parse(await File.ReadAllTextAsync(Path.Combine(projectDir, "resource", "ui", "hudplayerhealth.res")));
        var imgBlock = savedHealth.FirstRootBlock!.FindBlock("PlayerStatusHealthImage")!;
        Assert.NotEqual("0", imgBlock.GetPropertyValue("paintbackground"));
        Assert.Equal("1", imgBlock.GetPropertyValue("scaleImage"));
    }

    [Fact]
    public async Task HudCrosshairService_WritesCenteredHudLayoutCoords_AndRegistersCrosshairFontInClientScheme()
    {
        var projectDir = Path.Combine(_tempRoot, "CrosshairSchemeHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));
        Directory.CreateDirectory(Path.Combine(projectDir, "resource"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "scripts", "hudlayout.res"), Path.Combine(projectDir, "scripts", "hudlayout.res"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "resource", "clientscheme.res"), Path.Combine(projectDir, "resource", "clientscheme.res"));

        var parser = new VdfParser();
        var serializer = new VdfSerializer();
        var schemeService = new ClientSchemeService();
        var service = new HudCrosshairService(parser, serializer, schemeService);

        var project = new StudioProject
        {
            Name = "CrosshairSchemeHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json")
        };

        var settings = new CrosshairSettings
        {
            UseHudCrosshair = true,
            CrosshairGlyph = "⊕",
            FontName = "HudFontBig",
            Size = 28,
            ColorRgba = "0 255 180 255",
            OpacityPercent = 100
        };

        var res = await service.ApplyAsync(project, settings);
        Assert.True(res.IsSuccess, res.ErrorMessage);

        var layout = parser.Parse(await File.ReadAllTextAsync(Path.Combine(projectDir, "scripts", "hudlayout.res")));
        var xhairBlock = layout.FirstRootBlock!.FindBlock(HudCrosshairService.HudLayoutBlockName)!;
        Assert.Equal("1", xhairBlock.GetPropertyValue("visible"));
        Assert.Equal("1", xhairBlock.GetPropertyValue("enabled"));
        Assert.Equal("c-30", xhairBlock.GetPropertyValue("xpos"));
        Assert.Equal("c-30", xhairBlock.GetPropertyValue("ypos"));
        Assert.Equal("60", xhairBlock.GetPropertyValue("wide"));
        Assert.Equal("60", xhairBlock.GetPropertyValue("tall"));
        Assert.Equal("10", xhairBlock.GetPropertyValue("zpos"));
        Assert.Equal("center", xhairBlock.GetPropertyValue("textAlignment"));
        Assert.Null(xhairBlock.FindProperty("proportionaltoparent"));
        Assert.Equal(ClientSchemeService.CrosshairSchemeFontKey, xhairBlock.GetPropertyValue("font"));
        Assert.Equal("0 255 180 255", xhairBlock.GetPropertyValue("fgcolor_override"));
        Assert.Equal("0", xhairBlock.GetPropertyValue("paintbackground"));

        var scheme = parser.Parse(await File.ReadAllTextAsync(Path.Combine(projectDir, "resource", "clientscheme.res")));
        var fonts = scheme.FirstRootBlock!.FindBlock("Fonts")!;
        var crosshairFont = fonts.FindBlock(ClientSchemeService.CrosshairSchemeFontKey)!;
        var entry1 = crosshairFont.FindBlock("1")!;
        Assert.Equal("28", entry1.GetPropertyValue("tall"));
        Assert.Equal("Segoe UI Symbol", entry1.GetPropertyValue("name"));

        // Si HudFontMediumBold usa una fuente personalizada sin '+' (como Minecrafter Alt), la mira debe caer a Verdana/Segoe UI Symbol
        var customFontsBlock = scheme.FirstRootBlock!.FindBlock("CustomFontFiles")!;
        var cfEntry = new VdfBlockNode("99");
        cfEntry.SetProperty("font", "resource/fonts/CustomNoPlus.ttf");
        cfEntry.SetProperty("name", "CustomNoPlus");
        customFontsBlock.AddBlock(cfEntry);
        var fontsDir = Path.Combine(projectDir, "resource", "fonts");
        Directory.CreateDirectory(fontsDir);
        await File.WriteAllBytesAsync(Path.Combine(fontsDir, "CustomNoPlus.ttf"), BuildMinimalTtfOnlyLetters());

        var hudMed = fonts.FindBlock("HudFontMediumBold")!;
        hudMed.FindBlock("1")!.SetProperty("name", "CustomNoPlus");
        await File.WriteAllTextAsync(Path.Combine(projectDir, "resource", "clientscheme.res"), serializer.Serialize(scheme));

        var plusSettings = new CrosshairSettings
        {
            UseHudCrosshair = true,
            CrosshairGlyph = "+",
            FontName = "HudFontMediumBold",
            Size = 24,
            ColorRgba = "0 255 128 255",
            OpacityPercent = 100
        };
        Assert.True((await service.ApplyAsync(project, plusSettings)).IsSuccess);

        var updatedScheme = parser.Parse(await File.ReadAllTextAsync(Path.Combine(projectDir, "resource", "clientscheme.res")));
        var fallbackName = updatedScheme.FirstRootBlock!.FindBlock("Fonts")!
            .FindBlock(ClientSchemeService.CrosshairSchemeFontKey)!
            .FindBlock("1")!
            .GetPropertyValue("name");
        Assert.Equal("Verdana", fallbackName);
    }

    private static byte[] BuildMinimalTtfOnlyLetters()
    {
        // Tabla sfnt mínima con cmap formato 4 mapeando únicamente 'A'..'Z' (sin '+')
        using var ms = new MemoryStream();
        using var bw = new BinaryWriter(ms);

        void WriteU16(ushort v)
        {
            Span<byte> b = stackalloc byte[2];
            BinaryPrimitives.WriteUInt16BigEndian(b, v);
            bw.Write(b);
        }

        void WriteU32(uint v)
        {
            Span<byte> b = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(b, v);
            bw.Write(b);
        }

        // cmap subtable fmt 4 (2 segmentos: 'A'..'Z' y 0xFFFF)
        using var cmapMs = new MemoryStream();
        using var cmapBw = new BinaryWriter(cmapMs);
        void CmapU16(ushort v) { Span<byte> b = stackalloc byte[2]; BinaryPrimitives.WriteUInt16BigEndian(b, v); cmapBw.Write(b); }
        void CmapU32(uint v) { Span<byte> b = stackalloc byte[4]; BinaryPrimitives.WriteUInt32BigEndian(b, v); cmapBw.Write(b); }

        CmapU16(0); // version
        CmapU16(1); // numSubtables
        CmapU16(3); // platform Windows
        CmapU16(1); // encoding Unicode BMP
        CmapU32(12); // offset

        const ushort segCountX2 = 4; // 2 segmentos * 2
        CmapU16(4); // format 4
        CmapU16(32); // length
        CmapU16(0); // language
        CmapU16(segCountX2);
        CmapU16(4); // searchRange
        CmapU16(1); // entrySelector
        CmapU16(0); // rangeShift
        CmapU16('Z'); CmapU16(0xFFFF); // endCode
        CmapU16(0); // reservedPad
        CmapU16('A'); CmapU16(0xFFFF); // startCode
        CmapU16(unchecked((ushort)(-64))); CmapU16(1); // idDelta -> 'A' maps to glyph 1
        CmapU16(0); CmapU16(0); // idRangeOffset

        var cmapBytes = cmapMs.ToArray();

        // sfnt header (12 bytes) + 1 table record (16 bytes) = offset 28
        WriteU32(0x00010000);
        WriteU16(1);
        WriteU16(16);
        WriteU16(0);
        WriteU16(0);
        bw.Write(Encoding.ASCII.GetBytes("cmap"));
        WriteU32(0); // checksum
        WriteU32(28); // offset
        WriteU32((uint)cmapBytes.Length);
        bw.Write(cmapBytes);
        return ms.ToArray();
    }

    [Fact]
    public async Task CustomFontSelectorState_ChangesFontSizeInPlace_AndMedicLabelsExpandToAvoidClipping()
    {
        var projectDir = Path.Combine(_tempRoot, "QuickFontSizeHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "resource", "clientscheme.res"), Path.Combine(projectDir, "resource", "clientscheme.res"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "resource", "ui", "hudmediccharge.res"), Path.Combine(projectDir, "resource", "ui", "hudmediccharge.res"));
        File.Copy(ResolveRepoFile("Templates", "DefaultTF2", "scripts", "hudlayout.res"), Path.Combine(projectDir, "scripts", "hudlayout.res"));

        var parser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        var schemeService = new ClientSchemeService();
        var screenService = new HudScreenService(parser, new VdfSerializer(), new HudScreenParser(parser, resolver));
        var project = new StudioProject { Name = "QuickFontSizeHud", RootDirectory = projectDir, ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json") };

        var schemeDoc = (await screenService.LoadClientSchemeAsync(project)).Value!;
        var styleKey = schemeService.EnsureCustomSchemeFontStyle(schemeDoc, "MiFuenteCustom", defaultTall: 32);
        var currentFont = styleKey;
        var schemeNotified = false;

        var selector = new CustomFontSelectorState(
            FontPickerTargetMode.SchemeStyleKey,
            schemeService,
            () => schemeDoc,
            () => currentFont,
            next => currentFont = next,
            modified => schemeNotified = modified);

        // Registrar fuente en CustomFonts vía SyncFromUnderlying
        selector.SyncFromUnderlying(currentFont, schemeDoc);
        Assert.Equal(32, selector.CustomFontSize);

        // Bajar rápido de 32 a 20 y verificar actualización inmediata de "tall" en ClientScheme
        selector.CustomFontSize = 20;
        Assert.True(schemeNotified);
        Assert.Equal(20, schemeService.ResolveFontTall(schemeDoc, currentFont));

        var customFontBlock = schemeDoc.FirstRootBlock!.FindBlock("Fonts")!.FindBlock(currentFont)!;
        Assert.Equal("20", customFontBlock.FindBlock("1")!.GetPropertyValue("tall"));

        // Verificar que ChargeLabel e IndividualChargesLabel en hudmediccharge.res se expandan para fuentes anchas/grandes
        var medicDoc = (await screenService.LoadScreenAsync(project, HudScreenCatalog.FindById("medic_charge")!)).Value!;
        var chargeLabel = medicDoc.Elements.Single(e => string.Equals(e.Id, "ChargeLabel", StringComparison.OrdinalIgnoreCase));
        chargeLabel.Font = currentFont;
        chargeLabel.SpecialTextOrFontModifiedByUser = true;

        var expanded = HudScreenParser.EnsureMedicLabelFitsFontHeight(chargeLabel, 28, resolver);
        Assert.True(expanded);
        Assert.True(chargeLabel.CanvasWidth > 90);
        Assert.True(chargeLabel.CanvasHeight >= 34);
    }

    [Fact]
    public void Phase36EditedXamlFiles_HaveUtf8Bom()
    {
        var files = new[]
        {
            ResolveRepoFile("TF2Studio.App", "Controls", "CustomFontSectionControl.xaml"),
            ResolveRepoFile("TF2Studio.App", "Views", "HudWorkspaceView.xaml"),
            ResolveRepoFile("TF2Studio.App", "Views", "ClientSchemeEditorWindow.xaml")
        };

        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(bytes.Length >= 3);
            Assert.Equal(0xEF, bytes[0]);
            Assert.Equal(0xBB, bytes[1]);
            Assert.Equal(0xBF, bytes[2]);
        }
    }

    private static byte[] BuildMixedRgbaPng(int width, int height)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8;
        ihdr[9] = 6; // RGBA

        var scanlines = new byte[height * (1 + width * 4)];
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * (1 + width * 4);
            for (var x = 0; x < width; x++)
            {
                var px = rowStart + 1 + x * 4;
                var opaque = x >= 1 && y >= 1 && x <= width - 2 && y <= height - 2;
                scanlines[px] = opaque ? (byte)220 : (byte)0;
                scanlines[px + 1] = opaque ? (byte)40 : (byte)0;
                scanlines[px + 2] = opaque ? (byte)40 : (byte)0;
                scanlines[px + 3] = opaque ? (byte)255 : (byte)0;
            }
        }

        return EncodePng(ihdr, null, scanlines);
    }

    private static byte[] BuildRgb24WithTrnsPng(int width, int height, byte transparentR, byte transparentG, byte transparentB)
    {
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8;
        ihdr[9] = 2; // RGB sin canal alfa directo (usa tRNS)

        var trns = new byte[6];
        BinaryPrimitives.WriteUInt16BigEndian(trns.AsSpan(0, 2), transparentR);
        BinaryPrimitives.WriteUInt16BigEndian(trns.AsSpan(2, 2), transparentG);
        BinaryPrimitives.WriteUInt16BigEndian(trns.AsSpan(4, 2), transparentB);

        var scanlines = new byte[height * (1 + width * 3)];
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * (1 + width * 3);
            for (var x = 0; x < width; x++)
            {
                var px = rowStart + 1 + x * 3;
                var opaque = x >= 1 && y >= 1;
                scanlines[px] = opaque ? (byte)255 : transparentR;
                scanlines[px + 1] = opaque ? (byte)80 : transparentG;
                scanlines[px + 2] = opaque ? (byte)80 : transparentB;
            }
        }

        return EncodePng(ihdr, trns, scanlines);
    }

    private static byte[] EncodePng(byte[] ihdr, byte[]? trns, byte[] rawScanlines)
    {
        using var ms = new MemoryStream();
        ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);
        WriteChunk(ms, "IHDR", ihdr);
        if (trns is not null)
        {
            WriteChunk(ms, "tRNS", trns);
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(rawScanlines);
        }

        WriteChunk(ms, "IDAT", compressed.ToArray());
        WriteChunk(ms, "IEND", []);
        return ms.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        output.Write(len);
        output.Write(Encoding.ASCII.GetBytes(type));
        output.Write(data);
        output.Write([0, 0, 0, 0]);
    }
}

