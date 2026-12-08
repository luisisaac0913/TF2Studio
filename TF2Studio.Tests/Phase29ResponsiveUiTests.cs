using TF2Studio.Application.Layout;

namespace TF2Studio.Tests;

public sealed class Phase29ResponsiveUiTests
{
    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TF2Studio.slnx")) &&
                Directory.Exists(Path.Combine(current.FullName, "TF2Studio.App")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new DirectoryNotFoundException("No se pudo localizar la raíz del repositorio TF2Studio.");
    }

    [Fact]
    public void WorkspaceResponsiveState_TogglePanelsAndCompactMode_TransitionsCleanly()
    {
        var state = new WorkspaceResponsiveState();

        Assert.False(state.IsLeftPanelCollapsed);
        Assert.False(state.IsRightPanelCollapsed);
        Assert.False(state.IsCompactHeader);
        Assert.Equal(WorkspaceResponsiveState.DefaultCompactHeaderThreshold, state.CompactHeaderThreshold);

        Assert.True(state.ToggleLeftPanel());
        Assert.True(state.IsLeftPanelCollapsed);
        Assert.False(state.ToggleLeftPanel());
        Assert.False(state.IsLeftPanelCollapsed);

        Assert.True(state.ToggleRightPanel());
        Assert.True(state.IsRightPanelCollapsed);
        Assert.True(state.SetRightPanelCollapsed(false));
        Assert.False(state.SetRightPanelCollapsed(false));
        Assert.False(state.IsRightPanelCollapsed);

        Assert.False(state.UpdateViewportWidth(double.NaN));
        Assert.False(state.UpdateViewportWidth(0));
        Assert.False(state.IsCompactHeader);

        Assert.True(state.UpdateViewportWidth(960));
        Assert.True(state.IsCompactHeader);
        Assert.Equal(960, state.ViewportWidth);

        Assert.False(state.UpdateViewportWidth(860));
        Assert.True(state.IsCompactHeader);

        Assert.True(state.UpdateViewportWidth(1280));
        Assert.False(state.IsCompactHeader);
    }

    [Fact]
    public void WorkspaceViewModels_ExposeCollapseCommandsAndCompactHeaderState()
    {
        var repoRoot = FindRepoRoot();
        var hudVm = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "ViewModels", "HudWorkspaceViewModel.cs"));
        var modelVm = File.ReadAllText(Path.Combine(repoRoot, "TF2Studio.App", "ViewModels", "ModelWorkspaceViewModel.cs"));

        foreach (var vmSource in new[] { hudVm, modelVm })
        {
            Assert.Contains("WorkspaceResponsiveState", vmSource, StringComparison.Ordinal);
            Assert.Contains("_isLeftPanelCollapsed", vmSource, StringComparison.Ordinal);
            Assert.Contains("_isRightPanelCollapsed", vmSource, StringComparison.Ordinal);
            Assert.Contains("_isCompactHeader", vmSource, StringComparison.Ordinal);
            Assert.Contains("_viewportWidth", vmSource, StringComparison.Ordinal);
            Assert.Contains("private void ToggleLeftPanel()", vmSource, StringComparison.Ordinal);
            Assert.Contains("private void ToggleRightPanel()", vmSource, StringComparison.Ordinal);
            Assert.Contains("partial void OnViewportWidthChanged(double value)", vmSource, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ResponsiveViews_EnforceBomFluidLayoutAndMinimumWindowSize()
    {
        var repoRoot = FindRepoRoot();
        var xamlPaths = new[]
        {
            Path.Combine(repoRoot, "TF2Studio.App", "MainWindow.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "HomeView.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "ModelSelectorView.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "HudWorkspaceView.xaml"),
            Path.Combine(repoRoot, "TF2Studio.App", "Views", "ModelWorkspaceView.xaml")
        };

        foreach (var path in xamlPaths)
        {
            var bytes = File.ReadAllBytes(path);
            Assert.True(
                bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF,
                $"Falta BOM UTF-8 en {Path.GetFileName(path)}");
        }

        var mainWindow = File.ReadAllText(xamlPaths[0]);
        Assert.Contains("MinWidth=\"860\"", mainWindow, StringComparison.Ordinal);
        Assert.Contains("MinHeight=\"560\"", mainWindow, StringComparison.Ordinal);

        var homeView = File.ReadAllText(xamlPaths[1]);
        Assert.Contains("TextWrapping=\"Wrap\"", homeView, StringComparison.Ordinal);
        Assert.Contains("HorizontalScrollBarVisibility=\"Disabled\"", homeView, StringComparison.Ordinal);

        var selectorView = File.ReadAllText(xamlPaths[2]);
        Assert.DoesNotContain("Width=\"350\"", selectorView, StringComparison.Ordinal);
        Assert.Contains("HorizontalScrollBarVisibility=\"Disabled\"", selectorView, StringComparison.Ordinal);

        var hudView = File.ReadAllText(xamlPaths[3]);
        Assert.Contains("ToggleLeftPanelCommand", hudView, StringComparison.Ordinal);
        Assert.Contains("ToggleRightPanelCommand", hudView, StringComparison.Ordinal);
        Assert.Contains("IsCompactHeader", hudView, StringComparison.Ordinal);
        Assert.Contains("ResponsiveWidthBehavior.ObservedWidth", hudView, StringComparison.Ordinal);
        Assert.Contains("<WrapPanel Orientation=\"Horizontal\"", hudView, StringComparison.Ordinal);

        var modelView = File.ReadAllText(xamlPaths[4]);
        Assert.Contains("ToggleLeftPanelCommand", modelView, StringComparison.Ordinal);
        Assert.Contains("ToggleRightPanelCommand", modelView, StringComparison.Ordinal);
        Assert.Contains("IsCompactHeader", modelView, StringComparison.Ordinal);
        Assert.Contains("ResponsiveWidthBehavior.ObservedWidth", modelView, StringComparison.Ordinal);
        Assert.Contains("HorizontalScrollBarVisibility=\"Disabled\"", modelView, StringComparison.Ordinal);
        Assert.Contains("ToolTip=\"{Binding StudioMdlPath}\"", modelView, StringComparison.Ordinal);
        Assert.Contains("ToolTip=\"{Binding RelativeMdlPath}\"", modelView, StringComparison.Ordinal);
    }
}

