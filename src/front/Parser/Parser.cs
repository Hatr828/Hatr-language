using Best_language.src.front.Parser;
using Best_language.src.optimizations;
using System.Data;
using System.Globalization;
using System.Text;

namespace Best_language.src.front.Parser
{
    public partial class Parser
    {
        private List<Token> _tokens = [];
        private ParserScopes _scopes = new();
        private List<AstNode> _result = new();
        private bool _foldConstants = true;
        private int _idx;

        public ProgramNode GetAstNodes(List<Token> tokens)
        {
            _tokens = tokens;
            _scopes = new();
            _result = new();
            _idx = 0;

            _scopes.AddScope();

            AddPrelude();

            while (_idx < _tokens.Count)
            {
                _result.Add(GetAstNode());
            }
            _scopes.RemoveScope();
#if DEBUG
            if (!_scopes.IsEmpty()) throw new ArgumentException("");
#endif

            return new(_result);
        }

        private void AddPrelude()
        {
            _scopes.TryAddVariable("__builtin_va_list", NameKind.TypeDef);
            _scopes.TryAddTypedef("__builtin_va_list", TypeTable.GetPointer(TypeTable.Char()), default);
        }

        private AstNode GetAstNode()
        {

            while (_idx < _tokens.Count)
            {
                switch (_tokens[_idx].kind)
                {
                    case TokenKind.Asm: return ParseAsm();
                    case TokenKind.Extension:
                        {
                            _idx++;
                            break;
                        }
                    case >= TokenKind.Int and <= TokenKind.UnSigned:
                        {
                            var (type, isDec) = ParseType(out var attribute);
                            return ParseSymbol(type, isDec, attribute);
                        }
                    case TokenKind.Typedef:
                        {
                            return ParseTypedef();          
                        }
                    case TokenKind.Indent when _scopes.TryGetVariable(_tokens[_idx].val!, out var kind) && kind is NameKind.TypeDef:
                        {
                            _scopes.TryGetTypedef(_tokens[_idx++].val!, out var type, out var attribute);
                            return ParseSymbol(type, false, attribute);
                        }
                    case TokenKind.Switch:
                        {
                            return ParseSwitch();
                        }
                    case TokenKind.RightBrace:
                        {
                            List<AstNode> block = [];
                            GetBlockCode(block);

                            return new CodeBlockStatement(block);
                        }
                    case TokenKind.Do:
                        {
                            _idx++;
                            List<AstNode> block = [];

                            if (!CheckKind(TokenKind.RightBrace))
                            {
                                block.Add(GetAstNode());
                            }
                            else GetBlockCode(block);

                            Requires(TokenKind.While, TokenKind.RightParen);

                            Expression ex = GetExpression();

                            Requires(TokenKind.LeftParen, TokenKind.SemiColon);

                            return new WhileDeclaration(ex, block, true);
                        }
                    case TokenKind.While:
                        {
                            _idx++;
                            Requires(TokenKind.RightParen);

                            Expression ex = GetExpression();
                            List<AstNode> block = [];

                            Requires(TokenKind.LeftParen);

                            if (!CheckKind(TokenKind.RightBrace))
                            {
                                block.Add(GetAstNode());
                            }
                            else GetBlockCode(block);

                            return new WhileDeclaration(ex, block);
                        }
                    case TokenKind.For:
                        {
                            _idx++;
                            Requires(TokenKind.RightParen);

                            AstNode? initializer;
                            Expression? ex;
                            List<Expression>? step;

                            if (Consume(TokenKind.SemiColon)) initializer = null;
                            else initializer = GetAstNode();

                            if (CheckKind(TokenKind.SemiColon)) ex = null;
                            else ex = GetExpression();

                            Requires(TokenKind.SemiColon);

                            if (CheckKind(TokenKind.LeftParen)) step = null;
                            else
                            {
                                step = [];
                                do
                                {
                                    step.Add(GetExpression());
                                } while (Consume(TokenKind.Comma));
                            }

                            List<AstNode> block = [];

                            Requires(TokenKind.LeftParen);

                            if (!CheckKind(TokenKind.RightBrace))
                            {
                                block.Add(GetAstNode());
                            }
                            else GetBlockCode(block);

                            return new ForDeclaration(initializer, ex, step, block);
                        }
                    case TokenKind.ElseIf:
                        {
                            _idx++;
                            Requires(TokenKind.RightParen);

                            Expression ex = GetExpression();
                            List<AstNode> block = [];

                            Requires(TokenKind.LeftParen);

                            if (!CheckKind(TokenKind.RightBrace))
                            {
                                block.Add(GetAstNode());
                            }
                            else GetBlockCode(block);

                            return new ElseIfDeclaration(ex, block);
                        }
                    case TokenKind.If:
                        {
                            return ParseIf();
                        }
                    case TokenKind.Goto:
                        {
                            _idx++;
                            Requires(TokenKind.Indent, TokenKind.SemiColon);
                            return new GotoStatement(_tokens[_idx - 2].val!);
                        }
                    case TokenKind.Indent when _tokens[_idx + 1].kind is TokenKind.Colon:
                        {
                            _idx += 2;
                            return new GotoDeclaration(_tokens[_idx - 2].val!, CheckKind(TokenKind.Attribute) ? ParseAttribute() : default);
                        }
                    case TokenKind.Return:
                        {
                            _idx++;
                            if (Consume(TokenKind.SemiColon))
                            {
                                return new ReturnStatement();
                            }

                            var ex = GetExpression();
                            Requires(TokenKind.SemiColon);

                            return new ReturnStatement(ex);
                        }
                    case TokenKind.Case or TokenKind.Default:
                        {
                            List<AstNode> block = [];
                            bool isDefault = CheckKind(TokenKind.Default);
                            _idx++;

                            Expression? caseEx = isDefault ? null : GetExpression();

                            Requires(TokenKind.Colon);

                            bool wasBrace = false;

                            if (_tokens.Count > _idx && Consume(TokenKind.RightBrace))
                            {
                                _scopes.AddScope();
                                wasBrace = true;
                            }

                            while (_tokens.Count > _idx && _tokens[_idx].kind is not TokenKind.Case and not TokenKind.Default and not TokenKind.LeftBrace)
                            {
                                block.Add(GetAstNode());
                                if (!wasBrace) break;
                            }

                            if (_tokens.Count > _idx && wasBrace && Consume(TokenKind.LeftBrace)) _scopes.RemoveScope();

                            return new CaseDeclaration(caseEx, block);
                        }
                    case TokenKind.Break:
                            _idx++;
                            Requires(TokenKind.SemiColon);
                            
                            return new BreakStatement();

                    case TokenKind.Continue:
                            _idx++;
                            Requires(TokenKind.SemiColon);

                            return new ContinueStatement();

                    case TokenKind.SemiColon:
                            _idx++;
                            return new EmptyNode();

                    case var kind when IsExpression(kind):
                        List<Expression> expressions = [];

                        expressions.Add(GetExpression());

                        while (Consume(TokenKind.Comma)) expressions.Add(GetExpression());

                        if (!CheckKind(TokenKind.LeftParen)) Requires(TokenKind.SemiColon);

                        return new ExpressionStatements(expressions);

                    default: throw new Exception("Error in Parser, unknown token: " + _tokens[_idx].kind);
                }
            }

            throw new Exception("Parser error, unknown token");
        }

