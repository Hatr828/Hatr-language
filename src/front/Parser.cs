using Best_language.src.middle;
using System.Data;
using System.Diagnostics;
using System.Linq.Expressions;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Xml.Linq;

namespace Best_language.src.front
{
    public partial class Parser
    {
        private List<Token> _tokens = [];
        public static TypeTable typeTable = new();
        private ParserScopes _scopes = new();
        private int _idx;

        public ProgramNode GetAstNodes(List<Token> tokens)
        {
            _tokens = tokens;
            _scopes = new();
            _idx = 0;

            List<AstNode> res = [];

            _scopes.AddScope();
            while (_idx < _tokens.Count)
            {
                res.Add(GetAstNode());
            }
            _scopes.RemoveScope();
#if DEBUG
            if (!_scopes.IsEmpty()) throw new ArgumentException("");
#endif

            return new(res);
        }
        private AstNode GetAstNode()
        {

            while (_idx < _tokens.Count)
            {
                switch (_tokens[_idx].kind)
                {

                    case >= TokenKind.Int and <= TokenKind.UnSigned:
                        {
                            var (type, isConst) = ParseType();
                            return ParseSymbol(type);
                        }
                    case TokenKind.Typedef:
                        {
                            return ParseTypedef();          
                        }
                    case TokenKind.Indent when _scopes.TryGetVariable(_tokens[_idx].val!, out var kind) && kind is NameKind.TypeDef:
                        {
                            _scopes.TryGetTypedef(_tokens[_idx++].val!, out var type);
                            return ParseSymbol(type);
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
                            Expression? ex, step;

                            if (Consume(TokenKind.SemiColon)) initializer = null;
                            else initializer = GetAstNode();

                            if (CheckKind(TokenKind.SemiColon)) ex = null;
                            else ex = GetExpression();

                            Requires(TokenKind.SemiColon);

                            if (CheckKind(TokenKind.LeftParen)) step = null;
                            else step = GetExpression();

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
                            return new GotoDeclaration(_tokens[_idx - 2].val!);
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
                        var tmp = GetExpression();
                        if (!CheckKind(TokenKind.LeftParen)) Requires(TokenKind.SemiColon);

                        return new ExpressionStatement(tmp);

                    default: throw new Exception("Error in Parser, unknown token: " + _tokens[_idx].kind);
                }
            }

            throw new Exception("Parser error, unknown token");
        }

        private Expression GetExpression(int priority = 0)
        {
            Expression left;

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

                        if (right is NumberExpression num) left = CombineUnary(op, num);
                        else if (right is DoubleExpression fp) left = CombineUnary(op, fp);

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
                                left = new NumberExpression((ulong)tmp, typeTable.Int32);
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
                case TokenKind.String:
                    {
                        string @string = _tokens[_idx++].val!;

                        List<Expression> expressions = [];

                        foreach (char s in @string)
                        {
                            expressions.Add(new NumberExpression((byte)s, typeTable.Char));
                        }

                        expressions.Add(new NumberExpression((byte)'\0', typeTable.Char));

                        return new ArrayExpression(expressions);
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

                        return new ArrayExpression(expressions);
                    }
                case TokenKind.Number:
                    {
                        if(Consume(TokenKind.Number, TokenKind.Dot))
                        {
                            var @double = _tokens[_idx - 2].val! + "." + _tokens[_idx].val!;
                            if (_tokens[_idx + 1].kind is TokenKind.F)
                            {
                                left = new DoubleExpression(float.Parse(@double), typeTable.Float);
                                _idx++;
                            }
                            else left = new DoubleExpression(double.Parse(@double), typeTable.Double);
                            _idx += 1;
                        }
                        else left = ParseNumber();
                        break;
                    }
                case TokenKind.Indent when _tokens[_idx + 1].kind is TokenKind.RightParen:
                    {
                        string name = _tokens[_idx++].val!;
                        _idx++;
                        List<Expression> @params = [];

                        while (!Consume(TokenKind.LeftParen))
                        {
                            @params.Add(GetExpression());
                            if (!CheckKind(TokenKind.LeftParen)) Requires(TokenKind.Comma);
                        }
                        left = new FuncExpression(name, @params);
                        break;
                    }
                case TokenKind.Indent:
                    {
                        string name = _tokens[_idx++].val!;

                        if (_scopes.TryGetEnumMember(name, out var val))
                        {
                            left = new NumberExpression(val.Item1, val.Item2);
                            break;
                        }
                        left = new VariableExpression(name);
                        break;
                    }
                case TokenKind.True:
                case TokenKind.False:
                    {
                        left = new BoolExpression(_tokens[_idx++].kind is TokenKind.True, typeTable.Bool);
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

                bool isArrow = Consume(TokenKind.Arrow);

                if (!isArrow && !Consume(TokenKind.Dot)) break;

                string name = Requires(true, TokenKind.Indent);

                left = new MemberAccessExpression(isArrow ? new UnaryExpression(Operation.Dereference, left) : left, name);
            }

            while (_idx < _tokens.Count && !(_tokens[_idx].kind is >= TokenKind.SemiColon and <= TokenKind.LeftBracket || _tokens[_idx].kind is >=TokenKind.Equals and <= TokenKind.LeftShiftEquals))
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

                var right = GetExpression(++opPriority);

                left = (left, right) switch
                {
                    (NumberExpression l, NumberExpression r) => CombineBinary(op, l, r),
                    (DoubleExpression l, NumberExpression r) => CombineBinary(op, l, r),
                    (NumberExpression l, DoubleExpression r) => CombineBinary(op, l, r),
                    (DoubleExpression l, DoubleExpression r) => CombineBinary(op, l, r),
                    _ => new BinaryExpression(left, op, right),
                };
            }

            if (priority == 0 && _idx < _tokens.Count)
            {
                if (Consume(TokenKind.Equals)) return new AssignmentExpression(left, null, GetExpression());

                if (IsOperatorEquals()) return new AssignmentExpression(left, GetOperatorEquals(), GetExpression());
            }

            return left;
        }

