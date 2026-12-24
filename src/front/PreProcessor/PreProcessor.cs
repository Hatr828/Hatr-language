using Best_language.src.front.Parser;
using System.Globalization;
using System.Text;

using CParser = Best_language.src.front.Parser.Parser;

namespace Best_language.src.front
{
    public partial class PreProcessor
    {
        private List<TokenExpansion> _tokens = [];
        private string? _currentPath = "";
        private List<Token> _result = [];
        private Dictionary<string, Macro> _definitions = [];
        private readonly HashSet<string> _bannedDefinitions = ["__STDC__", "__DATE__", "__TIME__", "__LINE__", "__FILE__"];
        private Stack<Conditional> _conditionals = [];
        private Stack<(string? label, string val)> _packs = [];

        private int _includeDepth = 0;
        private const int MaxIncludeDepth = 128;

        private bool isSuccess = true;
        private int _idx;

        private int _lineOffset;
        private string? _logicalPath;

        public List<Token> PreProcess(List<Token> tokens, string code, string path)
        {
            _result = [];
            _definitions = [];
            _packs = [];
            _idx = 0;
            _conditionals = [];
            _currentPath = path;
            _logicalPath = null;
            _lineOffset = 0;
            _packs.Clear();
            _packs.Push((null, "0"));

            _tokens = tokens.ConvertAll(token => new TokenExpansion(token));

            AddBasicDefinitions();

            ProcessFile(new Lexer(CodePrelude).GetTokens(), CodePrelude, path);

            PreProcessCore();

            if (_conditionals.Count > 0) throw new ArgumentException("Expected #endif");

            if (!isSuccess) throw new ArgumentException("Preprocess was unsuccessful");

            return _result;
        }

        private void AddBasicDefinitions()
        {
            var now = DateTime.Now;
            var culture = CultureInfo.InvariantCulture;
            string date = now.ToString("MMM", culture) + " " + now.Day.ToString(culture).PadLeft(2) + now.ToString(" yyyy", culture);

            _definitions.Add("__STDC__", new Macro(null, [new(TokenKind.Number, "1", default)]));
            _definitions.Add("__DATE__", new Macro(null, [new(TokenKind.String, date, default)]));
            _definitions.Add("__TIME__", new Macro(null, [new(TokenKind.String, now.ToString("HH:mm:ss", culture), default)]));

            _definitions.Add("_WIN32", new Macro(null, [new(TokenKind.Number, "1", default)]));
            _definitions.Add("_WIN64", new Macro(null, [new(TokenKind.Number, "1", default)]));
            _definitions.Add("__x86_64__", new Macro(null, [new(TokenKind.Number, "1", default)]));
            _definitions.Add("__GNUC__", new Macro(null, [new(TokenKind.Number, "4", default)]));
            _definitions.Add("__GNUC__MINOR__", new Macro(null, [new(TokenKind.Number, "2", default)]));
            _definitions.Add("__GNUC__PATCHLEVEL__", new Macro(null, [new(TokenKind.Number, "1", default)]));

            _definitions.Add("__SIZEOF_INT128__", new Macro(null, [new(TokenKind.Number, "16", default)]));
            _definitions.Add("__UINTPTR_TYPE__", new Macro(null, [new(TokenKind.UnSigned, default), new(TokenKind.Long, default), new(TokenKind.Long, default)]));
        }

        private void PreProcessCore()
        {
            while (_idx < _tokens.Count)
            {
                switch (_tokens[_idx].Token.kind)
                {
                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "ifdef" }:
                        ParseIfDef(false);
                        break;
                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "ifndef" }:
                        ParseIfDef(true);
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.If:
                        ParseIf();
                        break;
                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "elif" }:
                        ParseElif();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "endif" }:
                        _idx += 2;
                        if (_conditionals.Count <= 0) throw new ArgumentException("Unexpected #endif");
                        _conditionals.Pop();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.Else:
                        Requires(TokenKind.Hash, TokenKind.Else, TokenKind.NewLine);

                        if (_conditionals.Count <= 0) throw new ArgumentException("Unexpected #else");

                        var tmp = _conditionals.Pop();
                        if (tmp.ElseWas) throw new ArgumentException("Unknown second else");

                        tmp.ElseWas = true;
                        tmp.IsActive = tmp.ParentActive && !tmp.BranchTaken;
                        tmp.BranchTaken |= tmp.IsActive;

