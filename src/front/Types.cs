using Best_language.src.front.Parser;
using System.Runtime.CompilerServices;
using System.Security.Cryptography.X509Certificates;
using Attribute = Best_language.src.front.Parser.Attribute;

namespace Best_language.src.front
{
    public abstract class TypeSymbol(string name, Attribute attribute, TypeSymbolFlags flags)
    {
        public string Name { get; set; } = name;
        public Attribute Attribute { get; set; } = attribute;
        public TypeSymbolFlags Flags { get; set; } = flags;

        public static bool operator ==(TypeSymbol? left, TypeSymbol? right) => object.Equals(left, right);
        public static bool operator !=(TypeSymbol? left, TypeSymbol? right) => !(left == right);

        public override bool Equals(object? obj)
        {
            if (ReferenceEquals(this, obj)) return true;
            if (obj is not TypeSymbol type) return false;

            if (this.GetType() != obj.GetType()) return false;

            return (this, obj) switch
            {
                (IntegerTypeSymbol x, IntegerTypeSymbol y) => x.Size == y.Size && x.IsSigned == y.IsSigned,
                (FloatTypeSymbol x, FloatTypeSymbol y) => x.Size == y.Size,

                (VoidTypeSymbol x, VoidTypeSymbol y) => true,
                (UndefineTypeSymbol x, UndefineTypeSymbol y) => x.Name == y.Name,
                (VariadicTypeSymbol x, VariadicTypeSymbol y) => true,
                (BoolTypeSymbol x, BoolTypeSymbol y) => true,

                (PointerTypeSymbol x, PointerTypeSymbol y) => x.ElementType == y.ElementType,
                (ArrayTypeSymbol x, ArrayTypeSymbol y) => x.Type == y.Type,
                (FunctionTypeSymbol x, FunctionTypeSymbol y) => x.ReturnType == y.ReturnType && x.ParamsTypes.SequenceEqual(y.ParamsTypes),

                (StructTypeSymbol x, StructTypeSymbol y) => x.TypeId == y.TypeId,
                (UnionTypeSymbol x, UnionTypeSymbol y) => x.TypeId == y.TypeId,

                _ => false,
            };
        }

        public override int GetHashCode()
        {
            int hash = this switch
            {
                IntegerTypeSymbol x => HashCode.Combine(x.Size, x.IsSigned),
                FloatTypeSymbol x => (int)x.Size,
                PointerTypeSymbol x => x.ElementType.GetHashCode(),
                ArrayTypeSymbol x => x.Type.GetHashCode(),
                FunctionTypeSymbol x => HashCode.Combine(x.ReturnType, x.ParamsTypes.Count),

                BoolTypeSymbol or VoidTypeSymbol or VariadicTypeSymbol => 0,

                StructTypeSymbol x => x.TypeId.GetHashCode(),
                UnionTypeSymbol x => x.TypeId.GetHashCode(),

                _ => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(this),
            };

            return HashCode.Combine(hash, this.GetType());
        }

        public TypeSymbol Copy() => (TypeSymbol)this.MemberwiseClone();
    }

    public class UndefineTypeSymbol(string name) : TypeSymbol(name, default, default);

    public class IntegerTypeSymbol(string name, TypeSize size, bool isSigned) : TypeSymbol(name, default, default)
    {
        public TypeSize Size { get; } = size;
        public bool IsSigned { get; } = isSigned;
        public override string ToString() => $"{GetType().Name} ({Name}: {Size}, {IsSigned})";
    }

    public class FloatTypeSymbol(string name, TypeSize size) : TypeSymbol(name, default, default)
    {
        public TypeSize Size { get; } = size;
        public override string ToString() => $"{GetType().Name} ({Name}: {Size})";
    }

    public class BoolTypeSymbol() : TypeSymbol("bool", default, default)
    {
        public override string ToString() => $"{GetType().Name} ({Name})";
    }

    public class VoidTypeSymbol() : TypeSymbol("void", default, default)
    {
        public override string ToString() => $"{GetType().Name} ({Name})";
    }

    public class PointerTypeSymbol(TypeSymbol elementType) : TypeSymbol($"{elementType}*", default, default)
    {
        public TypeSymbol ElementType { get; set; } = elementType;
        public override string ToString() => $"{GetType().Name} ({Name})";
    }

    public class TypedefTypeSymbol(TypeSymbol elementType) : TypeSymbol($"{elementType}*", default, default)
    {
        public TypeSymbol ElementType { get; } = elementType;
        public override string ToString() => $"{GetType().Name} ({Name})";
    }


    public class EnumTypeSymbol(string? name, Attribute attribute, TypeSymbolFlags flags, IntegerTypeSymbol enumType) : TypeSymbol(name!, attribute, flags)
    {
        public IntegerTypeSymbol EnumType { get; } = enumType;

