using System.Text;

namespace Best_language.src.front
{
    public partial class PreProcessor
    {
        private List<TokenExpansion> _tokens = [];
        private string? _currentPath = "";
        private List<Token> _result = [];
        private Dictionary<string, Macro> _definitions = [];
        private Stack<Conditional> _conditionals = [];

        private int _includeDepth = 0;
        private const int MaxIncludeDepth = 128;

        private int _idx = 0;

        public List<Token> PreProcess(List<Token> tokens, string code, string path)
        {
            _result = [];
            _definitions = [];
            _idx = 0;
            _conditionals = [];
            _currentPath = path;

            _tokens = tokens.ConvertAll(token => new TokenExpansion(token));

            PreProcessCore();

            if (_conditionals.Count > 0) throw new ArgumentException("Expected #endif");

            return _result;
        }

        private void PreProcessCore()
        {
            while (_idx < _tokens.Count)
            { 
                switch (_tokens[_idx].Token.kind)
                {
                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.IfDef or TokenKind.IfnDef:
                        ParseIfDef(_tokens[_idx + 1].Token.kind is TokenKind.IfDef ? false : true);
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.If:
                        ParseIf();
                        break;
                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.Elif:
                        ParseElif();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.EndIf:
                        Requires(TokenKind.Hash, TokenKind.EndIf);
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

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.Include:
                        ParseInclude();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.Define:
                        ParseDefinition();
                        break;

                    case TokenKind.Hash when _tokens[_idx + 1].Token.kind is TokenKind.Undef:
                        {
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

        private void ParseInclude()
        {
            Requires(TokenKind.Hash, TokenKind.Include);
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

            bool condition = new Parser().PreprocessorExpresion(conditionTokens);

            _conditionals.Push(new()
            {
                ParentActive = true,
                IsActive = condition,
                BranchTaken = condition,
            });
        }

        private void ParseElif()
        {
            Requires(TokenKind.Hash, TokenKind.Elif);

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

            bool condition = new Parser().PreprocessorExpresion(conditionTokens);

            bool isParentActive = _conditionals.Count <= 0 || conditional.IsActive;

            conditional.IsActive = condition;
            conditional.BranchTaken |= condition;

            _conditionals.Push(conditional);
        }

        private void ParseIfDef(bool isNdef)
        {
            Requires(TokenKind.Hash, isNdef ? TokenKind.IfnDef : TokenKind.IfDef);

            var name = Requires(true, TokenKind.Indent);
            Requires(TokenKind.NewLine);

            bool isParentActive = _conditionals.Count <= 0 || _conditionals.Peek().IsActive;
            bool condition = isNdef ? !_definitions.ContainsKey(name) : _definitions.ContainsKey(name);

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

                    string val = _definitions.ContainsKey(name) ? "1" : "0";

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
            Requires(TokenKind.Hash, TokenKind.Define);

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

        private List<TokenExpansion> ExpandFunctionBody(Macro macro, List<string> @params, List<List<TokenExpansion>> arguments)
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
                    body.Add(new(token));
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

            if (token.kind != TokenKind.Indent || token.val is not string name || current.DisabledMacros?.Contains(name) is true || !_definitions.TryGetValue(name, out var macro))
                return false;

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

            List<TokenExpansion> body = ExpandFunctionBody(macro, @params, arguments);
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
