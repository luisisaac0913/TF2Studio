using System.Buffers.Binary;
using System.IO.Compression;

namespace TF2Studio.HUD.Materials;

public sealed record RgbaImage(int Width, int Height, byte[] Pixels);

/// <summary>
/// Decodificador ligero de archivos PNG en C# puro hacia píxeles RGBA8888 sin dependencias nativas externas.
/// </summary>
public static class PngDecoder
{
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];

    public static RgbaImage Decode(byte[] pngBytes)
    {
        ArgumentNullException.ThrowIfNull(pngBytes);
        if (pngBytes.Length < 8 || !pngBytes.AsSpan(0, 8).SequenceEqual(PngSignature))
        {
            throw new InvalidDataException("El archivo no tiene firma PNG válida.");
        }

        var offset = 8;
        int width = 0, height = 0;
        byte bitDepth = 0, colorType = 0, interlace = 0;
        byte[]? palette = null;
        byte[]? transparency = null;
        using var idatStream = new MemoryStream();

        while (offset + 8 <= pngBytes.Length)
        {
            var chunkLength = BinaryPrimitives.ReadInt32BigEndian(pngBytes.AsSpan(offset, 4));
            var chunkType = System.Text.Encoding.ASCII.GetString(pngBytes, offset + 4, 4);
            offset += 8;

            if (chunkLength < 0 || offset + chunkLength + 4 > pngBytes.Length)
            {
                throw new InvalidDataException($"Chunk PNG inválido: {chunkType}");
            }

            var chunkSpan = pngBytes.AsSpan(offset, chunkLength);
            switch (chunkType)
            {
                case "IHDR":
                    width = BinaryPrimitives.ReadInt32BigEndian(chunkSpan[0..4]);
                    height = BinaryPrimitives.ReadInt32BigEndian(chunkSpan[4..8]);
                    bitDepth = chunkSpan[8];
                    colorType = chunkSpan[9];
                    interlace = chunkSpan[12];
                    if (width <= 0 || height <= 0)
                    {
                        throw new InvalidDataException("Dimensiones PNG inválidas.");
                    }

                    if (interlace != 0)
                    {
                        throw new NotSupportedException("PNG entrelazado (Adam7) no soportado en esta versión.");
                    }

                    break;

                case "PLTE":
                    palette = chunkSpan.ToArray();
                    break;

                case "tRNS":
                    transparency = chunkSpan.ToArray();
                    break;

                case "IDAT":
                    idatStream.Write(chunkSpan);
                    break;

                case "IEND":
                    offset = pngBytes.Length;
                    continue;
            }

            offset += chunkLength + 4; // saltar CRC
        }

        if (width == 0 || height == 0 || idatStream.Length == 0)
        {
            throw new InvalidDataException("El archivo PNG está incompleto o no contiene datos IDAT.");
        }

        idatStream.Position = 0;
        using var zlib = new ZLibStream(idatStream, CompressionMode.Decompress);
        using var decompressed = new MemoryStream();
        zlib.CopyTo(decompressed);
        var raw = decompressed.ToArray();

        var channels = colorType switch
        {
            0 => 1, // Grayscale
            2 => 3, // RGB
            3 => 1, // Indexed
            4 => 2, // Grayscale + Alpha
            6 => 4, // RGBA
            _ => throw new NotSupportedException($"Tipo de color PNG no soportado: {colorType}")
        };

        var bitsPerPixel = channels * bitDepth;
        var bytesPerPixel = Math.Max(1, (bitsPerPixel + 7) / 8);
        var stride = (width * bitsPerPixel + 7) / 8;
        var expectedSize = height * (stride + 1);
        if (raw.Length < expectedSize)
        {
            throw new InvalidDataException("Datos de imagen PNG truncados.");
        }

        var unfilter = new byte[height * stride];
        for (var y = 0; y < height; y++)
        {
            var srcRowStart = y * (stride + 1);
            var filterType = raw[srcRowStart];
            var dstRowStart = y * stride;

            for (var x = 0; x < stride; x++)
            {
                var rawByte = raw[srcRowStart + 1 + x];
                var left = x >= bytesPerPixel ? unfilter[dstRowStart + x - bytesPerPixel] : (byte)0;
                var up = y > 0 ? unfilter[(y - 1) * stride + x] : (byte)0;
                var upLeft = (y > 0 && x >= bytesPerPixel) ? unfilter[(y - 1) * stride + x - bytesPerPixel] : (byte)0;

                unfilter[dstRowStart + x] = filterType switch
                {
                    0 => rawByte,
                    1 => (byte)(rawByte + left),
                    2 => (byte)(rawByte + up),
                    3 => (byte)(rawByte + ((left + up) / 2)),
                    4 => (byte)(rawByte + PaethPredictor(left, up, upLeft)),
                    _ => throw new InvalidDataException($"Filtro PNG desconocido: {filterType}")
                };
            }
        }

        var rgba = new byte[width * height * 4];
        ConvertToRgba8888(unfilter, rgba, width, height, stride, bitDepth, colorType, palette, transparency);
        return new RgbaImage(width, height, rgba);
    }

    private static void ConvertToRgba8888(
        byte[] src,
        byte[] dst,
        int width,
        int height,
        int stride,
        byte bitDepth,
        byte colorType,
        byte[]? palette,
        byte[]? transparency)
    {
        for (var y = 0; y < height; y++)
        {
            var rowOffset = y * stride;
            for (var x = 0; x < width; x++)
            {
                var outIndex = (y * width + x) * 4;
                switch (colorType)
                {
                    case 6 when bitDepth == 8:
                    {
                        var i = rowOffset + x * 4;
                        dst[outIndex] = src[i];
                        dst[outIndex + 1] = src[i + 1];
                        dst[outIndex + 2] = src[i + 2];
                        dst[outIndex + 3] = src[i + 3];
                        break;
                    }
                    case 6 when bitDepth == 16:
                    {
                        var i = rowOffset + x * 8;
                        dst[outIndex] = src[i];
                        dst[outIndex + 1] = src[i + 2];
                        dst[outIndex + 2] = src[i + 4];
                        dst[outIndex + 3] = src[i + 6];
                        break;
                    }
                    case 2 when bitDepth == 8:
                    {
                        var i = rowOffset + x * 3;
                        var r = src[i];
                        var g = src[i + 1];
                        var b = src[i + 2];
                        var isTransparentKey = transparency is { Length: >= 6 } &&
                                               r == (BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(0, 2)) & 0xFF) &&
                                               g == (BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(2, 2)) & 0xFF) &&
                                               b == (BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(4, 2)) & 0xFF);
                        dst[outIndex] = r;
                        dst[outIndex + 1] = g;
                        dst[outIndex + 2] = b;
                        dst[outIndex + 3] = isTransparentKey ? (byte)0 : (byte)255;
                        break;
                    }
                    case 2 when bitDepth == 16:
                    {
                        var i = rowOffset + x * 6;
                        var r16 = BinaryPrimitives.ReadUInt16BigEndian(src.AsSpan(i, 2));
                        var g16 = BinaryPrimitives.ReadUInt16BigEndian(src.AsSpan(i + 2, 2));
                        var b16 = BinaryPrimitives.ReadUInt16BigEndian(src.AsSpan(i + 4, 2));
                        var isTransparentKey = transparency is { Length: >= 6 } &&
                                               r16 == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(0, 2)) &&
                                               g16 == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(2, 2)) &&
                                               b16 == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(4, 2));
                        dst[outIndex] = (byte)(r16 >> 8);
                        dst[outIndex + 1] = (byte)(g16 >> 8);
                        dst[outIndex + 2] = (byte)(b16 >> 8);
                        dst[outIndex + 3] = isTransparentKey ? (byte)0 : (byte)255;
                        break;
                    }
                    case 4 when bitDepth == 8:
                    {
                        var i = rowOffset + x * 2;
                        var g = src[i];
                        dst[outIndex] = g;
                        dst[outIndex + 1] = g;
                        dst[outIndex + 2] = g;
                        dst[outIndex + 3] = src[i + 1];
                        break;
                    }
                    case 0:
                    {
                        var sample = ReadSample(src, rowOffset, x, bitDepth);
                        var rawSample = bitDepth == 16
                            ? BinaryPrimitives.ReadUInt16BigEndian(src.AsSpan(rowOffset + x * 2, 2))
                            : (ushort)sample;
                        var g = bitDepth == 16
                            ? (byte)(rawSample >> 8)
                            : bitDepth < 8
                                ? (byte)(sample * 255 / ((1 << bitDepth) - 1))
                                : (byte)sample;
                        var isTransparentKey = transparency is { Length: >= 2 } &&
                                               rawSample == BinaryPrimitives.ReadUInt16BigEndian(transparency.AsSpan(0, 2));
                        dst[outIndex] = g;
                        dst[outIndex + 1] = g;
                        dst[outIndex + 2] = g;
                        dst[outIndex + 3] = isTransparentKey ? (byte)0 : (byte)255;
                        break;
                    }
                    case 3:
                    {
                        var idx = ReadSample(src, rowOffset, x, bitDepth);
                        if (palette is not null && idx * 3 + 2 < palette.Length)
                        {
                            dst[outIndex] = palette[idx * 3];
                            dst[outIndex + 1] = palette[idx * 3 + 1];
                            dst[outIndex + 2] = palette[idx * 3 + 2];
                            dst[outIndex + 3] = transparency is not null && idx < transparency.Length
                                ? transparency[idx]
                                : (byte)255;
                        }

                        break;
                    }
                    default:
                        throw new NotSupportedException($"Combinación PNG no soportada (colorType={colorType}, bitDepth={bitDepth}).");
                }
            }
        }
    }

    private static int ReadSample(byte[] src, int rowOffset, int x, byte bitDepth)
    {
        if (bitDepth == 8)
        {
            return src[rowOffset + x];
        }

        if (bitDepth == 16)
        {
            return src[rowOffset + x * 2];
        }

        var samplesPerByte = 8 / bitDepth;
        var byteIndex = rowOffset + x / samplesPerByte;
        var shift = 8 - bitDepth - (x % samplesPerByte) * bitDepth;
        var mask = (1 << bitDepth) - 1;
        return (src[byteIndex] >> shift) & mask;
    }

    private static byte PaethPredictor(byte a, byte b, byte c)
    {
        var p = a + b - c;
        var pa = Math.Abs(p - a);
        var pb = Math.Abs(p - b);
        var pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        if (pb <= pc) return b;
        return c;
    }
}

