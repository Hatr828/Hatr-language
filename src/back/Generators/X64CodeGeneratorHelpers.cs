using Best_language.src.back.Encoders;
using Best_language.src.back.Instructions;
using Best_language.src.front;
using Best_language.src.middle;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Text;

namespace Best_language.src.back.Generators
{
    public partial class X64CodeGenerator
    {
        private void OperationUnaryGen(IrUnary unary)
        {
            X64Register r = GetRegisterSame(unary.Right.Type);
            LoadValue(unary.Right, r);

            switch (unary.Op)
            {
                case Operation.Minus:
                    Emit(new(X64Opcode.neg, X64Operand.Reg(r)));
                    break;
                case Operation.BitNot:
                    Emit(new(X64Opcode.not, X64Operand.Reg(r)));
                    break;
                case Operation.Not:
                    Emit(new(X64Opcode.test,
                         X64Operand.Reg(r),
                         X64Operand.Reg(r)));

                    Emit(new(X64Opcode.sete, X64Operand.Reg(X64Register.al)));

                    Emit(new(X64Opcode.movzx,
                            X64Operand.Reg(X64Register.eax),
                            X64Operand.Reg(X64Register.al)));
                    break;
                case Operation.PlusPlusRight:
                case Operation.PlusPlusLeft:
                    Emit(new(X64Opcode.add,
                         X64Operand.Reg(r),
                         X64Operand.Imm(X64Size.word, 1)));
                    break;
                case Operation.MinusMinusRight:
                case Operation.MinusMinusLeft:
                    Emit(new(X64Opcode.sub,
                         X64Operand.Reg(r),
                         X64Operand.Imm(X64Size.word, 1)));
                    break;
                default:
                    throw new NotImplementedException($"Unsupported unary operation: {unary.Op}");
            }
        }
        private void OperationUnaryFloatGen(IrUnary unary)
        {
            LoadValue(unary.Right, X64Register.xmm0);

            int size = GetSlotSize(unary.Right);
            bool isFloat = size == 4;
            bool increment = false;

            switch (unary.Op)
            {
                case Operation.Minus:
                    long mask = isFloat ? 0x80000000L : long.MinValue;

                    Emit(new(X64Opcode.mov,
                        X64Operand.Reg(X64Register.rax),
                        X64Operand.Imm(X64Size.qword, mask)));

                    Emit(new(isFloat ? X64Opcode.movd : X64Opcode.movq,
                        X64Operand.Reg(X64Register.xmm1),
                        X64Operand.Reg(isFloat ? X64Register.eax : X64Register.rax)));

                    Emit(new(isFloat ? X64Opcode.xorps : X64Opcode.xorpd,
                        X64Operand.Reg(X64Register.xmm0),
                        X64Operand.Reg(X64Register.xmm1)));

                    break;
                case Operation.Not:
                    Emit(new(X64Opcode.xorps,
                       X64Operand.Reg(X64Register.xmm1),
                       X64Operand.Reg(X64Register.xmm1)));

                    Emit(new(isFloat ? X64Opcode.ucomiss : X64Opcode.ucomisd,
                       X64Operand.Reg(X64Register.xmm0),
                       X64Operand.Reg(X64Register.xmm1)));

                    Emit(new(X64Opcode.sete, X64Operand.Reg(X64Register.al)));

                    Emit(new(X64Opcode.setnp, X64Operand.Reg(X64Register.cl)));

                    Emit(new(X64Opcode.and, X64Operand.Reg(X64Register.al), X64Operand.Reg(X64Register.cl)));

                    Emit(new(X64Opcode.movzx, X64Operand.Reg(X64Register.eax), X64Operand.Reg(X64Register.al)));

                    break;
                case Operation.PlusPlusRight:
                case Operation.PlusPlusLeft:
                    increment = true;
                    goto case Operation.MinusMinusRight;

                case Operation.MinusMinusRight:
                case Operation.MinusMinusLeft:
                    long bits = isFloat ? BitConverter.SingleToInt32Bits(1.0f) : BitConverter.DoubleToInt64Bits(1.0);

                    Emit(new(X64Opcode.mov,
                        X64Operand.Reg(X64Register.rax),
                        X64Operand.Imm(X64Size.qword, bits)));

                    Emit(new(isFloat ? X64Opcode.movd : X64Opcode.movq,
                        X64Operand.Reg(X64Register.xmm1),
                        X64Operand.Reg(isFloat ? X64Register.eax : X64Register.rax)));

                    X64Opcode op = increment ? (isFloat ? X64Opcode.addss : X64Opcode.addsd) : (isFloat ? X64Opcode.subss : X64Opcode.subsd);

                    Emit(new(op, X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.xmm1)));

                    break;
                default:
                    throw new NotImplementedException($"Unsupported unary operation: {unary.Op}");
            }
        }
        private void OperationUnaryPointerGen(IrUnary unary)
        {
            switch (unary.Op)
            {
                case Operation.ReferenceOf:
                    (var offset, _) = GetOrCreateSlot(unary.Right);

                    Emit(new(X64Opcode.lea,
                        X64Operand.Reg(X64Register.rax),
                        X64Operand.Mem(X64Register.rbp, -offset, X64Size.qword)));
                    break;
                case Operation.Dereference:
                    LoadValue(unary.Right, X64Register.rax);

                    int res = GetSlotSize(unary.Result);
                    X64Size size = GetX64Size(unary.Result.Type);

                    if (unary.Result.Type is FloatTypeSymbol)
                        Emit(new(res == 4 ? X64Opcode.movss : X64Opcode.movsd,
                            X64Operand.Reg(X64Register.xmm0),
                            X64Operand.Mem(X64Register.rax, -0, size)));
                    else
                        Emit(new(X64Opcode.mov, X64Operand.Reg(GetRegisterSame(res)),
                              X64Operand.Mem(X64Register.rax, -0, size)));
                    break;
                case Operation.Not:
                    LoadValue(unary.Right, X64Register.rax);

                    Emit(new(X64Opcode.test, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.rax)));

                    Emit(new(X64Opcode.sete, X64Operand.Reg(X64Register.al)));

                    Emit(new(X64Opcode.movzx, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.al)));
                    break;
                case Operation.MinusMinusLeft:
                case Operation.PlusPlusLeft:
                case Operation.MinusMinusRight:
                case Operation.PlusPlusRight:
                    var pointer = (PointerTypeSymbol)unary.Right.Type;

