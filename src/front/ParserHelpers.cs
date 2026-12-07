using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Text;

namespace Best_language.src.front
{
    public partial class Parser
    {
        private void Requires(params TokenKind[] kinds)
        {
            foreach(var kind in kinds) if (_tokens[_idx++].kind != kind) throw new ArgumentException($"Requires {kind}");
        }

        private string Requires(bool getVal, params TokenKind[] kinds)
        {
            foreach (var kind in kinds) if (_tokens[_idx++].kind != kind) throw new ArgumentException($"Requires {kind}");
            if (getVal) return _tokens[_idx - 1].val!;
            return null!;
        }

        public bool CheckKind(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].kind != kinds[i]) return false;
            }

            return true;
        }

        public bool CheckKindContinuous(TokenKind continuous, params TokenKind[] kinds)
        {
            int idx = _idx;

            while (_tokens[idx].kind == continuous) idx++;

            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[idx + i].kind != kinds[i]) return false;
            }

            return true;
        }

        public bool Consume(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].kind != kinds[i]) return false;
            }
            _idx += kinds.Length;
            return true;
        }

        private void GetBlockCode<T>(List<T> list) where T : AstNode
        {
            _scopes.AddScope();

            Requires(TokenKind.RightBrace);

            while (!Consume(TokenKind.LeftBrace))
            {
                list.Add((T)GetAstNode());
            }

            _scopes.RemoveScope();
        }

        private static TypeSymbol GetCommonArithmeticType(TypeSymbol left, TypeSymbol right)
        {
            if (left is BoolTypeSymbol || left is IntegerTypeSymbol left_ && (int)left_.Size < 4) left = typeTable.Int32;

            if (right is BoolTypeSymbol || right is IntegerTypeSymbol right_ && (int)right_.Size < 4) right = typeTable.Int32;

            if (left == right) return left;

            if (left is FloatTypeSymbol leftFloat && right is FloatTypeSymbol rightFloat)
                return (int)leftFloat.Size > (int)rightFloat.Size ? left : right;

            if (left is FloatTypeSymbol) return left;
            if (right is FloatTypeSymbol) return right;

            var leftInteger = (IntegerTypeSymbol)left;
            var rightInteger = (IntegerTypeSymbol)right;

            if (leftInteger.IsSigned == rightInteger.IsSigned) return (int)leftInteger.Size > (int)rightInteger.Size ? left : right;

            IntegerTypeSymbol signed = leftInteger.IsSigned ? leftInteger : rightInteger;
            IntegerTypeSymbol unsigned = rightInteger.IsSigned ? rightInteger : leftInteger;

            if ((int)unsigned.Size >= (int)signed.Size) return unsigned;

            return signed;
        }

        private (Operation, int) GetOperatorAndPriority() => _tokens[_idx].kind switch
        {
            TokenKind.Multiply => (Operation.Multiply, 70),
            TokenKind.Divide => (Operation.Divide, 70),
            TokenKind.DivisionRem => (Operation.DivisionRem, 70),

            TokenKind.Plus => (Operation.Plus, 60),
            TokenKind.Minus => (Operation.Minus, 60),

            TokenKind.LeftShift => (Operation.LeftShift, 50),
            TokenKind.RightShift => (Operation.RightShift, 50),

            TokenKind.GreaterThan => (Operation.GreaterThan, 40),
            TokenKind.GreaterThanOrEquals => (Operation.GreaterThanOrEqual, 40),
            TokenKind.LessThan => (Operation.LessThan, 40),
            TokenKind.LessThanOrEquals => (Operation.LessThanOrEqual, 40),

            TokenKind.EqualsEquals => (Operation.EqualsEquals, 30),
            TokenKind.NotEquals => (Operation.NotEquals, 30),

            TokenKind.BitAnd => (Operation.BitAnd, 25),
            TokenKind.BitXor => (Operation.BitXor, 20),
            TokenKind.BitOr => (Operation.BitOr, 15),

            TokenKind.And => (Operation.And, 10),
            TokenKind.Or => (Operation.Or, 5),

            _ => throw new ArgumentException($"Unknown Operation: {_tokens[_idx].kind}")
        };

        private (Operation, int) GetOperatorAndPriorityUnary() => _tokens[_idx++].kind switch
        {
            TokenKind.PlusPlus => (Operation.PlusPlusLeft, 90),
            TokenKind.MinusMinus => (Operation.MinusMinusLeft, 90),
            TokenKind.Plus => (Operation.Plus, 90),
            TokenKind.Minus => (Operation.Minus, 90),

            TokenKind.Not => (Operation.Not, 90),
            TokenKind.BitNot => (Operation.BitNot, 90),
            TokenKind.BitAnd => (Operation.ReferenceOf, 90),

            TokenKind.Multiply => (Operation.Dereference, 90),

            _ => throw new ArgumentException($"Unknown Operation: {_tokens[_idx - 1].kind}")
        };

        private bool IsOperatorEquals() => _tokens[_idx].kind switch
        {
            TokenKind.PlusEquals or TokenKind.MinusEquals => true,

            TokenKind.DivideEquals or TokenKind.MultiplyEquals or TokenKind.DivisionRemEquals => true,

            TokenKind.BitAndEquals or TokenKind.BitOrEquals or TokenKind.BitXorEquals => true,

            TokenKind.LeftShiftEquals or TokenKind.RightShiftEquals => true,

            _ => false
        };

        private Operation GetOperatorEquals() => _tokens[_idx++].kind switch
        {
            TokenKind.PlusEquals => Operation.PlusEquals,
            TokenKind.MinusEquals => Operation.MinusEquals,
            TokenKind.MultiplyEquals => Operation.MultiplyEquals,
            TokenKind.DivideEquals => Operation.DivideEquals,
            TokenKind.DivisionRemEquals => Operation.DivisionRemEquals,

            TokenKind.BitAndEquals => Operation.BitAndEquals,
            TokenKind.BitOrEquals => Operation.BitOrEquals,
            TokenKind.BitXorEquals => Operation.BitXorEquals,

            TokenKind.RightShiftEquals => Operation.RightShiftEquals,
            TokenKind.LeftShiftEquals => Operation.LeftShiftEquals,

            _ => throw new ArgumentException("Unknown Operation")
        };

        private static NumberExpression CombineUnary(Operation op, NumberExpression num) => op switch
        {
            Operation.Plus => new(num.Value, num.Type),
            Operation.Minus => new(~num.Value + 1, num.Type),
            Operation.Not => new(num.Value == 0 ? 1UL : 0UL, num.Type),
            Operation.BitNot => new(~num.Value, num.Type),
            _ => throw new ArgumentException($"Unexpected unary operation: {op}")
        };
        private static DoubleExpression CombineUnary(Operation op, DoubleExpression num) => op switch
        {
            Operation.Plus => new(num.Value, num.Type),
            Operation.Minus => new(-num.Value, num.Type),
            Operation.Not => new(num.Value == 0.0 ? 1 : 0, num.Type),
            _ => throw new ArgumentException($"Unexpected unary operation: {op}")
        };
        private static NumberExpression CombineBinary(Operation op, NumberExpression left, NumberExpression right) => op switch
        {
            Operation.Plus => new(left.Value + right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Minus => new(left.Value - right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Multiply => new(left.Value * right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Divide => new(left.Value / right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.DivisionRem => new(left.Value % right.Value, GetCommonArithmeticType(left.Type, right.Type)),

            Operation.LeftShift => new(left.Value << (int)right.Value, left.Type),
            Operation.RightShift => new(left.Value >> (int)right.Value, left.Type),

            Operation.BitAnd => new(left.Value & right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.BitOr => new(left.Value | right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.BitXor => new(left.Value ^ right.Value, GetCommonArithmeticType(left.Type, right.Type)),

            Operation.EqualsEquals => new(left.Value == right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.NotEquals => new(left.Value != right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThan => new(left.Value < right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThanOrEqual => new(left.Value <= right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThan => new(left.Value > right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThanOrEqual => new(left.Value >= right.Value ? 1UL : 0UL, typeTable.Int32),

            Operation.And => new(left.Value != 0 && right.Value != 0 ? 1UL : 0UL, typeTable.Int32),
            Operation.Or => new(left.Value != 0 || right.Value != 0 ? 1UL : 0UL, typeTable.Int32),

            _ => throw new ArgumentException($"Unexpected unary operation: {op}")
        };
        private static Expression CombineBinary(Operation op, DoubleExpression left, NumberExpression right) => op switch
        {
            Operation.Plus => new DoubleExpression(left.Value + right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Minus => new DoubleExpression(left.Value - right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Multiply => new DoubleExpression(left.Value * right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Divide => new DoubleExpression(left.Value / right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.DivisionRem => new DoubleExpression(left.Value % right.Value, GetCommonArithmeticType(left.Type, right.Type)),

            Operation.EqualsEquals => new NumberExpression(left.Value == right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.NotEquals => new NumberExpression(left.Value != right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThan => new NumberExpression(left.Value < right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThanOrEqual => new NumberExpression(left.Value <= right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThan => new NumberExpression(left.Value > right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThanOrEqual => new NumberExpression(left.Value >= right.Value ? 1UL : 0UL, typeTable.Int32),

            _ => throw new ArgumentException($"Unexpected unary operation: {op}")
        };
        private static Expression CombineBinary(Operation op, DoubleExpression left, DoubleExpression right) => op switch
        {
            Operation.Plus => new DoubleExpression(left.Value + right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Minus => new DoubleExpression(left.Value - right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Multiply => new DoubleExpression(left.Value * right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Divide => new DoubleExpression(left.Value / right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.DivisionRem => new DoubleExpression(left.Value % right.Value, GetCommonArithmeticType(left.Type, right.Type)),

            Operation.EqualsEquals => new NumberExpression(left.Value == right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.NotEquals => new NumberExpression(left.Value != right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThan => new NumberExpression(left.Value < right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThanOrEqual => new NumberExpression(left.Value <= right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThan => new NumberExpression(left.Value > right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThanOrEqual => new NumberExpression(left.Value >= right.Value ? 1UL : 0UL, typeTable.Int32),

            _ => throw new ArgumentException($"Unexpected unary operation: {op}")
        };
        private static Expression CombineBinary(Operation op, NumberExpression left, DoubleExpression right) => op switch
        {
            Operation.Plus => new DoubleExpression(left.Value + right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Minus => new DoubleExpression(left.Value - right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Multiply => new DoubleExpression(left.Value * right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.Divide => new DoubleExpression(left.Value / right.Value, GetCommonArithmeticType(left.Type, right.Type)),
            Operation.DivisionRem => new DoubleExpression(left.Value % right.Value, GetCommonArithmeticType(left.Type, right.Type)),

            Operation.EqualsEquals => new NumberExpression(left.Value == right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.NotEquals => new NumberExpression(left.Value != right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThan => new NumberExpression(left.Value < right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.LessThanOrEqual => new NumberExpression(left.Value <= right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThan => new NumberExpression(left.Value > right.Value ? 1UL : 0UL, typeTable.Int32),
            Operation.GreaterThanOrEqual => new NumberExpression(left.Value >= right.Value ? 1UL : 0UL, typeTable.Int32),

            _ => throw new ArgumentException($"Unexpected unary operation: {op}")
        };

        private static bool IsExpression(TokenKind kind) => kind switch
        {
            TokenKind.Plus or TokenKind.Minus or TokenKind.Not or TokenKind.BitNot or TokenKind.PlusPlus or TokenKind.MinusMinus => true,
            TokenKind.RightParen => true,
            TokenKind.Indent or TokenKind.Number => true,
            TokenKind.Multiply => true, // Dereference

            _ => false,
        };

        private readonly Dictionary<TokenKind[], TypeSymbol> _types = new(new TokenKindSpanComparer())
        {
            [[TokenKind.Bool]] = typeTable.Bool,
            [[TokenKind.Void]] = typeTable.Void,
            [[TokenKind.Enum]] = typeTable.Enum,
            [[TokenKind.Struct]] = typeTable.Struct,
            [[TokenKind.Union]] = typeTable.Union,

            [[TokenKind.Char]] = typeTable.Char,
            [[TokenKind.Signed, TokenKind.Char]] = typeTable.Int8,
            [[TokenKind.UnSigned, TokenKind.Char]] = typeTable.Int8,

            [[TokenKind.Short]] = typeTable.Int16,
            [[TokenKind.Short, TokenKind.Int]] = typeTable.Int16,
            [[TokenKind.Signed, TokenKind.Short]] = typeTable.Int16,
            [[TokenKind.Signed, TokenKind.Short, TokenKind.Int]] = typeTable.Int16,

            [[TokenKind.UnSigned, TokenKind.Short, TokenKind.Int]] = typeTable.UInt16,
            [[TokenKind.UnSigned, TokenKind.Short]] = typeTable.UInt16,

            [[TokenKind.Int]] = typeTable.Int32,
            [[TokenKind.Signed, TokenKind.Int]] = typeTable.Int32,
            [[TokenKind.Signed]] = typeTable.Int32,

            [[TokenKind.UnSigned, TokenKind.Int]] = typeTable.UInt32,
            [[TokenKind.UnSigned]] = typeTable.UInt32,

            [[TokenKind.Long]] = typeTable.Int32,
            [[TokenKind.Long, TokenKind.Int]] = typeTable.Int32,
            [[TokenKind.Signed, TokenKind.Long]] = typeTable.Int32,
            [[TokenKind.Signed, TokenKind.Long, TokenKind.Int]] = typeTable.Int32,

            [[TokenKind.UnSigned, TokenKind.Long]] = typeTable.UInt32,
            [[TokenKind.UnSigned, TokenKind.Long, TokenKind.Int]] = typeTable.UInt32,

            [[TokenKind.Long, TokenKind.Long]] = typeTable.Int64,
            [[TokenKind.Long, TokenKind.Long, TokenKind.Int]] = typeTable.Int64,
            [[TokenKind.Signed, TokenKind.Long, TokenKind.Long]] = typeTable.Int64,
            [[TokenKind.Signed, TokenKind.Long, TokenKind.Long, TokenKind.Int]] = typeTable.Int64,

            [[TokenKind.UnSigned, TokenKind.Long, TokenKind.Long]] = typeTable.UInt64,
            [[TokenKind.UnSigned, TokenKind.Long, TokenKind.Long, TokenKind.Int]] = typeTable.UInt64,

            [[TokenKind.Float]] = typeTable.Float,

            [[TokenKind.Double]] = typeTable.Double,
            [[TokenKind.Long, TokenKind.Double]] = typeTable.Double,
            [[TokenKind.Double, TokenKind.Long]] = typeTable.Double,

        };

        private (bool isConst, bool isRegister, bool isVolatile) GetFlags()
        {
            bool isRegister, isConst, isVolatile;

            isRegister = Consume(TokenKind.Register);
            isConst = Consume(TokenKind.Const);
            isVolatile = Consume(TokenKind.Volatile);

            if (!isRegister) isRegister = Consume(TokenKind.Register);
            if (!isConst) isConst = Consume(TokenKind.Const);
            if (!isVolatile) isVolatile = Consume(TokenKind.Volatile);

            if (!isRegister) isRegister = Consume(TokenKind.Register);
            if (!isConst) isConst = Consume(TokenKind.Const);
            if (!isVolatile) isVolatile = Consume(TokenKind.Volatile);

            return (isRegister, isConst, isVolatile);
        }

        private (TypeSymbol type, bool isConst, bool isStatic, bool isTypedef) ParseType()
        {
            List<TokenKind> tmp = [];

            bool isStatic = Consume(TokenKind.Static);
            var (isRegister, isConst, isVolatile) = GetFlags();

            while (_tokens[_idx].kind is >= TokenKind.Int and <= TokenKind.UnSigned)
            {
                tmp.Add(_tokens[_idx++].kind); 
            }
            if (isConst && tmp.Count == 0) return (typeTable.Int32, isConst, isStatic, false);

            if (tmp.Count == 0 && _tokens[_idx].kind is TokenKind.Indent && _scopes.TryGetTypedef(_tokens[_idx].val!, out var type))
            {
                _idx++;
                return (type, isConst, isStatic, true);
            }

            if (!_types.GetAlternateLookup<ReadOnlySpan<TokenKind>>().TryGetValue(CollectionsMarshal.AsSpan(tmp), out var res))
                throw new InvalidOperationException($"Unknown field: {string.Join(" ", tmp)}");

            if (res == typeTable.Enum) res = ParseEnum();
            else if (res == typeTable.Struct) res = ParseStruct();
            else if (res == typeTable.Union) res = ParseUnion();

            return (res, isConst, isStatic, false);
        }

        private (TypeSymbol?, bool) GetTypeSymbol()
        {
            TypeSymbol res;
            bool isUserType = false;

            bool isConst = Consume(TokenKind.Const);
            int outsidePointers = 0;

            if (CheckKind(TokenKind.Indent) && _scopes.TryGetVariable(_tokens[_idx].val!, out var kind) && kind is NameKind.TypeDef)
            {
                _scopes.TryGetTypedef(_tokens[_idx++].val!, out res);
                isUserType = true;
            }
            else
            {
                List<TokenKind> tmp = [];
                while (_tokens[_idx].kind is >= TokenKind.Int and <= TokenKind.UnSigned)
                {
                    tmp.Add(_tokens[_idx++].kind);
                }

                if (isConst && tmp.Count == 0) res = typeTable.Int32;
                else if (!_types.GetAlternateLookup<ReadOnlySpan<TokenKind>>().TryGetValue(CollectionsMarshal.AsSpan(tmp), out res!))
                    return (null, isUserType);
            }

            if (CheckKind(TokenKind.Indent) && res == typeTable.Enum)
            {
                res = new EnumTypeSymbol(_tokens[_idx++].val!, null!);
                isUserType = true;
            }
            else if (CheckKind(TokenKind.Indent) && res == typeTable.Struct)
            {
                res = new StructTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
                isUserType = true;
            }
            else if (CheckKind(TokenKind.Indent) && res == typeTable.Union)
            {
                res = new UnionTypeSymbol(_tokens[_idx++].val!, -1, -1, null!);
                isUserType = true;
            }

            while (Consume(TokenKind.Multiply))
            {
                Consume(TokenKind.Const);
                res = typeTable.GetPointer(res);
            }

            List<int> sizes1 = [];

            if (Consume(TokenKind.RightParen))
            {
                while (Consume(TokenKind.Multiply))
                {
                    Consume(TokenKind.Const);
                    outsidePointers++;
                }
                while (Consume(TokenKind.RightBracket))
                {
                    NumberExpression num = (NumberExpression)GetExpression();
                    Requires(TokenKind.LeftBracket);

                    sizes1.Add((int)num.Value);
                }
                Requires(TokenKind.LeftParen);
            }

            List<int> sizes = [];

            while (Consume(TokenKind.RightBracket))
            {
                NumberExpression num = (NumberExpression)GetExpression();
                Requires(TokenKind.LeftBracket);

                sizes.Add((int)num.Value);
            }

            for (int i = sizes.Count - 1; i > -1; i--) res = new ArrayTypeSymbol(sizes[i], res);

            while (outsidePointers != 0)
            {
                outsidePointers--;
                res = typeTable.GetPointer(res);
            }

            for (int i = sizes1.Count - 1; i > -1; i--) res = new ArrayTypeSymbol(sizes1[i], res);

            return (res, isUserType);
        }

        private (int, TypeSymbol) GetTypeSize()
        {
            var (tmp, isUserType) = GetTypeSymbol();
            if (tmp is null) return (-1, null!);
            if (isUserType) return (-1, tmp);
            else return (TypeTable.GetTypeSize(tmp), null!); 
        }

        private class TokenKindSpanComparer : IEqualityComparer<TokenKind[]>, IAlternateEqualityComparer<ReadOnlySpan<TokenKind>, TokenKind[]>
        {
            public bool Equals(TokenKind[]? x, TokenKind[]? y)
            {
                if (ReferenceEquals(x, y)) return true;
                if (x is null || y is null) return false;
                return x.AsSpan().SequenceEqual(y);
            }

            public bool Equals(ReadOnlySpan<TokenKind> alternate, TokenKind[] other)
            {
                return alternate.SequenceEqual(other);
            }

            public TokenKind[] Create(ReadOnlySpan<TokenKind> alternate)
            {
                return alternate.ToArray();
            }

            public int GetHashCode(TokenKind[] obj) => GetHashCode(obj.AsSpan());

            public int GetHashCode(ReadOnlySpan<TokenKind> alternate)
            {
                var hash = new HashCode();
                hash.AddBytes(MemoryMarshal.AsBytes(alternate));
                return hash.ToHashCode();
            }

        }
    }
}
