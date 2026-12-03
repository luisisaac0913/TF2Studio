using System.Buffers.Binary;
using System.Text;
using TF2Studio.Models.Entities;

namespace TF2Studio.Models.Parsing;

/// <summary>
/// Lector seguro de cabecera binaria Source Engine StudioMDL (.mdl / "IDST").
/// </summary>
public static class MdlHeaderReader
{
    public static MdlHeaderInfo Read(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return Invalid();
        }

        var bytes = File.ReadAllBytes(filePath);
        return Read(bytes);
    }

    public static MdlHeaderInfo Read(ReadOnlySpan<byte> data)
    {
        if (data.Length < 152)
        {
            return Invalid();
        }

        var signature = Encoding.ASCII.GetString(data[..4]);
        if (!string.Equals(signature, "IDST", StringComparison.Ordinal))
        {
            return new MdlHeaderInfo(false, signature, 0, string.Empty, (0, 0, 0), (0, 0, 0), 0, 0);
        }

        var version = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(4, 4));
        var rawName = data.Slice(12, 64);
        var zeroIndex = rawName.IndexOf((byte)0);
        var internalName = zeroIndex >= 0
            ? Encoding.ASCII.GetString(rawName[..zeroIndex])
            : Encoding.ASCII.GetString(rawName).TrimEnd();

        var hullMin = ReadVector3(data.Slice(116, 12));
        var hullMax = ReadVector3(data.Slice(128, 12));

        var textureCount = data.Length >= 208
            ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(204, 4))
            : 0;
        var bodyPartCount = data.Length >= 236
            ? BinaryPrimitives.ReadInt32LittleEndian(data.Slice(232, 4))
            : 0;

        var validVersion = version is >= 44 and <= 53;
        return new MdlHeaderInfo(
            validVersion,
            signature,
            version,
            internalName,
            hullMin,
            hullMax,
            Math.Max(0, textureCount),
            Math.Max(0, bodyPartCount));
    }

    private static (float X, float Y, float Z) ReadVector3(ReadOnlySpan<byte> slice) => (
        BinaryPrimitives.ReadSingleLittleEndian(slice[..4]),
        BinaryPrimitives.ReadSingleLittleEndian(slice.Slice(4, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(slice.Slice(8, 4)));

    private static MdlHeaderInfo Invalid() =>
        new(false, string.Empty, 0, string.Empty, (0, 0, 0), (0, 0, 0), 0, 0);
}

