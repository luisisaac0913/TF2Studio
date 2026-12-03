using System.Buffers.Binary;

namespace TF2Studio.HUD.Materials;

/// <summary>
/// Formatos de imagen Valve Texture Format (.vtf) soportados por el decodificador.
/// </summary>
public enum VtfImageFormat
{
    None = -1,
    Rgba8888 = 0,
    Abgr8888 = 1,
    Rgb888 = 2,
    Bgr888 = 3,
    I8 = 5,
    Ia88 = 6,
    A8 = 8,
    Argb8888 = 11,
    Bgra8888 = 12,
    Dxt1 = 13,
    Dxt3 = 14,
    Dxt5 = 15,
    Bgrx8888 = 16,
    Dxt1OneBitAlpha = 20
}

/// <summary>
/// Decodificador binario en C# puro de archivos Valve Texture Format (.vtf v7.0–v7.5)
/// hacia píxeles RGBA8888 del mipmap principal (mip 0, frame 0).
/// </summary>
public static class VtfDecoder
{
    private const uint TextureFlagEnvMap = 0x00004000;

    public static RgbaImage Decode(byte[] vtfBytes)
    {
        ArgumentNullException.ThrowIfNull(vtfBytes);
        if (vtfBytes.Length < 64)
        {
            throw new InvalidDataException("El archivo VTF es demasiado corto para contener una cabecera válida.");
        }

        var span = vtfBytes.AsSpan();
        if (span[0] != (byte)'V' || span[1] != (byte)'T' || span[2] != (byte)'F' || span[3] != 0)
        {
            throw new InvalidDataException("El archivo no tiene firma VTF válida.");
        }

        var versionMajor = BinaryPrimitives.ReadUInt32LittleEndian(span[4..8]);
        var versionMinor = BinaryPrimitives.ReadUInt32LittleEndian(span[8..12]);
        var headerSize = (int)BinaryPrimitives.ReadUInt32LittleEndian(span[12..16]);
        if (versionMajor != 7 || headerSize < 64 || headerSize > vtfBytes.Length)
        {
            throw new InvalidDataException($"Cabecera VTF no válida o versión no soportada ({versionMajor}.{versionMinor}).");
        }

        var width = (int)BinaryPrimitives.ReadUInt16LittleEndian(span[16..18]);
        var height = (int)BinaryPrimitives.ReadUInt16LittleEndian(span[18..20]);
        if (width <= 0 || height <= 0)
        {
            throw new InvalidDataException("Dimensiones VTF inválidas.");
        }

        var flags = BinaryPrimitives.ReadUInt32LittleEndian(span[20..24]);
        var frames = Math.Max(1, (int)BinaryPrimitives.ReadUInt16LittleEndian(span[24..26]));
        var highResFormat = BinaryPrimitives.ReadInt32LittleEndian(span[52..56]);
        var mipmapCount = Math.Max(1, (int)span[56]);
        var lowResFormat = BinaryPrimitives.ReadInt32LittleEndian(span[57..61]);
        var lowResWidth = (int)span[61];
        var lowResHeight = (int)span[62];
        var depth = versionMinor >= 2 && headerSize >= 65
            ? Math.Max(1, (int)BinaryPrimitives.ReadUInt16LittleEndian(span[63..65]))
            : 1;
        var faces = (flags & TextureFlagEnvMap) != 0 ? 6 : 1;

        long offset = headerSize;
        if (lowResFormat >= 0 && lowResWidth > 0 && lowResHeight > 0)
        {
            offset += CalculateImageByteSize(lowResFormat, lowResWidth, lowResHeight);
        }

        for (var mip = mipmapCount - 1; mip >= 1; mip--)
        {
            var mipW = Math.Max(1, width >> mip);
            var mipH = Math.Max(1, height >> mip);
            var mipSliceSize = CalculateImageByteSize(highResFormat, mipW, mipH);
            offset += mipSliceSize * frames * faces * depth;
        }

        var mip0Size = CalculateImageByteSize(highResFormat, width, height);
        if (offset < 0 || offset + mip0Size > vtfBytes.Length)
        {
            throw new InvalidDataException("Los datos del mipmap principal exceden la longitud del archivo VTF.");
        }

        var mip0Data = span.Slice((int)offset, (int)mip0Size);
        var rgbaPixels = DecodeSliceToRgba(mip0Data, highResFormat, width, height);
        return new RgbaImage(width, height, rgbaPixels);
    }