        private Expression GetExpression(int priority = 0)
        {
            Expression left;

            if (_tokens[_idx].kind is TokenKind.Extension) _idx++;

            switch (_tokens[_idx].kind)
            {
                case TokenKind.Plus:
                case TokenKind.Minus:
                case TokenKind.Multiply:
                case TokenKind.Not:
                case TokenKind.BitNot:
                case TokenKind.BitAnd:
                case TokenKind.PlusPlus:
                case TokenKind.MinusMinus:
                    {
                        Operation op = GetOperatorAndPriorityUnary().Item1;
                        var right = GetExpression(100);
                        left = new UnaryExpression(op, right);

                        if (right is NumberExpression num)
                        {
                            var (val, type) = ConstantFolding.CombineUnary(op, num.Value, num.Type);
                            left = new NumberExpression(val, type);
                        }
                        else if (right is DoubleExpression fp)
                        {
                            var (val, type) = ConstantFolding.CombineUnary(op, fp.Value, fp.Type);
                            left = new DoubleExpression(val, type);
                        }

                        break;
                    }
                case TokenKind.Sizeof:
                    {
                        _idx++;
                        if (Consume(TokenKind.RightParen))
                        {
                            var (tmp, type) = GetTypeSize();
                            if (tmp != -1 && type == null)
                            {
                                left = new NumberExpression((ulong)tmp, TypeTable.Int32());
                                Requires(TokenKind.LeftParen);
                                break;
                            }
                            else if (type != null)
                            {
                                left = new SizeofTypeExpression(type);
                                Requires(TokenKind.LeftParen);
                                break;
                            }
                            _idx--;
                        }
                        Expression right = GetExpression(100);
                        left = new SizeofExpression(right);
                        break;
                    }
                case TokenKind.RightParen:
                    {
                        _idx++;
                        var (type, _) = GetTypeSymbol();

                        if (type is not null)
                        {
                            Requires(TokenKind.LeftParen);

                            Expression right = GetExpression(100);
                            left = new CastExpression(right, type);

                            break;
                        }

                        left = GetExpression();

                        Requires(TokenKind.LeftParen);
                        break;
                    }
                case TokenKind.CharLiteral:
                case TokenKind.L when _tokens[_idx + 1].kind is TokenKind.CharLiteral:
                    {
                        bool tmp = Consume(TokenKind.L);

                        left = new NumberExpression(_tokens[_idx].val![0], tmp ? TypeTable.UInt16() : TypeTable.Char());
                        _idx++;
                        break;
                    }
                case TokenKind.String:
                case TokenKind.L when _tokens[_idx + 1].kind is TokenKind.String:
                    {
                        bool tmp = Consume(TokenKind.L);
                        var elType = tmp ? TypeTable.UInt16() : TypeTable.Char();

                        List<string> strings = [];

                        while (Consume(TokenKind.String)) strings.Add(_tokens[_idx - 1].val!);

                        List<Expression> expressions = [];

                        foreach (var @string in strings)
                            foreach (var c in @string)
                                expressions.Add(new NumberExpression(c, elType));

                        expressions.Add(new NumberExpression('\0', elType));

                        left = new ArrayExpression(expressions, elType);
                        break;
                    }
                case TokenKind.RightBrace:
                    {
                        _idx++;

                        List<Expression> expressions = [];

                        while (!Consume(TokenKind.LeftBrace))
                        {
                            expressions.Add(GetExpression());

                            if (Consume(TokenKind.Comma)) { }
                            else if (!CheckKind(TokenKind.LeftBrace)) throw new ArgumentException("Expected left brace or comma");
                        }

                        return new ArrayExpression(expressions, null);
                    }
                case TokenKind.Dot when _tokens[_idx + 1].kind is TokenKind.Number:
                    {

                        var @double = "0." + _tokens[_idx + 1].val!;
                        _idx += 2;

                        left = new DoubleExpression(double.Parse(@double, CultureInfo.InvariantCulture), TypeTable.Double());

                        break;
                    }
                case TokenKind.Number when _tokens[_idx + 1].kind is TokenKind.Dot:
                    {

                        var @double = _tokens[_idx].val!;
                        _idx += 2;

                        if (CheckKind(TokenKind.Number))
                        {
                            @double += "." + _tokens[_idx++].val!;
                            if (Consume(TokenKind.F))
                                left = new DoubleExpression(float.Parse(@double, CultureInfo.InvariantCulture), TypeTable.Float());
                        }

                        left = new DoubleExpression(double.Parse(@double, CultureInfo.InvariantCulture), TypeTable.Double());

                        break;
                    }
                case TokenKind.Number:
                    {
                        if(Consume(TokenKind.Number, TokenKind.Dot))
                        {
                            var @double = _tokens[_idx - 2].val! + "." + _tokens[_idx].val!;
                            if (_tokens[_idx + 1].kind is TokenKind.F)
                            {
                                left = new DoubleExpression(float.Parse(@double, CultureInfo.InvariantCulture), TypeTable.Float());
                                _idx++;
                            }
                            else left = new DoubleExpression(double.Parse(@double, CultureInfo.InvariantCulture), TypeTable.Double());
                            _idx += 1;
                        }
                        else left = ParseNumber();
                        break;
                    }
                case TokenKind.Indent when _tokens[_idx].val is "__builtin_va_arg" && CheckKind(TokenKind.Indent, TokenKind.RightParen):
                    {
                        _idx += 2;
                        var list = GetExpression();
                        Requires(TokenKind.Comma);

                        var (type, _) = GetTypeSymbol();
                        Requires(TokenKind.LeftParen);

                        left = new VaArgExpression(list, type!);
                        break;
                    }
                case TokenKind.Indent:
                    {
                        string name = _tokens[_idx++].val!;

                        if (_scopes.TryGetVariable(name, out var kind) && kind is NameKind.Enum)
                        {
                            if (!_scopes.TryGetEnumMember(name, out var val)) throw new ArgumentException("");

                            left = new NumberExpression(val.Item1, val.Item2);
                            break;
                        }
                        left = new VariableExpression(name);
                        break;
                    }
                case TokenKind.True:
                case TokenKind.False:
                    {
                        left = new BoolExpression(_tokens[_idx++].kind is TokenKind.True, TypeTable.Bool());
                        break;
                    }
                default:
                    throw new Exception("Error in Parser, unknown token: " + _tokens[_idx].kind);
            }

            while (true)
            {
                if (Consume(TokenKind.RightBracket))
                {
                    Expression idx = GetExpression();

                    Requires(TokenKind.LeftBracket);

                    left = new ArrayAccessExpression(left, idx);
                    continue;
                }

                if (Consume(TokenKind.RightParen))
                {
                    List<Expression> @params = [];

                    while (!Consume(TokenKind.LeftParen))
                    {
                        @params.Add(GetExpression());
                        if (!CheckKind(TokenKind.LeftParen)) Requires(TokenKind.Comma);
                    }
                    left = new FuncExpression(left, @params);
                    continue;
                }

                bool isArrow = Consume(TokenKind.Arrow);

                if (!isArrow && !Consume(TokenKind.Dot)) break;

                string name = Requires(true, TokenKind.Indent);

                left = new MemberAccessExpression(isArrow ? new UnaryExpression(Operation.Dereference, left) : left, name);
            }

            while (_idx < _tokens.Count && _tokens[_idx].kind is not TokenKind.Question && !(_tokens[_idx].kind is >= TokenKind.SemiColon and <= TokenKind.LeftBracket || _tokens[_idx].kind is >=TokenKind.Equals and <= TokenKind.LeftShiftEquals || _tokens[_idx].kind is TokenKind.NewLine))
            {
                if (_tokens[_idx].kind is TokenKind.PlusPlus or TokenKind.MinusMinus)
                {
                    var op2 = _tokens[_idx++].kind switch
                    {
                        TokenKind.PlusPlus => Operation.PlusPlusRight,
                        TokenKind.MinusMinus => Operation.MinusMinusRight,
                        _ => throw new Exception()
                    };

                    left = new UnaryExpression(op2, left);
                    continue;
                }

                (var op, int opPriority) = GetOperatorAndPriority();
                if (priority > opPriority) break;

                _idx++;

                bool previusFold = _foldConstants;
                bool shortCircuit = _foldConstants && left is NumberExpression num && (op is Operation.And && num.Value is 0 || op is Operation.Or && num.Value is not 0);

                if (shortCircuit) _foldConstants = false;

                var right = GetExpression(++opPriority);
                _foldConstants = previusFold;

                if (shortCircuit)
                {
                    left = new NumberExpression(op is Operation.Or ? 1UL : 0UL, TypeTable.Int32());
                    continue;
                }

                if (!_foldConstants)
                {
                    left = new BinaryExpression(left, op, right);
                    continue;
                }

                left = (left, right) switch
                {
                    (NumberExpression l, NumberExpression r) => ConstantToExpression(ConstantFolding.CombineBinary(op, l.Value, l.Type, r.Value, r.Type)),
                    (DoubleExpression l, NumberExpression r) => ConstantToExpression(ConstantFolding.CombineBinary(op, l.Value, l.Type, r.Value, r.Type)),
                    (NumberExpression l, DoubleExpression r) => ConstantToExpression(ConstantFolding.CombineBinary(op, l.Value, l.Type, r.Value, r.Type)),
                    (DoubleExpression l, DoubleExpression r) => ConstantToExpression(ConstantFolding.CombineBinary(op, l.Value, l.Type, r.Value, r.Type)),
                    _ => new BinaryExpression(left, op, right),
                };
            }

            if (priority <= 1 && Consume(TokenKind.Question))
            {
                var left1 = GetExpression();
                Requires(TokenKind.Colon);
                var right1 = GetExpression();

                left = new TernaryExpression(left, left1, right1);
            }

            if (priority == 0 && _idx < _tokens.Count)
            {
                if (Consume(TokenKind.Equals)) return new AssignmentExpression(left, null, GetExpression());

                if (IsOperatorEquals()) return new AssignmentExpression(left, GetOperatorEquals(), GetExpression());
            }

            return left;
        }

