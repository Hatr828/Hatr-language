using Best_language.src.front;
using System.Diagnostics.Metrics;
using System.Xml.Linq;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Best_language.src.middle
{
    public partial class BoundTree
    {
        private readonly BoundScopes _scopes = new();
        private readonly Dictionary<string, int> _gotoLabels = [];
        private TypeTable _typeTable = null!;
        private int _labelId;

        public BoundProgram BindProgram(ProgramNode mainNode, TypeTable typeTable)
        {
            _typeTable = typeTable;

            PreProcessAst(mainNode.Nodes);

            List<BoundStatement> statements = [];

            _scopes.AddScope();
            foreach (AstNode node in mainNode.Nodes)
            {
                statements.Add(BindStatement(node));
            }
            _scopes.RemoveScope();

            return new BoundProgram(statements);
        }
        private void PreProcessAst(List<AstNode> nodes)
        {
            foreach (AstNode node in nodes)
            {
                switch (node)
                {
                    case GotoDeclaration @goto:
                        {
                            AddGotoLabel(@goto.Name);
                            continue;
                        }
                    case IfDeclaration @if:
                        {
                            PreProcessAst(@if.CodeBlock);

                            foreach (var elseifs in @if.ElseIfs ?? []) PreProcessAst(elseifs.CodeBlock);

                            if (@if.Else is not null) PreProcessAst(@if.Else.CodeBlock);

                            continue;
                        }
                    case FuncDeclaration func:
                        {
                            PreProcessAst(func.CodeBlock);

                            if (!_scopes.TryAddFunction(func.Name, func.Type)) throw new ArgumentException("Function already exist");

                            continue;
                        }
                    case SwitchDeclaration @switch:
                        {
                            foreach (var @case in @switch.Cases ?? []) PreProcessAst(@case.Statements);
                            continue;
                        }
                    case ForDeclaration forDeclaration:
                        {
                            PreProcessAst(forDeclaration.CodeBlock);
                            continue;
                        }
                    case CodeBlockStatement block:
                        {
                            PreProcessAst(block.CodeBlock);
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

        private BoundStatement BindStatement(AstNode node)
        {
            switch (node)
            {
                case VariableDeclarations variables when _scopes.GetAmountOfScopes() == 1:
                    {
                        BoundGlobalVariablesDeclaration variables2 = new();
                        foreach (var variable in variables.Variables) variables2.Variables.Add((BoundGlobalVariableDeclaration)BindStatement(variable));

                        return variables2;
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

                        var variable = new VariableSymbol(declaration.Name, type);
                        AddVariableToScope(variable);

                        if (declaration.Initializer is not null)
                        {
                            var initializer = BindExpression(declaration.Initializer, targetType: type);
                            if (_scopes.GetAmountOfScopes() == 1)
                                return new BoundGlobalVariableDeclaration(variable, BindConversion(initializer, type));
                            else return new BoundVariableDeclaration(variable, BindConversion(initializer, type));
                        }
                        else
                            if (_scopes.GetAmountOfScopes() == 1) return new BoundGlobalVariableDeclaration(variable, null);
                            else return new BoundVariableDeclaration(variable, null);
                    }
                case EnumDeclaration @enum:
                    {
                        foreach (var dict in @enum.Type.Members)
                            if (!_scopes.TryAddEnum(dict.Key, dict.Value, @enum.Type.EnumType)) throw new ArgumentException($"Variable/Function/etc exist with same name as {dict.Key}"); 

                        if (@enum.Type.Name is not null && !_scopes.TryAddEnum(@enum.Type))
                                throw new ArgumentException($"Enum with same name already exist {@enum.Type.Name}");

                        BoundVariablesDeclaration variables = new();

                        foreach (var variable in @enum.Variables) variables.Variables.Add((BoundVariableDeclaration)BindStatement(variable));

                        return variables;
                    }
                case StructDeclaration @struct:
                    {
                        if (!_scopes.TryAddStruct(@struct.Type, @struct.Names))
                            throw new ArgumentException($"Struct with same name already exist {@struct.Type.Name}");

                        foreach (var item in @struct.Type.Fields) item.Type = ResolveType(item.Type);

                        StructTypeSymbol structType = new(@struct.Type.Name, GetSizeForStruct(@struct.Type.Fields, out var alignment), alignment, @struct.Type.Fields);

                        _scopes.UpdateStruct(structType, @struct.Names);

                        BoundVariablesDeclaration variables = new();

                        foreach (var variable in @struct.Variables ?? []) variables.Variables.Add((BoundVariableDeclaration)BindStatement(variable));

                        return variables;
                    }
                case UnionDeclaration union:
                    {
                        if (!_scopes.TryAddUnion(union.Type, union.Names))
                            throw new ArgumentException($"Union with same name already exist {union.Type.Name}");

                        foreach (var item in union.Type.Fields) item.Type = ResolveType(item.Type);

                        UnionTypeSymbol unionType = new(union.Type.Name, GetSizeForUnion(union.Type.Fields, out var alignment), alignment, union.Type.Fields);

                        _scopes.UpdateUnion(unionType, union.Names);

                        BoundVariablesDeclaration variables = new();

                        foreach (var variable in union.Variables ?? []) variables.Variables.Add((BoundVariableDeclaration)BindStatement(variable));

                        return variables;
                    }
                case SwitchDeclaration @switch:
                    {
                        var res = new BoundSwitchDeclaration();

                        var switchEx = BindExpression(@switch.Expression);
                        if (switchEx.Type is not IntegerTypeSymbol and not BoolTypeSymbol) throw new ArgumentException("Expected integer");

                        foreach (var @case in @switch.Cases)
                        {
                            BoundExpression? caseEx = null;

                            if (@case.Expression is not null)
                                caseEx = BindExpression(@case.Expression, true);

                            if (caseEx is not null && caseEx.Type is not IntegerTypeSymbol and not BoolTypeSymbol) throw new ArgumentException("Expected integer");

                            if (caseEx is not null)
                            {
                                var ex = new BoundBinaryExpression(_typeTable.Int32, Operation.EqualsEquals, switchEx, caseEx);
                                res.Cases.Add(new(ex, false));
                            }
                            else res.Cases.Add(new(null, true));

                            _scopes.AddScope();
                            foreach (var statement in @case.Statements) res.Cases[^1].CodeBlock.Add(BindStatement(statement));
                            _scopes.RemoveScope();
                        }
                        return res;
                    }

                case IfDeclaration @if:
                        return BindIf(@if);

                case ElseIfDeclaration elseIf:
                    {
                        var If = new BoundElseIfDeclaration(new 
                            BoundConversionExpression(BindExpression(elseIf.Expression), _typeTable.Int32));
                        _scopes.AddScope();
                        foreach (var statement in elseIf.CodeBlock) If.CodeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();
                        return If;
                    }
                case WhileDeclaration @while:
                    {
                        var res = new BoundWhileDeclaration(new 
                            BoundConversionExpression(BindExpression(@while.Expression), _typeTable.Int32));
                        _scopes.AddScope();
                        foreach (var statement in @while.CodeBlock) res.CodeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();
                        return res;
                    }
                case FuncDeclaration func:
                    {
                        List<BoundStatement> codeBlock = [];
                        List<BoundVariableDeclaration> @params = [];

                        _scopes.AddScope();
                        foreach (var param in func.Params)
                        {
                            if (param.Initializer is not null) throw new ArgumentException("Cannot have function with default params");
                            var tmp = (BoundVariableDeclaration)BindStatement(param);
                            @params.Add(tmp);
                        }

                        foreach (var statement in func.CodeBlock) codeBlock.Add(BindStatement(statement));
                        _scopes.RemoveScope();

                        _scopes.TryGetFunction(func.Name, out var type);

                        return new BoundFuncDeclaration(type, func.Name, @params, codeBlock);
                    }                             
                case ForDeclaration @for:
                    {
                        _scopes.AddScope();
                        BoundStatement? initializer = null;
                        BoundExpression? ex = null, step = null;

                        if (@for.Initializer is not null) initializer = BindStatement(@for.Initializer);
                        if (@for.Step is not null) step = BindExpression(@for.Step);
                        if (@for.Expression is not null) 
                            ex = new  BoundConversionExpression(BindExpression(@for.Expression), _typeTable.Int32);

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
                        if (_gotoLabels.TryGetValue(@goto.Name, out int id))
                            return new BoundGotoDeclaration(id);
                        throw new ArgumentException("Some odd Error in BoundTree");
                    }
                case GotoStatement @goto:
                    {
                        if (_gotoLabels.TryGetValue(@goto.To, out int id))
                            return new BoundGotoStatement(id);
                        throw new ArgumentException($"@goto label: {@goto.To} not found");
                    }
                case ReturnStatement st:
                    {
                        if (st.Expression is not null)
                            return new BoundReturnStatement(BindExpression(st.Expression));
                        else
                            return new BoundReturnStatement();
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
                        return new BoundExpressionStatement(BindExpression(unary));
                    }
                case ExpressionStatement ex: 
                    {
                        return new BoundExpressionStatement(BindExpression(ex.Right));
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
                    return new BoundNumberExpression(number.Type, number.Value);
                case DoubleExpression @double:
                    return new BoundDoubleExpression(@double.Type, @double.Value);
                case SizeofExpression @sizeof:
                    {
                        var right = BindExpression(@sizeof.Right);
                        return new BoundNumberExpression(_typeTable.Int32, (ulong)TypeTable.GetTypeSize(right.Type));
                    }
                case SizeofTypeExpression @sizeof:
                    {
                        var type = ResolveType(@sizeof.Type);
                        return new BoundNumberExpression(_typeTable.Int32, (ulong)TypeTable.GetTypeSize(type));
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

                        if (target.Type is StructTypeSymbol structType)
                        {

                            if (!TryGetOffsetAndTypeStruct(structType.Name, member.Name, out var offset, out var type)) throw new ArgumentException("Unknown member or struct");

                            return new BoundMemberAccessExpression(target, new(member.Name, type, offset));
                        }
                        else if (target.Type is UnionTypeSymbol unionType)
                        {
                            if (!TryGetOffsetAndTypeUnion(unionType.Name, member.Name, out var type)) throw new ArgumentException("Unknown member or union");

                            return new BoundMemberAccessExpression(target, new(member.Name, type, 0));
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
                case FuncExpression func:
                    {
                        if (constantOnly) throw new ArgumentException("Expected constants only");
                        if (!_scopes.TryGetFunction(func.Name, out var type)) throw new ArgumentException("Unknown function");

                        List<BoundExpression> @params = [];

                        foreach (var param in func.Params)
                        {
                            var ex = BindExpression(param);
                            if (ex.Type is ArrayTypeSymbol st)
                            {
                                if (ex is not BoundVariableExpression variable) throw new ArgumentException("Expected declaration");
                                ex = new BoundUnaryExpression(_typeTable.GetPointer(st.Type), Operation.ReferenceOf, ex);
                            }
                            @params.Add(ex);
                        }

                        return new BoundFuncExpression(func.Name, @params, type);
                    }
                case VariableExpression variable:
                    {
                        if (_scopes.TryGetEnumValue(variable.Name, out var val)) return new BoundNumberExpression(val.Item2, val.Item1);
                        if (constantOnly) throw new ArgumentException("Expected constants only");

                        GetVariable(variable.Name, out var variableSymbol);
                        return new BoundVariableExpression(variableSymbol);
                    }
                case AssignmentExpression assignment:
                    {
                        BoundExpression left = BindExpression(assignment.Left);

                        if (!CanAssign(left)) throw new ArgumentException($"Cannot assign to {left}");

                        if (assignment.Op is Operation op)
                        {
                            return new BoundAssignmentExpression(left, BindExpression(assignment.Right), GetOperationFromCompoundOperation(op));
                        }

                        BoundExpression right = BindExpression(assignment.Right, targetType: left.Type);

                        if (right.Type != left.Type) right = new BoundConversionExpression(right, left.Type);

                        return new BoundAssignmentExpression(left, right);
                    }
                case ArrayExpression arr:
                    {
                        List<BoundExpression> expressions = [];

                        if (targetType is null) throw new ArgumentException("Expected type to be not null.");

                        int count = targetType switch
                        {
                            ArrayTypeSymbol arrT => arrT.Size,
                            PointerTypeSymbol pointer => arr.Right.Count,
                            StructTypeSymbol st => st.Size,
                            _ => throw new ArgumentException("Expected @union or array type.")
                        };

                        for (int i = count - 1; i > -1; i--)
                        {
                            TypeSymbol type = targetType switch
                            {
                                ArrayTypeSymbol arrT => arrT.Type,
                                PointerTypeSymbol pointer => pointer.ElementType,
                                StructTypeSymbol st => st.Fields[i],
                                _ => throw new ArgumentException("Expected @union or array type.")
                            };
                            if (arr.Right.Count > i)
                                expressions.Add(BindConversion(BindExpression(arr.Right[i]), type));
                            else
                                expressions.Add(BindConversion(BindExpression(new NumberExpression(0, _typeTable.Int32)), type));
                        }
                        return new BoundArrExpression(expressions, targetType);
                    } 
                case BoolExpression ex:
                    {
                        return new BoundBoolExpression(ex.Value, ex.Type);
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
            var If = new BoundIfDeclaration(new BoundConversionExpression(BindExpression(@if.Expression), _typeTable.Int32));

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
