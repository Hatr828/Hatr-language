using Best_language.src.back.Instructions;
using Best_language.src.middle;
using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src
{
    public class Fixups
    {
        // Ir
        public List<(IrGlobal source, int slotOffset, string targetSymbol, int offset)> dataAddressFixups = [];
        public Dictionary<string, IrGlobal> globalVariables = [];

        // CodeGen
        public readonly List<byte> globalData = [];
        public readonly Dictionary<string, int> dataOffsets = [];

        // Encoder 
        public List<PeImport> importFixups = [];
        public List<X64Label> dataFixups = [];
    }
}
