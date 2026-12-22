using Best_language.src.back.Instructions;
using System.Linq.Expressions;

namespace Best_language.src.front
{
    public closed class AstNode
    {
        public virtual string PrintName => GetType().Name;
        public virtual IEnumerable<AstNode> Children => [];
    }
    public class EmptyNode : Statement;
    public class ProgramNode(List<AstNode> nodes) : AstNode
    {
        public List<AstNode> Nodes { get; } = nodes;
        public override IEnumerable<AstNode> Children => Nodes;
    }

    public abstract class Expression : AstNode;
    public class SizeofExpression(Expression right) : Expression
    {
        public Expression Right { get; } = right;
    }
    public class SizeofTypeExpression(TypeSymbol type) : Expression
    {
        public TypeSymbol Type { get; } = type;
    }
    public class CastExpression(Expression right, TypeSymbol conversionType) : Expression
    {
        public Expression Right { get; } = right;
        public TypeSymbol ConversionType { get; } = conversionType;
        public override string PrintName => $"{GetType().Name} ({ConversionType})";
        public override IEnumerable<AstNode> Children => [Right];
    }
    public class NumberExpression(ulong value, TypeSymbol type) : Expression
    {
        public ulong Value { get; } = value;
        public TypeSymbol Type { get; } = type;
        public override string PrintName => $"{GetType().Name}: {Value} ({Type})";
    }
    public class DoubleExpression(double value, TypeSymbol type) : Expression
    {
        public double Value { get; } = value;
        public TypeSymbol Type { get; } = type;
        public override string PrintName => $"{GetType().Name}: {Value} ({Type})";
    }
    public class VariableExpression(string name) : Expression
    {
        public string Name { get; } = name;
        public override string PrintName => $"{GetType().Name}: {Name}";
    }
    public class MemberAccessExpression(Expression target, string memberName) : Expression
    {
        public Expression Target { get; } = target;
        public string Name { get; } = memberName;

        public override string PrintName => $"{GetType().Name}: target.{Name}";
        public override IEnumerable<AstNode> Children => [Target];
    }
    public class ArrayAccessExpression(Expression target, Expression idx) : Expression
    {
        public Expression Target { get; } = target;
        public Expression Idx { get; } = idx;

        public override IEnumerable<AstNode> Children => [Idx, Target];
    }
    public class BoolExpression(bool value, TypeSymbol type) : Expression
    {
        public bool Value { get; } = value;
        public TypeSymbol Type { get; } = type;
        public override string PrintName => $"{GetType().Name}: {Value}";
    }
    public class TernaryExpression(Expression expression, Expression left, Expression right) : Expression
    {
        public Expression Expression { get; } = expression;
        public Expression Left { get; } = left;
        public Expression Right { get; } = right;
        public override IEnumerable<AstNode> Children => [Expression, Left, Right];
    }
    public class BinaryExpression(Expression left, Operation op, Expression right) : Expression
    {
        public Expression Left { get; } = left;
        public Operation Op { get; } = op;
        public Expression Right { get; } = right;
        public override string PrintName => $"{GetType().Name}: {Op}";
        public override IEnumerable<AstNode> Children => [Left, Right];
    }
    public class UnaryExpression(Operation op, Expression right) : Expression
    {
        public Operation Op { get; } = op;
        public Expression Right { get; } = right;
        public override string PrintName => $"{GetType().Name}: {Op}";
        public override IEnumerable<AstNode> Children => [Right];
    }

    public abstract class Statement : AstNode;
    public class EnumDeclaration(EnumTypeSymbol type, List<VariableDeclaration> variables) : Statement
    {
        public EnumTypeSymbol Type { get; } = type;
        public List<VariableDeclaration> Variables { get; } = variables;
        public override string PrintName => $"{GetType().Name} ({Type})";
        public override IEnumerable<AstNode> Children => Variables;
    }
    public class StructDeclaration(StructTypeSymbol type, List<VariableDeclaration> variables) : Statement
    {
        public StructTypeSymbol Type { get; } = type;
        public List<VariableDeclaration>? Variables { get; set; } = variables;
        public override string PrintName => $"{GetType().Name} ({Type})";
        public override IEnumerable<AstNode> Children => Variables ?? [];
    }
    public class UnionDeclaration(UnionTypeSymbol type, List<VariableDeclaration> variables) : Statement
    {
        public UnionTypeSymbol Type { get; } = type;
        public List<VariableDeclaration>? Variables { get; set; } = variables;
        public override string PrintName => $"{GetType().Name} ({Type})";
        public override IEnumerable<AstNode> Children => Variables ?? [];
    }
    public class VariableDeclarations(List<VariableDeclaration>? variables = null) : Statement
    {
        public List<VariableDeclaration> Variables { get; set; } = variables ?? [];
        public override string PrintName => $"{GetType().Name}";
        public override IEnumerable<AstNode> Children => Variables;
    }
    public class VariableDeclaration(string name, TypeSymbol type, Expression? initializer = null) : Statement
    {
        public string Name { get; } = name;
        public Expression? Initializer { get; } = initializer;

