using Best_language.src.back.Instructions;
using Best_language.src.front;
using Best_language.src.front.Parser;
using Best_language.src.middle;
using System.Linq.Expressions;
using System.Net;
using static Best_language.src.front.Parser.Operation;

namespace Best_language.src.back
{
    public partial class x64MIR
    {
        private IrFunc _irFunc = null!;
        private MirFunc _func = null!;
        private Dictionary<int, MirVReg> _values = [];
        private Dictionary<int, MirStackSlot> _slots = [];
        private Dictionary<int, int> _uses = [];
        private MirBlock _block = null!;

        public List<MirFunc> Lower(IrProgram program)
        {
            _func = null!;
            _values = [];
            _slots = [];
            _uses = [];
            _block = null!;

            List<MirFunc> res = [];

            foreach (var func in program.Functions)
            {
                _irFunc = func;
                _func = new(func.Name);
                res.Add(Lower());
            }

            return res;
        }

        public MirFunc Lower()
        {
            int? firstUnnamedArg = CollectStorageAndUses();

            foreach (var irBlock in _irFunc.Blocks)
            {
                _block = new MirBlock(irBlock.Label);
                _func.Blocks.Add(_block);

                if (_func.Blocks.Count == 1 && firstUnnamedArg is int first) SaveVariadicRegArgs(first);

                for (int i = 0; i < irBlock.Instructions.Count; i++)
                {
                    var instruction = irBlock.Instructions[i];
                    if (instruction is IrIndexedAddress idx && idx.Step is 2 or 1 or 4 or 8 && 
                        HasOneUse(idx.Left) && i + 1 < irBlock.Instructions.Count && TryFoldAddress(idx, irBlock.Instructions[i + 1]))
                    {
                        i++;
                        continue;
                    }

                    if (i == irBlock.Instructions.Count - 1 && instruction is IrBinary comparison && IsComparison(comparison.Op) &&
                        comparison.Left.Type is not FloatTypeSymbol && irBlock.Terminator is IrBranch branch && branch.Condition.Id == comparison.Result.Id && HasOneUse(comparison.Result))
                    {
                        var (cond, _) = EmitIntegerFlags(comparison);
                        _block.Terminator = new MirBranch(cond, branch.TrueTarget, branch.FlaseTarget);
                        continue;
                    }

                    LowerInstruction(instruction);
                }

                _block.Terminator ??= LowerTerminator(irBlock.Terminator);
            }

            return _func;
        }

        private void LowerInstruction(IrInstruction instruction)
        {
            switch (instruction)
            {
                case IrDeclaration: break;
                case IrParam param:
                    LowerParam(param);
                    break;
                case IrVaStart vaStart:
                    Emit(X64Opcode.lea, Def(Value(vaStart.Result)), Use(new MirIncomingArg(vaStart.FixedCount, X64Size.qword)));
                    break;
                case IrConstant constant:
                    SetConstant(Value(constant.Left), (long)constant.Right);
                    break;
                case IrFloatConstant constant:
                    SetFloatConstant(Value(constant.Left), constant.Right);
                    break;
                case IrUndef undef:
                    var undefined = Value(undef.Right);
                    if (undefined.Bank is MirRegBank.Xmm) SetFloatConstant(undefined, 0);
                    else SetConstant(undefined, 0);
                    break;
                case IrVariable var:
                    Emit(new MirCopy(Value(var.Left), Value(var.Right)));
                    break;
                case IrUnary unary:
                    LowerUnary(unary);
                    break;
                case IrBinary binary:
                    LowerBinary(binary);
                    break;
                case IrConversion conversion:
                    Convert(Value(conversion.Left), Value(conversion.Right), conversion.Left.Type, conversion.Right.Type);
                    break;
                case IrLoad load:
                    EmitLoad(load, new MirMemory(Value(load.Right), (X64Size)TypeTable.GetTypeSize(load.Left.Type), load.Offset));
                    break;
                case IrStore store:
                    EmitStore(store, new MirMemory(Value(store.Left), (X64Size)TypeTable.GetTypeSize(store.Right.Type), store.Offset));
                    break;
                case IrGlobalAddress address:
                    Emit(X64Opcode.lea, Def(Value(address.Address)), Use(new MirRipRelative(address.Name, X64Size.qword)));
                    break;
                case IrLoadFunc func:
                    var mode = func.IsImport ? X64Additional.ImportAsNumber : X64Additional.FunctionAsNumber;
                    Emit(func.IsImport ? X64Opcode.mov : X64Opcode.lea, Def(Value(func.Left)), Use(new MirRipRelative(func.Name, X64Size.qword, mode)));
                    break;
                case IrIndexedAddress address:
                    LowerAddress(address);
                    break;
                case IrPhi phi:
                    Emit(new MirPhi(Value(phi.Result), phi.Incoming.Select(input => (input.fromWhere, Value(input.value))).ToList()));
                    break;
                case IrCall call:
                    LowerCall(new MirSymbol(call.Name), call.Params, call.Res, call.IsVariadic);
                    break;
                case IrCallPointer call:
                    LowerCall(Value(call.Target), call.Params, call.Res, call.IsVariadic);
                    break;
                case IrCopyAggregate copy:
                    LowerCopyAggregate(copy);
                    break;
                case IrArrayConstant arr:
                    LowerAggregateArray(arr);
                    break;
                case IrInlineAsm asm:
                    var bindings = asm.Bindings.Select(binding => new MirAsmBinding(binding.input is IrValue input ? Value(input) : null,
                        binding.output is IrValue output ? Value(output) : null, binding.FixedReg)).ToArray();

                    Emit(new MirInlineAsm(asm.Instructions, bindings, asm.Cobbers, asm.IsVolatile));
                    break;
                default: throw new NotSupportedException();

            }
        }

