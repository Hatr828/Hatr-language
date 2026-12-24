using Best_language.src.back.Instructions;
using Best_language.src.front.Parser;
using static Best_language.src.back.Instructions.X64Register;

namespace Best_language.src.back
{
    public class MirFunc(string name)
    {
        private int _nextVitualRegisterId;

        public string Name { get; } = name;
        public List<MirBlock> Blocks { get; } = [];
        public List<MirStackSlot> StackSlots { get; } = [];

        public MirVReg NewVirtualRegister(MirRegBank bank, X64Size size) => new(_nextVitualRegisterId++, bank, size);
        public MirStackSlot NewStackSlot(int size, int alignment)
        {
            var slot = new MirStackSlot(StackSlots.Count, size, alignment);
            StackSlots.Add(slot);
            return slot;
        }

        public override string ToString() => $"{GetType().Name}: {Name}";
    }

    public class MirBlock(string label)
    {
        public string Label { get; } = label;
        public List<MirInstruction> Instructions { get; } = [];
        public MirTerminator? Terminator { get; set; }

        public override string ToString() => $"{GetType().Name}: {Label}";
    }

    public class MirStackSlot(int id, int size, int alignment)
    {
        public int Id { get; } = id;
        public int Size { get; } = size;
        public int Alignment { get; } = alignment;

        public override string ToString() => $"{GetType().Name}: v{Id} ({Size}, {Alignment}))";
    }

    public abstract class MirInstruction;
    public class MirOp(X64Opcode opcode, IReadOnlyList<MirArg> args) : MirInstruction
    {
        public X64Opcode Opcode { get; } = opcode;
        public IReadOnlyList<MirArg> Args { get; } = args;
        public IReadOnlyList<X64Register> ImpilicitUses { get; init; } = [];
        public IReadOnlyList<X64Register> ImpilicitDefs { get; init; } = [];
        public MirAccess FlagsAccess { get; init; }

        public override string ToString() => $"{GetType().Name}: {Opcode} ({string.Join(", ", Args)})";
    }
    public class MirPhi(MirVReg res, List<(string predecessor, MirVReg val)> incoming) : MirInstruction
    {
        public MirVReg Result { get; } = res;
        public List<(string predecessor, MirVReg val)> Incoming { get; } = incoming;

        public override string ToString() => $"{GetType().Name}: ({string.Join(", ", Incoming)})";
    }
    public class MirCopy(MirRegister des, MirRegister source) : MirInstruction
    {
        public MirRegister Destination { get; } = des;
        public MirRegister Source { get; } = source;

        public override string ToString() => $"{GetType().Name} des: {Destination}, source: {Source}";
    }
    public class MirParallelCopy(IReadOnlyList<MirCopy> copies) : MirInstruction
    {
        public IReadOnlyList<MirCopy> Copies { get; } = copies;

        public override string ToString() => $"{GetType().Name}: ({string.Join(", ", Copies)})";
    }

    public abstract class MirOperand;
    public abstract class MirRegister : MirOperand;
    public class MirPhysReg(X64Register register) : MirRegister
    {
        public X64Register Register { get; } = register;

        public override string ToString() => $"{GetType().Name}: {Register}";
    }
    public class MirImmediate(long val, X64Size size) : MirOperand
    {
        public long Value { get; } = val;
        public X64Size Size { get; } = size;

        public override string ToString() => $"{GetType().Name}: {Value} ({Size})";
    }
    public class MirSymbol(string name) : MirOperand
    {
        public string Name { get; } = name;
        public override string ToString() => $"{GetType().Name}: {Name}";
    }
    public class MirFrameAddress(int slotId, int offset, X64Size size) : MirOperand
    {
        public int SlotId { get; } = slotId;
        public int Offset { get; } = offset;
        public X64Size Size { get; } = size;

        public override string ToString() => $"{GetType().Name}: v{SlotId} ({Offset}, {Size})";
    }
    public class MirMemory(MirRegister @base, X64Size size, int offset = 0, MirRegister? idx = null, int scale = 1)  : MirOperand
    {
        public MirRegister? Base { get; } = @base;
        public X64Size Size { get; } = size;
        public int Offset { get; } = offset;
        public MirRegister? Idx { get; } = idx;
        public int Scale { get; } = scale;

