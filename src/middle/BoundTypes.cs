using Best_language.src.back.Instructions;
using Best_language.src.front;
using Best_language.src.front.Parser;
using Attribute = Best_language.src.front.Parser.Attribute;

namespace Best_language.src.middle
{
    public enum BinaryRule : byte
    {
        Arithmetic,
        IntegerArithmetic,
        Shift,
        Logical,
        ArithmeticComparison,

        PointerComparison,
        PointerArithmetic,
    }

    public enum UnaryRule : byte
    {
        Logical,
        PlusOrMinus,
        Arithmetic,
        ReferenceOf,
        Dereference,
    }

    public closed class BoundNode
    {
        public virtual string PrintName => GetType().Name;
        public virtual IEnumerable<BoundNode> Children => [];
    }
    public abstract class BoundStatement : BoundNode;
    public abstract class BoundExpression(TypeSymbol type) : BoundNode
    {
        public TypeSymbol Type { get; } = type;
    }
    public class BoundVariable(VariableSymbol variable)
    {
        public VariableSymbol Variable { get; } = variable;
    }
    public class BoundEmptyStatement() : BoundStatement;
    public class BoundExpressionsStatement(List<BoundExpression> expressions) : BoundStatement
    {
        public List<BoundExpression> Expressions { get; } = expressions;
        public override IEnumerable<BoundNode> Children => Expressions;
    }
    public class BoundProgram(List<BoundStatement> statements) : BoundNode
    {
        public List<BoundStatement> Statements { get; } = statements;
        public override IEnumerable<BoundNode> Children => Statements;
    }
    public class BoundVariablesDeclaration : BoundStatement
    {
        public List<BoundVariableDeclaration> Variables { get; } = [];
        public override IEnumerable<BoundNode> Children => Variables;
    }
    public class BoundVariableDeclaration(VariableSymbol variable, BoundExpression? initializer) : BoundStatement
    {
        public VariableSymbol Variable { get; } = variable;
        public BoundExpression? Initializer { get; } = initializer;
        public override string PrintName => $"{GetType().Name}: {Variable.Name} ({Variable.Type})";
        public override IEnumerable<BoundNode> Children => Initializer is { } t ? [t] : [];
    }
    public class BoundAssignmentExpression(BoundExpression left, BoundExpression right, Operation? op = null, TypeSymbol? operationType = null) : BoundExpression(left.Type)
    {
        public Operation? Op { get; } = op;
        public TypeSymbol OperationType { get; } = operationType ?? left.Type;
        public BoundExpression Left { get; } = left;
        public BoundExpression Right { get; } = right;
        public override IEnumerable<BoundNode> Children => [Right, Left];
    }
    public class BoundIfDeclaration(BoundExpression expression) : BoundStatement
    {
        public BoundExpression Expression { get; } = expression;
        public List<BoundStatement> Statements { get; } = [];
        public List<BoundElseIfDeclaration>? ElseIfs { get; set; }
        public BoundElseDeclaration? Else { get; set; }
        public override IEnumerable<BoundNode> Children
        {
            get
            {
                yield return Expression;
                foreach (BoundNode node in Statements) yield return node;
                foreach (BoundNode node in ElseIfs ?? []) yield return node;
                if (Else is not null) yield return Else;
            }
        }
    }
    public class BoundSwitchDeclaration : BoundStatement
    {
        public BoundExpression? Expression { get; set; }
        public List<BoundStatement> CodeBlock { get; set; } = [];
        public List<BoundCaseDeclaration> Cases { get; } = [];
        public override IEnumerable<BoundNode> Children => CodeBlock ?? [];
    }
    public class BoundCaseDeclaration(BoundExpression? expression, string name, bool isDefault) : BoundStatement
    {
        public bool IsDefault { get; set; } = isDefault;
        public string Name { get; } = name;
        public BoundExpression? Expression { get; } = expression;
        public List<BoundStatement> CodeBlock { get; } = [];
        public override IEnumerable<BoundNode> Children => CodeBlock.Concat<BoundNode>(Expression is { } t ? [t] : []);
    }
    public class BoundElseIfDeclaration(BoundExpression expression) : BoundStatement
    {
        public BoundExpression Expression { get; } = expression;
        public List<BoundStatement> CodeBlock { get; } = [];
        public override IEnumerable<BoundNode> Children => CodeBlock.Concat<BoundNode>([Expression]);
    }
    public class BoundElseDeclaration : BoundStatement
    {
        public List<BoundStatement> CodeBlock { get; } = [];
        public override IEnumerable<BoundNode> Children => CodeBlock;
    }
    public class BoundWhileDeclaration(BoundExpression expression, bool isDoWhile = false) : BoundStatement
    {
        public BoundExpression Expression { get; } = expression;
        public List<BoundStatement> CodeBlock { get; } = [];
        public bool IsDoWhile { get; } = isDoWhile;
        public override IEnumerable<BoundNode> Children => CodeBlock.Concat<BoundNode>([Expression]);
    }
    public class BoundForDeclaration(BoundStatement? initializer, BoundExpression? expression, List<BoundExpression>? step) : BoundStatement
    {
        public List<BoundStatement> Statements { get; set; } = [];
        public BoundStatement? Initializer { get; } = initializer;
        public BoundExpression? Expression { get; } = expression;
        public List<BoundExpression>? Step { get; } = step;
        public override IEnumerable<BoundNode> Children
        {
            get
            {
                if (Initializer is not null) yield return Initializer;
                if (Expression is not null) yield return Expression;
                foreach (BoundNode node in Step ?? []) yield return node;
                foreach (BoundStatement node in Statements ?? []) yield return node;
            }
        }
    }
    public class BoundReturnStatement(BoundExpression? expression = null) : BoundStatement 
    {
        public BoundExpression? Expression { get; } = expression;
        public override IEnumerable<BoundNode> Children => Expression is { } ? [Expression] : [];
    }
    public class BoundCodeBlockStatement(List<BoundStatement> codeBlock) : BoundStatement
    {
        public List<BoundStatement> CodeBlock { get; } = codeBlock;

