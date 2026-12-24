using Best_language.src.back.Instructions;
using Best_language.src.front;
using Best_language.src.front.Parser;
using System.Drawing;
using System.Xml.Linq;

namespace Best_language.src.middle
{
    public abstract class IrInstruction;

    public record struct IrValue(int Id, TypeSymbol Type)
    {
        public readonly override string ToString() => $"t{Id}";
    }
    public class IrGlobal(string name, TypeSymbol type, byte[] data) : IrInstruction
    {
        public string Name { get; } = name;
        public TypeSymbol Type { get; } = type;
        public byte[] Data { get; } = data;
        public override string ToString() => $"{GetType().Name}: {Name} ({Type})";
    }
    public class IrGlobalAddress(IrValue address, string name) : IrInstruction
    {
        public string Name { get; } = name;
        public IrValue Address { get; } = address;
        public override string ToString() => $"{GetType().Name}: {Address} ({Name})";
    }
    public class IrFunc(string name, int? variadicStart) : IrInstruction
    {
        public string Name { get; } = name;
        public int? VariadicStart { get; } = variadicStart;
        public List<IrBlock> Blocks { get; } = [];

        public override string ToString() => $"{GetType().Name}: {Name}";
    }
    public class IrBlock(string label, IrTerminator? terminator = null)
    {
        public string Label { get; } = label;
        public List<IrInstruction> Instructions { get; set; } = [];
        public IrTerminator? Terminator { get; set; } = terminator;

        public override string ToString() => $"{GetType().Name}: {Label}";
    }

    public abstract class IrTerminator;
    public class IrJump(string target) : IrTerminator
    {
        public string Target { get; } = target;

        public override string ToString() => $"{GetType().Name}: {Target}";
    }
    public class IrRet(IrValue? res = null) : IrTerminator
    {
        public IrValue? Res { get; } = res;
        public override string ToString() => $"{GetType().Name}: {Res}";
    }

    public class IrBranch(IrValue condition, string trueTarget, string flaseTarget) : IrTerminator
    {
        public string TrueTarget { get; } = trueTarget;
        public string FlaseTarget { get; } = flaseTarget;
        public IrValue Condition { get; } = condition;

        public override string ToString() => $"{GetType().Name}: {Condition} ({TrueTarget}, {FlaseTarget})";
    }

