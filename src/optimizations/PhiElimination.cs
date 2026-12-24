using Best_language.src.back;
using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src.optimizations
{
    public class PhiElimination
    {
        public static void Run(List<MirFunc> funcs)
        {
            foreach (var func in funcs) Run(func);
        }

        private static void Run(MirFunc func)
        {
            int originalBlockCount = func.Blocks.Count;
            var blockByLabel = func.Blocks.ToDictionary(block => block.Label);
            int nextEdgeId = 0;

            for (int i = 0; i < originalBlockCount; i++)
            {
                var target = func.Blocks[i];
                Dictionary<string, List<MirCopy>>? copiesByPredecessor = null;

                foreach (var instruction in target.Instructions)
                {
                    if (instruction is not MirPhi phi) continue;

                    copiesByPredecessor ??= new();

                    foreach (var (predecessor, val) in phi.Incoming)
                    {
                        if (phi.Result.Id == val.Id) continue;

                        if (!copiesByPredecessor.TryGetValue(predecessor, out var copies))
                        {
                            copies = [];
                            copiesByPredecessor.Add(predecessor, copies);
                        }

                        copies.Add(new MirCopy(phi.Result, val));
                    }
                }

                if (copiesByPredecessor is null) continue;

                foreach (var (label, copies) in copiesByPredecessor)
                {
                    var predecessor = blockByLabel[label];
                    var parallelCopy = new MirParallelCopy(copies);

                    switch (predecessor.Terminator)
                    {
                        case MirJump jump when jump.Target == target.Label:
                        case MirBranch same when same.TrueTarget == target.Label && same.FalseTarget == target.Label:
                            predecessor.Instructions.Add(parallelCopy);
                            break;
                        case MirBranch branch when branch.TrueTarget == target.Label || branch.FalseTarget == target.Label:
                            string edgeLabel = $"__{func.Name}_phi_edge_{nextEdgeId++}";

                            var edge = new MirBlock(edgeLabel) { Terminator = new MirJump(target.Label) };
                            edge.Instructions.Add(parallelCopy);

                            predecessor.Terminator = branch.TrueTarget == target.Label ? branch with { TrueTarget = edgeLabel } : branch with { FalseTarget = edgeLabel };
                            blockByLabel.Add(edgeLabel, edge);
                            func.Blocks.Add(edge);
                            break;
                        default: throw new InvalidOperationException("Phi has not CFG edge");
                    }
                }

                target.Instructions.RemoveAll(x => x is MirPhi);
            }
        }
    }
}
