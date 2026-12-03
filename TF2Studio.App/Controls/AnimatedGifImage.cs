using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace TF2Studio.App.Controls;

/// <summary>
/// Control Image que reproduce vista previa de archivos PNG y GIF (incluyendo animación multi-frame).
/// </summary>
public sealed class AnimatedGifImage : Image
{
    public static readonly DependencyProperty SourcePathProperty =
        DependencyProperty.Register(
            nameof(SourcePath),
            typeof(string),
            typeof(AnimatedGifImage),
            new PropertyMetadata(null, OnVisualSourceChanged));

    public static readonly DependencyProperty TextureSourceProperty =
        DependencyProperty.Register(
            nameof(TextureSource),
            typeof(ImageSource),
            typeof(AnimatedGifImage),
            new PropertyMetadata(null, OnVisualSourceChanged));

    private readonly DispatcherTimer _frameTimer = new();
    private readonly List<(BitmapSource Frame, TimeSpan Delay)> _frames = [];
    private int _currentFrameIndex;

    public AnimatedGifImage()
    {
        _frameTimer.Tick += OnTimerTick;
        Unloaded += (_, _) => _frameTimer.Stop();
    }

    public string? SourcePath
    {
        get => (string?)GetValue(SourcePathProperty);
        set => SetValue(SourcePathProperty, value);
    }

    public ImageSource? TextureSource
    {
        get => (ImageSource?)GetValue(TextureSourceProperty);
        set => SetValue(TextureSourceProperty, value);
    }

    private static void OnVisualSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is AnimatedGifImage image)
        {
            image.LoadImage(image.SourcePath, image.TextureSource);
        }
    }

    private void LoadImage(string? path, ImageSource? textureSource)
    {
        _frameTimer.Stop();
        _frames.Clear();
        _currentFrameIndex = 0;
        Source = null;

        if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
        {
            Source = textureSource;
            return;
        }

        try
        {
            if (path.EndsWith(".gif", StringComparison.OrdinalIgnoreCase))
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                var decoder = new GifBitmapDecoder(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);

                foreach (var frame in decoder.Frames)
                {
                    frame.Freeze();
                    var delayMs = 100;
                    if (frame.Metadata is BitmapMetadata meta &&
                        meta.ContainsQuery("/grctlext/Delay") &&
                        meta.GetQuery("/grctlext/Delay") is ushort rawDelay &&
                        rawDelay > 0)
                    {
                        delayMs = rawDelay * 10;
                    }

                    _frames.Add((frame, TimeSpan.FromMilliseconds(Math.Max(30, delayMs))));
                }

                if (_frames.Count > 0)
                {
                    Source = _frames[0].Frame;
                    if (_frames.Count > 1)
                    {
                        _frameTimer.Interval = _frames[0].Delay;
                        _frameTimer.Start();
                    }
                }

                return;
            }

            var bitmap = new BitmapImage();
            bitmap.BeginInit();
            bitmap.CacheOption = BitmapCacheOption.OnLoad;
            bitmap.UriSource = new Uri(path, UriKind.Absolute);
            bitmap.EndInit();
            bitmap.Freeze();
            Source = bitmap;
        }
        catch
        {
            Source = textureSource;
        }
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (_frames.Count <= 1)
        {
            _frameTimer.Stop();
            return;
        }

        _currentFrameIndex = (_currentFrameIndex + 1) % _frames.Count;
        var next = _frames[_currentFrameIndex];
        Source = next.Frame;
        _frameTimer.Interval = next.Delay;
    }
}

