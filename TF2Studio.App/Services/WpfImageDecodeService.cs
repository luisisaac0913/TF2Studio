using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using TF2Studio.Application.Interfaces;

namespace TF2Studio.App.Services;

/// <summary>
/// Decodifica imágenes locales (.png, .jpg, .jpeg, .bmp) a píxeles RGBA8888 usando
/// System.Windows.Media.Imaging.BitmapDecoder sin paquetes NuGet externos.
/// </summary>
public sealed class WpfImageDecodeService : IImageDecodeService
{
    public DecodedRgbaImage DecodeToRgba(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            throw new FileNotFoundException("No se encontró la imagen seleccionada.", filePath);
        }

        using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        var decoder = BitmapDecoder.Create(
            stream,
            BitmapCreateOptions.PreservePixelFormat,
            BitmapCacheOption.OnLoad);

        if (decoder.Frames.Count == 0)
        {
            throw new InvalidDataException("El archivo de imagen no contiene ningún fotograma válido.");
        }

        var frame = decoder.Frames[0];
        BitmapSource source = frame.Format == PixelFormats.Bgra32
            ? frame
            : new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);

        var width = source.PixelWidth;
        var height = source.PixelHeight;
        var stride = width * 4;
        var bgra = new byte[stride * height];
        source.CopyPixels(bgra, stride, 0);

        var rgba = new byte[bgra.Length];
        for (var i = 0; i < bgra.Length; i += 4)
        {
            rgba[i] = bgra[i + 2];     // R
            rgba[i + 1] = bgra[i + 1]; // G
            rgba[i + 2] = bgra[i];     // B
            rgba[i + 3] = bgra[i + 3]; // A
        }

        return new DecodedRgbaImage(width, height, rgba);
    }
}