    public class IrLoadFunc(string name, IrValue left, bool isImport) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public string Name { get; } = name;
        public bool IsImport { get; } = isImport;
        public override string ToString() => $"{GetType().Name}: {Left} {Name}";
    }

    public class IrConstant(IrValue left, ulong right, TypeSymbol type) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public ulong Right { get; } = right;
        public TypeSymbol TypeRight { get; } = type;

        public override string ToString() => $"{GetType().Name}: {Left}, {Right}({TypeRight})";
    }

    public class IrArrayConstant(IrValue left, List<IrValue> right, TypeSymbol type) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public List<IrValue> Right { get; } = right;
        public TypeSymbol TypeRight { get; } = type;

        public override string ToString() => $"{GetType().Name}: {Left}, ({string.Join(", ", Right)})({TypeRight})";
    }
    public class IrCopyAggregate(IrValue left, int leftOffset, IrValue right, int rightOffset, int size) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public int LeftOffset { get; } = leftOffset;
        public int RightOffset { get; } = rightOffset;
        public IrValue Right { get; } = right;
        public int Size { get; } = size;

        public override string ToString() => $"{GetType().Name}: {Left} ({LeftOffset}), {Right}({RightOffset}) size: ({Size})";
    }
    public class IrFloatConstant(IrValue left, double right, TypeSymbol type) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public double Right { get; } = right;
        public TypeSymbol TypeRight { get; } = type;

        public override string ToString() => $"{GetType().Name}: {Left}, {Right}({TypeRight})";
    }
    public class IrBinary(Operation op, IrValue left, IrValue right, IrValue result) : IrInstruction
    {
        public Operation Op { get; } = op;
        public IrValue Left { get; } = left;
        public IrValue Right { get; } = right;

        public IrValue Result { get; } = result;

        public override string ToString() => $"{GetType().Name}: {Result} ({Result.Type}), {Left} {Op} {Right}";
    }
    public class IrConversion(IrValue left, IrValue right) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public IrValue Right { get; } = right;

        public override string ToString() => $"{GetType().Name}: {Left} ({Left.Type}), {Right} ({Right.Type})";
    }
    public class IrUnary(Operation op, IrValue right, IrValue result) : IrInstruction
    {
        public Operation Op { get; } = op;
        public IrValue Right { get; } = right;

        public IrValue Result { get; } = result;

        public override string ToString() => $"{GetType().Name}: {Result}, {Right} ({Op})";
    }
    public class IrVariable(IrValue left, IrValue right) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public IrValue Right { get; } = right;

        public override string ToString() => $"{GetType().Name}: {Left} ({Left.Type}), {Right}({Right.Type})";
    }
    public class IrDeclaration(IrValue left, int alignment = 1) : IrInstruction
    {
        public int Alignment { get; } = alignment;
        public IrValue Left { get; } = left;

        public override string ToString() => $"{GetType().Name}: {Left} ({Left.Type}))";
    }
    public class IrParam(IrValue left, int idx) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public int Idx { get; } = idx;

        public override string ToString() => $"{GetType().Name}: {Left} ({Idx})";
    }
    public class IrCall(string name, List<IrValue> @params, IrValue res, bool isVariadic) : IrInstruction
    {
        public string Name { get; } = name;
        public List<IrValue> Params { get; } = @params;
        public IrValue Res { get; } = res;
        public bool IsVariadic { get; } = isVariadic;

        public override string ToString() => $"{GetType().Name}: {Name}, {string.Join(", ", Params)} ({Res})";
    }

    public class IrCallPointer(IrValue target, List<IrValue> @params, IrValue res, bool isVariadic) : IrInstruction
    {
        public IrValue Target { get; } = target;
        public List<IrValue> Params { get; } = @params;
        public IrValue Res { get; } = res;
        public bool IsVariadic { get; } = isVariadic;

        public override string ToString() => $"{GetType().Name}: {Target}, {string.Join(", ", Params)} ({Res})";
    }

    public class IrLoad(IrValue left, IrValue right, int offset) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public IrValue Right { get; } = right;
        public int Offset { get; } = offset;

        public override string ToString() => $"{GetType().Name}: {Left}, {Right} (_offset: {Offset})";

    }
    public class IrIndexedAddress(IrValue left, IrValue baseAddress, IrValue index, int step) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public IrValue BaseAddress { get; } = baseAddress;
        public IrValue Index { get; } = index;
        public int Step { get; } = step;

        public override string ToString() => $"{GetType().Name}: {Left}, {BaseAddress} + index: {Index} * step: {Step})";

    }
    public class IrStore(IrValue left, int offset, IrValue right) : IrInstruction
    {
        public IrValue Left { get; } = left;
        public int Offset { get; } = offset;
        public IrValue Right { get; } = right;

        public override string ToString() => $"{GetType().Name}: {Left} (_offset: {Offset}), {Right}";

    }
    public class IrVaStart(IrValue res, int fixedCount) : IrInstruction
    {
        public IrValue Result { get; } = res;
        public int FixedCount { get; } = fixedCount;

        public override string ToString() => $"{GetType().Name}: {Result} ({FixedCount}))";
    }

    public record struct IrAsmBinding(IrValue? input, IrValue? output, X64Register? FixedReg = null);
    public class IrInlineAsm(List<AsmTemplate> instructions, IrAsmBinding[] bindings, List<string> cobbers, bool isVolotile) : IrInstruction
    {
        public List<AsmTemplate> Instructions { get; } = instructions;
        public IrAsmBinding[] Bindings { get; } = bindings;
        public List<string> Cobbers { get; } = cobbers;
        public bool IsVolatile { get; } = isVolotile;

        public override string ToString() => $"{GetType().Name}";
    }

    public class IrProgram : IrInstruction
    {
        public List<IrFunc> Functions { get; } = [];
    }

    public class IrPhi(IrValue res) : IrInstruction
    {
        public IrValue Result { get; } = res;
        public List<(string fromWhere, IrValue value)> Incoming { get; } = [];

        public override string ToString() => $"{GetType().Name}: {Result} ({string.Join(", ", Incoming)})";
    }
    public class IrUndef(IrValue right) : IrInstruction
    {
        public IrValue Right { get; } = right;
    }

    public static class IrPrinter
    {
        public static void Print(IrProgram root)
        {
            Console.WriteLine("Ir");
            
            foreach(var function in root.Functions)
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
