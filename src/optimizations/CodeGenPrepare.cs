using Best_language.src.front;
using Best_language.src.middle;
using static Best_language.src.front.Parser.Operation;

namespace Best_language.src.optimizations
{
    public class CodeGenPrepare
    {
        public int moved = 0;

        public void Run(IrProgram program)
        {
            moved = 0;
            foreach (var func in program.Functions) Prepare(func);
        }

        private void Prepare(IrFunc func)
        {
            var candidates = new Dictionary<int, (IrBlock block, int position, IrInstruction instruction)>();
            foreach (var block in func.Blocks)
            {
                for (int i = 0; i < block.Instructions.Count; i++)
                {
                    var instruction = block.Instructions[i];
                    IrValue? res = instruction switch
                    {
                        IrIndexedAddress { Step: 1 or 2 or 4 or 8} address => address.Left,
                        IrBinary x when IsIntegerComparison(x) => x.Result,
                        _ => null
                    };

                    if (res is { } val) candidates.Add(val.Id, (block, i, instruction));
                }
            }

            if (candidates.Count == 0) return;

            var uses = new Dictionary<int, (IrBlock block, int position, IrInstruction? instruction)?>();
            foreach (var block in func.Blocks)
            {
                for (int i = 0; i < block.Instructions.Count; i++)
                {
                    var instruction = block.Instructions[i];
                    foreach (var operand in IrLowering.GetValues(instruction).uses) RecordUse(operand, block, i, instruction);
                }

                foreach (var operand in GetUses(block.Terminator!)) RecordUse(operand, block, block.Instructions.Count, null);
            }

            var moved = new HashSet<IrInstruction>();
            var affecteBlocks = new HashSet<IrBlock>();
            var addressedByUser = new Dictionary<IrInstruction, IrIndexedAddress>();
            var comparisonByBlock = new Dictionary<IrBlock, IrBinary>();

            foreach (var (id, source) in candidates)
            {
                if (!uses.TryGetValue(id, out var t) || t is not { } use) continue;

                if (source.block == use.block && source.position + 1 >= use.position) continue;

                if (source.instruction is IrIndexedAddress address && (use.instruction is IrLoad load && load.Right.Id == id || use.instruction is IrStore store && store.Left.Id == id))
                    addressedByUser.Add(use.instruction, address);
                else if (source.instruction is IrBinary comparison && use.instruction is null && use.block.Terminator is IrBranch branch && branch.Condition.Id == id)
                    comparisonByBlock.Add(use.block, comparison);
                else continue;

                moved.Add(source.instruction);
                affecteBlocks.Add(source.block);
                affecteBlocks.Add(use.block);
            }

            foreach (var block in affecteBlocks)
            {
                var rewritten = new List<IrInstruction>(block.Instructions.Count);

                foreach (var instruction in block.Instructions)
                {
                    if (addressedByUser.TryGetValue(instruction, out var address)) rewritten.Add(address);

                    if (!moved.Contains(instruction)) rewritten.Add(instruction);
                }

                if (comparisonByBlock.TryGetValue(block, out var comparison)) rewritten.Add(comparison);

                block.Instructions = rewritten;
            }

            this.moved += moved.Count;

            void RecordUse(IrValue operand, IrBlock block, int pos, IrInstruction? instruction)
            {
                if (!candidates.ContainsKey(operand.Id)) return;

                if (!uses.TryAdd(operand.Id, (block, pos, instruction))) uses[operand.Id] = null;
            }
        }

        private IrValue[] GetUses(IrTerminator terminator) => terminator switch
        {
            IrBranch x => [x.Condition],
            IrRet { Res: { } x } => [x],
            IrJump or IrRet => [],
            _ => throw new NotSupportedException()
        };

        private bool IsIntegerComparison(IrBinary comparison) =>
            comparison.Left.Type is IntegerTypeSymbol or BoolTypeSymbol && comparison.Right.Type is IntegerTypeSymbol or BoolTypeSymbol &&
            comparison.Op is EqualsEquals or NotEquals or LessThan or LessThanOrEqual or GreaterThan or GreaterThanOrEqual;
    }
}