        public TypeSymbol Type { get; } = type;
        public override string PrintName => $"{GetType().Name}: {Name} ({Type})";
        public override IEnumerable<AstNode> Children => Initializer is { } t ? [t] : [];
    }
    public class AssignmentExpression(Expression left, Operation? op, Expression right) : Expression
    {
        public Expression Left { get; } = left;
        public Operation? Op = op;
        public Expression Right { get; } = right;
        public override string PrintName => $"{GetType().Name}: ({Op})";
        public override IEnumerable<AstNode> Children => [Left, Right];
    }

    public class ArrayExpression(List<Expression> right, TypeSymbol? isString) : Expression
    {
        public TypeSymbol? IsString { get; } = isString;
        public List<Expression> Right { get; } = right;

        public override IEnumerable<AstNode> Children => Right;
    }
    public class ExpressionStatements(List<Expression> right) : Statement
    {
        public List<Expression> Right { get; } = right;
        public override IEnumerable<AstNode> Children => Right;
    }
    public class GotoStatement(string to) : Statement
    {
        public string To { get; } = to;
        public override string PrintName => $"{GetType().Name}: {To}";
    }
    public class ReturnStatement(Expression? expression = null) : Statement
    {
        public Expression? Expression { get; } = expression;
        public override IEnumerable<AstNode> Children  => Expression is { } t ? [t] : [];
    }
    public class BreakStatement() : Statement;
    public class ContinueStatement() : Statement;

    public class GotoDeclaration(string name, Attribute attribute) : Statement
    {
        public string Name { get; } = name;
        public Attribute Attribute { get; } = attribute;
        public override string PrintName => $"{GetType().Name}: {Name}";
    }
    public class IfDeclaration(Expression expression, List<AstNode> codeBlock) : Statement
    {
        public Expression Expression { get; } = expression;
        public List<AstNode> CodeBlock { get; } = codeBlock;

        public List<ElseIfDeclaration>? ElseIfs { get; set; }
        public ElseDeclaration? Else { get; set; }

        public override IEnumerable<AstNode> Children
        {
            get
            {
                yield return Expression;
                foreach (AstNode node in CodeBlock) yield return node;
                foreach (AstNode node in ElseIfs ?? []) yield return node;
                if (Else is not null) yield return Else;
            }
        }

    }
    public class SwitchDeclaration(Expression expression, List<AstNode> block) : Statement
    {
        public Expression Expression { get; } = expression;
        public List<AstNode> CodeBlock { get; } = block;
        public override IEnumerable<AstNode> Children => CodeBlock.Concat<AstNode>([Expression]);
    }
    public class CaseDeclaration(Expression? expression, List<AstNode> codeBlock, bool isDefault = false) : Statement
    {
        public bool IsDefault { get; set; } = isDefault;
        public Expression? Expression { get; } = expression;
        public List<AstNode> CodeBlock { get; } = codeBlock;
        public override IEnumerable<AstNode> Children => CodeBlock.Concat<AstNode>(Expression is { } t ? [t] : []);
    }
    public class FuncDeclaration(FunctionTypeSymbol type, List<VariableDeclaration> @params, List<AstNode> codeBlock) : Statement
    {
        public FunctionTypeSymbol Type { get; } = type;
        public List<AstNode> CodeBlock { get; } = codeBlock;
        public List<VariableDeclaration> Params { get; } = @params;

        public override string PrintName => $"{GetType().Name}: {Type.Name}";
        public override IEnumerable<AstNode> Children => CodeBlock.Concat<AstNode>(Params);
    }
    public class FuncPrototypeDeclaration(FunctionTypeSymbol type, List<VariableDeclaration> @params) : Statement
    {
        public FunctionTypeSymbol Type { get; } = type;
        public List<VariableDeclaration> Params { get; } = @params;
    }
    public class FuncExpression(Expression target, List<Expression> @params) : Expression
    {
        public Expression Target { get; } = target;
        public List<Expression> Params { get; } = @params;

