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
        public Dictionary<string, BoundVariableDeclaration> globalVariables_BoundTree = [];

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

            /// ucrt

            ["malloc"] = "ucrtbase.dll",
            ["calloc"] = "ucrtbase.dll",
            ["realloc"] = "ucrtbase.dll",
            ["free"] = "ucrtbase.dll",
            ["memcpy"] = "ucrtbase.dll",
            ["memmove"] = "ucrtbase.dll",
            ["memset"] = "ucrtbase.dll",
            ["memcmp"] = "ucrtbase.dll",
            ["memcpy"] = "ucrtbase.dll",
            ["memchr"] = "ucrtbase.dll",

            ["strlen"] = "ucrtbase.dll",
            ["strcmp"] = "ucrtbase.dll",
            ["strncmp"] = "ucrtbase.dll",
            ["strcpy"] = "ucrtbase.dll",
            ["strncpy"] = "ucrtbase.dll",
            ["strcat"] = "ucrtbase.dll",
            ["strchr"] = "ucrtbase.dll",
            ["strstr"] = "ucrtbase.dll",
            ["_stripcmp"] = "ucrtbase.dll",

            ["fopen"] = "ucrtbase.dll",
            ["fclose"] = "ucrtbase.dll",
            ["fwrite"] = "ucrtbase.dll",
            ["fread"] = "ucrtbase.dll",
            ["fseek"] = "ucrtbase.dll",
            ["ftell"] = "ucrtbase.dll",
            ["_fseeki64"] = "ucrtbase.dll",
            ["_ftelli64"] = "ucrtbase.dll",
            ["fflush"] = "ucrtbase.dll",
            ["feof"] = "ucrtbase.dll",
            ["ferror"] = "ucrtbase.dll",
            ["fgets"] = "ucrtbase.dll",
            ["fputs"] = "ucrtbase.dll",
            ["puts"] = "ucrtbase.dll",
            ["putchar"] = "ucrtbase.dll",
            ["getchar"] = "ucrtbase.dll",
            ["remove"] = "ucrtbase.dll",
            ["rename"] = "ucrtbase.dll",

            ["atoi"] = "ucrtbase.dll",
            ["strtol"] = "ucrtbase.dll",
            ["strtoul"] = "ucrtbase.dll",
            ["strtod"] = "ucrtbase.dll",
            ["abs"] = "ucrtbase.dll",
            ["qsort"] = "ucrtbase.dll",
            ["bsearch"] = "ucrtbase.dll",
            ["rand"] = "ucrtbase.dll",
            ["srand"] = "ucrtbase.dll",
            ["getenv"] = "ucrtbase.dll",
            ["_errno"] = "ucrtbase.dll",
            ["strerror"] = "ucrtbase.dll",
            ["exit"] = "ucrtbase.dll",
            ["abort"] = "ucrtbase.dll",

            ["sqrt"] = "ucrtbase.dll",
            ["pow"] = "ucrtbase.dll",
            ["sin"] = "ucrtbase.dll",
            ["cos"] = "ucrtbase.dll",
            ["atan2"] = "ucrtbase.dll",
            ["fabs"] = "ucrtbase.dll",
            ["floor"] = "ucrtbase.dll",
            ["ceil"] = "ucrtbase.dll",
            ["fmod"] = "ucrtbase.dll",
            ["clock"] = "ucrtbase.dll",
            ["_time64"] = "ucrtbase.dll",

            // temporary 
            ["printf"] = "msvcrt.dll",
            ["fprintf"] = "msvcrt.dll",
            ["sprintf"] = "msvcrt.dll",
            ["scanf"] = "msvcrt.dll",
            ["fscanf"] = "msvcrt.dll",
            ["sscanf"] = "msvcrt.dll",
        };
    }

    public enum DataFixupKind
    {
        Data, 
        Function,
    }
}
