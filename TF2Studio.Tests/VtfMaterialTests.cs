using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Materials;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class VtfMaterialTests : IDisposable
{
    private readonly string _tempRoot;

    public VtfMaterialTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioVtfTests_{Guid.NewGuid():N}");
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
    public void CreateVtfFromPngBytes_ProducesValidVtf72HeaderAndPowerOfTwoPixels()
    {
        var pngBytes = BuildTestRgbaPng(6, 4, 240, 120, 40, 255);

        var vtf = VtfGenerator.CreateVtfFromPngBytes(pngBytes);

        Assert.True(vtf.Length > VtfGenerator.VtfHeaderSize);
        Assert.Equal("VTF\0", Encoding.ASCII.GetString(vtf, 0, 4));
        Assert.Equal(7u, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(4, 4)));
        Assert.Equal(2u, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(8, 4)));
        Assert.Equal(80u, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(12, 4)));

        var width = BinaryPrimitives.ReadUInt16LittleEndian(vtf.AsSpan(16, 2));
        var height = BinaryPrimitives.ReadUInt16LittleEndian(vtf.AsSpan(18, 2));
        Assert.Equal((ushort)8, width);
        Assert.Equal((ushort)4, height);

        Assert.Equal(VtfGenerator.ImageFormatBgra8888, BinaryPrimitives.ReadUInt32LittleEndian(vtf.AsSpan(52, 4))); // BGRA8888 (DX9)
        Assert.Equal(1, vtf[56]); // mipmapCount
        Assert.Equal(-1, BinaryPrimitives.ReadInt32LittleEndian(vtf.AsSpan(57, 4))); // lowRes = None
        Assert.Equal((ushort)1, BinaryPrimitives.ReadUInt16LittleEndian(vtf.AsSpan(63, 2))); // depth
        Assert.Equal(80 + width * height * 4, vtf.Length);

        // Primer píxel BGRA8888 en disco y round-trip decodificado a RGBA
        Assert.Equal(40, vtf[80]);
        Assert.Equal(120, vtf[81]);
        Assert.Equal(240, vtf[82]);
        Assert.Equal(255, vtf[83]);

        var decoded = VtfDecoder.Decode(vtf);
        Assert.Equal(240, decoded.Pixels[0]);
        Assert.Equal(120, decoded.Pixels[1]);
        Assert.Equal(40, decoded.Pixels[2]);
        Assert.Equal(255, decoded.Pixels[3]);
    }

    [Fact]
    public async Task ImportMediaAssetAsync_ConvertsPngToVtfAndVmt_AndWritesScaleImageInRes()
    {
        var projectDir = Path.Combine(_tempRoot, "PngHud");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);
        var populated = await templateProvider.PopulateHudTemplateAsync(projectDir, "PngHud");
        Assert.True(populated.IsSuccess);

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "PngHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "PngHud.tf2studio.json")
        };

        var pngFile = Path.Combine(_tempRoot, "mi_logo.png");
        await File.WriteAllBytesAsync(pngFile, BuildTestRgbaPng(4, 4, 10, 200, 150, 255));

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var imported = await hudService.ImportMediaAssetAsync(project, pngFile);
        Assert.True(imported.IsSuccess, imported.ErrorMessage);
        Assert.False(imported.Value!.IsGif);
        Assert.Equal("replay/thumbnails/mi_logo", imported.Value.VguiImageValue);

        var vtfPath = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails", "mi_logo.vtf");
        var vmtPath = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails", "mi_logo.vmt");
        Assert.True(File.Exists(vtfPath));
        Assert.True(File.Exists(vmtPath));

        var vtfBytes = await File.ReadAllBytesAsync(vtfPath);
        Assert.Equal("VTF\0", Encoding.ASCII.GetString(vtfBytes, 0, 4));

        var vmtText = await File.ReadAllTextAsync(vmtPath);
        Assert.Contains("\"UnlitGeneric\"", vmtText);
        Assert.Contains("\"$basetexture\"\t\t\"vgui/replay/thumbnails/mi_logo\"", vmtText);
        Assert.Contains("\"$translucent\"\t\t\"1\"", vmtText);
        Assert.Contains("\"$vertexalpha\"\t\t\"1\"", vmtText);

        var mainMenuDef = HudScreenCatalog.FindById("main_menu")!;
        var loadScreen = await hudService.LoadScreenAsync(project, mainMenuDef);
        Assert.True(loadScreen.IsSuccess);

        loadScreen.Value!.Elements.Add(new HudVisualElement
        {
            Id = "TF2Studio_ImagenPng_1",
            ControlName = "ImagePanel",
            FieldName = "TF2Studio_ImagenPng_1",
            Kind = HudElementKind.Image,
            XPosRaw = "c-64",
            YPosRaw = "c-64",
            WideRaw = "128",
            TallRaw = "128",
            Visible = true,
            Enabled = true,
            ZPos = 20,
            Image = imported.Value.VguiImageValue,
            ScaleImage = true,
            Alpha = 255,
            IsAddedByEditor = true
        });

        var saveResult = await hudService.SaveScreenAsync(loadScreen.Value);
        Assert.True(saveResult.IsSuccess);

        var customDir = Path.Combine(_tempRoot, "tf", "custom");
        var installResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(installResult.IsSuccess);

        Assert.True(File.Exists(Path.Combine(customDir, "PngHud", "materials", "vgui", "replay", "thumbnails", "mi_logo.vtf")));
        Assert.True(File.Exists(Path.Combine(customDir, "PngHud", "materials", "vgui", "replay", "thumbnails", "mi_logo.vmt")));
        Assert.False(File.Exists(Path.Combine(customDir, "PngHud", "materials", "vgui", "replay", "thumbnails", "mi_logo.png")));

        var installedMainMenu = vdfParser.Parse(
            await File.ReadAllTextAsync(Path.Combine(customDir, "PngHud", mainMenuDef.RelativePath)));
        var root = installedMainMenu.FirstRootBlock!;
        var imgBlock = root.FindBlock("TF2Studio_ImagenPng_1");
        Assert.NotNull(imgBlock);
        Assert.Equal("replay/thumbnails/mi_logo", imgBlock!.GetPropertyValue("image"));
        Assert.Equal("1", imgBlock.GetPropertyValue("scaleImage"));
    }

    private static byte[] BuildTestRgbaPng(int width, int height, byte r, byte g, byte b, byte a)
    {
        using var ms = new MemoryStream();
        ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 6; // RGBA
        WriteChunk(ms, "IHDR", ihdr);

        var rawScanlines = new byte[height * (1 + width * 4)];
        for (var y = 0; y < height; y++)
        {
            var rowStart = y * (1 + width * 4);
            rawScanlines[rowStart] = 0; // filter None
            for (var x = 0; x < width; x++)
            {
                var px = rowStart + 1 + x * 4;
                rawScanlines[px] = r;
                rawScanlines[px + 1] = g;
                rawScanlines[px + 2] = b;
                rawScanlines[px + 3] = a;
            }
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

    private static void WriteChunk(Stream stream, string type, byte[] data)
    {
        Span<byte> lenBytes = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(lenBytes, data.Length);
        stream.Write(lenBytes);

        var typeBytes = Encoding.ASCII.GetBytes(type);
        stream.Write(typeBytes);
        stream.Write(data);

        var crcInput = new byte[4 + data.Length];
        typeBytes.CopyTo(crcInput, 0);
        data.CopyTo(crcInput, 4);
        var crc = ComputeCrc32(crcInput);

        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
        stream.Write(crcBytes);
    }

    private static uint ComputeCrc32(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var b in data)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        return ~crc;
    }
}