        private static Expression ConstantToExpression((ulong val, TypeSymbol type) _) => new NumberExpression(_.val, _.type);
        private static Expression ConstantToExpression((double val, TypeSymbol type) _) => new DoubleExpression(_.val, _.type);

        private NumberExpression ParseNumber(ulong? num = null)
        {
            NumberExpression res;
            switch (_tokens[_idx + 1].kind)
            {
                case TokenKind.B:
                case TokenKind.X:
                    {
                        if (_tokens[_idx].val is not "0") throw new ArgumentException("Expected format 0X(hex)");
                        ulong val = ulong.Parse(_tokens[_idx + 2].val!, _tokens[_idx + 1].kind is TokenKind.X ? NumberStyles.AllowHexSpecifier : NumberStyles.AllowBinarySpecifier);
                        _idx += 3;

                        if (_tokens[_idx].kind is >= TokenKind.U and <= TokenKind.F)
                        {
                            _idx--;
                            res = ParseNumber(val);
                            _idx += 2;
                            return res;
                        }

                        TypeSymbol type = val switch
                        {
                            <= int.MaxValue => TypeTable.Int32(),
                            <= uint.MaxValue => TypeTable.UInt32(),
                            <= long.MaxValue => TypeTable.Int64(),
                            <= ulong.MaxValue => TypeTable.UInt64(),
                        };

                        return new NumberExpression(val, type);
                    }
                case TokenKind.F: 
                    throw new ArgumentException("cannot have XF, should be: X.XF");
                case TokenKind.U:
                    res = new NumberExpression(num is not null ? (uint)num : uint.Parse(_tokens[_idx++].val!), TypeTable.UInt32());
                    break;
                case TokenKind.L:
                    res = new NumberExpression(num is not null ? (uint)num : uint.Parse(_tokens[_idx++].val!), TypeTable.Int32());
                    break;
                case TokenKind.UL:
                    res = new NumberExpression(num is not null ? (uint)num : uint.Parse(_tokens[_idx++].val!), TypeTable.UInt32());
                    break;
                case TokenKind.LU:
                    res = new NumberExpression(num is not null ? (uint)num : uint.Parse(_tokens[_idx++].val!), TypeTable.UInt32());
                    break;
                case TokenKind.LL:
                    res = new NumberExpression(num is not null ? (ulong)num : ulong.Parse(_tokens[_idx++].val!), TypeTable.Int64());
                    break;
                case TokenKind.LLU:
                    res = new NumberExpression(num is not null ? (ulong)num : ulong.Parse(_tokens[_idx++].val!), TypeTable.UInt64());
                    break;
                case TokenKind.ULL:
                    res = new NumberExpression(num is not null ? (ulong)num : ulong.Parse(_tokens[_idx++].val!), TypeTable.UInt64());
                    break;
                default:
                    res = new NumberExpression(num is not null ? (uint)num : uint.Parse(_tokens[_idx].val!), TypeTable.Int32());
                    break;
            }
            if (num is null) _idx++;
            return res;
        }

