namespace TF2Studio.Application.Interfaces;

public interface IFilePickerService
{
    string? PickProjectFile(string? initialDirectory = null);
    string? PickMediaFile(bool isGif, string? initialDirectory = null);
    string? PickBackgroundImageFile(string? initialDirectory = null);
    string? PickStartupVideoFile(string? initialDirectory = null);
    string? PickMenuMusicFile(string? initialDirectory = null);
    string? PickAudioFile(string? initialDirectory = null);
    string? PickCustomFontFile(string? initialDirectory = null);
    string? PickModelFile(string? initialDirectory = null);
    string? PickQcFile(string? initialDirectory = null);
    string? PickStudioMdlExecutable(string? initialDirectory = null);
    string? PickSaveZipFile(string defaultFileName, string? initialDirectory = null, string? title = null);
}