        private void LowerAggregateArray(IrArrayConstant arr)
        {
            var slot = _slots[arr.Left.Id];

            for (int i = 0; i < arr.Right.Count; i++)
            {
                int offset = arr.TypeRight switch
                {
                    ArrayTypeSymbol x => TypeTable.GetTypeSize(x.Type) * i,
                    PointerTypeSymbol x => TypeTable.GetTypeSize(x.ElementType) * i,
                    StructTypeSymbol x => x.Fields[i].Offset,
                    UnionTypeSymbol x => x.Fields[i].Offset,
                    _ => throw new NotSupportedException()
                };

                var val = Value(arr.Right[arr.Right.Count - 1 - i]);
                Emit(MoveOpcode(val), Def(new MirFrameAddress(slot.Id, offset, val.Size)), Use(val));
            }

            if (arr.TypeRight is PointerTypeSymbol) Emit(X64Opcode.lea, Def(Value(arr.Left)), Def(new MirFrameAddress(slot.Id, 0, X64Size.qword)));
        }

        private void LowerCopyAggregate(IrCopyAggregate copy)
        {
            var des = Value(copy.Left);
            var sourceAddress = Value(copy.Right);

            for (int offset = 0; offset < copy.Size;)
            {
                int remaining = copy.Size - offset;
                var size = remaining >= 8 ? X64Size.qword : remaining >= 4 ? X64Size.dword : remaining >= 2 ? X64Size.word : X64Size.@byte;
                var part = _func.NewVirtualRegister(MirRegBank.Gpr, size);

                Emit(X64Opcode.mov, Def(part), Use(new MirMemory(sourceAddress, size, copy.RightOffset + offset)));
                Emit(X64Opcode.mov, Def(new MirMemory(des, size, copy.LeftOffset + offset)), Use(part));

                offset += (int)size;
            }
        }

