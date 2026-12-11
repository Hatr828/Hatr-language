using System;
using System.Collections.Generic;
using System.Drawing;
using System.Numerics;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace Best_language.src.front
{
    public abstract class TypeSymbol(string name, bool isConst)
    {
        public string Name { get; set; } = name;
        public bool isConst { get; } = isConst;
    }

    public class UndefineTypeSymbol(string name) : TypeSymbol(name, false);

    public class IntegerTypeSymbol(string name, TypeSize size, bool isSigned, bool isConst = false) : TypeSymbol(name, isConst)
    {
        public TypeSize Size { get; } = size;
        public bool IsSigned { get; } = isSigned;
        public override string ToString() => $"{GetType().Name} ({Name}: {Size}, {IsSigned})";
    }

    public class FloatTypeSymbol(string name, TypeSize size, bool isConst = false) : TypeSymbol(name, isConst)
    {
        public TypeSize Size { get; } = size;
        public override string ToString() => $"{GetType().Name} ({Name}: {Size})";
    }

    public class BoolTypeSymbol(bool isConst = false) : TypeSymbol("bool", isConst)
    {
        public override string ToString() => $"{GetType().Name} ({Name})";
    }

    public class VoidTypeSymbol() : TypeSymbol("void", false)
    {
        public override string ToString() => $"{GetType().Name} ({Name})";
    }

    public class PointerTypeSymbol(TypeSymbol elementType, bool isConst = false) : TypeSymbol($"{elementType}*", elementType.isConst)
    {
        public TypeSymbol ElementType { get; set; } = elementType;
        public bool isPointerConst { get; } = isConst;
        public override string ToString() => $"{GetType().Name} ({Name})";
    }

    public class TypedefTypeSymbol(TypeSymbol elementType) : TypeSymbol($"{elementType}*", elementType.isConst)
    {
        public TypeSymbol ElementType { get; } = elementType;
        public override string ToString() => $"{GetType().Name} ({Name})";
    }


    public class EnumTypeSymbol(string? name, IntegerTypeSymbol enumType, bool isConst = false) : TypeSymbol(name!, isConst)
    {
        public IntegerTypeSymbol EnumType { get; } = enumType;

        public Dictionary<string, ulong> Members { get; } = [];
        public override string ToString() => $"{GetType().Name} ({Name ?? "No name"})";
    }
    public class UnionTypeSymbol(string? name, int size, int alignment, List<FieldType> fields, bool isConst = false) : TypeSymbol(name!, isConst)
    {
        public List<FieldType> Fields { get; } = fields;
        public int Size { get; set; } = size;
        public int Alignment { get; set; } = alignment;

        public override string ToString() => $"{GetType().Name} ({Name ?? "No name"})";
    }
    public class VariadicTypeSymbol() : TypeSymbol("variadic", false);
    public class StructTypeSymbol(string? name, int size, int alignment, List<FieldType> fields, bool isConst = false) : TypeSymbol(name!, isConst)
    {
        public List<FieldType> Fields { get; } = fields;
        public int Size { get; set; } = size;
        public int Alignment { get; set; } = alignment;

        public override string ToString() => $"{GetType().Name} ({Name ?? "No name"})";
    }
    public class FieldType(TypeSymbol type, string name) : TypeSymbol("field", false)
    {
        public TypeSymbol Type { get; set; } = type;
        public new string Name { get; set; } = name;
        public int Offset { get; set; }

        public override string ToString() => $"{GetType().Name} offset: {Offset} ({Type})";
    }
    public class ArrayTypeSymbol(int size, TypeSymbol type) : TypeSymbol("array", type.isConst)
    {
        public TypeSymbol Type { get; } = type;
        public int Size { get; set; } = size;

        public override string ToString() => $"{GetType().Name} ({Type})";
    }
    public class FunctionTypeSymbol(TypeSymbol returnType, string name, List<TypeSymbol>? paramsTypes = null) : TypeSymbol("function", false)
    {
        public new string Name { get; } = name;
        public TypeSymbol ReturnType { get; set; } = returnType;
        public List<TypeSymbol> ParamsTypes { get; } = paramsTypes ?? [];
    }

    public enum TypeSize
    {
        @byte = 1, word = 2, dword = 4, qword = 8,
    }

    public static class TypeTable
    {
        public static VoidTypeSymbol Void { get; } = new();
        public static BoolTypeSymbol Bool { get; } = new();
        public static VariadicTypeSymbol Variadic { get; } = new();

        public static IntegerTypeSymbol Int8 { get; } = new("i8", TypeSize.@byte, true);
        public static IntegerTypeSymbol UInt8 { get; } = new("u8", TypeSize.@byte, false);
        public static IntegerTypeSymbol Int16 { get; } = new("i16", TypeSize.word, true);
        public static IntegerTypeSymbol UInt16 { get; } = new("u16", TypeSize.word, false);
        public static IntegerTypeSymbol Int32 { get; } = new("i32", TypeSize.dword, true);
        public static IntegerTypeSymbol UInt32 { get; } = new("u32", TypeSize.dword, false);
        public static IntegerTypeSymbol Int64 { get; } = new("i64", TypeSize.qword, true);
        public static IntegerTypeSymbol UInt64 { get; } = new("u64", TypeSize.qword, false);

        public static IntegerTypeSymbol Long { get; } = new("long", TypeSize.qword, true);
        public static IntegerTypeSymbol ULong { get; } = new("ulong", TypeSize.qword, false);

        public static FloatTypeSymbol Float { get; } = new("float", TypeSize.dword);
        public static FloatTypeSymbol Double { get; } = new("double", TypeSize.qword);

        public static IntegerTypeSymbol Char { get; } = new("char", TypeSize.@byte, true);
        public static UndefineTypeSymbol Enum { get; } = new UndefineTypeSymbol("enum");
        public static UndefineTypeSymbol Struct { get; } = new UndefineTypeSymbol("struct");
        public static UndefineTypeSymbol Union { get; } = new UndefineTypeSymbol("union");

        private static readonly Dictionary<TypeSymbol, PointerTypeSymbol> _pointers = [];

        public static PointerTypeSymbol GetPointer(TypeSymbol elementType)
        {
            if(!_pointers.TryGetValue(elementType, out var pointerType))
            {
                pointerType = new PointerTypeSymbol(elementType);
                _pointers.Add(elementType, pointerType);
            }

            return pointerType;
        }

        public static int GetTypeSize(TypeSymbol type) => type switch
        {
            IntegerTypeSymbol integer => (int)integer.Size,
            FloatTypeSymbol fp => (int)fp.Size,
            EnumTypeSymbol @enum => GetTypeSize(@enum.EnumType),
            PointerTypeSymbol => 8,
            ArrayTypeSymbol arr => GetTypeSize(arr.Type) * arr.Size,
            StructTypeSymbol st => st.Size != -1 ? st.Size : throw new ArgumentException(""),
            UnionTypeSymbol union => union.Size != -1 ? union.Size : throw new ArgumentException(""),

            _ => throw new NotImplementedException()
        };
    }
}
