using System.Buffers.Binary;
using System.Text;

namespace TF2Studio.HUD.Scheme;

/// <summary>
/// Verifica en C# puro si un archivo TTF/OTF contiene glifos mapeados (no .notdef)
/// en su tabla 'cmap' (formatos 4 y 12) para todos los caracteres visibles de un texto.
/// </summary>
internal static class TtfGlyphSupportHelper
{
    public static bool SupportsAllCharacters(string fontFilePath, string? text)
    {
        if (string.IsNullOrWhiteSpace(fontFilePath) || !File.Exists(fontFilePath))
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        var bytes = File.ReadAllBytes(fontFilePath);
        return SupportsAllCharacters(bytes, text);
    }

    public static bool SupportsAllCharacters(ReadOnlySpan<byte> fontBytes, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return true;
        }

        if (!TryFindCmapTable(fontBytes, out var cmapOffset, out var cmapLength))
        {
            return false;
        }

        var cmap = fontBytes.Slice(cmapOffset, cmapLength);
        if (!TrySelectBestSubtables(cmap, out var format12Offset, out var format4Offset))
        {
            return false;
        }

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsWhiteSpace(rune))
            {
                continue;
            }

            var cp = (uint)rune.Value;
            var glyphId = 0u;
            if (format12Offset >= 0)
            {
                glyphId = LookupFormat12(cmap[format12Offset..], cp);
            }

            if (glyphId == 0 && format4Offset >= 0 && cp <= 0xFFFF)
            {
                glyphId = LookupFormat4(cmap[format4Offset..], (ushort)cp);
            }

            if (glyphId == 0)
            {
                return false;
            }
        }

        return true;
    }

    private static bool TryFindCmapTable(ReadOnlySpan<byte> fontBytes, out int offset, out int length)
    {
        offset = 0;
        length = 0;
        if (fontBytes.Length < 12)
        {
            return false;
        }

        var numTables = BinaryPrimitives.ReadUInt16BigEndian(fontBytes[4..6]);
        if (12 + numTables * 16 > fontBytes.Length)
        {
            return false;
        }

        for (var i = 0; i < numTables; i++)
        {
            var entry = fontBytes.Slice(12 + i * 16, 16);
            if (entry[0] == (byte)'c' &&
                entry[1] == (byte)'m' &&
                entry[2] == (byte)'a' &&
                entry[3] == (byte)'p')
            {
                var tableOffset = BinaryPrimitives.ReadUInt32BigEndian(entry[8..12]);
                var tableLength = BinaryPrimitives.ReadUInt32BigEndian(entry[12..16]);
                if (tableOffset + tableLength <= (ulong)fontBytes.Length && tableLength >= 4)
                {
                    offset = (int)tableOffset;
                    length = (int)tableLength;
                    return true;
                }

                return false;
            }
        }

        return false;
    }

    private static bool TrySelectBestSubtables(ReadOnlySpan<byte> cmap, out int format12Offset, out int format4Offset)
    {
        format12Offset = -1;
        format4Offset = -1;
        if (cmap.Length < 4)
        {
            return false;
        }

        var numSubtables = BinaryPrimitives.ReadUInt16BigEndian(cmap[2..4]);
        if (4 + numSubtables * 8 > cmap.Length)
        {
            return false;
        }

        for (var i = 0; i < numSubtables; i++)
        {
            var record = cmap.Slice(4 + i * 8, 8);
            var subOffset = (int)BinaryPrimitives.ReadUInt32BigEndian(record[4..8]);
            if (subOffset < 0 || subOffset + 2 > cmap.Length)
            {
                continue;
            }

            var format = BinaryPrimitives.ReadUInt16BigEndian(cmap[subOffset..(subOffset + 2)]);
            if (format == 12 && format12Offset < 0)
            {
                format12Offset = subOffset;
            }
            else if (format == 4 && format4Offset < 0)
            {
                format4Offset = subOffset;
            }
        }

        return format12Offset >= 0 || format4Offset >= 0;
    }

    private static uint LookupFormat12(ReadOnlySpan<byte> sub, uint codePoint)
    {
        if (sub.Length < 16)
        {
            return 0;
        }

        var numGroups = BinaryPrimitives.ReadUInt32BigEndian(sub[12..16]);
        var maxGroups = (uint)((sub.Length - 16) / 12);
        var count = Math.Min(numGroups, maxGroups);
        for (uint i = 0; i < count; i++)
        {
            var g = sub.Slice(16 + (int)i * 12, 12);
            var start = BinaryPrimitives.ReadUInt32BigEndian(g[0..4]);
            var end = BinaryPrimitives.ReadUInt32BigEndian(g[4..8]);
            var startGlyph = BinaryPrimitives.ReadUInt32BigEndian(g[8..12]);
            if (codePoint >= start && codePoint <= end)
            {
                return startGlyph + (codePoint - start);
            }
        }

        return 0;
    }

    private static uint LookupFormat4(ReadOnlySpan<byte> sub, ushort codePoint)
    {
        if (sub.Length < 14)
        {
            return 0;
        }

        var segCountX2 = BinaryPrimitives.ReadUInt16BigEndian(sub[6..8]);
        var segCount = segCountX2 / 2;
        var endCodesOffset = 14;
        var startCodesOffset = endCodesOffset + segCount * 2 + 2;
        var idDeltasOffset = startCodesOffset + segCount * 2;
        var idRangeOffsetsOffset = idDeltasOffset + segCount * 2;

        if (idRangeOffsetsOffset + segCount * 2 > sub.Length)
        {
            return 0;
        }

        for (var i = 0; i < segCount; i++)
        {
            var endCode = BinaryPrimitives.ReadUInt16BigEndian(sub.Slice(endCodesOffset + i * 2, 2));
            var startCode = BinaryPrimitives.ReadUInt16BigEndian(sub.Slice(startCodesOffset + i * 2, 2));
            if (codePoint < startCode || codePoint > endCode)
            {
                continue;
            }

            var idDelta = BinaryPrimitives.ReadInt16BigEndian(sub.Slice(idDeltasOffset + i * 2, 2));
            var idRangeOffsetPos = idRangeOffsetsOffset + i * 2;
            var idRangeOffset = BinaryPrimitives.ReadUInt16BigEndian(sub.Slice(idRangeOffsetPos, 2));
            if (idRangeOffset == 0)
            {
                return (ushort)(codePoint + idDelta);
            }

            var glyphOffset = idRangeOffsetPos + idRangeOffset + (codePoint - startCode) * 2;
            if (glyphOffset + 2 > sub.Length)
            {
                return 0;
            }

            var glyphIndex = BinaryPrimitives.ReadUInt16BigEndian(sub.Slice(glyphOffset, 2));
            return glyphIndex == 0 ? 0u : (ushort)(glyphIndex + idDelta);
        }

        return 0;
    }
}