        private void LowerCall(MirOperand calle, IReadOnlyList<IrValue> @params, IrValue res, bool variadic)
        {
            var stackPointer = new MirPhysReg(X64Register.rsp);
            int argumentBytes = checked(32 + Math.Max(0, @params.Count - 4) * 8);
            int stackBytes = checked((argumentBytes + 15) & 15);
            var stackSize = new MirImmediate(stackBytes, X64Size.dword);

            EmitWithDef(X64Opcode.sub, UseDef(stackPointer), Use(stackSize));

            var regCopies = new List<MirCopy>();
            var liveRegs = new List<X64Register> { X64Register.rsp };

            for (int i = 0; i < @params.Count; i++)
            {
                var value = Value(@params[i]);
                if (i >= IntegerArgs.Length)
                {
                    var slot = new MirMemory(stackPointer, value.Size, 32 + (i - 4) * 8);
                    Emit(MoveOpcode(value), Def(slot), Use(value));
                    continue;
                }

                var reg = ArgRegister(value, i);
                regCopies.Add(new MirCopy(reg, value));
                liveRegs.Add(reg.Register);

                if (variadic && value.Bank is MirRegBank.Xmm)
                {
                    var bits = _func.NewVirtualRegister(MirRegBank.Gpr, value.Size);
                    Emit(value.Size is X64Size.dword ? X64Opcode.movd : X64Opcode.movq, Def(bits), Use(value));

                    var intReg = new MirPhysReg(RegisterAtSize(IntegerArgs[i], value.Size));
                    regCopies.Add(new MirCopy(intReg, bits));
                    liveRegs.Add(intReg.Register);
                }
            }

            if (regCopies.Count != 0) Emit(new MirParallelCopy(regCopies));

            Emit(new MirOp(X64Opcode.call, [Use(calle)])
            {
                ImpilicitDefs = CallClobbers,
                ImpilicitUses = liveRegs,
                FlagsAccess = MirAccess.Def
            });

            EmitWithDef(X64Opcode.add, UseDef(stackPointer), Use(stackSize));
            if (res.Type is not VoidTypeSymbol)
            {
                var val = Value(res);
                Emit(new MirCopy(val, ReturnReg(val)));
            }
        }

        private void LowerAddress(IrIndexedAddress address)
        {
            var target = Value(address.Left);

            if (address.Step is 1 or 2 or 4 or 8)
            {
                Emit(X64Opcode.lea, Def(target), Use(IdxMemory(address, X64Size.qword, 0)));
                return;
            }

            var scaled = _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.qword);
            Emit(new MirCopy(scaled, AddressIdx(address.Index)));

            var scale = _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.qword);
            SetConstant(scale, address.Step);

