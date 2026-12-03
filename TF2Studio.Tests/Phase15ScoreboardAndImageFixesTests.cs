using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.Templates;

namespace TF2Studio.Tests;

public sealed class Phase15ScoreboardAndImageFixesTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase15ScoreboardAndImageFixesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase15Tests_{Guid.NewGuid():N}");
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

    [Fact]
    public async Task ImportMediaAssetAsync_SanitizesSpacesAndAccents_ForValidVguiPathAndVmt()
    {
        var projectDir = Path.Combine(_tempRoot, "CustomImgHud");
        var templateProvider = new DefaultHudTemplateProvider(
            NullLogger<DefaultHudTemplateProvider>.Instance,
            [AppContext.BaseDirectory]);
        Assert.True((await templateProvider.PopulateHudTemplateAsync(projectDir, "CustomImgHud")).IsSuccess);

        var sourcePng = Path.Combine(_tempRoot, "Logotipo TF2 café retro.png");
        await File.WriteAllBytesAsync(sourcePng, BuildMinimalPng4x4());

        var vdfParser = new VdfParser();
        var hudService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "CustomImgHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "CustomImgHud.tf2studio.json")
        };

        var result = await hudService.ImportMediaAssetAsync(project, sourcePng);
        Assert.True(result.IsSuccess);
        var imported = result.Value!;

        Assert.Equal("replay/thumbnails/logotipo_tf2_cafe_retro", imported.VguiImageValue);
        Assert.DoesNotContain(" ", imported.VguiImageValue);
        Assert.DoesNotContain(".vtf", imported.VguiImageValue);
        Assert.DoesNotContain("materials/", imported.VguiImageValue);

        var vtfPath = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails", "logotipo_tf2_cafe_retro.vtf");
        var vmtPath = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails", "logotipo_tf2_cafe_retro.vmt");
        Assert.True(File.Exists(vtfPath));
        Assert.True(File.Exists(vmtPath));

        var vmtText = await File.ReadAllTextAsync(vmtPath);
        Assert.Contains("\"$basetexture\"\t\t\"vgui/replay/thumbnails/logotipo_tf2_cafe_retro\"", vmtText);
    }

    [Fact]
    public void SyncElementToVdf_WhenElementImageModified_PersistsSanitizedImageAndScaleImage()
    {
        var resPath = Path.Combine(_tempRoot, "scoreboard.res");
        File.WriteAllText(resPath, """
            "Resource/UI/Scoreboard.res"
            {
                "RedTeamImage"
                {
                    "ControlName" "ImagePanel"
                    "fieldName" "RedTeamImage"
                    "xpos" "571"
                    "ypos" "-5"
                    "wide" "80"
                    "tall" "80"
                    "visible" "1"
                    "image" "../hud/team_red"
                    "scaleImage" "0"
                }
            }
            """, Encoding.UTF8);

        var vdfParser = new VdfParser();
        var serializer = new VdfSerializer();
        var parser = new HudScreenParser(vdfParser, new VguiLayoutResolver());
        var def = new HudScreenDefinition("scoreboard", "En partida", "Marcador", "resource/ui/scoreboard.res");
        var doc = parser.ParseFile(def, resPath);

        var redTeam = Assert.Single(doc.Elements);
        redTeam.Image = "tf2studio/logotipo_tf2";
        redTeam.ImageModifiedByUser = true;
        redTeam.ScaleImage = true;

        parser.SyncElementToVdf(doc, redTeam);
        var output = serializer.Serialize(doc.VdfDocument);

        Assert.Contains("\"image\"\t\t\"tf2studio/logotipo_tf2\"", output);
        Assert.Contains("\"scaleImage\"\t\t\"1\"", output);
    }

    [Fact]
    public void ClientSchemeService_ResolveBorderPreview_ReadsScalableImageCorners()
    {
        var schemePath = ResolveTemplateFile(Path.Combine("resource", "clientscheme.res"));
        var doc = new VdfParser().Parse(File.ReadAllText(schemePath));
        var service = new ClientSchemeService();

        var thinBorder = service.ResolveBorderPreview(doc, "TFThinLineBorder");
        Assert.True(thinBorder.HasBorder);
        Assert.True(thinBorder.IsScalableImage);
        Assert.Equal("../hud/tournament_panel_brown", thinBorder.ImageName);
        Assert.Equal(23, thinBorder.SrcCornerWidth);
        Assert.Equal(23, thinBorder.SrcCornerHeight);
        Assert.Equal(8, thinBorder.DrawCornerWidth);
        Assert.Equal(8, thinBorder.DrawCornerHeight);

        var fatBorder = service.ResolveBorderPreview(doc, "TFFatLineBorderOpaque");
        Assert.True(fatBorder.IsScalableImage);
        Assert.Equal(23, fatBorder.SrcCornerWidth);
        Assert.Equal(5, fatBorder.DrawCornerWidth);

        // ScoreboardVerySmall debe leer el bloque "1" (8 px) para 854x480 proporcional
        var verySmall = service.ResolveFontMetadata(doc, "ScoreboardVerySmall");
        Assert.Equal(8, verySmall.ApproximatePixelSize);
    }

    [Fact]
    public void ScoreboardParsing_ExtractsSubElementAlignment_ParentContainer_AndDuelSuppression()
    {
        var scoreboardPath = ResolveTemplateFile(Path.Combine("resource", "ui", "scoreboard.res"));
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition("scoreboard", "En partida", "Marcador", "resource/ui/scoreboard.res");
        var doc = parser.ParseFile(def, scoreboardPath);

        var scores = doc.Elements.Single(e => e.Id == "scores");
        Assert.True(scores.IsParentContainer);

        var statsPanel = doc.Elements.Single(e => e.Id == "LocalPlayerStatsPanel");
        Assert.Equal("scores", statsPanel.ParentContainerId);

        var killsLabel = statsPanel.SubElements.Single(s => s.Id == "KillsLabel");
        var killsValue = statsPanel.SubElements.Single(s => s.Id == "Kills");
        Assert.Equal("east", killsLabel.TextAlignmentRaw);
        Assert.Equal("west", killsValue.TextAlignmentRaw);

        var duelPanel = doc.Elements.Single(e => e.Id == "LocalPlayerDuelStatsPanel");
        Assert.True(HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(doc.Elements, duelPanel));
        Assert.False(HudPreviewVisibilityPolicy.ShouldSuppressOverlapPreview(doc.Elements, statsPanel));
    }

    private static byte[] BuildMinimalPng4x4()
    {
        using var ms = new MemoryStream();
        ms.Write([137, 80, 78, 71, 13, 10, 26, 10]);

        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), 4);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), 4);
        ihdr[8] = 8;
        ihdr[9] = 6;
        WriteChunk(ms, "IHDR", ihdr);

        var raw = new byte[4 * (1 + 4 * 4)];
        for (var i = 0; i < 4; i++)
        {
            raw[i * (1 + 16)] = 0;
        }

        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true))
        {
            zlib.Write(raw);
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

        var crc = 0xFFFFFFFFu;
        foreach (var b in crcInput)
        {
            crc ^= b;
            for (var i = 0; i < 8; i++)
            {
                crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320u : crc >> 1;
            }
        }

        Span<byte> crcBytes = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(crcBytes, ~crc);
        stream.Write(crcBytes);
    }
}

