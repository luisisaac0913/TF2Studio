using System.Numerics;
using HelixToolkit.Geometry;
using HelixToolkit.SharpDX;
using TF2Studio.Models.Entities;
using MeshGeometry3D = HelixToolkit.SharpDX.MeshGeometry3D;

namespace TF2Studio.App.Services;

/// <summary>
/// Genera geometría 3D limpia para previsualizar modelos del catálogo de TF2 o cajas de límites .mdl.
/// </summary>
public static class ModelPreviewMeshFactory
{
    public static MeshGeometry3D BuildPreviewMesh(Tf2ModelCatalogItem item, MdlHeaderInfo? mdlHeader = null)
    {
        var builder = new MeshBuilder(true, true);

        if (mdlHeader is { IsValid: true })
        {
            var dx = Math.Max(0.4f, (mdlHeader.HullMax.X - mdlHeader.HullMin.X) * 0.05f);
            var dy = Math.Max(0.4f, (mdlHeader.HullMax.Z - mdlHeader.HullMin.Z) * 0.05f);
            var dz = Math.Max(0.4f, (mdlHeader.HullMax.Y - mdlHeader.HullMin.Y) * 0.05f);

            // En TF2 el eje vertical es Z; orientamos Y vertical para el visor 3D
            builder.AddBox(new Vector3(0, dy / 2f, 0), dx, dy, dz);
            return builder.ToMeshGeometry3D();
        }

        switch (item.Silhouette)
        {
            case ModelSilhouetteType.Character:
                BuildCharacterSilhouette(builder, (float)item.ApproxWidth, (float)item.ApproxHeight, (float)item.ApproxDepth);
                break;
            case ModelSilhouetteType.Launcher:
            case ModelSilhouetteType.Minigun:
                BuildHeavyWeaponSilhouette(builder, (float)item.ApproxWidth, (float)item.ApproxHeight, (float)item.ApproxDepth);
                break;
            case ModelSilhouetteType.Melee:
                BuildMeleeSilhouette(builder, (float)item.ApproxWidth, (float)item.ApproxHeight, (float)item.ApproxDepth);
                break;
            case ModelSilhouetteType.Medigun:
            case ModelSilhouetteType.Rifle:
            case ModelSilhouetteType.Shotgun:
            case ModelSilhouetteType.Pistol:
                BuildFirearmSilhouette(builder, (float)item.ApproxWidth, (float)item.ApproxHeight, (float)item.ApproxDepth);
                break;
            default:
                builder.AddBox(
                    new Vector3(0, (float)item.ApproxHeight / 2f, 0),
                    (float)item.ApproxWidth,
                    (float)item.ApproxHeight,
                    (float)item.ApproxDepth);
                break;
        }

        return builder.ToMeshGeometry3D();
    }

    public static MeshGeometry3D BuildFromObjData(ObjMeshData data)
    {
        var builder = new MeshBuilder(true, false);
        foreach (var p in data.Positions)
        {
            builder.Positions.Add(new Vector3(p.X, p.Y, p.Z));
        }

        if (builder.Normals is not null)
        {
            foreach (var n in data.Normals)
            {
                builder.Normals.Add(new Vector3(n.X, n.Y, n.Z));
            }
        }

        foreach (var idx in data.Indices)
        {
            builder.TriangleIndices.Add(idx);
        }

        return builder.ToMeshGeometry3D();
    }

    private static void BuildCharacterSilhouette(MeshBuilder builder, float width, float height, float depth)
    {
        var legH = height * 0.42f;
        var torsoH = height * 0.36f;
        var headRadius = height * 0.11f;

        // Piernas
        builder.AddBox(new Vector3(-width * 0.16f, legH * 0.5f, 0), width * 0.22f, legH, depth * 0.38f);
        builder.AddBox(new Vector3(width * 0.16f, legH * 0.5f, 0), width * 0.22f, legH, depth * 0.38f);

        // Torso
        builder.AddBox(new Vector3(0, legH + torsoH * 0.5f, 0), width * 0.54f, torsoH, depth * 0.52f);

        // Brazos
        builder.AddBox(new Vector3(-width * 0.38f, legH + torsoH * 0.48f, 0), width * 0.18f, torsoH * 0.85f, depth * 0.32f);
        builder.AddBox(new Vector3(width * 0.38f, legH + torsoH * 0.48f, 0), width * 0.18f, torsoH * 0.85f, depth * 0.32f);

        // Cabeza
        builder.AddSphere(new Vector3(0, legH + torsoH + headRadius * 1.15f, 0), headRadius, 20, 14);
    }

    private static void BuildFirearmSilhouette(MeshBuilder builder, float length, float height, float thickness)
    {
        var centerY = height * 0.7f;
        // Cuerpo principal
        builder.AddBox(new Vector3(0, centerY, 0), length * 0.65f, height * 0.45f, thickness);
        // Cañón
        builder.AddCylinder(
            new Vector3(length * 0.15f, centerY + height * 0.12f, 0),
            new Vector3(length * 0.62f, centerY + height * 0.12f, 0),
            thickness * 0.28f,
            16);
        // Empuñadura
        builder.AddBox(new Vector3(-length * 0.18f, centerY - height * 0.38f, 0), length * 0.14f, height * 0.45f, thickness * 0.75f);
    }

    private static void BuildHeavyWeaponSilhouette(MeshBuilder builder, float length, float height, float thickness)
    {
        var centerY = height * 0.65f;
        builder.AddBox(new Vector3(-length * 0.12f, centerY, 0), length * 0.45f, height * 0.55f, thickness * 0.8f);
        builder.AddCylinder(
            new Vector3(length * 0.05f, centerY, 0),
            new Vector3(length * 0.58f, centerY, 0),
            thickness * 0.36f,
            20);
        builder.AddBox(new Vector3(-length * 0.25f, centerY + height * 0.32f, 0), length * 0.2f, height * 0.16f, thickness * 0.45f);
    }

    private static void BuildMeleeSilhouette(MeshBuilder builder, float width, float height, float depth)
    {
        builder.AddCylinder(new Vector3(0, 0.1f, 0), new Vector3(0, height * 0.75f, 0), Math.Max(0.08f, width * 0.25f), 14);
        builder.AddBox(new Vector3(0, height * 0.82f, 0), width * 1.1f, height * 0.24f, depth * 0.9f);
    }
}