        public override IEnumerable<AstNode> Children => Params.Concat<AstNode>([Target]);

    }
    public class ElseIfDeclaration(Expression expression, List<AstNode> codeBlock) : Statement
    {
        public Expression Expression { get; } = expression;
        public List<AstNode> CodeBlock { get; } = codeBlock;

        public override IEnumerable<AstNode> Children => CodeBlock.Concat<AstNode>([Expression]);
    }
    public class ElseDeclaration : Statement
    {
        public List<AstNode> CodeBlock { get; } = [];

        public override IEnumerable<AstNode> Children => CodeBlock;
    }
    public class CodeBlockStatement(List<AstNode> codeBlock) : Statement
    {
        public List<AstNode> CodeBlock { get; } = codeBlock;

        public override IEnumerable<AstNode> Children => CodeBlock;
    }
    public class WhileDeclaration(Expression expression, List<AstNode> codeBlock, bool isDoWhile = false) : Statement
    {
        public List<AstNode> CodeBlock { get; } = codeBlock;
        public Expression Expression { get; } = expression;
        public bool IsDoWhile { get; } = isDoWhile;

        public override IEnumerable<AstNode> Children => CodeBlock.Concat<AstNode>([Expression]);
    }
    public class ForDeclaration(AstNode? initializer, Expression? expression, List<Expression>? step, List<AstNode> codeBlock) : Statement
    {
        public List<AstNode> CodeBlock { get; } = codeBlock;
        public AstNode? Initializer { get; } = initializer;
        public Expression? Expression { get; } = expression;
        public List<Expression>? Step { get; } = step;

        public override IEnumerable<AstNode> Children
        {
            get
            {
                if (Initializer is not null) yield return Initializer;
                if (Expression is not null) yield return Expression;
                foreach (AstNode node in Step ?? []) yield return node;
                foreach (AstNode node in CodeBlock ?? []) yield return node;
            }
        }
    }

    public class VaArgExpression(Expression list, TypeSymbol type) : Expression
    {
        public Expression List { get; } = list;
        public TypeSymbol ArgType { get; } = type;

        public override IEnumerable<AstNode> Children => [List];
    }

    #region Inline Asm
    public enum AsmConstraint { Read, Write, ReadWrite }
    public record struct AsmRegister(X64Register Register, int? Binding = null);
    public record struct AsmAddress(int Displacement, AsmRegister Base, AsmRegister? Idx, int Scale);
    public record struct AsmOperand(X64Operand Value = default, AsmRegister? Register = null, AsmAddress? Address = null);
    public record struct AsmTemplate(X64Opcode Opcode, X64Size Size, AsmOperand[] Operands);
    public record struct AsmMnemonic(X64Opcode Opcode, string Suffixes = "");

    public record struct AsmBinding(string? Name, AsmConstraint Constraint, Expression Val, X64Register? FizedReg = null);
    public class AsmStatement(List<AsmTemplate> instructions, List<AsmBinding> bindings, List<string> cobbers, bool isVolotile) : Statement
    {
        public List<AsmTemplate> Instructions { get; } = instructions;
        public List<AsmBinding> Bindings { get; } = bindings;
        public List<string> Cobbers { get; } = cobbers;
        public bool IsVolatile { get; } = isVolotile;

        public override IEnumerable<AstNode> Children => Bindings.Select(x => x.Val);
    }
    #endregion

    public class ParserScopes
    {
        private readonly List<Dictionary<string, NameKind>> _nameKinds = [];
        private readonly List<Dictionary<string, (TypeSymbol, Attribute)>> _typedefs = [];
        private readonly List<Dictionary<string, EnumTypeSymbol>> _enums = [];
        private readonly List<Dictionary<string, (ulong, TypeSymbol)>> _enumNames = [];
        public bool TryAddVariable(string name, NameKind kind)
        {
            return _nameKinds[^1].TryAdd(name, kind);
        }
        public bool TryAddTypedef(string name, TypeSymbol kind, Attribute attribute)
        {
            return _typedefs[^1].TryAdd(name, (kind, attribute));
        }
        public bool TryAddEnum(string name, EnumTypeSymbol type)
        {
            return _enums[^1].TryAdd(name, type);
        }
        public bool TryAddEnumMember(string name, (ulong, TypeSymbol) val)
        {
            return _enumNames[^1].TryAdd(name, val);
        }

