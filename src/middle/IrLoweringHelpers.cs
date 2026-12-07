using Best_language.src.back.Instructions;
using Best_language.src.front;
using System.Buffers.Binary;
using System.Diagnostics;
using System.IO.IsolatedStorage;
using System.Net;

namespace Best_language.src.middle
{
    public partial class IrLowering
    {
        private IrValue EmitConstant(ulong value, TypeSymbol type)
        {
            var result = NewIrValue(type);
            Emit(new IrConstant(result, value, type));
            return result;
        }
        private IrValue EmitConstant(double value, TypeSymbol type)
        {
            var result = NewIrValue(type);
            Emit(new IrFloatConstant(result, value, type));
            return result;
        }
        private IrValue EmitConstant(List<IrValue> right, TypeSymbol type)
        {
            var result = NewIrValue(type);
            Emit(new IrArrayConstant(result, right, type));
            return result;
        }

        private IrValue EmitCopy(IrValue source)
        {
            var result = NewIrValue(source.Type);
            Emit(new IrVariable(result, source));
            return result;
        }

        private void Emit(IrInstruction instruction)
        {
            _currentProgram.Instructions.Add(instruction);
        }
        private IrValue ResolveVariable(VariableSymbol variable)
        {
            if (_variables.TryGetValue(variable, out var value))
                return value;

            throw new InvalidOperationException($"Unknown variable: '{variable.Name}'.");
        }

        private IrValue ConvertIrValue(IrValue val, TypeSymbol targetType)
        {
            if (val.Type == targetType) return val;

            var res = NewIrValue(targetType);
            Emit(new IrConversion(res, val));
            return res;
        }

        private IrValue LowerStruct(BoundExpression ex, StructTypeSymbol type)
        {
            if (ex is BoundAssignmentExpression) return LowerExpression(ex);

            var (right, rightOffset) = LowerAddress(ex);

            var left = NewIrValue(type);
            var res = NewIrValue(_typeTable.GetPointer(type));

            Emit(new IrUnary(Operation.ReferenceOf, left, res));
            Emit(new IrCopyAggregate(res, 0, right, rightOffset, type.Size));
            return res;
        }

        private (IrValue address, int offset) LowerAddress(BoundExpression expression)
        {
            switch (expression)
            {
                case BoundVariableExpression variable when _fixups.globalVariables.TryGetValue(variable.Variable.Name, out var irGlobal):
                    {
                        var address = NewIrValue(_typeTable.GetPointer(irGlobal.Type));
                        Emit(new IrGlobalAddress(address, irGlobal.Name));
                        return (address, 0);
                    }
                case BoundVariableExpression variable:
                    {
                        var storage = ResolveVariable(variable.Variable);
                        var address = NewIrValue(_typeTable.GetPointer(variable.Type));

                        Emit(new IrUnary(Operation.ReferenceOf, storage, address));
                        return (address, 0);
                    }
                case BoundUnaryExpression { Op: Operation.Dereference } unary:
                    {
                        return (LowerExpression(unary.Right), 0);
                    }
                case BoundFunctionExpression function:
                    {
                        var res = NewIrValue(_typeTable.GetPointer(function.Type));
                        Emit(new IrLoadFunc(function.FuncType.Name, res, function.IsImport));
                        return (res, 0);
                    }

                case BoundMemberAccessExpression member:
                    {
                        var (baseAddress, offset) = LowerAddress(member.Target);
                        return (baseAddress, offset + member.Field.Offset); 
                    }
                case BoundArrayAccessExpression arrayAccess:
                    {
                        IrValue baseAddress;
                        int baseOffset = 0;

                        if (arrayAccess.Target.Type is ArrayTypeSymbol)
                        {
                            (baseAddress, baseOffset) = LowerAddress(arrayAccess.Target);
                        }
                        else
                        {
                            baseAddress = LowerExpression(arrayAccess.Target);
                        }

                        var idx = LowerExpression(arrayAccess.Idx);

                        if (TypeTable.GetTypeSize(idx.Type) < 8)
                        {
                            var idx64 = NewIrValue(_typeTable.Int64);
                            Emit(new IrConversion(idx64, idx));
                            idx = idx64;
                        }

                        int sizeOf = TypeTable.GetTypeSize(arrayAccess.Type);
                        var elAddress = NewIrValue(_typeTable.GetPointer(arrayAccess.Type));

                        Emit(new IrIndexedAddress(elAddress, baseAddress, idx, sizeOf));
                        return (elAddress, baseOffset);
                    }

                default: throw new InvalidOperationException($"Cannot take address of {expression}");
            }
        }

        private (string name, int offset) LowerGLobalAddress(BoundExpression expression)
        {
            switch (expression)
            {
                case BoundVariableExpression variable when _fixups.globalVariables.TryGetValue(variable.Variable.Name, out var irGlobal):
                    {
                        return (variable.Variable.Name, 0);
                    }
                case BoundUnaryExpression { Op: Operation.Dereference } unary:
                    {
                        return LowerGLobalExpression(unary.Right)!;
                    }

                case BoundMemberAccessExpression member:
                    {
                        var (name, offset) = LowerGLobalAddress(member.Target);
                        return (name, offset + member.Field.Offset);
                    }
                case BoundArrayAccessExpression arrayAccess:
                    {
                        var (name, baseOffset) = LowerGLobalExpression(arrayAccess.Target);

                        if (arrayAccess.Idx is not BoundNumberExpression idx) throw new ArgumentException("Index in [] should be constant.");

                        return (name, baseOffset + (int)idx.Value * TypeTable.GetTypeSize(arrayAccess.Type))!;
                    }

                default: throw new InvalidOperationException($"Cannot lower {expression}");
            }
        }