        public override IEnumerable<BoundNode> Children => CodeBlock;
    }
    public class BoundBreakStatement : BoundStatement;
    public class BoundContinueStatement : BoundStatement;

    public class BoundGotoDeclaration(int id, Attribute attribute) : BoundStatement
    {
        public int Id { get; } = id;
        public Attribute Attribute { get; } = attribute;
        public override string PrintName => $"{GetType().Name}: {Id}";
    }
    public class BoundGotoStatement(int to) : BoundStatement
    {
        public int ToId { get; } = to;
        public override string PrintName => $"{GetType().Name}: {ToId}";
    }
    public class BoundNumberExpression(ulong value, TypeSymbol type) : BoundExpression(type)
    {
        public ulong Value { get; } = value;
        public override string PrintName => $"{GetType().Name}: {Value}";
    }
    public class BoundDoubleExpression(TypeSymbol type, double value) : BoundExpression(type)
    {
        public double Value { get; } = value;
        public override string PrintName => $"{GetType().Name}: {Value}";
    }
    public class BoundArrExpression(List<BoundExpression> right, TypeSymbol type, int count, bool isString) : BoundExpression(type)
    {
        public List<BoundExpression> Right { get; } = right;
        public int Count { get; } = count;
        public bool IsString { get; } = isString;

        public override IEnumerable<BoundNode> Children => Right;
    }
    public class BoundConversionExpression(BoundExpression expression, TypeSymbol targetType) : BoundExpression(targetType)
    {
        public BoundExpression Expression { get; } = expression;
        public override string PrintName => $"{GetType().Name}: {Type}";
        public override IEnumerable<BoundNode> Children => [Expression];
    }
    public class BoundVariableExpression(VariableSymbol variable) : BoundExpression(variable.Type)
    {
        public VariableSymbol Variable { get; } = variable;
        public override string PrintName => $"{GetType().Name}: {Variable.Name} ({Variable.Type})";
    }
    public class BoundFunctionExpression(FunctionTypeSymbol type, bool isImport = false) : BoundExpression(type)
    {
        public bool IsImport { get; } = isImport;
        public FunctionTypeSymbol FuncType { get; } = type;
        public override string PrintName => $"{GetType().Name}: ({FuncType})";
    }
    public class BoundMemberAccessExpression(BoundExpression target, FieldSymbol field) : BoundExpression(field.Type)
    {
        public BoundExpression Target { get; } = target;
        public FieldSymbol Field { get; } = field;

        public override string PrintName => $"{GetType().Name}: {Field} ({Target.Type})";
        public override IEnumerable<BoundNode> Children => [Target];
    }
    public class BoundArrayAccessExpression(BoundExpression target, BoundExpression idx, TypeSymbol type) : BoundExpression(type)
    {
        public BoundExpression Target { get; } = target;
        public BoundExpression Idx { get; } = idx;