        public override string ToString()
        {
            string idx = Idx is null ? "" : Scale == 1 ? $" + {Idx}" : $" + {Idx}*{Scale}";

            string offset = Offset switch
            {
                > 0 => $" + {Offset}",
                < 0 => $" - {Offset}",
                _ => ""
            };

            return $"{Size} [{Base}{idx}{Offset}]";
        }
    }
    public class MirRipRelative(string symbol, X64Size size, X64Additional additional = X64Additional.None) : MirOperand
    {
        public string Symbol { get; } = symbol;
        public X64Size Size { get; } = size;
        public X64Additional Additional { get; } = additional;

        public override string ToString() => $"{GetType().Name}: {Symbol} ({Size}, {Additional})";
    }
    public class MirVReg(int id, MirRegBank bank, X64Size size) : MirRegister
    {
        public int Id { get; } = id;
        public MirRegBank Bank { get; } = bank;
        public X64Size Size { get; } = size;

        public override string ToString() => $"v{Id}";
    }

    public enum MirRegBank : byte
    {
        Gpr, Xmm
    }

    [Flags]
    public enum MirAccess : byte
    {
        None = 0,
        Use = 1,
        Def = 2,
        UseDef = Use | Def
    }

    public record struct MirArg(MirOperand Operand, MirAccess Access)
    {
        public override string ToString() => $"{Operand}";
    }
    public class MirIncomingArg(int idx, X64Size size) : MirOperand
    {
        public X64Size Size { get; } = size;
        public int Idx { get; } = idx;
        public int EntryStackOffest => checked(8 + Idx * 8);

        public override string ToString() => $"{GetType().Name}: idx: {Idx} ({Size})";
    }
    public class MirRegView(MirVReg reg, X64Size size) : MirRegister
    {
        public MirVReg Register { get; } = reg;
        public X64Size Size { get; } = size;

        public override string ToString() => $"{GetType().Name}: {Register}";
    }

    public abstract record MirTerminator;
    public record MirJump(string Target) : MirTerminator
    {
        public override string ToString() => $"{GetType().Name}: {Target}";
    }
    public record MirBranch(X64Opcode Opcode, string TrueTarget, string FalseTarget) : MirTerminator
    {
        public override string ToString() => $"{GetType().Name}: {Opcode} ({TrueTarget}, {FalseTarget})";
    }
    public record MirReturn(X64Register? Reg) : MirTerminator
    {
        public override string ToString() => $"{GetType().Name}: {Reg}";
    }

    public record struct MirAsmBinding(MirVReg? Input, MirVReg? Output, X64Register? FixedRegister);
    public class MirInlineAsm(IReadOnlyList<AsmTemplate> instructions, IReadOnlyList<MirAsmBinding> bindings, IReadOnlyList<string> clobbers, bool isVolotile) : MirInstruction 
    {
        public IReadOnlyList<AsmTemplate> Instructions { get; } = instructions;
        public IReadOnlyList<MirAsmBinding> Bindings { get; } = bindings;
        public IReadOnlyList<string> Clobbers { get; } = clobbers;
        public bool IsVolotile { get; } = isVolotile;
    }

    public partial class x64MIR
    {
        private static readonly X64Register[] IntegerArgs = [rcx, rdx, r8, r9];
        private static readonly X64Register[] FloatArgs = [xmm0, xmm1, xmm2, xmm3];
        private static readonly X64Register[] CallClobbers = [rax, rcx, rdx, r8, r9, r10, r11, xmm0, xmm1, xmm2, xmm3, xmm4, xmm5];
    }

    public static class MirPrinter
    {
        public static void Print(List<MirFunc> funcs)
        {
            Console.WriteLine("Mir");

            foreach (var function in funcs)
            {
                Console.WriteLine($"  {function}");

                foreach (var block in function.Blocks)
                {
                    Console.WriteLine($"      {block}");

                    foreach (var instruction in block.Instructions) Console.WriteLine($"          {instruction}");

                    Console.WriteLine($"      {block.Terminator}");
                }
            }
        }
    }
}