    public static long CalculateImageByteSize(int format, int width, int height)
    {
        var w = Math.Max(1, width);
        var h = Math.Max(1, height);

        return (VtfImageFormat)format switch
        {
            VtfImageFormat.Dxt1 or VtfImageFormat.Dxt1OneBitAlpha =>
                (long)Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * 8L,

            VtfImageFormat.Dxt3 or VtfImageFormat.Dxt5 =>
                (long)Math.Max(1, (w + 3) / 4) * Math.Max(1, (h + 3) / 4) * 16L,

            VtfImageFormat.Rgba8888
                or VtfImageFormat.Abgr8888
                or VtfImageFormat.Argb8888
                or VtfImageFormat.Bgra8888
                or VtfImageFormat.Bgrx8888 => (long)w * h * 4L,

            VtfImageFormat.Rgb888 or VtfImageFormat.Bgr888 => (long)w * h * 3L,
            VtfImageFormat.Ia88 => (long)w * h * 2L,
            VtfImageFormat.I8 or VtfImageFormat.A8 => (long)w * h,

            _ => throw new NotSupportedException($"Formato de textura VTF no soportado: {format}")
        };
    }

    private static byte[] DecodeSliceToRgba(ReadOnlySpan<byte> src, int format, int width, int height)
    {
        var pixelCount = width * height;
        var rgba = new byte[pixelCount * 4];

        switch ((VtfImageFormat)format)
        {
            case VtfImageFormat.Rgba8888:
                src[..(pixelCount * 4)].CopyTo(rgba);
                return rgba;

            case VtfImageFormat.Bgra8888:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 4;
                    rgba[s] = src[s + 2];
                    rgba[s + 1] = src[s + 1];
                    rgba[s + 2] = src[s];
                    rgba[s + 3] = src[s + 3];
                }
                return rgba;

            case VtfImageFormat.Bgrx8888:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 4;
                    rgba[s] = src[s + 2];
                    rgba[s + 1] = src[s + 1];
                    rgba[s + 2] = src[s];
                    rgba[s + 3] = 255;
                }
                return rgba;

