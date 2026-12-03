using System.Globalization;
using TF2Studio.HUD.Models;
using TF2Studio.HUD.Vdf;

namespace TF2Studio.HUD.Materials;

public sealed record VmtMaterialInfo(
    string BaseTextureRelativePath,
    string BaseTextureVtfPath,
    HudColor? ColorTint,
    bool Translucent,
    bool VertexColor);

/// <summary>
/// Resuelve rutas de materiales VGUI hacia archivos .vmt / .vtf y extrae "$basetexture" y tinte de color.
/// </summary>
public static class VmtMaterialResolver
{
    public static VmtMaterialInfo? ParseVmt(string vmtContent, VdfParser? parser = null)
    {
        if (string.IsNullOrWhiteSpace(vmtContent))
        {
            return null;
        }

        var vdfParser = parser ?? new VdfParser();
        var doc = vdfParser.Parse(vmtContent);
        var root = doc.FirstRootBlock;
        if (root is null)
        {
            return null;
        }

        // Algunos materiales usan shader "Patch" con bloques "insert" / "replace"
        var insertBlock = root.FindBlock("insert");
        var replaceBlock = root.FindBlock("replace");

        var rawBaseTexture = replaceBlock?.GetPropertyValue("$basetexture")
            ?? insertBlock?.GetPropertyValue("$basetexture")
            ?? root.GetPropertyValue("$basetexture");

        if (string.IsNullOrWhiteSpace(rawBaseTexture))
        {
            return null;
        }

        var normalizedBase = NormalizeMaterialRelativePath(rawBaseTexture, defaultRootFolder: "materials");
        if (string.IsNullOrWhiteSpace(normalizedBase))
        {
            return null;
        }

        var colorRaw = replaceBlock?.GetPropertyValue("$color")
            ?? insertBlock?.GetPropertyValue("$color")
            ?? root.GetPropertyValue("$color")
            ?? replaceBlock?.GetPropertyValue("$color2")
            ?? insertBlock?.GetPropertyValue("$color2")
            ?? root.GetPropertyValue("$color2");

        var translucentRaw = replaceBlock?.GetPropertyValue("$translucent")
            ?? insertBlock?.GetPropertyValue("$translucent")
            ?? root.GetPropertyValue("$translucent");

        var vertexColorRaw = replaceBlock?.GetPropertyValue("$vertexcolor")
            ?? insertBlock?.GetPropertyValue("$vertexcolor")
            ?? root.GetPropertyValue("$vertexcolor");

        return new VmtMaterialInfo(
            BaseTextureRelativePath: normalizedBase,
            BaseTextureVtfPath: $"{normalizedBase}.vtf",
            ColorTint: ParseVmtColor(colorRaw),
            Translucent: string.Equals(translucentRaw?.Trim(), "1", StringComparison.Ordinal),
            VertexColor: string.Equals(vertexColorRaw?.Trim(), "1", StringComparison.Ordinal));
    }

    /// <summary>
    /// Convierte el valor VGUI de una propiedad "image" (p. ej. "../hud/ammo_blue_bg" o "glyph_friends")
    /// en rutas virtuales candidatas relativas a la raíz de TF2/HUD ("materials/..." sin extensión).
    /// </summary>
    public static IReadOnlyList<string> GetCandidateMaterialPaths(string? rawImageValue)
    {
        if (string.IsNullOrWhiteSpace(rawImageValue))
        {
            return [];
        }

        var cleaned = rawImageValue.Trim().Replace('\\', '/');
        if (cleaned.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase) ||
            cleaned.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[..^4];
        }

        var results = new List<string>();
        void AddCandidate(string path)
        {
            if (!string.IsNullOrWhiteSpace(path) &&
                !results.Contains(path, StringComparer.OrdinalIgnoreCase))
            {
                results.Add(path);
            }
        }

        var trimmed = cleaned.TrimStart('/');
        if (trimmed.StartsWith("materials/", StringComparison.OrdinalIgnoreCase))
        {
            AddCandidate(CollapseRelativePath(trimmed));
        }
        else if (trimmed.StartsWith("vgui/", StringComparison.OrdinalIgnoreCase))
        {
            AddCandidate(CollapseRelativePath($"materials/{trimmed}"));
            AddCandidate(CollapseRelativePath($"materials/vgui/{trimmed}"));
        }
        else
        {
            // En Source VGUI las rutas de "image" parten de materials/vgui/ (incluidos "../hud/...")
            AddCandidate(CollapseRelativePath($"materials/vgui/{trimmed}"));
            AddCandidate(CollapseRelativePath($"materials/{trimmed}"));
        }

        return results;
    }

    public static string NormalizeMaterialRelativePath(string rawPath, string defaultRootFolder = "materials")
    {
        var cleaned = rawPath.Trim().Replace('\\', '/').TrimStart('/');
        if (cleaned.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase) ||
            cleaned.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase))
        {
            cleaned = cleaned[..^4];
        }

        var combined = cleaned.StartsWith($"{defaultRootFolder}/", StringComparison.OrdinalIgnoreCase)
            ? cleaned
            : $"{defaultRootFolder}/{cleaned}";

        return CollapseRelativePath(combined);
    }

    public static HudColor? ParseVmtColor(string? rawColor)
    {
        if (string.IsNullOrWhiteSpace(rawColor))
        {
            return null;
        }

        var trimmed = rawColor.Trim();
        var isFloatBracket = trimmed.StartsWith('[') && trimmed.EndsWith(']');
        var isByteBrace = trimmed.StartsWith('{') && trimmed.EndsWith('}');

        var inner = trimmed.Trim('[', ']', '{', '}');
        var parts = inner.Split([' ', '\t', ','], StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length < 3 || parts.Length > 4)
        {
            return null;
        }

        if (isFloatBracket || (!isByteBrace && parts.Any(p => p.Contains('.'))))
        {
            if (!double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var rF) ||
                !double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var gF) ||
                !double.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out var bF))
            {
                return null;
            }

            var aF = 1.0;
            if (parts.Length == 4 &&
                !double.TryParse(parts[3], NumberStyles.Float, CultureInfo.InvariantCulture, out aF))
            {
                return null;
            }

            return new HudColor(
                (byte)Math.Clamp(Math.Round(rF * 255.0), 0, 255),
                (byte)Math.Clamp(Math.Round(gF * 255.0), 0, 255),
                (byte)Math.Clamp(Math.Round(bF * 255.0), 0, 255),
                (byte)Math.Clamp(Math.Round(aF * 255.0), 0, 255));
        }

        return HudColor.TryParseRgba(string.Join(' ', parts), out var parsed)
            ? parsed
            : null;
    }

    private static string CollapseRelativePath(string path)
    {
        var segments = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        var stack = new List<string>(segments.Length);

        foreach (var seg in segments)
        {
            if (seg == ".")
            {
                continue;
            }

            if (seg == "..")
            {
                if (stack.Count > 1)
                {
                    stack.RemoveAt(stack.Count - 1);
                }

                continue;
            }

            stack.Add(seg);
        }

        return string.Join('/', stack);
    }
}

