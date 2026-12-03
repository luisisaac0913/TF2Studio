using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.Models.Catalog;
using TF2Studio.Models.Entities;
using TF2Studio.Models.Parsing;
using TF2Studio.Models.Services;

namespace TF2Studio.Tests;

public sealed class Phase7ModelModuleTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase7ModelModuleTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase7Tests_{Guid.NewGuid():N}");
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
    public void Catalog_ReturnsAllNineCharactersAndCoreWeapons()
    {
        var characters = Tf2ModelCatalog.GetBaseCatalog(ModelCategory.Character);
        var weapons = Tf2ModelCatalog.GetBaseCatalog(ModelCategory.Weapon);

        Assert.Equal(9, characters.Count);
        Assert.Contains(characters, c => c.RelativeMdlPath == "models/player/scout.mdl");
        Assert.Contains(characters, c => c.RelativeMdlPath == "models/player/spy.mdl");
        Assert.True(weapons.Count >= 12);
        Assert.Contains(weapons, w => w.RelativeMdlPath.Contains("c_rocketlauncher.mdl"));
    }

    [Fact]
    public void MdlHeaderReader_ParsesValidIdstHeaderAndRejectsCorruptData()
    {
        var validBytes = BuildSyntheticIdstMdl("weapons/c_models/c_scattergun.mdl", version: 48, textureCount: 2, bodyParts: 1);
        var info = MdlHeaderReader.Read(validBytes);

        Assert.True(info.IsValid);
        Assert.Equal("IDST", info.Signature);
        Assert.Equal(48, info.Version);
        Assert.Equal("weapons/c_models/c_scattergun.mdl", info.InternalName);
        Assert.Equal(2, info.TextureCount);
        Assert.Equal(1, info.BodyPartCount);
        Assert.True(info.HullMax.X > info.HullMin.X);

        var corrupt = MdlHeaderReader.Read("NOT_AN_MDL_FILE"u8);
        Assert.False(corrupt.IsValid);
    }

    [Fact]
    public async Task Validator_DistinguishesCompleteSourceMdlPackageFromMissingFilesAndRawObj()
    {
        var projDir = Path.Combine(_tempRoot, "ValidPackage");
        var modelDir = Path.Combine(projDir, "models", "weapons", "custom");
        var matDir = Path.Combine(projDir, "materials", "models", "weapons", "custom");
        Directory.CreateDirectory(modelDir);
        Directory.CreateDirectory(matDir);

        await File.WriteAllBytesAsync(
            Path.Combine(modelDir, "my_gun.mdl"),
            BuildSyntheticIdstMdl("weapons/custom/my_gun.mdl", 48, 1, 1));
        await File.WriteAllBytesAsync(Path.Combine(modelDir, "my_gun.dx90.vtx"), [1, 2, 3, 4]);
        await File.WriteAllBytesAsync(Path.Combine(modelDir, "my_gun.vvd"), [5, 6, 7, 8]);
        await File.WriteAllTextAsync(Path.Combine(matDir, "my_gun.vmt"), "\"VertexLitGeneric\" { \"$basetexture\" \"models/weapons/custom/my_gun\" }");
        await File.WriteAllBytesAsync(Path.Combine(matDir, "my_gun.vtf"), [0x56, 0x54, 0x46, 0x00]);

        var ready = Tf2ModelValidator.ValidateProjectDirectory(projDir);
        Assert.Equal(ModelValidationSeverity.Ready, ready.Severity);
        Assert.True(ready.IsTf2Ready);
        Assert.Empty(ready.MissingRequirements);

        // Eliminar .dx90.vtx y verificar detección exacta
        File.Delete(Path.Combine(modelDir, "my_gun.dx90.vtx"));
        var incomplete = Tf2ModelValidator.ValidateProjectDirectory(projDir);
        Assert.Equal(ModelValidationSeverity.Incomplete, incomplete.Severity);
        Assert.False(incomplete.IsTf2Ready);
        Assert.Contains(incomplete.MissingRequirements, m => m.Contains(".dx90.vtx"));

        // Validar .obj fuente
        var objDir = Path.Combine(_tempRoot, "ObjProj", "models", "custom", "weapons");
        Directory.CreateDirectory(objDir);
        await File.WriteAllTextAsync(Path.Combine(objDir, "cube.obj"), """
            v 0 0 0
            v 1 0 0
            v 1 1 0
            v 0 1 0
            f 1 2 3 4
            """);

        var objValidation = Tf2ModelValidator.ValidateProjectDirectory(Path.Combine(_tempRoot, "ObjProj"));
        Assert.Equal(ModelValidationSeverity.Warning, objValidation.Severity);
        Assert.False(objValidation.IsTf2Ready);
        Assert.Contains(objValidation.Details, d => d.Contains("2 triángulos"));
    }

    [Fact]
    public async Task ModelWorkspaceService_ImportsZip_ExportsZip_AndInstallsToTfCustomWithBackup()
    {
        // Crear archivo .zip de mod simulado con estructura Source
        var stagingDir = Path.Combine(_tempRoot, "ModStaging");
        var srcModels = Path.Combine(stagingDir, "MyWeaponMod", "models", "weapons", "c_models");
        var srcMats = Path.Combine(stagingDir, "MyWeaponMod", "materials", "models", "weapons", "c_models");
        Directory.CreateDirectory(srcModels);
        Directory.CreateDirectory(srcMats);

        await File.WriteAllBytesAsync(
            Path.Combine(srcModels, "c_custom_rifle.mdl"),
            BuildSyntheticIdstMdl("weapons/c_models/c_custom_rifle.mdl", 48, 1, 1));
        await File.WriteAllBytesAsync(Path.Combine(srcModels, "c_custom_rifle.dx90.vtx"), [1, 2, 3]);
        await File.WriteAllBytesAsync(Path.Combine(srcModels, "c_custom_rifle.vvd"), [4, 5, 6]);
        await File.WriteAllTextAsync(Path.Combine(srcMats, "c_custom_rifle.vmt"), "\"VertexLitGeneric\" {}");
        await File.WriteAllBytesAsync(Path.Combine(srcMats, "c_custom_rifle.vtf"), [0x56, 0x54, 0x46, 0x00]);

        var inputZip = Path.Combine(_tempRoot, "incoming_mod.zip");
        ZipFile.CreateFromDirectory(stagingDir, inputZip);

        var projectDir = Path.Combine(_tempRoot, "ProjectModel");
        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "Rifle Custom",
            Type = ProjectType.Model,
            SelectedModelCategory = ModelCategory.Weapon,
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "Rifle Custom.tf2studio.json")
        };

        var service = new ModelWorkspaceService();
        var importResult = await service.ImportModelFileAsync(project, inputZip, ModelCategory.Weapon);
        Assert.True(importResult.IsSuccess, importResult.ErrorMessage);
        Assert.Equal(5, importResult.Value!.FilesImported);
        Assert.True(importResult.Value.Validation.IsTf2Ready);

        // Descargar .zip
        var outZip = Path.Combine(_tempRoot, "export", "rifle_custom.zip");
        var exportResult = await service.ExportToZipAsync(project, outZip);
        Assert.True(exportResult.IsSuccess, exportResult.ErrorMessage);
        Assert.Equal(5, exportResult.Value!.FilesPackaged);

        using (var archive = ZipFile.OpenRead(outZip))
        {
            Assert.Contains(archive.Entries, e => e.FullName == "models/weapons/c_models/c_custom_rifle.mdl");
            Assert.Contains(archive.Entries, e => e.FullName == "models/weapons/c_models/c_custom_rifle.dx90.vtx");
            Assert.Contains(archive.Entries, e => e.FullName == "models/weapons/c_models/c_custom_rifle.vvd");
            Assert.Contains(archive.Entries, e => e.FullName == "materials/models/weapons/c_models/c_custom_rifle.vmt");
            Assert.Contains(archive.Entries, e => e.FullName == "materials/models/weapons/c_models/c_custom_rifle.vtf");
        }

        // Incrustar en tf/custom/ y probar sobrescritura con respaldo automático
        var tfDir = Path.Combine(_tempRoot, "Steam", "tf");
        var customDir = Path.Combine(tfDir, "custom");
        var tf2Info = new Tf2InstallationInfo(tfDir, customDir, true, "Test");

        var existingInstallDir = Path.Combine(customDir, "Rifle Custom", "models");
        Directory.CreateDirectory(existingInstallDir);
        await File.WriteAllTextAsync(Path.Combine(existingInstallDir, "old_marker.txt"), "old");

        var firstTry = await service.InstallToTf2CustomAsync(project, tf2Info, overwriteConfirmed: false);
        Assert.True(firstTry.IsFailure);
        Assert.Equal("Model.OverwriteConfirmationRequired", firstTry.ErrorCode);

        var secondTry = await service.InstallToTf2CustomAsync(project, tf2Info, overwriteConfirmed: true);
        Assert.True(secondTry.IsSuccess, secondTry.ErrorMessage);
        Assert.NotNull(secondTry.Value!.BackupDirectory);
        Assert.True(File.Exists(Path.Combine(secondTry.Value.BackupDirectory!, "models", "old_marker.txt")));
        Assert.True(File.Exists(Path.Combine(customDir, "Rifle Custom", "models", "weapons", "c_models", "c_custom_rifle.mdl")));
        Assert.True(File.Exists(Path.Combine(customDir, "Rifle Custom", "materials", "models", "weapons", "c_models", "c_custom_rifle.vtf")));
    }

    private static byte[] BuildSyntheticIdstMdl(string internalName, int version, int textureCount, int bodyParts)
    {
        var data = new byte[256];
        Encoding.ASCII.GetBytes("IDST").CopyTo(data, 0);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(4, 4), version);
        Encoding.ASCII.GetBytes(internalName).CopyTo(data, 12);

        // hull_min & hull_max
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(116, 4), -10f);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(120, 4), -10f);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(124, 4), 0f);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(128, 4), 25f);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(132, 4), 10f);
        BinaryPrimitives.WriteSingleLittleEndian(data.AsSpan(136, 4), 20f);

        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(204, 4), textureCount);
        BinaryPrimitives.WriteInt32LittleEndian(data.AsSpan(232, 4), bodyParts);
        return data;
    }
}

