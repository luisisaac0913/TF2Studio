using System.Text;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Localization;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase13LayoutAndVariablesTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase13LayoutAndVariablesTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase13Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    [Theory]
    [InlineData("%HEALTH%", "125")]
    [InlineData("%MAXHEALTH%", "125")]
    [InlineData("%AMMO%", "6")]
    [InlineData("%AMMOINRESERVE%", "32")]
    [InlineData("%METAL%", "200")]
    [InlineData("%CHARGE%", "100%")]
    [InlineData("%LOADOUTCLASS%", "SCOUT")]
    [InlineData("%blueteamplayercount%", "12")]
    [InlineData("%redteamplayercount%", "12")]
    [InlineData("%playername%", "Jugador")]
    [InlineData("%server%", "Servidor TF2")]
    [InlineData("%numScout%", "1")]
    [InlineData("%numSoldier%", "1")]
    [InlineData("%numPyro%", "1")]
    [InlineData("%numDemoman%", "1")]
    [InlineData("%numHeavy%", "1")]
    [InlineData("%numEngineer%", "1")]
    [InlineData("%numMedic%", "1")]
    [InlineData("%numSniper%", "1")]
    [InlineData("%numSpy%", "1")]
    [InlineData("%waitingtoplay%", "0")]
    [InlineData("%spectators%", "0")]
    public void Tf2LocalizationService_SubstitutesRuntimeVariables_ForPreview(string raw, string expected)
    {
        var service = new Tf2LocalizationService();
        Assert.Equal(expected, service.ResolveText(raw));
    }

    [Fact]
    public void ResSerialization_PreservesRuntimeVariable_WhenNotManuallyEdited()
    {
        var resPath = Path.Combine(_tempRoot, "health.res");
        File.WriteAllText(resPath, """
            "Resource/UI/HudPlayerHealth.res"
            {
                "HudPlayerHealth"
                {
                    "ControlName" "EditablePanel"
                    "fieldName" "HudPlayerHealth"
                    "xpos" "0"
                    "ypos" "r120"
                    "wide" "250"
                    "tall" "120"
                }
                "PlayerStatusHealthValue"
                {
                    "ControlName" "CExLabel"
                    "fieldName" "PlayerStatusHealthValue"
                    "xpos" "76"
                    "ypos" "52"
                    "wide" "50"
                    "tall" "18"
                    "labelText" "%Health%"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var serializer = new VdfSerializer();
        var def = new HudScreenDefinition("health", "En partida", "Salud", "resource/ui/hudplayerhealth.res");
        var doc = parser.ParseFile(def, resPath);

        var healthValue = doc.Elements.Single(e => e.Id == "PlayerStatusHealthValue");
        Assert.Equal("%Health%", healthValue.LabelText);
        Assert.Equal("125", new Tf2LocalizationService().ResolveText(healthValue.LabelText));

        healthValue.WideRaw = "64";
        parser.SyncElementToVdf(doc, healthValue);
        var saved = serializer.Serialize(doc.VdfDocument);
        Assert.Contains("\"%Health%\"", saved);
        Assert.DoesNotContain("\"125\"", saved);
    }

    [Fact]
    public void HudScreenParser_AppliesParentContainerOffset_InHudPlayerHealth()
    {
        var resPath = Path.Combine(_tempRoot, "hudplayerhealth.res");
        File.WriteAllText(resPath, """
            "Resource/UI/HudPlayerHealth.res"
            {
                "HudPlayerHealth"
                {
                    "ControlName" "EditablePanel"
                    "fieldName" "HudPlayerHealth"
                    "xpos" "0"
                    "ypos" "r120"
                    "wide" "250"
                    "tall" "120"
                }
                "PlayerStatusHealthImageBG"
                {
                    "ControlName" "ImagePanel"
                    "fieldName" "PlayerStatusHealthImageBG"
                    "xpos" "73"
                    "ypos" "33"
                    "wide" "55"
                    "tall" "55"
                    "image" "../hud/health_bg"
                }
                "PlayerStatusHealthValue"
                {
                    "ControlName" "CExLabel"
                    "fieldName" "PlayerStatusHealthValue"
                    "xpos" "76"
                    "ypos" "52"
                    "wide" "50"
                    "tall" "18"
                    "labelText" "%Health%"
                    "textAlignment" "center"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition("health", "En partida", "Salud", "resource/ui/hudplayerhealth.res");
        var doc = parser.ParseFile(def, resPath);

        var container = doc.Elements.Single(e => e.Id == "HudPlayerHealth");
        var bg = doc.Elements.Single(e => e.Id == "PlayerStatusHealthImageBG");
        var val = doc.Elements.Single(e => e.Id == "PlayerStatusHealthValue");

        Assert.True(container.IsParentContainer);
        Assert.Equal(0, container.CanvasX);
        Assert.Equal(360, container.CanvasY);

        Assert.Equal("HudPlayerHealth", val.ParentContainerId);
        Assert.Equal(360, val.ParentOffsetY);
        Assert.Equal(76, val.CanvasX);
        Assert.Equal(360 + 52, val.CanvasY);
        Assert.Equal("center", val.TextAlignmentRaw);

        Assert.Equal(73, bg.CanvasX);
        Assert.Equal(360 + 33, bg.CanvasY);
    }

    [Fact]
    public void HudScreenParser_ResolvesHudLayoutOffset_ForHudAmmoWeapons()
    {
        var scriptsDir = Path.Combine(_tempRoot, "scripts");
        var uiDir = Path.Combine(_tempRoot, "resource", "ui");
        Directory.CreateDirectory(scriptsDir);
        Directory.CreateDirectory(uiDir);

        File.WriteAllText(Path.Combine(scriptsDir, "hudlayout.res"), """
            "Resource/HudLayout.res"
            {
                HudWeaponAmmo
                {
                    "fieldName" "HudWeaponAmmo"
                    "xpos" "r95"
                    "ypos" "r55"
                    "wide" "94"
                    "tall" "45"
                }
            }
            """, Encoding.UTF8);

        var ammoPath = Path.Combine(uiDir, "hudammoweapons.res");
        File.WriteAllText(ammoPath, """
            "Resource/UI/HudAmmoWeapons.res"
            {
                "HudWeaponAmmoBG"
                {
                    "ControlName" "CTFImagePanel"
                    "fieldName" "HudWeaponAmmoBG"
                    "xpos" "4"
                    "ypos" "0"
                    "wide" "90"
                    "tall" "45"
                }
            }
            """, Encoding.UTF8);

        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition("ammo", "En partida", "Munición", "resource/ui/hudammoweapons.res");
        var doc = parser.ParseFile(def, ammoPath);

        var ammoBg = Assert.Single(doc.Elements);
        Assert.Equal(854 - 95, ammoBg.ParentOffsetX);
        Assert.Equal(480 - 55, ammoBg.ParentOffsetY);
        Assert.Equal(854 - 95 + 4, ammoBg.CanvasX);
        Assert.Equal(480 - 55, ammoBg.CanvasY);
    }

    [Fact]
    public void HudControlDisplayNames_MapsScoreboardListsAndClassButtons()
    {
        Assert.Equal("Lista equipo BLU", HudControlDisplayNames.GetFriendlyName("BluePlayerList"));
        Assert.Equal("Lista equipo RED", HudControlDisplayNames.GetFriendlyName("RedPlayerList"));
        Assert.Equal("Cancelar", HudControlDisplayNames.GetFriendlyName("CancelButton"));
        Assert.Equal("Modificar equipamiento", HudControlDisplayNames.GetFriendlyName("EditLoadoutButton"));
    }
}

