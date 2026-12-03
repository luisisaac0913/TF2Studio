using System.Buffers.Binary;
using System.Text;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Parsing;

namespace TF2Studio.Tests;

public sealed class Phase10DetailAndFontsTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase10DetailAndFontsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase10Tests_{Guid.NewGuid():N}");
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
    public void ClientSchemeService_ParsesCustomFontFiles_AndResolvesTf2Fonts()
    {
        const string schemeContent = """
            Scheme
            {
                Fonts
                {
                    "HudFontBiggerBold"
                    {
                        "1"
                        {
                            "name" "TF2 Build"
                            "tall" "35"
                        }
                    }
                    "HudFontMediumBold"
                    {
                        "1"
                        {
                            "name" "TF2 Build"
                            "tall" "24"
                        }
                    }
                    "HudFontSmallBold"
                    {
                        "1"
                        {
                            "name" "TF2 Secondary"
                            "tall" "14"
                        }
                    }
                    "TF2Icons"
                    {
                        "1"
                        {
                            "name" "tf"
                            "tall" "28"
                        }
                    }
                }
                CustomFontFiles
                {
                    "1" "resource/tf.ttf"
                    "3"
                    {
                        "font" "resource/TF2.ttf"
                        "name" "TF2"
                    }
                    "4"
                    {
                        "font" "resource/TF2Secondary.ttf"
                        "name" "TF2 Secondary"
                    }
                    "6"
                    {
                        "font" "resource/TF2Build.ttf"
                        "name" "TF2 Build"
                    }
                }
            }
            """;

        var schemeDoc = new VdfParser().Parse(schemeContent);
        var service = new ClientSchemeService();

        var customFiles = service.GetCustomFontFiles(schemeDoc);
        Assert.Equal(4, customFiles.Count);
        Assert.Contains(customFiles, f => f.RelativeFontPath == "resource/tf.ttf" && f.DeclaredName is null);
        Assert.Contains(customFiles, f => f.RelativeFontPath == "resource/TF2Build.ttf" && f.DeclaredName == "TF2 Build");

        var bigger = service.ResolveFontMetadata(schemeDoc, "HudFontBiggerBold");
        Assert.Equal("TF2 Build", bigger.FamilyName);
        Assert.Equal(35, bigger.ApproximatePixelSize);

        var small = service.ResolveFontMetadata(schemeDoc, "HudFontSmallBold");
        Assert.Equal("TF2 Secondary", small.FamilyName);
        Assert.Equal(14, small.ApproximatePixelSize);

        var icons = service.ResolveFontMetadata(schemeDoc, "TF2Icons");
        Assert.Equal("tf", icons.FamilyName);

        var directFamily = service.ResolveFontMetadata(schemeDoc, "TF2");
        Assert.Equal("TF2", directFamily.FamilyName);

        var available = service.GetAvailableFontFamilies(schemeDoc);
        Assert.Contains("TF2 Build", available);
        Assert.Contains("TF2 Secondary", available);
    }

    [Fact]
    public async Task VpkDirectoryReader_ExtractsTtfFontsToCacheFolder()
    {
        var vpkPath = Path.Combine(_tempRoot, "tf2_misc_dir.vpk");
        var fakeTtfPayload = Encoding.ASCII.GetBytes("OTTO_SYNTHETIC_TTF_BYTES");
        await File.WriteAllBytesAsync(vpkPath, BuildSingleInlineVpk("ttf", "resource", "tf2build", fakeTtfPayload));

        var entries = VpkDirectoryReader.ReadEntriesByExtension(vpkPath, "ttf", "resource/");
        var match = Assert.Single(entries);
        Assert.Equal("resource/tf2build.ttf", match);

        var extracted = VpkDirectoryReader.ReadEntryBytes(vpkPath, match);
        Assert.NotNull(extracted);
        Assert.Equal(fakeTtfPayload, extracted);
    }

    [Theory]
    [InlineData("FriendsContainer", null, ElementMockPreviewKind.FriendsContainer)]
    [InlineData("backpack_panel", null, ElementMockPreviewKind.Backpack)]
    [InlineData("store_panel", null, ElementMockPreviewKind.Store)]
    [InlineData("HudPlayerHealth", "EditablePanel", ElementMockPreviewKind.Health)]
    [InlineData("PlayerStatusHealthValue", "CExLabel", ElementMockPreviewKind.Health)]
    [InlineData("HudAmmoWeapons", "EditablePanel", ElementMockPreviewKind.Ammo)]
    [InlineData("AmmoInClip", "CExLabel", ElementMockPreviewKind.Ammo)]
    [InlineData("AmmoInReserve", "CExLabel", ElementMockPreviewKind.Ammo)]
    [InlineData("scores", "CTFClientScoreBoardDialog", ElementMockPreviewKind.Scoreboard)]
    [InlineData("BluePlayerList", "SectionedListPanel", ElementMockPreviewKind.Scoreboard)]
    [InlineData("RedPlayerList", "SectionedListPanel", ElementMockPreviewKind.Scoreboard)]
    [InlineData("EventPromo", "CEventPromo", ElementMockPreviewKind.MenuCard)]
    [InlineData("RankBorder", "EditablePanel", ElementMockPreviewKind.MenuCard)]
    [InlineData("TooltipPanel", "EditablePanel", ElementMockPreviewKind.MenuCard)]
    [InlineData("GeneralStoreButton", "CExImageButton", ElementMockPreviewKind.None)]
    [InlineData("TF2Studio_Text_1", "Label", ElementMockPreviewKind.None)]
    public void ElementMockPreviewResolver_MapsMainTf2PanelsAndExcludesButtons(
        string elementId,
        string? controlName,
        ElementMockPreviewKind expected)
    {
        Assert.Equal(expected, ElementMockPreviewResolver.Resolve(elementId, controlName));
    }

    private static byte[] BuildSingleInlineVpk(string ext, string dir, string fileName, byte[] payload)
    {
        using var tree = new MemoryStream();
        WriteZ(tree, ext);
        WriteZ(tree, dir);
        WriteZ(tree, fileName);

        Span<byte> meta = stackalloc byte[18];
        BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(4, 2), (ushort)payload.Length); // preloadBytes = todo
        BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(6, 2), 0x7FFF);
        BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(16, 2), 0xFFFF);
        tree.Write(meta);
        tree.Write(payload);

        tree.WriteByte(0);
        tree.WriteByte(0);
        tree.WriteByte(0);

        var treeBytes = tree.ToArray();
        var full = new byte[28 + treeBytes.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(full.AsSpan(0, 4), 0x55AA1234);
        BinaryPrimitives.WriteUInt32LittleEndian(full.AsSpan(4, 4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(full.AsSpan(8, 4), (uint)treeBytes.Length);
        treeBytes.CopyTo(full, 28);
        return full;
    }

    private static void WriteZ(Stream s, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        s.Write(bytes, 0, bytes.Length);
        s.WriteByte(0);
    }
}