        public override IEnumerable<BoundNode> Children => [Idx, Target];
    }
    public class FieldSymbol(string name, TypeSymbol type, int offset)
    {
        public string Name { get; } = name;
        public TypeSymbol Type { get; } = type;
        public int Offset { get; } = offset;

        public override string ToString() => $"name: {Name}, offset: {Offset} ({Type})";
    }
    public class BoundBoolExpression(bool value, TypeSymbol type) : BoundExpression(type)
    {
        public bool Value { get; } = value;
        public override string PrintName => $"{GetType().Name}: {Value}";
    }
    public class BoundTernaryExpression(BoundExpression expression, BoundExpression left, BoundExpression right) : BoundExpression(left.Type)
    {
        public BoundExpression Expression { get; } = expression;
        public BoundExpression Left { get; } = left;
        public BoundExpression Right { get; } = right;
        public override IEnumerable<BoundNode> Children => [Expression, Left, Right];
    }
    public class BoundBinaryExpression(TypeSymbol type, Operation op, BoundExpression left, BoundExpression right) : BoundExpression(type)
    {
        public BoundExpression Left { get; } = left;
        public Operation Op { get; } = op;
        public BoundExpression Right { get; } = right;
        public override string PrintName => $"{GetType().Name}: {Op} ({Type})";
        public override IEnumerable<BoundNode> Children => [Left, Right];
    }
    public class BoundUnaryExpression(TypeSymbol type, Operation op, BoundExpression right) : BoundExpression(type)
    {
        public Operation Op { get; } = op;
        public BoundExpression Right { get; } = right;
        public override string PrintName => $"{GetType().Name}: {Op} ({Type})";
        public override IEnumerable<BoundNode> Children => [Right];
    }
    public class BoundFuncDeclaration(FunctionTypeSymbol type, string name, List<BoundVariableDeclaration> @params, List<BoundStatement> codeBlock) : BoundStatement
    {
        public FunctionTypeSymbol Type { get; } = type;
        public string Name { get; } = name;

        public List<BoundStatement> CodeBlock { get; } = codeBlock;
        public List<BoundVariableDeclaration> Params { get; } = @params;

        public override IEnumerable<BoundNode> Children => Params.Concat<BoundNode>(CodeBlock);
    }
    public class BoundFuncExpression(BoundExpression target, List<BoundExpression> @params, FunctionTypeSymbol type, bool isVariadic) : BoundExpression(type.ReturnType)
    {
        public BoundExpression Target { get; } = target;
        public List<BoundExpression> Params { get; } = @params;
        public bool IsVariadic { get; } = isVariadic;

        public override IEnumerable<BoundNode> Children => Params;

    }
    public class BoundVaStartExpression(BoundExpression list, int fixedCount) : BoundExpression(TypeTable.Void())
    {
        public BoundExpression List { get; } = list;
        public int FixedCount { get; } = fixedCount;
    }
    public class BoundVaEndExpression(BoundExpression list) : BoundExpression(TypeTable.Void())
    {
        public BoundExpression List { get; } = list;
    }
    public class BoundVaArgExpression(BoundExpression list, TypeSymbol argType) : BoundExpression(argType)
    {
        public BoundExpression List { get; } = list;

        public override IEnumerable<BoundNode> Children => [List];
    }
    public class BoundVaCopyExpression(BoundExpression destination, BoundExpression source) : BoundExpression(TypeTable.Void())
    {
        public BoundExpression Destination { get; } = destination;
        public BoundExpression Source { get; } = source;
    }

    public record struct BoundAsmBinding(AsmConstraint Constraint, BoundExpression Val, X64Register? FizedReg = null);
    public class BoundAsmStatement(List<AsmTemplate> instructions, List<BoundAsmBinding> bindings, List<string> cobbers, bool isVolotile) : BoundStatement
    {
        public List<AsmTemplate> Instructions { get; } = instructions;
        public List<BoundAsmBinding> Bindings { get; } = bindings;
        public List<string> Cobbers { get; } = cobbers;
        public bool IsVolatile { get; } = isVolotile;

        public override IEnumerable<BoundNode> Children => Bindings.Select(x => x.Val);
    }

    public class VariableSymbol(string name, TypeSymbol type)
    {
        public string Name { get; } = name;
        public TypeSymbol Type { get; } = type;
    }

    public class BoundScopes
    {
        private readonly List<Dictionary<string, VariableSymbol>> _userVariables = [];
        private readonly List<Dictionary<string, EnumTypeSymbol>> _userEnums = [];
        private readonly Dictionary<string, FunctionTypeSymbol> _userFunctions = [];
        private readonly List<Dictionary<string, StructTypeSymbol>> _userStructs = [];
        private readonly List<Dictionary<string, UnionTypeSymbol>> _userUnions = [];

