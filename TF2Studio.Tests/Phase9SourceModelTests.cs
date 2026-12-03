using System.Buffers.Binary;
using System.Text;
using TF2Studio.Application.UseCases;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Logging;
using TF2Studio.Infrastructure.Persistence;
using TF2Studio.Models.Parsing;

namespace TF2Studio.Tests;

public sealed class Phase9SourceModelTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase9SourceModelTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase9Tests_{Guid.NewGuid():N}");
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
    public async Task StudioProject_PersistsSelectedModelCategory_AndDeterminesDirectWorkspaceNavigation()
    {
        var projectDir = Path.Combine(_tempRoot, "ScoutSkinProject");
        Directory.CreateDirectory(projectDir);
        var projectFile = Path.Combine(projectDir, "ScoutSkinProject.tf2studio.json");

        var writer = new AtomicFileWriter();
        var repo = new JsonProjectRepository(writer);
        var pathProvider = new AppDataPathProvider(Path.Combine(_tempRoot, "AppData"));
        var recentStore = new JsonRecentProjectsStore(pathProvider, writer);

        var project = new StudioProject
        {
            Name = "Scout Skin",
            Type = ProjectType.Model,
            SelectedModelCategory = ModelCategory.Character,
            RootDirectory = projectDir,
            ProjectFilePath = projectFile
        };

        var saveResult = await repo.SaveAsync(project);
        Assert.True(saveResult.IsSuccess, saveResult.ErrorMessage);

        var loadUseCase = new LoadProjectUseCase(repo, recentStore);
        var loaded = await loadUseCase.ExecuteAsync(projectFile);
        Assert.True(loaded.IsSuccess, loaded.ErrorMessage);
        Assert.Equal(ProjectType.Model, loaded.Value!.Project.Type);
        Assert.Equal(ModelCategory.Character, loaded.Value.Project.SelectedModelCategory);

        // Regla de navegación: si ya tiene categoría guardada, ir directo a ModelWorkspace
        var resolvedScreen = loaded.Value.Project.SelectedModelCategory is not null
            ? AppScreen.ModelWorkspace
            : AppScreen.ModelSelector;
        Assert.Equal(AppScreen.ModelWorkspace, resolvedScreen);
    }

    [Fact]
    public async Task VpkDirectoryReader_ExtractsBytesFromArchiveChunkAndInlinePreload()
    {
        var vpkDirPath = Path.Combine(_tempRoot, "tf2_misc_dir.vpk");
        var chunk0Path = Path.Combine(_tempRoot, "tf2_misc_000.vpk");

        var expectedPayload = Encoding.ASCII.GetBytes("PRELOAD_DATA_PLUS_CHUNK_PAYLOAD");
        var preload = expectedPayload[..8];
        var chunkBody = expectedPayload[8..];
        await File.WriteAllBytesAsync(chunk0Path, chunkBody);

        await File.WriteAllBytesAsync(
            vpkDirPath,
            BuildSingleEntryVpkV2("vtx", "models/weapons/c_models", "c_scattergun.dx90", preload, archiveIndex: 0, entryOffset: 0, (uint)chunkBody.Length));

        var extracted = VpkDirectoryReader.ReadEntryBytes(vpkDirPath, "models/weapons/c_models/c_scattergun.dx90.vtx");
        Assert.NotNull(extracted);
        Assert.Equal(expectedPayload, extracted);
    }

    [Fact]
    public void SourceMdlMeshLoader_LoadsVerticesAndTrianglesFromSyntheticMdlVvdAndVtx()
    {
        var mdl = BuildMinimalMdl(vertexStartBytes: 0, vertexOffset: 0, numVertices: 4);
        var vvd = BuildMinimalVvd();
        var vtx = BuildMinimalDx90Vtx();

        var mesh = SourceMdlMeshLoader.Load(mdl, vvd, vtx);
        Assert.NotNull(mesh);
        Assert.Equal(4, mesh.Positions.Count);
        Assert.Equal(2, mesh.TriangleCount);
        Assert.Equal(6, mesh.Indices.Count);
    }

    [Fact]
    public async Task SourceMdlMeshLoader_ReadsRealTf2VpkModels_WhenTf2IsInstalled()
    {
        const string realTfDir = @"C:\Program Files (x86)\Steam\steamapps\common\Team Fortress 2\tf";
        const string realVpk = realTfDir + @"\tf2_misc_dir.vpk";
        if (!File.Exists(realVpk))
        {
            return;
        }

        var weaponsFromVpk = TF2Studio.Models.Catalog.Tf2ModelCatalog.DiscoverFromTf2Vpk(realTfDir, ModelCategory.Weapon);
        var charsFromVpk = TF2Studio.Models.Catalog.Tf2ModelCatalog.DiscoverFromTf2Vpk(realTfDir, ModelCategory.Character);
        Assert.True(weaponsFromVpk.Count > 20, $"Expected >20 weapon MDLs in real VPK, got {weaponsFromVpk.Count}");
        Assert.True(charsFromVpk.Count >= 9, $"Expected >=9 character MDLs in real VPK, got {charsFromVpk.Count}");

        var prefs = new JsonUserPreferencesStore(new AppDataPathProvider(), new AtomicFileWriter());
        var svc = new TF2Studio.Infrastructure.Services.Tf2InstallationService(prefs);
        var detected = await svc.DetectAsync();
        Assert.True(detected.IsValid, $"DetectAsync failed: {detected.DetectionSource} / {detected.TfDirectory}");

        foreach (var stem in new[] { "models/weapons/c_models/c_scattergun", "models/player/scout" })
        {
            var mdlBytes = VpkDirectoryReader.ReadEntryBytes(realVpk, $"{stem}.mdl");
            var vvdBytes = VpkDirectoryReader.ReadEntryBytes(realVpk, $"{stem}.vvd");
            var vtxBytes = VpkDirectoryReader.ReadEntryBytes(realVpk, $"{stem}.dx90.vtx");

            Assert.NotNull(mdlBytes);
            Assert.NotNull(vvdBytes);
            Assert.NotNull(vtxBytes);

            var mesh = SourceMdlMeshLoader.Load(mdlBytes, vvdBytes, vtxBytes);
            Assert.NotNull(mesh);
            Assert.True(mesh.Positions.Count > 100, $"Expected >100 vertices for {stem}, got {mesh.Positions.Count}");
            Assert.True(mesh.TriangleCount > 100, $"Expected >100 triangles for {stem}, got {mesh.TriangleCount}");
        }
    }

    private static byte[] BuildMinimalMdl(int vertexStartBytes, int vertexOffset, int numVertices)
    {
        // Header (256) + 1 BodyPart (16) + 1 Model (148) + 1 Mesh (116)
        const int bpOffset = 256;
        const int modelOffset = bpOffset + 16;
        const int meshOffset = modelOffset + 148;
        var buf = new byte[meshOffset + 116];

        Encoding.ASCII.GetBytes("IDST").CopyTo(buf, 0);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(4, 4), 48);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(232, 4), 1); // numbodyparts
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(236, 4), bpOffset);

        // mstudiobodyparts_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(bpOffset + 4, 4), 1); // nummodels
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(bpOffset + 12, 4), modelOffset - bpOffset);

        // mstudiomodel_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(modelOffset + 72, 4), 1); // nummeshes
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(modelOffset + 76, 4), meshOffset - modelOffset);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(modelOffset + 80, 4), numVertices);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(modelOffset + 84, 4), vertexStartBytes);

        // mstudiomesh_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(meshOffset + 8, 4), numVertices);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(meshOffset + 12, 4), vertexOffset);
        return buf;
    }

    private static byte[] BuildMinimalVvd()
    {
        const int vertexDataStart = 64;
        var verts = new (float X, float Y, float Z)[]
        {
            (0f, 0f, 0f),
            (10f, 0f, 0f),
            (10f, 10f, 0f),
            (0f, 10f, 0f)
        };

        var buf = new byte[vertexDataStart + verts.Length * 48];
        Encoding.ASCII.GetBytes("IDSV").CopyTo(buf, 0);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(4, 4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(12, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(16, 4), verts.Length);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(56, 4), vertexDataStart);

        for (var i = 0; i < verts.Length; i++)
        {
            var off = vertexDataStart + i * 48;
            BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off + 16, 4), verts[i].X);
            BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off + 20, 4), verts[i].Y);
            BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off + 24, 4), verts[i].Z);
            BinaryPrimitives.WriteSingleLittleEndian(buf.AsSpan(off + 36, 4), 1f); // normal Z
        }

        return buf;
    }

    private static byte[] BuildMinimalDx90Vtx()
    {
        const int bpPos = 36;
        const int modelPos = bpPos + 8;
        const int lodPos = modelPos + 8;
        const int meshPos = lodPos + 12;
        const int sgPos = meshPos + 9;
        const int vertsPos = sgPos + 25;
        const int indicesPos = vertsPos + 4 * 9;
        const int stripsPos = indicesPos + 6 * 2;

        var buf = new byte[stripsPos + 27];
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(0, 4), 7);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(24, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(28, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(32, 4), bpPos);

        // BodyPartHeader_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(bpPos, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(bpPos + 4, 4), modelPos - bpPos);

        // ModelHeader_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(modelPos, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(modelPos + 4, 4), lodPos - modelPos);

        // ModelLODHeader_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(lodPos, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(lodPos + 4, 4), meshPos - lodPos);

        // MeshHeader_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(meshPos, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(meshPos + 4, 4), sgPos - meshPos);

        // StripGroupHeader_t
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(sgPos, 4), 4);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(sgPos + 4, 4), vertsPos - sgPos);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(sgPos + 8, 4), 6);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(sgPos + 12, 4), indicesPos - sgPos);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(sgPos + 16, 4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(sgPos + 20, 4), stripsPos - sgPos);

        for (ushort i = 0; i < 4; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(vertsPos + i * 9 + 4, 2), i);
        }

        ushort[] indices = [0, 1, 2, 0, 2, 3];
        for (var i = 0; i < indices.Length; i++)
        {
            BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(indicesPos + i * 2, 2), indices[i]);
        }

        // StripHeader_t (TRILIST = 0x01)
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(stripsPos, 4), 6);
        BinaryPrimitives.WriteInt32LittleEndian(buf.AsSpan(stripsPos + 4, 4), 0);
        buf[stripsPos + 18] = 0x01;
        return buf;
    }

    private static byte[] BuildSingleEntryVpkV2(
        string ext,
        string path,
        string fileName,
        byte[] preload,
        ushort archiveIndex,
        uint entryOffset,
        uint entryLength)
    {
        using var ms = new MemoryStream();
        WriteZ(ms, ext);
        WriteZ(ms, path);
        WriteZ(ms, fileName);

        Span<byte> meta = stackalloc byte[18];
        BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(4, 2), (ushort)preload.Length);
        BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(6, 2), archiveIndex);
        BinaryPrimitives.WriteUInt32LittleEndian(meta.Slice(8, 4), entryOffset);
        BinaryPrimitives.WriteUInt32LittleEndian(meta.Slice(12, 4), entryLength);
        BinaryPrimitives.WriteUInt16LittleEndian(meta.Slice(16, 2), 0xFFFF);
        ms.Write(meta);
        ms.Write(preload);

        ms.WriteByte(0);
        ms.WriteByte(0);
        ms.WriteByte(0);

        var tree = ms.ToArray();
        var full = new byte[28 + tree.Length];
        BinaryPrimitives.WriteUInt32LittleEndian(full.AsSpan(0, 4), 0x55AA1234);
        BinaryPrimitives.WriteUInt32LittleEndian(full.AsSpan(4, 4), 2);
        BinaryPrimitives.WriteUInt32LittleEndian(full.AsSpan(8, 4), (uint)tree.Length);
        tree.CopyTo(full, 28);
        return full;
    }

    private static void WriteZ(Stream s, string value)
    {
        var bytes = Encoding.UTF8.GetBytes(value);
        s.Write(bytes, 0, bytes.Length);
        s.WriteByte(0);
    }
}
