using Best_language.src.back.Instructions;
using Best_language.src.front;
using Best_language.src.front.Parser;
using Microsoft.Extensions.Caching.Memory;
using Attribute = Best_language.src.front.Parser.Attribute;

namespace Best_language.src.middle
{
    public partial class BoundTree
    {
        private readonly BoundScopes _scopes = new();
        private Stack<BoundSwitchDeclaration> _switches = [];
        private Dictionary<string, (int, Attribute)> _gotoLabels = [];
        private FunctionTypeSymbol _currentFunction = null!;
        private Dictionary<string, FunctionTypeSymbol> _prototypes = [];
        private Fixups _fixups = new();
        private int _labelId;
        private VariableSymbol? _lastNamedParam;

        public (BoundProgram, Fixups) BindProgram(ProgramNode mainNode)
        {
            _currentFunction = null!;
            _gotoLabels = [];
            _labelId = 0;
            _switches = [];
            _prototypes = [];
            _fixups = new();

            List<BoundStatement> statements = [];

            _scopes.AddScope();
            AddPrelude(statements);
            foreach (AstNode node in mainNode.Nodes)
            {
                statements.Add(BindStatement(node));
            }
            _scopes.RemoveScope();

            return (new BoundProgram(statements), _fixups);
        }

        private void AddPrelude(List<BoundStatement> statements)
        {
            var type = new FunctionTypeSymbol(TypeTable.Void(), "__builtin_unreachable", default, default);
            _scopes.TryAddFunction("__builtin_unreachable", type);
            statements.Add(new BoundFuncDeclaration(type, "__builtin_unreachable", [], []));
        }

        private void PreProcessAst(List<AstNode> nodes)
        {
            foreach (AstNode node in nodes)
            {
                switch (node)
                {
                    case GotoDeclaration @goto:
                        {
                            AddGotoLabel(@goto.Name, @goto.Attribute);
                            continue;
                        }
                    case IfDeclaration @if:
                        {
                            PreProcessAst(@if.CodeBlock);

                            foreach (var elseifs in @if.ElseIfs ?? []) PreProcessAst(elseifs.CodeBlock);

                            if (@if.Else is not null) PreProcessAst(@if.Else.CodeBlock);

                            continue;
                        }
                    case CodeBlockStatement block:
                        {
                            PreProcessAst(block.CodeBlock);
                            continue;
                        }
                    case FuncDeclaration func:
                        {
                            PreProcessAst(func.CodeBlock);
                            continue;
                        }
                    case SwitchDeclaration @switch:
                        {
                            PreProcessAst(@switch.CodeBlock);
                            continue;
                        }
                    case CaseDeclaration @case:
                        {
                            PreProcessAst(@case.CodeBlock);
                            continue;
                        }
                    case ForDeclaration forDeclaration:
                        {
                            PreProcessAst(forDeclaration.CodeBlock);
                            continue;
                        }
                    case WhileDeclaration whileDeclaration:
                        {
                            PreProcessAst(whileDeclaration.CodeBlock);
                            continue;
                        }
                }
            }
        }

        private string GetNameCase() => "case" + _labelId++;

