namespace TF2Studio.HUD.Vdf;

/// <summary>
/// Documento KeyValues (VDF) sin pérdida para archivos .res y ClientScheme.res de TF2.
/// </summary>
public sealed class VdfDocument
{
    public List<VdfNode> Children { get; } = [];

    /// <summary>
    /// Documentos #base heredados en tiempo de lectura (p. ej. clientscheme_borders.res);
    /// el serializador no los fusiona al guardar para mantener los #base intactos.
    /// </summary>
    public List<VdfDocument> BaseDocuments { get; } = [];

    public VdfBlockNode? FirstRootBlock => Children.OfType<VdfBlockNode>().FirstOrDefault();

    public VdfBlockNode? FindBlock(string key) =>
        Children.OfType<VdfBlockNode>()
            .FirstOrDefault(b => string.Equals(b.Key, key, StringComparison.OrdinalIgnoreCase));
}

public abstract class VdfNode
{
    public string LeadingTrivia { get; set; } = string.Empty;
    public string TrailingTrivia { get; set; } = string.Empty;
}

public sealed class VdfCommentNode : VdfNode
{
    public VdfCommentNode(string rawComment)
    {
        RawComment = rawComment;
    }

    public string RawComment { get; set; }
}

public sealed class VdfDirectiveNode : VdfNode
{
    public VdfDirectiveNode(string rawDirective)
    {
        RawDirective = rawDirective;
    }

    public string RawDirective { get; set; }
}

public sealed class VdfPropertyNode : VdfNode
{
    public VdfPropertyNode(string key, string value, string? condition = null)
    {
        Key = key;
        Value = value;
        Condition = condition;
    }

    public string Key { get; set; }
    public string Value { get; set; }
    public string? Condition { get; set; }
    public bool KeyQuoted { get; set; } = true;
    public bool ValueQuoted { get; set; } = true;

    /// <summary>
    /// Texto original desde el inicio de la clave hasta el fin de la condición/valor.
    /// Si IsModified es false, el serializador lo emite intacto.
    /// </summary>
    public string? OriginalRawContent { get; set; }
    public bool IsModified { get; set; }
}

public sealed class VdfBlockNode : VdfNode
{
    public VdfBlockNode(string key, string? condition = null)
    {
        Key = key;
        Condition = condition;
    }

    public string Key { get; set; }
    public string? Condition { get; set; }
    public bool KeyQuoted { get; set; } = true;
    public string HeaderToBraceTrivia { get; set; } = "\n";
    public string? OriginalHeaderContent { get; set; }
    public string ClosingLeadingTrivia { get; set; } = string.Empty;
    public List<VdfNode> Children { get; } = [];

    public IEnumerable<VdfPropertyNode> Properties => Children.OfType<VdfPropertyNode>();
    public IEnumerable<VdfBlockNode> Blocks => Children.OfType<VdfBlockNode>();

    public string? GetPropertyValue(string key)
    {
        var prop = FindProperty(key);
        return prop?.Value;
    }