        private Statement ParseSymbol(TypeSymbol type, bool isDeclaration, Attribute attribute)
        {
            if (Consume(TokenKind.Cdecl)) attribute += new Attribute(AttributeFlags.Cdecl);
            if (CheckKindContinuous([TokenKind.Multiply, TokenKind.RightParen, TokenKind.Cdecl], TokenKind.Indent, TokenKind.RightParen)) return ParseFunction(type, attribute);

            if (type is StructTypeSymbol or UnionTypeSymbol) isDeclaration |= CheckKind(TokenKind.SemiColon);

            var st = ParseVariables(type, attribute: attribute);

            if (st is not VariableDeclarations variables) throw new ArgumentException("");

            if (type is StructTypeSymbol stype && isDeclaration) return new StructDeclaration(stype, variables.Variables);
            if (type is UnionTypeSymbol union && isDeclaration) return new UnionDeclaration(union, variables.Variables);
            if (type is EnumTypeSymbol @enum && isDeclaration)
            {
                foreach (var (name, _) in @enum.Members) _scopes.TryAddVariable(name, NameKind.Enum);
                return new EnumDeclaration(@enum, variables.Variables);
            }
            return variables;
        }

        private VariableDeclarations ParseVariables(TypeSymbol type = null!, bool convertArray = false, Attribute attribute = default)
        {
            VariableDeclarations variables = new();
            bool isType = type is not null;

            while (!Consume(TokenKind.SemiColon))
            {
                Attribute attribute1 = attribute;
                if (!isType)
                {
                    if (Consume(TokenKind.LeftParen)) return variables;

                    (type, _) = ParseType(out attribute1);
                }

                if (CheckKind(TokenKind.Attribute)) attribute1 += ParseAttribute();

                Expression? ex = null;

                if (type is VariadicTypeSymbol)
                {
                    if (!convertArray) throw new ArgumentException("Variadic type should be only in function declaration");

                    variables.Variables.Add(new VariableDeclaration(null!, type, null));

                    continue;
                }

                var (subType, name, @params) = GetTypeSpecifier(type!, convertArray, optionalName: convertArray);

                if (@params is not null) throw new ArgumentException("Unexpected function declaration");
                if (name is null && !convertArray) throw new ArgumentException("Expected name");

                if (!convertArray) _scopes.TryAddVariable(name!, NameKind.Variable);

                if (CheckKind(TokenKind.Attribute)) attribute1 += ParseAttribute();
                
                if (attribute1 != default)
                {
                    subType = subType.Copy();
                    subType.Attribute += attribute1;
                }

                if (Consume(TokenKind.Equals)) ex = GetExpression();

                variables.Variables.Add(new VariableDeclaration(name!, subType, ex));

                if (Consume(TokenKind.SemiColon)) return variables;

                if (!isType && Consume(TokenKind.LeftParen)) return variables;

                Requires(TokenKind.Comma);
            }

            return variables;
        }

