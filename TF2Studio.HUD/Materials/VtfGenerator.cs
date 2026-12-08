using System.Buffers.Binary;
using System.Text;

namespace TF2Studio.HUD.Materials;

/// <summary>
/// Genera archivos binarios Valve Texture Format (VTF v7.2 BGRA8888 sin compresión)
/// y materiales VMT UnlitGeneric compatibles con Team Fortress 2 (Direct3D 9).
/// </summary>
public static class VtfGenerator
{
    public const int VtfHeaderSize = 80;
    private const uint VtfVersionMajor = 7;
    private const uint VtfVersionMinor = 2;
    public const uint ImageFormatBgra8888 = 12;
    private const int ImageFormatNone = -1;

    public const uint FlagEightBitAlpha = 0x00002000;

    // CLAMPS (0x4) | CLAMPT (0x8) | NOMIP (0x100) | NOLOD (0x200) | EIGHTBITALPHA (0x2000)
    public const uint DefaultUiFlags = 0x0000230C;

    public static byte[] CreateVtfFromPngBytes(byte[] pngBytes)
    {
        var decoded = PngDecoder.Decode(pngBytes);
        return CreateVtfFromRgba(decoded);
    }

    public static byte[] CreateVtfFromRgba(RgbaImage image)
    {
        ArgumentNullException.ThrowIfNull(image);

        var targetW = ToPowerOfTwo(image.Width);
        var targetH = ToPowerOfTwo(image.Height);
        return CreateVtfFromRgba(image, targetW, targetH);
    }

    public static byte[] CreateVtfFromRgba(RgbaImage image, int targetWidth, int targetHeight)
    {
        ArgumentNullException.ThrowIfNull(image);

        var targetW = ToPowerOfTwo(targetWidth, maxSize: 2048);
        var targetH = ToPowerOfTwo(targetHeight, maxSize: 2048);
        var pixels = (targetW == image.Width && targetH == image.Height)
            ? image.Pixels
            : ResizeBilinear(image, targetW, targetH);

        var output = new byte[VtfHeaderSize + pixels.Length];
        var span = output.AsSpan();

        // Firma "VTF\0"
        span[0] = (byte)'V';
        span[1] = (byte)'T';
        span[2] = (byte)'F';
        span[3] = 0;

        BinaryPrimitives.WriteUInt32LittleEndian(span[4..8], VtfVersionMajor);
        BinaryPrimitives.WriteUInt32LittleEndian(span[8..12], VtfVersionMinor);
        BinaryPrimitives.WriteUInt32LittleEndian(span[12..16], VtfHeaderSize);
        BinaryPrimitives.WriteUInt16LittleEndian(span[16..18], (ushort)targetW);
        BinaryPrimitives.WriteUInt16LittleEndian(span[18..20], (ushort)targetH);
        BinaryPrimitives.WriteUInt32LittleEndian(span[20..24], DefaultUiFlags);
        BinaryPrimitives.WriteUInt16LittleEndian(span[24..26], 1); // frames
        BinaryPrimitives.WriteUInt16LittleEndian(span[26..28], 0); // firstFrame
        // 28..32 padding0 = 0
        BinaryPrimitives.WriteSingleLittleEndian(span[32..36], 0.5f); // reflectivity R
        BinaryPrimitives.WriteSingleLittleEndian(span[36..40], 0.5f); // reflectivity G
        BinaryPrimitives.WriteSingleLittleEndian(span[40..44], 0.5f); // reflectivity B
        // 44..48 padding1 = 0
        BinaryPrimitives.WriteSingleLittleEndian(span[48..52], 1.0f); // bumpmapScale
        BinaryPrimitives.WriteUInt32LittleEndian(span[52..56], ImageFormatBgra8888);
        span[56] = 1; // mipmapCount
        BinaryPrimitives.WriteInt32LittleEndian(span[57..61], ImageFormatNone); // lowResImageFormat
        span[61] = 0; // lowResImageWidth
        span[62] = 0; // lowResImageHeight
        BinaryPrimitives.WriteUInt16LittleEndian(span[63..65], 1); // depth
        // 65..80 padding2 = 0

        ConvertRgbaToBgra(pixels, span[VtfHeaderSize..]);
        return output;
    }

    private static void ConvertRgbaToBgra(ReadOnlySpan<byte> rgba, Span<byte> bgra)
    {
        for (var i = 0; i + 3 < rgba.Length; i += 4)
        {
            bgra[i] = rgba[i + 2];     // B
            bgra[i + 1] = rgba[i + 1]; // G
            bgra[i + 2] = rgba[i];     // R
            bgra[i + 3] = rgba[i + 3]; // A
        }
    }