        public Dictionary<string, ulong> Members { get; } = [];
        public override string ToString() => $"{GetType().Name} ({Name ?? "No name"})";
    }
    public class UnionTypeSymbol(string? name, int size, int alignment, int pack, Attribute attribute, TypeSymbolFlags flags, List<FieldType> fields) : TypeSymbol(name!, attribute, flags)
    {
        public List<FieldType> Fields { get; set; } = fields;
        private readonly StrongBox<(int Size, int Alignment)> _layout = new((size, alignment));
        public int Size
        {
            get => _layout.Value.Size;
            set => _layout.Value.Size = value;
        }
        public int Alignment
        {
            get => _layout.Value.Alignment;
            set => _layout.Value.Alignment = value;
        }
        public int AlignmentPack { get; set; } = pack;

        public Guid TypeId { get; } = Guid.NewGuid();
        public override string ToString() => $"{GetType().Name} ({Name ?? "No name"})";
    }
    public class VariadicTypeSymbol() : TypeSymbol("variadic", default, default);
    public class StructTypeSymbol(string? name, int size, int alignment, int pack, Attribute attribute, TypeSymbolFlags flags, List<FieldType> fields) : TypeSymbol(name!, attribute, flags)
    {
        public List<FieldType> Fields { get; set; } = fields;
        private readonly StrongBox<(int Size, int Alignment)> _layout = new((size, alignment));
        public int Size
        {
            get => _layout.Value.Size;
            set => _layout.Value.Size = value;
        }
        public int Alignment
        {
            get => _layout.Value.Alignment;
            set => _layout.Value.Alignment = value;
        }
        public int AlignmentPack { get; set; } = pack;

        public Guid TypeId { get; } = Guid.NewGuid();
        public override string ToString() => $"{GetType().Name} ({Name ?? "No name"})";
    }
    public class FieldType(TypeSymbol type, string name) : TypeSymbol("field", default, default)
    {
        public TypeSymbol Type { get; set; } = type;
        public new string Name { get; set; } = name;
        public int Offset { get; set; }

        public override string ToString() => $"{GetType().Name} offset: {Offset} ({Type})";
    }
    public class ArrayTypeSymbol(int size, TypeSymbol type, Attribute attribute, TypeSymbolFlags flags) : TypeSymbol("array", attribute, flags)
    {
        public TypeSymbol Type { get; } = type;
        public int Size { get; set; } = size;

        public override string ToString() => $"{GetType().Name} ({Type})";
    }
    public class FunctionTypeSymbol(TypeSymbol returnType, string name, Attribute attribute, TypeSymbolFlags flags, List<TypeSymbol>? paramsTypes = null, int? variadicStart = null) : TypeSymbol("function", attribute, flags)
    {
        public new string Name { get; } = name;
        public TypeSymbol ReturnType { get; set; } = returnType;
        public List<TypeSymbol> ParamsTypes { get; } = paramsTypes ?? [];
        public int? VariadicStart { get; set; } = variadicStart;

        public string? AsmName { get; set; } = null;
        public string LinkName => AsmName ?? Name;
    }

    public enum TypeSize
    {
        @byte = 1, word = 2, dword = 4, qword = 8, oword = 16,
    }

    public static class TypeTable
    {
        public static VoidTypeSymbol Void() => new();
        public static BoolTypeSymbol Bool() => new();
        public static VariadicTypeSymbol Variadic() => new();

        public static IntegerTypeSymbol Int8() => new("i8", TypeSize.@byte, true);
        public static IntegerTypeSymbol UInt8() => new("u8", TypeSize.@byte, false);
        public static IntegerTypeSymbol Int16() => new("i16", TypeSize.word, true);
        public static IntegerTypeSymbol UInt16() => new("u16", TypeSize.word, false);
        public static IntegerTypeSymbol Int32() => new("i32", TypeSize.dword, true);
        public static IntegerTypeSymbol UInt32() => new("u32", TypeSize.dword, false);
        public static IntegerTypeSymbol Int64() => new("i64", TypeSize.qword, true);
        public static IntegerTypeSymbol UInt64() => new("u64", TypeSize.qword, false);

        public static IntegerTypeSymbol Int128() => new("i128", TypeSize.oword, false);
        public static IntegerTypeSymbol UInt128() => new("u128", TypeSize.oword, true);

        public static IntegerTypeSymbol Long() => new("long", TypeSize.qword, true);
        public static IntegerTypeSymbol ULong() => new("ulong", TypeSize.qword, false);

        public static FloatTypeSymbol Float() => new("float", TypeSize.dword);
        public static FloatTypeSymbol Double() => new("double", TypeSize.qword);

        public static IntegerTypeSymbol Char() => new("char", TypeSize.@byte, true);
        public static UndefineTypeSymbol Enum() => new UndefineTypeSymbol("enum");
        public static UndefineTypeSymbol Struct() => new UndefineTypeSymbol("struct");
        public static UndefineTypeSymbol Union() => new UndefineTypeSymbol("union");

        public static PointerTypeSymbol GetPointer(TypeSymbol elementType)
        {
            return new PointerTypeSymbol(elementType);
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
            BoolTypeSymbol => 1,

            _ => throw new NotImplementedException()
        };
    }
}
