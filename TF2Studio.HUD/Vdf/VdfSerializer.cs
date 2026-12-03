using System.Text;

namespace TF2Studio.HUD.Vdf;

/// <summary>
/// Serializa un VdfDocument preservando comentarios, directivas #base, condicionales y propiedades intactas.
/// </summary>
public sealed class VdfSerializer
{
    public string Serialize(VdfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var sb = new StringBuilder();
        SerializeNodes(sb, document.Children);
        return sb.ToString();
    }

    private static void SerializeNodes(StringBuilder sb, IReadOnlyList<VdfNode> nodes)
    {
        foreach (var node in nodes)
        {
            sb.Append(node.LeadingTrivia);

            switch (node)
            {
                case VdfCommentNode comment:
                    sb.Append(comment.RawComment);
                    break;

                case VdfDirectiveNode directive:
                    sb.Append(directive.RawDirective);
                    break;

                case VdfPropertyNode prop:
                    if (!prop.IsModified && prop.OriginalRawContent is not null)
                    {
                        sb.Append(prop.OriginalRawContent);
                    }
                    else
                    {
                        var keyText = prop.KeyQuoted ? $"\"{Escape(prop.Key)}\"" : prop.Key;
                        var valText = prop.ValueQuoted ? $"\"{Escape(prop.Value)}\"" : prop.Value;
                        sb.Append(keyText);
                        sb.Append("\t\t");
                        sb.Append(valText);
                        if (!string.IsNullOrEmpty(prop.Condition))
                        {
                            sb.Append('\t');
                            sb.Append(prop.Condition);
                        }
                    }

                    break;

                case VdfBlockNode block:
                    if (!string.IsNullOrEmpty(block.OriginalHeaderContent))
                    {
                        sb.Append(block.OriginalHeaderContent);
                    }
                    else if (!string.IsNullOrEmpty(block.Key))
                    {
                        sb.Append(block.KeyQuoted ? $"\"{Escape(block.Key)}\"" : block.Key);
                    }

                    sb.Append(block.HeaderToBraceTrivia);
                    sb.Append('{');
                    SerializeNodes(sb, block.Children);
                    sb.Append(block.ClosingLeadingTrivia);
                    sb.Append('}');
                    break;
            }

            sb.Append(node.TrailingTrivia);
        }
    }

    private static string Escape(string value) =>
        value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal)
            .Replace("\n", "\\n", StringComparison.Ordinal)
            .Replace("\t", "\\t", StringComparison.Ordinal);
}

