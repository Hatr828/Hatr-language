using Best_language.src.back.Instructions;
using Best_language.src.middle;
using System;
using System.Collections.Generic;
using System.Reflection.PortableExecutable;
using System.Text;

namespace Best_language.src
{
    public class Fixups
    {
        // BindTree
        public HashSet<string> imports = [];
        public Dictionary<string, BoundVariableDeclaration> globalVariables_BoundTree = [];

        // Ir
        public List<(IrGlobal source, int slotOffset, string targetSymbol, int offset, DataFixupKind kind)> dataAddressFixups = [];
        public Dictionary<string, string> ImportGags { get; } = new();
        public Dictionary<string, IrGlobal> globalVariables = [];

        // CodeGen
        public readonly Dictionary<string, int> dataOffsets = [];

        // Encoder 
        public readonly List<byte> globalData = [];
        public Dictionary<string, int> labels = [];
        public List<PeImport> importFixups = [];
        public List<X64Label> dataFixups = [];

        static Fixups()
        {   
            foreach (string dll in new[] { "ucrtbase.dll", "kernel32.dll", "msvcrt.dll", "winmm.dll" })
            {
                string path = Path.Combine(Environment.SystemDirectory, dll);

                if (!File.Exists(path))
                {
                    Console.Error.WriteLine($"WARNING: DLL not found: {path}");
                }

                foreach (string name in GetExportNames(path)) dlls.TryAdd(name, dll);
            }

            if (!Directory.Exists(Program.baseCodePath))
            {
                Console.Error.WriteLine($"warning: DLL diretory not found {Program.baseCodePath}");
            }
            else
            {
                foreach (string path in Directory.EnumerateFiles(Program.baseCodePath, "*.dll"))
                {
                    var dll = Path.GetFileName(path);
                    foreach (string name in GetExportNames(path)) dlls.TryAdd(name, dll);
                }
            }

            dlls.TrimExcess();
        }

        // etc
        public static readonly Dictionary<string, string> dlls = new();
        private static List<string> GetExportNames(string dllPath)
        {
            using var pe = new PEReader(File.OpenRead(dllPath));
            var directory = pe.PEHeaders.PEHeader?.ExportTableDirectory ?? default;

            if (directory.RelativeVirtualAddress == 0) return [];

            var exports = pe.GetSectionData(directory.RelativeVirtualAddress).GetReader();

            exports.Offset = 24;
            int nameCount = exports.ReadInt32();

            exports.Offset = 32;
            int nameTableRva = exports.ReadInt32();

            if (nameCount == 0) return [];
            var names = new List<string>(nameCount);

            var nameTable = pe.GetSectionData(nameTableRva).GetReader();

            for (int i = 0; i < nameCount; i++)
            {
                int nameRva = nameTable.ReadInt32();
                var name = pe.GetSectionData(nameRva).GetReader();

                int length = name.IndexOf(0);
                if (length < 0) throw new BadImageFormatException("Invalid dll format");

                names.Add(name.ReadUTF8(length));
            }

            return names;
        }
    }

    public enum DataFixupKind
    {
        Data, 
        Function,
    }
}
