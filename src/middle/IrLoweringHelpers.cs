using Best_language.src.front;
using Best_language.src.front.Parser;
using System.Buffers.Binary;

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
            _currentBlock.Instructions.Add(instruction);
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
            _currentFunc.Blocks[0].Instructions.Add(new IrDeclaration(left, BoundTree.GetTypeAlignment(type)));

            var res = NewIrValue(TypeTable.GetPointer(type));
            Emit(new IrUnary(Operation.ReferenceOf, left, res));
            Emit(new IrCopyAggregate(res, 0, right, rightOffset, type.Size));
            return res;
        }

        private IrValue LowerUnion(BoundExpression ex, UnionTypeSymbol type)
        {
            if (ex is BoundAssignmentExpression) return LowerExpression(ex);

            var (right, rightOffset) = LowerAddress(ex);

            var left = NewIrValue(type);
            _currentFunc.Blocks[0].Instructions.Add(new IrDeclaration(left, BoundTree.GetTypeAlignment(type)));

            var res = NewIrValue(TypeTable.GetPointer(type));
            Emit(new IrUnary(Operation.ReferenceOf, left, res));
            Emit(new IrCopyAggregate(res, 0, right, rightOffset, type.Size));
            return res;
        }

        private IrValue LowerCallArgument(BoundExpression ex)
        {
            IrValue source;
            int count;

            switch (ex.Type)
            {
                case StructTypeSymbol st:
                    {
                        source = LowerStruct(ex, st);
                        count = st.Size;
                        break;
                    }
                case UnionTypeSymbol ut:
                    {
                        source = LowerUnion(ex, ut);
                        count = ut.Size;
                        break;
                    }

                default:
                    return LowerExpression(ex);
            }

            TypeSymbol intType;

            if (PassIndirectly(ex.Type))
            {
                var copy = NewIrValue(ex.Type);
                Emit(new IrDeclaration(copy, 16));

                var address = NewIrValue(TypeTable.GetPointer(ex.Type));
                Emit(new IrUnary(Operation.ReferenceOf, copy, address));
                Emit(new IrCopyAggregate(address, 0, source, 0, count));
                return address;
            }
            else
            {
                intType = count switch
                {
                    1 => TypeTable.Int8(),
                    2 => TypeTable.Int16(),
                    4 => TypeTable.Int32(),
                    8 => TypeTable.Int64(),
                    _ => throw new ArgumentException()
                };
            }

            var res = NewIrValue(intType);
            Emit(new IrLoad(res, source, 0));
            return res;
        }

        private (IrValue address, int offset) LowerAddress(BoundExpression expression)
        {
            switch (expression)
            {
                case BoundVariableExpression variable when !_variables.ContainsKey(variable.Variable) && _fixups.globalVariables.TryGetValue(variable.Variable.Name, out var irGlobal):
                    {
                        var address = NewIrValue(TypeTable.GetPointer(irGlobal.Type));
                        Emit(new IrGlobalAddress(address, irGlobal.Name));
                        return (address, 0);
                    }
                case BoundVariableExpression variable:
                    {
                        var slot = _variables[variable.Variable];
                        if (variable.Variable.Type is StructTypeSymbol or UnionTypeSymbol && slot.Type is PointerTypeSymbol)
                        {
                            return (slot, 0);
                        }

                        var storage = ResolveVariable(variable.Variable);
                        var address = NewIrValue(TypeTable.GetPointer(variable.Type));

                        Emit(new IrUnary(Operation.ReferenceOf, storage, address));
                        return (address, 0);
                    }
                case BoundUnaryExpression { Op: Operation.Dereference } unary:
                    {
                        return (LowerExpression(unary.Right), 0);
                    }
                case BoundFunctionExpression function:
                    {
                        var res = NewIrValue(TypeTable.GetPointer(function.Type));
                        Emit(new IrLoadFunc(function.FuncType.Name, res, function.IsImport));
                        return (res, 0);
                    }

                case BoundArrExpression { IsString: true} arr:
                    {
                        var (name, offset, _) = LowerGLobalAddress(arr);
                        var address = NewIrValue(TypeTable.GetPointer(arr.Type));
                        Emit(new IrGlobalAddress(address, name));
                        return (address, offset);
                    }
                case BoundArrExpression arr:
                    {
                        var res = LowerExpression(arr);
                        var address = NewIrValue(TypeTable.GetPointer(arr.Type));

                        Emit(new IrUnary(Operation.ReferenceOf, res, address));
                        return (address, 0);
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
                            var idx64 = NewIrValue(TypeTable.Int64());
                            Emit(new IrConversion(idx64, idx));
                            idx = idx64;
                        }

                        int sizeOf = TypeTable.GetTypeSize(arrayAccess.Type);
                        var elAddress = NewIrValue(TypeTable.GetPointer(arrayAccess.Type));

                        Emit(new IrIndexedAddress(elAddress, baseAddress, idx, sizeOf));
                        return (elAddress, baseOffset);
                    }
                case BoundVaArgExpression vaArg:
                    {
                        var (listAddress, listOffset) = LowerAddress(vaArg.List);

                        var current = NewIrValue(vaArg.List.Type);
                        Emit(new IrLoad(current, listAddress, listOffset));

                        var next = NewIrValue(current.Type);
                        var one = EmitConstant(1Ul, TypeTable.Int64());

                        Emit(new IrIndexedAddress(next, current, one, 8));
                        Emit(new IrStore(listAddress, listOffset, next));

                        if (PassIndirectly(vaArg.Type))
                        {
                            var argAddress = NewIrValue(TypeTable.GetPointer(vaArg.Type));
                            Emit(new IrLoad(argAddress, current, 0));
                            return (argAddress, 0);
                        }

                        return (current, 0);
                    }
                case BoundTernaryExpression { Type: StructTypeSymbol or UnionTypeSymbol } ternary: return (LowerExpression(ternary), 0);

                default: throw new InvalidOperationException($"Cannot take address of {expression}");
            }
        }

        private (string name, int offset, DataFixupKind? kind) LowerGLobalAddress(BoundExpression expression)
        {
            switch (expression)
            {
                case BoundVariableExpression variable when _fixups.globalVariables.TryGetValue(variable.Variable.Name, out var irGlobal):
                    {
                        return (variable.Variable.Name, 0, DataFixupKind.Data);
                    }
                case BoundUnaryExpression { Op: Operation.Dereference } unary:
                    {
                        return LowerGLobalExpression(unary.Right)!;
                    }

                case BoundArrExpression arr:
                    {
                        var name = NewLabelName("__compiler_arr");
                        var data = new byte[TypeTable.GetTypeSize(arr.Type)];
                        var global = new IrGlobal(name, arr.Type, data);

                        _fixups.globalVariables.Add(name, global);
                        WriteGlobalInitializer(arr, arr.Type, data, 0, global);

                        return (name, 0, DataFixupKind.Data);
                    }
                case BoundFunctionExpression func:
                    {   
                        if (func.IsImport)
                        {
                            var name = func.FuncType.LinkName;

                            if (!_fixups.ImportGags.TryGetValue(name, out var label))
                            {
                                label = NewLabelName("__compiler_import");
                                _fixups.ImportGags.Add(name, label);
                            }

                            _fixups.imports.Add(name);
                            return (label, 0, DataFixupKind.Function);
                        }

                        return (func.FuncType.Name, 0, DataFixupKind.Function);
                    }

                case BoundMemberAccessExpression member:
                    {
                        var (name, offset, kind) = LowerGLobalAddress(member.Target);
                        return (name, offset + member.Field.Offset, kind);
                    }
                case BoundArrayAccessExpression arrayAccess:
                    {
                        var (name, baseOffset, kind) = LowerGLobalExpression(arrayAccess.Target);

                        if (arrayAccess.Idx is not BoundNumberExpression idx) throw new ArgumentException("Index in [] should be constant.");

                        return (name, baseOffset + (int)idx.Value * TypeTable.GetTypeSize(arrayAccess.Type), kind)!;
                    }
                case BoundVariableExpression variable:
                    {
                        return (variable.Variable.Name, 0, DataFixupKind.Data);
                    }

                default: throw new InvalidOperationException($"Cannot lower {expression}");
            }
        }

        private (string? name, int offset, DataFixupKind? kind) LowerGLobalExpression(BoundExpression expression)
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
                        return (null, 0, null);
                    }
                case BoundConversionExpression conversion when conversion.Type is PointerTypeSymbol:
                    {
                        var operand = conversion.Expression;

                        if (operand.Type is ArrayTypeSymbol or FunctionTypeSymbol) return LowerGLobalAddress(operand);

                        if (operand.Type is PointerTypeSymbol) return LowerGLobalExpression(operand);

                        if (FoldConversion(operand) is BoundNumberExpression) return (null, 0, null);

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

                        var (name, res, kind) = LowerGLobalExpression(pointer);

                        return (name, binary.Op == Operation.Minus ? res - offset : res + offset, kind);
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

                return new BoundNumberExpression(val, integer);
            }

            throw new ArgumentException("Unsupported static numeric conversion");
        }

        private void WriteGlobalInitializer(BoundExpression? expression, TypeSymbol type, Span<byte> des, int slotOffset, IrGlobal global)
        {
            if (expression is null) return;

            if (type is PointerTypeSymbol)
            {
                var (target, offset, kind) = LowerGLobalExpression(expression);

                if (target is not null)
                {
                    if (kind is null) throw new ArgumentException();
                    _fixups.dataAddressFixups.Add((global, slotOffset, target, offset, kind.Value));
                }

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

        private void LowerAsm(BoundAsmStatement asm)
        {
            var bindings = new IrAsmBinding[asm.Bindings.Count];
            List<IrStore> stores = [];

            for (int i = 0; i < bindings.Length; i++)
            {
                var binding = asm.Bindings[i];

                if (binding.Constraint is AsmConstraint.Read)
                {
                    var inputVal = EmitCopy(LowerExpression(binding.Val));
                    bindings[i] = new(inputVal, null, binding.FizedReg);
                    continue;
                }

                var (address, offset) = LowerAddress(binding.Val);

                var output = NewIrValue(binding.Val.Type);
                IrValue? input = null;

                if (binding.Constraint is AsmConstraint.ReadWrite)
                {
                    var old = NewIrValue(binding.Val.Type);
                    Emit(new IrLoad(old, address, offset));
                    input = old;
                }

                bindings[i] = new(input, output);
                stores.Add(new IrStore(address, offset, output));
            }

            Emit(new IrInlineAsm(asm.Instructions, bindings, asm.Cobbers, asm.IsVolatile));

            foreach (var i in stores) Emit(i);
        }

        private IrBlock NewBlock(string label)
        {
            var block = new IrBlock(NewLabelName(label));
            _currentFunc.Blocks.Add(block);
            return block;
        }

        private static bool PassIndirectly(TypeSymbol type) => type switch
        {
            StructTypeSymbol st => st.Size is not (1 or 2 or 4 or 8),
            UnionTypeSymbol ut => ut.Size is not (1 or 2 or 4 or 8),
            _ => false,
        };

        private void LowerLocalInitializer(IrValue address, int offset, TypeSymbol type, BoundExpression? initializer)
        {
            var elements = initializer as BoundArrExpression;

            switch (type)
            {
                case ArrayTypeSymbol arr:
                    {
                        int elSize = TypeTable.GetTypeSize(arr.Type);

                        for (int i = 0; i < arr.Size; i++)
                        {
                            LowerLocalInitializer(address, offset + i * elSize, arr.Type, GetInitializerElement(elements, i));
                        }
                        return;
                    }

                case StructTypeSymbol st when initializer is null or BoundArrExpression:
                    {
                        for (int i = 0; i < st.Fields.Count; i++)
                        {
                            var field = st.Fields[i];

                            LowerLocalInitializer(address, offset + field.Offset, field.Type, GetInitializerElement(elements, i));
                        }
                        return;
                    }
                case UnionTypeSymbol @union when initializer is null or BoundArrExpression:
                    {
                        LowerLocalInitializer(address, offset + @union.Fields[0].Offset, @union.Fields[0].Type, GetInitializerElement(elements, 0));
                        return;
                    }

                case StructTypeSymbol or UnionTypeSymbol:
                    {
                        var source = LowerExpression(initializer);
                        Emit(new IrCopyAggregate(address, offset, source, 0, TypeTable.GetTypeSize(type)));
                        return;
                    }

                default:
                    {
                        IrValue val;

                        if (initializer is not null) val = LowerExpression(initializer);
                        else if (type is FloatTypeSymbol) val = EmitConstant(0.0, type);
                        else val = EmitConstant(0UL, type);

                        Emit(new IrStore(address, offset, val));
                        return;
                    }
            }
        }

        private BoundExpression? GetInitializerElement(BoundArrExpression? initializer, int idx)
        {
            if (initializer is null || idx >= initializer.Right.Count) return null;

            return initializer.Right[initializer.Right.Count - 1 - idx];
        }

        public static (IrValue[] definitions, IrValue[] uses) GetValues(IrInstruction instruction) => instruction switch
        {
            IrDeclaration x => ([x.Left], []),
            IrParam x => ([x.Left], []),
            IrConstant x => ([x.Left], []),
            IrFloatConstant x => ([x.Left], []),
            IrArrayConstant x => ([x.Left], [.. x.Right]),
            IrGlobalAddress x => ([x.Address], []),
            IrLoadFunc x => ([x.Left], []),
            IrBinary x => ([x.Result], [x.Right, x.Left]),
            IrUnary x => ([x.Result], [x.Right]),
            IrConversion x => ([x.Left], [x.Right]),
            IrVariable x => ([x.Left], [x.Right]),
            IrLoad x => ([x.Left], [x.Right]),
            IrStore x => ([], [x.Left, x.Right]),
            IrIndexedAddress x => ([x.Left], [x.BaseAddress, x.Index]),
            IrCopyAggregate x => ([], [x.Left, x.Right]),
            IrPhi x => ([x.Result], [.. x.Incoming.Select(x => x.value)]),
            IrVaStart x => ([x.Result], []),
            IrCall x => ([x.Res], [.. x.Params]),
            IrCallPointer x => ([x.Res], [x.Target, .. x.Params]),
            IrUndef x => ([x.Right], []),
            IrInlineAsm x => ([.. x.Bindings.Where(x => x.output.HasValue).Select(x => x.output!.Value)], [.. x.Bindings.Where(x => x.input.HasValue).Select(x => x.input!.Value)]),
            _ => throw new NotSupportedException(),
        };
    }
}
