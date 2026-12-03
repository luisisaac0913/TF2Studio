using System.Buffers.Binary;
using System.Text;

namespace TF2Studio.Models.Parsing;

public sealed record VpkArchiveEntry(
    ushort ArchiveIndex,
    uint EntryOffset,
    uint EntryLength,
    byte[] PreloadBytes,
    int InlineDataBaseOffset);

/// <summary>
/// Lector ligero del árbol de directorios y extractor de bytes Source VPK v1/v2 (ej. tf2_misc_dir.vpk) en C# puro.
/// </summary>
public static class VpkDirectoryReader
{
    private const uint VpkSignature = 0x55AA1234;
    private const ushort InlineArchiveIndex = 0x7FFF;

    public static IReadOnlyList<string> ReadEntriesByExtension(
        string vpkDirectoryFilePath,
        string targetExtension,
        string? requiredPathPrefix = null)
    {
        if (string.IsNullOrWhiteSpace(vpkDirectoryFilePath) || !File.Exists(vpkDirectoryFilePath))
        {
            return [];
        }

        var cleanExt = targetExtension.TrimStart('.').ToLowerInvariant();
        var cleanPrefix = string.IsNullOrWhiteSpace(requiredPathPrefix)
            ? null
            : requiredPathPrefix.Replace('\\', '/').TrimStart('/');

        var results = new List<string>();
        using var stream = new FileStream(vpkDirectoryFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        if (!TryReadHeader(stream, reader, out var headerSize, out var treeSize))
        {
            return [];
        }

        stream.Position = headerSize;
        var treeEnd = Math.Min(stream.Length, headerSize + (long)treeSize);
        Span<byte> entryMeta = stackalloc byte[18];

        while (stream.Position < treeEnd)
        {
            var ext = ReadNullTerminatedUtf8(stream, treeEnd);
            if (string.IsNullOrEmpty(ext))
            {
                break;
            }

            var extMatches = string.Equals(ext, cleanExt, StringComparison.OrdinalIgnoreCase);

            while (stream.Position < treeEnd)
            {
                var path = ReadNullTerminatedUtf8(stream, treeEnd);
                if (string.IsNullOrEmpty(path))
                {
                    break;
                }

                var normalizedDir = path == " " ? string.Empty : path.Replace('\\', '/').Trim('/');

                while (stream.Position < treeEnd)
                {
                    var fileName = ReadNullTerminatedUtf8(stream, treeEnd);
                    if (string.IsNullOrEmpty(fileName))
                    {
                        break;
                    }

                    if (stream.Position + 18 > treeEnd || stream.Read(entryMeta) < 18)
                    {
                        return results;
                    }

                    var preloadBytes = BinaryPrimitives.ReadUInt16LittleEndian(entryMeta.Slice(4, 2));
                    if (preloadBytes > 0)
                    {
                        stream.Position = Math.Min(treeEnd, stream.Position + preloadBytes);
                    }

                    if (!extMatches)
                    {
                        continue;
                    }

                    var fullEntryPath = string.IsNullOrEmpty(normalizedDir)
                        ? $"{fileName}.{ext}"
                        : $"{normalizedDir}/{fileName}.{ext}";

                    if (cleanPrefix is null ||
                        fullEntryPath.StartsWith(cleanPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        results.Add(fullEntryPath);
                    }
                }
            }
        }

        return results;
    }

    public static byte[]? ReadEntryBytes(string vpkDirectoryFilePath, string targetRelativePath)
    {
        if (string.IsNullOrWhiteSpace(vpkDirectoryFilePath) ||
            string.IsNullOrWhiteSpace(targetRelativePath) ||
            !File.Exists(vpkDirectoryFilePath))
        {
            return null;
        }

        var normalizedTarget = targetRelativePath.Replace('\\', '/').TrimStart('/');
        var lastSlash = normalizedTarget.LastIndexOf('/');
        var targetDir = lastSlash > 0 ? normalizedTarget[..lastSlash] : string.Empty;
        var fileWithExt = lastSlash >= 0 ? normalizedTarget[(lastSlash + 1)..] : normalizedTarget;

        var lastDot = fileWithExt.LastIndexOf('.');
        if (lastDot <= 0 || lastDot == fileWithExt.Length - 1)
        {
            return null;
        }

        var targetName = fileWithExt[..lastDot];
        var targetExt = fileWithExt[(lastDot + 1)..];

        using var stream = new FileStream(vpkDirectoryFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        if (!TryReadHeader(stream, reader, out var headerSize, out var treeSize))
        {
            return null;
        }

        stream.Position = headerSize;
        var treeEnd = Math.Min(stream.Length, headerSize + (long)treeSize);
        Span<byte> entryMeta = stackalloc byte[18];

        while (stream.Position < treeEnd)
        {
            var ext = ReadNullTerminatedUtf8(stream, treeEnd);
            if (string.IsNullOrEmpty(ext))
            {
                break;
            }

            var extMatches = string.Equals(ext, targetExt, StringComparison.OrdinalIgnoreCase);

            while (stream.Position < treeEnd)
            {
                var path = ReadNullTerminatedUtf8(stream, treeEnd);
                if (string.IsNullOrEmpty(path))
                {
                    break;
                }

                var normalizedDir = path == " " ? string.Empty : path.Replace('\\', '/').Trim('/');
                var dirMatches = extMatches && string.Equals(normalizedDir, targetDir, StringComparison.OrdinalIgnoreCase);

                while (stream.Position < treeEnd)
                {
                    var fileName = ReadNullTerminatedUtf8(stream, treeEnd);
                    if (string.IsNullOrEmpty(fileName))
                    {
                        break;
                    }

                    if (stream.Position + 18 > treeEnd || stream.Read(entryMeta) < 18)
                    {
                        return null;
                    }

                    var preloadBytes = BinaryPrimitives.ReadUInt16LittleEndian(entryMeta.Slice(4, 2));
                    var archiveIndex = BinaryPrimitives.ReadUInt16LittleEndian(entryMeta.Slice(6, 2));
                    var entryOffset = BinaryPrimitives.ReadUInt32LittleEndian(entryMeta.Slice(8, 4));
                    var entryLength = BinaryPrimitives.ReadUInt32LittleEndian(entryMeta.Slice(12, 4));

                    if (dirMatches && string.Equals(fileName, targetName, StringComparison.OrdinalIgnoreCase))
                    {
                        var totalLength = checked((int)(preloadBytes + entryLength));
                        var buffer = new byte[totalLength];

                        if (preloadBytes > 0)
                        {
                            stream.ReadExactly(buffer, 0, preloadBytes);
                        }

                        if (entryLength > 0)
                        {
                            if (archiveIndex == InlineArchiveIndex)
                            {
                                stream.Position = headerSize + (long)treeSize + entryOffset;
                                stream.ReadExactly(buffer, preloadBytes, (int)entryLength);
                            }
                            else
                            {
                                var chunkPath = ResolveArchiveChunkPath(vpkDirectoryFilePath, archiveIndex);
                                if (!File.Exists(chunkPath))
                                {
                                    return null;
                                }

                                using var chunkStream = new FileStream(chunkPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                                chunkStream.Position = entryOffset;
                                chunkStream.ReadExactly(buffer, preloadBytes, (int)entryLength);
                            }
                        }

                        return buffer;
                    }

                    if (preloadBytes > 0)
                    {
                        stream.Position = Math.Min(treeEnd, stream.Position + preloadBytes);
                    }
                }
            }
        }

        return null;
    }

    public static Dictionary<string, VpkArchiveEntry> BuildIndex(string vpkDirectoryFilePath)
    {
        var index = new Dictionary<string, VpkArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(vpkDirectoryFilePath) || !File.Exists(vpkDirectoryFilePath))
        {
            return index;
        }

        using var stream = new FileStream(vpkDirectoryFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        if (!TryReadHeader(stream, reader, out var headerSize, out var treeSize))
        {
            return index;
        }

        stream.Position = headerSize;
        var treeEnd = Math.Min(stream.Length, headerSize + (long)treeSize);
        var inlineBaseOffset = checked((int)(headerSize + treeSize));
        Span<byte> entryMeta = stackalloc byte[18];

        while (stream.Position < treeEnd)
        {
            var ext = ReadNullTerminatedUtf8(stream, treeEnd);
            if (string.IsNullOrEmpty(ext))
            {
                break;
            }

            while (stream.Position < treeEnd)
            {
                var path = ReadNullTerminatedUtf8(stream, treeEnd);
                if (string.IsNullOrEmpty(path))
                {
                    break;
                }

                var normalizedDir = path == " " ? string.Empty : path.Replace('\\', '/').Trim('/');

                while (stream.Position < treeEnd)
                {
                    var fileName = ReadNullTerminatedUtf8(stream, treeEnd);
                    if (string.IsNullOrEmpty(fileName))
                    {
                        break;
                    }

                    if (stream.Position + 18 > treeEnd || stream.Read(entryMeta) < 18)
                    {
                        return index;
                    }

                    var preloadLen = BinaryPrimitives.ReadUInt16LittleEndian(entryMeta.Slice(4, 2));
                    var archiveIndex = BinaryPrimitives.ReadUInt16LittleEndian(entryMeta.Slice(6, 2));
                    var entryOffset = BinaryPrimitives.ReadUInt32LittleEndian(entryMeta.Slice(8, 4));
                    var entryLength = BinaryPrimitives.ReadUInt32LittleEndian(entryMeta.Slice(12, 4));

                    byte[] preload = [];
                    if (preloadLen > 0)
                    {
                        var safeLen = (int)Math.Min(preloadLen, treeEnd - stream.Position);
                        if (safeLen > 0)
                        {
                            preload = new byte[safeLen];
                            stream.ReadExactly(preload, 0, safeLen);
                        }
                    }

                    var fullPath = string.IsNullOrEmpty(normalizedDir)
                        ? $"{fileName}.{ext}"
                        : $"{normalizedDir}/{fileName}.{ext}";

                    index.TryAdd(fullPath, new VpkArchiveEntry(
                        archiveIndex,
                        entryOffset,
                        entryLength,
                        preload,
                        inlineBaseOffset));
                }
            }
        }

        return index;
    }

    public static byte[]? ReadIndexedEntryBytes(string vpkDirectoryFilePath, VpkArchiveEntry entry)
    {
        if (string.IsNullOrWhiteSpace(vpkDirectoryFilePath) || !File.Exists(vpkDirectoryFilePath))
        {
            return null;
        }

        var preloadLen = entry.PreloadBytes.Length;
        var totalLength = checked((int)(preloadLen + entry.EntryLength));
        var buffer = new byte[totalLength];

        if (preloadLen > 0)
        {
            entry.PreloadBytes.CopyTo(buffer, 0);
        }

        if (entry.EntryLength > 0)
        {
            if (entry.ArchiveIndex == InlineArchiveIndex)
            {
                using var dirStream = new FileStream(vpkDirectoryFilePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                dirStream.Position = entry.InlineDataBaseOffset + (long)entry.EntryOffset;
                dirStream.ReadExactly(buffer, preloadLen, (int)entry.EntryLength);
            }
            else
            {
                var chunkPath = ResolveArchiveChunkPath(vpkDirectoryFilePath, entry.ArchiveIndex);
                if (!File.Exists(chunkPath))
                {
                    return null;
                }

                using var chunkStream = new FileStream(chunkPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                chunkStream.Position = entry.EntryOffset;
                chunkStream.ReadExactly(buffer, preloadLen, (int)entry.EntryLength);
            }
        }

        return buffer;
    }

    private static string ResolveArchiveChunkPath(string vpkDirectoryFilePath, ushort archiveIndex)
    {
        var dir = Path.GetDirectoryName(vpkDirectoryFilePath) ?? string.Empty;
        var fileName = Path.GetFileName(vpkDirectoryFilePath);
        const string dirSuffix = "_dir.vpk";

        var prefix = fileName.EndsWith(dirSuffix, StringComparison.OrdinalIgnoreCase)
            ? fileName[..^dirSuffix.Length]
            : Path.GetFileNameWithoutExtension(fileName);

        return Path.Combine(dir, $"{prefix}_{archiveIndex:D3}.vpk");
    }

    private static bool TryReadHeader(Stream stream, BinaryReader reader, out int headerSize, out uint treeSize)
    {
        headerSize = 0;
        treeSize = 0;
        if (stream.Length < 12)
        {
            return false;
        }

        var signature = reader.ReadUInt32();
        var version = reader.ReadUInt32();
        treeSize = reader.ReadUInt32();
        if (signature != VpkSignature || (version != 1 && version != 2))
        {
            return false;
        }

        if (version == 2 && stream.Length < 28)
        {
            return false;
        }

        headerSize = version == 2 ? 28 : 12;
        return true;
    }

    private static string ReadNullTerminatedUtf8(Stream stream, long limit)
    {
        Span<byte> stackBuf = stackalloc byte[256];
        var len = 0;
        List<byte>? overflow = null;

        while (stream.Position < limit)
        {
            var b = stream.ReadByte();
            if (b <= 0)
            {
                break;
            }

            if (overflow is not null)
            {
                overflow.Add((byte)b);
            }
            else if (len < stackBuf.Length)
            {
                stackBuf[len++] = (byte)b;
            }
            else
            {
                overflow = new List<byte>(stackBuf.Length * 2);
                overflow.AddRange(stackBuf);
                overflow.Add((byte)b);
            }
        }

        if (overflow is not null)
        {
            return Encoding.UTF8.GetString(overflow.ToArray());
        }

        return len == 0 ? string.Empty : Encoding.UTF8.GetString(stackBuf[..len]);
    }
}
