using System.IO;
using System.Media;
using System.Windows.Media;
using TF2Studio.Application.Interfaces;
using TF2Studio.HUD.Services;

namespace TF2Studio.App.Services;

/// <summary>
/// Reproductor de vista previa en memoria para archivos WAV PCM (SoundPlayer)
/// y archivos de música del menú (.mp3 / .wav) mediante WPF MediaPlayer.
/// </summary>
public sealed class WaveAudioPreviewService : IAudioPreviewService
{
    private readonly Tf2AudioAssetService _audioAssetService;
    private readonly object _sync = new();
    private SoundPlayer? _activePlayer;
    private MemoryStream? _activeStream;
    private MediaPlayer? _mediaPlayer;

    public WaveAudioPreviewService(Tf2AudioAssetService audioAssetService)
    {
        _audioAssetService = audioAssetService;
    }

    public void PlayWavPreview(byte[] wavBytes, double volume = 1.0, int pitch = 100)
    {
        var preparedBytes = _audioAssetService.BuildPreviewWavBytes(wavBytes, volume, pitch);
        if (preparedBytes.Length == 0)
        {
            throw new InvalidOperationException("El archivo de audio no está en formato WAV PCM compatible para reproducción previa.");
        }

        lock (_sync)
        {
            StopInternal();

            var stream = new MemoryStream(preparedBytes, writable: false);
            stream.Position = 0;
            var player = new SoundPlayer(stream);
            player.Load();
            player.Play();

            _activeStream = stream;
            _activePlayer = player;
        }
    }

    public void PlayMediaFilePreview(string filePath, double volume = 1.0)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return;
        }

        lock (_sync)
        {
            StopInternal();

            var player = new MediaPlayer
            {
                Volume = Math.Clamp(volume, 0.0, 1.0)
            };
            player.MediaEnded += (_, _) => StopMediaPlayerOnly();
            player.Open(new Uri(Path.GetFullPath(filePath), UriKind.Absolute));
            player.Play();
            _mediaPlayer = player;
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

    private void StopMediaPlayerOnly()
    {
        lock (_sync)
        {
            DisposeMediaPlayerLocked();
        }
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

        DisposeMediaPlayerLocked();
    }

    private void DisposeMediaPlayerLocked()
    {
        if (_mediaPlayer is null)
        {
            return;
        }

        try
        {
            _mediaPlayer.Stop();
            _mediaPlayer.Close();
        }
        catch
        {
            // Ignorar errores al cerrar MediaPlayer.
        }

        _mediaPlayer = null;
    }
}