                    int step = GetTypeSize(pointer.ElementType);

                    LoadValue(unary.Right, X64Register.rax);

                    bool increment = unary.Op is Operation.PlusPlusRight or Operation.PlusPlusLeft;

                    Emit(new(increment ? X64Opcode.add : X64Opcode.sub,
                        X64Operand.Reg(X64Register.rax),
                        X64Operand.Imm(X64Size.dword, step)));

                    break;
                default:
                    throw new NotImplementedException($"Unsupported unary operation: {unary.Op}");
            }
        }

        private void OperationBinaryPointerGen(IrBinary binary)
        {
            X64Register l = GetRegisterSame(binary.Left.Type);
            X64Register r = GetRegisterSame(binary.Right.Type) + 1;

            bool RightPointer = binary.Right.Type is PointerTypeSymbol;
            bool LeftPointer = binary.Left.Type is PointerTypeSymbol;

            LoadValue(binary.Left, l);
            LoadValue(binary.Right, r);

            switch (binary.Op)
            {
                case Operation.Plus:
                case Operation.Minus:
                    if (LeftPointer && RightPointer)
                    {
                        PointerTypeSymbol tmp = (PointerTypeSymbol)binary.Left.Type;
                        var rax = X64Operand.Reg(X64Register.rax);
                        var left = X64Operand.Reg(l);
                        var right = X64Operand.Reg(r);
                        var divisor = X64Operand.Reg(X64Register.r10);

                        Emit(new(X64Opcode.sub, left, right));
                        Emit(new(X64Opcode.cqo));
                        Emit(new(X64Opcode.mov, divisor, X64Operand.Imm(X64Size.qword, GetTypeSize(tmp.ElementType))));
                        Emit(new(X64Opcode.idiv, divisor));
                        break;
                    }
                    if (LeftPointer)
                    {
                        PointerTypeSymbol tmp = (PointerTypeSymbol)binary.Left.Type;
                        Emit(new(X64Opcode.imul, X64Operand.Reg(r), X64Operand.Reg(r), X64Operand.Imm(X64Size.@byte, GetTypeSize(tmp.ElementType))));
                        Emit(new(GetOpcodeFromOperation(binary.Op), X64Operand.Reg(l), X64Operand.Reg(r)));
                    }
                    else 
                    {
                        PointerTypeSymbol tmp = (PointerTypeSymbol)binary.Right.Type;
                        Emit(new(X64Opcode.imul, X64Operand.Reg(l), X64Operand.Reg(l), X64Operand.Imm(X64Size.@byte, GetTypeSize(tmp.ElementType))));
                        Emit(new(GetOpcodeFromOperation(binary.Op), X64Operand.Reg(r), X64Operand.Reg(l)));
                    }
                    break;

                case >= Operation.LessThan and <= Operation.NotEquals:
                    Compare(GetOpcodeFromOperation(binary.Op), l, r, GetX64Size(binary.Result.Type));
                    break;
                default:
                    throw new NotImplementedException($"Unsupported unary operation: {binary.Op}");
            }
        }
        private void OperationBinaryFloatGen(IrBinary binary)
        {
            LoadValue(binary.Left, X64Register.xmm0);
            LoadValue(binary.Right, X64Register.xmm1);

            int size = GetSlotSize(binary.Left);

            bool isFloat = size == 4;

            switch (binary.Op)
            {
                case >= Operation.PlusEquals and <= Operation.Divide:
                    Emit(new(GetOpcodeFromOperationFloat(binary.Op, isFloat), X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.xmm1)));
                    break;

                case >= Operation.LessThan and <= Operation.NotEquals:
                    CompareFloat(GetOpcodeFromOperationFloat(binary.Op, isFloat), isFloat);
                    break;

                default:
                    throw new NotImplementedException($"Unsupported unary operation: {binary.Op}");
            }
        }
        private void OperationBinaryGen(IrBinary binary)
        {
            X64Register l = GetRegisterSame(binary.Left.Type);
            X64Register r = GetRegisterSame(binary.Left.Type) + 1;

            LoadValue(binary.Left, l);
            LoadValue(binary.Right, r);

            switch (binary.Op)
            {
                case >= Operation.PlusEquals and <= Operation.BitOr:
                    Emit(new(GetOpcodeFromOperation(binary.Op), X64Operand.Reg(l), X64Operand.Reg(r)));
                    break;

                case >= Operation.LessThan and <= Operation.NotEquals when binary.Left.Type is IntegerTypeSymbol { IsSigned: false }:
                    Compare(GetOpcodeFromOperation(binary.Op, true), l, r, GetX64Size(binary.Result.Type));
                    break;

                case >= Operation.LessThan and <= Operation.NotEquals:
                    Compare(GetOpcodeFromOperation(binary.Op), l, r, GetX64Size(binary.Result.Type));
                    break;

                case Operation.Divide when binary.Left.Type is IntegerTypeSymbol { IsSigned: false }:
                    Emit(new(X64Opcode.xor, X64Operand.Reg(X64Register.edx), X64Operand.Reg(X64Register.edx)));
                    Emit(new(X64Opcode.div, X64Operand.Reg(r)));
                    break;

                case Operation.Divide:
                    Emit(new(GetConvertor(l)));
                    Emit(new(X64Opcode.idiv, X64Operand.Reg(r)));
                    break;

                case Operation.DivisionRem when binary.Left.Type is IntegerTypeSymbol { IsSigned: false }:
                    Emit(new(X64Opcode.xor, X64Operand.Reg(X64Register.edx), X64Operand.Reg(X64Register.edx)));
                    Emit(new(X64Opcode.div, X64Operand.Reg(r)));
                    Emit(new(X64Opcode.mov, X64Operand.Reg(l), X64Operand.Reg(l + 2)));
                    break;

                case Operation.DivisionRem:
                    Emit(new(GetConvertor(l)));
                    Emit(new(X64Opcode.idiv, X64Operand.Reg(r)));
                    Emit(new(X64Opcode.mov, X64Operand.Reg(l), X64Operand.Reg(l + 2)));
                    break;
                case Operation.LeftShift:
                    Emit(new(X64Opcode.shl,
                             X64Operand.Reg(l),
                             X64Operand.Reg(X64Register.cl)));
                    break;

                case Operation.RightShift when binary.Left.Type is IntegerTypeSymbol { IsSigned: false }:
                    Emit(new(X64Opcode.shr, X64Operand.Reg(l), X64Operand.Reg(X64Register.cl)));
                    break;

                case Operation.RightShift:
                    Emit(new(X64Opcode.sar, X64Operand.Reg(l), X64Operand.Reg(X64Register.cl)));
                    break;

                default:
                    throw new NotImplementedException($"Unsupported unary operation: {binary.Op}");
            }
        }
        private void OperationBinaryGen128(IrBinary binary)
        {
            if (binary.Op is Operation.LeftShift or Operation.RightShift)
            {
                OperationShiftGen128(binary);
                return;
            }

            if (binary.Op is Operation.Divide or Operation.DivisionRem or Operation.DivideEquals or Operation.DivisionRemEquals)
            {
                OperationDivRem128(binary);
                return;
            }

            LoadValue128(binary.Left, X64Register.rax, X64Register.rdx);
            LoadValue128(binary.Right, X64Register.r8, X64Register.r9);

            var lowLeft = X64Operand.Reg(X64Register.rax);
            var highLeft = X64Operand.Reg(X64Register.rdx);
            var lowRight = X64Operand.Reg(X64Register.r8);
            var highRight = X64Operand.Reg(X64Register.r9);

            switch (binary.Op)
            {
                case Operation.Multiply or Operation.MultiplyEquals:
                    var cross = X64Operand.Reg(X64Register.r10);

                    Emit(new(X64Opcode.mov, cross, lowLeft));
                    Emit(new(X64Opcode.imul, cross, highRight));
                    Emit(new(X64Opcode.imul, highLeft, lowRight));
                    Emit(new(X64Opcode.add, cross, highLeft));

                    Emit(new(X64Opcode.mul, lowRight));
                    Emit(new(X64Opcode.add, highLeft, cross));
                    break;

                case >= Operation.PlusEquals and <= Operation.BitOr:
                    var lowOpcode = GetOpcodeFromOperation(binary.Op);
                    var highOpcode = GetHighOpcode(lowOpcode);

                    Emit(new(lowOpcode, lowLeft, lowRight));
                    Emit(new(highOpcode, highLeft, highRight));
                    break;

                case >= Operation.LessThan and <= Operation.NotEquals:
                    bool unsigned = binary.Left.Type is IntegerTypeSymbol { IsSigned: false };
                    var compareLow = X64Operand.Label($"cmp128_low_{_idx}");
                    var done = X64Operand.Label($"cmp128_done_{_idx}");
                    var al = X64Operand.Reg(X64Register.al);

                    Emit(new(X64Opcode.cmp, highLeft, highRight));
                    Emit(new(X64Opcode.jz, compareLow));

                    Emit(new(GetOpcodeFromOperation(binary.Op, unsigned), al));
                    Emit(new(X64Opcode.jmp, done));

                    Emit(new(X64Opcode.label, compareLow));
                    Emit(new(X64Opcode.cmp, lowLeft, lowRight));
                    Emit(new(GetOpcodeFromOperation(binary.Op, true), al));

                    Emit(new(X64Opcode.label, done));
                    Emit(new(X64Opcode.movzx, X64Operand.Reg(X64Register.eax), al));
                    break;

                default:
                    throw new NotImplementedException($"Unsupported unary operation: {binary.Op}");
            }
        }

        private void OperationDivRem128(IrBinary binary)
        {
            LoadValue128(binary.Left, X64Register.rax, X64Register.rdx);
            LoadValue128(binary.Right, X64Register.r8, X64Register.r9);

            var low = X64Operand.Reg(X64Register.rax);
            var high = X64Operand.Reg(X64Register.rdx);
            var divisorLow = X64Operand.Reg(X64Register.r8);
            var divisorHigh = X64Operand.Reg(X64Register.r9);
            var remainderLow = X64Operand.Reg(X64Register.r10);
            var remainderHigh = X64Operand.Reg(X64Register.r11);
            var rcx = X64Operand.Reg(X64Register.rcx);
            var ecx = X64Operand.Reg(X64Register.ecx);

            bool isRemainderOp = binary.Op is Operation.DivisionRem or Operation.DivisionRemEquals;
            bool signed = binary.Left.Type is IntegerTypeSymbol { IsSigned: true };

            var (slot, _) = GetOrCreateSlot(binary.Result);
            var signSlot = X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword);

            if (signed)
            {
                Emit(new(X64Opcode.mov, rcx, high));
                if (!isRemainderOp) Emit(new(X64Opcode.xor, rcx, divisorHigh));
                Emit(new(X64Opcode.mov, signSlot, rcx));

                NegateIfNeg(low, high, "left_r");
                NegateIfNeg(divisorLow, divisorHigh, "right_r");
            }

            var loop = X64Operand.Label($"div128_loop_{_idx}");
            var setBit = X64Operand.Label($"div128_set_bit_{_idx}");
            var next = X64Operand.Label($"div128_next_{_idx}");

            Emit(new(X64Opcode.xor, remainderLow, remainderLow));
            Emit(new(X64Opcode.xor, remainderHigh, remainderHigh));
            Emit(new(X64Opcode.mov, ecx, X64Operand.Imm(X64Size.dword, 128)));

            Emit(new(X64Opcode.label, loop));
            Emit(new(X64Opcode.add, low, low));
            Emit(new(X64Opcode.adc, high, high));
            Emit(new(X64Opcode.adc, remainderLow, remainderLow));
            Emit(new(X64Opcode.adc, remainderHigh, remainderHigh));

            Emit(new(X64Opcode.sub, remainderLow, divisorLow));
            Emit(new(X64Opcode.sbb, remainderHigh, divisorHigh));
            Emit(new(X64Opcode.jnz, setBit));

            Emit(new(X64Opcode.add, remainderLow, divisorLow));
            Emit(new(X64Opcode.adc, remainderHigh, divisorHigh));
            Emit(new(X64Opcode.jmp, next));

            Emit(new(X64Opcode.label, setBit));
            Emit(new(X64Opcode.or, ecx, X64Operand.Imm(X64Size.@byte, 1)));

            Emit(new(X64Opcode.label, next));
            Emit(new(X64Opcode.sub, ecx, X64Operand.Imm(X64Size.@byte, 1)));
            Emit(new(X64Opcode.jnz, loop));

            if (isRemainderOp)
            {
                Emit(new(X64Opcode.mov, low, remainderLow));
                Emit(new(X64Opcode.mov, high, remainderHigh));
            }

            if (signed) NegateIfNeg(low, high, $"div128_res_{_idx}", signSlot);

            void NegateIfNeg(X64Operand valLow, X64Operand valHigh, string label, X64Operand? savedSign = null)
            {
                var done = X64Operand.Label($"div128_{label}_{_idx}");
                Emit(new(X64Opcode.mov, rcx, savedSign ?? valHigh));
                Emit(new(X64Opcode.shr, rcx, X64Operand.Imm(X64Size.@byte, 63)));
                Emit(new(X64Opcode.jz, done));

                Emit(new(X64Opcode.xor, ecx, ecx));
                Emit(new(X64Opcode.neg, valLow));
                Emit(new(X64Opcode.adc, valHigh, rcx));
                Emit(new(X64Opcode.neg, valHigh));

                Emit(new(X64Opcode.label, done));
            }
        }

        private void OperationShiftGen128(IrBinary binary)
        {
            LoadValue128(binary.Left, X64Register.rax, X64Register.rdx);
            LoadValue(binary.Right, X64Register.ecx);

            var low = X64Operand.Reg(X64Register.rax);
            var high = X64Operand.Reg(X64Register.rdx);
            var eax = X64Operand.Reg(X64Register.eax);
            var edx = X64Operand.Reg(X64Register.edx);
            var count = X64Operand.Reg(X64Register.cl);

            bool shifhLeft = binary.Op is Operation.LeftShift;
            bool signed = binary.Left.Type is IntegerTypeSymbol { IsSigned: false };
            var rightShift = signed ? X64Opcode.sar : X64Opcode.shr;

            var wide = X64Operand.Label($"shift_128_wide_{_idx}");
            var done = X64Operand.Label($"shift_128_done_{_idx}");

            Emit(new(X64Opcode.test, count, X64Operand.Imm(X64Size.@byte, 64)));
            Emit(new(X64Opcode.jnz, wide));

            if (shifhLeft)
            {
                Emit(new(X64Opcode.shld, high, low, count));
                Emit(new(X64Opcode.shl, low, count));
            }
            else
            {
                Emit(new(X64Opcode.shrd, low, high, count));
                Emit(new(rightShift, high, count));
            }

            Emit(new(X64Opcode.jmp, done));
            Emit(new(X64Opcode.label, wide));

            if (shifhLeft)
            {
                Emit(new(X64Opcode.mov, high, low));
                Emit(new(X64Opcode.shl, high, count));
                Emit(new(X64Opcode.xor, eax, eax));
            }
            else
            {
                Emit(new(X64Opcode.mov, low, high));
                Emit(new(rightShift, low, count));

                if (signed) Emit(new(X64Opcode.sar, high, X64Operand.Imm(X64Size.@byte, 63)));
                else Emit(new(X64Opcode.xor, edx, edx));
            }

            Emit(new(X64Opcode.label, done));
        }

        private static X64Opcode GetOpcodeFromOperation(Operation op, bool unsigned = false) => op switch
        {
            Operation.PlusEquals or Operation.Plus => X64Opcode.add,
            Operation.MinusEquals or Operation.Minus => X64Opcode.sub,
            Operation.MultiplyEquals or Operation.Multiply => X64Opcode.imul,
            Operation.BitAndEquals or Operation.BitAnd => X64Opcode.and,
            Operation.BitOrEquals or Operation.BitOr => X64Opcode.or,
            Operation.BitXorEquals or Operation.BitXor => X64Opcode.xor,

            Operation.GreaterThan => unsigned ? X64Opcode.seta : X64Opcode.setg,
            Operation.GreaterThanOrEqual => unsigned ? X64Opcode.setae : X64Opcode.setge,
            Operation.LessThan => unsigned ? X64Opcode.setb : X64Opcode.setl,
            Operation.LessThanOrEqual => unsigned ? X64Opcode.setbe : X64Opcode.setle,
            Operation.NotEquals => X64Opcode.setne,
            Operation.EqualsEquals => X64Opcode.sete,

            _ => throw new NotImplementedException()
        };

        private static X64Opcode GetHighOpcode(X64Opcode op) => op switch
        {
            X64Opcode.add => X64Opcode.adc,
            X64Opcode.sub => X64Opcode.sbb,
            X64Opcode.and or X64Opcode.xor or X64Opcode.or => op,

            _ => throw new NotImplementedException()
        };

        private static X64Opcode GetOpcodeFromOperationFloat(Operation op, bool isFloat) => op switch
        {
            Operation.PlusEquals or Operation.Plus => isFloat ? X64Opcode.addss : X64Opcode.addsd,
            Operation.MinusEquals or Operation.Minus => isFloat ? X64Opcode.subss : X64Opcode.subsd,
            Operation.MultiplyEquals or Operation.Multiply => isFloat ? X64Opcode.mulss : X64Opcode.mulsd,
            Operation.DivideEquals or Operation.Divide => isFloat ? X64Opcode.divss : X64Opcode.divsd,

            Operation.GreaterThan => X64Opcode.seta,
            Operation.GreaterThanOrEqual => X64Opcode.setae,
            Operation.LessThan => X64Opcode.setb,
            Operation.LessThanOrEqual => X64Opcode.setbe,
            Operation.NotEquals => X64Opcode.setne,
            Operation.EqualsEquals => X64Opcode.sete,

            _ => throw new NotImplementedException()
        };

        private void ULongToFloatConversion(IrConversion conversion, int leftSize)
        {
            string suffix = Guid.NewGuid().ToString("N");
            string smallLabel = $"u64_fp_u64_{suffix}";
            string endLabel = $"u64_to_fp_end_{suffix}";

            var convertOpcode = leftSize == 4 ? X64Opcode.cvtsi2ss : X64Opcode.cvtsi2sd;

            LoadValue(conversion.Right, X64Register.rax);

            Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.rcx), X64Operand.Reg(X64Register.rax)));

            Emit(new(X64Opcode.shr, X64Operand.Reg(X64Register.rcx), X64Operand.Imm(X64Size.@byte, 63)));

            Emit(new(X64Opcode.test, X64Operand.Reg(X64Register.rcx), X64Operand.Reg(X64Register.rcx)));

            Emit(new(X64Opcode.jz, X64Operand.Label(smallLabel)));

            Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.rcx), X64Operand.Reg(X64Register.rax)));

            Emit(new(X64Opcode.and, X64Operand.Reg(X64Register.rcx), X64Operand.Imm(X64Size.@byte, 1)));

            Emit(new(X64Opcode.shr, X64Operand.Reg(X64Register.rax), X64Operand.Imm(X64Size.@byte, 1)));

            Emit(new(X64Opcode.or, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.rcx)));

            Emit(new(convertOpcode, X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.rax)));

            Emit(new(leftSize == 4 ? X64Opcode.addss : X64Opcode.addsd,
                X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.xmm0)));

            Emit(new(X64Opcode.jmp, X64Operand.Label(endLabel)));

            Emit(new(X64Opcode.label, X64Operand.Label(smallLabel)));

            Emit(new(convertOpcode, X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.rax)));

            Emit(new(X64Opcode.label, X64Operand.Label(endLabel)));

            var destination = GetOrCreateSlot(conversion.Left);

            Emit(new(leftSize == 4 ? X64Opcode.movss : X64Opcode.movsd,
                X64Operand.Mem(X64Register.rbp, -destination.Item1, destination.Item2), X64Operand.Reg(X64Register.xmm0)));
        }
        private void FloatToUlongConversion(IrConversion conversion, int rightSize)
        {
            string suffix = Guid.NewGuid().ToString("N");
            string smallLabel = $"fp_to_u64_{suffix}";
            string endLabel = $"fp_to_u64_end_{suffix}";

            var convertOpcode = rightSize == 4 ? X64Opcode.cvttss2si : X64Opcode.cvttsd2si;

            LoadValue(conversion.Right, X64Register.xmm0);

            if (rightSize == 4)
            {
                Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.eax), X64Operand.Imm(X64Size.dword, 0x5F000000)));

                Emit(new(X64Opcode.movd, X64Operand.Reg(X64Register.xmm1), X64Operand.Reg(X64Register.eax)));
            }
            else
            {
                Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.rax), X64Operand.Imm(X64Size.qword, 0x43E0000000000000L)));

                Emit(new(X64Opcode.movq, X64Operand.Reg(X64Register.xmm1), X64Operand.Reg(X64Register.rax)));
            }

            Emit(new(rightSize == 4 ? X64Opcode.ucomiss : X64Opcode.ucomisd,
                X64Operand.Reg(X64Register.xmm0),
                X64Operand.Reg(X64Register.xmm1)));

            Emit(new(X64Opcode.setae, X64Operand.Reg(X64Register.al)));

            Emit(new(X64Opcode.test, X64Operand.Reg(X64Register.al), X64Operand.Reg(X64Register.al)));

            Emit(new(X64Opcode.jz, X64Operand.Label(smallLabel)));

            Emit(new(rightSize == 4 ? X64Opcode.subss : X64Opcode.subsd,
                X64Operand.Reg(X64Register.xmm0),
                X64Operand.Reg(X64Register.xmm1)));

            Emit(new(convertOpcode, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.xmm0)));

            Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.rcx), X64Operand.Imm(X64Size.qword, long.MinValue)));

            Emit(new(X64Opcode.or, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.rcx)));

            Emit(new(X64Opcode.jmp, X64Operand.Label(endLabel)));

            Emit(new(X64Opcode.label, X64Operand.Label(smallLabel)));

            Emit(new(convertOpcode, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.xmm0)));

            Emit(new(X64Opcode.label, X64Operand.Label(endLabel)));

            var destination = GetOrCreateSlot(conversion.Left);

            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -destination.Item1, destination.Item2), X64Operand.Reg(X64Register.rax)));
        }

        private void Compare(X64Opcode op, X64Register l, X64Register r, X64Size resSize)
        {
            Emit(new(X64Opcode.cmp,
                X64Operand.Reg(l),
                X64Operand.Reg(r)));

            Emit(new(op, X64Operand.Reg(X64Register.al)));

            if (resSize != X64Size.@byte)
            {
                Emit(new(X64Opcode.movzx,
                    X64Operand.Reg(X64Register.eax),
                    X64Operand.Reg(X64Register.al)));
            }
        }
        private void CompareFloat(X64Opcode op, bool isFloat)
        {
            Emit(new(isFloat ? X64Opcode.ucomiss : X64Opcode.ucomisd,
                X64Operand.Reg(X64Register.xmm0),
                X64Operand.Reg(X64Register.xmm1)));

            Emit(new(op, X64Operand.Reg(X64Register.al)));

            if (op is X64Opcode.setne or X64Opcode.setb or X64Opcode.setbe)
            {
                Emit(new(X64Opcode.setnp, X64Operand.Reg(X64Register.cl)));

                Emit(new(X64Opcode.and,
                    X64Operand.Reg(X64Register.al),
                    X64Operand.Reg(X64Register.cl)));
            }
            else if (op is X64Opcode.setne)
            {
                Emit(new(X64Opcode.setp, X64Operand.Reg(X64Register.cl)));

                Emit(new(X64Opcode.or,
                    X64Operand.Reg(X64Register.al),
                    X64Operand.Reg(X64Register.cl)));
            }

            Emit(new(X64Opcode.movzx,
                X64Operand.Reg(X64Register.eax),
                X64Operand.Reg(X64Register.al)));
        }

        private void LoadValue128(IrValue value, X64Register low, X64Register high)
        {
            var (slot, _) = GetSlot(value);

            Emit(new(X64Opcode.mov, X64Operand.Reg(low), X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword)));
            Emit(new(X64Opcode.mov, X64Operand.Reg(high), X64Operand.Mem(X64Register.rbp, -slot + 8, X64Size.qword)));
        }

        private void LoadValue(IrValue value, X64Register register)
        {
            if (_locals.TryGetValue(value, out (int slot, X64Size size) val))
                if (register >= X64Register.xmm0 && register <= X64Register.xmm15)
                    Emit(new(val.size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd,
                       X64Operand.Reg(register),
                       X64Operand.Mem(X64Register.rbp, -val.slot, val.size)));
                else
                    Emit(new(X64Opcode.mov,
                        X64Operand.Reg(register),
                        X64Operand.Mem(X64Register.rbp, -val.slot, val.size)));
            else if (_constants.TryGetValue(value, out (ulong val, TypeSymbol type) constant))
            {
                if (constant.type is IntegerTypeSymbol or BoolTypeSymbol)
                {
                    Emit(new(X64Opcode.mov,
                        X64Operand.Reg(register),
                        X64Operand.Imm(GetX64Size(constant.type), (long)constant.val)));
                }
                else throw new ArgumentException("");
            }
            else if (_constantsFP.TryGetValue(value, out (double val, TypeSymbol type) constantFP))
            {
                if (constantFP.type is FloatTypeSymbol)
                {
                    long bits = BitConverter.DoubleToInt64Bits(constantFP.val);

                    Emit(new(X64Opcode.mov,
                        X64Operand.Reg(X64Register.rax),
                        X64Operand.Imm(X64Size.qword, bits)));

                    Emit(new(X64Opcode.movq,
                        X64Operand.Reg(register),
                        X64Operand.Reg(X64Register.rax)));
                }
                else throw new ArgumentException("");
            }
            else
                throw new InvalidOperationException($"Unknown IR value: {value}");
        }

        private static readonly X64Register[][] AsmRegisters = [

        ];


        private void GenInlineAsm(IrInlineAsm asm)
        {
            uint freeRegs = 0xF07; // OR of (1u << x) for x in { 0, 1, 2, 8, 9, 10, 11}

            foreach (var binding in asm.Bindings)
            {
                if (binding.FixedReg is not X64Register @fixed) continue;

                uint bit = 1u << X64Encoder.GetRegisterCode(@fixed);
                freeRegs &= ~bit;
            }

            var regs = new X64Register[asm.Bindings.Length];

            for (int i = 0; i < asm.Bindings.Length; i++)
            {
                var binding = asm.Bindings[i];
                var val = binding.input ?? binding.output ?? throw new ArgumentException("");

                int code;
                if (binding.FixedReg is X64Register @fixed) code = X64Encoder.GetRegisterCode(@fixed);
                else
                {
                    if (freeRegs is 0) throw new ArgumentException("Too many inline asm register operands");

                    code = BitOperations.TrailingZeroCount(freeRegs);
                    freeRegs &= ~(1u << code);
                }

                regs[i] = (X64Register)((int)GetRegisterSame(GetX64Size(val.Type)) + code);
            }

            for (int i = 0; i < asm.Bindings.Length; i++)
            {
                if (asm.Bindings[i].input is IrValue input) LoadValue(input, regs[i]);
            }

            foreach (var instruction in asm.Instructions) EmitAsmInstruction(instruction, regs);

            for (int i = 0; i < asm.Bindings.Length; i++)
            {
                if (asm.Bindings[i].output is not IrValue output) continue;

                var (slot, size) = GetOrCreateSlot(output);

                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, size), X64Operand.Reg(regs[i])));
            }
        }

        private void EmitAsmInstruction(AsmTemplate template, X64Register[] regs)
        {
            var opcode = template.Opcode;
            var reqSize = template.Size;
            var operands = new X64Operand[template.Operands.Length];

            for (int i = 0; i < operands.Length; i++)
            {
                var operand = template.Operands[operands.Length - 1 - i];

                if (operand.Register is { } reg)
                {
                    operands[i] = X64Operand.Reg(ResolveReg(reg));
                }
                else if (operand.Address is { } address)
                {
                    var baseReg = ResolveReg(address.Base);
                    operands[i] = X64Operand.Mem(baseReg, address.Displacement, reqSize);
                }
                else
                {
                    operands[i] = operand.Value;
                }
            }

            var instruction = new X64Instruction(opcode, operands);

            if (opcode is X64Opcode.label)
            {
                Emit(instruction);
                return;
            }

            var (form, size) = X64Encoder.FindForm(instruction, reqSize) ?? throw new ArgumentException("No matching encoding for asm");

            for (int i = 0; i < operands.Length; i++)
            {
                if (operands[i] is not { Kind: X64ValueKind.Memory, Size: X64Size.none }) continue;

                var memSize = form.Operands[i].Size;
                if (memSize is X64Size.operand) memSize = (X64Size)size;

                operands[i] = operands[i] with { Size = memSize };
            }

            Emit(instruction);

            X64Register ResolveReg(AsmRegister reg) => reg.Binding is int idx ? regs[idx] : reg.Register;
        }

        private void ResolveGlobalVariable(IrGlobal global)
        {
            int offset = AlignUp(_fixups.globalData.Count, GetTypeAlignment(global.Type));

            while (_fixups.globalData.Count < offset) _fixups.globalData.Add(0);

            _fixups.dataOffsets.Add(global.Name, offset);

            _fixups.globalData.AddRange(global.Data);
        }

        private (int, X64Size) CreateSlot(IrValue value, int alignment = 1)
        {
            if (_locals.TryGetValue(value, out (int, X64Size) val))
                throw new ArgumentException($"slot already exist for {value}");

            int size = GetSlotSize(value);
            X64Size x64Size = GetX64Size(size);

            _localOffset = AlignUp((_localOffset + size), alignment);
            _locals.Add(value, (_localOffset, x64Size));
            return (_localOffset, x64Size);
        }
        private (int, X64Size) GetOrCreateSlot(IrValue value)
        {
            if (_locals.TryGetValue(value, out (int, X64Size) val))
                return val;

            int size = GetSlotSize(value);
            X64Size x64Size = GetX64Size(size);

            _localOffset += size;
            _locals.Add(value, (_localOffset, x64Size));
            return (_localOffset, x64Size);
        }
        private (int, X64Size) GetSlot(IrValue value)
        {
            if (_locals.TryGetValue(value, out (int, X64Size) val))
                return val;

            throw new ArgumentException($"Unknown slot fot {value}");
        }

        private static int GetSlotSize(IrValue value) => value.Type switch
        {
            BoolTypeSymbol => 1,
            IntegerTypeSymbol type => (int)type.Size,
            FloatTypeSymbol type => (int)type.Size,
            PointerTypeSymbol => 8,
            FunctionTypeSymbol => 8,
            EnumTypeSymbol => 4,
            StructTypeSymbol st => st.Size,
            ArrayTypeSymbol type => checked((int)type.Size * GetTypeSize(type.Type)),
            UnionTypeSymbol union => union.Size,
            _ => throw new ArgumentException("")
        };

        private static X64Size GetX64Size(TypeSymbol type) => type switch
        {
            BoolTypeSymbol => (X64Size)1,
            IntegerTypeSymbol tmp => (X64Size)tmp.Size,
            FloatTypeSymbol tmp => (X64Size)tmp.Size,
            PointerTypeSymbol => (X64Size)8,
            FunctionTypeSymbol => (X64Size)8,
            EnumTypeSymbol => (X64Size)4,
            FieldType f => GetX64Size(f.Type),
            _ => throw new ArgumentException("")
        };
        private static X64Size GetX64Size(int slot) => slot switch
        {
            1 => X64Size.@byte,
            2 => X64Size.word,
            4 => X64Size.dword,
            8 => X64Size.qword,
            _ => X64Size.custom,
        };
        private static int GetTypeSize(TypeSymbol type) => type switch
        {
            BoolTypeSymbol => 1,
            FloatTypeSymbol @float => (int)@float.Size,
            IntegerTypeSymbol integer => (int)integer.Size,
            ArrayTypeSymbol arr => GetTypeSize(arr.Type) * arr.Size,
            StructTypeSymbol st => st.Size,
            PointerTypeSymbol => 8,

            _ => throw new NotImplementedException(),
        };

        private static int GetTypeAlignment(TypeSymbol type) => type switch
        {
            IntegerTypeSymbol or FloatTypeSymbol or BoolTypeSymbol or PointerTypeSymbol => GetTypeSize(type),
            ArrayTypeSymbol arr => GetTypeAlignment(arr.Type),
            StructTypeSymbol st => st.Alignment,
            UnionTypeSymbol union => union.Alignment,
            _ => throw new NotImplementedException(""),
        };
        private static X64Register GetRegisterSame(int size) => size switch
        {
            1 => X64Register.al,
            2 => X64Register.ax,
            4 => X64Register.eax,
            8 => X64Register.rax,
            _ => throw new ArgumentException("")
        };
        private static X64Register GetRegisterSame(TypeSymbol type) => type switch
        {
            BoolTypeSymbol => X64Register.al,
            IntegerTypeSymbol tmp => GetRegisterSame((int)tmp.Size),
            FloatTypeSymbol tmp => GetRegisterSame((int)tmp.Size),
            PointerTypeSymbol => X64Register.rax,
            _ => throw new ArgumentException("")
        };
        private static X64Register GetRegisterSame(IrValue value) => value.Type switch
        {
            BoolTypeSymbol => X64Register.al,
            IntegerTypeSymbol type => GetRegisterSame((int)type.Size),
            FloatTypeSymbol type => GetRegisterSame((int)type.Size),
            PointerTypeSymbol => X64Register.rax,
            _ => throw new ArgumentException("")
        };
        private static X64Register GetRegisterSame(X64Size size) => size switch
        {
            X64Size.@byte => X64Register.al,
            X64Size.word => X64Register.ax,
            X64Size.dword => X64Register.eax,
            X64Size.qword => X64Register.rax,
            _ => throw new ArgumentException("")
        };

        private static X64Register GetRegister(X64Size size) => size switch
        {
            X64Size.@byte => X64Register.r8b,
            X64Size.word => X64Register.cx,
            X64Size.dword => X64Register.edx,
            X64Size.qword => X64Register.rax,
            _ => throw new ArgumentException("")
        };

        private static X64Register GetFloatParamRegister(int idx) => idx switch
        {
            0 => X64Register.xmm0,
            1 => X64Register.xmm1,
            2 => X64Register.xmm2,
            3 => X64Register.xmm3,
            _ => throw new ArgumentException("Expected _idx < 4"),
        };

        private static X64Opcode GetConvertor(X64Register reg) => X64Operand.GetSize(reg) switch
        {
            X64Size.qword => X64Opcode.cqo,
            X64Size.dword => X64Opcode.cdq,
            X64Size.word => X64Opcode.cwd,
            X64Size.@byte => X64Opcode.cbw,
            _ => throw new NotSupportedException()
        };
        private static X64Register GetIntegerParamRegister(int idx, X64Size size)
        {
            ReadOnlySpan<X64Register> registers = size switch
            {
                X64Size.@byte => [X64Register.al, X64Register.dl, X64Register.r8b, X64Register.r9b],
                X64Size.word => [X64Register.cx, X64Register.dx, X64Register.r8w, X64Register.r9w],
                X64Size.dword => [X64Register.ecx, X64Register.edx, X64Register.r8d, X64Register.r9d],
                X64Size.qword => [X64Register.rcx, X64Register.rdx, X64Register.r8, X64Register.r9],
                _ => throw new ArgumentException("Unknown size"),
            };

            return registers[idx]; 
        }

        private void Emit(X64Instruction instruction)
        {
            _instructions.Add(instruction);
        }

        private static int AlignUp(int val, int alignment) => checked(val + alignment - 1) & ~(alignment - 1);
        private void AppendStartFunc()
        {
            Emit(new(X64Opcode.label, X64Operand.Label("start")));
            Emit(new(X64Opcode.sub, X64Operand.Reg(X64Register.rsp), X64Operand.Imm(X64Size.dword, 40)));

            Emit(new(X64Opcode.call, X64Operand.Label("main")));

            Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.ecx), X64Operand.Reg(X64Register.eax)));

            Emit(new(X64Opcode.call, X64Operand.Symbol("ExitProcess")));

            _fixups.imports.Add("ExitProcess");
        }

        private void FuncEpilogue()
        {
            int offset = AlignUp(_localOffset, 16);

            _instructions[_stackFixup].Operands[1] = X64Operand.Imm(X64Size.@byte, offset);

            Emit(new(X64Opcode.label, X64Operand.Label(_funcEpilogue)));

            if (offset > 0)
                Emit(new(X64Opcode.add,
                  X64Operand.Reg(X64Register.rsp),
                  X64Operand.Imm(X64Size.dword, offset)));

            Emit(new(X64Opcode.pop, X64Operand.Reg(X64Register.rbp)));

            Emit(new(X64Opcode.ret));
        }
    }
}
