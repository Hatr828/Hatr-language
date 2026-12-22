using Best_language.src.front;
using Microsoft.Extensions.FileProviders;
using System.Diagnostics;
using System.Net;
using System.Numerics;

namespace Best_language.src.middle
{
    public partial class IrLowering
    {
        private int _nextId;
        private int _nextLebelId;
        private readonly IrProgram _currentProgram = new();
        private readonly Dictionary<VariableSymbol, IrValue> _variables = [];
        private readonly Stack<string> _breaks = [];
        private readonly Stack<string> _continues = [];

        private Fixups _fixups = new();

        private IrValue NewIrValue(TypeSymbol type) => new(_nextId++, type);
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
            switch (node)
            {
                case BoundAsmStatement asm:
                    LowerAsm(asm);
                    return;
                case BoundVariablesDeclaration variables:
                    foreach (var variable in variables.Variables) LowerNode(variable);
                    return;
                case BoundVariableDeclaration variable when variable.Variable.Type is (ArrayTypeSymbol or StructTypeSymbol) && variable.Initializer is BoundArrExpression initializer:
                    {
                        var array = LowerExpression(initializer);
                        _variables.Add(variable.Variable, array);
                        return;
                    }
                case BoundVariableDeclaration variable:
                    {
                        if (variable.Initializer is null)
                        {
                            var t = NewIrValue(variable.Variable.Type);
                            Emit(new IrDeclaration(t));
                            _variables.Add(variable.Variable, t);
                            return;
                        }

                        var value = LowerExpression(variable.Initializer);
                        var res = EmitCopy(value);
                        _variables.Add(variable.Variable, res);
                        return;
                    }
                case BoundCodeBlockStatement block:
                    {
                        foreach (var t in block.CodeBlock) LowerNode(t);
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
                        string endLabel = NewLabelName("switch_end");
                        string? defaultStartLabel = null;

                        _breaks.Push(endLabel);

                        LowerExpression(@switch.Expression ?? throw new ArgumentException(""));

                        foreach (var @case in @switch.Cases ?? [])
                        {
                            if (@case.Expression is not null)
                            {
                                IrValue condition = LowerExpression(@case.Expression);

                                Emit(new IrJumpIfTrue(condition, @case.Name));
                            }
                            else defaultStartLabel = @case.Name;
                        }

                        if (defaultStartLabel is not null) Emit(new IrJump(defaultStartLabel));
                        else Emit(new IrJump(endLabel));

                        foreach (var st in @switch.CodeBlock ?? []) LowerNode(st);

                        _breaks.Pop();

                        Emit(new IrLabel(endLabel));
                        return;
                    }
                case BoundCaseDeclaration @case:
                    {
                        Emit(new IrLabel(@case.Name));

                        foreach (var st in @case.CodeBlock ?? []) LowerNode(st);

                        return;
                    }
                case BoundBreakStatement:
                    Emit(new IrJump(_breaks.Peek()));
                        return;
                case BoundContinueStatement:
                    Emit(new IrJump(_continues.Peek()));
                    return;
                case BoundReturnStatement rt:
                    {
                        IrValue? res = null;
                        if (rt.Expression is not null) res = LowerExpression(rt.Expression);
                        Emit(new IrRet(res));
                        return;
                    }
                case BoundGotoDeclaration @goto:
                    Emit(new IrLabel("user_" + @goto.Id)); return;
                case BoundGotoStatement @goto:
                    Emit(new IrJump("user_" + @goto.ToId)); return;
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
                case BoundNumberExpression num:
                    return EmitConstant(num.Value, num.Type);
                case BoundDoubleExpression num:
                    return EmitConstant(num.Value, num.Type);
                case BoundBoolExpression ex:
                    return EmitConstant((ulong)(ex.Value ? 1 : 0), ex.Type);
                case BoundVariableExpression variable when !_variables.ContainsKey(variable.Variable) && _fixups.globalVariables.TryGetValue(variable.Variable.Name, out _):
                    {
                        var (address, offset) = LowerAddress(variable);
                        var res = NewIrValue(variable.Type);

                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundVariableExpression variable:
                    return ResolveVariable(variable.Variable);
                case BoundBinaryExpression { Op: Operation.And or Operation.Or } binary:
                    {
                        bool isAnd = binary.Op is Operation.And;
                        var left = LowerExpression(binary.Left);
                        var result = NewIrValue(binary.Type);
                        string endLabel = NewLabelName("logical_end");

                        Emit(new IrVariable(result, EmitConstant(isAnd ? 0UL : 1UL, binary.Type)));

                        Emit(isAnd ? new IrJumpIfNotTrue(left, endLabel) : new IrJumpIfTrue(left, endLabel));

                        var right = LowerExpression(binary.Right);

                        Emit(isAnd ? new IrJumpIfNotTrue(right, endLabel) : new IrJumpIfTrue(right, endLabel));

                        Emit(new IrVariable(result, EmitConstant(isAnd ? 1UL : 0UL, binary.Type)));

                        Emit(new IrLabel(endLabel));
                        return result;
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
                        List<IrValue> @params = [];
                        for (int i = 0; i < func.Params.Count; i++)
                        {
                            @params.Add(LowerCallArgument(func.Params[i])); 
                        }

                        var res = NewIrValue(func.Type);

                        var target = LowerExpression(func.Target);

                        Emit(new IrCallPointer(target, @params, res, func.IsVariadic));

                        return res;
                    }
                case BoundFunctionExpression function:
                    {
                        var res = NewIrValue(TypeTable.GetPointer(function.Type));
                        Emit(new IrLoadFunc(function.FuncType.Name, res, function.IsImport));
                        return res;
                    }
                case BoundMemberAccessExpression memberAccess:
                    {
                        var (address, offset) = LowerAddress(memberAccess);
                        var res = NewIrValue(memberAccess.Type);

                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundAssignmentExpression { Op: Operation op } assignment when assignment.Right.Type is PointerTypeSymbol || assignment.Left.Type is PointerTypeSymbol:
                    {
                        bool isRightPointer = assignment.Right.Type is PointerTypeSymbol;
                        bool isLeftPointer = assignment.Left.Type is PointerTypeSymbol;

                        var (address, offset) = LowerAddress(assignment.Left);
                        var tmp = EmitCopy(address);

                        var oldVal = NewIrValue(assignment.Left.Type);
                        Emit(new IrLoad(oldVal, tmp, offset));

                        var type = assignment.Type;

                        var left = ConvertIrValue(oldVal, !isLeftPointer ? TypeTable.Int64() : type);
                        var right = ConvertIrValue(LowerExpression(assignment.Right), !isRightPointer ? TypeTable.Int64() : type);

                        var res = NewIrValue(type);
                        Emit(new IrBinary(op, left, right, res));

                        var val = ConvertIrValue(res, assignment.Left.Type);
                        Emit(new IrStore(tmp, offset, val));

                        return val;
                    }
                case BoundAssignmentExpression { Op: Operation op} assignment:
                    {
                        var (address, offset) = LowerAddress(assignment.Left);
                        var tmp = EmitCopy(address);

                        var oldVal = NewIrValue(assignment.Left.Type);
                        Emit(new IrLoad(oldVal, tmp, offset));

                        var type = assignment.Type;

                        var left = ConvertIrValue(oldVal, type);
                        var right = ConvertIrValue(LowerExpression(assignment.Right), type);

                        var res = NewIrValue(type);
                        Emit(new IrBinary(op, left, right, res));

                        var val = ConvertIrValue(res, assignment.Left.Type);
                        Emit(new IrStore(tmp, offset, val));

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

                        if (assignment.Left is BoundVariableExpression variable && !_fixups.globalVariables.ContainsKey(variable.Variable.Name))
                        {
                            Emit(new IrVariable(ResolveVariable(variable.Variable), val));
                        }
                        else
                        {
                            var (address, offset) = LowerAddress(assignment.Left);
                            Emit(new IrStore(address, offset, val));
                        }

                        return val;
                    }
                case BoundArrayAccessExpression arrAccess:
                    {
                        var (address, offset) = LowerAddress(arrAccess);
                        var res = NewIrValue(arrAccess.Type);

                        Emit(new IrLoad(res, address, offset));
                        return res;
                    }
                case BoundTernaryExpression ternary:
                    {
                        var condition = LowerExpression(ternary.Expression);
                        var res = NewIrValue(ternary.Type);
                        string falseLabel = NewLabelName("ternary_false");
                        string endLabel = NewLabelName("ternary_end");

                        Emit(new IrJumpIfNotTrue(condition, falseLabel));

                        var left = LowerExpression(ternary.Left);
                        Emit(new IrVariable(res, left));

                        Emit(new IrJump(endLabel));

                        Emit(new IrLabel(falseLabel));
                        var right = LowerExpression(ternary.Right);
                        Emit(new IrVariable(res, right));

                        Emit(new IrLabel(endLabel));

                        return res;

                    }
                case BoundUnaryExpression { Op: Operation.Dereference, Type: FunctionTypeSymbol} unary:
                    {
                        return LowerExpression(unary.Right);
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

                        Emit(new IrConversion(left, right));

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
                        address = EmitCopy(address);

                        var cursor = LowerExpression(vaCopy.Source);
                        Emit(new IrStore(address, offset, cursor));

                        return NewIrValue(vaCopy.Type);
                    }
            }
            throw new Exception("Cannot lower: " + expression.GetType());
        }

        private void LowerIf(BoundIfDeclaration @if)
        {
            IrValue condition = LowerExpression(@if.Expression);

            List<string> labels = [];
            for (int i = 0; i < @if.ElseIfs?.Count; i++) labels.Add(NewLabelName("elseIf"));
            string ifLabel = NewLabelName("if");
            string endLabel = NewLabelName("if_end");
            string elseLabel = NewLabelName("else");

            Emit(new IrJumpIfTrue(condition, ifLabel));

            for (int i = 0; i < @if.ElseIfs?.Count; i++) Emit(new IrJumpIfTrue(LowerExpression(@if.ElseIfs[i].Expression), labels[i]));

            if (@if.Else is not null) Emit(new IrJump(elseLabel));
            else Emit(new IrJump(endLabel));

            //if part
            Emit(new IrLabel(ifLabel));
            foreach (var statement in @if.Statements)
                LowerNode(statement);
            Emit(new IrJump(endLabel));

            // elseIfs parts
            for (int i = 0; i < @if.ElseIfs?.Count; i++)
            {
                Emit(new IrLabel(labels[i]));
                foreach (var statement in @if.ElseIfs[i].CodeBlock)
                    LowerNode(statement);
                Emit(new IrJump(endLabel));
            }
            // else part
            if (@if.Else is not null)
            {
                Emit(new IrLabel(elseLabel));
                foreach (var statement in @if.Else.CodeBlock)
                    LowerNode(statement);
            }

           Emit(new IrLabel(endLabel));
        }

        private void LowerWhile(BoundWhileDeclaration @while)
        {
            string? doBody = @while.IsDoWhile ? NewLabelName("do_body") : null;
            string whileLabel = NewLabelName("while");
            string endLabel = NewLabelName("while_end");

            _continues.Push(whileLabel);
            _breaks.Push(endLabel);

            if (doBody is not null) Emit(new IrJump(doBody));
            Emit(new IrLabel(whileLabel));

            IrValue condition = LowerExpression(@while.Expression);

            Emit(new IrJumpIfNotTrue(condition, endLabel));
            if (doBody is not null) Emit(new IrLabel(doBody));

            foreach (var statement in @while.CodeBlock)
                LowerNode(statement);

            _continues.Pop();
            _breaks.Pop();

            Emit(new IrJump(whileLabel));
            Emit(new IrLabel(endLabel));
        }

        private void LowerFunc(BoundFuncDeclaration func)
        {
            Emit(new IrFunc(func.Name, func.Type.VariadicStart));

            for (int i = 0; i < func.Params.Count; i++)
            {
                var param = func.Params[i];
                var type = param.Variable.Type;

                var irType = PassIndirectly(type) ? TypeTable.GetPointer(type) : type;

                var slot = NewIrValue(irType);

                _variables.Add(param.Variable, slot);
                Emit(new IrParam(slot, i));
            }

            foreach (var statement in func.CodeBlock) LowerNode(statement);

            if (_currentProgram.Instructions[^1] is not IrRet) Emit(new IrRet());
        }

        private static bool PassIndirectly(TypeSymbol type) => type switch
        {
            StructTypeSymbol st => st.Size is not (1 or 2 or 4 or 8),
            UnionTypeSymbol ut => ut.Size is  not (1 or 2 or 4 or 8),
            _ => false,
        };

        private void LowerFor(BoundForDeclaration @for)
        {
            if (@for.Initializer is not null) LowerNode(@for.Initializer);

            string forLabel = NewLabelName("for");
            string stepForLabel = NewLabelName("step_for");
            string endLabel = NewLabelName("end");

            _continues.Push(stepForLabel);
            _breaks.Push(endLabel);

            Emit(new IrLabel(forLabel));
            IrValue condition;

            if (@for.Expression is not null) condition = LowerExpression(@for.Expression);
            else condition = LowerExpression(new BoundBoolExpression(true, TypeTable.Int32()));

            Emit(new IrJumpIfNotTrue(condition, endLabel));

            foreach (var statement in @for.Statements)
                LowerNode(statement);

            Emit(new IrLabel(stepForLabel));

            foreach (var step in @for.Step ?? []) LowerExpression(step);

            _continues.Pop();
            _breaks.Pop();

            Emit(new IrJump(forLabel));
            Emit(new IrLabel(endLabel));
        }
    }
}