        private EnumTypeSymbol ParseEnum(out bool isDeclaration)
        {
            EnumTypeSymbol @enum;
            isDeclaration = false;

            if (CheckKind(TokenKind.Indent))
            {
                string enumName = _tokens[_idx++].val!;
                @enum = new(enumName, default, default, TypeTable.Int32());

                _scopes.TryAddEnum(enumName, @enum);
            }
            else @enum = new(_idx.ToString(), default, default, TypeTable.Int32());

            if (!Consume(TokenKind.RightBrace)) return @enum;

            ulong prevIndex = 0;
            while(!Consume(TokenKind.LeftBrace))
            {
                isDeclaration = true;
                string name = Requires(true, TokenKind.Indent);
                Attribute attribute = CheckKind(TokenKind.Attribute) ? ParseAttribute() : default;

                if (!CheckKind(TokenKind.Equals))
                {
                    if (!CheckKind(TokenKind.LeftBrace))
                        Requires(TokenKind.Comma);
                }
                else
                {
                    _idx++;
                    var tmp = GetExpression();

                    if (tmp is not NumberExpression ex) throw new ArgumentException("Expected integer constant");

                    prevIndex = ex.Value;

                    if (!CheckKind(TokenKind.LeftBrace))
                        Requires(TokenKind.Comma);
                }

                @enum.Members.Add(name, prevIndex++);

                if (!_scopes.TryAddEnumMember(name, (prevIndex - 1, TypeTable.Int32()))) throw new ArgumentException($"EnumMember {name} already exist");

                if (!_scopes.TryAddVariable(name, NameKind.Enum)) throw new ArgumentException($"EnumMember {name} cannot be declared");
            }

            return @enum;
        }

