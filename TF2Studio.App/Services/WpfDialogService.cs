using System.IO;
using System.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Win32;
using TF2Studio.Application.Interfaces;
using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Scheme;
using TF2Studio.HUD.Vdf;
using TF2Studio.App.ViewModels;
using TF2Studio.App.Views;

namespace TF2Studio.App.Services;

public sealed class WpfDialogService : IDialogService
{
    private readonly IServiceProvider _serviceProvider;

    public WpfDialogService(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public Task<StudioProject?> ShowCreateProjectDialogAsync()
    {
        var viewModel = _serviceProvider.GetRequiredService<CreateProjectViewModel>();
        var window = new CreateProjectWindow
        {
            DataContext = viewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true ? viewModel.CreatedProject : null);
    }

    public Task<string?> ShowRenameProjectDialogAsync(string currentName)
    {
        var viewModel = new RenameProjectViewModel(currentName);
        var window = new RenameProjectWindow
        {
            DataContext = viewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true ? viewModel.NewName.Trim() : null);
    }

    public Task<DeleteProjectConfirmation> ShowDeleteProjectConfirmationAsync(string projectName, bool existsOnDisk)
    {
        var viewModel = new ConfirmDeleteViewModel(projectName, existsOnDisk);
        var window = new ConfirmDeleteWindow
        {
            DataContext = viewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true
            ? new DeleteProjectConfirmation(Confirmed: true, DeleteFromDisk: viewModel.DeleteFromDisk)
            : new DeleteProjectConfirmation(Confirmed: false, DeleteFromDisk: false));
    }

    public Task<bool> ShowElementDetailDialogAsync(object elementDetailViewModel)
    {
        var window = new ElementDetailWindow
        {
            DataContext = elementDetailViewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true);
    }

    public Task<string?> ShowColorPickerDialogAsync(string? initialColorRgbaOrHex)
    {
        HudColor? initial = null;
        if (HudColor.TryParseRgba(initialColorRgbaOrHex, out var rgba))
        {
            initial = rgba;
        }
        else if (HudColor.TryParseHex(initialColorRgbaOrHex, out var hex))
        {
            initial = hex;
        }

        var viewModel = new ColorPickerViewModel(initial);
        var window = new ColorPickerWindow
        {
            DataContext = viewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true ? viewModel.RgbaText : null);
    }

    public Task<bool> ShowExportHudDialogAsync(object exportViewModel)
    {
        var window = new ExportHudWindow
        {
            DataContext = exportViewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true);
    }

    public Task<bool> ShowProjectExtrasDialogAsync(object projectExtrasViewModel)
    {
        var audioPreview = _serviceProvider.GetService<IAudioPreviewService>();
        var window = new ProjectExtrasWindow
        {
            DataContext = projectExtrasViewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        System.ComponentModel.CancelEventHandler onClosing = (_, _) => audioPreview?.Stop();
        window.Closing += onClosing;
        try
        {
            var result = window.ShowDialog();
            return Task.FromResult(result == true);
        }
        finally
        {
            window.Closing -= onClosing;
            audioPreview?.Stop();
            (projectExtrasViewModel as IDisposable)?.Dispose();
        }
    }

    public Task<bool> ShowClientSchemeEditorDialogAsync(object schemeEditorViewModel)
    {
        var window = new ClientSchemeEditorWindow
        {
            DataContext = schemeEditorViewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true);
    }

    public Task<bool> ShowGlobalSettingsDialogAsync(object globalSettingsViewModel)
    {
        var window = new GlobalSettingsWindow
        {
            DataContext = globalSettingsViewModel,
            Owner = System.Windows.Application.Current?.MainWindow
        };

        var result = window.ShowDialog();
        return Task.FromResult(result == true);
    }

    public Task<bool> ConfirmActionAsync(string title, string message)
    {
        var owner = System.Windows.Application.Current?.MainWindow;
        var result = owner is not null
            ? MessageBox.Show(owner, message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning)
            : MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Warning);

        return Task.FromResult(result == MessageBoxResult.Yes);
    }

    public Task ShowMessageAsync(string title, string message, bool isError = false)
    {
        var owner = System.Windows.Application.Current?.MainWindow;
        var icon = isError ? MessageBoxImage.Error : MessageBoxImage.Information;

        if (owner is not null)
        {
            MessageBox.Show(owner, message, title, MessageBoxButton.OK, icon);
        }
        else
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, icon);
        }

        return Task.CompletedTask;
    }

    public string? SelectFolder(string? title = null, string? initialDirectory = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title ?? "Seleccionar carpeta de HUD",
            Multiselect = false
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        var owner = System.Windows.Application.Current?.MainWindow;
        var accepted = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return accepted == true ? dialog.FolderName : null;
    }
}

