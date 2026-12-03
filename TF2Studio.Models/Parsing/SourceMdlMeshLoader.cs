using System.Buffers.Binary;
using TF2Studio.Models.Entities;

namespace TF2Studio.Models.Parsing;

/// <summary>
/// Cargador en C# puro para mallas 3D de Source Engine (.mdl + .vvd + .dx90.vtx) en LOD 0.
/// </summary>
public static class SourceMdlMeshLoader
{
    private const uint IdstSignature = 0x54534449; // "IDST"
    private const uint IdsvSignature = 0x56534449; // "IDSV"

    private const byte StripIsTriList = 0x01;
    private const byte StripIsTriStrip = 0x02;

    public static ObjMeshData? Load(ReadOnlySpan<byte> mdlBytes, ReadOnlySpan<byte> vvdBytes, ReadOnlySpan<byte> vtxBytes)
    {
        if (mdlBytes.Length < 240 || vvdBytes.Length < 64 || vtxBytes.Length < 36)
        {
            return null;
        }

        if (BinaryPrimitives.ReadUInt32LittleEndian(mdlBytes[..4]) != IdstSignature ||
            BinaryPrimitives.ReadUInt32LittleEndian(vvdBytes[..4]) != IdsvSignature)
        {
            return null;
        }

        var vtxVersion = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes[..4]);
        if (vtxVersion != 7)
        {
            return null;
        }

        var vvdVertices = ReadVvdLod0Vertices(vvdBytes);
        if (vvdVertices.Count == 0)
        {
            return null;
        }

        var mdlBodyParts = ReadMdlBodyParts(mdlBytes);
        if (mdlBodyParts.Count == 0)
        {
            return null;
        }

