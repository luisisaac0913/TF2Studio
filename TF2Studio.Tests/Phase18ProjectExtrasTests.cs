using System.Buffers.Binary;
using System.Text;
using TF2Studio.Core.Entities;
using TF2Studio.Core.Enums;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;
using TF2Studio.Infrastructure.FileSystem;
using TF2Studio.Infrastructure.Persistence;

namespace TF2Studio.Tests;

public sealed class Phase18ProjectExtrasTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase18ProjectExtrasTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase18Tests_{Guid.NewGuid():N}");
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

    private static byte[] CreateWavBytes(int sampleRate, int bitsPerSample, int channels, int frameCount)
    {
        var bytesPerSample = bitsPerSample / 8;
        var dataSize = frameCount * channels * bytesPerSample;
        var bytes = new byte[44 + dataSize];
        var span = bytes.AsSpan();

        Encoding.ASCII.GetBytes("RIFF", span[..4]);
        BinaryPrimitives.WriteInt32LittleEndian(span[4..8], 36 + dataSize);
        Encoding.ASCII.GetBytes("WAVE", span[8..12]);

        Encoding.ASCII.GetBytes("fmt ", span[12..16]);
        BinaryPrimitives.WriteInt32LittleEndian(span[16..20], 16);
        BinaryPrimitives.WriteUInt16LittleEndian(span[20..22], 1); // PCM
        BinaryPrimitives.WriteUInt16LittleEndian(span[22..24], (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(span[24..28], sampleRate);
        BinaryPrimitives.WriteInt32LittleEndian(span[28..32], sampleRate * channels * bytesPerSample);
        BinaryPrimitives.WriteUInt16LittleEndian(span[32..34], (ushort)(channels * bytesPerSample));
        BinaryPrimitives.WriteUInt16LittleEndian(span[34..36], (ushort)bitsPerSample);

        Encoding.ASCII.GetBytes("data", span[36..40]);
        BinaryPrimitives.WriteInt32LittleEndian(span[40..44], dataSize);

        for (var i = 0; i < frameCount * channels; i++)
        {
            var offset = 44 + i * bytesPerSample;
            if (bitsPerSample == 16)
            {
                BinaryPrimitives.WriteInt16LittleEndian(span.Slice(offset, 2), (short)(i % 1000));
            }
            else if (bitsPerSample == 24)
            {
                span[offset] = 0x10;
                span[offset + 1] = 0x20;
                span[offset + 2] = 0x30;
            }
        }

        return bytes;
    }

    [Fact]
    public async Task AudioAssetService_ValidatesPcm16_RejectsMp3_AndConverts24Bit48kHzWav()
    {
        var audioService = new Tf2AudioAssetService();
        var projectDir = Path.Combine(_tempRoot, "AudioHud");
        Directory.CreateDirectory(projectDir);
        var project = new StudioProject
        {
            Name = "AudioHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "AudioHud.tf2studio.json")
        };

        // 1. WAV PCM 16-bit 44100 Hz válido
        var validWav = CreateWavBytes(44100, 16, 1, 2205);
        var validInspect = audioService.InspectBytes(validWav);
        Assert.True(validInspect.IsValidWave);
        Assert.True(validInspect.IsTf2Compatible);

        // Vista previa con volumen y pitch distintos genera WAV PCM 16-bit válido en memoria
        var pitchedPreview = audioService.BuildPreviewWavBytes(validWav, volume: 0.5, pitch: 150);
        var previewInspect = audioService.InspectBytes(pitchedPreview);
        Assert.True(previewInspect.IsTf2Compatible);
        Assert.True(previewInspect.DataBytes < validInspect.DataBytes);

        // 2. Archivo MP3 renombrado a .wav debe ser rechazado con aviso claro
        var fakeMp3Path = Path.Combine(_tempRoot, "renamed.wav");
        await File.WriteAllBytesAsync(fakeMp3Path, Encoding.ASCII.GetBytes("ID3\x03\x00\x00\x00\x00\x00\x00" + new string('A', 64)));
        var mp3Result = await audioService.ImportAudioAsync(project, fakeMp3Path, isKillsound: false);
        Assert.True(mp3Result.IsFailure);
        Assert.Contains("MP3", mp3Result.ErrorMessage!, StringComparison.OrdinalIgnoreCase);

        // 3. WAV 24-bit 48000 Hz incompatible -> marcado como incompatible y convertido automáticamente a 16-bit 44100 Hz
        var hiResPath = Path.Combine(_tempRoot, "hires_24_48k.wav");
        await File.WriteAllBytesAsync(hiResPath, CreateWavBytes(48000, 24, 2, 4800));
        var beforeInspect = audioService.InspectFile(hiResPath);
        Assert.True(beforeInspect.IsValidWave);
        Assert.False(beforeInspect.IsTf2Compatible);

        var importedKill = await audioService.ImportAudioAsync(project, hiResPath, isKillsound: true, autoConvertIncompatibleWav: true);
        Assert.True(importedKill.IsSuccess);
        Assert.True(importedKill.Value!.IsTf2Compatible);
        Assert.Equal(16, importedKill.Value.BitsPerSample);
        Assert.Equal(44100, importedKill.Value.SampleRate);

        var savedKillsound = Path.Combine(projectDir, "sound", "ui", "killsound.wav");
        Assert.True(File.Exists(savedKillsound));
        Assert.True(audioService.InspectFile(savedKillsound).IsTf2Compatible);
    }

    [Fact]
    public async Task TransparentViewmodelService_InjectsAndCleansHudLayout_SyncsOpenAmmoDoc_WithoutClobbering()
    {
        var projectDir = Path.Combine(_tempRoot, "VmHud");
        var scriptsDir = Path.Combine(projectDir, "scripts");
        var uiDir = Path.Combine(projectDir, "resource", "ui");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(uiDir);

        File.Copy(ResolveTemplateFile(Path.Combine("scripts", "hudlayout.res")), Path.Combine(scriptsDir, "hudlayout.res"));
        File.Copy(ResolveTemplateFile(Path.Combine("resource", "ui", "hudammoweapons.res")), Path.Combine(uiDir, "hudammoweapons.res"));

        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        var vmService = new TransparentViewmodelService(vdfParser, vdfSerializer);
        var hudService = new HudScreenService(vdfParser, vdfSerializer, new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var project = new StudioProject
        {
            Name = "VmHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "VmHud.tf2studio.json")
        };

        // Simular que el usuario tiene abierta la pantalla Munición (vinculada a scripts/hudlayout.res)
        var ammoDoc = (await hudService.LoadScreenAsync(project, HudScreenCatalog.FindById("ammo")!)).Value!;
        Assert.NotNull(ammoDoc.HudLayoutDocument);

        // Activar viewmodels transparentes con opacidad 0.66 -> maskAlpha = 87 en canal Alfa del .vtf
        var settings = new ViewmodelExtrasSettings
        {
            TransparentViewmodelsEnabled = true,
            TransparentViewmodelOpacity = 0.66
        };
        var applyEnable = await vmService.ApplyAsync(project, settings, ammoDoc.HudLayoutDocument);
        Assert.True(applyEnable.IsSuccess);

        var vtfPath = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails", "tf2studio_refract.vtf");
        var vmtPath = Path.Combine(projectDir, "materials", "vgui", "replay", "thumbnails", "tf2studio_refract.vmt");
        Assert.True(File.Exists(vtfPath));
        Assert.True(File.Exists(vmtPath));

        var vtfBytes = await File.ReadAllBytesAsync(vtfPath);
        Assert.Equal(TF2Studio.HUD.Materials.VtfGenerator.VtfHeaderSize + 16 * 4, vtfBytes.Length);
        Assert.Equal((ushort)4, BinaryPrimitives.ReadUInt16LittleEndian(vtfBytes.AsSpan(16, 2)));
        Assert.Equal((ushort)4, BinaryPrimitives.ReadUInt16LittleEndian(vtfBytes.AsSpan(18, 2)));
        var vtfFlags = BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.AsSpan(20, 4));
        Assert.NotEqual(0u, vtfFlags & TF2Studio.HUD.Materials.VtfGenerator.FlagEightBitAlpha);
        Assert.Equal(
            TF2Studio.HUD.Materials.VtfGenerator.ImageFormatBgra8888,
            BinaryPrimitives.ReadUInt32LittleEndian(vtfBytes.AsSpan(52, 4)));
        for (var p = TF2Studio.HUD.Materials.VtfGenerator.VtfHeaderSize; p < vtfBytes.Length; p += 4)
        {
            // BGRA8888 en disco: B=255, G=128, R=128, A=87
            Assert.Equal((byte)255, vtfBytes[p]);
            Assert.Equal((byte)128, vtfBytes[p + 1]);
            Assert.Equal((byte)128, vtfBytes[p + 2]);
            Assert.Equal((byte)87, vtfBytes[p + 3]);
        }

        var decodedNormal = TF2Studio.HUD.Materials.VtfDecoder.Decode(vtfBytes);
        Assert.Equal((byte)128, decodedNormal.Pixels[0]);
        Assert.Equal((byte)128, decodedNormal.Pixels[1]);
        Assert.Equal((byte)255, decodedNormal.Pixels[2]);
        Assert.Equal((byte)87, decodedNormal.Pixels[3]);

        var vmtText = await File.ReadAllTextAsync(vmtPath);
        Assert.Contains("\"Refract\"", vmtText);
        Assert.Contains("\"%keywords\"\t\t\t\"tf\"", vmtText);
        Assert.Contains("\"$refractamount\"\t\"0.0\"", vmtText);
        Assert.Contains("\"$refracttint\"\t\t\"{255 255 255}\"", vmtText);
        Assert.Contains("\"$refractblur\"\t\t\"0.0\"", vmtText);
        Assert.Contains("\"$scale\"\t\t\t\"[1 1]\"", vmtText);
        Assert.Contains("\"$normalmap\"\t\t\"vgui/replay/thumbnails/tf2studio_refract\"", vmtText);
        Assert.DoesNotContain("\"$translucent\"", vmtText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"$alpha\"", vmtText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("\"$vertexalpha\"", vmtText, StringComparison.OrdinalIgnoreCase);

        // Verificar que la copia en memoria (ammoDoc.HudLayoutDocument) se sincronizó y Guardar en el lienzo NO sobrescribe el bloque
        Assert.NotNull(ammoDoc.HudLayoutDocument!.FirstRootBlock!.FindBlock(TransparentViewmodelService.HudLayoutBlockName));
        ammoDoc.HudLayoutContainer!.XPosRaw = "350";
        ammoDoc.HudLayoutContainer.CanvasX = 350;
        ammoDoc.HudLayoutContainer.BoundsModifiedByUser = true;
        Assert.True((await hudService.SaveScreenAsync(ammoDoc)).IsSuccess);

        var layoutAfterCanvasSave = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(scriptsDir, "hudlayout.res")));
        Assert.NotNull(layoutAfterCanvasSave.FirstRootBlock!.FindBlock("HudWeaponAmmo"));
        Assert.NotNull(layoutAfterCanvasSave.FirstRootBlock.FindBlock("HudPlayerStatus"));
        var vmBlock = layoutAfterCanvasSave.FirstRootBlock.FindBlock(TransparentViewmodelService.HudLayoutBlockName)!;
        Assert.Equal("ImagePanel", vmBlock.GetPropertyValue("ControlName"));
        Assert.Equal("0", vmBlock.GetPropertyValue("xpos"));
        Assert.Equal("0", vmBlock.GetPropertyValue("ypos"));
        Assert.Equal("-100", vmBlock.GetPropertyValue("zpos"));
        Assert.Equal("f0", vmBlock.GetPropertyValue("wide"));
        Assert.Equal("480", vmBlock.GetPropertyValue("tall"));
        Assert.Equal("1", vmBlock.GetPropertyValue("visible"));
        Assert.Equal("1", vmBlock.GetPropertyValue("enabled"));
        Assert.Equal("1", vmBlock.GetPropertyValue("scaleImage"));
        Assert.Equal(TransparentViewmodelService.HudImageReference, vmBlock.GetPropertyValue("image"));
        Assert.Equal("255", vmBlock.GetPropertyValue("alpha"));
        Assert.Equal(
            TransparentViewmodelService.HudLayoutBlockName,
            layoutAfterCanvasSave.FirstRootBlock.Blocks.Last().Key);

        // Al bajar opacidad del arma a 0.30 => maskAlpha en .vtf sube a 178 y hudlayout.res mantiene alpha 255
        settings.TransparentViewmodelOpacity = 0.30;
        Assert.True((await vmService.ApplyAsync(project, settings, ammoDoc.HudLayoutDocument)).IsSuccess);
        var vtfMoreTransparent = await File.ReadAllBytesAsync(vtfPath);
        Assert.Equal((byte)178, vtfMoreTransparent[TF2Studio.HUD.Materials.VtfGenerator.VtfHeaderSize + 3]);
        var layoutMoreTransparent = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(scriptsDir, "hudlayout.res")));
        Assert.Equal("255", layoutMoreTransparent.FirstRootBlock!.FindBlock(TransparentViewmodelService.HudLayoutBlockName)!.GetPropertyValue("alpha"));

        // Desactivar limpia el bloque de hudlayout.res (y del documento abierto) y borra .vmt/.vtf sin dañar otros bloques
        settings.TransparentViewmodelsEnabled = false;
        Assert.True((await vmService.ApplyAsync(project, settings, ammoDoc.HudLayoutDocument)).IsSuccess);
        Assert.Null(ammoDoc.HudLayoutDocument.FirstRootBlock.FindBlock(TransparentViewmodelService.HudLayoutBlockName));

        var layoutAfterDisable = vdfParser.Parse(await File.ReadAllTextAsync(Path.Combine(scriptsDir, "hudlayout.res")));
        Assert.Null(layoutAfterDisable.FirstRootBlock!.FindBlock(TransparentViewmodelService.HudLayoutBlockName));
        Assert.NotNull(layoutAfterDisable.FirstRootBlock.FindBlock("HudWeaponAmmo"));
        Assert.False(File.Exists(vtfPath));
        Assert.False(File.Exists(vmtPath));
    }

    [Fact]
    public async Task CfgGeneratorService_GeneratesBaseAnd9Classes_ResetsSensitivity_AndPreservesUserBinds()
    {
        var projectDir = Path.Combine(_tempRoot, "CfgHud");
        var cfgDir = Path.Combine(projectDir, "cfg");
        Directory.CreateDirectory(cfgDir);

        // Contenido previo del usuario en autoexec.cfg y spy.cfg
        await File.WriteAllTextAsync(Path.Combine(cfgDir, "autoexec.cfg"), """
            // Mi mastercomfig personal
            bind "MOUSE4" "+voicerecord"
            """, Encoding.UTF8);

        await File.WriteAllTextAsync(Path.Combine(cfgDir, "spy.cfg"), """
            // Disfraz rápido previo del usuario
            bind "q" "lastdisguise"
            """, Encoding.UTF8);

        var config = new ProjectExtrasConfig
        {
            Audio = new HitsoundSettings
            {
                HitsoundEnabled = true,
                HitsoundVolume = 0.80,
                HitsoundPitchMin = 120,
                HitsoundPitchMax = 75
            },
            Visual = new ViewmodelExtrasSettings
            {
                TransparentViewmodelsEnabled = true,
                TransparentViewmodelOpacity = 0.65,
                ViewmodelFov = 135,
                UseMinimalViewmodels = true,
                DrawViewmodel = true,
                DesiredFov = 90,
                HudMinmode = true
            },
            Controls = new ClassConfigSettings
            {
                GlobalSensitivity = 2.1,
                ZoomSensitivityRatio = 0.79,
                RawInput = true
            }
        };
        config.Controls.EnsureAllClassesPresent();
        config.Controls.Classes["scout"].OverrideViewmodelFov = true;
        config.Controls.Classes["scout"].ViewmodelFov = 165;
        config.Controls.Classes["spy"].OverrideSensitivity = true;
        config.Controls.Classes["spy"].Sensitivity = 3.8;
        config.Controls.Classes["medic"].AutoHeal = true;

        var cfgService = new Tf2CfgGeneratorService();
        var project = new StudioProject
        {
            Name = "CfgHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, "CfgHud.tf2studio.json")
        };

        var result = await cfgService.GenerateAllAsync(project, config);
        Assert.True(result.IsSuccess);

        var baseCfg = await File.ReadAllTextAsync(Path.Combine(cfgDir, "tf2studio_base.cfg"));
        Assert.Contains("sensitivity \"2.1\"", baseCfg);
        Assert.Contains("zoom_sensitivity_ratio \"0.79\"", baseCfg);
        Assert.Contains("viewmodel_fov \"135\"", baseCfg);
        Assert.Contains("mat_motion_blur_enabled \"1\"", baseCfg);
        Assert.Contains("mat_motion_blur_strength \"0\"", baseCfg);
        Assert.Contains("mat_disable_bloom \"1\"", baseCfg);
        Assert.Contains("mat_hdr_level \"0\"", baseCfg);
        Assert.Contains("mat_colcorrection_disableentities \"1\"", baseCfg);
        Assert.Contains("mat_colorcorrection \"0\"", baseCfg);
        Assert.Contains("tf_dingaling_pitchmindmg \"120\"", baseCfg);

        var autoexecCfg = await File.ReadAllTextAsync(Path.Combine(cfgDir, "autoexec.cfg"));
        Assert.Contains("bind \"MOUSE4\" \"+voicerecord\"", autoexecCfg);
        Assert.Contains("exec tf2studio_autoexec", autoexecCfg);
        Assert.Contains(Tf2CfgGeneratorService.MarkerStart, autoexecCfg);
        Assert.Contains(Tf2CfgGeneratorService.MarkerEnd, autoexecCfg);

        // Ejecutar segunda vez no debe duplicar bloques ni binds
        Assert.True((await cfgService.GenerateAllAsync(project, config)).IsSuccess);
        var autoexecSecondRun = await File.ReadAllTextAsync(Path.Combine(cfgDir, "autoexec.cfg"));
        Assert.Equal(1, CountOccurrences(autoexecSecondRun, Tf2CfgGeneratorService.MarkerStart));

        foreach (var classKey in ClassConfigSettings.AllTf2Classes)
        {
            var classPath = Path.Combine(cfgDir, $"{classKey}.cfg");
            Assert.True(File.Exists(classPath), $"Falta {classKey}.cfg");
            var classContent = await File.ReadAllTextAsync(classPath);
            Assert.Contains("exec tf2studio_base", classContent);
        }

        // Spy conserva bind previo + ejecuta tf2studio_base antes de su sensibilidad 3.8
        var spyCfg = await File.ReadAllTextAsync(Path.Combine(cfgDir, "spy.cfg"));
        Assert.Contains("bind \"q\" \"lastdisguise\"", spyCfg);
        Assert.True(spyCfg.IndexOf("exec tf2studio_base", StringComparison.Ordinal) <
                    spyCfg.IndexOf("sensitivity \"3.8\"", StringComparison.Ordinal));

        // Scout ejecuta tf2studio_base (volviendo a sensitivity 2.1), aplica viewmodel_fov 165 y no hereda 3.8 de Spy
        var scoutCfg = await File.ReadAllTextAsync(Path.Combine(cfgDir, "scout.cfg"));
        Assert.Contains("exec tf2studio_base", scoutCfg);
        Assert.Contains("viewmodel_fov \"165\"", scoutCfg);
        Assert.DoesNotContain("3.8", scoutCfg);

        var medicCfg = await File.ReadAllTextAsync(Path.Combine(cfgDir, "medic.cfg"));
        Assert.Contains("tf_medigun_autoheal \"1\"", medicCfg);
    }

    [Fact]
    public async Task ProjectJsonAndPackaging_PersistsExtras_AndCopiesCfgAndSoundInExportAndInstall()
    {
        var projectDir = Path.Combine(_tempRoot, "PackHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        Directory.CreateDirectory(Path.Combine(projectDir, "scripts"));
        await File.WriteAllTextAsync(Path.Combine(projectDir, "info.vdf"), "\"PackHud\"\n{\n\t\"ui_version\"\t\"3\"\n}\n");
        File.Copy(ResolveTemplateFile(Path.Combine("scripts", "hudlayout.res")), Path.Combine(projectDir, "scripts", "hudlayout.res"));

        var repo = new JsonProjectRepository(new AtomicFileWriter());
        var projectFile = Path.Combine(projectDir, "PackHud.tf2studio.json");

        // Compatibilidad hacia atrás: JSON antiguo sin "extras"
        await File.WriteAllTextAsync(projectFile, """
            {
              "name": "PackHud",
              "type": "hud",
              "rootDirectory": "dummy"
            }
            """);
        var legacyLoaded = await repo.LoadAsync(projectFile);
        Assert.True(legacyLoaded.IsSuccess);
        Assert.Null(legacyLoaded.Value!.Extras);

        // Guardar Extras y recargar
        var project = new StudioProject
        {
            Name = "PackHud",
            Type = ProjectType.Hud,
            RootDirectory = projectDir,
            ProjectFilePath = projectFile,
            Extras = new ProjectExtrasConfig
            {
                Audio = new HitsoundSettings { HitsoundWavPath = Tf2AudioAssetService.HitsoundRelativePath, HitsoundVolume = 0.9 },
                Visual = new ViewmodelExtrasSettings { TransparentViewmodelsEnabled = true, TransparentViewmodelOpacity = 0.6 },
                Controls = new ClassConfigSettings { GlobalSensitivity = 1.8 }
            }
        };
        Assert.True((await repo.SaveAsync(project)).IsSuccess);
        var reloaded = (await repo.LoadAsync(projectFile)).Value!;
        Assert.NotNull(reloaded.Extras);
        Assert.Equal(0.9, reloaded.Extras!.Audio.HitsoundVolume, precision: 2);
        Assert.True(reloaded.Extras.Visual.TransparentViewmodelsEnabled);
        Assert.Equal(1.8, reloaded.Extras.Controls.GlobalSensitivity, precision: 2);

        // Generar assets reales (sound/ hitsound + killsound, cfg/, materials/, hudlayout.res)
        var audioService = new Tf2AudioAssetService();
        var tempWav = Path.Combine(_tempRoot, "ding.wav");
        await File.WriteAllBytesAsync(tempWav, CreateWavBytes(44100, 16, 1, 1000));
        Assert.True((await audioService.ImportAudioAsync(project, tempWav, isKillsound: false)).IsSuccess);
        Assert.True((await audioService.ImportAudioAsync(project, tempWav, isKillsound: true)).IsSuccess);

        var vdfParser = new VdfParser();
        var vdfSerializer = new VdfSerializer();
        Assert.True((await new TransparentViewmodelService(vdfParser, vdfSerializer).ApplyAsync(project, project.Extras.Visual)).IsSuccess);
        Assert.True((await new Tf2CfgGeneratorService().GenerateAllAsync(project, project.Extras)).IsSuccess);

        var hudService = new HudScreenService(vdfParser, vdfSerializer, new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var exportParent = Path.Combine(_tempRoot, "ExportOut");
        var exportResult = await hudService.ExportHudAsync(project, exportParent);
        Assert.True(exportResult.IsSuccess);
        Assert.True(File.Exists(Path.Combine(exportParent, "PackHud", "sound", "ui", "hitsound.wav")));
        Assert.True(File.Exists(Path.Combine(exportParent, "PackHud", "sound", "ui", "killsound.wav")));
        Assert.True(File.Exists(Path.Combine(exportParent, "PackHud", "cfg", "tf2studio_base.cfg")));
        Assert.True(File.Exists(Path.Combine(exportParent, "PackHud", "cfg", "scout.cfg")));
        Assert.True(File.Exists(Path.Combine(exportParent, "PackHud", "materials", "vgui", "replay", "thumbnails", "tf2studio_refract.vmt")));

        // Simular tf/cfg/autoexec.cfg real y otra carpeta en tf/custom/ con cfg/autoexec.cfg
        var tfRoot = Path.Combine(_tempRoot, "tf_root");
        var tfCfgDir = Path.Combine(tfRoot, "cfg");
        var customDir = Path.Combine(tfRoot, "custom");
        Directory.CreateDirectory(tfCfgDir);
        Directory.CreateDirectory(Path.Combine(customDir, "A_OtherCfgMod", "cfg"));
        var tfAutoexecPath = Path.Combine(tfCfgDir, "autoexec.cfg");
        await File.WriteAllTextAsync(tfAutoexecPath, "bind \"k\" \"explode\"\n", Encoding.UTF8);
        await File.WriteAllTextAsync(Path.Combine(customDir, "A_OtherCfgMod", "cfg", "autoexec.cfg"), "// otro mod\n", Encoding.UTF8);

        var installResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(installResult.IsSuccess);
        Assert.True(File.Exists(Path.Combine(customDir, "PackHud", "sound", "ui", "hitsound.wav")));
        Assert.True(File.Exists(Path.Combine(customDir, "PackHud", "sound", "ui", "killsound.wav")));
        Assert.True(File.Exists(Path.Combine(customDir, "PackHud", "cfg", "autoexec.cfg")));
        Assert.True(File.Exists(Path.Combine(customDir, "PackHud", "cfg", "spy.cfg")));
        Assert.Contains(installResult.Value!.Warnings, w => w.Contains("autoexec.cfg", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(installResult.Value.Warnings, w => w.Contains("A_OtherCfgMod", StringComparison.OrdinalIgnoreCase));

        // Asegurar ejecución limpia en tf/cfg/autoexec.cfg conservando binds previos
        Assert.True((await hudService.EnsureTfAutoexecExecAsync(tfAutoexecPath)).IsSuccess);
        var updatedTfAutoexec = await File.ReadAllTextAsync(tfAutoexecPath);
        Assert.Contains("bind \"k\" \"explode\"", updatedTfAutoexec);
        Assert.Contains("exec tf2studio_autoexec", updatedTfAutoexec);
        Assert.True(hudService.InspectAutoexecConflicts(customDir, project.Name).TfCfgAutoexecAlreadyExecsTf2Studio);
        Assert.True(File.Exists(Path.Combine(customDir, "PackHud", "cfg", "spy.cfg")));

        // Validar advertencia informativa si sound/ui/killsound.wav tiene formato incompatible (24-bit 48 kHz)
        await File.WriteAllBytesAsync(
            Path.Combine(projectDir, "sound", "ui", "killsound.wav"),
            CreateWavBytes(48000, 24, 1, 480));
        var validation = await hudService.ValidateHudForExportAsync(project);
        Assert.True(validation.IsValid);
        Assert.Contains(validation.Warnings, w => w.Contains("killsound.wav", StringComparison.OrdinalIgnoreCase));

        // Quitar hitsound y killsound del proyecto debe borrar sound/ui/*.wav y limpiar tf/custom/<hud>/sound/ui/ al reinstalar
        Assert.True(audioService.DeleteProjectAudio(project, isKillsound: false));
        Assert.True(audioService.DeleteProjectAudio(project, isKillsound: true));
        Assert.False(File.Exists(Path.Combine(projectDir, "sound", "ui", "hitsound.wav")));
        Assert.False(File.Exists(Path.Combine(projectDir, "sound", "ui", "killsound.wav")));

        var reinstallResult = await hudService.InstallToCustomAsync(project, customDir);
        Assert.True(reinstallResult.IsSuccess);
        Assert.False(File.Exists(Path.Combine(customDir, "PackHud", "sound", "ui", "hitsound.wav")));
        Assert.False(File.Exists(Path.Combine(customDir, "PackHud", "sound", "ui", "killsound.wav")));
    }

    private static int CountOccurrences(string text, string value)
    {
        var count = 0;
        var idx = 0;
        while ((idx = text.IndexOf(value, idx, StringComparison.Ordinal)) >= 0)
        {
            count++;
            idx += value.Length;
        }

        return count;
    }
}

