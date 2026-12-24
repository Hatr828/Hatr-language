using Best_language.src.front;
using Best_language.src.front.Parser;
using Microsoft.Extensions.FileProviders;
using System.Diagnostics;
using System.Net;
using System.Numerics;

namespace Best_language.src.middle
{
    public partial class IrLowering
    {
        public int nextId { get; private set; }
        private int _nextLebelId;
        private IrProgram _currentProgram = new();
        private IrFunc _currentFunc = null!;
        private IrBlock _currentBlock = null!;

        private readonly Dictionary<VariableSymbol, IrValue> _variables = [];

        private readonly Stack<string> _breaks = [];
        private readonly Stack<string> _continues = [];

        private Fixups _fixups = new();

        private IrValue NewIrValue(TypeSymbol type) => new(nextId++, type);
        private string NewLabelName(string name) => $"{name}_{_nextLebelId++}";

        public IrProgram Lower(BoundProgram mainNode, Fixups fixup)
        {
            _fixups = fixup;

            foreach (var (_, global) in  _fixups.globalVariables_BoundTree) LowerGlobal(global);

            foreach (var st in mainNode.Statements) LowerNode(st);

            return _currentProgram;
        }

        public void LowerGlobal(BoundVariableDeclaration variable)
        {
            var name = variable.Variable.Name;
            var type = variable.Variable.Type;
            var data = new byte[TypeTable.GetTypeSize(type)];
            var global = new IrGlobal(name, type, data);

            _fixups.globalVariables.Add(name, global);

            WriteGlobalInitializer(variable.Initializer, type, data, 0, global);
           
            return;
        }

        public void LowerNode(BoundStatement node)
        {
            if (_currentBlock is { Terminator: not null } && node is not (BoundCaseDeclaration or BoundGotoDeclaration or BoundFuncDeclaration or BoundEmptyStatement))
                _currentBlock = NewBlock("unreachable");

            switch (node)
            {
                case BoundAsmStatement asm:
                    LowerAsm(asm);
                    return;
                case BoundVariablesDeclaration variables:
                    foreach (var variable in variables.Variables) LowerNode(variable);
                    return;
                case BoundVariableDeclaration variable:
                    {
                        var type = variable.Variable.Type;
                        var slot = NewIrValue(type);

                        _currentFunc.Blocks[0].Instructions.Add(new IrDeclaration(slot, BoundTree.GetTypeAlignment(type)));

                        _variables.Add(variable.Variable, slot);

                        if (variable.Initializer is not null)
                        {
                            var address = NewIrValue(TypeTable.GetPointer(type));
                            Emit(new IrUnary(Operation.ReferenceOf, slot, address));

                            LowerLocalInitializer(address, 0, type, variable.Initializer);
                        }

                        return;
                    }
                case BoundCodeBlockStatement block:
                    {
                        LowerStatments(block.CodeBlock);
                        return;
                    }
                case BoundWhileDeclaration @while:
                    LowerWhile(@while);
                    return;

                case BoundForDeclaration @for:
                    LowerFor(@for);
                    return;

                case BoundIfDeclaration @if:
                    LowerIf(@if);
                    return;

                case BoundFuncDeclaration func:
                    LowerFunc(func);
                    return;

                case BoundSwitchDeclaration @switch:
                    {
                        var ex = @switch.Expression ?? throw new InvalidOperationException("Missing switch expression");
                        var selector = LowerExpression(ex);

                        var endBlock = NewBlock("switch_end");
                        string noMatch = endBlock.Label;

                        foreach (var @case in @switch.Cases)
                        {
                            if (@case.Expression is null)
                            {
                                noMatch = @case.Name;
                                continue;
                            }

                            var caseVal = LowerExpression(@case.Expression);
                            var matches = NewIrValue(TypeTable.Int32());
                            Emit(new IrBinary(Operation.EqualsEquals, selector, caseVal, matches));

                            var nextTest = NewBlock("switch_test");
                            _currentBlock.Terminator = new IrBranch(matches, @case.Name, nextTest.Label);

                            _currentBlock = nextTest;
                        }

                        _currentBlock.Terminator = new IrJump(noMatch);
                        _breaks.Push(endBlock.Label);
                        LowerStatments(@switch.CodeBlock);
                        _breaks.Pop();

                        _currentBlock.Terminator ??= new IrJump(endBlock.Label);
                        _currentBlock = endBlock;
                        return;
                    }
                case BoundCaseDeclaration @case:
                    {
                        var caseBlock = new IrBlock(@case.Name);
                        _currentFunc.Blocks.Add(caseBlock);

                        _currentBlock.Terminator ??= new IrJump(@case.Name);
                        _currentBlock = caseBlock;

                        LowerStatments(@case.CodeBlock);
                        return;
                    }
                case BoundBreakStatement:
                    _currentBlock.Terminator = new IrJump(_breaks.Peek());
                    return;
                case BoundContinueStatement:
                    _currentBlock.Terminator = new IrJump(_continues.Peek());
                    return;
                case BoundReturnStatement rt:
                    {
                        IrValue? res = rt.Expression is null ? null : LowerExpression(rt.Expression);
                        _currentBlock.Terminator = new IrRet(res);
                        return;
                    }
                case BoundGotoDeclaration @goto:
                    var target = new IrBlock("user_" + @goto.Id);
                    _currentFunc.Blocks.Add(target);

                    _currentBlock.Terminator ??= new IrJump("user_" + @goto.Id);
                    _currentBlock = target;
                    return;
                case BoundGotoStatement @goto:
                    _currentBlock.Terminator = new IrJump("user_" + @goto.ToId);
                    return;
                case BoundExpressionsStatement exs:
                    {
                        foreach (var ex in exs.Expressions) LowerExpression(ex);
                        return;
                    }
                case BoundEmptyStatement:
                    return;
            }
            throw new Exception("Cannot lower: " + node.GetType());
        }