        private BoundStatement BindStatement(AstNode node)
        {
            switch (node)
            {
                case AsmStatement asm:
                    {
                        List<BoundAsmBinding> bindings = [];

                        foreach (var binding in asm.Bindings)
                        {
                            var val = BindExpression(binding.Val);
                            bindings.Add(new(binding.Constraint, val, binding.FizedReg));
                        }

                        return new BoundAsmStatement(asm.Instructions, bindings, asm.Cobbers, asm.IsVolatile);
                    }
                case VariableDeclarations variables when _scopes.GetAmountOfScopes() == 1:
                    {
                        foreach (var variable in variables.Variables) BindStatement(variable);

                        return new BoundEmptyStatement();
                    }
                case VariableDeclarations variables:
                    {
                        BoundVariablesDeclaration variables2 = new();
                        foreach (var variable in variables.Variables) variables2.Variables.Add((BoundVariableDeclaration)BindStatement(variable));

                        return variables2;
                    }
                case VariableDeclaration declaration:
                    {
                        var type = ResolveType(declaration.Type);
                        var globals = _fixups.globalVariables_BoundTree;

                        var isLocal = _scopes.GetAmountOfScopes() != 1;
                        var variable = AddVariableToScope(new(declaration.Name, isLocal ? type : type.Copy()), isLocal);
                        type = variable.Type;

                        if (declaration.Initializer is not null)
                        {
                            if (type is ArrayTypeSymbol { Size: -1 } arr)
                            {
                                if (declaration.Initializer is not ArrayExpression ex) throw new ArgumentException("Expected array expression");

                                arr.Size = ex.Right.Count;
                            }

                            var initializer = BindExpression(declaration.Initializer, targetType: type);

                            if (_scopes.GetAmountOfScopes() == 1)
                            {
                                if (globals.ContainsKey(declaration.Name))
                                {
                                    if (globals[declaration.Name].Initializer is not null) throw new ArgumentException("Cannot declare two global variables with the same names with initializers");
                                    globals[declaration.Name] = new BoundVariableDeclaration(variable, BindConversion(initializer, type));
                                }
                                else globals.Add(declaration.Name, new BoundVariableDeclaration(variable, BindConversion(initializer, type)));
                                return new BoundEmptyStatement();
                            }
                            else return new BoundVariableDeclaration(variable, BindConversion(initializer, type));
                        }
                        else
                            if (_scopes.GetAmountOfScopes() == 1)
                            {
                                if (!globals.ContainsKey(declaration.Name))
                                    globals.Add(declaration.Name, new BoundVariableDeclaration(variable, null));
                                return new BoundEmptyStatement();
                            }
                            else return new BoundVariableDeclaration(variable, null);
                    }
                case EnumDeclaration @enum:
                    {
                        if (@enum.Type.Name is not null && !_scopes.TryAddEnum(@enum.Type))
                                throw new ArgumentException($"Enum with same name already exist {@enum.Type.Name}");

                        BoundVariablesDeclaration variables = new();

                        foreach (var variable in @enum.Variables)
                        {
                            var t = BindStatement(variable);
                            if (t is BoundEmptyStatement) continue;
                            variables.Variables.Add((BoundVariableDeclaration)t);
                        }

                        return variables;
                    }
                case StructDeclaration @struct:
                    {
                        ResolveType(@struct.Type, isTypeDeclaration: true);

                        BoundVariablesDeclaration variables = new();

                        return BindStatement(new VariableDeclarations(@struct.Variables));
                    }
                case UnionDeclaration union:
                    {
                        ResolveType(union.Type, isTypeDeclaration: true);

                        return BindStatement(new VariableDeclarations(union.Variables));
                    }
                case SwitchDeclaration @switch:
                    {
                        var res = new BoundSwitchDeclaration();
                        _switches.Push(res);

                        res.Expression = BindExpression(@switch.Expression);

                        if (res.Expression.Type is not IntegerTypeSymbol and not BoolTypeSymbol) throw new ArgumentException("Expected integer");

                        if (res.Expression.Type is BoolTypeSymbol || res.Expression.Type is IntegerTypeSymbol integer && (int)integer.Size < 4)
                            res.Expression = BindConversion(res.Expression, TypeTable.Int32());

                        _scopes.AddScope();

                        foreach (var statement in @switch.CodeBlock)
                            res.CodeBlock.Add(BindStatement(statement));

                        _scopes.RemoveScope();
                        _switches.Pop();

                        return res;
                    }
                case CaseDeclaration @case:
                    {
                        BoundExpression? caseEx = null;
                        BoundCaseDeclaration res;
                        var @switch = _switches.Peek();
                        var name = GetNameCase();

                        if (@case.Expression is not null) caseEx = BindExpression(@case.Expression, true);

                        if(caseEx is not null) caseEx = BindConversion(caseEx, @switch.Expression!  .Type);

                        if (caseEx is not null && caseEx.Type is not IntegerTypeSymbol and not BoolTypeSymbol) throw new ArgumentException("Expected integer");

                        res = new BoundCaseDeclaration(caseEx, name, isDefault: caseEx is null);

                        _scopes.AddScope();
                        foreach (var st in @case.CodeBlock) res.CodeBlock.Add(BindStatement(st));
                        _scopes.RemoveScope();

                        @switch.Cases.Add(res);

                        return res;
                    }
                case IfDeclaration @if:
                        return BindIf(@if);

                case ElseIfDeclaration elseIf:
                    {
                        var If = new BoundElseIfDeclaration(new BoundConversionExpression(BindExpression(elseIf.Expression), TypeTable.Int32()));
                        _scopes.AddScope();
                        foreach (var statement in elseIf.CodeBlock) If.CodeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();
                        return If;
                    }
                case WhileDeclaration @while:
                    {
                        var res = new BoundWhileDeclaration(new BoundConversionExpression(BindExpression(@while.Expression), TypeTable.Int32()), @while.IsDoWhile);
                        _scopes.AddScope();
                        foreach (var statement in @while.CodeBlock) res.CodeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();
                        return res;
                    }
                case FuncPrototypeDeclaration func:
                    {
                        ResolveType(func.Type);
                        if (_prototypes.TryGetValue(func.Type.Name, out var prev)) func.Type.Attribute += prev.Attribute;

                        _prototypes.TryAdd(func.Type.Name, func.Type);

                        if (_scopes.TryGetFunction(func.Type.Name, out var def)) def.Attribute += func.Type.Attribute;
                        return new BoundEmptyStatement();
                    }
                case FuncDeclaration func:
                    {
                        _gotoLabels = [];
                        PreProcessAst(func.CodeBlock);

                        ResolveType(func.Type);
                        if (_prototypes.TryGetValue(func.Type.Name, out var prototype)) func.Type.Attribute += prototype.Attribute;
                        _currentFunction = func.Type;

                        if (!_scopes.TryAddFunction(func.Type.Name, func.Type)) throw new ArgumentException("Function already exist"); 

                        List<BoundStatement> codeBlock = [];
                        List<BoundVariableDeclaration> @params = [];

                        _scopes.AddScope();
                        bool wasVariadic = false; 
                        foreach (var param in func.Params)
                        {
                            if (param.Initializer is not null) throw new ArgumentException("Cannot have function with default params");
                            if (wasVariadic) throw new ArgumentException("Variadic param, should be last param");
                            if (param.Name is null && param.Type is VariadicTypeSymbol)
                            {
                                wasVariadic = true;
                                continue;
                            }

                            var tmp = (BoundVariableDeclaration)BindStatement(param);
                            @params.Add(tmp);
                        }

                        _lastNamedParam = wasVariadic ? @params[^1].Variable : null;
                        func.Type.VariadicStart = wasVariadic ? @params.Count : null;

                        foreach (var statement in func.CodeBlock) codeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();


                        return new BoundFuncDeclaration(func.Type, func.Type.Name, @params, codeBlock);
                    }                             
                case ForDeclaration @for:
                    {
                        _scopes.AddScope();
                        BoundStatement? initializer = null;
                        BoundExpression? ex = null;
                        List<BoundExpression>? step = @for.Step is null ? null : [];

                        if (@for.Initializer is not null) initializer = BindStatement(@for.Initializer);
                        foreach (var s in @for.Step ?? []) step!.Add(BindExpression(s));
                        if (@for.Expression is not null) 
                            ex = new  BoundConversionExpression(BindExpression(@for.Expression), TypeTable.Int32());

                        BoundForDeclaration res = new(initializer, ex, step);

                        foreach (var statement in @for.CodeBlock) res.Statements.Add(BindStatement(statement));

                        _scopes.RemoveScope();
                        return res;
                    }
                case CodeBlockStatement code:
                    {
                        List<BoundStatement> codeBlock = [];

                        _scopes.AddScope();
                        foreach (var statement in code.CodeBlock) codeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();

                        return new BoundCodeBlockStatement(codeBlock);
                    }
                case GotoDeclaration @goto:
                    {
                        if (_gotoLabels.TryGetValue(@goto.Name, out var tmp))
                            return new BoundGotoDeclaration(tmp.Item1, @goto.Attribute);
                        throw new ArgumentException("Some odd Error in BoundTree");
                    }
                case GotoStatement @goto:
                    {
                        if (_gotoLabels.TryGetValue(@goto.To, out var tmp))
                        {
                            AttributeDiagnostic(tmp.Item2);
                            return new BoundGotoStatement(tmp.Item1);
                        }
                        throw new ArgumentException($"@goto label: {@goto.To} not found");
                    }
                case ReturnStatement st:
                    {
                        if (st.Expression is null)
                            return new BoundReturnStatement();

                        var val = BindExpression(st.Expression, targetType: _currentFunction.ReturnType);
                        return new BoundReturnStatement(BindConversion(val, _currentFunction.ReturnType));
                    }
                case BreakStatement:
                    {
                        return new BoundBreakStatement();
                    }
                case ContinueStatement:
                    {
                        return new BoundContinueStatement();
                    }
                case UnaryExpression unary:
                    {
                        return new BoundExpressionsStatement([BindExpression(unary)]);
                    }
                case ExpressionStatements expressionStatement: 
                    {
                        List<BoundExpression> exs = [];

                        foreach (var ex in expressionStatement.Right) exs.Add(BindExpression(ex));

                        return new BoundExpressionsStatement(exs);
                    }
                case EmptyNode:
                    return new BoundEmptyStatement();
            }
            throw new ArgumentException($"Failed to bind a statement: {node}");
        }