        private StructTypeSymbol ParseStruct(out bool isDeclaration)
        {
            string structName;
            isDeclaration = false;
            Attribute attribute = default;

            if (CheckKind(TokenKind.Indent))
            {
                structName = _tokens[_idx++].val!;
            }
            else structName = _idx.ToString();


            if (CheckKind(TokenKind.RightBrace))
            {
                isDeclaration = true;
                int pack = int.Parse(_tokens[_idx].val!, CultureInfo.InvariantCulture);
                var fields = ParseFields();

                if (CheckKind(TokenKind.Attribute)) attribute += ParseAttribute();
                return new(structName, -1, -1, pack, attribute, default, fields);
            }
            if (CheckKind(TokenKind.Attribute)) attribute += ParseAttribute();
            return new(structName, -1, -1, -1, attribute, default, []);
        }

        private List<FieldType> ParseFields()
        {

            Requires(TokenKind.RightBrace);

            var (baseType, isDec) = ParseType(out var attribute);

            if (baseType is StructTypeSymbol st && isDec) _result.Add(new StructDeclaration(st, []));
            if (baseType is UnionTypeSymbol union && isDec) _result.Add(new UnionDeclaration(union, []));
            if (baseType is EnumTypeSymbol @enum && isDec)
            {
                foreach (var (name, _) in @enum.Members) _scopes.TryAddVariable(name, NameKind.Enum);
                _result.Add(new EnumDeclaration(@enum, []));
            }

            List<FieldType> fields = [];

            while (!Consume(TokenKind.LeftBrace))
            {
                var (type, name, @params) = GetTypeSpecifier(baseType);

                if (@params is not null) throw new ArgumentException("Unexpected function declaration");
                if (name is null) throw new ArgumentException("Expected name");

                Attribute fieldAttribute = attribute;
                if (CheckKind(TokenKind.Attribute)) fieldAttribute += ParseAttribute();

                fields.Add(new(type, name) { Attribute = fieldAttribute });

                if (Consume(TokenKind.SemiColon))
                {
                    if (!CheckKind(TokenKind.LeftBrace)) (baseType, _) = ParseType(out attribute);
                    continue;
                }
                else if (Consume(TokenKind.Comma)) continue;

                throw new ArgumentException("Unknown syntax for struct");
            }

            return fields;
        }
        private (TypeSymbol type, string? name, List<VariableDeclaration>? funcParams) GetTypeSpecifier(TypeSymbol baseType, bool convertArray = false, bool withoutName = false, bool optionalName = false)
        {
            var (name, parts) = GetTypeSpecifierCore(withoutName, optionalName);

            for (int i = parts.Count - 1; i > -1; i--)
            {
                var (isPointer, len, attribute, flags, @params) = parts[i];

                if (@params is not null) baseType = new FunctionTypeSymbol(baseType, name!, default, default, @params.Select(x => x.Type).ToList());
                else if (isPointer) baseType = TypeTable.GetPointer(baseType);
                else baseType = new ArrayTypeSymbol(len, baseType, default, default);

                baseType.Attribute += attribute;
                baseType.Flags |= flags;
            }

            if (convertArray && baseType is ArrayTypeSymbol arr) baseType = TypeTable.GetPointer(arr.Type);

            var funcParams = parts.Count == 0 ? null : parts[0].@params;
            return (baseType, name, funcParams);
        }
        private (string? name, List<(bool isPointer, int len, Attribute attribute, TypeSymbolFlags flags, List<VariableDeclaration>? @params)> parts) GetTypeSpecifierCore(bool withoutName, bool optionalName)
        {
            int pointerCount = 0;
            List<(Attribute attribute, TypeSymbolFlags flags)> pointerData = [];

            while (Consume(TokenKind.Multiply))
            {
                Attribute attribute = default;
                TypeSymbolFlags flags = TypeSymbolFlags.None;

                while (true)
                {
                    if (CheckKind(TokenKind.Attribute)) attribute += ParseAttribute();
                    else if (Consume(TokenKind.Cdecl)) attribute += new Attribute(AttributeFlags.Cdecl);
                    else if (Consume(TokenKind.Const))
                    {
                        if ((flags & TypeSymbolFlags.Const) is not 0) throw new ArgumentException($"Duplicate qualifer const");
                        flags |= TypeSymbolFlags.Const;
                    }
                    else if (Consume(TokenKind.Volatile))
                    {
                        if ((flags & TypeSymbolFlags.Volatile) is not 0) throw new ArgumentException($"Duplicate qualifer volatile");
                        flags |= TypeSymbolFlags.Volatile;
                    }
                    else if (Consume(TokenKind.Restrict))
                    {
                        if ((flags & TypeSymbolFlags.Restrict) is not 0) throw new ArgumentException($"Duplicate qualifer volatile");
                        flags |= TypeSymbolFlags.Restrict;
                    }
                    else break;
                }

                pointerData.Add((attribute, flags));
                pointerCount++;
            }

            string? name = null;
            List<(bool isPointer, int len, Attribute attribute, TypeSymbolFlags flags, List<VariableDeclaration>? @params)> parts = [];

            if (Consume(TokenKind.RightParen))
            {
                (name, parts) = GetTypeSpecifierCore(withoutName, optionalName);
                Requires(TokenKind.LeftParen);
            }
            else if (!withoutName && (!optionalName || CheckKind(TokenKind.Indent)))
            {
                name = Requires(true, TokenKind.Indent);
            }

            while (true)
            {   if (Consume(TokenKind.RightBracket))
                {
                    if (Consume(TokenKind.LeftBracket)) parts.Add((false, -1, default, default, null));
                    else
                    {
                        NumberExpression ex = (NumberExpression)GetExpression();
                        parts.Add((false, checked((int)ex.Value), default, default, null));
                        Requires(TokenKind.LeftBracket);
                    }
                    continue;
                }

                if (Consume(TokenKind.RightParen))
                {
                    List<VariableDeclaration> @params = [];

                    if (!Consume(TokenKind.LeftParen) && !Consume(TokenKind.Void, TokenKind.LeftParen))
                    {
                        @params = ParseVariables(convertArray: true).Variables;   
                    }

                    parts.Add((false, -1, default, default, @params));
                    continue;
                }

                break;
            }

            for (int i = pointerCount - 1; i >= 0; i--) parts.Add((true, 0, pointerData[i].attribute, pointerData[i].flags, null));

            return (name, parts);
        }

