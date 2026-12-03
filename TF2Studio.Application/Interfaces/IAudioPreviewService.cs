namespace TF2Studio.Application.Interfaces;

/// <summary>
/// Servicio de reproducción y detención de vista previa para archivos WAV de hitsound/killsound.
/// </summary>
public interface IAudioPreviewService : IDisposable
{
    void PlayWavPreview(byte[] wavBytes, double volume = 1.0, int pitch = 100);
    void Stop();
}

