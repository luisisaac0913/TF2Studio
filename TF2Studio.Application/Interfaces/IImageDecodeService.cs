namespace TF2Studio.Application.Interfaces;

/// <summary>
/// Píxeles RGBA8888 decodificados sin dependencia hacia TF2Studio.HUD.
/// </summary>
public sealed record DecodedRgbaImage(int Width, int Height, byte[] RgbaPixels);

/// <summary>
/// Decodifica imágenes comunes (.png, .jpg, .jpeg, .bmp) hacia RGBA8888 para convertirlas a VTF.
/// </summary>
public interface IImageDecodeService
{
    DecodedRgbaImage DecodeToRgba(string filePath);
}