                        _conditionals.Push(tmp);
                        break;

                    case var _ when _conditionals.Count > 0 && !_conditionals.Peek().IsActive:
                        _idx++;
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "pragma" } && _tokens[_idx + 2].Token is { kind: TokenKind.Indent, val: "pack" }:
                        ParsePragmaPack();
                        break;
                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "pragma" }:
                        while (!Consume(TokenKind.NewLine)) _idx++;
                        break;

                    case TokenKind.RightBrace:
                        {
                            Token token = _tokens[_idx++].Token;
                            token.val = _packs.Peek().val;
                            _result.Add(token);
                            break;
                        }

                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "error" }:
                        int Start = _tokens[_idx += 2].Token.info.Start;
                        while (!Consume(TokenKind.NewLine)) _idx++;
                        if (_idx < _tokens.Count) Console.Error.WriteLine(_tokens[_idx].Token.info.SourceCode[Start.._tokens[_idx - 1].Token.info.Start]);
                        isSuccess = false;
                        break;
                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "line" }:
                        ParseLine();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "include" }:
                        ParseInclude();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "define" }:
                        if (_bannedDefinitions.Contains(_tokens[_idx + 2].Token.val ?? "")) throw new ArgumentException($"Cannot define {_tokens[_idx + 1].Token.val}");
                        ParseDefinition();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token is { kind: TokenKind.Indent, val: "undef" }:
                        {
                            if (_bannedDefinitions.Contains(_tokens[_idx + 2].Token.val ?? "")) throw new ArgumentException($"Cannot undef {_tokens[_idx + 1].Token.val}");
                            _idx += 2;
                            string name = Requires(true, TokenKind.Indent);

                            _definitions.Remove(name);
                            break;
                        }

                    case TokenKind.Indent:
                        {
                            if (!TryExpandMacro(_tokens, _idx)) _result.Add(_tokens[_idx++].Token);
                            break;
                        }

                    case TokenKind.Hash:
                        _idx++;
                        break;

                    default:
                        if (Consume(TokenKind.NewLine)) break;
                        _result.Add(_tokens[_idx++].Token);
                        break;
                }
            }
        }

        private void ParsePragmaPack()
        {
            _idx += 3;
            var body = ExpandTokens(GetBody(false));

            if (body.Count < 2 || body[0].Token.kind is not TokenKind.RightParen || body[^1].Token.kind is not TokenKind.LeftParen) throw new ArgumentException("Invalid #param syntax");
            if (body.Count is 2)
            {
                _packs.Push((_packs.Pop().label, "0"));
                return;
            }

            Token command = body[1].Token;

            if (command.kind is TokenKind.Number)
            {
                if (body.Count is not 3) throw new ArgumentException("Invalid #param syntax");
                _packs.Push((_packs.Pop().label, command.val!));
                return;
            }

            if (command is not { kind: TokenKind.Indent, val: "pop" or "push" } || body.Count is not (3 or 5 or 7)) throw new ArgumentException("Invalid #param syntax");

            string? label = null;
            string? pack = null;

            if (body.Count >= 5)
            {
                if (body[2].Token.kind is not TokenKind.Comma) throw new ArgumentException("Invalid #param syntax");

                Token argument = body[3].Token;

                if (argument.kind is TokenKind.Indent) label = argument.val!;
                else if (argument.kind is TokenKind.Number) pack = argument.val!;
                else throw new ArgumentException("Invalid #param syntax");
            }

            if (body.Count is 7)
            {
                if (label is null || body[4].Token.kind is not TokenKind.Comma) throw new ArgumentException("Invalid #param syntax");
                pack = body[5].Token.val!;
            }

            if (command.val is "push")
            {
                _packs.Push((label, pack ?? _packs.Peek().val));
            }
            else
            {
                if (!_packs.Any(x => x.label == label)) { }
                else
                {
                    while (_packs.Peek().label != label) _packs.Pop();
                }
                _packs.Pop();

                if (pack is not null) _packs.Push((_packs.Pop().label, pack));
            }
        }

        private void ParseLine()
        {
            _idx += 2;
            var body = ExpandTokens(GetBody(false));

            if (body.Count is not (1 or 2) || body[0].Token.kind is not TokenKind.Number || !int.TryParse(body[0].Token.val, CultureInfo.InvariantCulture, out int line) || line < 1 || (body.Count is 2 && body[1].Token.kind is not TokenKind.String))
                throw new ArgumentException("Unexpected #line syntax");

            _lineOffset = line - (_tokens[_idx - 1].Token.info.Line + 1);

            if (body.Count is 2) _logicalPath = body[1].Token.val;  
        }

        private void ParseInclude()
        {
            Requires(TokenKind.Hash, TokenKind.Indent);
            var body = GetBody(false);

            if (body.Count > 0 && body[0].Token.kind is not (TokenKind.String or TokenKind.LessThan))
            {
                body = ExpandTokens(body);
            }

            var (headerName, quated) = GetIncludeName(body);
            var (path, code) = ReadInclude(headerName, quated, _currentPath);

            ProcessFile(new Lexer(code).GetTokens(), code, path);
        }

        private void ParseIf()
        {
            Requires(TokenKind.Hash, TokenKind.If);

            bool isParentActive = _conditionals.Count <= 0 || _conditionals.Peek().IsActive;

            if (!isParentActive)
            {
                while (_idx < _tokens.Count && !Consume(TokenKind.NewLine)) _idx++;

                _conditionals.Push(new());
                return;
            }

            var body = GetBody(true);
            body.Add(new(new(TokenKind.NewLine, default)));

            List<Token> conditionTokens = [];

            foreach (var item in ExpandTokens(body))
            {
                Token token = item.Token;

                if (token.kind is TokenKind.Indent) token = new Token(TokenKind.Number, "0", token.info);

                conditionTokens.Add(token);
            }

            bool condition = new CParser().PreprocessorExpresion(conditionTokens);

            _conditionals.Push(new()
            {
                ParentActive = true,
                IsActive = condition,
                BranchTaken = condition,
            });
        }

        private void ParseElif()
        {
            Requires(TokenKind.Hash, TokenKind.Indent);

            if (_conditionals.Count is 0) throw new ArgumentException("Unexpected #elif");

            Conditional conditional = _conditionals.Pop();

            if (conditional.ElseWas) throw new ArgumentException("Unexpected #elif after #else");

            if (!conditional.ParentActive || conditional.BranchTaken)
            {
                while (_idx < _tokens.Count && !Consume(TokenKind.NewLine)) _idx++;

                conditional.IsActive = false;
                _conditionals.Push(conditional);
                return;
            }

            var body = GetBody(true);
            body.Add(new(new(TokenKind.NewLine, default)));

            List<Token> conditionTokens = [];

            foreach (var item in ExpandTokens(body))
            {
                Token token = item.Token;

                if (token.kind is TokenKind.Indent) token = new Token(TokenKind.Number, "0", token.info);

                conditionTokens.Add(token);
            }

            bool condition = new CParser().PreprocessorExpresion(conditionTokens);

            bool isParentActive = _conditionals.Count <= 0 || conditional.IsActive;

            conditional.IsActive = condition;
            conditional.BranchTaken |= condition;

            _conditionals.Push(conditional);
        }

        private void ParseIfDef(bool isNdef)
        {
            Requires(TokenKind.Hash, TokenKind.Indent);

            var name = Requires(true, TokenKind.Indent);
            Requires(TokenKind.NewLine);

            bool isParentActive = _conditionals.Count <= 0 || _conditionals.Peek().IsActive;
            bool condition = isNdef ? !IsMacroDefined(name) : IsMacroDefined(name);

            _conditionals.Push(new()
            {
                ParentActive = isParentActive,
                IsActive = condition && isParentActive,
                BranchTaken = condition && isParentActive,
            });
        }

        private List<TokenExpansion> GetBody(bool withDefined)
        {
            List<TokenExpansion> body = [];
            while (!Consume(TokenKind.NewLine))
            {
                TokenExpansion item = _tokens[_idx++];

                if (withDefined && item.Token.kind is TokenKind.Indent && item.Token.val is "defined")
                {
                    bool hasParen = Consume(TokenKind.RightParen);

                    string name = Requires(true, TokenKind.Indent);

                    if (hasParen) Requires(TokenKind.LeftParen);

                    string val = IsMacroDefined(name) ? "1" : "0";

                    body.Add(new(new(TokenKind.Number, val, item.Token.info)));
                }
                else
                {
                    body.Add(item);
                }
            }
            return body;
        }

        private void ParseDefinition()
        {
            Requires(TokenKind.Hash, TokenKind.Indent);

            var name = Requires(true, TokenKind.Indent);

            List<Token> body = [];
            List<string>? @params = null;

            if (!_tokens[_idx].Token.info.LeadingSpace && Consume(TokenKind.RightParen))
            {
                @params = [];

                if (!Consume(TokenKind.LeftParen))
                {
                    do
                    {
                        @params.Add(Requires(true, TokenKind.Indent));

                    } while (Consume(TokenKind.Comma));

                    Requires(TokenKind.LeftParen);
                }
            }

            while (!Consume(TokenKind.NewLine)) body.Add(_tokens[_idx++].Token);

            if (!_definitions.TryAdd(name, new Macro(@params, body))) _definitions[name] = new Macro(@params, body);
        }

        private List<List<TokenExpansion>> ReadMacroArguments(List<TokenExpansion> tokens, ref int idx, int paramCount)
        {
            idx++;

            List<List<TokenExpansion>> arguments = [];
            List<TokenExpansion> current = [];
            int depth = 0;

            while (idx < tokens.Count)
            {
                TokenExpansion token = tokens[idx++];

                switch (token.Token.kind)
                {                                                                                                              
                    case TokenKind.RightParen:
                        depth++;
                        current.Add(token);
                        continue;
                    case TokenKind.LeftParen:
                        {
                            if (depth == 0)
                            {
                                if (paramCount is 0 && arguments.Count is 0 && current.Count is 0) return arguments;

                                arguments.Add(current);
                                return arguments;
                            }
                            depth--;
                            break;
                        }
                    case TokenKind.NewLine when current.Count is 0:
                        continue;
                    case TokenKind.Comma when depth == 0:
                        arguments.Add(current);
                        current = [];
                        continue;
                }

                current.Add(token);
            }

            throw new ArgumentException("Expected ) in macros");
        }

        private List<TokenExpansion> ExpandFunctionBody(Macro macro, List<string> @params, List<List<TokenExpansion>> arguments, int expansionLine)
        {
            var expandedArguments = new List<TokenExpansion>?[arguments.Count];
            List<TokenExpansion> body = [];
            
            for (int i = 0; i < macro.Body.Count; i++)
            {
                Token token = macro.Body[i];
                int idx;

                if (token.kind is TokenKind.Hash)
                {
                    i++;

                    if (macro.Body[i].kind is TokenKind.Hash)
                    {
                        Token rightToken = macro.Body[++i];
                        idx = macro.Body[i].kind is TokenKind.Indent ? @params.IndexOf(macro.Body[i].val!) : -1;

                        List<TokenExpansion> right = idx is -1 ? [new(rightToken)] : arguments[idx];

                        TokenExpansion left = body[^1];
                        TokenExpansion firstRight = right[0];

                        string lText = left.Token.val is not null && left.Token.kind is TokenKind.String or TokenKind.Indent ? left.Token.val : left.Token.info.SourceCode[left.Token.info.Start..left.Token.info.End];
                        string rText = firstRight.Token.val is not null && firstRight.Token.kind is TokenKind.String or TokenKind.Indent ? firstRight.Token.val : firstRight.Token.info.SourceCode[firstRight.Token.info.Start..firstRight.Token.info.End];

                        var pastedTokens = new Lexer(lText + rText).GetTokens();

                        if (pastedTokens.Count != 1) throw new ArgumentException("Invalid token paste");

                        TokenExpansion tmp = new(pastedTokens[0]);
                        tmp.Token.val ??= lText + rText;
                        tmp.Token.info = left.Token.info;

                        if (left.DisabledMacros is { } l && firstRight.DisabledMacros is { } r)
                        {
                            tmp.DisabledMacros = [..l];
                            tmp.DisabledMacros.IntersectWith(r);
                        }

                        body[^1] = tmp;

                        for (int j = 1; j < right.Count; j++) body.Add(right[j]);
                        continue;
                    }

                    idx = macro.Body[i].kind is TokenKind.Indent ? @params.IndexOf(macro.Body[i].val!) : -1;

                    if (idx < 0) throw new ArgumentException("Expected macro after #");

                    var raw = arguments[idx];
                    var text = new StringBuilder();
                    bool pendingSpace = false;

                    foreach (var item in raw)
                    {
                        if (item.Token.kind is TokenKind.NewLine)
                        {
                            pendingSpace = true;
                            continue;
                        }

                        if (text.Length > 0 && (pendingSpace || item.Token.info.LeadingSpace))
                            text.Append(' ');

                        if (item.Token.kind is TokenKind.CharLiteral or TokenKind.String || item.Token.val is null) text.Append(item.Token.info.SourceCode.AsSpan(item.Token.info.Start, item.Token.info.End - item.Token.info.Start));
                        else text.Append(item.Token.val!);

                        pendingSpace = false;
                    }

                    body.Add(new(new(TokenKind.String, text.ToString(), token.info)));
                    continue;
                }

                idx = token.kind is TokenKind.Indent ? @params.IndexOf(token.val!) : -1;

                if (idx < 0)
                {
                    body.Add(new(token) { ExpressionLine = expansionLine });
                    continue;
                }

                bool nextIsPaste = i + 2 < macro.Body.Count && macro.Body[i + 1].kind is TokenKind.Hash && macro.Body[i + 2].kind is TokenKind.Hash && macro.Body[i + 1].info.LeadingSpace;

                var argument = nextIsPaste ? arguments[idx] : expandedArguments[idx] ??= ExpandTokens(arguments[idx]);

                if (argument.Count is 0) continue;

                TokenExpansion first = argument[0];
                first.Token.info.LeadingSpace = token.info.LeadingSpace;

                body.Add(first);

                for (int j = 1; j < argument.Count; j++) body.Add(argument[j]);
            }

            return body;
        }

        private List<TokenExpansion> ExpandTokens(List<TokenExpansion> tokens)
        {
            List<TokenExpansion> tmp = [..tokens];
            List<TokenExpansion> res = [];
            int idx = 0;

            while (idx < tmp.Count) if (!TryExpandMacro(tmp, idx)) res.Add(tmp[idx++]);

            return res;
        }

        private bool TryExpandMacro(List<TokenExpansion> tokens, int idx)
        {
            TokenExpansion current = tokens[idx];
            Token token = current.Token;

            if (token.kind != TokenKind.Indent || token.val is not string name || current.DisabledMacros?.Contains(name) is true)
                return false;

            int expansionLine = current.ExpressionLine ?? token.info.Line;
            if (name is "__LINE__")
            {
                tokens[idx] = current with
                {
                    Token = new(TokenKind.Number, (expansionLine + 1 + _lineOffset).ToString(), token.info)
                };
                return true;
            }

            if (name is "__FILE__")
            {
                tokens[idx] = current with
                {
                    Token = new(TokenKind.String, _logicalPath ?? _currentPath ?? "", token.info)
                };
                return true;
            }

            if (!_definitions.TryGetValue(name, out var macro)) return false;

            int end = idx + 1;
            List<List<TokenExpansion>> arguments = [];
            List<string> @params = macro.Params ?? [];

            HashSet<string> disabled = current.DisabledMacros is { } tmp ? [..tmp] : [];

            if (macro.Params is not null)
            {
                while (end < tokens.Count && tokens[end].Token.kind is TokenKind.NewLine) end++;

                if (end >= tokens.Count || tokens[end].Token.kind is not TokenKind.RightParen) return false;

                arguments = ReadMacroArguments(tokens, ref end, @params.Count);

                if (arguments.Count != @params.Count) throw new ArgumentException("Number of params doesn't match");

                if (tokens[end - 1].DisabledMacros is { } closing) disabled.IntersectWith(closing);
                else disabled.Clear();
            }

            List<TokenExpansion> body = ExpandFunctionBody(macro, @params, arguments, expansionLine);
            disabled.Add(name);

            for (int i = 0; i < body.Count; i++)
            {
                TokenExpansion item = body[i];

                if (item.DisabledMacros is { } temp)
                {
                    var combined = new HashSet<string>(temp);
                    combined.UnionWith(disabled);
                    body[i] = item with { DisabledMacros = combined };
                }
                else
                {
                    body[i] = item with { DisabledMacros = disabled };
                }
            }

            if (body.Count > 0)
            {
                TokenExpansion first = body[0];
                first.Token.info.LeadingSpace = token.info.LeadingSpace;
                body[0] = first;
            }

            tokens.RemoveRange(idx, end - idx);
            tokens.InsertRange(idx, body);
            return true;
        }
    }
}