        private UnionTypeSymbol ParseUnion(out bool isDeclaration)
        {
            string unionName;
            isDeclaration = false;

            if (CheckKind(TokenKind.Indent))
            {
                unionName = _tokens[_idx++].val!;
            }
            else unionName = _idx.ToString();


            if (CheckKind(TokenKind.RightBrace))
            {
                isDeclaration = true;
                int pack = int.Parse(_tokens[_idx].val!, CultureInfo.InvariantCulture);
                var fields = ParseFields();

                return new(unionName, -1, -1, pack, default, default, fields);
            }
            return new(unionName, -1, -1, -1, default, default, []);
        }

        private Statement ParseFunction(TypeSymbol baseType, Attribute attribute)
        {
            var (type, name, @params) = GetTypeSpecifier(baseType);

            if (name is null || type is not FunctionTypeSymbol funcType || @params is null) throw new ArgumentException("Expected function declaration");

            funcType.Attribute += attribute;

            if (CheckKind(TokenKind.Attribute)) funcType.Attribute += ParseAttribute();

            if (Consume(TokenKind.Asm))
            {
                Requires(TokenKind.RightParen);

                var t = new StringBuilder(Requires(true, TokenKind.String));
                while (Consume(TokenKind.String)) t.Append(_tokens[_idx - 1].val);

                Requires(TokenKind.LeftParen);

                if (CheckKind(TokenKind.Attribute)) funcType.Attribute += ParseAttribute();

                funcType.AsmName = t.ToString();
            }

            if (Consume(TokenKind.SemiColon)) return new FuncPrototypeDeclaration(funcType, @params);
            if (Consume(TokenKind.Comma))
            {
                _result.Add(new FuncPrototypeDeclaration(funcType, @params));
                return ParseSymbol(baseType, false, attribute);
            }

            List<AstNode> block = [];
            GetBlockCode(block);

            return new FuncDeclaration(funcType, @params, block);
        }