        private IrValue LowerExpression(BoundExpression expression)
        {
            switch (expression)
            {
                case BoundNumberExpression num: return EmitConstant(num.Value, num.Type);
                case BoundDoubleExpression num: return EmitConstant(num.Value, num.Type);
                case BoundBoolExpression ex: return EmitConstant((ulong)(ex.Value ? 1 : 0), ex.Type);
                case BoundVariableExpression variable when variable.Type is not (ArrayTypeSymbol or StructTypeSymbol or UnionTypeSymbol):
                    {
                        var (address, offset) = LowerAddress(variable);
                        IrValue res = NewIrValue(variable.Type);

                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundVariableExpression variable when variable.Type is (ArrayTypeSymbol or StructTypeSymbol or UnionTypeSymbol): return LowerAddress(variable).address;
                case BoundBinaryExpression { Op: Operation.And or Operation.Or } binary:
                    {
                        bool isAnd = binary.Op is Operation.And;

                        IrBlock rightBlock = NewBlock("logical_logical");
                        IrBlock trueBlock = NewBlock("true_logical");
                        IrBlock falseBlock = NewBlock("false_logical");
                        IrBlock mergeBlock = NewBlock("merge_logical");

                        IrValue left = LowerExpression(binary.Left);

                        _currentBlock.Terminator = new IrBranch(left, isAnd ? rightBlock.Label : trueBlock.Label, isAnd ? falseBlock.Label : rightBlock.Label);
                        _currentBlock = rightBlock;

                        IrValue right = LowerExpression(binary.Right);
                        _currentBlock.Terminator = new IrBranch(right, trueBlock.Label, falseBlock.Label);

                        _currentBlock = trueBlock;
                        var one = EmitConstant(1UL, binary.Type);
                        _currentBlock.Terminator = new IrJump(mergeBlock.Label);

                        _currentBlock = falseBlock;
                        var zero = EmitConstant(0UL, binary.Type);
                        _currentBlock.Terminator = new IrJump(mergeBlock.Label);

                        _currentBlock = mergeBlock;
                        var phi = new IrPhi(NewIrValue(binary.Type));

                        phi.Incoming.Add((trueBlock.Label, one));
                        phi.Incoming.Add((falseBlock.Label, zero));

                        mergeBlock.Instructions.Add(phi);

                        return phi.Result;
                    }
                case BoundBinaryExpression binary:
                    {
                        var left = LowerExpression(binary.Left);    
                        var right = LowerExpression(binary.Right);
                        var result = NewIrValue(binary.Type);

                        Emit(new IrBinary(binary.Op, left, right, result));

                        return result;
                    }
                case BoundFuncExpression func:
                    {
                        List<IrValue> arguments = [];
                        foreach (var arg in func.Params) arguments.Add(LowerCallArgument(arg));

                        var res = NewIrValue(func.Type);
                        var target = LowerExpression(func.Target);

                        Emit(new IrCallPointer(target, arguments, res, func.IsVariadic));
                        return res;
                    }
                case BoundFunctionExpression function: return LowerAddress(function).address;
                case BoundMemberAccessExpression memberAccess:
                    {
                        if (memberAccess.Type is ArrayTypeSymbol or StructTypeSymbol or UnionTypeSymbol)
                        {
                            return LowerExpression(new BoundUnaryExpression(TypeTable.GetPointer(memberAccess.Type), Operation.ReferenceOf, memberAccess));
                        }
                        
                        var (address, offset) = LowerAddress(memberAccess);
                        var res = NewIrValue(memberAccess.Type);

                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundAssignmentExpression { Op: Operation op } assignment:
                    {
                        
                        var (address, offset) = LowerAddress(assignment.Left);

                        var oldVal = NewIrValue(assignment.Left.Type);
                        Emit(new IrLoad(oldVal, address, offset));

                        var type = assignment.OperationType;
                        var left = ConvertIrValue(oldVal, type);
                        var right = LowerExpression(assignment.Right);

                        if (type is PointerTypeSymbol) right = ConvertIrValue(right, TypeTable.Int64());

                        var res = NewIrValue(type);
                        Emit(new IrBinary(op, left, right, res));

                        var val = ConvertIrValue(res, assignment.Type);
                        Emit(new IrStore(address, offset, val));

                        return val;
                    }
                case BoundAssignmentExpression assignment when assignment.Left.Type is StructTypeSymbol st:
                    {
                        var right = LowerStruct(assignment.Right, st);
                        var (left, leftOffset) = LowerAddress(assignment.Left);

                        Emit(new IrCopyAggregate(left, leftOffset, right, 0, st.Size));

                        return right;
                    }
                case BoundAssignmentExpression assignment when assignment.Left.Type is UnionTypeSymbol union:
                    {
                        var right = LowerUnion(assignment.Right, union);
                        var (left, leftOffset) = LowerAddress(assignment.Left);

                        Emit(new IrCopyAggregate(left, leftOffset, right, 0, union.Size));

                        return right;
                    }
                case BoundAssignmentExpression assignment:
                    {
                        var val = LowerExpression(assignment.Right);
                        var (address, offset) = LowerAddress(assignment.Left);

                        Emit(new IrStore(address, offset, val));
                        return val;
                    }
                case BoundArrayAccessExpression arrAccess:
                    {
                        if (arrAccess.Type is ArrayTypeSymbol or StructTypeSymbol or UnionTypeSymbol)
                        {
                            return LowerExpression(new BoundUnaryExpression(TypeTable.GetPointer(arrAccess.Type), Operation.ReferenceOf, arrAccess));
                        }
                        var (address, offset) = LowerAddress(arrAccess);
                        var res = NewIrValue(arrAccess.Type);

                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundTernaryExpression ternary:
                    {
                        var condition = LowerExpression(ternary.Expression);

                        IrBlock trueBlock = NewBlock("true_ternary");
                        IrBlock falseBlock = NewBlock("false_ternary");
                        IrBlock mergeBlock = NewBlock("merge_ternary"); ;

                        _currentBlock.Terminator = new IrBranch(condition, trueBlock.Label, falseBlock.Label);

                        _currentBlock = trueBlock;
                        var trueVal = LowerArm(ternary.Left);
                        var trueExit = _currentBlock;
                        trueExit.Terminator = new IrJump(mergeBlock.Label);

                        _currentBlock = falseBlock;
                        var falseVal = LowerArm(ternary.Right);
                        var falseExit = _currentBlock;
                        falseExit.Terminator = new IrJump(mergeBlock.Label);

                        _currentBlock = mergeBlock;

                        if (ternary.Type is VoidTypeSymbol) return NewIrValue(ternary.Type);

                        var resType = ternary.Type is StructTypeSymbol or UnionTypeSymbol ? TypeTable.GetPointer(ternary.Type) : ternary.Type;

                        var phi = new IrPhi(NewIrValue(resType));
                        phi.Incoming.Add((trueExit.Label, trueVal));
                        phi.Incoming.Add((falseExit.Label, falseVal));
                        _currentBlock.Instructions.Add(phi);

                        return phi.Result;

                        IrValue LowerArm(BoundExpression arm) => ternary.Type switch
                        {
                            StructTypeSymbol type => LowerStruct(arm, type),
                            UnionTypeSymbol type => LowerUnion(arm, type),
                            _ => LowerExpression(arm)
                        };

                    }
                case BoundUnaryExpression { Op: Operation.Dereference} unary:
                    {
                        var address = LowerExpression(unary.Right);

                        if (unary.Type is FunctionTypeSymbol or ArrayTypeSymbol or UnionTypeSymbol or StructTypeSymbol) return address;

                        var res = NewIrValue(unary.Type);
                        Emit(new IrLoad(res, address, 0));
                        return res;
                    }
                case BoundUnaryExpression { Op: Operation.ReferenceOf} unary:
                    {
                        var (address, offset) = LowerAddress(unary.Right);

                        if (offset == 0 && unary.Type == address.Type) return address;

                        var res = NewIrValue(unary.Type);
                        var tmp = EmitConstant((ulong)offset, TypeTable.Int64());

                        Emit(new IrIndexedAddress(res, address, tmp, 1));
                        return res;
                    }
                case BoundUnaryExpression unary:
                    {
                        bool increment = unary.Op is Operation.PlusPlusLeft or Operation.PlusPlusRight or Operation.MinusMinusLeft or Operation.MinusMinusRight;
                        
                        if (increment)
                        {
                            var (address, offset) = LowerAddress(unary.Right);

                            var oldVal = NewIrValue(unary.Right.Type);
                            Emit(new IrLoad(oldVal, address, offset));

                            var newVal = NewIrValue(unary.Type);

                            Emit(new IrUnary(unary.Op, oldVal, newVal));

                            Emit(new IrStore(address, offset, newVal));

                            return unary.Op is Operation.PlusPlusRight or Operation.MinusMinusRight ? oldVal : newVal;
                        }

                        var right = LowerExpression(unary.Right);

                        var result = NewIrValue(unary.Type);

                        Emit(new IrUnary(unary.Op, right, result));

                        return result;
                    }
                case BoundArrExpression st when st.Type is ArrayTypeSymbol { Type: ArrayTypeSymbol innerType }:
                    {
                        var arr = NewIrValue(st.Type);
                        Emit(new IrDeclaration(arr, BoundTree.GetTypeAlignment(st.Type)));

                        var arrAddress = NewIrValue(TypeTable.GetPointer(st.Type));
                        Emit(new IrUnary(Operation.ReferenceOf, arr, arrAddress));

                        int innerSize = TypeTable.GetTypeSize(innerType);

                        for (int i = 0; i < st.Right.Count; i++)
                        {
                            var (innerAddress, innerOffset) = LowerAddress(st.Right[i]);

                            int innerIdx = st.Right.Count - 1 - i;

                            Emit(new IrCopyAggregate(arrAddress, innerIdx * innerSize, innerAddress, innerOffset, innerSize));
                        }
                        return arr;
                    }
                case BoundArrExpression st:
                    {
                        List<IrValue> Irs = [];

                        foreach (var element in st.Right) Irs.Add(LowerExpression(element));

                        return EmitConstant(Irs, st.Type);
                    }
                case BoundConversionExpression { Expression.Type: ArrayTypeSymbol, Type: PointerTypeSymbol } conversion:
                    {
                        return LowerExpression(new BoundUnaryExpression(conversion.Type, Operation.ReferenceOf, conversion.Expression));
                    }
                case BoundConversionExpression conversion:
                    {
                        var right = LowerExpression(conversion.Expression);

                        if (right.Type == conversion.Type) return right;

                        IrValue left = NewIrValue(conversion.Type);

                        var helper = (right.Type, left.Type) switch
                        {
                            (IntegerTypeSymbol { IsSigned: false, Size: TypeSize.qword }, FloatTypeSymbol { Size: TypeSize.dword }) => "__u64_to_float",
                            (IntegerTypeSymbol { IsSigned: false, Size: TypeSize.qword }, FloatTypeSymbol { Size: TypeSize.qword }) => "__u64_to_double",
                            (FloatTypeSymbol { Size: TypeSize.dword }, IntegerTypeSymbol { IsSigned: false, Size: TypeSize.qword }) => "__float_to_u64",
                            (FloatTypeSymbol { Size: TypeSize.qword }, IntegerTypeSymbol { IsSigned: false, Size: TypeSize.qword }) => "__double_to_u64",
                            _ => null,
                        };

                        if (helper is not null) Emit(new IrCall(helper, [right], left, false));
                        else Emit(new IrConversion(left, right));

                        return left;
                    }
                case BoundVaStartExpression vaStart:
                    {
                        var (address, offset) = LowerAddress(vaStart.List);
                        var firstArg = NewIrValue(vaStart.List.Type);

                        Emit(new IrVaStart(firstArg, vaStart.FixedCount));
                        Emit(new IrStore(address, offset, firstArg));

                        return NewIrValue(vaStart.Type);
                    }
                case BoundVaEndExpression ex:
                    {
                        _ = LowerAddress(ex.List);
                        return NewIrValue(ex.Type);
                    }
                case BoundVaArgExpression { Type: StructTypeSymbol type } vaArg: return LowerStruct(vaArg, type);
                case BoundVaArgExpression { Type: UnionTypeSymbol type } vaArg: return LowerUnion(vaArg, type);
                case BoundVaArgExpression vaArg:
                    {
                        var (address, offset) = LowerAddress(vaArg);
                        var res = NewIrValue(vaArg.Type);
                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundVaCopyExpression vaCopy:
                    {
                        var (address, offset) = LowerAddress(vaCopy.Destination);
                        var cursor = LowerExpression(vaCopy.Source);

                        Emit(new IrStore(address, offset, cursor));
                        return NewIrValue(vaCopy.Type);
                    }
            }
            throw new Exception("Cannot lower: " + expression.GetType());
        }

        private void LowerIf(BoundIfDeclaration @if)
        {
            var elseIfs = @if.ElseIfs ?? [];

            IrBlock thanBlock = NewBlock("if_than");
            IrBlock endBlock = NewBlock("if_end");
            IrBlock elseBlock = @if.Else is null ? endBlock : NewBlock("else");
            IrBlock nextTestBlock = elseIfs.Count == 0 ? elseBlock : NewBlock("elseif_cond");

            IrValue condition = LowerExpression(@if.Expression);
            _currentBlock.Terminator = new IrBranch(condition, thanBlock.Label, nextTestBlock.Label);
            _currentBlock = thanBlock;

            LowerStatments(@if.Statements);
            _currentBlock.Terminator ??= new IrJump(endBlock.Label);

            for (int i = 0; i < @if.ElseIfs?.Count; i++)
            {
                var elseif = elseIfs[i];
                _currentBlock = nextTestBlock;

                IrBlock bodyBlock = NewBlock("elseif_body");
                nextTestBlock = i + 1 < elseIfs.Count ? NewBlock("elseif_cond") : elseBlock;

                IrValue elseIfCond = LowerExpression(elseif.Expression);
                _currentBlock.Terminator = new IrBranch(elseIfCond, bodyBlock.Label, nextTestBlock.Label);

                _currentBlock = bodyBlock;
                LowerStatments(elseif.CodeBlock);
                _currentBlock.Terminator ??= new IrJump(endBlock.Label);
            }

            if (@if.Else is { } @else)
            {
                _currentBlock = elseBlock;
                LowerStatments(@else.CodeBlock);
                _currentBlock.Terminator ??= new IrJump(endBlock.Label);
            }

            _currentBlock = endBlock;
        }

        private void LowerWhile(BoundWhileDeclaration @while)
        {
            IrBlock condBlock = NewBlock("while_cond");
            IrBlock bodyBlock = NewBlock("while_body");
            IrBlock endBlock = NewBlock("while_end");

            _currentBlock.Terminator = new IrJump(@while.IsDoWhile ? bodyBlock.Label : condBlock.Label);

            _continues.Push(condBlock.Label);
            _breaks.Push(endBlock.Label);

            _currentBlock = condBlock;
            IrValue condition = LowerExpression(@while.Expression);

            _currentBlock.Terminator = new IrBranch(condition, bodyBlock.Label, endBlock.Label);

            _currentBlock = bodyBlock;

            LowerStatments(@while.CodeBlock);

            _currentBlock.Terminator ??= new IrJump(condBlock.Label);

            _continues.Pop();
            _breaks.Pop();

            _currentBlock = endBlock;
        }

        private void LowerFunc(BoundFuncDeclaration func)
        {
            _variables.Clear();

            _currentFunc = new IrFunc(func.Name, func.Type.VariadicStart);
            _currentProgram.Functions.Add(_currentFunc);
            _currentBlock = NewBlock("entry");

            for (int i = 0; i < func.Params.Count; i++)
            {
                var param = func.Params[i];
                var type = param.Variable.Type;
                var irType = PassIndirectly(type) ? TypeTable.GetPointer(type) : type;

                var slot = NewIrValue(irType);
                Emit(new IrParam(slot, i));
                _variables.Add(param.Variable, slot);
            }

            LowerStatments(func.CodeBlock);

            _currentBlock.Terminator ??= new IrRet();
        }

        private void LowerFor(BoundForDeclaration @for)
        {
            if (@for.Initializer is not null) LowerNode(@for.Initializer);

            IrBlock condBlock = NewBlock("for_cond");
            IrBlock bodyBlock = NewBlock("for_body");
            IrBlock stepBlock = NewBlock("for_step");
            IrBlock endBlock = NewBlock("for_end");

            _currentBlock.Terminator = new IrJump(condBlock.Label);

            _continues.Push(stepBlock.Label);
            _breaks.Push(endBlock.Label);

            _currentBlock = condBlock;
            if (@for.Expression is { } expression)
            {
                IrValue condition = LowerExpression(expression);
                _currentBlock.Terminator = new IrBranch(condition, bodyBlock.Label, endBlock.Label);
            }
            else _currentBlock.Terminator = new IrJump(bodyBlock.Label);

            _currentBlock = bodyBlock;

            LowerStatments(@for.Statements);

            _currentBlock.Terminator ??= new IrJump(stepBlock.Label);
            _currentBlock = stepBlock;

            foreach (var step in @for.Step ?? []) LowerExpression(step);

            _currentBlock.Terminator ??= new IrJump(condBlock.Label);

            _continues.Pop();
            _breaks.Pop();

            _currentBlock = endBlock;
        }

        private void LowerStatments(List<BoundStatement> sts)
        {
            foreach (var s in sts) LowerNode(s);
        }
    }
}