        public bool TryAddVariable(VariableSymbol variable)
        {
            return _userVariables[^1].TryAdd(variable.Name, variable);
        }
        public bool TryAddEnum(EnumTypeSymbol type)
        {
            return _userEnums[^1].TryAdd(type.Name, type);
        }
        public bool TryAddStruct(StructTypeSymbol type)
        {
            return _userStructs[^1].TryAdd(type.Name, type);
        }
        public bool TryAddUnion(UnionTypeSymbol type)
        {
            return _userUnions[^1].TryAdd(type.Name, type);
        }
        public void UpdateUnion(UnionTypeSymbol type)
        {
            _userUnions[^1][type.Name] = type;
        }
        public void UpdateStruct(StructTypeSymbol type)
        {
            _userStructs[^1][type.Name] = type;
        }
        public void UpdateFunction(FunctionTypeSymbol type)
        {
            _userFunctions[type.Name] = type;
        }
        public bool TryAddFunction(string name, FunctionTypeSymbol type)
        {
            return _userFunctions.TryAdd(name, type);
        }

        public bool TryGetVariable(string name, out VariableSymbol variable)
        {
            for (int i = 1; i <= _userVariables.Count; i++)
            {
                if (_userVariables[^i].TryGetValue(name, out variable!))
                {
                    return true;
                }
            }
            variable = null!;
            return false;
        }
        public bool TryGetEnum(string name, out EnumTypeSymbol val)
        {
            for (int i = 1; i <= _userEnums.Count; i++)
            {
                if (_userEnums[^i].TryGetValue(name, out val!))
                {
                    return true;
                }
            }
            val = null!;
            return false;
        }
        public bool TryGetStruct(string name, out StructTypeSymbol val)
        {
            for (int i = 1; i <= _userStructs.Count; i++)
            {
                if (_userStructs[^i].TryGetValue(name, out val!))
                {
                    return true;
                }
            }
            val = null!;
            return false;
        }
        public bool TryGetCurrentStruct(string name, out StructTypeSymbol val) => _userStructs[^1].TryGetValue(name, out val!);
        public IEnumerable<StructTypeSymbol> TryGetStructEnumerator(string name)
        {
            for (int i = 1; i <= _userStructs.Count; i++)
            {
                if (_userStructs[^i].TryGetValue(name, out var val))
                {
                    yield return val;
                }
            }
        }
        public bool TryGetUnion(string name, out UnionTypeSymbol val)
        {
            for (int i = 1; i <= _userUnions.Count; i++)
            {
                if (_userUnions[^i].TryGetValue(name, out val!))
                {
                    return true;
                }
            }
            val = null!;
            return false;
        }
        public bool TryGetCurrentUnion(string name, out UnionTypeSymbol val) => _userUnions[^1].TryGetValue(name, out val!);
        public IEnumerable<UnionTypeSymbol> TryGetUnionEnumerator(string name)
        {
            for (int i = 1; i <= _userUnions.Count; i++)
            {
                if (_userUnions[^i].TryGetValue(name, out var val))
                {
                    yield return val;
                }
            }
        }
        public bool TryGetFunction(string name, out FunctionTypeSymbol type) =>  _userFunctions.TryGetValue(name, out type!);

        public int GetAmountOfScopes() => _userVariables.Count;

        public void AddScope()
        {
            _userVariables.Add([]);
            _userEnums.Add([]);
            _userStructs.Add([]);
            _userUnions.Add([]);
        }
        public void RemoveScope()
        {
            _userVariables.RemoveAt(_userVariables.Count - 1);
            _userEnums.RemoveAt(_userEnums.Count - 1);
            _userStructs.RemoveAt(_userStructs.Count - 1);
            _userUnions.RemoveAt(_userUnions.Count - 1);
        }
    }

    public static class BoundTreePrinter
    {
        public static void Print(BoundNode node, string indent = "", bool last = true)
        {
            Console.Write(indent);
            Console.Write(last ? "└── " : "├── ");
            Console.WriteLine(node.PrintName);

            indent += last ? "    " : "│   ";

            var children = node.Children.GetEnumerator();

            if (!children.MoveNext()) return;

            while (true)
            {
                BoundNode child = children.Current;
                bool hasNext = children.MoveNext();

                Print(child, indent, !hasNext);

                if (!hasNext) break;
            }
        }
    }
}
