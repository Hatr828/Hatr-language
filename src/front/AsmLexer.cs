using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src.front
{
    public enum AsmTokenKind
    {
        Separator, Indent, Number, Dollar, Percent, Comma, Colon, RightParen, LeftParen, RightBracket, LeftBracket, Plus, Minus
    }

    public record struct AsmToken(AsmTokenKind Kind, int Start, int End = 1);

    public class AsmLexer
    {
        public static List<AsmToken> Lex(string text, bool extended)
        {
            List<AsmToken> tokens = [];
            bool isOpen = false;
            int idx = 0;

            while (idx < text.Length)
            {
                int start = idx;
                char c = text[idx++];

                if (c is ' ' or '\t' or '\r') continue;

                if (c is '#')
                {
                    while (idx < text.Length && text[idx] is not '\n') idx++;
                    continue;
                }

                if (extended && c is '{' or '|' or '}')
                {
                    switch (c)
                    {
                        case '{' when !isOpen:
                            isOpen = true;
                            continue;
                        case '}' when isOpen:
                            isOpen = false;
                            continue;
                        case '|' when isOpen:
                            while (idx < text.Length && text[idx] is not '}') idx++;
                            continue;
                    }

                    throw new ArgumentException("Unknwon syntax for inline asm");
                }

                if (char.IsAsciiDigit(c) || isIndentStart(c))
                {
                    while (idx < text.Length && (isIndentStart(text[idx]) || char.IsAsciiDigit(text[idx]))) idx++;

                    var kind = char.IsAsciiDigit(c) ? AsmTokenKind.Number : AsmTokenKind.Indent;
                    tokens.Add(new(kind, start, idx - start));
                    continue;
                }

                var tmp = c switch
                {
                    '\n' or ';' => AsmTokenKind.Separator,
                    '$' => AsmTokenKind.Dollar,
                    '%' => AsmTokenKind.Percent,
                    ',' => AsmTokenKind.Comma,
                    ':' => AsmTokenKind.Colon,
                    '(' => AsmTokenKind.RightParen,
                    ')' => AsmTokenKind.LeftParen,
                    ']' => AsmTokenKind.RightBracket,
                    '[' => AsmTokenKind.LeftBracket,
                    '+' => AsmTokenKind.Plus,
                    '-' => AsmTokenKind.Minus,
                    _ => throw new ArgumentException($"Unexpected character is inline asm: {c}"),
                };

                tokens.Add(new(tmp, start));
            }

            if (isOpen) throw new ArgumentException("Expected } in inline asm");

            return tokens;
        }

        private static bool isIndentStart(char c) => char.IsAsciiLetter(c) || c is '_' or '.';

    }
}
