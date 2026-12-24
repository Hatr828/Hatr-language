using Best_language.src.front;
using Best_language.src.front.Parser;
using System.Numerics;

namespace Best_language.src.optimizations
{
    static class ConstantFolding
    {
        public static (ulong, TypeSymbol) CombineBinary(Operation op, ulong left, TypeSymbol leftType, ulong right, TypeSymbol rightType)
        {
            var returnType = (IntegerTypeSymbol)GetCommonArithmeticType(leftType, rightType);

            left = Normalize(Normalize(left, leftType), returnType);
            right = Normalize(Normalize(right, rightType), returnType);

            ulong res = returnType.IsSigned ? (ulong)CalculateInteger(op, (long)left, (long)right) : CalculateInteger(op, left, right);

            return (Normalize(res, returnType), returnType);
        }
        public static (double, TypeSymbol) CombineBinary(Operation op, double left, TypeSymbol leftType, double right, TypeSymbol rightType)
        {
            var returnType = (FloatTypeSymbol)GetCommonArithmeticType(leftType, rightType);

            if (op is Operation.DivisionRem) throw new ArgumentException("Cannot take remainder from double");

            double res = (int)returnType.Size == 4 ? Calculate(op, (float)left, (float)right) : Calculate(op, left, right);

            return (res, returnType);
        }

        public static (double, TypeSymbol) CombineBinary(Operation op, double left, TypeSymbol leftType, ulong right, TypeSymbol rightType)
        {
            var returnType = (FloatTypeSymbol)GetCommonArithmeticType(leftType, rightType);

            if (op is Operation.DivisionRem) throw new ArgumentException("Cannot take remainder from double");

            double res = (int)returnType.Size == 4 ? Calculate(op, (float)left, IntegerToFloat<float>(right, rightType)) : Calculate(op, left, IntegerToFloat<double>(right, rightType));

            return (res, returnType);
        }

        public static (double, TypeSymbol) CombineBinary(Operation op, ulong left, TypeSymbol leftType, double right, TypeSymbol rightType)
        {
            var returnType = (FloatTypeSymbol)GetCommonArithmeticType(leftType, rightType);

            if (op is Operation.DivisionRem) throw new ArgumentException("Cannot take remainder from double");

            double res = (int)returnType.Size == 4 ? Calculate(op, IntegerToFloat<float>(left, leftType), (float)right) : Calculate(op, IntegerToFloat<double>(left, leftType), right);

            return (res, returnType);
        }

        public static (ulong, TypeSymbol) CombineUnary(Operation op, ulong left, TypeSymbol leftType)
        {
            left = Normalize(left, leftType);

            if (op is Operation.Not) return (left == 0 ? 1UL : 0, TypeTable.Int32());

            var resType = leftType is BoolTypeSymbol || leftType is IntegerTypeSymbol integer && (int)integer.Size < 4 ? TypeTable.Int32() : leftType;

            ulong res = op switch
            {
                Operation.Plus => left,
                Operation.Minus => 0UL - left,
                Operation.BitNot => ~left,
                _ => throw new ArgumentException($"Unsupported unary operation: {op}")
            };

            return (Normalize(res, resType), resType);
        }

        public static (double, TypeSymbol) CombineUnary(Operation op, double left, TypeSymbol leftType)
        {
            if (leftType is FloatTypeSymbol f && (int)f.Size == 4) left = (float)left; 

            return op switch
            {
                Operation.Plus => (left, leftType),
                Operation.Minus => (-left, leftType),
                Operation.Not => (left == 0 ? 1.0 : 0.0, TypeTable.Int32()),
                _ => throw new ArgumentException($"Unsupported unary operation: {op}")
            };
        }

        private static T IntegerToFloat<T>(ulong val, TypeSymbol type) where T : IFloatingPoint<T>
        {
            val = Normalize(val, type);

            return type is IntegerTypeSymbol { IsSigned: true } ? T.CreateChecked((long)val) : T.CreateChecked(val);
        }

        private static T CalculateInteger<T>(Operation op, T left, T right) where T : IBinaryInteger<T> => op switch
        {
            Operation.BitAnd => left & right,
            Operation.BitXor => left ^ right,
            Operation.BitOr => left | right,

            Operation.LeftShift => left << int.CreateChecked(right),
            Operation.RightShift => left >> int.CreateChecked(right),

            _ => Calculate(op, left, right)
        };

        private static T Calculate<T>(Operation op, T left, T right) where T : INumber<T> => op switch
        {
            Operation.Plus => left + right,
            Operation.Minus => left - right,
            Operation.Multiply => left * right,
            Operation.Divide => left / right,
            Operation.DivisionRem => left % right,

            Operation.EqualsEquals => left == right ? T.One : T.Zero,
            Operation.NotEquals => left != right ? T.One : T.Zero,
            Operation.LessThan => left < right ? T.One : T.Zero,
            Operation.LessThanOrEqual => left <= right ? T.One : T.Zero,
            Operation.GreaterThan => left > right ? T.One : T.Zero,
            Operation.GreaterThanOrEqual => left >= right ? T.One : T.Zero,

            Operation.And => left != T.Zero && right != T.Zero ? T.One : T.Zero,
            Operation.Or => left != T.Zero || right != T.Zero ? T.One : T.Zero,

            _ => throw new ArgumentException($"Unsupported operation: {op}")
        };

        private static ulong Normalize(ulong val, TypeSymbol type)
        {
            if (type is not IntegerTypeSymbol integer) throw new ArgumentException("");

            int bitCount = (int)integer.Size * 8;
            int shift = 64 - bitCount;
            ulong bits = val << shift;

            return integer.IsSigned ? (ulong)((long)bits >> shift) : bits >> shift;
        }

        private static TypeSymbol GetCommonArithmeticType(TypeSymbol left, TypeSymbol right)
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
    }
}