            case VtfImageFormat.Abgr8888:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 4;
                    rgba[s] = src[s + 3];
                    rgba[s + 1] = src[s + 2];
                    rgba[s + 2] = src[s + 1];
                    rgba[s + 3] = src[s];
                }
                return rgba;

            case VtfImageFormat.Argb8888:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 4;
                    rgba[s] = src[s + 1];
                    rgba[s + 1] = src[s + 2];
                    rgba[s + 2] = src[s + 3];
                    rgba[s + 3] = src[s];
                }
                return rgba;

            case VtfImageFormat.Rgb888:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 3;
                    var d = i * 4;
                    rgba[d] = src[s];
                    rgba[d + 1] = src[s + 1];
                    rgba[d + 2] = src[s + 2];
                    rgba[d + 3] = 255;
                }
                return rgba;

            case VtfImageFormat.Bgr888:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 3;
                    var d = i * 4;
                    rgba[d] = src[s + 2];
                    rgba[d + 1] = src[s + 1];
                    rgba[d + 2] = src[s];
                    rgba[d + 3] = 255;
                }
                return rgba;

            case VtfImageFormat.I8:
                for (var i = 0; i < pixelCount; i++)
                {
                    var d = i * 4;
                    var v = src[i];
                    rgba[d] = v;
                    rgba[d + 1] = v;
                    rgba[d + 2] = v;
                    rgba[d + 3] = 255;
                }
                return rgba;

            case VtfImageFormat.Ia88:
                for (var i = 0; i < pixelCount; i++)
                {
                    var s = i * 2;
                    var d = i * 4;
                    var v = src[s];
                    rgba[d] = v;
                    rgba[d + 1] = v;
                    rgba[d + 2] = v;
                    rgba[d + 3] = src[s + 1];
                }
                return rgba;

            case VtfImageFormat.A8:
                for (var i = 0; i < pixelCount; i++)
                {
                    var d = i * 4;
                    rgba[d] = 255;
                    rgba[d + 1] = 255;
                    rgba[d + 2] = 255;
                    rgba[d + 3] = src[i];
                }
                return rgba;

            case VtfImageFormat.Dxt1:
            case VtfImageFormat.Dxt1OneBitAlpha:
                DecodeDxt1(src, width, height, rgba);
                return rgba;

            case VtfImageFormat.Dxt3:
                DecodeDxt3(src, width, height, rgba);
                return rgba;

            case VtfImageFormat.Dxt5:
                DecodeDxt5(src, width, height, rgba);
                return rgba;

            default:
                throw new NotSupportedException($"Formato VTF no soportado: {format}");
        }
    }

    private static void DecodeDxt1(ReadOnlySpan<byte> src, int width, int height, byte[] rgba)
    {
        var blocksX = Math.Max(1, (width + 3) / 4);
        var blocksY = Math.Max(1, (height + 3) / 4);

        for (var by = 0; by < blocksY; by++)
        {
            for (var bx = 0; bx < blocksX; bx++)
            {
                var blockOffset = (by * blocksX + bx) * 8;
                DecodeDxtColorBlock(
                    src.Slice(blockOffset, 8),
                    bx * 4,
                    by * 4,
                    width,
                    height,
                    rgba,
                    allowPunchThroughAlpha: true);
            }
        }
    }

    private static void DecodeDxt3(ReadOnlySpan<byte> src, int width, int height, byte[] rgba)
    {
        var blocksX = Math.Max(1, (width + 3) / 4);
        var blocksY = Math.Max(1, (height + 3) / 4);

        for (var by = 0; by < blocksY; by++)
        {
            for (var bx = 0; bx < blocksX; bx++)
            {
                var blockOffset = (by * blocksX + bx) * 16;
                var alphaBlock = src.Slice(blockOffset, 8);
                var colorBlock = src.Slice(blockOffset + 8, 8);

                DecodeDxtColorBlock(colorBlock, bx * 4, by * 4, width, height, rgba, allowPunchThroughAlpha: false);

                for (var py = 0; py < 4; py++)
                {
                    var y = by * 4 + py;
                    if (y >= height)
                    {
                        continue;
                    }

                    var rowAlpha = BinaryPrimitives.ReadUInt16LittleEndian(alphaBlock.Slice(py * 2, 2));
                    for (var px = 0; px < 4; px++)
                    {
                        var x = bx * 4 + px;
                        if (x >= width)
                        {
                            continue;
                        }

                        var nibble = (rowAlpha >> (px * 4)) & 0x0F;
                        rgba[(y * width + x) * 4 + 3] = (byte)(nibble * 17);
                    }
                }
            }
        }
    }

    private static void DecodeDxt5(ReadOnlySpan<byte> src, int width, int height, byte[] rgba)
    {
        var blocksX = Math.Max(1, (width + 3) / 4);
        var blocksY = Math.Max(1, (height + 3) / 4);
        Span<byte> alphaPalette = stackalloc byte[8];

        for (var by = 0; by < blocksY; by++)
        {
            for (var bx = 0; bx < blocksX; bx++)
            {
                var blockOffset = (by * blocksX + bx) * 16;
                var alphaBlock = src.Slice(blockOffset, 8);
                var colorBlock = src.Slice(blockOffset + 8, 8);

                DecodeDxtColorBlock(colorBlock, bx * 4, by * 4, width, height, rgba, allowPunchThroughAlpha: false);

                var a0 = alphaBlock[0];
                var a1 = alphaBlock[1];
                alphaPalette[0] = a0;
                alphaPalette[1] = a1;

                if (a0 > a1)
                {
                    alphaPalette[2] = (byte)((6 * a0 + 1 * a1) / 7);
                    alphaPalette[3] = (byte)((5 * a0 + 2 * a1) / 7);
                    alphaPalette[4] = (byte)((4 * a0 + 3 * a1) / 7);
                    alphaPalette[5] = (byte)((3 * a0 + 4 * a1) / 7);
                    alphaPalette[6] = (byte)((2 * a0 + 5 * a1) / 7);
                    alphaPalette[7] = (byte)((1 * a0 + 6 * a1) / 7);
                }
                else
                {
                    alphaPalette[2] = (byte)((4 * a0 + 1 * a1) / 5);
                    alphaPalette[3] = (byte)((3 * a0 + 2 * a1) / 5);
                    alphaPalette[4] = (byte)((2 * a0 + 3 * a1) / 5);
                    alphaPalette[5] = (byte)((1 * a0 + 4 * a1) / 5);
                    alphaPalette[6] = 0;
                    alphaPalette[7] = 255;
                }

                ulong alphaBits = 0;
                for (var i = 0; i < 6; i++)
                {
                    alphaBits |= (ulong)alphaBlock[2 + i] << (8 * i);
                }

                for (var py = 0; py < 4; py++)
                {
                    var y = by * 4 + py;
                    if (y >= height)
                    {
                        continue;
                    }

                    for (var px = 0; px < 4; px++)
                    {
                        var x = bx * 4 + px;
                        if (x >= width)
                        {
                            continue;
                        }

                        var texelIndex = py * 4 + px;
                        var alphaCode = (int)((alphaBits >> (texelIndex * 3)) & 0x7);
                        rgba[(y * width + x) * 4 + 3] = alphaPalette[alphaCode];
                    }
                }
            }
        }
    }

    private static void DecodeDxtColorBlock(
        ReadOnlySpan<byte> colorBlock,
        int baseX,
        int baseY,
        int width,
        int height,
        byte[] rgba,
        bool allowPunchThroughAlpha)
    {
        var c0 = BinaryPrimitives.ReadUInt16LittleEndian(colorBlock[0..2]);
        var c1 = BinaryPrimitives.ReadUInt16LittleEndian(colorBlock[2..4]);
        var codes = BinaryPrimitives.ReadUInt32LittleEndian(colorBlock[4..8]);

        UnpackRgb565(c0, out var r0, out var g0, out var b0);
        UnpackRgb565(c1, out var r1, out var g1, out var b1);

        Span<byte> paletteR = stackalloc byte[4];
        Span<byte> paletteG = stackalloc byte[4];
        Span<byte> paletteB = stackalloc byte[4];
        Span<byte> paletteA = stackalloc byte[4];

        paletteR[0] = r0;
        paletteG[0] = g0;
        paletteB[0] = b0;
        paletteA[0] = 255;

        paletteR[1] = r1;
        paletteG[1] = g1;
        paletteB[1] = b1;
        paletteA[1] = 255;

        if (!allowPunchThroughAlpha || c0 > c1)
        {
            paletteR[2] = (byte)((2 * r0 + r1) / 3);
            paletteG[2] = (byte)((2 * g0 + g1) / 3);
            paletteB[2] = (byte)((2 * b0 + b1) / 3);
            paletteA[2] = 255;

            paletteR[3] = (byte)((r0 + 2 * r1) / 3);
            paletteG[3] = (byte)((g0 + 2 * g1) / 3);
            paletteB[3] = (byte)((b0 + 2 * b1) / 3);
            paletteA[3] = 255;
        }
        else
        {
            paletteR[2] = (byte)((r0 + r1) / 2);
            paletteG[2] = (byte)((g0 + g1) / 2);
            paletteB[2] = (byte)((b0 + b1) / 2);
            paletteA[2] = 255;

            paletteR[3] = 0;
            paletteG[3] = 0;
            paletteB[3] = 0;
            paletteA[3] = 0;
        }

        for (var py = 0; py < 4; py++)
        {
            var y = baseY + py;
            if (y >= height)
            {
                continue;
            }

            for (var px = 0; px < 4; px++)
            {
                var x = baseX + px;
                if (x >= width)
                {
                    continue;
                }

                var code = (int)((codes >> ((py * 4 + px) * 2)) & 0x3);
                var dst = (y * width + x) * 4;
                rgba[dst] = paletteR[code];
                rgba[dst + 1] = paletteG[code];
                rgba[dst + 2] = paletteB[code];
                rgba[dst + 3] = paletteA[code];
            }
        }
    }

    private static void UnpackRgb565(ushort color, out byte r, out byte g, out byte b)
    {
        var r5 = (color >> 11) & 0x1F;
        var g6 = (color >> 5) & 0x3F;
        var b5 = color & 0x1F;

        r = (byte)((r5 << 3) | (r5 >> 2));
        g = (byte)((g6 << 2) | (g6 >> 4));
        b = (byte)((b5 << 3) | (b5 >> 2));
    }
}

