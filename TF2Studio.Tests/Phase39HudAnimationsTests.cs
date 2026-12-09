using System.Text;
using System.Text.Json;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase39HudAnimationsTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase39HudAnimationsTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase39Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private StudioProject CreateTempProject(string name = "AnimTestHud")
    {
        var root = Path.Combine(_tempRoot, name);
        Directory.CreateDirectory(root);
        return new StudioProject
        {
            Name = name,
            RootDirectory = root
        };
    }

    [Fact]
    public async Task ApplyAsync_RegistersCustomManifestBeforeTf_PreservesThirdParty_AndNeverModifiesTfScript()
    {
        var project = CreateTempProject();
        var scriptsDir = Path.Combine(project.RootDirectory, "scripts");
        Directory.CreateDirectory(scriptsDir);

        var manifestPath = Path.Combine(scriptsDir, "hudanimations_manifest.txt");
        const string initialManifest = """
            // Manifest personalizado previo
            hudanimations_manifest
            {
            	"file"		"scripts/hudanimations.txt"
            	"file"		"scripts/hudanimations_community.txt"
            	"file"		"scripts/hudanimations_custom.txt"
            	"file"		"scripts/hudanimations_tf.txt"
            	"file"		"scripts/hudanimations_custom.txt"
            }
            """;
        await File.WriteAllTextAsync(manifestPath, initialManifest, new UTF8Encoding(false));

        var tfScriptPath = Path.Combine(scriptsDir, "hudanimations_tf.txt");
        const string sentinelTfContent = "// SENTINEL TF2 SCRIPT\nevent HudHealthDyingPulse\n{\n}\n";
        await File.WriteAllTextAsync(tfScriptPath, sentinelTfContent, new UTF8Encoding(false));

        var settings = new HudAnimationsSettings
        {
            LowHealth =
            {
                Enabled = true,
                TargetFgColorRgba = "255 32 32 255",
                BaseFgColorRgba = "235 226 202 255"
            }
        };

        var service = new HudAnimationsService();
        var first = await service.ApplyAsync(project, settings);
        var second = await service.ApplyAsync(project, settings);

        Assert.True(first.IsSuccess, first.ErrorMessage);
        Assert.True(second.IsSuccess, second.ErrorMessage);

        // Verifica que hudanimations_tf.txt jamás sea modificado
        Assert.Equal(sentinelTfContent, await File.ReadAllTextAsync(tfScriptPath));

        var manifestRaw = await File.ReadAllTextAsync(manifestPath);
        Assert.Contains("// Manifest personalizado previo", manifestRaw, StringComparison.Ordinal);

        var parsedManifest = new VdfParser().Parse(manifestRaw);
        var files = parsedManifest.FirstRootBlock!.Properties
            .Where(p => string.Equals(p.Key, "file", StringComparison.OrdinalIgnoreCase))
            .Select(p => p.Value)
            .ToList();

        Assert.Single(files, f => string.Equals(f, "scripts/hudanimations_custom.txt", StringComparison.OrdinalIgnoreCase));
        Assert.Contains("scripts/hudanimations_community.txt", files, StringComparer.OrdinalIgnoreCase);

        var customIdx = files.FindIndex(f => string.Equals(f, "scripts/hudanimations_custom.txt", StringComparison.OrdinalIgnoreCase));
        var tfIdx = files.FindIndex(f => string.Equals(f, "scripts/hudanimations_tf.txt", StringComparison.OrdinalIgnoreCase));
        Assert.True(customIdx >= 0 && tfIdx >= 0 && customIdx < tfIdx,
            $"customIdx ({customIdx}) debe ir estrictamente antes de tfIdx ({tfIdx}).");

        // Verifica escritura sin BOM para TF2
        var manifestBytes = await File.ReadAllBytesAsync(manifestPath);
        Assert.False(manifestBytes.Length >= 3 && manifestBytes[0] == 0xEF && manifestBytes[1] == 0xBB && manifestBytes[2] == 0xBF);
    }

    [Fact]
    public async Task ApplyAsync_SerializesAndRoundTripsAllFourEventPairs_Losslessly()
    {
        var project = CreateTempProject();
        var service = new HudAnimationsService();

        var settings = new HudAnimationsSettings
        {
            LowHealth = new HudAnimationStateSettings
            {
                Enabled = true,
                TargetFgColorRgba = "255 40 40 255",
                BaseFgColorRgba = "235 226 202 255",
                AnimateBgColor = true,
                TargetBgColorRgba = "180 0 0 140",
                BaseBgColorRgba = "0 0 0 0",
                AnimateAlpha = true,
                MinAlpha = 110,
                MaxAlpha = 255,
                PulseDurationSeconds = 0.30,
                Interpolation = HudAnimationInterpolation.Accel
            },
            Overheal = new HudAnimationStateSettings
            {
                Enabled = true,
                TargetFgColorRgba = "90 220 255 255",
                BaseFgColorRgba = "235 226 202 255",
                AnimateBgColor = false,
                AnimateAlpha = true,
                MinAlpha = 180,
                MaxAlpha = 255,
                PulseDurationSeconds = 0.50,
                Interpolation = HudAnimationInterpolation.Deaccel
            },
            LowAmmo = new HudAnimationStateSettings
            {
                Enabled = true,
                TargetFgColorRgba = "255 160 0 255",
                BaseFgColorRgba = "235 226 202 255",
                AnimateBgColor = true,
                TargetBgColorRgba = "120 40 0 90",
                BaseBgColorRgba = "0 0 0 0",
                AnimateAlpha = true,
                MinAlpha = 130,
                MaxAlpha = 255,
                PulseDurationSeconds = 0.25,
                Interpolation = HudAnimationInterpolation.Linear
            },
            MedicCharged = new HudAnimationStateSettings
            {
                Enabled = true,
                TargetFgColorRgba = "0 255 180 255",
                BaseFgColorRgba = "235 226 202 255",
                AnimateBgColor = false,
                AnimateAlpha = false,
                MinAlpha = 200,
                MaxAlpha = 255,
                PulseDurationSeconds = 0.60,
                Interpolation = HudAnimationInterpolation.Linear
            }
        };

        var applyResult = await service.ApplyAsync(project, settings);
        Assert.True(applyResult.IsSuccess, applyResult.ErrorMessage);

        var customPath = Path.Combine(project.RootDirectory, "scripts", "hudanimations_custom.txt");
        Assert.True(File.Exists(customPath));
        var content = await File.ReadAllTextAsync(customPath);

        foreach (var expectedEvent in new[]
        {
            "event HudHealthDyingPulse",
            "event HudHealthDyingPulseLoop",
            "event HudHealthDyingPulseStop",
            "event HudHealthBonusPulse",
            "event HudHealthBonusPulseLoop",
            "event HudHealthBonusPulseStop",
            "event HudLowAmmoPulse",
            "event HudLowAmmoPulseLoop",
            "event HudLowAmmoPulseStop",
            "event HudMedicCharged",
            "event HudMedicChargedLoop",
            "event HudMedicChargedStop"
        })
        {
            Assert.Contains(expectedEvent, content, StringComparison.Ordinal);
        }

        Assert.DoesNotContain("PlayerStatusHealthBonusImage\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("PlayerStatusHealthBonusImage\tAlpha", content, StringComparison.Ordinal);
        Assert.Contains("PlayerStatusHealthValue\tFgColor", content, StringComparison.Ordinal);
        Assert.DoesNotContain("PlayerStatusHealthValue\tAlpha", content, StringComparison.Ordinal);
        Assert.Contains("AmmoInClip\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("AmmoInReserve\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("AmmoNoClip\tFgColor", content, StringComparison.Ordinal);
        Assert.DoesNotContain("AmmoInClip\tAlpha", content, StringComparison.Ordinal);
        Assert.DoesNotContain("HudWeaponLowAmmoImage\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("HudWeaponLowAmmoImage\tAlpha", content, StringComparison.Ordinal);
        Assert.Contains("ChargeLabel\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("IndividualChargesLabel\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("ChargeMeter\tFgColor", content, StringComparison.Ordinal);
        Assert.Contains("Accel", content, StringComparison.Ordinal);
        Assert.Contains("Deaccel", content, StringComparison.Ordinal);

        // Round-trip: cargar desde disco en una instancia limpia
        var reloaded = new HudAnimationsSettings();
        var loadResult = service.LoadFromProject(project.RootDirectory, reloaded);
        Assert.True(loadResult.IsSuccess);
        Assert.True(loadResult.Value);

        Assert.True(reloaded.LowHealth.Enabled);
        Assert.Equal("255 40 40 255", reloaded.LowHealth.TargetFgColorRgba);
        Assert.Equal("235 226 202 255", reloaded.LowHealth.BaseFgColorRgba);
        Assert.True(reloaded.LowHealth.AnimateBgColor);
        Assert.Equal("180 0 0 140", reloaded.LowHealth.TargetBgColorRgba);
        Assert.True(reloaded.LowHealth.AnimateAlpha);
        Assert.Equal(110, reloaded.LowHealth.MinAlpha);
        Assert.Equal(255, reloaded.LowHealth.MaxAlpha);
        Assert.Equal(0.30, reloaded.LowHealth.PulseDurationSeconds, precision: 3);
        Assert.Equal(HudAnimationInterpolation.Accel, reloaded.LowHealth.Interpolation);

        Assert.True(reloaded.Overheal.Enabled);
        Assert.Equal(HudAnimationInterpolation.Deaccel, reloaded.Overheal.Interpolation);
        Assert.Equal("90 220 255 255", reloaded.Overheal.TargetFgColorRgba);

        Assert.True(reloaded.LowAmmo.Enabled);
        Assert.Equal("255 160 0 255", reloaded.LowAmmo.TargetFgColorRgba);

        Assert.True(reloaded.MedicCharged.Enabled);
        Assert.False(reloaded.MedicCharged.AnimateAlpha);
        Assert.Equal("0 255 180 255", reloaded.MedicCharged.TargetFgColorRgba);
        Assert.Equal(0.60, reloaded.MedicCharged.PulseDurationSeconds, precision: 3);
    }

    [Fact]
    public async Task ApplyAsync_PreservesUnmanagedCustomEvents_AndCleanlyRemovesDisabledManagedEvents()
    {
        var project = CreateTempProject();
        var scriptsDir = Path.Combine(project.RootDirectory, "scripts");
        Directory.CreateDirectory(scriptsDir);

        var customPath = Path.Combine(scriptsDir, "hudanimations_custom.txt");
        const string preExisting = """
            // Comentario manual previo del HUD
            event CustomThirdPartyAlert
            {
            	Animate	MyAlertPanel	Alpha	"255"	Linear	0.0	0.2
            	Animate	MyAlertPanel	Alpha	"0"	Linear	0.2	0.2
            }

            event HudHealthDyingPulse
            {
            	Animate	PlayerStatusHealthValue	FgColor	"200 10 10 255"	Linear	0.0	0.1
            	RunEvent	HudHealthDyingPulseLoop	0.2
            }

            event HudHealthDyingPulseLoop
            {
            	RunEvent	HudHealthDyingPulse	0.0
            }

            event HudHealthDyingPulseStop
            {
            	StopEvent	HudHealthDyingPulse	0.0
            	StopEvent	HudHealthDyingPulseLoop	0.0
            }
            """;
        await File.WriteAllTextAsync(customPath, preExisting, new UTF8Encoding(false));

        var service = new HudAnimationsService();
        var loaded = new HudAnimationsSettings();
        var loadResult = service.LoadFromProject(project.RootDirectory, loaded);
        Assert.True(loadResult.IsSuccess);
        Assert.True(loaded.LowHealth.Enabled);
        Assert.Equal("200 10 10 255", loaded.LowHealth.TargetFgColorRgba);

        // Desactivar LowHealth manteniendo CustomThirdPartyAlert
        loaded.LowHealth.Enabled = false;
        var applyDisabled = await service.ApplyAsync(project, loaded);
        Assert.True(applyDisabled.IsSuccess, applyDisabled.ErrorMessage);

        Assert.True(File.Exists(customPath));
        var afterDisable = await File.ReadAllTextAsync(customPath);
        Assert.Contains("// Comentario manual previo del HUD", afterDisable, StringComparison.Ordinal);
        Assert.Contains("event CustomThirdPartyAlert", afterDisable, StringComparison.Ordinal);
        Assert.DoesNotContain("HudHealthDyingPulse", afterDisable, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ApplyAsync_DeletesEmptyCustomScriptAndStripsManifest_WhenAllDisabledWithoutThirdPartyEvents()
    {
        var project = CreateTempProject();
        var service = new HudAnimationsService();

        var settings = new HudAnimationsSettings
        {
            LowAmmo =
            {
                Enabled = true,
                TargetFgColorRgba = "255 140 0 255"
            }
        };

        await service.ApplyAsync(project, settings);

        var customPath = Path.Combine(project.RootDirectory, "scripts", "hudanimations_custom.txt");
        var manifestPath = Path.Combine(project.RootDirectory, "scripts", "hudanimations_manifest.txt");
        Assert.True(File.Exists(customPath));
        Assert.True(File.Exists(manifestPath));

        settings.LowAmmo.Enabled = false;
        var cleanup = await service.ApplyAsync(project, settings);
        Assert.True(cleanup.IsSuccess, cleanup.ErrorMessage);

        Assert.False(File.Exists(customPath));
        Assert.True(File.Exists(manifestPath));
        var manifestRaw = await File.ReadAllTextAsync(manifestPath);
        Assert.DoesNotContain("hudanimations_custom.txt", manifestRaw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("scripts/hudanimations.txt", manifestRaw, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("scripts/hudanimations_tf.txt", manifestRaw, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ExportAndInstall_IncludeGeneratedHudAnimationsAndManifest()
    {
        var project = CreateTempProject("AnimExportHud");
        await File.WriteAllTextAsync(
            Path.Combine(project.RootDirectory, "info.vdf"),
            "\"AnimExportHud\"\n{\n\t\"ui_version\"\t\"3\"\n}\n",
            new UTF8Encoding(false));

        var animService = new HudAnimationsService();
        var settings = new HudAnimationsSettings
        {
            LowHealth =
            {
                Enabled = true,
                TargetFgColorRgba = "255 50 50 255",
                BaseFgColorRgba = "235 226 202 255"
            },
            MedicCharged =
            {
                Enabled = true,
                TargetFgColorRgba = "0 255 200 255",
                BaseFgColorRgba = "235 226 202 255"
            }
        };

        var animResult = await animService.ApplyAsync(project, settings);
        Assert.True(animResult.IsSuccess, animResult.ErrorMessage);

        var vdfParser = new VdfParser();
        var screenService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));
        var exportParent = Path.Combine(_tempRoot, "Exports");
        var customDir = Path.Combine(_tempRoot, "tf", "custom");

        var exportResult = await screenService.ExportHudAsync(project, exportParent);
        Assert.True(exportResult.IsSuccess, exportResult.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(exportParent, project.Name, "scripts", "hudanimations_custom.txt")));
        Assert.True(File.Exists(Path.Combine(exportParent, project.Name, "scripts", "hudanimations_manifest.txt")));

        var installResult = await screenService.InstallToCustomAsync(project, customDir);
        Assert.True(installResult.IsSuccess, installResult.ErrorMessage);
        Assert.True(File.Exists(Path.Combine(customDir, project.Name, "scripts", "hudanimations_custom.txt")));
        Assert.True(File.Exists(Path.Combine(customDir, project.Name, "scripts", "hudanimations_manifest.txt")));
    }

    [Fact]
    public void ProjectExtrasConfig_RoundTripsAnimationsThroughJsonAndClone()
    {
        var config = new ProjectExtrasConfig
        {
            Animations = new HudAnimationsSettings
            {
                LowHealth = new HudAnimationStateSettings
                {
                    Enabled = true,
                    TargetFgColorRgba = "255 10 10 255",
                    BaseFgColorRgba = "235 226 202 255",
                    AnimateBgColor = true,
                    TargetBgColorRgba = "120 0 0 180",
                    BaseBgColorRgba = "0 0 0 0",
                    AnimateAlpha = true,
                    MinAlpha = 100,
                    MaxAlpha = 250,
                    PulseDurationSeconds = 0.35,
                    Interpolation = HudAnimationInterpolation.Deaccel
                }
            }
        };

        var cloned = config.Clone();
        var json = JsonSerializer.Serialize(cloned);
        var restored = JsonSerializer.Deserialize<ProjectExtrasConfig>(json)!;

        Assert.True(restored.Animations.LowHealth.Enabled);
        Assert.Equal("255 10 10 255", restored.Animations.LowHealth.TargetFgColorRgba);
        Assert.Equal("120 0 0 180", restored.Animations.LowHealth.TargetBgColorRgba);
        Assert.Equal(100, restored.Animations.LowHealth.MinAlpha);
        Assert.Equal(250, restored.Animations.LowHealth.MaxAlpha);
        Assert.Equal(0.35, restored.Animations.LowHealth.PulseDurationSeconds, precision: 3);
        Assert.Equal(HudAnimationInterpolation.Deaccel, restored.Animations.LowHealth.Interpolation);
    }

    [Fact]
    public void LoadDefaultsFromTemplate_MatchesRealDefaultTf2ScriptsAndColors()
    {
        var service = new HudAnimationsService();
        var loadedDefaults = service.LoadDefaultsFromTemplate();

        Assert.False(loadedDefaults.HasAnyEnabled);

        Assert.Equal(0.25, loadedDefaults.LowHealth.PulseDurationSeconds, precision: 3);
        Assert.Equal("117 107 94 255", loadedDefaults.LowHealth.BaseFgColorRgba);
        Assert.Equal("117 107 94 255", loadedDefaults.LowHealth.TargetFgColorRgba);
        Assert.False(loadedDefaults.LowHealth.AnimateBgColor);
        Assert.True(loadedDefaults.LowHealth.AnimateAlpha);
        Assert.Equal(0, loadedDefaults.LowHealth.MinAlpha);
        Assert.Equal(255, loadedDefaults.LowHealth.MaxAlpha);

        Assert.Equal(0.40, loadedDefaults.Overheal.PulseDurationSeconds, precision: 3);
        Assert.Equal("117 107 94 255", loadedDefaults.Overheal.BaseFgColorRgba);
        Assert.False(loadedDefaults.Overheal.AnimateBgColor);
        Assert.True(loadedDefaults.Overheal.AnimateAlpha);
        Assert.Equal(0, loadedDefaults.Overheal.MinAlpha);
        Assert.Equal(255, loadedDefaults.Overheal.MaxAlpha);

        Assert.Equal(0.25, loadedDefaults.LowAmmo.PulseDurationSeconds, precision: 3);
        Assert.Equal("235 226 202 255", loadedDefaults.LowAmmo.BaseFgColorRgba);
        Assert.False(loadedDefaults.LowAmmo.AnimateBgColor);
        Assert.True(loadedDefaults.LowAmmo.AnimateAlpha);
        Assert.Equal(0, loadedDefaults.LowAmmo.MinAlpha);
        Assert.Equal(255, loadedDefaults.LowAmmo.MaxAlpha);

        Assert.Equal(0.60, loadedDefaults.MedicCharged.PulseDurationSeconds, precision: 3);
        Assert.Equal("235 226 202 255", loadedDefaults.MedicCharged.BaseFgColorRgba);
        Assert.Equal("46 43 42 255", loadedDefaults.MedicCharged.TargetFgColorRgba);
        Assert.False(loadedDefaults.MedicCharged.AnimateBgColor);
        Assert.False(loadedDefaults.MedicCharged.AnimateAlpha);
    }

    [Fact]
    public void BuildUpdatedManifestContent_SeparatesEveryFileEntryOnOwnLine_AndRepairsFusedLines()
    {
        var service = new HudAnimationsService();

        const string defaultTemplateManifest = "hudanimations_manifest\r\n{\r\n\r\n\t\"file\"\t\t\"scripts/hudanimations.txt\"\r\n\t\"file\"\t\t\"scripts/hudanimations_tf.txt\"\r\n}\r\n";
        var updated = service.BuildUpdatedManifestContent(defaultTemplateManifest, includeCustomScript: true);
        var updatedLines = updated
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var fileLines = updatedLines.Where(l => l.StartsWith("\"file\"", StringComparison.OrdinalIgnoreCase)).ToList();
        Assert.Equal(3, fileLines.Count);
        Assert.Contains("scripts/hudanimations.txt", fileLines[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("scripts/hudanimations_custom.txt", fileLines[1], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("scripts/hudanimations_tf.txt", fileLines[2], StringComparison.OrdinalIgnoreCase);

        // Repara un manifest fusionado previamente (caso detectado en tf/custom/dada)
        const string fusedManifest = "hudanimations_manifest\r\n{\r\n\t\"file\"\t\t\"scripts/hudanimations.txt\"\r\n\t\"file\"\t\t\"scripts/hudanimations_custom.txt\"\t\t\t\"file\"\t\t\"scripts/hudanimations_tf.txt\"\r\n}\r\n";
        var repairedKeep = service.BuildUpdatedManifestContent(fusedManifest, includeCustomScript: true);
        var repairedKeepFileLines = repairedKeep
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("\"file\"", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Equal(3, repairedKeepFileLines.Count);

        var repairedRemove = service.BuildUpdatedManifestContent(fusedManifest, includeCustomScript: false);
        var repairedRemoveFileLines = repairedRemove
            .Replace("\r\n", "\n", StringComparison.Ordinal)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(l => l.StartsWith("\"file\"", StringComparison.OrdinalIgnoreCase))
            .ToList();
        Assert.Equal(2, repairedRemoveFileLines.Count);
        Assert.Contains("scripts/hudanimations.txt", repairedRemoveFileLines[0], StringComparison.OrdinalIgnoreCase);
        Assert.Contains("scripts/hudanimations_tf.txt", repairedRemoveFileLines[1], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task HudScreenParser_UpdatesFgColorWithoutInjectingConflictingOverride_OnHealthLabel()
    {
        var project = CreateTempProject("HealthFgNoOverride");
        var uiDir = Path.Combine(project.RootDirectory, "resource", "ui");
        Directory.CreateDirectory(uiDir);
        var resPath = Path.Combine(uiDir, "hudplayerhealth.res");
        await File.WriteAllTextAsync(resPath, """
            "Resource/UI/HudPlayerHealth.res"
            {
            	"HudPlayerHealth"
            	{
            		"ControlName"	"EditablePanel"
            		"fieldName"		"HudPlayerHealth"
            		"xpos"			"0"
            		"ypos"			"r120"
            		"wide"			"250"
            		"tall"			"120"
            		"visible"		"1"
            		"enabled"		"1"
            	}
            	"PlayerStatusHealthValue"
            	{
            		"ControlName"	"CExLabel"
            		"fieldName"		"PlayerStatusHealthValue"
            		"xpos"			"76"
            		"ypos"			"52"
            		"wide"			"50"
            		"tall"			"18"
            		"visible"		"1"
            		"enabled"		"1"
            		"labelText"		"%Health%"
            		"fgcolor"		"TanDark"
            	}
            }
            """, new UTF8Encoding(false));

        var vdfParser = new VdfParser();
        var screenService = new HudScreenService(
            vdfParser,
            new VdfSerializer(),
            new HudScreenParser(vdfParser, new VguiLayoutResolver()));

        var screenDef = HudScreenCatalog.FindById("health")!;
        var load = await screenService.LoadScreenAsync(project, screenDef);
        Assert.True(load.IsSuccess, load.ErrorMessage);

        var healthLabel = load.Value!.Elements.First(e => string.Equals(e.Id, "PlayerStatusHealthValue", StringComparison.OrdinalIgnoreCase));
        healthLabel.FgColorRaw = "255 255 255 255";

        var save = await screenService.SaveScreenAsync(load.Value);
        Assert.True(save.IsSuccess, save.ErrorMessage);

        var savedRoot = vdfParser.Parse(await File.ReadAllTextAsync(resPath)).FirstRootBlock!;
        var savedHealth = savedRoot.FindBlock("PlayerStatusHealthValue")!;
        Assert.Equal("255 255 255 255", savedHealth.GetPropertyValue("fgcolor"));
        Assert.Null(savedHealth.FindProperty("fgcolor_override"));
    }

    [Fact]
    public async Task ApplyAsync_WhenMinAlphaEqualsMaxAlpha_EmitsInstantSteadyAlphaWithoutFadeDip()
    {
        var project = CreateTempProject("SteadyAlphaHud");
        var service = new HudAnimationsService();

        var settings = new HudAnimationsSettings
        {
            LowHealth = new HudAnimationStateSettings
            {
                Enabled = true,
                TargetFgColorRgba = "255 48 48 255",
                BaseFgColorRgba = "117 107 94 255",
                AnimateBgColor = false,
                AnimateAlpha = true,
                MinAlpha = 255,
                MaxAlpha = 255,
                PulseDurationSeconds = 2.0,
                Interpolation = HudAnimationInterpolation.Linear
            }
        };

        var result = await service.ApplyAsync(project, settings);
        Assert.True(result.IsSuccess, result.ErrorMessage);

        var customPath = Path.Combine(project.RootDirectory, "scripts", "hudanimations_custom.txt");
        var content = await File.ReadAllTextAsync(customPath);

        // Debe fijar Alpha instantáneo en 0.0 0.0 una sola vez sin interpolar 1.0s desde 0
        Assert.Contains("Animate\tPlayerStatusHealthBonusImage\tAlpha\t\"255\"\tLinear\t0.0\t0.0", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Animate\tPlayerStatusHealthBonusImage\tAlpha\t\"255\"\tLinear\t0.0\t1.0", content, StringComparison.Ordinal);
        Assert.DoesNotContain("Animate\tPlayerStatusHealthBonusImage\tAlpha\t\"255\"\tLinear\t1.0\t1.0", content, StringComparison.Ordinal);

        // Round-trip de un solo comando Alpha constante (p. ej. 180 == 180)
        settings.LowHealth.MinAlpha = 180;
        settings.LowHealth.MaxAlpha = 180;
        await service.ApplyAsync(project, settings);
        var reloaded = new HudAnimationsSettings();
        service.LoadFromProject(project.RootDirectory, reloaded);
        Assert.True(reloaded.LowHealth.AnimateAlpha);
        Assert.Equal(180, reloaded.LowHealth.MinAlpha);
        Assert.Equal(180, reloaded.LowHealth.MaxAlpha);
    }

    [Fact]
    public async Task CreateSuggestedVisible_DisablesBgColorAndClearsSolidBox()
    {
        var project = CreateTempProject("SuggestedVisibleNoBg");
        var service = new HudAnimationsService();
        var settings = new HudAnimationsSettings();

        foreach (var kind in new[]
        {
            HudAnimationStateKind.LowHealth,
            HudAnimationStateKind.Overheal,
            HudAnimationStateKind.LowAmmo,
            HudAnimationStateKind.MedicCharged
        })
        {
            var suggested = HudAnimationStateSettings.CreateSuggestedVisible(kind);
            Assert.True(suggested.Enabled);
            Assert.False(suggested.AnimateBgColor);
            Assert.Equal("0 0 0 0", suggested.TargetBgColorRgba);
            Assert.Equal("0 0 0 0", suggested.BaseBgColorRgba);
            Assert.NotEqual(suggested.TargetFgColorRgba, suggested.BaseFgColorRgba);
            settings.SetState(kind, suggested);
        }

        var result = await service.ApplyAsync(project, settings);
        Assert.True(result.IsSuccess, result.ErrorMessage);

        var customRaw = await File.ReadAllTextAsync(Path.Combine(project.RootDirectory, "scripts", "hudanimations_custom.txt"));
        Assert.DoesNotContain("\tBgColor\t", customRaw, StringComparison.Ordinal);
    }
}
