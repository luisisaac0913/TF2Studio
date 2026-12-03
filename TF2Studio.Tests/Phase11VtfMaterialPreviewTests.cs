using System.Buffers.Binary;
using System.Text;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.Tests;

public sealed class Phase11VtfMaterialPreviewTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase11VtfMaterialPreviewTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase11Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Fact]
    public void VtfDecoder_InvalidSignatureOrTruncated_ThrowsInvalidDataException()
    {
        Assert.Throws<InvalidDataException>(() => VtfDecoder.Decode([1, 2, 3, 4]));

        var badMagic = new byte[80];
        badMagic[0] = (byte)'P';
        badMagic[1] = (byte)'N';
        badMagic[2] = (byte)'G';
        Assert.Throws<InvalidDataException>(() => VtfDecoder.Decode(badMagic));
    }

    [Fact]
    public void VtfDecoder_DecodesRgba8888_RoundTripFromVtfGenerator()
    {
        var pixels = new byte[4 * 4 * 4];
        for (var i = 0; i < 16; i++)
        {
            pixels[i * 4] = (byte)(10 + i * 12);
            pixels[i * 4 + 1] = 140;
            pixels[i * 4 + 2] = 220;
            pixels[i * 4 + 3] = 200;
        }

        var vtfBytes = VtfGenerator.CreateVtfFromRgba(new RgbaImage(4, 4, pixels));
        var decoded = VtfDecoder.Decode(vtfBytes);

        Assert.Equal(4, decoded.Width);
        Assert.Equal(4, decoded.Height);
        Assert.Equal(pixels, decoded.Pixels);
    }

    [Fact]
    public void VtfDecoder_DecodesBgra8888_SkippingLowResAndSmallMipmaps()
    {
        // Header (80) + LowRes 4x4 DXT1 (8) + mip 2 (1x1*4=4) + mip 1 (2x2*4=16) + mip 0 (4x4*4=64)
        var data = new byte[80 + 8 + 4 + 16 + 64];
        WriteVtfHeader(data, width: 4, height: 4, highResFormat: (int)VtfImageFormat.Bgra8888, mipmapCount: 3,
            lowResFormat: (int)VtfImageFormat.Dxt1, lowResW: 4, lowResH: 4);

        var mip0Offset = 80 + 8 + 4 + 16;
        // Primer píxel en BGRA: B=30, G=120, R=240, A=180
        data[mip0Offset] = 30;
        data[mip0Offset + 1] = 120;
        data[mip0Offset + 2] = 240;
        data[mip0Offset + 3] = 180;

        var decoded = VtfDecoder.Decode(data);
        Assert.Equal(4, decoded.Width);
        Assert.Equal(4, decoded.Height);
        Assert.Equal(240, decoded.Pixels[0]);
        Assert.Equal(120, decoded.Pixels[1]);
        Assert.Equal(30, decoded.Pixels[2]);
        Assert.Equal(180, decoded.Pixels[3]);
    }

    [Fact]
    public void VtfDecoder_DecodesDxt1_WithMipmapsUnder4x4_AndPunchThroughAlpha()
    {
        // 8x8 DXT1 con 4 mipmaps: mip 3 (1x1 -> 8B), mip 2 (2x2 -> 8B), mip 1 (4x4 -> 8B), mip 0 (8x8 -> 4*8=32B)
        var lowResSize = 8; // 4x4 DXT1
        var smallerMips = 8 + 8 + 8;
        var mip0Offset = 80 + lowResSize + smallerMips;
        var data = new byte[mip0Offset + 32];

        WriteVtfHeader(data, width: 8, height: 8, highResFormat: (int)VtfImageFormat.Dxt1, mipmapCount: 4,
            lowResFormat: (int)VtfImageFormat.Dxt1, lowResW: 4, lowResH: 4);

        // Bloque (0,0) opaco: c0 = rojo puro (0xF800) > c1 = azul puro (0x001F), todos los texels = índice 0
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(mip0Offset, 2), 0xF800);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(mip0Offset + 2, 2), 0x001F);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(mip0Offset + 4, 4), 0x00000000);

        // Bloque (1,0) con c0 <= c1 (transparente en código 3): texel 0 = código 3
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(mip0Offset + 8, 2), 0x001F);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(mip0Offset + 10, 2), 0xF800);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(mip0Offset + 12, 4), 0x00000003);

        var decoded = VtfDecoder.Decode(data);
        Assert.Equal(8, decoded.Width);
        Assert.Equal(8, decoded.Height);

        // Pixel (0,0): rojo opaco
        Assert.Equal(255, decoded.Pixels[0]);
        Assert.Equal(0, decoded.Pixels[1]);
        Assert.Equal(0, decoded.Pixels[2]);
        Assert.Equal(255, decoded.Pixels[3]);

        // Pixel (4,0): código 3 en modo <= -> transparente (0,0,0,0)
        var p4Offset = 4 * 4;
        Assert.Equal(0, decoded.Pixels[p4Offset + 3]);
    }

    [Fact]
    public void VtfDecoder_DecodesDxt5_InterpolatesAlphaAndKeepsOpaqueColorBlock()
    {
        // 4x4 DXT5 con 3 mipmaps: mip 2 (1x1 -> 16B), mip 1 (2x2 -> 16B), mip 0 (4x4 -> 16B)
        var mip0Offset = 80 + 16 + 16;
        var data = new byte[mip0Offset + 16];
        WriteVtfHeader(data, width: 4, height: 4, highResFormat: (int)VtfImageFormat.Dxt5, mipmapCount: 3,
            lowResFormat: -1, lowResW: 0, lowResH: 0);

        // Alpha block: a0=210, a1=70 (a0 > a1), texel 0 selector = 2 -> (6*210 + 70)/7 = 190
        data[mip0Offset] = 210;
        data[mip0Offset + 1] = 70;
        data[mip0Offset + 2] = 0b010; // texel 0 = código 2

        // Color block: c0=0x001F <= c1=0xF800, código 3 => en DXT5 sigue usando (c0 + 2*c1)/3, NO transparente
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(mip0Offset + 8, 2), 0x001F);
        BinaryPrimitives.WriteUInt16LittleEndian(data.AsSpan(mip0Offset + 10, 2), 0xF800);
        BinaryPrimitives.WriteUInt32LittleEndian(data.AsSpan(mip0Offset + 12, 4), 0x00000003);

        var decoded = VtfDecoder.Decode(data);
        Assert.Equal((byte)((0 + 2 * 255) / 3), decoded.Pixels[0]);
        Assert.Equal(0, decoded.Pixels[1]);
        Assert.Equal((byte)((255 + 2 * 0) / 3), decoded.Pixels[2]);
        Assert.Equal(190, decoded.Pixels[3]);
    }

    [Fact]
    public void VmtMaterialResolver_ParsesBaseTextureAndCandidates_ForVguiAndRelativePaths()
    {
        const string vmt = """
            "UnlitGeneric"
            {
                "$basetexture" "hud\ammo_blue_bg"
                "$color" "{235 226 202}"
                "$translucent" "1"
                "$vertexcolor" "1"
            }
            """;

        var info = VmtMaterialResolver.ParseVmt(vmt);
        Assert.NotNull(info);
        Assert.Equal("materials/hud/ammo_blue_bg", info.BaseTextureRelativePath);
        Assert.Equal("materials/hud/ammo_blue_bg.vtf", info.BaseTextureVtfPath);
        Assert.Equal(new HudColor(235, 226, 202, 255), info.ColorTint);
        Assert.True(info.Translucent);
        Assert.True(info.VertexColor);

        var ammoCandidates = VmtMaterialResolver.GetCandidateMaterialPaths("../hud/ammo_blue_bg");
        Assert.Contains("materials/hud/ammo_blue_bg", ammoCandidates, StringComparer.OrdinalIgnoreCase);

        var glyphCandidates = VmtMaterialResolver.GetCandidateMaterialPaths("glyph_friends");
        Assert.Contains("materials/vgui/glyph_friends", glyphCandidates, StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void HudScreenParser_ExtractsImageDrawColor_AndChildSubControls()
    {
        var resPath = Path.Combine(_tempRoot, "test_menu.res");
        File.WriteAllText(resPath, """
            "Resource/UI/TestMenu.res"
            {
                "PlayButton"
                {
                    "ControlName" "CExImageButton"
                    "fieldName" "PlayButton"
                    "xpos" "10"
                    "ypos" "20"
                    "wide" "140"
                    "tall" "28"
                    "visible" "1"
                    "border_default" "MainMenuButtonDefault"
                    "image_drawcolor" "235 226 202 255"
                    "SubImage"
                    {
                        "ControlName" "ImagePanel"
                        "fieldName" "SubImage"
                        "xpos" "6"
                        "ypos" "6"
                        "wide" "16"
                        "tall" "16"
                        "visible" "1"
                        "image" "glyph_friends"
                        "scaleImage" "1"
                    }
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition("test", "Test", "Test", "resource/ui/test_menu.res");
        var doc = parser.ParseFile(def, resPath);

        var button = Assert.Single(doc.Elements);
        Assert.Equal("235 226 202 255", button.ImageDrawColorRaw);
        var subImage = Assert.Single(button.SubElements);
        Assert.Equal("glyph_friends", subImage.Image);
        Assert.Equal("235 226 202 255", subImage.ImageDrawColorRaw);
        Assert.True(subImage.Visible);
    }

    [Fact]
    public void RealTf2Vpk_MaterialAndVtfDecode_SucceedsWhenGameInstalled()
    {
        const string tfDir = @"C:\Program Files (x86)\Steam\steamapps\common\Team Fortress 2\tf";
        var miscVpk = Path.Combine(tfDir, "tf2_misc_dir.vpk");
        var texturesVpk = Path.Combine(tfDir, "tf2_textures_dir.vpk");
        if (!File.Exists(miscVpk) || !File.Exists(texturesVpk))
        {
            return;
        }

        var miscIndex = VpkDirectoryReader.BuildIndex(miscVpk);
        var texturesIndex = VpkDirectoryReader.BuildIndex(texturesVpk);

        Assert.True(miscIndex.TryGetValue("materials/hud/ammo_blue_bg.vmt", out var vmtEntry));
        var vmtBytes = VpkDirectoryReader.ReadIndexedEntryBytes(miscVpk, vmtEntry!);
        Assert.NotNull(vmtBytes);

        var material = VmtMaterialResolver.ParseVmt(Encoding.UTF8.GetString(vmtBytes!));
        Assert.NotNull(material);

        byte[]? vtfBytes = null;
        if (miscIndex.TryGetValue(material.BaseTextureVtfPath, out var miscVtf))
        {
            vtfBytes = VpkDirectoryReader.ReadIndexedEntryBytes(miscVpk, miscVtf);
        }
        else if (texturesIndex.TryGetValue(material.BaseTextureVtfPath, out var texVtf))
        {
            vtfBytes = VpkDirectoryReader.ReadIndexedEntryBytes(texturesVpk, texVtf);
        }

        Assert.NotNull(vtfBytes);
        var image = VtfDecoder.Decode(vtfBytes!);
        Assert.True(image.Width > 0 && image.Height > 0);
        Assert.Equal(image.Width * image.Height * 4, image.Pixels.Length);
    }

    private static void WriteVtfHeader(
        byte[] buffer,
        ushort width,
        ushort height,
        int highResFormat,
        byte mipmapCount,
        int lowResFormat,
        byte lowResW,
        byte lowResH)
    {
        var span = buffer.AsSpan();
        span[0] = (byte)'V';
        span[1] = (byte)'T';
        span[2] = (byte)'F';
        span[3] = 0;

        BinaryPrimitives.WriteUInt32LittleEndian(span[4..8], 7);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..12], 2);
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..16], 80);
        BinaryPrimitives.WriteUInt16LittleEndian(span[16..18], width);
        BinaryPrimitives.WriteUInt16LittleEndian(span[18..20], height);
        BinaryPrimitives.WriteUInt16LittleEndian(span[24..26], 1);
        BinaryPrimitives.WriteInt32LittleEndian(span[52..56], highResFormat);
        span[56] = mipmapCount;
        BinaryPrimitives.WriteInt32LittleEndian(span[57..61], lowResFormat);
        span[61] = lowResW;
        span[62] = lowResH;
        BinaryPrimitives.WriteUInt16LittleEndian(span[63..65], 1);
    }
}

