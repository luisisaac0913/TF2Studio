using System.IO;
using Microsoft.Win32;
using TF2Studio.Application.Interfaces;

namespace TF2Studio.App.Services;

public sealed class WpfFolderPickerService : IFolderPickerService
{
    public string? PickFolder(string? initialDirectory = null, string? title = null)
    {
        var dialog = new OpenFolderDialog
        {
            Title = title ?? "Seleccionar carpeta",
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
