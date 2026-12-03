using System.Buffers.Binary;
using System.Text;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;
using TF2Studio.Models.Catalog;
using TF2Studio.Models.Parsing;

namespace TF2Studio.Tests;

public sealed class Phase8PolishAndVpkTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase8PolishAndVpkTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase8Tests_{Guid.NewGuid():N}");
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
    public async Task VpkDirectoryReader_AndTf2ModelCatalog_IndexModelsFromVpkForWeaponsAndCharacters()
    {
        var tfDir = Path.Combine(_tempRoot, "tf");
        Directory.CreateDirectory(tfDir);
        var vpkPath = Path.Combine(tfDir, "tf2_misc_dir.vpk");

        var entries = new[]
        {
            ("mdl", "models/weapons/c_models/c_scattergun", "c_scattergun"),
            ("mdl", "models/weapons/c_models/c_ambassador", "c_ambassador"),
            ("mdl", "models/weapons/c_models/c_scout_arms", "c_scout_arms"),
            ("mdl", "models/player", "scout"),
            ("mdl", "models/player", "heavy"),
            ("mdl", "models/player", "scout_animations"),
            ("vtf", "materials/models/player/scout", "scout_red")
        };

        await File.WriteAllBytesAsync(vpkPath, BuildSyntheticVpkV2(entries));

        var weaponMdls = VpkDirectoryReader.ReadEntriesByExtension(vpkPath, "mdl", "models/weapons/c_models/");
        Assert.Contains("models/weapons/c_models/c_scattergun/c_scattergun.mdl", weaponMdls);
        Assert.Contains("models/weapons/c_models/c_ambassador/c_ambassador.mdl", weaponMdls);
        Assert.DoesNotContain(weaponMdls, p => p.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase));

        var weaponCatalog = Tf2ModelCatalog.DiscoverProjectAndLocalModels(Path.Combine(_tempRoot, "ProjW"), tfDir, ModelCategory.Weapon);
        Assert.Contains(weaponCatalog, w => w.RelativeMdlPath == "models/weapons/c_models/c_ambassador/c_ambassador.mdl");
        Assert.DoesNotContain(weaponCatalog, w => w.RelativeMdlPath.EndsWith("_arms.mdl", StringComparison.OrdinalIgnoreCase));

        var charCatalog = Tf2ModelCatalog.DiscoverProjectAndLocalModels(Path.Combine(_tempRoot, "ProjC"), tfDir, ModelCategory.Character);
        Assert.Contains(charCatalog, c => c.RelativeMdlPath == "models/player/scout.mdl" && c.DisplayName == "Scout");
        Assert.Contains(charCatalog, c => c.RelativeMdlPath == "models/player/heavy.mdl" && c.DisplayName == "Heavy");
        Assert.DoesNotContain(charCatalog, c => c.RelativeMdlPath.Contains("_animations", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void ClientSchemeService_ClearingBorderImageRevertsToSolidBorderWithoutScalableImage()
    {
        const string initialScheme = """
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
            """;

        var parser = new VdfParser();
        var doc = parser.Parse(initialScheme);
        var schemeService = new ClientSchemeService();

        schemeService.ApplyCustomBorder(doc, "TF2StudioBorder_Box", "255 200 0 255", 3, rounded: true, vguiBorderImage: "tf2studio/frame");
        var withImg = new VdfSerializer().Serialize(doc);
        Assert.Contains("scalable_image", withImg);
        Assert.Contains("tf2studio/frame", withImg);

        // Simular clic en "Quitar" imagen de marco manteniendo color y grosor del borde
        schemeService.ApplyCustomBorder(doc, "TF2StudioBorder_Box", "255 200 0 255", 3, rounded: true, vguiBorderImage: null);
        var clearedImg = new VdfSerializer().Serialize(doc);
        Assert.DoesNotContain("scalable_image", clearedImg);
        Assert.DoesNotContain("tf2studio/frame", clearedImg);
        Assert.Contains("Left", clearedImg);
    }

    private static byte[] BuildSyntheticVpkV2((string Ext, string Path, string Name)[] entries)
    {
        using var treeStream = new MemoryStream();
        Span<byte> meta = stackalloc byte[18];

        foreach (var extGroup in entries.GroupBy(e => e.Ext))
        {
            WriteNullTerminated(treeStream, extGroup.Key);
            foreach (var pathGroup in extGroup.GroupBy(e => e.Path))
            {
                WriteNullTerminated(treeStream, pathGroup.Key);
                foreach (var entry in pathGroup)
                {
                    WriteNullTerminated(treeStream, entry.Name);
                    meta.Clear();
                    BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(4, 2), 2); // 2 preload bytes
                    BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(16, 2), 0xFFFF);
                    treeStream.Write(meta);
                    treeStream.Write([0xAA, 0xBB]);
                }

                treeStream.WriteByte(0); // Fin de nombres de archivo en esta ruta
            }

            treeStream.WriteByte(0); // Fin de rutas para esta extensión
        }

        treeStream.WriteByte(0); // Fin del árbol de directorios

        var treeBytes = treeStream.ToArray();
        var result = new byte[28 + treeBytes.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(0, 4), 0x55AA1234);
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), 2); // Versión 2
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(8, 4), (uint)treeBytes.Length);
        treeBytes.CopyTo(result, 28);
        return result;
    }

    private static void WriteNullTerminated(Stream stream, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        stream.Write(bytes, 0, bytes.Length);
        stream.WriteByte(0);
    }
}

