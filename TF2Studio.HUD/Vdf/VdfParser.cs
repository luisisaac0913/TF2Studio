using System.Text;

namespace TF2Studio.HUD.Vdf;

/// <summary>
/// Parser KeyValues (VDF) sin pérdida compatible con archivos .res y ClientScheme.res de TF2.
/// Preserva comentarios, directivas #base, condicionales [$WIN32] y formato original.
/// </summary>
public sealed class VdfParser
{
    public VdfDocument Parse(string content, bool allowEscapeSequences = false)
    {
        ArgumentNullException.ThrowIfNull(content);

        var reader = new SourceReader(content, allowEscapeSequences);
        var document = new VdfDocument();
        ParseContainer(reader, document.Children, stopAtCloseBrace: false);
        return document;
    }

    private static string ParseContainer(SourceReader reader, List<VdfNode> children, bool stopAtCloseBrace)
    {
        while (!reader.IsEof)
        {
            var leadingTrivia = reader.ReadTrivia();
            if (reader.IsEof)
            {
                if (!string.IsNullOrEmpty(leadingTrivia))
                {
                    children.Add(new VdfCommentNode(string.Empty) { LeadingTrivia = leadingTrivia });
                }

                break;
            }

            var currentChar = reader.Peek();
            if (stopAtCloseBrace && currentChar == '}')
            {
                reader.Advance();
                return leadingTrivia;
            }

            if (currentChar == '#')
            {
                var directiveLine = reader.ReadLineContent();
                var trailing = reader.ReadSameLineTrailing();
                children.Add(new VdfDirectiveNode(directiveLine)
                {
                    LeadingTrivia = leadingTrivia,
                    TrailingTrivia = trailing
                });
                continue;
            }

            if (currentChar == '{')
            {
                // Bloque anónimo inesperado: consumir llaves de forma segura.
                reader.Advance();
                var orphanBlock = new VdfBlockNode(string.Empty)
                {
                    LeadingTrivia = leadingTrivia,
                    KeyQuoted = false,
                    HeaderToBraceTrivia = string.Empty
                };
                orphanBlock.ClosingLeadingTrivia = ParseContainer(reader, orphanBlock.Children, stopAtCloseBrace: true);
                orphanBlock.TrailingTrivia = reader.ReadSameLineTrailing();
                children.Add(orphanBlock);
                continue;
            }

            var keyStart = reader.Position;
            var keyToken = reader.ReadValueToken();
            var afterKeyStart = reader.Position;
            var betweenTrivia = reader.ReadTrivia();

            string? condition = null;
            if (!reader.IsEof && reader.Peek() == '[')
            {
                // Puede ser condición de bloque: "Key" [$WIN32] { ... }
                var potentialCondition = reader.ReadBracketCondition();
                var afterCondTrivia = reader.ReadTrivia();
                if (!reader.IsEof && reader.Peek() == '{')
                {
                    var headerToBrace = reader.Slice(afterKeyStart, reader.Position);
                    reader.Advance(); // '{'
                    var block = new VdfBlockNode(keyToken.Value, potentialCondition)
                    {
                        LeadingTrivia = leadingTrivia,
                        KeyQuoted = keyToken.WasQuoted,
                        HeaderToBraceTrivia = headerToBrace,
                        OriginalHeaderContent = reader.Slice(keyStart, afterKeyStart)
                    };
                    block.ClosingLeadingTrivia = ParseContainer(reader, block.Children, stopAtCloseBrace: true);
                    block.TrailingTrivia = reader.ReadSameLineTrailing();
                    children.Add(block);
                    continue;
                }

                // Caso raro: condición sin bloque -> almacenar como directiva/comentario
                children.Add(new VdfDirectiveNode(reader.Slice(keyStart, reader.Position))
                {
                    LeadingTrivia = leadingTrivia,
                    TrailingTrivia = afterCondTrivia
                });
                continue;
            }

            if (!reader.IsEof && reader.Peek() == '{')
            {
                reader.Advance(); // '{'
                var block = new VdfBlockNode(keyToken.Value)
                {
                    LeadingTrivia = leadingTrivia,
                    KeyQuoted = keyToken.WasQuoted,
                    HeaderToBraceTrivia = betweenTrivia,
                    OriginalHeaderContent = reader.Slice(keyStart, afterKeyStart)
                };
                block.ClosingLeadingTrivia = ParseContainer(reader, block.Children, stopAtCloseBrace: true);
                block.TrailingTrivia = reader.ReadSameLineTrailing();
                children.Add(block);
                continue;
            }

            if (reader.IsEof || (stopAtCloseBrace && reader.Peek() == '}'))
            {
                children.Add(new VdfDirectiveNode(reader.Slice(keyStart, afterKeyStart))
                {
                    LeadingTrivia = leadingTrivia,
                    TrailingTrivia = betweenTrivia
                });
                if (stopAtCloseBrace && !reader.IsEof && reader.Peek() == '}')
                {
                    reader.Advance();
                    return string.Empty;
                }

                break;
            }

            var valueToken = reader.ReadValueToken();

            // Leer posible condición en la misma línea (ej. [$WIN32])
            var beforeCondPos = reader.Position;
            var sameLineWs = reader.ReadInlineWhitespace();
            if (!reader.IsEof && reader.Peek() == '[')
            {
                condition = reader.ReadBracketCondition();
            }
            else
            {
                reader.Position = beforeCondPos;
            }

            var rawEnd = reader.Position;
            var trailingTrivia = reader.ReadSameLineTrailing();

            var prop = new VdfPropertyNode(keyToken.Value, valueToken.Value, condition)
            {
                LeadingTrivia = leadingTrivia,
                TrailingTrivia = trailingTrivia,
                KeyQuoted = keyToken.WasQuoted,
                ValueQuoted = valueToken.WasQuoted,
                OriginalRawContent = reader.Slice(keyStart, rawEnd),
                IsModified = false
            };

            children.Add(prop);
        }

        return string.Empty;
    }