        public bool TryGetVariable(string name, out NameKind type)
        {
            for (int i = 1; i <= _nameKinds.Count; i++)
            {
                if (_nameKinds[^i].TryGetValue(name, out type))
                {
                    return true;
                }
            }
            type = (NameKind)(-1);
            return false;
        }
        public bool TryGetTypedef(string name, out TypeSymbol type, out Attribute attribute)
        {
            for (int i = 1; i <= _typedefs.Count; i++)
            {
                if (_typedefs[^i].TryGetValue(name, out var tmp))
                {
                    (type, attribute) = tmp;
                    return true;
                }
            }
            type = null!;
            attribute = default;
            return false;
        }
        public bool TryGetEnum(string name, out EnumTypeSymbol type)
        {
            for (int i = 1; i <= _enums.Count; i++)
            {
                if (_enums[^i].TryGetValue(name, out type!))
                {
                    return true;
                }
            }
            type = null!;
            return false;
        }
        public bool TryGetEnumMember(string name, out (ulong, TypeSymbol) val)
        {
            for (int i = 1; i <= _enumNames.Count; i++)
            {
                if (_enumNames[^i].TryGetValue(name, out val))
                {
                    return true;
                }
            }
            val = (ulong.MaxValue, null!);
            return false;
        }

        public void AddScope()
        {
            _nameKinds.Add([]);
            _typedefs.Add([]);
            _enums.Add([]);
            _enumNames.Add([]);
        }
        public void RemoveScope()
        {
            _nameKinds.RemoveAt(_nameKinds.Count - 1);
            _typedefs.RemoveAt(_typedefs.Count - 1);
            _enums.RemoveAt(_enums.Count - 1);
            _enumNames.RemoveAt(_enumNames.Count - 1);
        }
        public bool IsEmpty() => _nameKinds.Count == 0;
    }

    public enum NameKind
    {
        TypeDef, Variable, Enum,
    }

    public static class AstPrinter
    {
        public static void Print(AstNode node, string indent = "", bool last = true)
        {
            Console.Write(indent);
            Console.Write(last ? "└── " : "├── ");
            Console.WriteLine(node.PrintName);

            indent += last ? "    " : "│   ";

            var children = node.Children.GetEnumerator();

            if (!children.MoveNext()) return;

            while (true)
            {
                AstNode child = children.Current;
                bool hasNext = children.MoveNext();

                Print(child, indent, !hasNext);

                if (!hasNext) break;
            }
        }
    }

    [Flags]
    public enum TypeSymbolFlags : byte
    {
        None = 0,
        Static = 1,
        Const = 2,
        Volatile = 4,
        Register = 8,
        Extern = 16,
        Auto = 32,
        Restrict = 64,
        Inline = 128,
    }

    [Flags]
    public enum AttributeFlags : uint
    {
        None = 0,
        Unused = 1 << 0,
        Deprecated = 1 << 1,
        Warning = 1 << 2,
        Format = 1 << 3,
        NoDebug = 1 << 4,
        NoSanitize = 1 << 5,
        NonNull = 1 << 6,
        NoReturn = 1 << 7,
        NoThrow = 1 << 8,
        Pure = 1 << 9,
        Malloc = 1 << 10,
        AllocSize = 1 << 11,
        AllocAlign = 1 << 12,
        AlignValue = 1 << 13,
        MayAlias = 1 << 14,
        AlwaysInline = 1 << 15,

        Cdecl = 1 << 16,
        StdCall = 1 << 17,
        DllImport = 1 << 18,

        GnuInline = 1 << 19,
        ReturnTwice = 1 << 20,
        Target = 1 << 21,
        MainVectorWidth = 1 << 22,
    }

    public record struct Attribute(AttributeFlags Flags, string? DeprecatedStr = null, string? WarningStr = null, FormatAttribute? FormatAttribute = null)
    {
        public static Attribute operator +(Attribute left, Attribute right) => new(left.Flags | right.Flags, 
            left.DeprecatedStr ?? right.DeprecatedStr,
            left.WarningStr ?? right.WarningStr,
            left.FormatAttribute ?? right.FormatAttribute);
    }

    public record struct FormatAttribute(string Kind, int FormatIdx, int FirstToCheck);

    public enum Operation
    {
        // do not move

        PlusEquals, MinusEquals, MultiplyEquals,
        BitAndEquals, BitOrEquals, BitXorEquals,

        Plus, Minus, Multiply,
        BitXor, BitAnd, BitOr,

        DivideEquals, Divide,
        //
        Dereference, ReferenceOf,
        DivisionRemEquals, DivisionRem,

        PlusPlusRight, PlusPlusLeft,
        MinusMinusRight, MinusMinusLeft,

        // do not move
        LessThan, LessThanOrEqual,
        GreaterThan, GreaterThanOrEqual,
        EqualsEquals, NotEquals,
        //

        BitNot,

        RightShift, LeftShift,
        RightShiftEquals, LeftShiftEquals,

        And, Or, Not
    }
}