        private BoundExpression BindExpression(Expression expression, bool constantOnly = false, TypeSymbol? targetType = null)
        {
            switch (expression)
            {
                case NumberExpression number:
                    return new BoundNumberExpression(number.Value, number.Type);
                case DoubleExpression @double:
                    return new BoundDoubleExpression(@double.Type, @double.Value);
                case SizeofExpression @sizeof:
                    {
                        var right = BindExpression(@sizeof.Right);
                        return new BoundNumberExpression((ulong)TypeTable.GetTypeSize(right.Type), TypeTable.Int32());
                    }
                case SizeofTypeExpression @sizeof:
                    {
                        var type = ResolveType(@sizeof.Type);
                        return new BoundNumberExpression((ulong)TypeTable.GetTypeSize(type), TypeTable.Int32());
                    }
                case CastExpression cast:
                    {
                        var type = ResolveType(cast.ConversionType);

                        if (type is VoidTypeSymbol) return BindExpression(cast.Right);

                        return BindConversion(BindExpression(cast.Right), type);
                    }
                case MemberAccessExpression member:
                    {
                        if (constantOnly) throw new ArgumentException("Expected constants only");

                        var target = BindExpression(member.Target);

                        if (target.Type is ArrayTypeSymbol arr)
                        {
                            target = new BoundArrayAccessExpression(target, new BoundNumberExpression(0, TypeTable.Int32()), arr.Type);
                        }

                        if (target.Type is StructTypeSymbol structType)
                        {
                            if (!TryGetStructField(structType.Name, member.Name, out var field)) throw new ArgumentException("Unknown member or struct");

                            return new BoundMemberAccessExpression(target, new(field.Name, field.Type, field.Offset));
                        }
                        else if (target.Type is UnionTypeSymbol unionType)
                        {
                            if (!TryGetUnionField(unionType.Name, member.Name, out var field)) throw new ArgumentException("Unknown member or union");

                            return new BoundMemberAccessExpression(target, new(field.Name, field.Type, field.Offset));
                        }
                        throw new ArgumentException("Expected struct or union");
                    }
                case ArrayAccessExpression member:
                    {
                        if (constantOnly) throw new ArgumentException("Expected constants only");

                        var idx = BindExpression(member.Idx);

                        var target = BindExpression(member.Target);

                        if (idx.Type is not IntegerTypeSymbol) throw new ArgumentException("Expected integer");

                        if (target.Type is ArrayTypeSymbol tmp)
                            return new BoundArrayAccessExpression(target, idx, tmp.Type);

                        else if (target.Type is PointerTypeSymbol pt)
                            return new BoundArrayAccessExpression(target, idx, pt.ElementType);

                        else throw new ArgumentException("Expected array or pointer");
                    }
                case VaArgExpression vaArg:
                    {
                        if (constantOnly) throw new ArgumentException("Expected constants only");

                        var ap = BindExpression(vaArg.List);
                        var type = ResolveType(vaArg.ArgType);

                        if (ap.Type != TypeTable.GetPointer(TypeTable.Char()) || !CanAssign(ap)) throw new ArgumentException("invalid first param in va_arg");

                        return new BoundVaArgExpression(ap, type);
                    }
                case FuncExpression { Target: VariableExpression { Name: "__builtin_va_end" } } func:
                    {
                        if (constantOnly || func.Params.Count != 1) throw new ArgumentException("va_end expects va_list arg");

                        var ap = BindExpression(func.Params[0]);

                        if (ap.Type != TypeTable.GetPointer(TypeTable.Char()) || !CanAssign(ap)) throw new ArgumentException("invalid first param in va_end");

                        return new BoundVaEndExpression(ap);
                    }
                case FuncExpression { Target: VariableExpression { Name: "__builtin_va_start"} } func:
                    {
                        if (constantOnly || _lastNamedParam is null || func.Params.Count is not (2 or 1)) throw new ArgumentException("va_start requires two arguments");

                        var ap = BindExpression(func.Params[0]);

                        if (ap.Type != TypeTable.GetPointer(TypeTable.Char()) || !CanAssign(ap)) throw new ArgumentException("invalid first param in va_start");

                        if (func.Params.Count == 2 && (func.Params[1] is not VariableExpression ex || !_scopes.TryGetVariable(ex.Name, out var param) || !ReferenceEquals(param, _lastNamedParam)))
                            throw new ArgumentException("va_start requires last named param");

                        int fixedCount = _currentFunction.ParamsTypes.FindIndex(t => t is VariadicTypeSymbol);
                        return new BoundVaStartExpression(ap, fixedCount);
                    }
                case FuncExpression { Target: VariableExpression { Name: "__builtin_va_copy" } } func:
                    {
                        if (constantOnly || _lastNamedParam is null || func.Params.Count != 2) throw new ArgumentException("va_copy requires two arguments");

                        var des = BindExpression(func.Params[0]);
                        var source = BindExpression(func.Params[1]);

                        if (des.Type != TypeTable.GetPointer(TypeTable.Char()) || !CanAssign(des)) throw new ArgumentException("invalid first param in va_copy");

                        return new BoundVaCopyExpression(des, source);
                    }
                case FuncExpression func:
                    {
                        if (constantOnly) throw new ArgumentException("Expected constants only");

                        var target = BindExpression(func.Target);

                        var type = target.Type switch
                        {
                            FunctionTypeSymbol t => t,
                            PointerTypeSymbol { ElementType: FunctionTypeSymbol t } => t,
                            _ => throw new ArgumentException("Unknown function or variable")
                        };

                        List<BoundExpression> @params = [];
                        int variadicIndex = type.ParamsTypes.FindIndex(x => x is VariadicTypeSymbol);
                        int fixedCount = variadicIndex >= 0 ? variadicIndex : type.ParamsTypes.Count;

                        if (variadicIndex >= 0 && variadicIndex != type.ParamsTypes.Count - 1) throw new ArgumentException("Variadic should be last");

                        for (int i = 0; i < func.Params.Count; i++)
                        {
                            TypeSymbol? paramType = i < fixedCount ? type.ParamsTypes[i] : null;
                            var ex = BindExpression(func.Params[i], targetType: paramType);

                            if (ex.Type is ArrayTypeSymbol st)
                            {
                                ex = new BoundUnaryExpression(TypeTable.GetPointer(st.Type), Operation.ReferenceOf, ex);
                            }

                            if (paramType is not null) ex = BindConversion(ex, paramType);
                            else if (ex.Type is FloatTypeSymbol { Size: TypeSize.dword }) ex = BindConversion(ex, TypeTable.Double());
                            else if (ex.Type is BoolTypeSymbol || ex.Type is IntegerTypeSymbol integer && (int)integer.Size < 4) ex = BindConversion(ex, TypeTable.Int32());

                            @params.Add(ex);
                        }

                        AttributeDiagnostic(type.Attribute);
                        return new BoundFuncExpression(target, @params, type, variadicIndex != -1);
                    }
                case VariableExpression variable:
                    {
                        if (constantOnly) throw new ArgumentException("Expected constants only");

                        if (_scopes.TryGetVariable(variable.Name, out var variableSymbol))
                        {
                            AttributeDiagnostic(variableSymbol.Type.Attribute);
                            return new BoundVariableExpression(variableSymbol);
                        }
                        else if (_scopes.TryGetFunction(variable.Name, out var type))
                        {
                            AttributeDiagnostic(type.Attribute);
                            return new BoundFunctionExpression(type);
                        }
                        else if (Fixups.dlls.ContainsKey(variable.Name) && _prototypes.TryGetValue(variable.Name, out var type2))
                        {
                            _fixups.imports.Add(variable.Name);
                            return new BoundFunctionExpression(type2, true);
                        }
                        else if (_prototypes.TryGetValue(variable.Name, out var prototype))
                        {
                            AttributeDiagnostic(prototype.Attribute);

                            bool isImport = Fixups.dlls.ContainsKey(prototype.LinkName);
                            if (isImport) _fixups.imports.Add(prototype.LinkName);

                            return new BoundFunctionExpression(prototype, isImport);
                        }

                        throw new ArgumentException("Unknown function or variable");
                    }
                case AssignmentExpression assignment:
                    {
                        BoundExpression left = BindExpression(assignment.Left);

                        if (!CanAssign(left)) throw new ArgumentException($"Cannot assign to {left}");

                        if (assignment.Op is Operation op)
                        {
                            var binaryOp = op + (Operation.Plus - Operation.PlusEquals);
                            var r = BindExpression(assignment.Right);

                            if (left.Type is ArrayTypeSymbol || r.Type is PointerTypeSymbol or ArrayTypeSymbol) throw new ArgumentException("Invalid operands for compound assignment");

                            var l = left.Type is BoolTypeSymbol ? BindConversion(left, TypeTable.Int32()) : left;
                            if (r.Type is BoolTypeSymbol) r = BindConversion(r, TypeTable.Int32());

                            var key = (binaryOp, l.Type.GetType(), r.Type.GetType());
                            if (!_binaryRules.TryGetValue(key, out var rule)) throw new ArgumentException("Invalid operands");

                            var operation = BindByRule(rule, binaryOp, l, r);
                            return new BoundAssignmentExpression(left, operation.Right, binaryOp, operation.Type);
                        }

                        BoundExpression right = BindExpression(assignment.Right, targetType: left.Type);

                        if (right.Type != left.Type) right = new BoundConversionExpression(right, left.Type);

                        return new BoundAssignmentExpression(left, right);
                    }
                case ArrayExpression arr:
                    {
                        List<BoundExpression> expressions = [];

                        int InitCount = arr.Right.Count;

                        bool isString = false;
                        if (arr.IsString is { } && targetType is not ArrayTypeSymbol)
                        {
                            isString = true;
                            targetType = new ArrayTypeSymbol(arr.Right.Count, arr.IsString, default, default);
                        }

                        if (targetType is null) throw new ArgumentException("Expected type to be not null.");

                        int count = targetType switch
                        {
                            ArrayTypeSymbol arrT => arrT.Size,
                            PointerTypeSymbol pointer => arr.Right.Count,
                            StructTypeSymbol st => st.Fields.Count,
                            UnionTypeSymbol union => union.Fields.Count,
                            _ => throw new ArgumentException("Expected @union or array type.")
                        };

                        for (int i = arr.Right.Count - 1; i > -1; i--)
                        {
                            TypeSymbol type = targetType switch
                            {
                                ArrayTypeSymbol arrT => arrT.Type,
                                PointerTypeSymbol pointer => pointer.ElementType,
                                StructTypeSymbol st => st.Fields[i].Type,
                                UnionTypeSymbol union => union.Fields[i].Type,
                                _ => throw new ArgumentException("Expected @union or array type.")
                            };
                            var val = BindExpression(arr.Right[i], targetType: type);
                            expressions.Add(BindConversion(val, type));
                        }
                        return new BoundArrExpression(expressions, targetType, count, isString);
                    } 
                case BoolExpression ex:
                    {
                        return new BoundBoolExpression(ex.Value, ex.Type);
                    }
                case TernaryExpression ternary:
                    {
                        var ex = BindExpression(ternary.Expression);
                        var left = BindExpression(ternary.Left);
                        var right = BindExpression(ternary.Right);

                        if (left.Type is ArrayTypeSymbol || right.Type is ArrayTypeSymbol)
                        {
                            left = left.Type is not ArrayTypeSymbol arr1 ? left : BindConversion(left, TypeTable.GetPointer(arr1.Type));
                            right = right.Type is not ArrayTypeSymbol arr2 ? right : BindConversion(right, TypeTable.GetPointer(arr2.Type));
                        }

                        TypeSymbol type = (left.Type, right.Type) switch
                        {
                            (PointerTypeSymbol pointer, IntegerTypeSymbol) => pointer,
                            (IntegerTypeSymbol, PointerTypeSymbol pointer) => pointer,
                            (PointerTypeSymbol { ElementType: VoidTypeSymbol } pointer, PointerTypeSymbol { ElementType: not FunctionTypeSymbol }) => pointer,
                            (PointerTypeSymbol { ElementType: not FunctionTypeSymbol }, PointerTypeSymbol { ElementType: VoidTypeSymbol } pointer) => pointer,

                            (PointerTypeSymbol or StructTypeSymbol or UnionTypeSymbol or VoidTypeSymbol, _) when left.Type == right.Type => left.Type,
                            (IntegerTypeSymbol or BoolTypeSymbol or FloatTypeSymbol, IntegerTypeSymbol or BoolTypeSymbol or FloatTypeSymbol) => GetCommonArithmeticType(left.Type, right.Type),

                            _ => throw new ArgumentException("Incompatible operands in ?:")
                        };

                        left = BindConversion(left, type);
                        right = BindConversion(right, type);

                        return new BoundTernaryExpression(ex, left, right);
                    }
                case BinaryExpression binary:
                    {
                        return BindBinaryExpression(binary);
                    }
                case UnaryExpression unary:
                    {
                         return BindUnaryExpression(unary);
                    }
            }
            throw new ArgumentException($"Failed to BindExpression: {expression}");
        }

        private BoundIfDeclaration BindIf(IfDeclaration @if)
        {
            var If = new BoundIfDeclaration(new BoundConversionExpression(BindExpression(@if.Expression), TypeTable.Int32()));

            _scopes.AddScope();

            foreach (var statement in @if.CodeBlock) If.Statements.Add(BindStatement(statement));

            _scopes.RemoveScope();

            if (@if.ElseIfs is not null)
            {
                If.ElseIfs ??= [];
                foreach (var elseIf in @if.ElseIfs) If.ElseIfs.Add((BoundElseIfDeclaration)BindStatement(elseIf));
            }
            if (@if.Else is not null)
            {
                _scopes.AddScope();
                If.Else ??= new();
                foreach (var statement in @if.Else.CodeBlock) If.Else.CodeBlock.Add(BindStatement(statement));
                _scopes.RemoveScope();
            }

            return If;
        }
    }
}