        private IfDeclaration ParseIf()
        {
            Requires(TokenKind.If, TokenKind.RightParen);

            Expression ex = GetExpression();
            List<AstNode> block = [];

            Requires(TokenKind.LeftParen);

            if (!CheckKind(TokenKind.RightBrace))
            {
                block.Add(GetAstNode());
            }
            else GetBlockCode(block);

            if (_idx >= _tokens.Count) return new IfDeclaration(ex, block);

            var @if = new IfDeclaration(ex, block);

            while (_tokens.Count > _idx && _tokens[_idx].kind is TokenKind.ElseIf)
            {
                @if.ElseIfs ??= [];
                @if.ElseIfs.Add((ElseIfDeclaration)GetAstNode());
            }

            if (_idx >= _tokens.Count || _tokens[_idx].kind is not TokenKind.Else) return @if;
            @if.Else = new();
            _idx++;

            if (!CheckKind(TokenKind.RightBrace))
            {
                @if.Else.CodeBlock.Add(GetAstNode());
            }
            else GetBlockCode(@if.Else.CodeBlock);

            return @if;
        }

        private SwitchDeclaration ParseSwitch()
        {
            Requires(TokenKind.Switch, TokenKind.RightParen);

            Expression ex = GetExpression();
            List<AstNode> block = [];

            Requires(TokenKind.LeftParen);

            if (!CheckKind(TokenKind.RightBrace))
            {
                block.Add(GetAstNode());
            }
            else GetBlockCode(block);


            return new SwitchDeclaration(ex, block);
        }

        private AstNode ParseTypedef()
        {
            _idx++;

            var (type, isDec) = ParseType(out var attribute);

            while (!Consume(TokenKind.SemiColon))
            {
                var (baseType, name, @params) = GetTypeSpecifier(type);

                if (@params is not null || name is null) throw new ArgumentException("Unexpected function declaration");

                var attrobute1 = attribute;
                if (CheckKind(TokenKind.Attribute)) attrobute1 += ParseAttribute();

                if (!_scopes.TryAddVariable(name, NameKind.TypeDef)) throw new ArgumentException($"Cannot define {name} because variable with the same name in the same scope already exist");

                _scopes.TryAddTypedef(name, baseType, attrobute1);

                Consume(TokenKind.Comma);
            }

            if (type is StructTypeSymbol st && isDec) return new StructDeclaration(st, []);
            if (type is UnionTypeSymbol union && isDec) return new UnionDeclaration(union, []);
            if (type is EnumTypeSymbol @enum && isDec)
            {
                foreach (var (name, _) in @enum.Members) _scopes.TryAddVariable(name, NameKind.Enum);
                return new EnumDeclaration(@enum, []);
            }
            return new EmptyNode();
        }

        public bool PreprocessorExpresion(List<Token> tokens)
        {
            if (tokens.Count is 0) throw new ArgumentException("Expected not empty list");

            _tokens = tokens;
            _idx = 0;
            _scopes = new();

            _scopes.AddScope();

            Expression expression = GetExpression();

            _scopes.RemoveScope();

            if (_idx + 1 != tokens.Count || expression is not NumberExpression num) throw new ArgumentException("Expected constant expression.");

            return num.Value != 0;
        }
    }
}
