using Best_language.src.front;
using Best_language.src.front.Parser;
using Best_language.src.middle;
using System.Net;

namespace Best_language.src.optimizations
{
    public class Mem2Reg
    {
        private int _nextId = 0;
        public int promoted = 0;
        private const TypeSymbolFlags _memoryFlags = TypeSymbolFlags.Static | TypeSymbolFlags.Extern | TypeSymbolFlags.Volatile;

        public void Run(IrProgram program, int nextId)
        {
            _nextId = nextId;
            promoted = 0;
            foreach (var function in program.Functions) Promote(function);
        }

        private void Promote(IrFunc func)
        {
            if (func.Blocks.Count == 0) return;

            var owners = FindPromotableValues(func);
            if (owners.Count == 0) return;

            var blocks = func.Blocks;
            var blocksByLabel = blocks.ToDictionary(block => block.Label);
            var predecessors = blocks.ToDictionary(block => block, _ => new List<IrBlock>());

            foreach (var block in blocks)
            {
                foreach (string s in Successors(block.Terminator!)) predecessors[blocksByLabel[s]].Add(block);
            }

            var reachable = new HashSet<IrBlock>();
            var pending = new Stack<IrBlock>();
            pending.Push(blocks[0]);

            while (pending.TryPop(out var block))
            {
                if (!reachable.Add(block)) continue;

                foreach (string s in Successors(block.Terminator!)) pending.Push(blocksByLabel[s]);
            }

            var lastStores = new Dictionary<(IrBlock, int), IrValue>();
            foreach (var block in blocks)
            {
                foreach (var instruction in block.Instructions)
                {
                    if (instruction is IrStore store && owners.TryGetValue(store.Left.Id, out var slot)) lastStores[(block, slot.Id)] = store.Right;
                }
            }

            var valsAtEntry = new Dictionary<(IrBlock, int), IrValue>();
            var phis = func.Blocks.ToDictionary(block => block, _ => new List<IrInstruction>());
            var undefs = func.Blocks.ToDictionary(block => block, _ => new List<IrInstruction>());

            foreach (var block in blocks)
            {
                var current = new Dictionary<int, IrValue>();
                var rewritten = new List<IrInstruction>(block.Instructions.Count);

                foreach (var instruction in block.Instructions)
                {
                    switch (instruction)
                    {
                        case IrDeclaration dec when owners.ContainsKey(dec.Left.Id):
                        case IrUnary { Op: Operation.ReferenceOf } address when owners.ContainsKey(address.Right.Id):
                            break;

                        case IrStore store when owners.TryGetValue(store.Left.Id, out var storedSlot):
                            current[storedSlot.Id] = store.Right;
                            break;

                        case IrLoad load when owners.TryGetValue(load.Right.Id, out var loadedSlot):
                            if (!current.TryGetValue(loadedSlot.Id, out var val))
                            {
                                val = ReadAtEntry(block, loadedSlot);
                                current.Add(loadedSlot.Id, val);
                            }

                            rewritten.Add(new IrVariable(load.Left, val));
                            break;
                        default:
                            rewritten.Add(instruction);
                            break;
                    }
                }

                block.Instructions = rewritten;
            }

            foreach (var block in blocks)
            {
                block.Instructions.InsertRange(0, phis[block]);
                int fistNonPhi = 0;

                while (fistNonPhi < block.Instructions.Count && block.Instructions[fistNonPhi] is IrPhi) fistNonPhi++;

                block.Instructions.InsertRange(fistNonPhi, undefs[block]);
            }

            promoted += owners.Count(pair => pair.Key == pair.Value.Id);

            IrValue ReadAtExit(IrBlock block, IrValue slot) => lastStores.TryGetValue((block, slot.Id), out var stored) ? stored : ReadAtEntry(block, slot);

            IrValue ReadAtEntry(IrBlock block, IrValue slot)
            {
                var key = (block, slot.Id);
                if (valsAtEntry.TryGetValue(key, out var t)) return t;

                var incoming = predecessors[block];
                if (incoming.Count == 0)
                {
                    var undef = NewIrValue(slot.Type);
                    valsAtEntry.Add(key, undef);
                    undefs[block].Add(new IrUndef(undef));
                    return undef;
                }

                if (incoming.Count == 1 && reachable.Contains(block))
                {
                    var val = ReadAtExit(incoming[0], slot);
                    valsAtEntry[key] = val;
                    return val;
                }

                var res = NewIrValue(slot.Type);
                var phi = new IrPhi(res);
                valsAtEntry.Add(key, res);
                phis[block].Add(phi);

                foreach (var predecessor in incoming) phi.Incoming.Add((predecessor.Label, ReadAtExit(predecessor, slot)));

                return res;
            }
        }

        private Dictionary<int, IrValue> FindPromotableValues(IrFunc func)
        {
            var owners = new Dictionary<int, IrValue>();
            foreach (var block in func.Blocks)
            {
                foreach (var instruction in block.Instructions)
                {
                    if (instruction is IrUnary { Op: Operation.ReferenceOf } address && owners.TryGetValue(address.Right.Id, out var slot))
                        owners.Add(address.Result.Id, slot);
                    else if (instruction is IrDeclaration dec && (dec.Left.Type.Flags & _memoryFlags) == 0 && dec.Left.Type is IntegerTypeSymbol or BoolTypeSymbol or FloatTypeSymbol or PointerTypeSymbol)
                        owners.Add(dec.Left.Id, dec.Left);
                }
            }

            var rejected = new HashSet<int>();
            foreach (var block in func.Blocks)
            {
                foreach (var instruction in block.Instructions)
                {
                    var uses = IrLowering.GetValues(instruction).uses;
                    for (int i = 0; i < uses.Length; i++)
                    {
                        var use = uses[i];
                        if (!owners.TryGetValue(use.Id, out var slot)) continue;

                        bool allowed = instruction switch
                        {
                            IrUnary { Op: Operation.ReferenceOf } address => use.Id == slot.Id && address.Result.Type is PointerTypeSymbol pointer && IsSameMemoryType(pointer.ElementType, slot.Type),

                            IrLoad { Offset: 0} load => use.Id != slot.Id && i == 0 && IsSameMemoryType(load.Left.Type, slot.Type),

                            IrStore { Offset: 0 } store => use.Id != slot.Id && i == 0 && IsSameMemoryType(store.Right.Type, slot.Type),
                            _ => false,
                        };

                        if (!allowed) rejected.Add(slot.Id);
                    }
                }

                var exposed = block.Terminator switch
                {
                    IrBranch x => x.Condition,
                    IrRet x => x.Res,
                    _ => null,
                };

                if (exposed is { } val && owners.TryGetValue(val.Id, out var t)) rejected.Add(t.Id);
            }

            return owners.Where(pair => !rejected.Contains(pair.Value.Id)).ToDictionary();
        }

        private bool IsSameMemoryType(TypeSymbol left, TypeSymbol right) => left == right && (left.Flags & TypeSymbolFlags.Volatile) == 0;

        private string[] Successors(IrTerminator terminator) => terminator switch
        {
            IrJump x => [x.Target],
            IrRet x => [],
            IrBranch x => [x.FlaseTarget, x.TrueTarget],
            _ => throw new NotImplementedException(),
        };

        private IrValue NewIrValue(TypeSymbol type) => new(checked(_nextId++), type);
    }
}
