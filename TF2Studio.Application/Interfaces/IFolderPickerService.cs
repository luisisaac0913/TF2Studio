namespace TF2Studio.Application.Interfaces;

public interface IFolderPickerService
{
    string? PickFolder(string? initialDirectory = null, string? title = null);
}