        private NumberExpression ParseNumber()
        {
            NumberExpression res;
            switch (_tokens[_idx + 1].kind)
            {
                case TokenKind.F: 
                    throw new ArgumentException("cannot have XF, should be: X.XF");
                case TokenKind.U:
                    res = new NumberExpression(uint.Parse(_tokens[_idx++].val!), typeTable.UInt32);
                    break;
                case TokenKind.L:
                    res = new NumberExpression(unchecked((uint)int.Parse(_tokens[_idx++].val!)), typeTable.Int32);
                    break;
                case TokenKind.UL:
                    res = new NumberExpression(uint.Parse(_tokens[_idx++].val!), typeTable.UInt32);
                    break;
                case TokenKind.LU:
                    res = new NumberExpression(uint.Parse(_tokens[_idx++].val!), typeTable.UInt32);
                    break;
                case TokenKind.LL:
                    res = new NumberExpression(unchecked((ulong)long.Parse(_tokens[_idx++].val!)), typeTable.Int64);
                    break;
                case TokenKind.LLU:
                    res = new NumberExpression(ulong.Parse(_tokens[_idx++].val!), typeTable.UInt64);
                    break;
                case TokenKind.ULL:
                    res = new NumberExpression(ulong.Parse(_tokens[_idx++].val!), typeTable.UInt64);
                    break;
                default:
                    res = new NumberExpression(unchecked((uint)int.Parse(_tokens[_idx].val!)), typeTable.Int32);
                    break;
            }
            _idx++;
            return res;
        }

