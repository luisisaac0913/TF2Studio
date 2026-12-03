using System.Text;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase14ViewportAndHiddenPreviewTests
{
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
    public void HudCanvasViewportState_ClampsZoomFrom50To300_TracksPanAndResets()
    {
        var state = new HudCanvasViewportState();
        Assert.Equal(100, state.ZoomPercent);
        Assert.Equal(1.0, state.ZoomScale);

        state.ApplyWheelDelta(120);
        Assert.Equal(125, state.ZoomPercent);
        Assert.Equal(1.25, state.ZoomScale);

        for (var i = 0; i < 20; i++)
        {
            state.ZoomIn();
        }

        Assert.Equal(300, state.ZoomPercent);
        Assert.Equal(3.0, state.ZoomScale);

        for (var i = 0; i < 30; i++)
        {
            state.ZoomOut();
        }

        Assert.Equal(50, state.ZoomPercent);
        Assert.Equal(0.5, state.ZoomScale);

        state.ApplyPanDelta(42.5, -18.0);
        Assert.Equal(42.5, state.PanX);
        Assert.Equal(-18.0, state.PanY);

        state.Reset();
        Assert.Equal(100, state.ZoomPercent);
        Assert.Equal(0, state.PanX);
        Assert.Equal(0, state.PanY);
    }

    [Theory]
    [InlineData(0.0, 0.0, false)]
    [InlineData(3.0, 2.0, false)]   // sqrt(13) = 3.60 <= 4 -> menú contextual normal
    [InlineData(4.0, 0.0, false)]   // 4.0 <= 4 -> clic derecho sin arrastre
    [InlineData(4.1, 0.0, true)]    // > 4 px -> activa pan
    [InlineData(3.0, 3.0, true)]    // sqrt(18) = 4.24 > 4 -> activa pan
    public void HudCanvasViewportState_PanThreshold_DistinguishesClickFromDrag(
        double dx,
        double dy,
        bool expectedPan)
    {
        Assert.Equal(expectedPan, HudCanvasViewportState.IsPanDragDistance(dx, dy));
    }

    [Fact]
    public void HudPreviewVisibilityPolicy_AutoPreviewsAmmoHiddenControls_WithoutMutatingRes()
    {
        var ammoPath = ResolveTemplateFile(Path.Combine("resource", "ui", "hudammoweapons.res"));
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var serializer = new VdfSerializer();

        var def = new HudScreenDefinition("ammo", "En partida", "Munición", "resource/ui/hudammoweapons.res");
        var doc = parser.ParseFile(def, ammoPath);

        var ammoBg = doc.Elements.Single(e => e.Id == "HudWeaponAmmoBG");
        var ammoInClip = doc.Elements.Single(e => e.Id == "AmmoInClip");
        var ammoInReserve = doc.Elements.Single(e => e.Id == "AmmoInReserve");

        Assert.True(ammoBg.Visible);
        Assert.False(ammoInClip.Visible);
        Assert.False(ammoInReserve.Visible);

        Assert.False(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, ammoBg));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, ammoInClip));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, ammoInReserve));
        Assert.Equal(0.60, HudPreviewVisibilityPolicy.DimmedHiddenPreviewOpacity);

        // El archivo .res serializado conserva "visible" "0" sin marcarse como modificado
        parser.SyncElementToVdf(doc, ammoInClip);
        var serialized = serializer.Serialize(doc.VdfDocument);
        Assert.Contains("\"AmmoInClip\"", serialized);
        Assert.False(ammoInClip.Visible);
    }

    [Fact]
    public void HudPreviewVisibilityPolicy_AutoPreviewsTimePanelAndAllHiddenScreens()
    {
        var timePath = ResolveTemplateFile(Path.Combine("resource", "ui", "hudobjectivetimepanel.res"));
        var parser = new HudScreenParser(new VdfParser(), new VguiLayoutResolver());
        var def = new HudScreenDefinition("match_timer", "En partida", "Tiempo de partida", "resource/ui/hudobjectivetimepanel.res");
        var doc = parser.ParseFile(def, timePath);

        var waiting = doc.Elements.Single(e => e.Id == "WaitingForPlayersLabel");
        var overtime = doc.Elements.Single(e => e.Id == "OvertimeLabel");
        Assert.False(waiting.Visible);
        Assert.False(overtime.Visible);
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, waiting));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(doc.Elements, overtime));

        // Pantalla con todos los elementos "visible" "0" -> todos se previsualizan atenuados
        var customA = new HudVisualElement { Id = "PanelA", Visible = false };
        var customB = new HudVisualElement { Id = "PanelB", Visible = false };
        var allHidden = new[] { customA, customB };

        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(allHidden, customA));
        Assert.True(HudPreviewVisibilityPolicy.ShouldAutoPreview(allHidden, customB));
        Assert.False(customA.Visible);
    }
}

