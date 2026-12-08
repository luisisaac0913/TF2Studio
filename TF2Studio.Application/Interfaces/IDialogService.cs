using TF2Studio.Core.DTOs;
using TF2Studio.Core.Entities;

namespace TF2Studio.Application.Interfaces;

public interface IDialogService
{
    Task<StudioProject?> ShowCreateProjectDialogAsync();
    Task<string?> ShowRenameProjectDialogAsync(string currentName);
    Task<DeleteProjectConfirmation> ShowDeleteProjectConfirmationAsync(string projectName, bool existsOnDisk);
    Task<bool> ShowElementDetailDialogAsync(object elementDetailViewModel);
    Task<string?> ShowColorPickerDialogAsync(string? initialColorRgbaOrHex);
    Task<bool> ShowExportHudDialogAsync(object exportViewModel);
    Task<bool> ShowProjectExtrasDialogAsync(object projectExtrasViewModel);
    Task<bool> ShowClientSchemeEditorDialogAsync(object schemeEditorViewModel);
    Task<bool> ShowGlobalSettingsDialogAsync(object globalSettingsViewModel);
    Task<bool> ConfirmActionAsync(string title, string message);
    Task ShowMessageAsync(string title, string message, bool isError = false);
    string? SelectFolder(string? title = null, string? initialDirectory = null);
}