        private Statement ParseSymbol(TypeSymbol type)
        {
            EnumTypeSymbol? enumType = null;
            StructDeclaration? @struct = null;
            UnionDeclaration? union = null;

            if (CheckKind(TokenKind.Indent, TokenKind.RightParen)) return ParseFunction(type);
            else if (type == typeTable.Enum && (CheckKind(TokenKind.Indent, TokenKind.RightBrace) || CheckKind(TokenKind.RightBrace)))
            {
                enumType = ParseEnum();
                type = enumType.EnumType;
            }
            else if (type == typeTable.Struct && (CheckKind(TokenKind.Indent, TokenKind.RightBrace) || CheckKind(TokenKind.RightBrace)))
            {
                @struct = ParseStruct();
                type = @struct.Type;
            }
            else if (type == typeTable.Union && (CheckKind(TokenKind.Indent, TokenKind.RightBrace) || CheckKind(TokenKind.RightBrace)))
            {
                union = ParseUnion();
                type = union.Type;
            }
            else if (CheckKind(TokenKind.Indent) && type == typeTable.Enum)
            {
                type = new EnumTypeSymbol(_tokens[_idx++].val!, null!);
            }
            else if (CheckKind(TokenKind.Indent) && type == typeTable.Struct)
            {
                type = new StructTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
            }
            else if (CheckKind(TokenKind.Indent) && type == typeTable.Union)
            {
                type = new UnionTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
            }

            var variables = ParseVariables(type);

            if (enumType is not null) return new EnumDeclaration(enumType, variables.Variables);
            else if (@struct is not null)
            {
                @struct.Variables = variables.Variables;
                return @struct;
            }
            else if (union is not null)
            {
                union.Variables = variables.Variables;
                return union;
            }

            return variables;
        }

        private VariableDeclarations ParseVariables(TypeSymbol type = null!, bool convertArray = false)
        {
            VariableDeclarations variables = new();
            bool isType = type is not null;

            while (!Consume(TokenKind.SemiColon))
            {
                if (!isType)
                {
                    if (Consume(TokenKind.LeftParen)) return variables;

                    (type, var isConst) = ParseType();

                    if (CheckKind(TokenKind.Indent) && type == typeTable.Enum)
                    {
                        type = new EnumTypeSymbol(_tokens[_idx++].val!, null!);
                    }
                    else if (CheckKind(TokenKind.Indent) && type == typeTable.Struct)
                    {
                        type = new StructTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
                    }
                    else if (CheckKind(TokenKind.Indent) && type == typeTable.Union)
                    {
                        type = new UnionTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
                    }
                }

                string name;
                TypeSymbol? subType = null;
                List<int> arrLengths = [];
                Expression? ex = null;

                while (Consume(TokenKind.Multiply))
                {
                    subType = typeTable.GetPointer(subType is not null ? subType : type!);
                }

                name = Requires(true, TokenKind.Indent);
                _scopes.TryAddVariable(name, NameKind.Variable);

                while (Consume(TokenKind.RightBracket))
                {
                    if (Consume(TokenKind.LeftBracket)) arrLengths.Add(-1);
                    else
                    {
                        NumberExpression num = (NumberExpression)GetExpression();
                        Requires(TokenKind.LeftBracket);

                        arrLengths.Add(checked((int)num.Value));
                    }
                }

                if (Consume(TokenKind.Equals)) ex = GetExpression();

                for (int i = arrLengths.Count - 1; i > -1; i--)
                {
                    if (convertArray && i == 0)
                    {
                        subType = typeTable.GetPointer(subType is not null ? subType : type!);
                        break;
                    }

                    if (i != 0 && arrLengths[i] == -1) throw new ArgumentException("Expected size of array.");
                    if (i == 0 && arrLengths[i] == -1)
                    {
                                            if (ex is null) throw new ArgumentException("Cannot declare array.");
                    if (ex is not ArrayExpression arr) throw new ArgumentException("Expected array expression.");

                        arrLengths[i] = arr.Right.Count;
                    }

                    else subType = new ArrayTypeSymbol(name, arrLengths[i], subType is not null ? subType : type!);
                }

                variables.Variables.Add(new VariableDeclaration(name, subType is not null ? subType : type!, ex));

                if (Consume(TokenKind.SemiColon)) return variables;

                if (!isType && Consume(TokenKind.LeftParen)) return variables;

                Requires(TokenKind.Comma);
            }

            return variables;
        }

