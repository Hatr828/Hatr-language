using System.Runtime.InteropServices;

using static Best_language.src.front.Parser.TypeSymbolFlags;
using static Best_language.src.front.TokenKind;
using static Best_language.src.front.Parser.Operation;
using System.Text;
using Best_language.src.back.Instructions;

namespace Best_language.src.front.Parser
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

        private bool CheckKind(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].kind != kinds[i]) return false;
            }

            return true;
        }

        private bool CheckKindContinuous(TokenKind[] continuous, params TokenKind[] kinds)
        {
            int idx = _idx;

            outer: while (true)
            {
                foreach (var x in continuous)
                {
                    if (_tokens[idx].kind == x)
                    {
                        idx++;
                        continue outer;
                    }
                }
                break;
            }

            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[idx + i].kind != kinds[i]) return false;
            }

            return true;
        }

        private bool Consume(params TokenKind[] kinds)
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
            GreaterThanOrEquals => (GreaterThanOrEqual, 40),
            TokenKind.LessThan => (Operation.LessThan, 40),
            LessThanOrEquals => (LessThanOrEqual, 40),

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
            PlusPlus => (PlusPlusLeft, 90),
            MinusMinus => (MinusMinusLeft, 90),
            TokenKind.Plus => (Operation.Plus, 90),
            TokenKind.Minus => (Operation.Minus, 90),

            TokenKind.Not => (Operation.Not, 90),
            TokenKind.BitNot => (Operation.BitNot, 90),
            TokenKind.BitAnd => (ReferenceOf, 90),

            TokenKind.Multiply => (Dereference, 90),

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

        private static bool IsExpression(TokenKind kind) => kind switch
        {
            TokenKind.Plus or TokenKind.Minus or TokenKind.Not or TokenKind.BitNot or PlusPlus or MinusMinus => true,
            RightParen => true,
            Indent or Number => true,
            TokenKind.Multiply => true, // Dereference
            Sizeof => true,

            _ => false,
        };

        private readonly Dictionary<TokenKind[], TypeSymbol> _types = new(new TokenKindSpanComparer())
        {
            [[TokenKind.Int128]] = TypeTable.Int128(),
            [[UnSigned, TokenKind.Int128]] = TypeTable.UInt128(),
            [[Signed, TokenKind.Int128]] = TypeTable.Int128(),

            [[Bool]] = TypeTable.Bool(),
            [[TokenKind.Void]] = TypeTable.Void(),
            [[TokenKind.Enum]] = TypeTable.Enum(),
            [[Struct]] = TypeTable.Struct(),
            [[Union]] = TypeTable.Union(),

            [[TokenKind.Char]] = TypeTable.Char(),
            [[Signed, TokenKind.Char]] = TypeTable.Int8(),
            [[UnSigned, TokenKind.Char]] = TypeTable.UInt8(),

            [[Short]] = TypeTable.Int16(),
            [[Short, Int]] = TypeTable.Int16(),
            [[Signed, Short]] = TypeTable.Int16(),
            [[Signed, Short, Int]] = TypeTable.Int16(),

            [[UnSigned, Short, Int]] = TypeTable.UInt16(),
            [[UnSigned, Short]] = TypeTable.UInt16(),

            [[Int]] = TypeTable.Int32(),
            [[Signed, Int]] = TypeTable.Int32(),
            [[Signed]] = TypeTable.Int32(),

            [[UnSigned, Int]] = TypeTable.UInt32(),
            [[UnSigned]] = TypeTable.UInt32(),

            [[Long]] = TypeTable.Int32(),
            [[Long, Int]] = TypeTable.Int32(),
            [[Signed, Long]] = TypeTable.Int32(),
            [[Signed, Long, Int]] = TypeTable.Int32(),

            [[UnSigned, Long]] = TypeTable.UInt32(),
            [[UnSigned, Long, Int]] = TypeTable.UInt32(),

            [[Long, Long]] = TypeTable.Int64(),
            [[Long, Long, Int]] = TypeTable.Int64(),
            [[Signed, Long, Long]] = TypeTable.Int64(),
            [[Signed, Long, Long, Int]] = TypeTable.Int64(),

            [[UnSigned, Long, Long]] = TypeTable.UInt64(),
            [[UnSigned, Long, Long, Int]] = TypeTable.UInt64(),

            [[Float]] = TypeTable.Float(),

            [[TokenKind.Double]] = TypeTable.Double(),
            [[Long, TokenKind.Double]] = TypeTable.Double(),
            [[TokenKind.Double, Long]] = TypeTable.Double(),

        };

        private (TypeSymbol type, bool isDec) ParseType(out Attribute attribute)
        {
            List<TokenKind> tmp = [];
            attribute = default;

            if (Consume(Dot, Dot, Dot)) return (TypeTable.Variadic(), false);

            TypeSymbolFlags flags = None;

            while (_tokens[_idx].kind is >= Int and <= UnSigned)
            {
                if (CheckKind(TokenKind.Attribute)) attribute += ParseAttribute();
                else if (Consume(TokenKind.Auto)) AddFlag(TypeSymbolFlags.Auto);
                else if (Consume(TokenKind.Volatile)) AddFlag(TypeSymbolFlags.Volatile);
                else if (Consume(TokenKind.Static)) AddFlag(TypeSymbolFlags.Static);
                else if (Consume(TokenKind.Extern)) AddFlag(TypeSymbolFlags.Extern);
                else if (Consume(TokenKind.Const)) AddFlag(TypeSymbolFlags.Const);
                else if (Consume(TokenKind.Register)) AddFlag(TypeSymbolFlags.Register);
                else if (Consume(TokenKind.Restrict)) AddFlag(TypeSymbolFlags.Restrict);
                else if (Consume(TokenKind.Inline)) AddFlag(TypeSymbolFlags.Inline);
                else if (Consume(TokenKind.Cdecl)) attribute += new Attribute(AttributeFlags.Cdecl);

                else tmp.Add(_tokens[_idx++].kind);
            }

            if (tmp.Count == 0 && _tokens[_idx].kind is TokenKind.Indent && _scopes.TryGetTypedef(_tokens[_idx].val!, out var type, out var attribute1))
            {
                _idx++;

                if (flags != None)
                {
                    type = type.Copy();
                    type.Flags |= flags;
                }

                return (type, false);
            }

            if (!_types.GetAlternateLookup<ReadOnlySpan<TokenKind>>().TryGetValue(CollectionsMarshal.AsSpan(tmp), out var res))
                throw new InvalidOperationException($"Unknown field: {string.Join(" ", tmp)}");

            bool isDec = false;

            if (res == TypeTable.Enum()) res = ParseEnum(out isDec);
            else if (res == TypeTable.Struct()) res = ParseStruct(out isDec);
            else if (res == TypeTable.Union()) res = ParseUnion(out isDec);

            if (flags != None)
            {
                res = res.Copy();
                res.Flags |= flags;
            }

            return (res, isDec); 

            void AddFlag(TypeSymbolFlags flag)
            {
                const TypeSymbolFlags mask = TypeSymbolFlags.Auto | TypeSymbolFlags.Extern | TypeSymbolFlags.Static | TypeSymbolFlags.Register;

                if ((flags & flag) != None) throw new ArgumentException($"Duplicate specifier: {flag}");
                if ((flag & mask) != None && (flags & mask) != None) throw new ArgumentException($"Invalid specifier: {flag}");
                flags |= flag;
            }
        }

        private (TypeSymbol?, bool) GetTypeSymbol()
        {
            TypeSymbol res;
            bool isUserType = false;

            bool isConst = Consume(TokenKind.Const);
            int outsidePointers = 0;

            if (CheckKind(TokenKind.Indent) && _scopes.TryGetVariable(_tokens[_idx].val!, out var kind) && kind is NameKind.TypeDef)
            {
                _scopes.TryGetTypedef(_tokens[_idx++].val!, out res, out var attribute);
                isUserType = true;
            }
            else
            {
                List<TokenKind> tmp = [];
                while (_tokens[_idx].kind is >= TokenKind.Int and <= TokenKind.UnSigned)
                {
                    tmp.Add(_tokens[_idx++].kind);
                }

                if (isConst && tmp.Count == 0) res = TypeTable.Int32();
                else if (!_types.GetAlternateLookup<ReadOnlySpan<TokenKind>>().TryGetValue(CollectionsMarshal.AsSpan(tmp), out res!))
                    return (null, isUserType);
            }

            if (CheckKind(TokenKind.Indent) && res == TypeTable.Enum())
            {
                res = new EnumTypeSymbol(_tokens[_idx++].val!, default, default, TypeTable.Int32());
                isUserType = true;
            }
            else if (CheckKind(TokenKind.Indent) && res == TypeTable.Struct())
            {
                res = new StructTypeSymbol(_tokens[_idx++].val!, -1, -1, -1, default, default, null!);
                isUserType = true;
            }
            else if (CheckKind(TokenKind.Indent) && res == TypeTable.Union())
            {
                res = new UnionTypeSymbol(_tokens[_idx++].val!, -1, -1, -1, default, default, null!);
                isUserType = true;
            }

            while (Consume(TokenKind.Multiply))
            {
                Consume(TokenKind.Const);
                res = TypeTable.GetPointer(res);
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

            for (int i = sizes.Count - 1; i > -1; i--) res = new ArrayTypeSymbol(sizes[i], res, default, default);

            while (outsidePointers != 0)
            {
                outsidePointers--;
                res = TypeTable.GetPointer(res);
            }

            for (int i = sizes1.Count - 1; i > -1; i--) res = new ArrayTypeSymbol(sizes1[i], res, default, default);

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

        private Statement ParseAsm()
        {
            Requires(TokenKind.Asm);
            bool isVolatile = Consume(TokenKind.Volatile);
            Requires(RightParen);

            var asm = new StringBuilder(Requires(true, TokenKind.String));

            while (Consume(TokenKind.String)) asm.Append(_tokens[_idx - 1].val);

            List<AsmBinding> bindings = [];
            List<string> clobbers = [];
            bool extended = Consume(Colon);

            if (extended)
            {
                ReadBindings(true, bindings);

                if (Consume(Colon))
                {
                    ReadBindings(false, bindings);

                    if (Consume(Colon) && !CheckKind(LeftParen))
                    {
                        do
                        {
                            clobbers.Add(Requires(true, TokenKind.String));
                        } while (Consume(TokenKind.Comma));
                    }
                }
            }

            Requires(LeftParen, SemiColon);

            var instructions = new AsmParser(asm.ToString(), extended, bindings).Parse();

            return new AsmStatement(instructions, bindings, clobbers, isVolatile);
        }

        private void ReadBindings(bool isOutput, List<AsmBinding> bindings)
        {
            if (CheckKind(Colon) || CheckKind(LeftParen)) return;

            do
            {
                string? name = null;
                if (Consume(RightBracket))
                {
                    name = Requires(true, Indent);
                    Requires(LeftBracket);
                }

                string constraint = Requires(true, TokenKind.String);
                var kind = (isOutput, constraint) switch
                {
                    (true, "+r") => AsmConstraint.ReadWrite,
                    (true, "=r") => AsmConstraint.Write,
                    (false, "r" or "c") => AsmConstraint.Read,
                    _ => throw new ArgumentException($"Unsupported constraint: {constraint}")
                };

                Requires(RightParen);
                var val = GetExpression();
                Requires(LeftParen);

                bindings.Add(new(name, kind, val, constraint is "c" ? X64Register.rcx : null));
            } while (Consume(Comma));
        }

        private Attribute ParseAttribute()
        {
            Attribute res = default;
            do
            {
                Requires(TokenKind.Attribute, RightParen, RightParen);

                do
                {
                    res += Requires(true, Indent) switch
                    {
                        "unused" or "__unused__" => new(AttributeFlags.Unused),
                        "nodebug" or "__nodebug__" => new(AttributeFlags.NoDebug),
                        "noreturn" or "__noreturn__" => new(AttributeFlags.NoReturn),
                        "nothrow" or "__nothrow__" => new(AttributeFlags.NoThrow),
                        "pure" or "__pure__" => new(AttributeFlags.Pure),
                        "malloc" or "__malloc__" => new(AttributeFlags.Malloc),
                        "may_alias" or "__may_alias__" => new(AttributeFlags.MayAlias),
                        "always_inline" or "__always_inline__" => new(AttributeFlags.AlwaysInline),
                        "cdecl" or "__cdecl__" => new(AttributeFlags.Cdecl),
                        "stdcall" or "__stdcall__" => new(AttributeFlags.StdCall),
                        "dllimport" or "__dllimport__" => new(AttributeFlags.DllImport),
                        "gnu_inline" or "__gnu_inline__" => new(AttributeFlags.GnuInline),
                        "return_twice" or "__return_twice__" => new(AttributeFlags.ReturnTwice),

                        "main_vector_width" or "__main_vector_width__" => ParseVectorWidth(),
                        "target" or "__target__" => ParseTarget(),
                        "align_value" or "__align_value__" => ParseAlignValue(),
                        "alloc_align" or "__alloc_align__" => ParseAllocAlign(),
                        "alloc_size" or "__alloc_size__" => ParseAllocSize(),
                        "no_sanitize" or "__no_sanitize__" => ParseNoSanitize(),
                        "nonnull" or "__nonnull__" => ParseNonNull(),
                        "deprecated" or "__deprecated__" => ParseDeprecated(),
                        "warning" or "__warning__" => ParseWarning(),
                        "format" or "__format__" => ParseFormat(),
                        var name => throw new NotFiniteNumberException(name)
                    };
                } while (Consume(Comma));

                Requires(LeftParen, LeftParen);

            } while (CheckKind(TokenKind.Attribute));

            return res;
        }

        #region Attribute Helpers
        public Attribute ParseDeprecated()
        {
            if (Consume(RightParen, TokenKind.String))
            {
                Requires(LeftParen);
                return new(AttributeFlags.Deprecated, _tokens[_idx - 2].val!);
            }

            return new(AttributeFlags.Deprecated, "Deprecated");
        }

        public Attribute ParseWarning()
        {
            Requires(RightParen, TokenKind.String, LeftParen);
            return new(AttributeFlags.Warning, WarningStr: _tokens[_idx - 2].val!);
        }

        public Attribute ParseTarget()
        {
            Requires(RightParen, TokenKind.String, LeftParen);
            return new(AttributeFlags.Target);
        }

        public Attribute ParseFormat()
        {
            Requires(RightParen, Indent, Comma);
            string kind = _tokens[_idx - 2].val!;

            NumberExpression num1 = (NumberExpression)GetExpression();
            Requires(Comma);

            NumberExpression num2 = (NumberExpression)GetExpression();
            Requires(LeftParen);

            return new(AttributeFlags.Format, FormatAttribute: new(kind, (int)num1.Value, (int)num2.Value));
        }

        public Attribute ParseNoSanitize()
        {
            Requires(RightParen);

            do
            {
                Requires(TokenKind.String); // should be implemented if compiler analyzer will be added
            } while (Consume(Comma));

            Requires(LeftParen);
            return new(AttributeFlags.NoSanitize);
        }

        public Attribute ParseNonNull()
        {
            if (!Consume(RightParen)) return new(AttributeFlags.NonNull);

            NumberExpression num1 = (NumberExpression)GetExpression();
            Requires(Comma);

            if (Consume(LeftParen)) return new(AttributeFlags.NonNull);

            NumberExpression num2 = (NumberExpression)GetExpression();
            Requires(LeftParen);

            return new(AttributeFlags.NonNull);
        }

        public Attribute ParseAllocSize()
        {
            if (!Consume(RightParen)) return new(AttributeFlags.AllocSize);

            NumberExpression num1 = (NumberExpression)GetExpression();
            Requires(Comma);

            if (Consume(LeftParen)) return new(AttributeFlags.AllocSize);

            NumberExpression num2 = (NumberExpression)GetExpression();
            Requires(LeftParen);

            return new(AttributeFlags.AllocSize);
        }

        public Attribute ParseAllocAlign()
        {
            if (!Consume(RightParen)) return new(AttributeFlags.AllocAlign);

            NumberExpression num1 = (NumberExpression)GetExpression();

            Requires(LeftParen);

            return new(AttributeFlags.AllocAlign);
        }

        public Attribute ParseVectorWidth()
        {
            if (!Consume(RightParen)) return new(AttributeFlags.MainVectorWidth);

            NumberExpression num1 = (NumberExpression)GetExpression();

            Requires(LeftParen);

            return new(AttributeFlags.MainVectorWidth);
        }

        public Attribute ParseAlignValue()
        {
            if (!Consume(RightParen)) return new(AttributeFlags.AlignValue);

            NumberExpression num1 = (NumberExpression)GetExpression();

            Requires(LeftParen);

            return new(AttributeFlags.AlignValue);
        }
        #endregion
    }
}
