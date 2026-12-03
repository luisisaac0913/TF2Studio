using System.Globalization;
using TF2Studio.Models.Entities;

namespace TF2Studio.Models.Parsing;

/// <summary>
/// Cargador ligero en C# puro para mallas Wavefront (.obj) usado en previsualización y pruebas.
/// </summary>
public static class ObjMeshLoader
{
    public static ObjMeshData? Load(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
        {
            return null;
        }

        var rawPositions = new List<(float X, float Y, float Z)>();
        var rawNormals = new List<(float X, float Y, float Z)>();

        var outPositions = new List<(float X, float Y, float Z)>();
        var outNormals = new List<(float X, float Y, float Z)>();
        var outIndices = new List<int>();

        foreach (var rawLine in File.ReadLines(filePath))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0)
            {
                continue;
            }

            if (parts[0] == "v" && parts.Length >= 4 &&
                TryParseFloat(parts[1], out var vx) &&
                TryParseFloat(parts[2], out var vy) &&
                TryParseFloat(parts[3], out var vz))
            {
                rawPositions.Add((vx, vy, vz));
            }
            else if (parts[0] == "vn" && parts.Length >= 4 &&
                     TryParseFloat(parts[1], out var nx) &&
                     TryParseFloat(parts[2], out var ny) &&
                     TryParseFloat(parts[3], out var nz))
            {
                rawNormals.Add((nx, ny, nz));
            }
            else if (parts[0] == "f" && parts.Length >= 4)
            {
                var faceVertices = new List<(int PosIdx, int? NormIdx)>();
                for (var i = 1; i < parts.Length; i++)
                {
                    if (TryParseFaceVertex(parts[i], rawPositions.Count, rawNormals.Count, out var posIdx, out var normIdx))
                    {
                        faceVertices.Add((posIdx, normIdx));
                    }
                }

                for (var i = 1; i + 1 < faceVertices.Count; i++)
                {
                    var a = faceVertices[0];
                    var b = faceVertices[i];
                    var c = faceVertices[i + 1];

                    var p0 = rawPositions[a.PosIdx];
                    var p1 = rawPositions[b.PosIdx];
                    var p2 = rawPositions[c.PosIdx];
                    var fallbackNormal = ComputeNormal(p0, p1, p2);

                    var n0 = a.NormIdx is not null ? rawNormals[a.NormIdx.Value] : fallbackNormal;
                    var n1 = b.NormIdx is not null ? rawNormals[b.NormIdx.Value] : fallbackNormal;
                    var n2 = c.NormIdx is not null ? rawNormals[c.NormIdx.Value] : fallbackNormal;

                    var baseIndex = outPositions.Count;
                    outPositions.Add(p0);
                    outPositions.Add(p1);
                    outPositions.Add(p2);

                    outNormals.Add(n0);
                    outNormals.Add(n1);
                    outNormals.Add(n2);

                    outIndices.Add(baseIndex);
                    outIndices.Add(baseIndex + 1);
                    outIndices.Add(baseIndex + 2);
                }
            }
        }

        if (outPositions.Count == 0 || outIndices.Count == 0)
        {
            return null;
        }

        var minX = outPositions.Min(p => p.X);
        var minY = outPositions.Min(p => p.Y);
        var minZ = outPositions.Min(p => p.Z);
        var maxX = outPositions.Max(p => p.X);
        var maxY = outPositions.Max(p => p.Y);
        var maxZ = outPositions.Max(p => p.Z);

        return new ObjMeshData(outPositions, outNormals, outIndices, (minX, minY, minZ), (maxX, maxY, maxZ));
    }

    private static bool TryParseFaceVertex(
        string token,
        int posCount,
        int normCount,
        out int posIndex,
        out int? normIndex)
    {
        posIndex = -1;
        normIndex = null;

        var sub = token.Split('/');
        if (!int.TryParse(sub[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var rawPos))
        {
            return false;
        }

        posIndex = rawPos > 0 ? rawPos - 1 : posCount + rawPos;
        if (posIndex < 0 || posIndex >= posCount)
        {
            return false;
        }

        if (sub.Length >= 3 &&
            int.TryParse(sub[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var rawNorm))
        {
            var resolved = rawNorm > 0 ? rawNorm - 1 : normCount + rawNorm;
            if (resolved >= 0 && resolved < normCount)
            {
                normIndex = resolved;
            }
        }

        return true;
    }

    private static (float X, float Y, float Z) ComputeNormal(
        (float X, float Y, float Z) p0,
        (float X, float Y, float Z) p1,
        (float X, float Y, float Z) p2)
    {
        var ux = p1.X - p0.X;
        var uy = p1.Y - p0.Y;
        var uz = p1.Z - p0.Z;

        var vx = p2.X - p0.X;
        var vy = p2.Y - p0.Y;
        var vz = p2.Z - p0.Z;

        var nx = uy * vz - uz * vy;
        var ny = uz * vx - ux * vz;
        var nz = ux * vy - uy * vx;

        var len = MathF.Sqrt(nx * nx + ny * ny + nz * nz);
        return len > 1e-6f ? (nx / len, ny / len, nz / len) : (0f, 1f, 0f);
    }

    private static bool TryParseFloat(string text, out float value) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
}

