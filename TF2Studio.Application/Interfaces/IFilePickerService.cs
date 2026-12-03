namespace TF2Studio.Application.Interfaces;

public interface IFilePickerService
{
    string? PickProjectFile(string? initialDirectory = null);
    string? PickMediaFile(bool isGif, string? initialDirectory = null);
    string? PickAudioFile(string? initialDirectory = null);
    string? PickModelFile(string? initialDirectory = null);
    string? PickSaveZipFile(string defaultFileName, string? initialDirectory = null);
}