        private (string? name, int offset) LowerGLobalExpression(BoundExpression expression)
        {
            if (expression.Type is ArrayTypeSymbol) return LowerGLobalAddress(expression);

            switch (expression)
            {
                case BoundUnaryExpression { Op: Operation.ReferenceOf } unary:
                    {
                        return LowerGLobalAddress(unary.Right);
                    }
                case BoundNumberExpression when expression.Type is PointerTypeSymbol:
                    {
                        return (null, 0);
                    }
                case BoundConversionExpression conversion when conversion.Type is PointerTypeSymbol:
                    {
                        var operand = conversion.Expression;

                        if (operand.Type is ArrayTypeSymbol) return LowerGLobalAddress(operand);

                        if(operand.Type is PointerTypeSymbol) return LowerGLobalExpression(operand);

                        if (FoldConversion(operand) is BoundNumberExpression) return (null, 0);

                        throw new NotSupportedException("");
                    }
                case BoundBinaryExpression { Op: Operation.Plus or Operation.Minus } binary:
                    {
                        bool pointerLeft = binary.Left.Type is PointerTypeSymbol;

                        var pointer = pointerLeft ? binary.Left : binary.Right;
                        var index = pointerLeft ? binary.Right : binary.Left;

                        TypeSymbol type = pointer.Type switch
                        {
                            PointerTypeSymbol p => p.ElementType,
                            ArrayTypeSymbol arr => arr.Type,
                            _ => throw new ArgumentException("")
                        };

                        if (index is BoundConversionExpression) index = FoldConversion(index);

                        if (index is not BoundNumberExpression idx) throw new ArgumentException("Expected index to be a constant");

                        int offset = (int)idx.Value * TypeTable.GetTypeSize(type);

                        var (name, res) = LowerGLobalExpression(pointer);

                        return (name, binary.Op == Operation.Minus ? res - offset : res + offset);
                    }
            }

            throw new ArgumentException("");
        }

        private BoundExpression FoldConversion(BoundExpression expression)
        {
            if (expression is not BoundConversionExpression conversion) return expression;

            var operand = FoldConversion(conversion.Expression);

            if (conversion.Type is FloatTypeSymbol fp)
            {
                bool isFloat = (int)fp.Size == 4;

                double val = operand switch
                {
                    BoundDoubleExpression dp => dp.Value,

                    BoundNumberExpression num when num.Type is IntegerTypeSymbol type => type.IsSigned switch
                    {
                        (true) => (long)num.Value,
                        (false) => (ulong)num.Value,
                    },

                    _ => throw new ArgumentException("")
                };

                return new BoundDoubleExpression(fp, isFloat ? (float)val : val);
            }

            if (conversion.Type is IntegerTypeSymbol integer)
            {
                ulong val;

                if (operand is BoundNumberExpression num) val = num.Value;
                else if (operand is BoundDoubleExpression dp) val = (ulong)(long)dp.Value;
                else throw new ArgumentException("");

                return new BoundNumberExpression(integer, val);
            }

            throw new ArgumentException("Unsupported static numeric conversion");
        }

        private void WriteGlobalInitializer(BoundExpression? expression, TypeSymbol type, Span<byte> des, int slotOffset, IrGlobal global)
        {
            if (expression is null) return;

            if (type is PointerTypeSymbol)
            {
                var (target, offset) = LowerGLobalExpression(expression);

                if (target is not null) _fixups.dataAddressFixups.Add((global, slotOffset, target, offset));

                return;
            }

            if (type is ArrayTypeSymbol arr && expression is BoundArrExpression list)
            {
                int elSize = TypeTable.GetTypeSize(arr.Type);

                for (int i = 0; i < list.Right.Count; i++)
                {
                    int offset = i * elSize;

                    WriteGlobalInitializer(list.Right[list.Right.Count - i - 1], arr.Type, des.Slice(offset, elSize), slotOffset + offset, global);
                }

                return;
            }

            if (type is StructTypeSymbol st && expression is BoundArrExpression array)
            {

                for (int i = 0; i < array.Right.Count; i++)
                {
                    int elSize = TypeTable.GetTypeSize(st.Fields[i].Type);
                    int offset = st.Fields[i].Offset;

                    WriteGlobalInitializer(array.Right[array.Right.Count - i - 1], st.Fields[i].Type, des.Slice(offset, elSize), slotOffset + offset, global);
                }

                return;
            }

            if (type is UnionTypeSymbol union && expression is BoundArrExpression arr2)
            {

                for (int i = 0; i < arr2.Right.Count; i++)
                {
                    int elSize = TypeTable.GetTypeSize(union.Fields[i].Type);
                    int offset = 0;

                    WriteGlobalInitializer(arr2.Right[arr2.Right.Count - i - 1], union.Fields[i].Type, des.Slice(offset, elSize), slotOffset + offset, global);
                }

                return;
            }

            WriteConstant(FoldConversion(expression), type, des);
        }

        private void WriteConstant(BoundExpression? ex, TypeSymbol type, Span<byte> bytes)
        {
            if (type is IntegerTypeSymbol && ex is BoundNumberExpression num)
            {
                Span<byte> buffer = stackalloc byte[8];
                BinaryPrimitives.WriteUInt64LittleEndian(buffer, num.Value);

                buffer[..bytes.Length].CopyTo(bytes);
                return;
            }

            if (type is FloatTypeSymbol fp && ex is BoundDoubleExpression dub)
            {
                if ((int)fp.Size == 4) BinaryPrimitives.WriteSingleLittleEndian(bytes, (float)dub.Value);
                else if ((int)fp.Size == 8) BinaryPrimitives.WriteDoubleLittleEndian(bytes, dub.Value);
                else throw new ArgumentException("");
                return;
            }

            throw new NotSupportedException("");
        }
    }
}
