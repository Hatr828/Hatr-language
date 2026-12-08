using Best_language.src.back.Instructions;
using Best_language.src.middle;
using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src
{
    public class Fixups
    {
        // BindTree
        public HashSet<string> imports = [];
        public List<BoundVariableDeclaration> globalVariables_BoundTree = [];

        // Ir
        public List<(IrGlobal source, int slotOffset, string targetSymbol, int offset, DataFixupKind kind)> dataAddressFixups = [];
        public Dictionary<string, IrGlobal> globalVariables = [];

        // CodeGen
        public readonly Dictionary<string, int> dataOffsets = [];

        // Encoder 
        public readonly List<byte> globalData = [];
        public Dictionary<string, int> labels = [];
        public List<PeImport> importFixups = [];
        public List<X64Label> dataFixups = [];

        // etc
        public readonly Dictionary<string, string> dlls = new()
        {
            ["GetStdHandle"] = "kernel32.dll",
            ["ExitProcess"] = "kernel32.dll",

            ["GetProcessHeap"] = "kernel32.dll",
            ["HeapAlloc"] = "kernel32.dll",
            ["HeapFree"] = "kernel32.dll",

            ["CreateFileA"] = "kernel32.dll",
            ["CloseHandle"] = "kernel32.dll",
            ["ReadFile"] = "kernel32.dll",
            ["WriteFile"] = "kernel32.dll",
            ["GetLastError"] = "kernel32.dll",
            ["SetFilePointerEx"] = "kernel32.dll",
        };
    }

    public enum DataFixupKind
    {
        Data, 
        Function,
    }
}