    private readonly record struct TokenResult(string Value, bool WasQuoted);

    private sealed class SourceReader
    {
        private readonly string _text;
        private readonly bool _allowEscapeSequences;

        public SourceReader(string text, bool allowEscapeSequences = false)
        {
            _text = text;
            _allowEscapeSequences = allowEscapeSequences;
        }

        public int Position { get; set; }
        public bool IsEof => Position >= _text.Length;

        public char Peek() => _text[Position];

        public void Advance() => Position++;

        public string Slice(int start, int end) => _text[start..end];

        public string ReadTrivia()
        {
            var start = Position;
            while (!IsEof)
            {
                var ch = _text[Position];
                if (char.IsWhiteSpace(ch) || ch == '\uFEFF')
                {
                    Position++;
                    continue;
                }

                if (ch == '/' && Position + 1 < _text.Length && _text[Position + 1] == '/')
                {
                    while (!IsEof && _text[Position] != '\n')
                    {
                        Position++;
                    }

                    if (!IsEof && _text[Position] == '\n')
                    {
                        Position++;
                    }

                    continue;
                }

                break;
            }

            return _text[start..Position];
        }

        public string ReadInlineWhitespace()
        {
            var start = Position;
            while (!IsEof && (_text[Position] == ' ' || _text[Position] == '\t'))
            {
                Position++;
            }

            return _text[start..Position];
        }

        public string ReadSameLineTrailing()
        {
            var start = Position;
            while (!IsEof)
            {
                var ch = _text[Position];
                if (ch == ' ' || ch == '\t')
                {
                    Position++;
                    continue;
                }

                if (ch == '/' && Position + 1 < _text.Length && _text[Position + 1] == '/')
                {
                    while (!IsEof && _text[Position] != '\n')
                    {
                        Position++;
                    }

                    break;
                }

                break;
            }

            if (!IsEof && _text[Position] == '\r')
            {
                Position++;
            }

            if (!IsEof && _text[Position] == '\n')
            {
                Position++;
            }

            return _text[start..Position];
        }

        public string ReadLineContent()
        {
            var start = Position;
            while (!IsEof && _text[Position] != '\r' && _text[Position] != '\n')
            {
                Position++;
            }

            return _text[start..Position];
        }

        public string ReadBracketCondition()
        {
            var start = Position;
            while (!IsEof && _text[Position] != ']' && _text[Position] != '\r' && _text[Position] != '\n')
            {
                Position++;
            }

            if (!IsEof && _text[Position] == ']')
            {
                Position++;
            }

            return _text[start..Position];
        }

        public TokenResult ReadValueToken()
        {
            if (IsEof)
            {
                return new TokenResult(string.Empty, false);
            }

            if (_text[Position] == '"')
            {
                Position++; // '"'
                var sb = new StringBuilder();
                while (!IsEof)
                {
                    var ch = _text[Position++];
                    if (_allowEscapeSequences && ch == '\\' && !IsEof)
                    {
                        var next = _text[Position++];
                        sb.Append(next switch
                        {
                            'n' => '\n',
                            't' => '\t',
                            '"' => '"',
                            '\\' => '\\',
                            _ => next
                        });
                        continue;
                    }

                    if (ch == '"')
                    {
                        break;
                    }

                    sb.Append(ch);
                }

                return new TokenResult(sb.ToString(), true);
            }

            var start = Position;
            while (!IsEof)
            {
                var ch = _text[Position];
                if (char.IsWhiteSpace(ch) || ch == '{' || ch == '}' || ch == '"')
                {
                    break;
                }

                if (ch == '/' && Position + 1 < _text.Length && _text[Position + 1] == '/')
                {
                    break;
                }

                Position++;
            }

            return new TokenResult(_text[start..Position], false);
        }
    }
}