        private EnumTypeSymbol ParseEnum()
        {
            EnumTypeSymbol @enum;

            if (CheckKind(TokenKind.Indent))
            {
                string enumName = _tokens[_idx++].val!;
                @enum = new(enumName, typeTable.Int32);

                _scopes.TryAddEnum(enumName, @enum);
            }
            else @enum = new(null, typeTable.Int32);

            Requires(TokenKind.RightBrace);

            ulong prevIndex = 0;
            while(!Consume(TokenKind.LeftBrace))
            {
                string name = Requires(true, TokenKind.Indent);

                if (!CheckKind(TokenKind.Equals))
                {
                    if (!CheckKind(TokenKind.LeftBrace))
                        Requires(TokenKind.Comma);

                    @enum.Members.Add(name, prevIndex);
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

                if (!_scopes.TryAddEnumMember(name, (prevIndex - 1, typeTable.Int32))) throw new ArgumentException($"EnumMember {name} already exist");

                if (!_scopes.TryAddVariable(name, NameKind.Enum)) throw new ArgumentException($"EnumMember {name} cannot be declared");
            }

            return @enum;
        }

        private StructDeclaration ParseStruct() 
        {
            string structName;

            if (CheckKind(TokenKind.Indent))
            {
                structName = _tokens[_idx++].val!;
            }
            else structName = _idx.ToString();

            Requires(TokenKind.RightBrace);

            List<FieldType> field = [];
            List<string> names = [];

            var (type, isConst) = ParseType();

            while (!Consume(TokenKind.LeftBrace))
            {
                if (CheckKind(TokenKind.Indent) && type == typeTable.Enum)
                {
                    type = new EnumTypeSymbol(_tokens[_idx++].val!, null!);
                }
                else if (CheckKind(TokenKind.Indent) && type == typeTable.Struct)
                {
                    type = new StructTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
                }
                else if (CheckKind(TokenKind.Indent) && type == typeTable.Union)
                {
                    type = new UnionTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
                }

                while (Consume(TokenKind.Multiply)) type = typeTable.GetPointer(type);

                names.Add(Requires(true, TokenKind.Indent));

                List<int> sizes = [];

                while (Consume(TokenKind.RightBracket))
                {
                    NumberExpression num = (NumberExpression)GetExpression();
                    Requires(TokenKind.LeftBracket);

                    sizes.Add((int)num.Value);
                }

                for (int i = sizes.Count - 1; i > -1; i--) type = new ArrayTypeSymbol(names[^1], sizes[i], type);

                field.Add(new(type));

                if (Consume(TokenKind.SemiColon))
                {
                    if (!CheckKind(TokenKind.LeftBrace)) (type, var isConst2) = ParseType();

                    continue;
                }
                else if (Consume(TokenKind.Comma)) continue;

                throw new ArgumentException("Unknown syntax for struct");
            }

            return new StructDeclaration(new(structName, -1, -1, field), names);
        }

        private UnionDeclaration ParseUnion()
        {
            string unionName;

            if (CheckKind(TokenKind.Indent))
            {
                unionName = _tokens[_idx++].val!;
            }
            else unionName = _idx.ToString();

            Requires(TokenKind.RightBrace);

            List<FieldType> field = [];
            List<string> names = [];

            var (type, isConst) = ParseType();

            while (!Consume(TokenKind.LeftBrace))
            {
                if (CheckKind(TokenKind.Indent) && type == typeTable.Enum)
                {
                    type = new EnumTypeSymbol(_tokens[_idx++].val!, null!);
                }
                else if (CheckKind(TokenKind.Indent) && type == typeTable.Struct)
                {
                    type = new StructTypeSymbol(_tokens[_idx++].val!, -1, 0, null!);
                }

                while (Consume(TokenKind.Multiply)) type = typeTable.GetPointer(type);

                names.Add(Requires(true, TokenKind.Indent));

                List<int> sizes = [];

                while (Consume(TokenKind.RightBracket))
                {
                    NumberExpression num = (NumberExpression)GetExpression();
                    Requires(TokenKind.LeftBracket);

                    sizes.Add((int)num.Value);
                }

                for (int i = sizes.Count - 1; i > -1; i--) type = new ArrayTypeSymbol(names[^1], sizes[i], type);

                field.Add(new(type));

                if (Consume(TokenKind.SemiColon))
                {
                    if (!CheckKind(TokenKind.LeftBrace)) (type, var isConst2) = ParseType();

                    continue;
                }
                else if (Consume(TokenKind.Comma)) continue;

                throw new ArgumentException("Unknown syntax for union");
            }

            return new UnionDeclaration(new(unionName, -1, -1, field), names);
        }

        private FuncDeclaration ParseFunction(TypeSymbol type)
        {
            if (Consume(TokenKind.Indent, TokenKind.RightParen))
            {
                string name = _tokens[_idx - 2].val!;

                VariableDeclarations? @params;

                if (Consume(TokenKind.Void, TokenKind.LeftParen)) @params = null;
                else @params = ParseVariables(convertArray: true);

                List<TypeSymbol> types = [];

                foreach (var param in @params is not null ? @params.Variables : []) types.Add(param.Type);

                List<AstNode> block = [];

                GetBlockCode(block);

                return new FuncDeclaration(new(type, types), name, @params is not null ? @params.Variables : [], block);
            }

            throw new ArgumentException("Not function, expected function");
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
            _scopes.AddScope();

            Requires(TokenKind.Switch, TokenKind.RightParen);

            Expression ex = GetExpression();
            List<CaseDeclaration> cases = [];

            Requires(TokenKind.LeftParen, TokenKind.RightBrace);

            while (_tokens.Count > _idx && _tokens[_idx].kind != TokenKind.LeftBrace)
            {
                List<AstNode> block = [];
                Expression? caseEx = null;

                if (_tokens.Count > _idx && _tokens[_idx].kind != TokenKind.Default)
                {
                    Requires(TokenKind.Case);
                    caseEx = GetExpression();
                }
                else Requires(TokenKind.Default);

                Requires(TokenKind.Colon);

                bool wasBrace = false;

                if (_tokens.Count > _idx && Consume(TokenKind.RightBrace))
                {
                    _scopes.AddScope();
                    wasBrace = true;
                }

                while (_tokens.Count > _idx && _tokens[_idx].kind is not TokenKind.Case and not TokenKind.Default and not TokenKind.LeftBrace)
                {
                    block.Add(GetAstNode()!);
                }

                if (_tokens.Count > _idx && wasBrace && Consume(TokenKind.LeftBrace)) _scopes.RemoveScope();

                if (caseEx is null) cases.Add(new(caseEx, block, true));
                else cases.Add(new(caseEx, block));
            }

            Requires(TokenKind.LeftBrace);

            _scopes.RemoveScope();

            return new SwitchDeclaration(ex, cases);
        }

        private AstNode ParseTypedef() // needs refactoring
        {
            _idx++;
            TypeSymbol type;
            bool declareEnum = false;
            StructDeclaration? structDecl = null;


            string typeName = _tokens[_idx].val!;

            if (typeName is not null)
            {
                if (!_scopes.TryGetTypedef(typeName, out type)) throw new ArgumentException($"Unknown type: {typeName}");
                _idx++;
            }
            else if (CheckKind(TokenKind.Enum, TokenKind.Indent, TokenKind.Indent))
            {
                _idx++;
                string enumName2 = _tokens[_idx++].val!;
                if (!_scopes.TryGetEnum(enumName2, out var enumType)) throw new ArgumentException($"Unknown type: {typeName}");
                type = enumType;
            }
            else if (Consume(TokenKind.Enum))
            {
                declareEnum = true;
                type = ParseEnum();
            }
            else if (Consume(TokenKind.Struct))
            {
                structDecl = ParseStruct();
                type = structDecl.Type;
            }
            else (type, var isConst) = ParseType();

            string? enumName = null;


            while (!Consume(TokenKind.SemiColon))
            {
                string name = Requires(true, TokenKind.Indent);

                if (enumName is {}) enumName = name;

                if (!_scopes.TryAddVariable(name, NameKind.TypeDef)) throw new ArgumentException($"Cannot define {name} because variable with the same name in the same scope already exist");

                if (type is TypedefTypeSymbol tmp2)
                    _scopes.TryAddTypedef(name, tmp2.ElementType);
                else
                    _scopes.TryAddTypedef(name, type);

                Consume(TokenKind.Comma);
            }

            if (declareEnum)
            {
                if (type.Name is { }) type.Name = enumName!;
                return new EnumDeclaration((EnumTypeSymbol)type, []);
            }
            else if (structDecl is not null) return structDecl;
            else return new EmptyNode();
        }
    }
}
