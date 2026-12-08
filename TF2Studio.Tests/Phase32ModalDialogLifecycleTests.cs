using TF2Studio.Application.Common;

namespace TF2Studio.Tests;

public sealed class Phase32ModalDialogLifecycleTests
{
    [Fact]
    public void TryBeginClose_WhenNotLoadedOrNotVisible_ReturnsNoneAndAllowsLaterClose()
    {
        var guard = new ModalDialogCloseGuard();

        Assert.Equal(ModalCloseAction.None, guard.TryBeginClose(isLoaded: false, isVisible: false, isShowingModally: true));
        Assert.Equal(ModalCloseAction.None, guard.TryBeginClose(isLoaded: true, isVisible: false, isShowingModally: true));
        Assert.False(guard.HasHandledClose);

        Assert.Equal(ModalCloseAction.SetDialogResult, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));
        Assert.True(guard.HasHandledClose);
    }

    [Fact]
    public void TryBeginClose_WhenCalledTwiceOnModalDialog_SecondCallReturnsNone()
    {
        var guard = new ModalDialogCloseGuard();

        Assert.Equal(ModalCloseAction.SetDialogResult, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));
        Assert.Equal(ModalCloseAction.None, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));
    }

    [Fact]
    public void TryBeginClose_WhenNonModalWindow_ReturnsCloseWindowOnce()
    {
        var guard = new ModalDialogCloseGuard();

        Assert.Equal(ModalCloseAction.CloseWindow, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: false));
        Assert.Equal(ModalCloseAction.None, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: false));
    }

    [Fact]
    public void TryBeginClose_WhenClosingOrClosed_ReturnsNone()
    {
        var guard = new ModalDialogCloseGuard();
        guard.NotifyClosing();

        Assert.Equal(ModalCloseAction.None, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));

        guard.NotifyClosed();
        Assert.Equal(ModalCloseAction.None, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));
    }

    [Fact]
    public void NotifyClosingCancelled_AllowsSubsequentCloseRequest()
    {
        var guard = new ModalDialogCloseGuard();
        Assert.Equal(ModalCloseAction.SetDialogResult, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));
        guard.NotifyClosing();
        guard.NotifyClosingCancelled();

        Assert.Equal(ModalCloseAction.SetDialogResult, guard.TryBeginClose(isLoaded: true, isVisible: true, isShowingModally: true));
    }

    [Fact]
    public void AllModalWindows_UseModalDialogLifecycleAndHaveNoDirectDialogResultAssignment()
    {
        var repoRoot = FindRepoRoot();
        var viewsDir = Path.Combine(repoRoot, "TF2Studio.App", "Views");

        string[] modalWindows =
        [
            "ClientSchemeEditorWindow.xaml.cs",
            "ColorPickerWindow.xaml.cs",
            "ConfirmDeleteWindow.xaml.cs",
            "CreateProjectWindow.xaml.cs",
            "ElementDetailWindow.xaml.cs",
            "ExportHudWindow.xaml.cs",
            "GlobalSettingsWindow.xaml.cs",
            "ProjectExtrasWindow.xaml.cs",
            "RenameProjectWindow.xaml.cs"
        ];

        foreach (var fileName in modalWindows)
        {
            var path = Path.Combine(viewsDir, fileName);
            Assert.True(File.Exists(path), $"Falta {fileName}");
            var source = File.ReadAllText(path);

            Assert.Contains("ModalDialogLifecycle.Attach<", source);
            Assert.DoesNotContain("DialogResult =", source);
            Assert.DoesNotContain("DialogResult=", source);
        }

        var lifecycleSource = File.ReadAllText(Path.Combine(viewsDir, "ModalDialogLifecycle.cs"));
        Assert.Contains("window.IsLoaded", lifecycleSource);
        Assert.Contains("window.IsVisible", lifecycleSource);
        Assert.Contains("ComponentDispatcher.IsThreadModal", lifecycleSource);
        Assert.Contains("DetachViewModel();", lifecycleSource);
        Assert.Contains("window.Closed -= OnClosed;", lifecycleSource);
    }

    private static string FindRepoRoot()
    {
        var current = new DirectoryInfo(AppContext.BaseDirectory);
        while (current is not null)
        {
            if (File.Exists(Path.Combine(current.FullName, "TF2Studio.slnx")))
            {
                return current.FullName;
            }

            current = current.Parent;
        }

        throw new InvalidOperationException("No se encontró TF2Studio.slnx.");
    }
}

