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

        private int _idx { get;
            set
            {
                _ch += value - field;
                field = value;
            }
        }
        private int _line;
        private int _ch;
        private bool _leadingSpace { set; 
            get
            {
                bool tmp = field;
                field = false;
                return tmp;
            }
        }
        private int _tmpLine;

        private int _tmpIdx;
        private int _tmpCh;
        private readonly Dictionary<string, TokenKind> _keywords;
        private readonly Dictionary<string, TokenKind> _literalsEndings;

        private readonly Dictionary<char, TokenKind> _chars;

        private readonly Dictionary<string, TokenKind> _doubleChars;

        private readonly Dictionary<(string, string), TokenKind> _specialKeywords;

        public Lexer(string code)
        {
            _code = code;
            _idx = 0;
            _line = 0;
            _ch = 0;
            _leadingSpace = false;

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

                if (TrySkipLineSplice())
                {
                    continue;
                }
                if (temp is ' ' or '\t' or '\r' or '\v' or '\f')
                {
                    _leadingSpace = true;
                    _idx++;
                    continue;
                }
                if (temp is '\n')
                {
                    _line++;
                    res.Add(new(TokenKind.NewLine, new(_line, _ch, _idx, _idx + 1, _leadingSpace)));
                    _idx++;
                    _ch = 0;
                    continue;
                }
                if (temp is '\'' || (temp is 'L' && _code[_idx + 1] is '\''))
                {
                    if (temp is 'L')
                    {
                        res.Add(new(TokenKind.L, new(_line, _ch, _idx, _idx + 1, _leadingSpace)));
                        _idx++;
                    }

                    PreserveInfo();

                    _idx++;
                    char num = GetChar();
                    _idx++;

                    res.Add(new Token(TokenKind.CharLiteral, num.ToString(), new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                    continue;
                }
                if (temp is '\"' || (temp is 'L' && _code[_idx + 1] is '\"'))
                {
                    if (temp is 'L')
                    {
                        res.Add(new(TokenKind.L, new(_line, _ch, _idx, _idx + 1, _leadingSpace)));
                        _idx++;
                    }

                    PreserveInfo();

                    _idx++;
                    ReadOnlySpan<char> s = GetString();
                    _idx++;

                    res.Add(new Token(TokenKind.String, s.ToString(), new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                    continue;
                }
                if (temp is '/' && _code[_idx + 1] is '*')
                {
                    _leadingSpace = true;
                    while (_code[_idx] is not '*' || _code[_idx + 1] is not '/') _idx++;
                    _idx += 2;
                    continue;
                }
                if (temp is '/' && _code[_idx + 1] is '/')
                {
                    while (_code[_idx] is not '\n') _idx++;
                    continue;
                }
                if (temp is >= '0' and <= '9')
                {
                    string num = "";

                    PreserveInfo();

                    do
                    {
                        num += GetNumber();
                    } while (TrySkipLineSplice());

                    res.Add(new Token(TokenKind.Number, num, new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));

                    if (_idx < _code.Length && _literalsEndings.TryGetValue(_code[_idx].ToString(), out var token3) && token3 is TokenKind.X or TokenKind.B)
                    {
                        res.Add(new Token(token3, new(_line, _ch, _idx, _idx + 1, _leadingSpace)));
                        _idx++;

                        PreserveInfo();

                        ReadOnlySpan<char> hex = GetHex();
                        res.Add(new Token(TokenKind.Number, hex.ToString(), new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                    }

                    PreserveInfo();

                    ReadOnlySpan<char> word2 = GetSecondWordWithoutChangingIdx(out int idx);

                    if (_literalsEndings.TryGetValue(word2.ToString(), out var token2))
                    {
                        res.Add(new Token(token2, new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                        _idx = idx;
                    }

                    continue;
                }

                string word = "";
                PreserveInfo();

                if (char.IsLetter(temp) || temp is '_')
                {
                    do
                    {
                        word += GetWord().ToString();
                    } while (TrySkipLineSplice());
                }
                else
                {
                    char first = _code[_idx];
                    int lookahead = _idx + 1;

                    PreserveInfo();

                    if (TryReadLogicalChar(ref lookahead, out char second))
                    {
                        int afterSec = lookahead;

                        if (first is '<' or '>' && second == first && TryReadLogicalChar(ref lookahead, out char third) && third is '=')
                        {
                            _idx = lookahead;
                            res.Add(new(first is '<' ? TokenKind.LeftShiftEquals : TokenKind.RightShiftEquals, new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                            continue;
                        }
                        if (_doubleChars.TryGetValue(first + "" + second, out TokenKind token1))
                        {
                            _idx = afterSec;
                            res.Add(new(token1, new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                            continue;
                        }
                    }

                    if (_chars.TryGetValue(temp, out TokenKind token2))
                    {
                        res.Add(new(token2, new(_tmpLine, _tmpCh, _tmpIdx, _idx + 1, _leadingSpace)));
                    }
                    else throw new ArgumentException($"Unknown token: " + temp); //+ $"\n span: {_code[(_idx-20)..(_idx+20)]}");
                    _idx++;
                    continue;
                }
                if (_specialKeywords.Count > 0)
                {
                    var secondWord = GetSecondWordWithoutChangingIdx(out int idx);
                    if (_specialKeywords.TryGetValue((word.ToString(), secondWord.ToString()), out TokenKind token2))
                    {
                        _idx = idx;
                        res.Add(new(token2, new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                        continue;
                    }
                }
                if (_keywords.TryGetValue(word, out TokenKind token))
                {
                    res.Add(new(token, new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
                    continue;
                }

                res.Add(new Token(TokenKind.Indent, word.ToString(), new(_tmpLine, _tmpCh, _tmpIdx, _idx, _leadingSpace)));
            }

            return res;
        }

        private void PreserveInfo()
        {
            _tmpCh = _ch;
            _tmpLine = _line;
            _tmpIdx = _idx;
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

        private bool TryReadLogicalChar(ref int idx, out char val)
        {
            while (_code[idx] is '\\' && (_code[idx+1] is '\n' or '\r'))
            {
                char newline = _code[idx + 1];
                idx += 2;

                if (newline == '\r' && _code[idx] is '\n') idx++;
            }

            val = _code[idx++];
            return true;
        }

        private bool TrySkipLineSplice()
        {
            if (_idx + 1 >= _code.Length || _code[_idx] != '\\') return false;

            switch (_code[_idx + 1])
            {
                case '\n':
                    _idx += 2;
                    return true;

                case '\r':
                    _idx += 2;
                    if (_code[_idx] == '\n') _idx++;
                    return true;

                default: return false;
            }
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
            while (_idx < _code.Length && (char.IsLetterOrDigit(_code[_idx]) || _code[_idx] is '_'))
            {
                _idx++;
            }

            return _code.AsSpan(startIdx.._idx);
        }
        public ReadOnlySpan<char> GetSecondWordWithoutChangingIdx(out int idx)
        {
            int startIdx = _idx;
            idx = _idx;

            if (_idx >= _code.Length) return "".AsSpan();

            if (_code[_idx] is '\n' or ' ' or '\t' or '\r')
            {
                idx++; startIdx++;
            }

            while (idx < _code.Length && (char.IsLetterOrDigit(_code[idx]) || _code[idx] is '_'))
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
