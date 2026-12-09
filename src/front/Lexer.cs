using System.Collections.Frozen;
using System.Data;
using System.Globalization;
using System.Security;
using System.Text;

namespace Best_language.src.front
{
    public sealed class Lexer
    {
        private readonly string _code;

        private int _idx;

        private readonly Dictionary<string, TokenKind> _keywords;
        private readonly Dictionary<string, TokenKind> _literalsEndings;

        private readonly Dictionary<char, TokenKind> _chars;

        private readonly Dictionary<string, TokenKind> _doubleChars;

        private readonly Dictionary<(string, string), TokenKind> _specialKeywords;

        public Lexer(string code)
        {
            _code = code;

            _keywords = CSyntax.keywords;
            _chars = CSyntax.chars;
            _doubleChars = CSyntax.doubleChars;
            _specialKeywords = CSyntax.specialKeywords;
            _literalsEndings = CSyntax.literalsEndings;
        }

        public List<Token> GetTokens()
        {
            List<Token> res = new List<Token>();

            while (_idx < _code.Length)
            {
                char temp = _code[_idx];

                if (temp is '\n' or ' ' or '\t' or '\r')
                {
                    _idx++;
                    continue;
                }
                if (temp is '\'' || (temp is 'L' && _code[_idx + 1] is '\''))
                {
                    if (temp is 'L')
                    {
                        _idx++;
                        res.Add(new Token(TokenKind.L));
                    }

                    _idx++;
                    char num = GetChar();
                    _idx++;

                    res.Add(new Token(TokenKind.CharLiteral, num.ToString()));
                    continue;
                }
                if (temp is '\"' || (temp is 'L' && _code[_idx + 1] is '\"'))
                {
                    if (temp is 'L')
                    {
                        _idx++;
                        res.Add(new Token(TokenKind.L));
                    }

                    _idx++;
                    ReadOnlySpan<char> s = GetString();
                    _idx++;
                    res.Add(new Token(TokenKind.String, s.ToString()));
                    continue;
                }
                if (temp is '/' && _code[_idx + 1] is '*')
                {
                    while (_code[_idx] is not '*' || _code[_idx + 1] is not '/') _idx++;
                    _idx += 2;
                    continue;
                }
                if (temp is '/' && _code[_idx + 1] is '/')
                {
                    while (_code[_idx] is not '\n') _idx++;
                    _idx++;
                    continue;
                }
                if (temp is >= '0' and <= '9')
                {
                    string num = GetNumber();
                    res.Add(new Token(TokenKind.Number, num));

                    if (_literalsEndings.TryGetValue(_code[_idx].ToString(), out var token3) && token3 is TokenKind.X or TokenKind.B)
                    {
                        res.Add(new Token(token3));
                        _idx++;

                        ReadOnlySpan<char> hex = GetHex();
                        res.Add(new Token(TokenKind.Number, hex.ToString()));
                    }

                    ReadOnlySpan<char> word2 = GetSecondWordWithoutChangingIdx(out int idx);

                    if (_literalsEndings.TryGetValue(word2.ToString(), out var token2))
                    {
                        res.Add(new Token(token2));
                        _idx = idx;
                    }

                    continue;
                }

                ReadOnlySpan<char> word;

                if (char.IsLetter(temp) || temp is '_')
                {
                    word = GetWord();
                }
                else
                {
                    if (_idx + 1 < _code.Length)
                    {
                        if (_idx + 3 < _code.Length)
                        {
                            if (_code[_idx..(_idx + 3)] is "<<=")
                            {
                                res.Add(new(TokenKind.LeftShiftEquals));
                                _idx += 3;
                                continue;
                            }
                            else if (_code[_idx..(_idx + 3)] is ">>=")
                            {
                                res.Add(new(TokenKind.RightShiftEquals));
                                _idx += 3;
                                continue;
                            }
                        }
                        if (_doubleChars.TryGetValue(_code[_idx..(_idx + 2)], out TokenKind token1))
                        {
                            res.Add(new(token1));
                            _idx += 2;
                            continue;
                        }
                    }

                    if (_chars.TryGetValue(temp, out TokenKind token2))
                    {
                        res.Add(new(token2));
                    }
                    else throw new ArgumentException($"Unknown token: " + temp + $"\n span: {_code[(_idx-20)..(_idx+20)]}");
                    _idx++;
                    continue;
                }
                if (_specialKeywords.Count > 0)
                {
                    var secondWord = GetSecondWordWithoutChangingIdx(out int idx);
                    if (_specialKeywords.TryGetValue((word.ToString(), secondWord.ToString()), out TokenKind token2))
                    {
                        _idx = idx;
                        res.Add(new(token2));
                        continue;
                    }
                }
                if (_keywords.GetAlternateLookup<ReadOnlySpan<char>>().TryGetValue(word, out TokenKind token))
                {
                    res.Add(new(token));
                    continue;
                }

                res.Add(new Token(TokenKind.Indent, word.ToString()));
            }

            return res;
        }
        public string GetNumber()
        {
            int startIdx = _idx;
            while (_idx < _code.Length && _code[_idx] is >= '0' and <= '9')
            {
                _idx++;
            }

            return _code[startIdx.._idx];
        }

        public string GetHex()
        {
            int startIdx = _idx;
            while (_idx < _code.Length && char.IsAsciiHexDigit(_code[_idx]))
            {
                _idx++;
            }

            return _code[startIdx.._idx];
        }

        public char GetHexChar()
        {
            int startIdx = _idx;
            while (_idx < _code.Length && char.IsAsciiHexDigit(_code[_idx]))
            {
                _idx++;
            }

            var hex = _code.AsSpan(startIdx, _idx - startIdx);

            if (!ushort.TryParse(hex, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var val)) throw new ArgumentException("Invalid hex");

            return (char)val;
        }

        public ReadOnlySpan<char> GetWord()
        {
            int startIdx = _idx;
            while (_idx < _code.Length && char.IsLetterOrDigit(_code[_idx]) || _code[_idx] is '_')
            {
                _idx++;
            }

            return _code.AsSpan(startIdx.._idx);
        }
        public ReadOnlySpan<char> GetSecondWordWithoutChangingIdx(out int idx)
        {
            int startIdx = _idx;
            idx = _idx;

            if (_code[_idx] is '\n' or ' ' or '\t' or '\r')
            {
                idx++; startIdx++;
            }

            while (idx < _code.Length && char.IsLetterOrDigit(_code[idx]) || _code[idx] is '_')
            {
                idx++;
            }

            return _code.AsSpan(startIdx..idx);
        }

        public char GetChar()
        {
            int startIdx = _idx;
            if (_code[_idx++] is '\\')
            {
                return _code[_idx++] switch
                {
                    'n' => '\n',
                    'r' => '\r',
                    't' => '\t',
                    '\\' => '\\',
                    '\'' => '\'',
                    '0' => '\0',
                    '"' => '\"',
                    'x' => GetHexChar(),
                    _ => throw new ArgumentException($"Unknown sequence: {_code[_idx - 1]}")
                }; 
            }
            else return _code[startIdx];
        }

        public string GetString()
        {
            var res = new StringBuilder();

            int startIdx = _idx;
            while (_idx < _code.Length && _code[_idx] is not '"')
            {
                res.Append(GetChar());
            }

            return res.ToString();
        }
    }
}