            EmitWithDef(X64Opcode.imul, UseDef(scaled), Use(scale));
            Emit(X64Opcode.lea, Def(target), Use(new MirMemory(Value(address.BaseAddress), X64Size.qword, idx: scaled)));
        }

        private void Convert(MirVReg left, MirVReg right, TypeSymbol leftType, TypeSymbol rightType)
        {
            if (leftType is BoolTypeSymbol)
            {
                if (right.Bank is MirRegBank.Xmm) right = FloatTruthValue(right);
                EmitWithDef(X64Opcode.test, Use(right), Use(right));
                SetBoolean(left, X64Opcode.setne);
                return;
            }

            if (left.Bank is MirRegBank.Gpr && right.Bank is MirRegBank.Gpr)
            {
                ResizeInteger(left, right, IsSigned(rightType));
                return;
            }

            if (left.Bank is MirRegBank.Xmm && right.Bank is MirRegBank.Xmm)
            {
                if (left.Size == right.Size) Emit(new MirCopy(left, right));
                else Emit(left.Size is X64Size.dword ? X64Opcode.cvtsd2ss : X64Opcode.cvtss2sd, Def(left), Use(right));
                return;
            }

            if (left.Bank is MirRegBank.Xmm)
            {
                bool signed = IsSigned(rightType);
                if (!signed && right.Size is X64Size.qword) throw new NotSupportedException("MIR not support u64 to FP or FP to u64");

                var width = !signed && right.Size is X64Size.dword ? X64Size.qword : X64Size.dword;
                var input = WidenInteger(right, width, signed);
                Emit(left.Size is X64Size.dword ? X64Opcode.cvtsi2ss : X64Opcode.cvtsi2sd, Def(left), Use(input));
                return;
            }

            bool signedTarget = IsSigned(leftType);
            if (!signedTarget && left.Size is X64Size.qword) throw new NotSupportedException("MIR not support u64 to FP or FP to u64");

            var conversionWidth = left.Size is X64Size.qword || (!signedTarget && left.Size is X64Size.dword) ? X64Size.qword : X64Size.dword;
            var integer = left.Size == conversionWidth ? left : _func.NewVirtualRegister(MirRegBank.Gpr, conversionWidth);

            Emit(right.Size is X64Size.dword ? X64Opcode.cvttss2si : X64Opcode.cvttsd2si, Def(integer), Use(right));
            if (integer != left) ResizeInteger(left, integer, signedTarget);
        }

        private MirTerminator LowerTerminator(IrTerminator? terminator)
        {
            switch (terminator)
            {
                case IrJump jump: return new MirJump(jump.Target);
                case IrBranch branch:
                    var cond = Value(branch.Condition);
                    if (cond.Bank is MirRegBank.Xmm) cond = FloatTruthValue(cond);
                    EmitWithDef(X64Opcode.test, Use(cond), Use(cond));
                    return new MirBranch(X64Opcode.jnz, branch.TrueTarget, branch.FlaseTarget);
                case IrRet { Res: { } res }:
                    var val = Value(res);
                    var reg = ReturnReg(val);
                    Emit(new MirCopy(reg, val));
                    return new MirReturn(reg.Register);
                case IrRet: return new MirReturn(null);
                default: throw new NotImplementedException("");
            };
        }

        private void LowerBinary(IrBinary binary)
        {
            var operation = binary.Op;
            var left = Value(binary.Left);
            var right = Value(binary.Right);
            var res = Value(binary.Result);

            if (IsComparison(operation))
            {
                if (left.Bank is MirRegBank.Xmm) LowerFloatComparison(operation, res, left, right);
                else SetBoolean(res, EmitIntegerFlags(binary).set);
                return;
            }

            if (binary.Left.Type is PointerTypeSymbol || binary.Right.Type is PointerTypeSymbol)
            {
                LowerPointerArithmetic(binary, operation, res, left, right);
                return;
            }

            if (left.Bank is MirRegBank.Xmm)
            {
                var opcode = operation switch
                {
                    Plus => left.Size is X64Size.dword ? X64Opcode.addss : X64Opcode.addsd,
                    Minus => left.Size is X64Size.dword ? X64Opcode.subss : X64Opcode.subsd,
                    Multiply => left.Size is X64Size.dword ? X64Opcode.mulss : X64Opcode.mulsd,
                    Divide => left.Size is X64Size.dword ? X64Opcode.divss : X64Opcode.divsd,
                    _ => throw new NotSupportedException()
                };

                Emit(new MirCopy(res, left));
                Emit(opcode, UseDef(res), Use(right));
                return;
            }

            switch (operation)
            {
                case Divide or DivisionRem:
                    LowerDivisor(operation, res, left, right, IsSigned(binary.Left.Type));
                    return;
                case LeftShift or RightShift:
                    var count = new MirPhysReg(X64Register.cl);

                    Emit(X64Opcode.mov, Def(count), Use(View(right, X64Size.@byte)));
                    Emit(new MirCopy(res, left));

                    var shift = operation == LeftShift ? X64Opcode.shl : IsSigned(binary.Left.Type) ? X64Opcode.sar : X64Opcode.shr;
                    EmitWithDef(shift, UseDef(res), Use(count));
                    return;
                case Multiply when left.Size is X64Size.@byte:
                    var l = WidenInteger(left, X64Size.dword, false);
                    var r = WidenInteger(right, X64Size.dword, false);

                    EmitWithDef(X64Opcode.imul, UseDef(l), Use(r));
                    ResizeInteger(res, l, false);
                    return;
                default:
                    var opcode = operation switch
                    {
                        Plus => X64Opcode.add,
                        Minus => X64Opcode.sub,
                        Multiply => X64Opcode.imul,
                        BitAnd => X64Opcode.and,
                        BitOr => X64Opcode.or,
                        BitXor => X64Opcode.xor,
                        _ => throw new NotSupportedException()
                    };

                    Emit(new MirCopy(res, left));
                    EmitWithDef(opcode, UseDef(res), Use(right));
                    return;
            }
        }

        private void LowerPointerArithmetic(IrBinary binary, Operation operation, MirVReg res, MirVReg left, MirVReg right)
        {
            if (binary.Left.Type is PointerTypeSymbol leftPointer && binary.Right.Type is PointerTypeSymbol)
            {
                var difference = _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.qword);

                Emit(new MirCopy(difference, left));
                EmitWithDef(X64Opcode.sub, UseDef(difference), Use(right));

                int bytes = TypeTable.GetTypeSize(leftPointer.ElementType);
                if (bytes == 1) ResizeInteger(res, difference, true);
                else
                {
                    var divisor = _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.qword);
                    SetConstant(divisor, bytes);
                    LowerDivisor(Divide, res, difference, divisor, true);
                }

                return;
            }

            bool pointerOnLeft = binary.Left.Type is PointerTypeSymbol;

            var pointer = (PointerTypeSymbol)(pointerOnLeft ? binary.Left.Type : binary.Right.Type);
            var baseAddress = pointerOnLeft ? left : right;
            var idx = !pointerOnLeft ? binary.Left : binary.Right;
            int step = TypeTable.GetTypeSize(pointer.ElementType);
            var idxReg = AddressIdx(idx);

            if (operation == Plus && step is 1 or 2 or 4 or 8)
            {
                Emit(X64Opcode.lea, Def(res), Use(new MirMemory(baseAddress, X64Size.qword, 0, idxReg, step)));
                return;
            }

            if (step != 1)
            {
                var scaled = _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.qword);
                var scale = _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.qword);
                SetConstant(scale, step);
                Emit(new MirCopy(scaled, idxReg));
                EmitWithDef(X64Opcode.imul, UseDef(scaled), Use(scale));
                idxReg = scaled;
            }

            Emit(new MirCopy(res, baseAddress));
            EmitWithDef(operation == Plus ? X64Opcode.add : X64Opcode.sub, UseDef(res), Use(idxReg));
        }

        private void LowerDivisor(Operation op, MirVReg res, MirVReg left, MirVReg right, bool signed)
        {
            var size = (int)left.Size < (int)X64Size.dword ? X64Size.dword : left.Size;
            left = WidenInteger(left, size, signed);
            right = WidenInteger(right, size, signed);
            var low = new MirPhysReg(RegisterAtSize(X64Register.rax, size));
            var high = new MirPhysReg(RegisterAtSize(X64Register.rdx, size));

            Emit(new MirCopy(low, left));

            if (signed)
            {
                Emit(new MirOp(size == X64Size.qword ? X64Opcode.cqo : X64Opcode.cdq, [])
                {
                    ImpilicitDefs = [high.Register],
                    ImpilicitUses = [low.Register]
                });
            }
            else Emit(X64Opcode.mov, Def(high), Use(new MirImmediate(0, size)));

            Emit(new MirOp(signed ? X64Opcode.idiv : X64Opcode.div, [Use(right)])
            {
                ImpilicitDefs = [high.Register, low.Register],
                ImpilicitUses = [low.Register, high.Register],
                FlagsAccess = MirAccess.Def
            });

            var selected = op == Divide ? low : high;
            Emit(new MirCopy(res, new MirPhysReg(RegisterAtSize(selected.Register, res.Size))));
        }

        private void LowerUnary(IrUnary unary)
        {
            var target = Value(unary.Result);
            if (unary.Op is ReferenceOf)
            {
                if (!_slots.TryGetValue(unary.Right.Id, out var slot)) throw new NotSupportedException();

                Emit(X64Opcode.lea, Def(target), Use(new MirFrameAddress(slot.Id, 0, X64Size.qword)));
                return;
            }

            var operand = Value(unary.Right);
            switch (unary.Op)
            {
                case Plus:
                    Emit(new MirCopy(target, operand));
                    break;
                case Minus when operand.Bank is MirRegBank.Xmm:
                    var sign = _func.NewVirtualRegister(MirRegBank.Xmm, operand.Size);
                    SetFloatConstant(sign, -0.0);
                    Emit(new MirCopy(target, operand));
                    Emit(operand.Size is X64Size.dword ? X64Opcode.xorps : X64Opcode.xorpd, UseDef(target), Use(sign));
                    break;
                case Minus:
                    Emit(new MirCopy(target, operand));
                    EmitWithDef(X64Opcode.neg, UseDef(target));
                    break;
                case BitNot:
                    Emit(new MirCopy(target, operand));
                    EmitWithDef(X64Opcode.not, UseDef(target));
                    break;
                case Not:
                    if (operand.Bank is MirRegBank.Xmm) operand = FloatTruthValue(operand);
                    EmitWithDef(X64Opcode.test, Use(operand), Use(operand));
                    SetBoolean(target, X64Opcode.sete);
                    break;
                case Dereference:
                    Emit(MoveOpcode(target), Def(target), Use(new MirMemory(operand, target.Size)));
                    break;
                case PlusPlusLeft or PlusPlusRight or MinusMinusLeft or MinusMinusRight:
                    LowerIncrement(unary, target, operand);
                    break;
                default: throw new NotSupportedException("");
            }
        }

        private void LowerIncrement(IrUnary unary, MirVReg target, MirVReg operand)
        {
            bool increment = unary.Op is PlusPlusLeft or PlusPlusRight;
            Emit(new MirCopy(target, operand));

            if (operand.Bank is MirRegBank.Xmm)
            {
                var one = _func.NewVirtualRegister(MirRegBank.Xmm, operand.Size);
                SetFloatConstant(one, 1);
                var opcode = increment switch
                {
                    true => operand.Size == X64Size.dword ? X64Opcode.addss : X64Opcode.addsd,
                    false => operand.Size == X64Size.dword ? X64Opcode.subss : X64Opcode.subsd,
                };

                Emit(opcode, UseDef(target), Use(one));
                return;
            }

            int step = unary.Right.Type is PointerTypeSymbol pointer ? TypeTable.GetTypeSize(pointer.ElementType) : 1;
            var imm = target.Size is X64Size.qword ? X64Size.dword : target.Size;

            EmitWithDef(increment ? X64Opcode.add : X64Opcode.sub, UseDef(target), Use(new MirImmediate(step, imm)));
        }

        private void LowerParam(IrParam param)
        {
            var target = Value(param.Left);
            if (param.Idx < IntegerArgs.Length) Emit(new MirCopy(target, ArgRegister(target, param.Idx)));
            else Emit(MoveOpcode(target), Def(target), Use(new MirIncomingArg(param.Idx, target.Size)));

            if (_slots.TryGetValue(param.Left.Id, out var slot)) Emit(MoveOpcode(target), Def(new MirFrameAddress(slot.Id, 0, target.Size)), Use(target));
        }

        private int? CollectStorageAndUses()
        {
            int? res = null;
            var addressTaken = new HashSet<int>();
            var @params = new List<IrParam>();

            foreach (var block in _irFunc.Blocks)
            {
                foreach (var instruction in block.Instructions)
                {
                    switch (instruction)
                    {
                        case IrDeclaration local:
                            AddSlot(local.Left, local.Alignment);
                            break;
                        case IrArrayConstant { TypeRight: PointerTypeSymbol p } arr:
                            int bytes = arr.Right.Count * TypeTable.GetTypeSize(p.ElementType);
                            _slots.Add(arr.Left.Id, _func.NewStackSlot(bytes, BoundTree.GetTypeAlignment(p.ElementType)));
                            break;
                        case IrArrayConstant arr:
                            AddSlot(arr.Left, BoundTree.GetTypeAlignment(arr.Left.Type));
                            break;
                        case IrParam param:
                            @params.Add(param);
                            break;
                        case IrVaStart vaStart:
                            res = _irFunc.VariadicStart ?? throw new InvalidOperationException("invalid va_start");
                            break;
                        case IrUnary { Op: Operation.ReferenceOf } @ref:
                            addressTaken.Add(@ref.Right.Id);
                            break;

                    }

                    foreach (var operand in IrLowering.GetValues(instruction).uses) CountUse(operand);
                }

                switch (block.Terminator)
                {
                    case IrBranch branch:
                        CountUse(branch.Condition);
                        break;
                    case IrRet { Res: { } x }:
                        CountUse(x);
                        break;
                }
            }

            foreach (var param in @params)
            {
                if (addressTaken.Contains(param.Left.Id))
                    AddSlot(param.Left, BoundTree.GetTypeAlignment(param.Left.Type));
            }

            return res;
        }

        private bool TryFoldAddress(IrIndexedAddress address, IrInstruction user)
        {
            switch (user)
            {
                case IrLoad load when load.Right.Id == address.Left.Id:
                    EmitLoad(load, IdxMemory(address, (X64Size)TypeTable.GetTypeSize(load.Left.Type), load.Offset));
                    return true;
                case IrStore store when store.Left.Id == address.Left.Id:
                    EmitStore(store, IdxMemory(address, (X64Size)TypeTable.GetTypeSize(store.Right.Type), store.Offset));
                    return true;
                default: return false;

            }
        }

        private MirVReg FloatTruthValue(MirVReg operand)
        {
            var zero = _func.NewVirtualRegister(MirRegBank.Xmm, operand.Size);
            SetFloatConstant(zero, 0);
            var res = NewByte();
            LowerFloatComparison(NotEquals, res, operand, zero);
            return res;
        }

        private void LowerFloatComparison(Operation op, MirVReg res, MirVReg left, MirVReg right)
        {
            EmitWithDef(left.Size == X64Size.dword ? X64Opcode.ucomiss : X64Opcode.ucomisd, Use(left), Use(right));

            var setOpcode = op switch
            {
                EqualsEquals => X64Opcode.sete,
                NotEquals => X64Opcode.setne,
                LessThan => X64Opcode.setb,
                LessThanOrEqual => X64Opcode.setbe,
                GreaterThan => X64Opcode.seta,
                GreaterThanOrEqual => X64Opcode.setae,
                _ => throw new NotSupportedException("")
            };

            var byteRes = NewByte();
            Emit(new MirOp(setOpcode, [Def(byteRes)]) { FlagsAccess = MirAccess.Use });
            
            if (op is EqualsEquals or NotEquals or LessThan or LessThanOrEqual)
            {
                bool t = op == NotEquals;
                var mask = NewByte();

                Emit(new MirOp(t ? X64Opcode.setp : X64Opcode.setnp, [Def(mask)]) { FlagsAccess = MirAccess.Use });
                EmitWithDef(t ? X64Opcode.or : X64Opcode.and, UseDef(byteRes), Use(mask));
            }

            ResizeInteger(res, byteRes, false);
        }

        private MirVReg NewByte() => _func.NewVirtualRegister(MirRegBank.Gpr, X64Size.@byte);

        private void SetConstant(MirVReg target, long bits) => Emit(X64Opcode.mov, Def(target), Use(new MirImmediate(bits, target.Size)));
        private void SetFloatConstant(MirVReg target, double val)
        {
            var reg = _func.NewVirtualRegister(MirRegBank.Gpr, target.Size);
            SetConstant(reg, target.Size is X64Size.dword ? BitConverter.SingleToInt32Bits((float)val) : BitConverter.DoubleToInt64Bits(val));
            Emit(target.Size == X64Size.dword ? X64Opcode.movd : X64Opcode.movq, Def(target), Use(reg));
        }
        private void SetBoolean(MirVReg target, X64Opcode opcode)
        {
            var res = target.Size == X64Size.@byte ? target : NewByte();
            Emit(new MirOp(opcode, [Def(res)]) { FlagsAccess = MirAccess.Use });
            if (res != target) ResizeInteger(target, res, false);
        }

        private MirMemory IdxMemory(IrIndexedAddress address, X64Size size, int displacement) => new(Value(address.BaseAddress), size, displacement, AddressIdx(address.Index), address.Step);
        private MirVReg AddressIdx(IrValue idx) => WidenInteger(Value(idx), X64Size.qword, IsSigned(idx.Type));
        private MirVReg WidenInteger(MirVReg val, X64Size size, bool signed)
        {
            if ((int)val.Size >= (int)size) return val;

            var res = _func.NewVirtualRegister(MirRegBank.Gpr, size);
            ResizeInteger(res, val, signed);
            return res;
        }

        private (X64Opcode jump, X64Opcode set) EmitIntegerFlags(IrBinary comparison)
        {
            var left = Value(comparison.Left);
            var right = Value(comparison.Right);
            EmitWithDef(X64Opcode.cmp, Use(left), Use(right));

            bool signed = IsSigned(comparison.Left.Type);
            return comparison.Op switch
            {
                EqualsEquals => (X64Opcode.je, X64Opcode.sete),
                NotEquals => (X64Opcode.jne, X64Opcode.setne),

                LessThan => signed ? (X64Opcode.jl, X64Opcode.setl) : (X64Opcode.jb, X64Opcode.setb),
                LessThanOrEqual => signed ? (X64Opcode.jle, X64Opcode.setle) : (X64Opcode.jbe, X64Opcode.setbe),

                GreaterThan => signed ? (X64Opcode.jg, X64Opcode.setg) : (X64Opcode.ja, X64Opcode.seta),
                GreaterThanOrEqual => signed ? (X64Opcode.jge, X64Opcode.setge) : (X64Opcode.jae, X64Opcode.setae),

                _ => throw new NotSupportedException(""),
            };
        }

        private void ResizeInteger(MirVReg target, MirVReg operand, bool signed)
        {
            if (target.Size == operand.Size) Emit(new MirCopy(target, operand));
            else if ((int)target.Size < (int)operand.Size)
                Emit(X64Opcode.mov, Def(target), Use(View(operand, target.Size)));
            else if (target.Size == X64Size.qword && operand.Size == X64Size.dword)
            {
                if (signed) Emit(X64Opcode.movsxd, Def(target), Use(operand));
                else Emit(X64Opcode.mov, Def(View(target, X64Size.dword)), Use(operand));
            }
            else Emit(signed ? X64Opcode.movsx : X64Opcode.movzx, Def(target), Use(operand));
        }

        private void SaveVariadicRegArgs(int first)
        {
            for (int i = first; i < IntegerArgs.Length; i++)
            {
                var t = new MirIncomingArg(i, X64Size.qword);
                Emit(X64Opcode.mov, Def(t), Use(new MirPhysReg(IntegerArgs[i])));
            }
        }

        private void CountUse(IrValue val) => _uses[val.Id] = _uses.GetValueOrDefault(val.Id) + 1;
        private bool HasOneUse(IrValue val) => _uses.GetValueOrDefault(val.Id) == 1;
        private void AddSlot(IrValue val, int alignment)
        {
            int size = TypeTable.GetTypeSize(val.Type);
            _slots.Add(val.Id, _func.NewStackSlot(size, alignment));
        }

        private MirVReg Value(IrValue val)
        {
            if (_values.TryGetValue(val.Id, out var reg)) return reg;

            var bank = val.Type is FloatTypeSymbol ? MirRegBank.Xmm : MirRegBank.Gpr;
            reg = _func.NewVirtualRegister(bank, (X64Size)TypeTable.GetTypeSize(val.Type));
            _values.Add(val.Id, reg);
            return reg;
        }
        private bool IsSigned(TypeSymbol type) => type switch
        {
            IntegerTypeSymbol integer => integer.IsSigned,
            EnumTypeSymbol @enum => @enum.EnumType.IsSigned,
            _ => false
        };

        private void Emit(X64Opcode opcode, params MirArg[] args) => _block.Instructions.Add(new MirOp(opcode, args));
        private void Emit(MirInstruction instruction) => _block.Instructions.Add(instruction);
        private void EmitLoad(IrLoad load, MirOperand address)
        {
            var val = Value(load.Left);
            Emit(MoveOpcode(val), Def(val), Use(address));
        }
        private void EmitStore(IrStore store, MirOperand address)
        {
            var val = Value(store.Right);
            Emit(MoveOpcode(val), Def(address), Use(val));
        }
        private void EmitWithDef(X64Opcode opcode, params MirArg[] args) => _block.Instructions.Add(new MirOp(opcode, args) { FlagsAccess = MirAccess.Def });
        private void EmitWithUse(X64Opcode opcode, params MirArg[] args) => _block.Instructions.Add(new MirOp(opcode, args) { FlagsAccess = MirAccess.Use });
        private bool IsComparison(Operation op) => op is EqualsEquals or NotEquals or LessThan or LessThanOrEqual or GreaterThan or GreaterThanOrEqual;

        private X64Register RegisterAtSize(X64Register reg, X64Size size)
        {
            int num = ((int)reg - (int)X64Register.rax) % 16;
            var fisrt = size switch
            {
                X64Size.@byte => X64Register.al,
                X64Size.word => X64Register.ax,
                X64Size.dword => X64Register.eax,
                X64Size.qword => X64Register.rax,
                _ => throw new ArgumentOutOfRangeException("Expected <= qword")
            };
            return (X64Register)((int)fisrt + num);
        }
        private MirRegister View(MirVReg reg, X64Size size) => reg.Size == size ? reg : new MirRegView(reg, size);
        private X64Opcode MoveOpcode(MirVReg reg) => reg.Bank is MirRegBank.Gpr ? X64Opcode.mov : reg.Size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd;

        private MirArg Def(MirOperand operand) => new(operand, MirAccess.Def);
        private MirArg Use(MirOperand operand) => new(operand, MirAccess.Use);
        private MirArg UseDef(MirOperand operand) => new(operand, MirAccess.UseDef);

        private MirPhysReg ArgRegister(MirVReg val, int pos) => val.Bank is MirRegBank.Xmm ? new(FloatArgs[pos]) : new(RegisterAtSize(IntegerArgs[pos], val.Size));
        private MirPhysReg ReturnReg(MirVReg val) => val.Bank is MirRegBank.Xmm ? new(X64Register.xmm0) : new(RegisterAtSize(X64Register.rax, val.Size));

    }
}
