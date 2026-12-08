using TF2Studio.Core.Entities;
using TF2Studio.HUD.Layout;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Screens;
using TF2Studio.HUD.Services;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.Tests;

public sealed class Phase37DetailNavAndTopBarBlockMoveTests : IDisposable
{
    private readonly string _tempRoot;

    public Phase37DetailNavAndTopBarBlockMoveTests()
    {
        _tempRoot = Path.Combine(Path.GetTempPath(), $"TF2StudioPhase37Tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempRoot);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempRoot))
        {
            Directory.Delete(_tempRoot, recursive: true);
        }
    }

    private static string ResolveRepoFile(params string[] segments)
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            var candidate = Path.Combine(new[] { current.FullName }.Concat(segments).ToArray());
            if (File.Exists(candidate))
            {
                return candidate;
            }

            current = current.Parent;
        }

        throw new FileNotFoundException($"No se encontró '{Path.Combine(segments)}' en el repositorio.");
    }

    private sealed class TestDraft
    {
        public string Label { get; set; } = string.Empty;
        public string FgColor { get; set; } = string.Empty;
        public int Opacity { get; set; } = 100;
        public bool Modified { get; set; }
    }

    [Fact]
    public void HudDetailNavigationSession_NavigatesParentChildParentInPlace_WithoutClosing_AndPreservesAllDrafts()
    {
        var parentModel = new HudVisualElement
        {
            Id = "TopBar",
            FriendlyName = "Barra superior",
            IsParentContainer = true,
            Alpha = 255
        };

        var childAModel = new HudVisualElement
        {
            Id = "FindAGameButton",
            FriendlyName = "Buscar partida",
            ParentContainerId = "TopBar",
            LabelText = "Buscar",
            FgColorRaw = "235 226 202 255"
        };

        var childBModel = new HudVisualElement
        {
            Id = "QuitButton",
            FriendlyName = "Salir",
            ParentContainerId = "TopBar",
            LabelText = string.Empty
        };

        var session = new HudDetailNavigationSession<HudVisualElement, TestDraft>(
            parentModel,
            item => ReferenceEquals(item, parentModel) ? [childAModel, childBModel] : [],
            item => item.FriendlyName,
            item => new TestDraft
            {
                Label = item.LabelText ?? string.Empty,
                FgColor = item.FgColorRaw ?? string.Empty,
                Opacity = (int)Math.Round(item.Alpha * 100.0 / 255.0)
            });

        var activeDraft = session.EnsureDraft(session.CurrentItem);

        Assert.False(session.CanNavigateBack);
        Assert.Equal("Barra superior", session.BreadcrumbText);
        Assert.Equal(2, session.CurrentChildren.Count);

        // Editar padre primero (opacidad 80 %)
        activeDraft.Opacity = 80;
        activeDraft.Modified = true;

        // 1. Navegar al hijo A manteniendo la sesión abierta (sin cerrar modal)
        Assert.True(session.NavigateToChild(childAModel, () => { }));
        activeDraft = session.EnsureDraft(session.CurrentItem);
        Assert.True(session.CanNavigateBack);
        Assert.Equal("Barra superior › Buscar partida", session.BreadcrumbText);
        Assert.Equal("FindAGameButton", session.CurrentItem.Id);
        Assert.Equal(2, session.CurrentSiblings.Count);
        Assert.Equal("Buscar", activeDraft.Label);

        // Editar hijo A in-place
        activeDraft.Label = "Jugar Ya";
        activeDraft.FgColor = "255 200 0 255";
        activeDraft.Modified = true;

        // 2. Navegar a hermano QuitButton
        Assert.True(session.NavigateToSibling(childBModel, () => { }));
        Assert.Equal("Barra superior › Salir", session.BreadcrumbText);
        Assert.Equal("QuitButton", session.CurrentItem.Id);

        // 3. Volver al padre con ← Volver al contenedor
        Assert.True(session.NavigateBack(() => { }));
        Assert.False(session.CanNavigateBack);
        Assert.Equal("TopBar", session.CurrentItem.Id);
        Assert.Equal(80, session.EnsureDraft(parentModel).Opacity);

        // Reingresar a Hijo A conserva el borrador sin pérdida
        Assert.True(session.NavigateToChild(childAModel, () => { }));
        var revisitedChildADraft = session.EnsureDraft(childAModel);
        Assert.Equal("Jugar Ya", revisitedChildADraft.Label);
        Assert.Equal("255 200 0 255", revisitedChildADraft.FgColor);

        // 4. Al confirmar Aplicar están acumulados ambos borradores modificados (Padre + Hijo A)
        var modifiedDrafts = session.DraftsByItem.Where(kv => kv.Value.Modified).ToList();
        Assert.Equal(2, modifiedDrafts.Count);
    }

    [Fact]
    public async Task MatchmakingTopBarSync_CombinedFindAGameAndQuitButtonMoves_KeepCompactHeightAndBlockAlignment()
    {
        var projectDir = Path.Combine(_tempRoot, "TopBarHud");
        Directory.CreateDirectory(Path.Combine(projectDir, "resource", "ui"));
        File.Copy(
            ResolveRepoFile("Templates", "DefaultTF2", "resource", "ui", "matchmakingdashboard.res"),
            Path.Combine(projectDir, "resource", "ui", "matchmakingdashboard.res"),
            overwrite: true);

        var parser = new VdfParser();
        var resolver = new VguiLayoutResolver();
        var screenService = new HudScreenService(parser, new VdfSerializer(), new HudScreenParser(parser, resolver));
        var project = new StudioProject
        {
            Id = Guid.NewGuid(),
            Name = "TopBarHud",
            RootDirectory = projectDir,
            ProjectFilePath = Path.Combine(projectDir, ".tf2studio.json")
        };

        var screen = HudScreenCatalog.FindById("mode_selector")!;
        var doc = (await screenService.LoadScreenAsync(project, screen)).Value!;

        HudVisualElement El(string id) => doc.Elements.Single(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

        // 1. Mover FindAGameButton ligeramente abajo (y=18): TopBar NO debe estirarse ni dejar hijos abajo
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(doc, resolver, targetX: 600, targetY: 18));
        screenService.SyncContainerLayout(doc);

        Assert.Equal(18, El("TopBar").CanvasY, 1);
        Assert.Equal(35, El("TopBar").CanvasHeight, 1);
        Assert.Equal(18, El("MMDashboard").CanvasY, 1);
        Assert.Equal(18, El("BGPanel").CanvasY, 1);
        Assert.Equal(23, El("PartySlot0").CanvasY, 1);
        Assert.Equal(18, El("FindAGameButton").CanvasY, 1);
        Assert.Equal(18, El("QuitButton").CanvasY, 1);
        Assert.Equal(600 + El("FindAGameButton").CanvasWidth, El("QuitButton").CanvasX, 1);

        // 2. Mover QuitButton horizontalmente (x=640, y=26): FindAGameButton sigue exacto a Quit.X - Find.W y todo el bloque sube/baja junto
        Assert.True(MatchmakingTopBarSync.ApplyQuitButtonPairBounds(doc, resolver, targetX: 640, targetY: 26));
        screenService.SyncContainerLayout(doc);

        Assert.Equal(26, El("TopBar").CanvasY, 1);
        Assert.Equal(35, El("TopBar").CanvasHeight, 1);
        Assert.Equal(26, El("MMDashboard").CanvasY, 1);
        Assert.Equal(26, El("BGPanel").CanvasY, 1);
        Assert.Equal(31, El("PartySlot0").CanvasY, 1);
        Assert.Equal(26, El("QuitButton").CanvasY, 1);
        Assert.Equal(26, El("FindAGameButton").CanvasY, 1);
        Assert.Equal(640 - El("FindAGameButton").CanvasWidth, El("FindAGameButton").CanvasX, 1);

        // 3. Mover FindAGameButton otra vez (x=560, y=10), guardar y recargar sin desfase ni estiramiento
        Assert.True(MatchmakingTopBarSync.ApplyFindAGamePairBounds(doc, resolver, targetX: 560, targetY: 10));
        screenService.SyncContainerLayout(doc);
        Assert.True((await screenService.SaveScreenAsync(doc)).IsSuccess);

        var reloaded = (await screenService.LoadScreenAsync(project, screen)).Value!;
        HudVisualElement Rel(string id) => reloaded.Elements.Single(e => string.Equals(e.Id, id, StringComparison.OrdinalIgnoreCase));

        Assert.Equal(10, Rel("TopBar").CanvasY, 1);
        Assert.Equal(35, Rel("TopBar").CanvasHeight, 1);
        Assert.Equal(10, Rel("BGPanel").CanvasY, 1);
        Assert.Equal(15, Rel("PartySlot0").CanvasY, 1);
        Assert.Equal(10, Rel("FindAGameButton").CanvasY, 1);
        Assert.Equal(10, Rel("QuitButton").CanvasY, 1);
        Assert.Equal(560, Rel("FindAGameButton").CanvasX, 1);
        Assert.Equal(560 + Rel("FindAGameButton").CanvasWidth, Rel("QuitButton").CanvasX, 1);
    }

    [Fact]
    public void ElementDetailWindowXaml_HasUtf8Bom()
    {
        var path = ResolveRepoFile("TF2Studio.App", "Views", "ElementDetailWindow.xaml");
        var bytes = File.ReadAllBytes(path);
        Assert.True(bytes.Length >= 3);
        Assert.Equal(0xEF, bytes[0]);
        Assert.Equal(0xBB, bytes[1]);
        Assert.Equal(0xBF, bytes[2]);
    }
}