    public VdfPropertyNode? FindProperty(string key)
    {
        var matches = Properties
            .Where(p => string.Equals(p.Key, key, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
        {
            return null;
        }

        // Priorizar propiedades sin condición o [$WIN32] sobre [$X360]
        return matches.FirstOrDefault(p => string.IsNullOrEmpty(p.Condition))
            ?? matches.FirstOrDefault(p => p.Condition!.Contains("$WIN32", StringComparison.OrdinalIgnoreCase) &&
                                           !p.Condition.Contains("!$", StringComparison.OrdinalIgnoreCase))
            ?? matches.FirstOrDefault(p => !p.Condition!.Contains("$X360", StringComparison.OrdinalIgnoreCase))
            ?? matches[0];
    }

    public VdfBlockNode? FindBlock(string key)
    {
        var matches = Blocks
            .Where(b => string.Equals(b.Key, key, StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (matches.Count == 0)
        {
            return null;
        }

        // Priorizar bloques sin condición o [$WIN32] sobre [$X360]
        return matches.FirstOrDefault(b => string.IsNullOrEmpty(b.Condition))
            ?? matches.FirstOrDefault(b => b.Condition!.Contains("$WIN32", StringComparison.OrdinalIgnoreCase) &&
                                           !b.Condition.Contains("!$", StringComparison.OrdinalIgnoreCase))
            ?? matches.FirstOrDefault(b => !b.Condition!.Contains("$X360", StringComparison.OrdinalIgnoreCase))
            ?? matches[0];
    }

    public void SetProperty(string key, string value)
    {
        var existing = FindProperty(key);
        if (existing is not null)
        {
            if (!string.Equals(existing.Value, value, StringComparison.Ordinal))
            {
                existing.Value = value;
                existing.IsModified = true;
            }

            return;
        }

        var indent = DetectChildIndentation();
        var insertIndex = Children.FindLastIndex(c => c is VdfPropertyNode);
        var needsLeadingNewLine = insertIndex < 0 ||
            !(Children[insertIndex].TrailingTrivia.EndsWith('\n') || Children[insertIndex].TrailingTrivia.EndsWith('\r'));
        var newProp = new VdfPropertyNode(key, value)
        {
            LeadingTrivia = needsLeadingNewLine ? $"\n{indent}" : indent,
            TrailingTrivia = "\n",
            IsModified = true
        };

        if (insertIndex >= 0)
        {
            Children.Insert(insertIndex + 1, newProp);
        }
        else
        {
            if (Children.Count > 0 && Children[0].LeadingTrivia.StartsWith("\r\n", StringComparison.Ordinal))
            {
                Children[0].LeadingTrivia = Children[0].LeadingTrivia[2..];
            }
            else if (Children.Count > 0 && Children[0].LeadingTrivia.StartsWith('\n'))
            {
                Children[0].LeadingTrivia = Children[0].LeadingTrivia[1..];
            }

            Children.Insert(0, newProp);
        }
    }

    public void RemoveProperty(string key) =>
        RemoveChildrenWhere(c =>
            c is VdfPropertyNode prop &&
            string.Equals(prop.Key, key, StringComparison.OrdinalIgnoreCase));

    public void RemoveBlock(string key) =>
        RemoveChildrenWhere(c =>
            c is VdfBlockNode block &&
            string.Equals(block.Key, key, StringComparison.OrdinalIgnoreCase));

    public void DeduplicateUnconditionalProperty(string key)
    {
        var primary = FindProperty(key);
        if (primary is null)
        {
            return;
        }

        RemoveChildrenWhere(c =>
            c is VdfPropertyNode prop &&
            !ReferenceEquals(prop, primary) &&
            string.Equals(prop.Key, key, StringComparison.OrdinalIgnoreCase) &&
            string.IsNullOrWhiteSpace(prop.Condition));
    }

    private void RemoveChildrenWhere(Func<VdfNode, bool> predicate)
    {
        for (var i = Children.Count - 1; i >= 0; i--)
        {
            if (!predicate(Children[i]))
            {
                continue;
            }

            var removed = Children[i];
            Children.RemoveAt(i);
            if (i < Children.Count)
            {
                var next = Children[i];
                var nextStartsWithNewline = next.LeadingTrivia.StartsWith('\n') || next.LeadingTrivia.StartsWith('\r');
                if (!nextStartsWithNewline)
                {
                    var prevEndsWithNewline = i > 0 &&
                        (Children[i - 1].TrailingTrivia.EndsWith('\n') || Children[i - 1].TrailingTrivia.EndsWith('\r'));
                    if (!prevEndsWithNewline &&
                        (i == 0 || removed.TrailingTrivia.Contains('\n', StringComparison.Ordinal) || removed.LeadingTrivia.Contains('\n', StringComparison.Ordinal)))
                    {
                        next.LeadingTrivia = "\n" + next.LeadingTrivia;
                    }
                }
            }
        }
    }

    public void AddBlock(VdfBlockNode block)
    {
        var indent = DetectChildIndentation();
        var needsLeadingNewLine = Children.Count == 0 ||
            !(Children[^1].TrailingTrivia.EndsWith('\n') || Children[^1].TrailingTrivia.EndsWith('\r'));
        if (string.IsNullOrEmpty(block.LeadingTrivia))
        {
            block.LeadingTrivia = needsLeadingNewLine ? $"\n{indent}" : indent;
        }
        else if (needsLeadingNewLine && !(block.LeadingTrivia.StartsWith('\n') || block.LeadingTrivia.StartsWith('\r')))
        {
            block.LeadingTrivia = "\n" + block.LeadingTrivia;
        }

        block.HeaderToBraceTrivia = $"\n{indent}";

        if (string.IsNullOrEmpty(block.ClosingLeadingTrivia))
        {
            block.ClosingLeadingTrivia = indent;
        }

        if (string.IsNullOrEmpty(block.TrailingTrivia))
        {
            block.TrailingTrivia = "\n";
        }

        Children.Add(block);
    }

    public VdfBlockNode DeepClone()
    {
        var copy = new VdfBlockNode(Key, Condition)
        {
            KeyQuoted = KeyQuoted,
            LeadingTrivia = LeadingTrivia,
            TrailingTrivia = TrailingTrivia,
            HeaderToBraceTrivia = HeaderToBraceTrivia,
            OriginalHeaderContent = OriginalHeaderContent,
            ClosingLeadingTrivia = ClosingLeadingTrivia
        };

        foreach (var child in Children)
        {
            switch (child)
            {
                case VdfPropertyNode prop:
                    copy.Children.Add(new VdfPropertyNode(prop.Key, prop.Value, prop.Condition)
                    {
                        KeyQuoted = prop.KeyQuoted,
                        ValueQuoted = prop.ValueQuoted,
                        LeadingTrivia = prop.LeadingTrivia,
                        TrailingTrivia = prop.TrailingTrivia,
                        OriginalRawContent = prop.OriginalRawContent,
                        IsModified = prop.IsModified
                    });
                    break;
                case VdfBlockNode subBlock:
                    copy.Children.Add(subBlock.DeepClone());
                    break;
                case VdfCommentNode comment:
                    copy.Children.Add(new VdfCommentNode(comment.RawComment)
                    {
                        LeadingTrivia = comment.LeadingTrivia,
                        TrailingTrivia = comment.TrailingTrivia
                    });
                    break;
                case VdfDirectiveNode directive:
                    copy.Children.Add(new VdfDirectiveNode(directive.RawDirective)
                    {
                        LeadingTrivia = directive.LeadingTrivia,
                        TrailingTrivia = directive.TrailingTrivia
                    });
                    break;
            }
        }

        return copy;
    }

    public string DetectChildIndentation()
    {
        foreach (var child in Children)
        {
            var lastLine = GetLastLineWhitespace(child.LeadingTrivia);
            if (!string.IsNullOrEmpty(lastLine))
            {
                return lastLine;
            }
        }

        var parentIndent = GetLastLineWhitespace(LeadingTrivia);
        return parentIndent + "\t";
    }

    private static string GetLastLineWhitespace(string trivia)
    {
        if (string.IsNullOrEmpty(trivia))
        {
            return string.Empty;
        }

        var lastNewLine = trivia.LastIndexOf('\n');
        var tail = lastNewLine >= 0 ? trivia[(lastNewLine + 1)..] : trivia;
        return tail.All(c => c is ' ' or '\t') ? tail : string.Empty;
    }
}

