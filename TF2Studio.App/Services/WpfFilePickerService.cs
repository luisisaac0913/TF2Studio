using System.IO;
using Microsoft.Win32;
using TF2Studio.Application.Interfaces;

namespace TF2Studio.App.Services;

public sealed class WpfFilePickerService : IFilePickerService
{
    public string? PickProjectFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Cargar proyecto o HUD de TF2",
            Filter = "Proyectos y HUDs TF2 (*.tf2studio.json;info.vdf)|*.tf2studio.json;info.vdf|Proyecto TF2 Studio (*.tf2studio.json)|*.tf2studio.json|HUD de TF2 (info.vdf)|info.vdf",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickMediaFile(bool isGif, string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = isGif ? "Seleccionar imagen GIF" : "Seleccionar imagen PNG",
            Filter = isGif
                ? "Imágenes animadas GIF (*.gif)|*.gif"
                : "Imágenes PNG (*.png)|*.png",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickBackgroundImageFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar imagen para el menú principal",
            Filter = "Imágenes compatibles (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Imágenes PNG (*.png)|*.png|Imágenes JPG (*.jpg;*.jpeg)|*.jpg;*.jpeg|Mapas de bits (*.bmp)|*.bmp",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickStartupVideoFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar video de inicio Bink (.bik)",
            Filter = "Videos Bink TF2 (*.bik)|*.bik",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickMenuMusicFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar música del menú principal (.mp3 o .wav)",
            Filter = "Música TF2 (*.mp3;*.wav)|*.mp3;*.wav|Archivos MP3 (*.mp3)|*.mp3|Archivos WAV (*.wav)|*.wav",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickAudioFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar archivo de sonido (.wav)",
            Filter = "Sonidos WAV (*.wav)|*.wav|Archivos de audio (*.wav;*.mp3;*.ogg;*.flac)|*.wav;*.mp3;*.ogg;*.flac",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickCustomFontFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Cargar fuente personalizada (.ttf / .otf)",
            Filter = "Fuentes TrueType / OpenType (*.ttf;*.otf)|*.ttf;*.otf|Fuentes TrueType (*.ttf)|*.ttf|Fuentes OpenType (*.otf)|*.otf",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickModelFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Importar modelo 3D o paquete de TF2",
            Filter = "Modelos y paquetes TF2 (*.mdl;*.obj;*.fbx;*.glb;*.gltf;*.zip)|*.mdl;*.obj;*.fbx;*.glb;*.gltf;*.zip|Modelos Source (*.mdl)|*.mdl|Mallas 3D (*.obj;*.fbx;*.glb;*.gltf)|*.obj;*.fbx;*.glb;*.gltf|Paquete de mod (*.zip)|*.zip",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickQcFile(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar archivo fuente .QC de Source Engine",
            Filter = "Definición de modelo Source (*.qc)|*.qc",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickStudioMdlExecutable(string? initialDirectory = null)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Seleccionar ejecutable studiomdl.exe de Team Fortress 2 / Source SDK",
            Filter = "Compilador StudioMDL (studiomdl.exe)|studiomdl.exe|Ejecutables (*.exe)|*.exe",
            CheckFileExists = true,
            Multiselect = false
        };

        return ShowOpenDialog(dialog, initialDirectory);
    }

    public string? PickSaveZipFile(string defaultFileName, string? initialDirectory = null, string? title = null)
    {
        var dialog = new SaveFileDialog
        {
            Title = string.IsNullOrWhiteSpace(title) ? "Descargar modelo empaquetado (.zip)" : title,
            Filter = "Archivo ZIP (*.zip)|*.zip",
            DefaultExt = ".zip",
            AddExtension = true,
            FileName = defaultFileName
        };

        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        var owner = System.Windows.Application.Current?.MainWindow;
        var accepted = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return accepted == true ? dialog.FileName : null;
    }

    private static string? ShowOpenDialog(OpenFileDialog dialog, string? initialDirectory)
    {
        if (!string.IsNullOrWhiteSpace(initialDirectory) && Directory.Exists(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        var owner = System.Windows.Application.Current?.MainWindow;
        var accepted = owner is not null ? dialog.ShowDialog(owner) : dialog.ShowDialog();
        return accepted == true ? dialog.FileName : null;
    }
}