    public static byte[] CreateSolidWhiteVtf4x4()
    {
        var pixels = new byte[4 * 4 * 4];
        Array.Fill(pixels, (byte)255);
        return CreateVtfFromRgba(new RgbaImage(4, 4, pixels));
    }

    public static string BuildVmtContent(string baseTextureRelativeToMaterials)
    {
        var normalized = baseTextureRelativeToMaterials.Replace('\\', '/').TrimStart('/');
        var sb = new StringBuilder();
        sb.AppendLine("\"UnlitGeneric\"");
        sb.AppendLine("{");
        sb.AppendLine($"\t\"$basetexture\"\t\t\"{normalized}\"");
        sb.AppendLine("\t\"$translucent\"\t\t\"1\"");
        sb.AppendLine("\t\"$vertexcolor\"\t\t\"1\"");
        sb.AppendLine("\t\"$vertexalpha\"\t\t\"1\"");
        sb.AppendLine("\t\"$no_fullbright\"\t\"1\"");
        sb.AppendLine("\t\"$ignorez\"\t\t\"1\"");
        sb.AppendLine("\t\"$nolod\"\t\t\"1\"");
        sb.AppendLine("}");
        return sb.ToString();
    }

    public static int ToPowerOfTwo(int value, int maxSize = 1024)
    {
        var maxPow = Math.Clamp(maxSize, 4, 2048);
        var clamped = Math.Clamp(value, 4, maxPow);
        var power = 4;
        while (power < clamped && power < maxPow)
        {
            power <<= 1;
        }

        // Elegir la potencia de 2 más cercana para minimizar deformación (ej. 300 -> 256, 400 -> 512)
        var lower = power >> 1;
        if (lower >= 4 && (clamped - lower) < (power - clamped))
        {
            return lower;
        }

        return power;
    }

    private static byte[] ResizeBilinear(RgbaImage src, int dstW, int dstH)
    {
        var dst = new byte[dstW * dstH * 4];
        for (var y = 0; y < dstH; y++)
        {
            var sy = (y + 0.5) * src.Height / dstH - 0.5;
            var y0 = Math.Clamp((int)Math.Floor(sy), 0, src.Height - 1);
            var y1 = Math.Clamp(y0 + 1, 0, src.Height - 1);
            var fy = Math.Clamp(sy - y0, 0.0, 1.0);

            for (var x = 0; x < dstW; x++)
            {
                var sx = (x + 0.5) * src.Width / dstW - 0.5;
                var x0 = Math.Clamp((int)Math.Floor(sx), 0, src.Width - 1);
                var x1 = Math.Clamp(x0 + 1, 0, src.Width - 1);
                var fx = Math.Clamp(sx - x0, 0.0, 1.0);

                var idx00 = (y0 * src.Width + x0) * 4;
                var idx10 = (y0 * src.Width + x1) * 4;
                var idx01 = (y1 * src.Width + x0) * 4;
                var idx11 = (y1 * src.Width + x1) * 4;
                var outIdx = (y * dstW + x) * 4;

                var w00 = (1.0 - fx) * (1.0 - fy);
                var w10 = fx * (1.0 - fy);
                var w01 = (1.0 - fx) * fy;
                var w11 = fx * fy;

                var a00 = src.Pixels[idx00 + 3] / 255.0;
                var a10 = src.Pixels[idx10 + 3] / 255.0;
                var a01 = src.Pixels[idx01 + 3] / 255.0;
                var a11 = src.Pixels[idx11 + 3] / 255.0;

                var alphaSum = w00 * a00 + w10 * a10 + w01 * a01 + w11 * a11;
                if (alphaSum <= 1e-6)
                {
                    dst[outIdx] = 0;
                    dst[outIdx + 1] = 0;
                    dst[outIdx + 2] = 0;
                    dst[outIdx + 3] = 0;
                    continue;
                }

                for (var c = 0; c < 3; c++)
                {
                    var premul =
                        w00 * a00 * src.Pixels[idx00 + c] +
                        w10 * a10 * src.Pixels[idx10 + c] +
                        w01 * a01 * src.Pixels[idx01 + c] +
                        w11 * a11 * src.Pixels[idx11 + c];
                    dst[outIdx + c] = (byte)Math.Clamp(Math.Round(premul / alphaSum), 0, 255);
                }

                dst[outIdx + 3] = (byte)Math.Clamp(Math.Round(alphaSum * 255.0), 0, 255);
            }
        }

        return dst;
    }
}

