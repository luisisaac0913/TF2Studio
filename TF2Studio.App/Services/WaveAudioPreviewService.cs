using System.IO;
using System.Media;
using TF2Studio.Application.Interfaces;
using TF2Studio.HUD.Services;

namespace TF2Studio.App.Services;

/// <summary>
/// Reproductor de vista previa en memoria para archivos WAV PCM mediante System.Media.SoundPlayer.
/// </summary>
public sealed class WaveAudioPreviewService : IAudioPreviewService
{
    private readonly Tf2AudioAssetService _audioAssetService;
    private readonly object _sync = new();
    private SoundPlayer? _activePlayer;
    private MemoryStream? _activeStream;

    public WaveAudioPreviewService(Tf2AudioAssetService audioAssetService)
    {
        _audioAssetService = audioAssetService;
    }

    public void PlayWavPreview(byte[] wavBytes, double volume = 1.0, int pitch = 100)
    {
        var preparedBytes = _audioAssetService.BuildPreviewWavBytes(wavBytes, volume, pitch);
        if (preparedBytes.Length == 0)
        {
            return;
        }

        lock (_sync)
        {
            StopInternal();

            var stream = new MemoryStream(preparedBytes, writable: false);
            var player = new SoundPlayer(stream);
            player.Load();
            player.Play();

            _activeStream = stream;
            _activePlayer = player;
        }
    }

    public void Stop()
    {
        lock (_sync)
        {
            StopInternal();
        }
    }

    public void Dispose()
    {
        Stop();
    }

    private void StopInternal()
    {
        if (_activePlayer is not null)
        {
            try
            {
                _activePlayer.Stop();
            }
            catch
            {
                // Ignorar errores al detener reproducción previa.
            }

            _activePlayer.Dispose();
            _activePlayer = null;
        }

        if (_activeStream is not null)
        {
            _activeStream.Dispose();
            _activeStream = null;
        }
    }
}

