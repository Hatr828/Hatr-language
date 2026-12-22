using Best_language.src.back.Instructions;
using Best_language.src.front;
using Best_language.src.middle;
using Microsoft.Extensions.FileProviders;
using Microsoft.Win32;
using System.Drawing;
using System.Net;
using System.Net.WebSockets;
using System.Numerics;
using System.Numerics.Colors;
using System.Reflection.Emit;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;

namespace Best_language.src.back.Generators
{
    public partial class X64CodeGenerator(IrProgram irProgram)
    {
        private readonly IrProgram _irProgram = irProgram;

        private readonly Dictionary<IrValue, (int, X64Size)> _locals = [];

        private readonly Dictionary<IrValue, (ulong, TypeSymbol)> _constants = [];
        private readonly Dictionary<IrValue, (double, TypeSymbol)> _constantsFP = [];
        private int _stackFixup;
        private string _funcEpilogue = null!;
        private int _localOffset;

        private List<IrInstruction>? _irInstructions;
        private List<X64Instruction> _instructions = [];

        private int _idx;

        private Fixups _fixups = new();

        public List<X64Instruction> GenerateInstructions(Fixups fixups)
        {
            _idx = 0;
            _instructions = [];
            _irInstructions = _irProgram.Instructions;
            _fixups = fixups;

            foreach (var (_, global) in _fixups.globalVariables) ResolveGlobalVariable(global);

            AppendStartFunc();

            while (_idx < _irInstructions.Count)
            {
                switch (_irInstructions[_idx++])
                {
                    case IrInlineAsm asm:
                        GenInlineAsm(asm);
                        break;
                    case IrBinary binary:
                        {
                            bool isFloat = binary.Right.Type is FloatTypeSymbol;
                            bool isPointer = binary.Right.Type is PointerTypeSymbol || binary.Left.Type is PointerTypeSymbol;
                            bool resultFloat = binary.Result.Type is FloatTypeSymbol;

                            if (binary.Left.Type is IntegerTypeSymbol  { Size: TypeSize.oword }) OperationBinaryGen128(binary);
                            else if (isFloat) OperationBinaryFloatGen(binary);
                            else if (isPointer) OperationBinaryPointerGen(binary);
                            else OperationBinaryGen(binary);

                            (int slot, X64Size size) = GetOrCreateSlot(binary.Result);

                            if (binary.Result.Type is IntegerTypeSymbol { Size: TypeSize.oword })
                            {
                                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword), X64Operand.Reg(X64Register.rax)));
                                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot + 8, X64Size.qword), X64Operand.Reg(X64Register.rdx)));
                            }
                            else if(resultFloat)
                                Emit(new(size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd,
                                    X64Operand.Mem(X64Register.rbp, -slot, size),
                                    X64Operand.Reg(X64Register.xmm0)));
                            else
                                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, size), X64Operand.Reg(GetRegisterSame(binary.Result))));

                            break;
                        }
                    case IrUnary unary:
                        {
                            bool rightFloat = unary.Right.Type is FloatTypeSymbol;
                            bool resultFloat = unary.Result.Type is FloatTypeSymbol;

                            if (unary.Op is Operation.Plus)
                            {
                                LoadValue(unary.Right, rightFloat ? X64Register.xmm0 : GetRegisterSame(unary.Right));
                            }
                            else if (unary.Right.Type is PointerTypeSymbol || unary.Result.Type is PointerTypeSymbol)
                                OperationUnaryPointerGen(unary);
                            else if (rightFloat) OperationUnaryFloatGen(unary);
                            else OperationUnaryGen(unary);

                            (int slot, X64Size size) = GetOrCreateSlot(unary.Result);

                            if (resultFloat)
                            {
                                Emit(new(size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd,
                                    X64Operand.Mem(X64Register.rbp, -slot, size),
                                    X64Operand.Reg(X64Register.xmm0)));
                            }
                            else
                                Emit(new(X64Opcode.mov,
                                    X64Operand.Mem(X64Register.rbp, -slot, size),
                                    X64Operand.Reg(GetRegisterSame(size))));

                            break;
                        }
                    case IrRet ret:
                        {
                            if (ret.Res is IrValue res)
                            {
                                var reg = res.Type is FloatTypeSymbol ? X64Register.xmm0 : GetRegisterSame(res.Type);

                                LoadValue(res, reg);
                            }

                            Emit(new(X64Opcode.jmp, X64Operand.Label(_funcEpilogue!)));
                            break;
                        }
                    case IrFunc func:
                        {
                            if (_funcEpilogue is not null)
                            {
                                FuncEpilogue();
                            }

                            _localOffset = 0;
                            _locals.Clear();
                            _constants.Clear();
                            _constantsFP.Clear();
                            _funcEpilogue = func.Name + "_epilogue";

                            Emit(new(X64Opcode.label, X64Operand.Label(func.Name)));

                            Emit(new(X64Opcode.push, X64Operand.Reg(X64Register.rbp)));

                            Emit(new(X64Opcode.mov, X64Operand.Reg(X64Register.rbp), X64Operand.Reg(X64Register.rsp)));


                            _stackFixup = _instructions.Count;

                            Emit(new(X64Opcode.sub, X64Operand.Reg(X64Register.rsp), X64Operand.Imm(X64Size.dword, 0)));

                            if (func.VariadicStart is int fisrt)
                            {
                                for (int i = fisrt; i < 4; i++)
                                {
                                    Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, 16 + 8 * i, X64Size.qword), X64Operand.Reg(GetIntegerParamRegister(i, X64Size.qword))));
                                }
                            }

                            break;
                        }
                    case IrVaStart vaStart:
                        {
                            var (slot, _) = GetOrCreateSlot(vaStart.Result);
                            int offset = 16 + 8 * vaStart.FixedCount;

                            Emit(new(X64Opcode.lea, X64Operand.Reg(X64Register.rax), X64Operand.Mem(X64Register.rbp, offset, X64Size.qword)));
                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword), X64Operand.Reg(X64Register.rax)));

                            break;
                        }
                    case IrCall or IrCallPointer:
                        {
                            List<IrValue> @params = _irInstructions[_idx - 1] is IrCall irCall ? irCall.Params : _irInstructions[_idx - 1] is IrCallPointer p ? p.Params : throw new ArgumentException("");
                            IrValue res = _irInstructions[_idx - 1] is IrCall irCall2 ? irCall2.Res : _irInstructions[_idx - 1] is IrCallPointer p2 ? p2.Res : throw new ArgumentException("");
                            bool isVariadic = _irInstructions[_idx - 1] is IrCall { IsVariadic: true } or IrCallPointer { IsVariadic: true };

                            int count = @params.Count;
                            int stackSize = AlignUp(32 + Math.Max(0, count - 4) * 8, 16);

                            Emit(new(X64Opcode.sub,
                                X64Operand.Reg(X64Register.rsp),
                                X64Operand.Imm(X64Size.dword, stackSize)));

                            for (int i = 4; i < count; i++)
                            {
                                var arg = @params[i];
                                var size = GetX64Size(arg.Type);

                                bool isFloat = arg.Type is FloatTypeSymbol;
                                var reg = isFloat ? X64Register.xmm4 : GetRegisterSame(size);

                                var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                                LoadValue(arg, reg);

                                Emit(new(opcode, X64Operand.Mem(X64Register.rsp, 32 + (i - 4) * 8, size),
                                    X64Operand.Reg(reg)));
                            }

                            for (int i = 0; i < Math.Min(count, 4); i++)
                            {
                                var arg = @params[i];
                                var size = GetX64Size(arg.Type);

                                if (arg.Type is FloatTypeSymbol)
                                {
                                    var xmm = GetFloatParamRegister(i);
                                    LoadValue(arg, xmm);

                                    if (isVariadic)
                                    {
                                        var reg = GetIntegerParamRegister(i, size);
                                        var opcode = size is X64Size.dword ? X64Opcode.movd : X64Opcode.movq;

                                        Emit(new(opcode, X64Operand.Reg(reg), X64Operand.Reg(xmm)));
                                    }
                                }
                                else
                                {
                                    LoadValue(arg, GetIntegerParamRegister(i, size));
                                }
                            }

                            if (_irInstructions[_idx - 1] is IrCall call)
                            {
                                Emit(new(X64Opcode.call, X64Operand.Label(call.Name)));
                            }
                            else if (_irInstructions[_idx - 1] is IrCallPointer callPointer)
                            {
                                var (slot, size) = GetOrCreateSlot(callPointer.Target);
                                Emit(new(X64Opcode.call, X64Operand.Mem(X64Register.rbp, -slot, size)));
                            }

                            Emit(new(X64Opcode.add,
                                X64Operand.Reg(X64Register.rsp),
                                X64Operand.Imm(X64Size.dword, stackSize)));

                            if (res.Type is not VoidTypeSymbol)
                            {
                                var (slot, size) = GetOrCreateSlot(res);
                                bool isFloat = res.Type is FloatTypeSymbol;
                                var reg = isFloat ? X64Register.xmm0 : GetRegisterSame(size);
                                var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                                Emit(new(opcode, X64Operand.Mem(X64Register.rbp, -slot, size),
                                    X64Operand.Reg(reg)));
                            }
                            break;
                        }
                    case IrParam param when param.Left.Type is StructTypeSymbol or UnionTypeSymbol:
                        {
                            var (slot, _) = GetOrCreateSlot(param.Left);
                            X64Register left;
                            X64Size size = param.Left.Type switch
                            {
                                StructTypeSymbol tp => (X64Size)tp.Size,
                                UnionTypeSymbol up => (X64Size)up.Size,
                                _ => throw new ArgumentException("")
                            };

                            if (param.Idx < 4)
                            {
                                left = GetIntegerParamRegister(param.Idx, size);
                            }
                            else
                            {
                                int offset = 48 + (param.Idx - 4) * 8;

                                left = GetRegisterSame(size);

                                Emit(new(X64Opcode.mov, X64Operand.Reg(left), X64Operand.Mem(X64Register.rbp, offset, size)));
                            }
                            Emit(new(X64Opcode.mov,
                                X64Operand.Mem(X64Register.rbp, -slot, size),
                                X64Operand.Reg(left)));

                            break;
                        }
                    case IrParam param:
                        {
                            var (slot, size) = GetOrCreateSlot(param.Left);
                            bool isFloat = param.Left.Type is FloatTypeSymbol;

                            var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                            X64Register left;

                            if (param.Idx < 4)
                            {
                                left = isFloat ? GetFloatParamRegister(param.Idx) : GetIntegerParamRegister(param.Idx, size); 
                            }
                            else
                            {
                                int offset = 48 + (param.Idx - 4) * 8;

                                left = isFloat ? X64Register.xmm4 : GetRegisterSame(size);

                                Emit(new(opcode,
                                    X64Operand.Reg(left),
                                    X64Operand.Mem(X64Register.rbp, offset, size)));
                            }
                            Emit(new(opcode,
                                X64Operand.Mem(X64Register.rbp, -slot, size),
                                X64Operand.Reg(left)));

                            break;
                        }
                    case IrVariable variable when variable.Left.Type is IntegerTypeSymbol { Size: TypeSize.oword }:
                        {
                            LoadValue128(variable.Right, X64Register.rax, X64Register.rdx);

                            var (slot, _) = GetOrCreateSlot(variable.Left);

                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword), X64Operand.Reg(X64Register.rax)));
                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot + 8, X64Size.qword), X64Operand.Reg(X64Register.rdx)));
                            break;
                        }
                    case IrVariable variable:
                        {
                            var type = variable.Right.Type;
                            var size1 = GetX64Size(type);
                            bool isFloat = type is FloatTypeSymbol;

                            var reg = isFloat ? X64Register.xmm0 : GetRegister(size1);
                            var opcode = isFloat ? (size1 == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                            LoadValue(variable.Right, reg);

                            (int slot, X64Size size) = GetOrCreateSlot(variable.Left);

                            Emit(new(opcode, X64Operand.Mem(X64Register.rbp, -slot, size), X64Operand.Reg(reg)));
                            break;
                        }
                    case IrDeclaration dec:
                        {
                            CreateSlot(dec.Left, dec.Alignment);
                            break;
                        }
                    case IrLoad address when address.Left.Type is IntegerTypeSymbol { Size: TypeSize.oword }:
                        {
                            (int slot, _) = GetOrCreateSlot(address.Left);
                            LoadValue(address.Right, X64Register.rcx);

                            var low = X64Operand.Reg(X64Register.rax);
                            var high = X64Operand.Reg(X64Register.rdx);

                            Emit(new(X64Opcode.mov, low, X64Operand.Mem(X64Register.rcx, address.Offset, X64Size.qword)));
                            Emit(new(X64Opcode.mov, high, X64Operand.Mem(X64Register.rcx, address.Offset + 8, X64Size.qword)));

                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword), low));
                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot + 8, X64Size.qword), high));
                            break;
                        }
                    case IrLoad address:
                        {
                            (int slot, X64Size size) = GetOrCreateSlot(address.Left);

                            LoadValue(address.Right, X64Register.rcx);

                            Emit(new(X64Opcode.mov, X64Operand.Reg(GetRegister(size)), X64Operand.Mem(X64Register.rcx, address.Offset, size)));

                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, size), X64Operand.Reg(GetRegister(size))));
                            break;
                        }
                    case IrCopyAggregate copy:
                        {
                            LoadValue(copy.Right, X64Register.rax);
                            LoadValue(copy.Left, X64Register.rcx);

                            int copied = 0;

                            while (copied < copy.Size)
                            {
                                int chunkSize = (copy.Size - copied) switch
                                {
                                    >= 8 => 8,
                                    >= 4 => 4,
                                    >= 2 => 2,
                                    _ => 1,
                                };

                                var size = GetX64Size(chunkSize);
                                var reg = GetRegisterSame(size) + 10;

                                Emit(new(X64Opcode.mov,
                                    X64Operand.Reg(reg),
                                    X64Operand.Mem(X64Register.rax, copy.RightOffset + copied, size)));

                                Emit(new(X64Opcode.mov,
                                    X64Operand.Mem(X64Register.rcx, copy.LeftOffset + copied, size),
                                    X64Operand.Reg(reg)));
                                copied += chunkSize;
                            }
                            break;
                        }
                    case IrIndexedAddress address:
                        {
                            LoadValue(address.BaseAddress, X64Register.rax);
                            LoadValue(address.Index, X64Register.rcx);

                            Emit(new(X64Opcode.mov,
                                X64Operand.Reg(X64Register.edx),
                                X64Operand.Imm(X64Size.dword, address.Step)));

                            Emit(new(X64Opcode.imul,
                                X64Operand.Reg(X64Register.rcx),
                                X64Operand.Reg(X64Register.rdx)));

                            Emit(new(X64Opcode.add,
                                X64Operand.Reg(X64Register.rax),
                                X64Operand.Reg(X64Register.rcx)));

                            (int offset, _) = GetOrCreateSlot(address.Left);

                            Emit(new(X64Opcode.mov,
                                X64Operand.Mem(X64Register.rbp, -offset, X64Size.qword),
                                X64Operand.Reg(X64Register.rax)));

                            break;
                        }
                    case IrStore store when store.Right.Type is IntegerTypeSymbol { Size: TypeSize.oword }:
                        {
                            LoadValue128(store.Right, X64Register.rax, X64Register.rdx);
                            LoadValue(store.Left, X64Register.rcx);

                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rcx, store.Offset, X64Size.qword), X64Operand.Reg(X64Register.rax)));
                            Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rcx, store.Offset + 8, X64Size.qword), X64Operand.Reg(X64Register.rdx)));
                            break;
                        }
                    case IrStore store:
                        {
                            var type = store.Right.Type;
                            var size = GetX64Size(type);
                            bool isFloat = type is FloatTypeSymbol;

                            var reg = isFloat ? X64Register.xmm0 : GetRegisterSame(size);
                            var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                            LoadValue(store.Right, reg);
                            LoadValue(store.Left, X64Register.rcx);

                            Emit(new(opcode,
                                X64Operand.Mem(X64Register.rcx, store.Offset, size), 
                                X64Operand.Reg(reg)));
                            break;
                        }
                    case IrConstant constant:
                        {
                            _constants.Add(constant.Left, (constant.Right, constant.TypeRight));
                            break;
                        }
                    case IrArrayConstant constant when constant.TypeRight is StructTypeSymbol st:
                        {
                            var (structOffset, _) = GetOrCreateSlot(constant.Left);
                            
                            for (int i = 0; i < constant.Right.Count; i++)
                            {
                                var fieldType = st.Fields[constant.Right.Count - i - 1];
                                var val = constant.Right[constant.Right.Count - i - 1];
                                var size = GetX64Size(fieldType);

                                bool isFloat = fieldType.Type is FloatTypeSymbol;
                                var reg = isFloat ? X64Register.xmm0 : GetRegister(size);
                                var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                                LoadValue(val, reg);

                                Emit(new(opcode,
                                    X64Operand.Mem(X64Register.rbp, -structOffset + st.Alignment * i, size),
                                    X64Operand.Reg(reg)));
                            }
                            break;
                        }
                    case IrArrayConstant constant when constant.TypeRight is ArrayTypeSymbol arr:
                        {
                            var (structOffset, _) = GetOrCreateSlot(constant.Left);

                            var type = arr.Type;

                            for (int i = 0; i < constant.Right.Count; i++)
                            {
                                var val = constant.Right[constant.Right.Count - i - 1];
                                var size = GetX64Size(type);

                                bool isFloat = type is FloatTypeSymbol;
                                var reg = isFloat ? X64Register.xmm0 : GetRegister(size);
                                var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                                LoadValue(val, reg);

                                Emit(new(opcode,
                                    X64Operand.Mem(X64Register.rbp, -structOffset + GetTypeSize(type) * i, size),
                                    X64Operand.Reg(reg)));
                            }
                            break;
                        }
                    case IrArrayConstant constant when constant.TypeRight is PointerTypeSymbol pointer:
                        {
                            var type = pointer.ElementType;
                            var size = GetX64Size(type);

                            bool isFloat = type is FloatTypeSymbol;
                            var reg = isFloat ? X64Register.xmm0 : GetRegister(size);
                            var opcode = isFloat ? (size == X64Size.dword ? X64Opcode.movss : X64Opcode.movsd) : X64Opcode.mov;

                            _localOffset += +(constant.Right.Count * TypeTable.GetTypeSize(type));
                            int arrOffset = _localOffset;

                            for (int i = 0; i < constant.Right.Count; i++)
                            {
                                var val = constant.Right[constant.Right.Count - i - 1];
                                LoadValue(val, reg);

                                Emit(new(opcode,
                                    X64Operand.Mem(X64Register.rbp, -arrOffset + GetTypeSize(type) * i, size),
                                    X64Operand.Reg(reg)));
                            }

                            var (pointerOffset, _) = GetOrCreateSlot(constant.Left);

                            Emit(new(X64Opcode.lea, X64Operand.Reg(X64Register.rax),
                                X64Operand.Mem(X64Register.rbp, -arrOffset, X64Size.qword)));

                            Emit(new(X64Opcode.mov,
                                X64Operand.Mem(X64Register.rbp, -pointerOffset, X64Size.qword),
                                X64Operand.Reg(X64Register.rax)));

                            break;
                        }
                    case IrLoadFunc func:
                        {
                            var (pointerOffset, _) = GetOrCreateSlot(func.Left);                    

                            Emit(new(func.IsImport ? X64Opcode.mov : X64Opcode.lea, X64Operand.Reg(X64Register.rax), X64Operand.RipRelative(X64Size.qword, func.Name, func.IsImport ? X64Additional.ImportAsNumber : X64Additional.FunctionAsNumber)));        

                            Emit(new(X64Opcode.mov,
                                X64Operand.Mem(X64Register.rbp, -pointerOffset, X64Size.qword),
                                X64Operand.Reg(X64Register.rax)));

                            break;
                        }
                    case IrFloatConstant constant:
                        {
                            _constantsFP.Add(constant.Left, (constant.Right, constant.TypeRight));
                            break;
                        }
                    case IrLabel label:
                        {
                            Emit(new(X64Opcode.label, X64Operand.Label($"{label.Name}")));
                            break;
                        }
                    case IrJumpImport jump:
                        {
                            Emit(new(X64Opcode.jmp, X64Operand.RipRelative(X64Size.qword, jump.Target, X64Additional.ImportAsNumber)));
                            break;
                        }
                    case IrJump jump:
                        {
                            Emit(new(X64Opcode.jmp, X64Operand.Label($"{jump.Target}")));
                            break;
                        }
                    case IrJumpIfTrue jump:
                        {
                            X64Register register = GetRegisterSame((jump.Condition)); 

                            LoadValue(jump.Condition, register);
                            Emit(new(X64Opcode.test, X64Operand.Reg(register), X64Operand.Reg(register)));
                            Emit(new(X64Opcode.jnz, X64Operand.Label($"{jump.Target}")));
                            break;
                        }
                    case IrJumpIfNotTrue jump:
                        {
                            X64Register register = GetRegisterSame((jump.Condition));

                            LoadValue(jump.Condition, register);
                            Emit(new(X64Opcode.test, X64Operand.Reg(register), X64Operand.Reg(register)));
                            Emit(new(X64Opcode.jz, X64Operand.Label($"{jump.Target}")));
                            break;
                        }
                    case IrConversion conversion:
                        {
                            ConversionGen(conversion);
                            break;
                        }
                    case IrGlobalAddress global:
                        {
                            var (offset, _) = GetOrCreateSlot(global.Address);

                            Emit(new(X64Opcode.lea, X64Operand.Reg(X64Register.rax),
                                X64Operand.RipRelative(X64Size.qword, global.Name)));

                            Emit(new(X64Opcode.mov,
                                X64Operand.Mem(X64Register.rbp, -offset, X64Size.qword),
                                X64Operand.Reg(X64Register.rax)));

                            break;
                        }
                    default:
                        throw new ArgumentException("Cannot generate instruction for: " + _irInstructions[_idx - 1]);
                }
            }

            if (_funcEpilogue is not null)
            {
                FuncEpilogue();
            }

            return _instructions;
        }

        private void ConversionGen(IrConversion conversion)
        {
            if (conversion.Right.Type is ArrayTypeSymbol && conversion.Left.Type is PointerTypeSymbol)
            {
                var (arrOffset, _) = GetSlot(conversion.Right);
                var (pointerOffset, _) = GetOrCreateSlot(conversion.Left);

                Emit(new(X64Opcode.lea, X64Operand.Reg(X64Register.rax),
                    X64Operand.Mem(X64Register.rbp, -arrOffset, X64Size.qword)));

                Emit(new(X64Opcode.mov,
                    X64Operand.Mem(X64Register.rbp, -pointerOffset, X64Size.qword),
                    X64Operand.Reg(X64Register.rax)));
                return;
            }

            int rightSize = GetSlotSize(conversion.Right);
            int leftSize = GetSlotSize(conversion.Left);

            bool rightFloat = conversion.Right.Type is FloatTypeSymbol;
            bool leftFloat = conversion.Left.Type is FloatTypeSymbol;

            bool rightSigned = conversion.Right.Type is IntegerTypeSymbol integer && integer.IsSigned;
            bool leftSigned = conversion.Left.Type is IntegerTypeSymbol integer2 && integer2.IsSigned;

            if (conversion.Left.Type is IntegerTypeSymbol { Size: TypeSize.oword })
            {
                var low = X64Operand.Reg(X64Register.rax);
                var high = X64Operand.Reg(X64Register.rdx);

                if (conversion.Right.Type is IntegerTypeSymbol { Size: TypeSize.oword }) LoadValue128(conversion.Right, X64Register.rax, X64Register.rdx);
                else
                {
                    var sourceRegister = GetRegisterSame(rightSize);
                    LoadValue(conversion.Right, sourceRegister);
                    var source = X64Operand.Reg(sourceRegister);

                    if (rightSigned)
                    {
                        if (rightSize < 8)
                        {
                            var extend = rightSize is 4 ? X64Opcode.movsxd : X64Opcode.movsx;
                            Emit(new(extend, low, source));
                        }

                        Emit(new(X64Opcode.cqo));
                    }
                    else
                    {
                        if (rightSize < 4) Emit(new(X64Opcode.movzx, X64Operand.Reg(X64Register.eax), source));

                        Emit(new(X64Opcode.xor, X64Operand.Reg(X64Register.edx), X64Operand.Reg(X64Register.edx)));
                    }
                }

                var (slot, _) = GetOrCreateSlot(conversion.Left);

                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot, X64Size.qword), low));
                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -slot + 8, X64Size.qword), high));

                return;
            }

            if (conversion.Right.Type is IntegerTypeSymbol { Size: TypeSize.oword })
            {
                bool targetBool = conversion.Left.Type is BoolTypeSymbol;

                var (dstSlot, dstSize) = GetOrCreateSlot(conversion.Left);
                var res = X64Operand.Reg(GetRegisterSame(leftSize));

                if (targetBool)
                {
                    LoadValue128(conversion.Right, X64Register.rax, X64Register.rdx);
                    Emit(new(X64Opcode.or, X64Operand.Reg(X64Register.rax), X64Operand.Reg(X64Register.rdx)));
                    Emit(new(X64Opcode.setne, res));
                }
                else
                {
                    var (srcSlot, _) = GetSlot(conversion.Right);
                    Emit(new(X64Opcode.mov, res, X64Operand.Mem(X64Register.rbp, -srcSlot, dstSize)));
                }

                Emit(new(X64Opcode.mov, X64Operand.Mem(X64Register.rbp, -dstSlot, dstSize), res));
                return;
            }

            if (leftFloat && !rightFloat && rightSize == 8 && !rightSigned)
            {
                ULongToFloatConversion(conversion, leftSize);
                return;
            }

            if (rightFloat && conversion.Left.Type is IntegerTypeSymbol && leftSize == 8 && !leftSigned)
            {
                FloatToUlongConversion(conversion, rightSize);
                return;
            }

            X64Register rightRegister = rightFloat ? X64Register.xmm0 : GetRegisterSame(rightSize);

            LoadValue(conversion.Right, rightRegister);

            (int leftOffset, X64Size leftSizeX64) = GetOrCreateSlot(conversion.Left);

            if (conversion.Left.Type is BoolTypeSymbol)
            {
                if(rightFloat)
                {
                    Emit(new(X64Opcode.xorps, X64Operand.Reg(X64Register.xmm1), X64Operand.Reg(X64Register.xmm1)));

                    Emit(new(rightSize == 4 ? X64Opcode.ucomiss : X64Opcode.ucomisd, 
                        X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.xmm1)));

                    Emit(new(X64Opcode.setne, X64Operand.Reg(X64Register.al)));

                    Emit(new(X64Opcode.setp, X64Operand.Reg(X64Register.cl)));

                    Emit(new(X64Opcode.or, X64Operand.Reg(X64Register.al), X64Operand.Reg(X64Register.cl)));
                }
                else
                {
                    Emit(new(X64Opcode.test,
                        X64Operand.Reg(rightRegister),
                        X64Operand.Reg(rightRegister)));

                    Emit(new(X64Opcode.setne, X64Operand.Reg(X64Register.al)));
                }
                Emit(new(X64Opcode.mov,
                    X64Operand.Mem(X64Register.rbp, -leftOffset, X64Size.@byte),
                    X64Operand.Reg(X64Register.al)));
            }
            else if (leftFloat)
            {
                if(rightFloat)
                {
                    if (rightSize != leftSize)
                        Emit(new(leftSize == 8 ? X64Opcode.cvtss2sd : X64Opcode.cvtsd2ss, 
                            X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(X64Register.xmm0)));
                }
                else
                {
                    X64Register sourceRegister;

                    if (rightSize < 4)
                    {
                        Emit(new(rightSigned ? X64Opcode.movsx : X64Opcode.movzx, 
                            X64Operand.Reg(X64Register.eax), X64Operand.Reg(rightRegister)));

                        sourceRegister = X64Register.eax;
                    }
                    else if (rightSize == 4 && rightSigned) sourceRegister = X64Register.eax;
                    else sourceRegister = X64Register.rax;

                    Emit(new(leftSize == 4 ? X64Opcode.cvtsi2ss : X64Opcode.cvtsi2sd, 
                        X64Operand.Reg(X64Register.xmm0), X64Operand.Reg(sourceRegister)));
                }

                Emit(new(leftSize == 4 ? X64Opcode.movss : X64Opcode.movsd,
                       X64Operand.Mem(X64Register.rbp, -leftOffset, leftSizeX64), X64Operand.Reg(X64Register.xmm0)));
            }
            else if (rightFloat)
            {
                X64Register resultRegister = leftSize == 8 || (leftSize == 4 && !leftSigned) ? X64Register.rax : X64Register.eax;

                Emit(new(rightSize == 4 ? X64Opcode.cvttss2si : X64Opcode.cvttsd2si,
                        X64Operand.Reg(resultRegister), X64Operand.Reg(X64Register.xmm0)));

                Emit(new(X64Opcode.mov,
                       X64Operand.Mem(X64Register.rbp, -leftOffset, leftSizeX64), X64Operand.Reg(GetRegisterSame(leftSize))));
            }
            else
            {
                X64Register leftRegister = GetRegisterSame(leftSize);

                if (leftSize > rightSize)
                {
                    if (rightSigned)
                        Emit(new(rightSize == 4 ? X64Opcode.movsxd : X64Opcode.movsx,
                        X64Operand.Reg(leftRegister), X64Operand.Reg(rightRegister)));
                    else if (rightSize != 4)
                        Emit(new(X64Opcode.movzx,
                        X64Operand.Reg(leftRegister), X64Operand.Reg(rightRegister)));
                }

                Emit(new(X64Opcode.mov,
                       X64Operand.Mem(X64Register.rbp, -leftOffset, leftSizeX64), X64Operand.Reg(leftRegister)));
            }
        }
    }
}
