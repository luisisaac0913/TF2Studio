namespace TF2Studio.Application.Interfaces;

/// <summary>
/// Servicio de reproducción y detención de vista previa para hitsounds/killsounds WAV
/// y pistas de música del menú (.mp3 / .wav).
/// </summary>
public interface IAudioPreviewService : IDisposable
{
    void PlayWavPreview(byte[] wavBytes, double volume = 1.0, int pitch = 100);
    void PlayMediaFilePreview(string filePath, double volume = 1.0);
    void Stop();
}

