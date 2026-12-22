using Best_language.src.front;
using Best_language.src.optimizations;
using Attribute = Best_language.src.front.Attribute;

namespace Best_language.src.middle
{
    public partial class BoundTree
    {
        private readonly Dictionary<(Operation op, System.Type, System.Type), BinaryRule> _binaryRules = new()
        {
            // IntegerArithmetic
            [(Operation.Plus, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            [(Operation.Minus, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            [(Operation.Multiply, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            [(Operation.Divide, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            //

            // Arithmetic
            [(Operation.Plus, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Minus, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Multiply, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Divide, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Arithmetic,

            [(Operation.Plus, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Minus, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Multiply, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Divide, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,

            [(Operation.Plus, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Minus, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Multiply, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            [(Operation.Divide, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Arithmetic,
            //

            // Logical
            [(Operation.And, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(PointerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(PointerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(IntegerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(IntegerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(PointerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(PointerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(FloatTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(FloatTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.Logical,

            [(Operation.And, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.Logical,
            [(Operation.Or, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.Logical,
            //

            // ArithmeticComparison
            [(Operation.EqualsEquals, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.NotEquals, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThan, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThanOrEqual, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThan, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThanOrEqual, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,

            [(Operation.EqualsEquals, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.NotEquals, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThan, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThanOrEqual, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThan, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThanOrEqual, typeof(IntegerTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,

            [(Operation.EqualsEquals, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.NotEquals, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThan, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThanOrEqual, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThan, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThanOrEqual, typeof(FloatTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.ArithmeticComparison,

            [(Operation.EqualsEquals, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.NotEquals, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThan, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.LessThanOrEqual, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThan, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            [(Operation.GreaterThanOrEqual, typeof(FloatTypeSymbol), typeof(FloatTypeSymbol))] = BinaryRule.ArithmeticComparison,
            //

            // IntegerArithmetic
            [(Operation.DivisionRem, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            [(Operation.BitAnd, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            [(Operation.BitOr, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            [(Operation.BitXor, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.IntegerArithmetic,
            // 

            // Shift
            [(Operation.LeftShift, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Shift,
            [(Operation.RightShift, typeof(IntegerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.Shift,
            //

            //  PointerArithmetic
            [(Operation.Plus, typeof(PointerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Plus, typeof(IntegerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Minus, typeof(PointerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Minus, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerArithmetic,

            [(Operation.Plus, typeof(ArrayTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Plus, typeof(IntegerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Minus, typeof(ArrayTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Minus, typeof(ArrayTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerArithmetic,

            [(Operation.Minus, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerArithmetic,
            [(Operation.Minus, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerArithmetic,
            //

            // PointerComparison
            [(Operation.EqualsEquals, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.LessThan, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.LessThanOrEqual, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.GreaterThan, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.GreaterThanOrEqual, typeof(PointerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,

            [(Operation.EqualsEquals, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.LessThan, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.LessThanOrEqual, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.GreaterThan, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.GreaterThanOrEqual, typeof(ArrayTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,

            [(Operation.EqualsEquals, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.LessThan, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.LessThanOrEqual, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.GreaterThan, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.GreaterThanOrEqual, typeof(PointerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,

            [(Operation.EqualsEquals, typeof(IntegerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(IntegerTypeSymbol), typeof(PointerTypeSymbol))] = BinaryRule.PointerComparison,

            [(Operation.EqualsEquals, typeof(PointerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(PointerTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerComparison,

            [(Operation.EqualsEquals, typeof(IntegerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(IntegerTypeSymbol), typeof(ArrayTypeSymbol))] = BinaryRule.PointerComparison,

            [(Operation.EqualsEquals, typeof(ArrayTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerComparison,
            [(Operation.NotEquals, typeof(ArrayTypeSymbol), typeof(IntegerTypeSymbol))] = BinaryRule.PointerComparison,
            //
        };

        private readonly Dictionary<(Operation op, System.Type), UnaryRule> _unaryRules = new()
        {
            [(Operation.PlusPlusLeft, typeof(IntegerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.PlusPlusRight, typeof(IntegerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusLeft, typeof(IntegerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusRight, typeof(IntegerTypeSymbol))] = UnaryRule.Arithmetic,

            [(Operation.PlusPlusLeft, typeof(BoolTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.PlusPlusRight, typeof(BoolTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusLeft, typeof(BoolTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusRight, typeof(BoolTypeSymbol))] = UnaryRule.Arithmetic,

            [(Operation.PlusPlusLeft, typeof(FloatTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.PlusPlusRight, typeof(FloatTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusLeft, typeof(FloatTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusRight, typeof(FloatTypeSymbol))] = UnaryRule.Arithmetic,

            [(Operation.PlusPlusLeft, typeof(PointerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.PlusPlusRight, typeof(PointerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusLeft, typeof(PointerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.MinusMinusRight, typeof(PointerTypeSymbol))] = UnaryRule.Arithmetic,

            [(Operation.Plus, typeof(IntegerTypeSymbol))] = UnaryRule.PlusOrMinus,
            [(Operation.Minus, typeof(IntegerTypeSymbol))] = UnaryRule.PlusOrMinus,
            [(Operation.Plus, typeof(BoolTypeSymbol))] = UnaryRule.PlusOrMinus,
            [(Operation.Minus, typeof(BoolTypeSymbol))] = UnaryRule.PlusOrMinus,
            [(Operation.Plus, typeof(FloatTypeSymbol))] = UnaryRule.PlusOrMinus,
            [(Operation.Minus, typeof(FloatTypeSymbol))] = UnaryRule.PlusOrMinus,

            [(Operation.BitNot, typeof(IntegerTypeSymbol))] = UnaryRule.Arithmetic,
            [(Operation.BitNot, typeof(BoolTypeSymbol))] = UnaryRule.Arithmetic,

            [(Operation.Not, typeof(FloatTypeSymbol))] = UnaryRule.Logical,
            [(Operation.Not, typeof(PointerTypeSymbol))] = UnaryRule.Logical,
            [(Operation.Not, typeof(IntegerTypeSymbol))] = UnaryRule.Logical,
            [(Operation.Not, typeof(BoolTypeSymbol))] = UnaryRule.Logical,

            [(Operation.ReferenceOf, typeof(IntegerTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(PointerTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(FloatTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(EnumTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(StructTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(ArrayTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(UnionTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(FunctionTypeSymbol))] = UnaryRule.ReferenceOf,
            [(Operation.ReferenceOf, typeof(BoolTypeSymbol))] = UnaryRule.ReferenceOf,

            [(Operation.Dereference, typeof(PointerTypeSymbol))] = UnaryRule.Dereference,
            [(Operation.Dereference, typeof(ArrayTypeSymbol))] = UnaryRule.Dereference,
        };

        private BoundExpression BindBinaryExpression(BinaryExpression binary)
        {
            var left = BindExpression(binary.Left);
            var right = BindExpression(binary.Right);

            if (left is BoundNumberExpression l && right is BoundNumberExpression r)
            {
                var (tmp, type) = ConstantFolding.CombineBinary(binary.Op, l.Value, l.Type, r.Value, r.Type);
                return new BoundNumberExpression(tmp, type);
            }

            var key = (binary.Op, left.Type.GetType(), right.Type.GetType());

            if (!_binaryRules.TryGetValue(key, out var val)) throw new ArgumentException($"Operator: {binary.Op} cannot be applied to types {left.Type} and {right.Type}");

            return BindByRule(val, binary.Op, left, right);
        }

        private BoundBinaryExpression BindByRule(BinaryRule rule, Operation op, BoundExpression left, BoundExpression right)
        {
            switch (rule)
            {
                case BinaryRule.IntegerArithmetic:
                case BinaryRule.Arithmetic:
                    var type = GetCommonArithmeticType(left.Type, right.Type);

                    if (type != left.Type) left = BindConversion(left, type);
                    if (type != right.Type) right = BindConversion(right, type);

                    return new BoundBinaryExpression(type, op, left, right);
                
                case BinaryRule.Logical:
                    return new BoundBinaryExpression(TypeTable.Int32(), op, BindConversion(left, TypeTable.Int32()), BindConversion(right, TypeTable.Int32()));

                case BinaryRule.ArithmeticComparison:
                    var type2 = GetCommonArithmeticType(left.Type, right.Type);

                    return new BoundBinaryExpression(TypeTable.Int32(), op, BindConversion(left, type2), BindConversion(right, type2));

                case BinaryRule.Shift:
                    if ((left.Type is IntegerTypeSymbol integer3 && (int)integer3.Size < 4) || left.Type is BoolTypeSymbol) 
                        left = BindConversion(left, TypeTable.Int32());
                    
                    if ((right.Type is IntegerTypeSymbol integer4 && (int)integer4.Size < 4) || right.Type is IntegerTypeSymbol) 
                        right = BindConversion(right, TypeTable.Int32());

                    return new BoundBinaryExpression(left.Type, op, left, right);

                case BinaryRule.PointerComparison:
                    left = left.Type is ArrayTypeSymbol ? BindConversion(left, TypeTable.GetPointer(left.Type)) : left;
                    right = right.Type is ArrayTypeSymbol ? BindConversion(right, TypeTable.GetPointer(right.Type)) : right;

                    if (left.Type is PointerTypeSymbol && right.Type is PointerTypeSymbol)
                    {
                        return new BoundBinaryExpression(TypeTable.Int32(), op, left, right);
                    }

                    if (left.Type is PointerTypeSymbol)
                        return new BoundBinaryExpression(TypeTable.Int32(), op, left, BindConversion(right, TypeTable.Int64()));

                    return new BoundBinaryExpression(TypeTable.Int32(), op, BindConversion(left, TypeTable.Int64()), right);


                case BinaryRule.PointerArithmetic:
                    left = left.Type is ArrayTypeSymbol arrType1 ? BindConversion(left, TypeTable.GetPointer(arrType1.Type)) : left;
                    right = right.Type is ArrayTypeSymbol arrType2 ? BindConversion(right, TypeTable.GetPointer(arrType2.Type)) : right;

                    if (left.Type is PointerTypeSymbol && right.Type is PointerTypeSymbol)
                    {
                        return new BoundBinaryExpression(TypeTable.Int32(), op, left, right);
                    }

                    if (left.Type is PointerTypeSymbol)
                        return new BoundBinaryExpression(left.Type, op, left, BindConversion(right, TypeTable.Int64()));

                    return new BoundBinaryExpression(right.Type, op, BindConversion(left, TypeTable.Int64()), right);

                default: throw new NotImplementedException();
            }
        }

        private BoundUnaryExpression BindByRule(UnaryRule rule, Operation op, BoundExpression right)
        {
            switch (rule)
            {
                case UnaryRule.PlusOrMinus:
                    return new BoundUnaryExpression(right.Type, op, right);

                case UnaryRule.Arithmetic:
                    if (op is Operation.PlusPlusRight or Operation.PlusPlusLeft or Operation.MinusMinusRight or Operation.MinusMinusLeft) return new BoundUnaryExpression(right.Type, op, right);

                    if (right.Type is BoolTypeSymbol || right.Type is IntegerTypeSymbol integer && (int)integer.Size < 4)
                        right = BindConversion(right, TypeTable.Int32());

                    return new BoundUnaryExpression(right.Type, op, right);

                case UnaryRule.Logical:
                    return new BoundUnaryExpression(TypeTable.Int32(), op, right);

                case UnaryRule.ReferenceOf:
                    {
                        bool canAddress = CanTakeAddress(right);

                        if (!canAddress) throw new ArgumentException("Invalid operand for &");

                        if (right is BoundMemberAccessExpression st)
                            return new BoundUnaryExpression(TypeTable.GetPointer(st.Field.Type), op, right);
                        else 
                            return new BoundUnaryExpression(TypeTable.GetPointer(right.Type), op, right);
                    }
                case UnaryRule.Dereference:
                    {
                        right = right.Type is ArrayTypeSymbol arr ? BindConversion(right, TypeTable.GetPointer(arr.Type)) : right;

                        var tmp = (PointerTypeSymbol)right.Type;
                        return new BoundUnaryExpression(tmp.ElementType, op, right);
                    }

                default: throw new NotImplementedException();
            }
        }

        private BoundExpression BindUnaryExpression(UnaryExpression unary)
        {
            var right = BindExpression(unary.Right);
            var key = (unary.Op, right.Type.GetType());

            if (right is BoundNumberExpression r)
            {
                var (t, type) = ConstantFolding.CombineUnary(unary.Op, r.Value, r.Type);
                return new BoundNumberExpression(t, type);
            }

            if (!_unaryRules.TryGetValue(key, out var val)) throw new ArgumentException($"Operator: {unary.Op} cannot be applied to type {right.Type}");

            return BindByRule(val, unary.Op, right);
        }

        private BoundExpression BindConversion(BoundExpression expression, TypeSymbol targetType)
        {
            TypeSymbol type = expression is BoundMemberAccessExpression member ? member.Field.Type : expression.Type;

            if (type == targetType) return expression;

            if (targetType is VoidTypeSymbol) return new BoundConversionExpression(expression, targetType);

            if (type is ArrayTypeSymbol arr)
            {
                var pointerType = TypeTable.GetPointer(arr.Type);
                expression = new BoundConversionExpression(expression, pointerType); 
            }

            if (type == targetType) return expression;

            return new BoundConversionExpression(expression, targetType);
        }

        private TypeSymbol GetCommonArithmeticType(TypeSymbol left, TypeSymbol right)
        {
            if (left is BoolTypeSymbol || left is IntegerTypeSymbol left_ && (int)left_.Size < 4) left = TypeTable.Int32();

            if (right is BoolTypeSymbol || right is IntegerTypeSymbol right_ && (int)right_.Size < 4) right = TypeTable.Int32();

            if (left == right) return left;

            if (left is FloatTypeSymbol leftFloat && right is FloatTypeSymbol rightFloat)
                return (int)leftFloat.Size > (int)rightFloat.Size ? left : right;

            if (left is FloatTypeSymbol) return left;
            if (right is FloatTypeSymbol) return right;

            var leftInteger = (IntegerTypeSymbol)left;
            var rightInteger = (IntegerTypeSymbol)right;

            if (leftInteger.IsSigned == rightInteger.IsSigned) return (int)leftInteger.Size > (int)rightInteger.Size ? left : right;

            IntegerTypeSymbol signed = leftInteger.IsSigned ? leftInteger : rightInteger;
            IntegerTypeSymbol unsigned = rightInteger.IsSigned ? leftInteger : rightInteger;

            if ((int)unsigned.Size >= (int)signed.Size) return unsigned;

            return signed;
        }

        private void AddGotoLabel(string name, Attribute attribute)
        {
            if (_gotoLabels.ContainsKey(name)) throw new ArgumentException($"This label already exist: {name}");
            _gotoLabels.Add(name, (_labelId++, attribute));
        }
        
        private VariableSymbol AddVariableToScope(VariableSymbol var, bool isLocal)
        {
            if (_scopes.TryAddVariable(var)) return var;

            if (isLocal || !_scopes.TryGetVariable(var.Name, out var prev)) throw new ArgumentException("Varible already exist");

            if (prev.Type is ArrayTypeSymbol { Size: -1 } prevArr && var.Type is ArrayTypeSymbol { Size: >= 0 } varArr)
            {
                prevArr.Size = varArr.Size;
            }

            prev.Type.Attribute += var.Type.Attribute;
            return prev;
        }

        private static Operation GetOperationFromCompoundOperation(Operation op) => op switch
        {
            Operation.MinusEquals => Operation.Minus,
            Operation.PlusEquals => Operation.Plus,
            Operation.DivideEquals => Operation.Divide,
            Operation.DivisionRemEquals => Operation.DivisionRem,
            Operation.MultiplyEquals => Operation.Multiply,

            Operation.BitAndEquals => Operation.BitAnd,
            Operation.BitOrEquals => Operation.BitOr,
            Operation.BitXorEquals => Operation.BitXor,

            Operation.LeftShiftEquals => Operation.LeftShift,
            Operation.RightShiftEquals => Operation.RightShift,

            _ => throw new ArgumentException("Unknown compound operation")
        };

        private static bool CanTakeAddress(BoundExpression ex) => ex switch
        {
            BoundVariableExpression => true,
            BoundMemberAccessExpression => true,
            BoundArrayAccessExpression => true,
            BoundFunctionExpression => true,
            BoundUnaryExpression unary when unary.Op is Operation.Dereference => true,

            _ => false,
        };

        private TypeSymbol ResolveType(TypeSymbol type, TypeSymbol? parentType = null, bool isTypeDeclaration = false)
        {
            if (type is FunctionTypeSymbol f)
            {
                f.ReturnType = ResolveType(f.ReturnType);
                for (int i = 0; i < f.ParamsTypes.Count; i++) f.ParamsTypes[i] = ResolveType(f.ParamsTypes[i]);
                return f;
            }
            
            if (type is PointerTypeSymbol pointer)
                return new PointerTypeSymbol(ResolveType(pointer.ElementType, pointer)) { Attribute = pointer.Attribute, Flags = pointer.Flags};

            else if (type is ArrayTypeSymbol arr)
                return new ArrayTypeSymbol(arr.Size, ResolveType(arr.Type, arr), arr.Attribute, arr.Flags);

            Attribute attribute = type.Attribute;
            TypeSymbolFlags flags = type.Flags;

            if ((type is StructTypeSymbol or UnionTypeSymbol) && flags != TypeSymbolFlags.None)
            {
                type = type.Copy();
                type.Flags = TypeSymbolFlags.None;
            }

            if (type is StructTypeSymbol @struct)
            {
                if (isTypeDeclaration)
                {
                    if (!_scopes.TryGetCurrentStruct(@struct.Name, out var prev))
                    {
                        prev = @struct;
                        _scopes.TryAddStruct(prev);
                    }
                    else
                    {
                        if (@struct.Fields.Count == 0) return prev;
                        if (prev.Fields.Count != 0) throw new ArgumentException("Struct with same name already exist");

                        prev.Fields.AddRange(@struct.Fields);
                        prev.AlignmentPack = @struct.AlignmentPack;
                    }
                    if (@struct.Fields.Count > 0)
                    {
                        foreach (var item in @struct.Fields) item.Type = ResolveType(item.Type, item);

                        prev.Size = GetSizeForStruct(@struct.Fields, @struct.AlignmentPack, out int alignment);
                        prev.Alignment = alignment;
                    }
                    return prev;
                }

                if (_scopes.TryGetStruct(@struct.Name, out var structType)) return ForUse(structType);

                if (parentType is PointerTypeSymbol)
                {
                    _scopes.TryAddStruct(@struct);
                    return @struct;
                }

                if (@struct.Fields.Count > 0)
                {
                    _scopes.TryAddStruct(@struct);

                    foreach (var item in @struct.Fields) item.Type = ResolveType(item.Type, item);

                    var size = GetSizeForStruct(@struct.Fields, @struct.AlignmentPack, out int alignment);
                    @struct.Size = size;
                    @struct.Alignment = alignment;

                    return ForUse(@struct);
                }

                throw new ArgumentException($"Unknown union name: {@struct.Name}");
            }
            else if(type is UnionTypeSymbol union)
            {
                if (isTypeDeclaration)
                {
                    if (!_scopes.TryGetCurrentUnion(union.Name, out var prev))
                    {
                        prev = union;
                        _scopes.TryAddUnion(prev);
                    }
                    else
                    {
                        if (union.Fields.Count == 0) return prev;
                        if (prev.Fields.Count != 0) throw new ArgumentException("Struct with same name already exist");

                        prev.Fields.AddRange(union.Fields);
                        prev.AlignmentPack = union.AlignmentPack;
                    }
                    if (union.Fields.Count > 0)
                    {
                        foreach (var item in union.Fields) item.Type = ResolveType(item.Type, item);

                        prev.Size = GetSizeForUnion(union.Fields, union.AlignmentPack, out int alignment);
                        prev.Alignment = alignment;
                    }
                    return prev;
                }

                if (_scopes.TryGetUnion(union.Name, out var unionType)) return ForUse(unionType);

                if (parentType is PointerTypeSymbol)
                {
                    _scopes.TryAddUnion(union);
                    return union;
                }

                if (union.Fields.Count > 0)
                {
                    _scopes.TryAddUnion(union);

                    foreach (var item in union.Fields) item.Type = ResolveType(item.Type, item);

                    var size = GetSizeForUnion(union.Fields, union.AlignmentPack, out int alignment);
                    union.Size = size;
                    union.Alignment = alignment;

                    return ForUse(union);
                }

                throw new ArgumentException($"Unknown union name: {union.Name}");
            }

            if (type is EnumTypeSymbol @enum)
            {
                if (_scopes.TryGetEnum(@enum.Name, out var enumType)) return ForUse(enumType.EnumType);
                throw new ArgumentException("Unknown enum");
            }

            return type;

            TypeSymbol ForUse(TypeSymbol resolved)
            {
                if (isTypeDeclaration || (attribute == default && flags is TypeSymbolFlags.None)) return resolved;

                var copy = resolved.Copy();
                copy.Attribute += attribute;
                copy.Flags |= flags;
                return copy;
            }
        }
        private static bool CanAssign(BoundExpression ex) => ex switch
        {
            BoundVariableExpression => true,
            BoundArrayAccessExpression => true,
            BoundUnaryExpression { Op: Operation.Dereference } => true,
            BoundMemberAccessExpression t => CanAssign(t.Target),
            _ => false
        };

        private bool TryGetStructField(string structName, string memberName, out FieldType field)
        {
            foreach (var @struct in _scopes.TryGetStructEnumerator(structName))
            {
                int i = 0;
                var names = @struct.Fields;

                for (; i < names.Count; i++) if (names[i].Name == memberName) break;

                if (i == names.Count) continue;

                field = @struct.Fields[i];
                return true;
            }

            field = null!;
            return false;
        }
        private bool TryGetUnionField(string unionName, string memberName, out FieldType field)
        {
            foreach (var union in _scopes.TryGetUnionEnumerator(unionName))
            {
                int i = 0;
                var names = union.Fields;

                for (; i < names.Count; i++) if (names[i].Name == memberName) break;

                if (i == names.Count) continue;

                field = union.Fields[i];
                return true;
            }

            field = null!;
            return false;
        }

        private static int GetSizeForStruct(List<FieldType> fields, int packAlignment, out int structAlignment)
        {
            int offset = 0;
            structAlignment = 1;

            if (packAlignment is -1) throw new ArgumentException();

            foreach (var field in fields)
            {
                int alignment = GetTypeAlignment(field.Type);
                if (packAlignment != 0) alignment = Math.Min(alignment, packAlignment);

                offset = (offset + alignment - 1) & ~(alignment -1);
                field.Offset = offset;

                offset += TypeTable.GetTypeSize(field.Type);
                structAlignment = Math.Max(structAlignment, alignment);
            }

            return (offset + structAlignment - 1) & ~(structAlignment - 1);
        }

        private static int GetSizeForUnion(List<FieldType> fields, int packAlignment, out int unionAlignment)
        {
            int size = 0;
            unionAlignment = 1;

            if (packAlignment is -1) throw new ArgumentException();

            foreach (var field in fields)
            {
                int alignment = GetTypeAlignment(field.Type);
                if (packAlignment != 0) alignment = Math.Min(alignment, packAlignment);

                size = (size + alignment - 1) & ~(alignment - 1);
                field.Offset = 0;

                size = Math.Max(TypeTable.GetTypeSize(field.Type), size);
                unionAlignment = Math.Max(unionAlignment, alignment);
            }

            return (size + unionAlignment - 1) & ~(unionAlignment - 1);
        }

        public static int GetTypeAlignment(TypeSymbol type) => type switch
        {
            IntegerTypeSymbol integer => (int)integer.Size,
            FloatTypeSymbol fp => (int)fp.Size,
            EnumTypeSymbol @enum => GetTypeAlignment(@enum.EnumType),
            PointerTypeSymbol => 8,
            ArrayTypeSymbol arr => GetTypeAlignment(arr.Type),
            StructTypeSymbol st => st.Alignment,
            UnionTypeSymbol union => union.Alignment,
            BoolTypeSymbol => 1,

            _ => throw new NotImplementedException()
        };

        private void AttributeDiagnostic(Attribute attribute, BoundFuncExpression? func = null)
        {
            if ((attribute.Flags & AttributeFlags.Deprecated) != 0) Console.WriteLine("warning: " + attribute.DeprecatedStr!);
            if ((attribute.Flags & AttributeFlags.Warning) != 0)  Console.WriteLine("warning: " + attribute.WarningStr!);
            if ((attribute.Flags & AttributeFlags.Format) != 0) CheckFormat(attribute.FormatAttribute ?? default, func);
        }

        private void CheckFormat(FormatAttribute format, BoundFuncExpression? func)
        {
            if (func is null) return;

            if (format.Kind is "scanf" or "__scanf__") CheckFormatScanfOrPrintf(true, format, func);
            else if (format.Kind is "printf" or "__printf__") CheckFormatScanfOrPrintf(false, format, func);
        }

        private void CheckFormatScanfOrPrintf(bool isScanf, FormatAttribute format, BoundFuncExpression func)
        {
            int formatIdx = format.FormatIdx - 1;
            if ((uint)formatIdx >= (uint)func.Params.Count || func.Params[formatIdx] is not BoundArrExpression s || s.Type is not ArrayTypeSymbol arrType || arrType.Type != TypeTable.Char()) return;

            string text = new(s.Right.Cast<BoundNumberExpression>().Select(x => (char)x.Value).TakeWhile(c => c != '\0').ToArray());

            int argIdx = format.FirstToCheck - 1;

            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] != '%') continue;

                if (++i != text.Length)
                {
                    Console.WriteLine("warning: incomplete format specefier");
                    return;
                }

                char c = text[i];
                if (c is '%') continue;

                if (c is 'l' && text[i + 1] is 'f') i++;

                if (c is not ('d' or 'i' or 'u' or 'c' or 's' or 'f'))
                {
                    Console.WriteLine("warning: unknown format specefier");
                    return;
                }

                if (format.FirstToCheck is 0) continue;

                if (argIdx >= func.Params.Count)
                {
                    Console.WriteLine($"warning: missing argument for %{c}");
                    return;
                }

                TypeSymbol type = func.Params[argIdx].Type;

                argIdx++;
            }

        }

        private bool TryMatchFormatType(TypeSymbol type, char c, bool scanf)
        { 
            if (scanf || c is 's')
            {
                if (type is not PointerTypeSymbol p) return false;
                type = p.ElementType;
            }

            return c switch
            {
                'd' or 'i' => type == TypeTable.Int32(),
                'u' => type == TypeTable.UInt32(),
                'c' when !scanf => type == TypeTable.Int32(),
                'c' or 's' => type == TypeTable.Char(),
                'f' => type == (scanf ? TypeTable.Float() : TypeTable.Double()),

                _ => false,
            };
        }
    }
}