        var vtxNumBodyParts = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(28, 4));
        var vtxBodyPartOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(32, 4));
        if (vtxNumBodyParts <= 0 || vtxBodyPartOffset <= 0 || vtxBodyPartOffset >= vtxBytes.Length)
        {
            return null;
        }

        var outPositions = new List<(float X, float Y, float Z)>();
        var outNormals = new List<(float X, float Y, float Z)>();
        var outIndices = new List<int>();
        var vertexRemap = new Dictionary<int, int>();

        var bodyPartCount = Math.Min(mdlBodyParts.Count, vtxNumBodyParts);
        for (var bpIdx = 0; bpIdx < bodyPartCount; bpIdx++)
        {
            var mdlBp = mdlBodyParts[bpIdx];
            var bpHeaderPos = vtxBodyPartOffset + bpIdx * 8;
            if (bpHeaderPos + 8 > vtxBytes.Length)
            {
                break;
            }

            var vtxNumModels = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(bpHeaderPos, 4));
            var vtxModelRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(bpHeaderPos + 4, 4));
            var vtxModelsBase = bpHeaderPos + vtxModelRelOffset;

            // Renderizar el submodelo principal de cada bodypart (índice 0)
            var modelCount = Math.Min(1, Math.Min(mdlBp.Models.Count, vtxNumModels));
            for (var mIdx = 0; mIdx < modelCount; mIdx++)
            {
                var mdlModel = mdlBp.Models[mIdx];
                var mHeaderPos = vtxModelsBase + mIdx * 8;
                if (mHeaderPos < 0 || mHeaderPos + 8 > vtxBytes.Length)
                {
                    continue;
                }

                var vtxNumLods = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(mHeaderPos, 4));
                var vtxLodRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(mHeaderPos + 4, 4));
                var lod0HeaderPos = mHeaderPos + vtxLodRelOffset;
                if (vtxNumLods <= 0 || lod0HeaderPos < 0 || lod0HeaderPos + 12 > vtxBytes.Length)
                {
                    continue;
                }

                var vtxNumMeshes = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(lod0HeaderPos, 4));
                var vtxMeshRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(lod0HeaderPos + 4, 4));
                var meshesBase = lod0HeaderPos + vtxMeshRelOffset;

                var meshCount = Math.Min(mdlModel.Meshes.Count, vtxNumMeshes);
                for (var meshIdx = 0; meshIdx < meshCount; meshIdx++)
                {
                    var mdlMesh = mdlModel.Meshes[meshIdx];
                    var meshHeaderPos = meshesBase + meshIdx * 9;
                    if (meshHeaderPos < 0 || meshHeaderPos + 9 > vtxBytes.Length)
                    {
                        continue;
                    }

                    var numStripGroups = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(meshHeaderPos, 4));
                    var stripGroupRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(meshHeaderPos + 4, 4));
                    var stripGroupsBase = meshHeaderPos + stripGroupRelOffset;

                    for (var sgIdx = 0; sgIdx < numStripGroups; sgIdx++)
                    {
                        var sgHeaderPos = stripGroupsBase + sgIdx * 25;
                        if (sgHeaderPos < 0 || sgHeaderPos + 25 > vtxBytes.Length)
                        {
                            break;
                        }

                        var numVerts = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(sgHeaderPos, 4));
                        var vertRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(sgHeaderPos + 4, 4));
                        var numIndices = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(sgHeaderPos + 8, 4));
                        var indexRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(sgHeaderPos + 12, 4));
                        var numStrips = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(sgHeaderPos + 16, 4));
                        var stripRelOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(sgHeaderPos + 20, 4));

                        var vertsBase = sgHeaderPos + vertRelOffset;
                        var indicesBase = sgHeaderPos + indexRelOffset;
                        var stripsBase = sgHeaderPos + stripRelOffset;

                        if (vertsBase < 0 || indicesBase < 0 || stripsBase < 0 ||
                            vertsBase + numVerts * 9 > vtxBytes.Length ||
                            indicesBase + numIndices * 2 > vtxBytes.Length)
                        {
                            continue;
                        }

                        var vertsSpan = vtxBytes.Slice(vertsBase, numVerts * 9);

                        for (var stripIdx = 0; stripIdx < numStrips; stripIdx++)
                        {
                            var stripHeaderPos = stripsBase + stripIdx * 27;
                            if (stripHeaderPos < 0 || stripHeaderPos + 27 > vtxBytes.Length)
                            {
                                break;
                            }

                            var stripNumIndices = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(stripHeaderPos, 4));
                            var stripIndexOffset = BinaryPrimitives.ReadInt32LittleEndian(vtxBytes.Slice(stripHeaderPos + 4, 4));
                            var stripFlags = vtxBytes[stripHeaderPos + 18];

                            if (stripNumIndices < 3 || stripIndexOffset < 0 || stripIndexOffset + stripNumIndices > numIndices)
                            {
                                continue;
                            }

                            if ((stripFlags & StripIsTriStrip) != 0)
                            {
                                for (var i = 0; i + 2 < stripNumIndices; i++)
                                {
                                    var i0 = BinaryPrimitives.ReadUInt16LittleEndian(vtxBytes.Slice(indicesBase + (stripIndexOffset + i) * 2, 2));
                                    var i1 = BinaryPrimitives.ReadUInt16LittleEndian(vtxBytes.Slice(indicesBase + (stripIndexOffset + i + 1) * 2, 2));
                                    var i2 = BinaryPrimitives.ReadUInt16LittleEndian(vtxBytes.Slice(indicesBase + (stripIndexOffset + i + 2) * 2, 2));

                                    var a = MapStripGroupVertex(i0, numVerts, vertsSpan, mdlModel.VertexStartIndex, mdlMesh.VertexOffset, vvdVertices, vertexRemap, outPositions, outNormals);
                                    var b = MapStripGroupVertex(i1, numVerts, vertsSpan, mdlModel.VertexStartIndex, mdlMesh.VertexOffset, vvdVertices, vertexRemap, outPositions, outNormals);
                                    var c = MapStripGroupVertex(i2, numVerts, vertsSpan, mdlModel.VertexStartIndex, mdlMesh.VertexOffset, vvdVertices, vertexRemap, outPositions, outNormals);

                                    if (a < 0 || b < 0 || c < 0 || a == b || b == c || a == c)
                                    {
                                        continue;
                                    }

                                    if ((i & 1) == 0)
                                    {
                                        outIndices.Add(a);
                                        outIndices.Add(b);
                                        outIndices.Add(c);
                                    }
                                    else
                                    {
                                        outIndices.Add(b);
                                        outIndices.Add(a);
                                        outIndices.Add(c);
                                    }
                                }
                            }
                            else if ((stripFlags & StripIsTriList) != 0 || stripFlags == 0)
                            {
                                for (var i = 0; i + 2 < stripNumIndices; i += 3)
                                {
                                    var i0 = BinaryPrimitives.ReadUInt16LittleEndian(vtxBytes.Slice(indicesBase + (stripIndexOffset + i) * 2, 2));
                                    var i1 = BinaryPrimitives.ReadUInt16LittleEndian(vtxBytes.Slice(indicesBase + (stripIndexOffset + i + 1) * 2, 2));
                                    var i2 = BinaryPrimitives.ReadUInt16LittleEndian(vtxBytes.Slice(indicesBase + (stripIndexOffset + i + 2) * 2, 2));

                                    var a = MapStripGroupVertex(i0, numVerts, vertsSpan, mdlModel.VertexStartIndex, mdlMesh.VertexOffset, vvdVertices, vertexRemap, outPositions, outNormals);
                                    var b = MapStripGroupVertex(i1, numVerts, vertsSpan, mdlModel.VertexStartIndex, mdlMesh.VertexOffset, vvdVertices, vertexRemap, outPositions, outNormals);
                                    var c = MapStripGroupVertex(i2, numVerts, vertsSpan, mdlModel.VertexStartIndex, mdlMesh.VertexOffset, vvdVertices, vertexRemap, outPositions, outNormals);

                                    if (a < 0 || b < 0 || c < 0 || a == b || b == c || a == c)
                                    {
                                        continue;
                                    }

                                    outIndices.Add(a);
                                    outIndices.Add(b);
                                    outIndices.Add(c);
                                }
                            }
                        }
                    }
                }
            }
        }

        if (outPositions.Count == 0 || outIndices.Count < 3)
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

    private static int MapStripGroupVertex(
        int stripGroupVertIndex,
        int numVerts,
        ReadOnlySpan<byte> vertsSpan,
        int modelVertexStartIndex,
        int meshVertexOffset,
        List<VvdVertex> vvdVertices,
        Dictionary<int, int> vertexRemap,
        List<(float X, float Y, float Z)> outPositions,
        List<(float X, float Y, float Z)> outNormals)
    {
        if (stripGroupVertIndex < 0 || stripGroupVertIndex >= numVerts)
        {
            return -1;
        }

        var vPos = stripGroupVertIndex * 9;
        var origMeshVertId = BinaryPrimitives.ReadUInt16LittleEndian(vertsSpan.Slice(vPos + 4, 2));
        var globalVvdIdx = modelVertexStartIndex + meshVertexOffset + origMeshVertId;
        if (globalVvdIdx < 0 || globalVvdIdx >= vvdVertices.Count)
        {
            return -1;
        }

        if (!vertexRemap.TryGetValue(globalVvdIdx, out var mappedIdx))
        {
            var v = vvdVertices[globalVvdIdx];
            mappedIdx = outPositions.Count;
            // Source Engine (Z arriba) -> Visor 3D (Y arriba)
            outPositions.Add((v.PosX, v.PosZ, -v.PosY));
            outNormals.Add((v.NormX, v.NormZ, -v.NormY));
            vertexRemap[globalVvdIdx] = mappedIdx;
        }

        return mappedIdx;
    }

    private static List<VvdVertex> ReadVvdLod0Vertices(ReadOnlySpan<byte> vvdBytes)
    {
        var numLod0Vertices = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(16, 4));
        var numFixups = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(48, 4));
        var fixupTableStart = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(52, 4));
        var vertexDataStart = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(56, 4));

        if (numLod0Vertices <= 0 || vertexDataStart < 64 || vertexDataStart >= vvdBytes.Length)
        {
            return [];
        }

        var result = new List<VvdVertex>(numLod0Vertices);
        var maxRawVertices = (vvdBytes.Length - vertexDataStart) / 48;

        if (numFixups > 0 && fixupTableStart >= 64 && fixupTableStart + numFixups * 12 <= vvdBytes.Length)
        {
            for (var i = 0; i < numFixups; i++)
            {
                var fPos = fixupTableStart + i * 12;
                var lod = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(fPos, 4));
                var sourceVertexId = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(fPos + 4, 4));
                var count = BinaryPrimitives.ReadInt32LittleEndian(vvdBytes.Slice(fPos + 8, 4));

                if (lod < 0 || sourceVertexId < 0 || count <= 0)
                {
                    continue;
                }

                for (var v = 0; v < count; v++)
                {
                    var rawIdx = sourceVertexId + v;
                    if (rawIdx >= maxRawVertices)
                    {
                        break;
                    }

                    result.Add(ReadVvdVertexAt(vvdBytes, vertexDataStart + rawIdx * 48));
                }
            }

            if (result.Count > 0)
            {
                return result;
            }
        }

        var directCount = Math.Min(numLod0Vertices, maxRawVertices);
        for (var i = 0; i < directCount; i++)
        {
            result.Add(ReadVvdVertexAt(vvdBytes, vertexDataStart + i * 48));
        }

        return result;
    }

    private static VvdVertex ReadVvdVertexAt(ReadOnlySpan<byte> vvdBytes, int offset) => new(
        BinaryPrimitives.ReadSingleLittleEndian(vvdBytes.Slice(offset + 16, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(vvdBytes.Slice(offset + 20, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(vvdBytes.Slice(offset + 24, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(vvdBytes.Slice(offset + 28, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(vvdBytes.Slice(offset + 32, 4)),
        BinaryPrimitives.ReadSingleLittleEndian(vvdBytes.Slice(offset + 36, 4)));

    private static List<MdlBodyPart> ReadMdlBodyParts(ReadOnlySpan<byte> mdlBytes)
    {
        var numBodyParts = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(232, 4));
        var bodyPartIndex = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(236, 4));

        var bodyParts = new List<MdlBodyPart>();
        if (numBodyParts <= 0 || bodyPartIndex <= 0 || bodyPartIndex >= mdlBytes.Length)
        {
            return bodyParts;
        }

        for (var bpIdx = 0; bpIdx < numBodyParts; bpIdx++)
        {
            var bpPos = bodyPartIndex + bpIdx * 16;
            if (bpPos + 16 > mdlBytes.Length)
            {
                break;
            }

            var numModels = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(bpPos + 4, 4));
            var modelIndexRel = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(bpPos + 12, 4));
            var modelsBase = bpPos + modelIndexRel;

            var models = new List<MdlModel>();
            for (var mIdx = 0; mIdx < numModels; mIdx++)
            {
                var mPos = modelsBase + mIdx * 148;
                if (mPos < 0 || mPos + 148 > mdlBytes.Length)
                {
                    break;
                }

                var numMeshes = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(mPos + 72, 4));
                var meshIndexRel = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(mPos + 76, 4));
                var vertexIndexBytes = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(mPos + 84, 4));
                var vertexStartIndex = vertexIndexBytes / 48;

                var meshes = new List<MdlMesh>();
                var meshesBase = mPos + meshIndexRel;
                for (var meshIdx = 0; meshIdx < numMeshes; meshIdx++)
                {
                    var meshPos = meshesBase + meshIdx * 116;
                    if (meshPos < 0 || meshPos + 116 > mdlBytes.Length)
                    {
                        break;
                    }

                    var meshVertOffset = BinaryPrimitives.ReadInt32LittleEndian(mdlBytes.Slice(meshPos + 12, 4));
                    meshes.Add(new MdlMesh(meshVertOffset));
                }

                models.Add(new MdlModel(vertexStartIndex, meshes));
            }

            bodyParts.Add(new MdlBodyPart(models));
        }

        return bodyParts;
    }

    private readonly record struct VvdVertex(
        float PosX,
        float PosY,
        float PosZ,
        float NormX,
        float NormY,
        float NormZ);

    private sealed record MdlBodyPart(List<MdlModel> Models);
    private sealed record MdlModel(int VertexStartIndex, List<MdlMesh> Meshes);
    private readonly record struct MdlMesh(int VertexOffset);
}
