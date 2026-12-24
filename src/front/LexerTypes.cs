namespace Best_language.src.front
{
    public struct Token
    {
        public TokenKind kind;
        public string? val;
        public TokenInfo info;

        public Token(TokenKind kind, string val, TokenInfo info)
        {
            this.kind = kind;
            this.val = val;
            this.info = info;
        }
        public Token(TokenKind kind, TokenInfo info)
        {
            this.kind = kind;
            this.info = info;
        }

        public override string ToString()
        {
            if (val is null)
                return kind.ToString();
            else
                return kind + $"({val})";
        }

    }

    public struct TokenInfo(int line, int ch, int count, int end, bool space, string sourceCode)
    {
        public int Line = line;
        public int Ch = ch;
        public int Start = count;
        public int End = end;
        public bool LeadingSpace = space;
        public string SourceCode = sourceCode;
    }

    public enum TokenKind : byte
    {
        Hash, NewLine, Extension, Asm,

        Typedef, Sizeof, CharLiteral,
        Arrow, Question,

        // Do not move
        Int, Int128,
        Attribute, Cdecl,
        Extern, Register, Const, Static, Auto, Restrict, Inline,
        Volatile, 
        Enum, Struct, Union,
        Void,
        Long, Char, Short, Bool, Float,  Double,
        Signed,  UnSigned,
        //

        U, L, LU, UL, LL, ULL, LLU, F, X, B, 

        True, False,

        Goto,
        If, ElseIf, Else,

        For, Do, While,
        Switch, Case, Default,

        Return, Break, Continue,

        // do not move
        SemiColon, Comma, Colon, LeftParen, LeftBrace, LeftBracket,
        //
        Dot, Not,

        Plus, Minus, Multiply, Divide, DivisionRem,

        // do not move
        Equals, 
        PlusEquals, MinusEquals, MultiplyEquals, DivideEquals, DivisionRemEquals,
        BitAndEquals, BitOrEquals, BitXorEquals,
        RightShiftEquals, LeftShiftEquals,
        //

        PlusPlus, MinusMinus,

        BitNot, BitXor, BitAnd, BitOr,

        RightShift, LeftShift,

        And, Or,
        EqualsEquals, NotEquals,
        LessThan, GreaterThan, GreaterThanOrEquals, LessThanOrEquals,

        RightParen, RightBrace, RightBracket,

        Indent, Number, String,
    }

    public static class CSyntax
    {
        public readonly static Dictionary<string, TokenKind> keywords = new()
        {
            ["__attribute__"] = TokenKind.Attribute,
            ["__cdecl"] = TokenKind.Cdecl,

            ["asm"] = TokenKind.Asm,
            ["__asm"] = TokenKind.Asm,
            ["__asm__"] = TokenKind.Asm,

            ["typedef"] = TokenKind.Typedef,
            ["sizeof"] = TokenKind.Sizeof,

            ["auto"] = TokenKind.Auto,
            ["extern"] = TokenKind.Extern,
            ["static"] = TokenKind.Static,

            ["restrict"] = TokenKind.Restrict,
            ["__restrict"] = TokenKind.Restrict,
            ["__restrict__"] = TokenKind.Restrict,

            ["inline"] = TokenKind.Inline,
            ["__inline"] = TokenKind.Inline,
            ["__inline__"] = TokenKind.Inline,

            ["__extension__"] = TokenKind.Extension,

            ["const"] = TokenKind.Const,
            ["__const"] = TokenKind.Const,
            ["__const__"] = TokenKind.Const,

            ["register"] = TokenKind.Register,

            ["volatile"] = TokenKind.Volatile,
            ["__volatile"] = TokenKind.Volatile,
            ["__volatile__"] = TokenKind.Volatile,

            ["__int128"] = TokenKind.Int128,
            ["union"] = TokenKind.Union,
            ["struct"] = TokenKind.Struct,
            ["enum"] = TokenKind.Enum,
            ["int"] = TokenKind.Int,
            ["void"] = TokenKind.Void,
            ["double"] = TokenKind.Double,
            ["float"] = TokenKind.Float,
            ["long"] = TokenKind.Long,
            ["char"] = TokenKind.Char,
            ["short"] = TokenKind.Short,
            ["bool"] = TokenKind.Bool,
            ["_Bool"] = TokenKind.Bool,

            ["signed"] = TokenKind.Signed,
            ["__signed__"] = TokenKind.Signed,
            ["unsigned"] = TokenKind.UnSigned,

            ["if"] = TokenKind.If,
            ["else"] = TokenKind.Else,
            ["true"] = TokenKind.True,
            ["false"] = TokenKind.False,

            ["return"] = TokenKind.Return,
            ["break"] = TokenKind.Break,
            ["continue"] = TokenKind.Continue,

            ["switch"] = TokenKind.Switch,
            ["case"] = TokenKind.Case,
            ["default"] = TokenKind.Default,
            ["while"] = TokenKind.While,
            ["for"] = TokenKind.For,
            ["do"] = TokenKind.Do,

            ["goto"] = TokenKind.Goto,
        };

        public readonly static Dictionary<string, TokenKind> literalsEndings = new()
        {
            ["U"] = TokenKind.U,
            ["L"] = TokenKind.L,
            ["UL"] = TokenKind.UL,
            ["LU"] = TokenKind.LU,
            ["ULL"] = TokenKind.ULL,
            ["LLU"] = TokenKind.LLU,
            ["F"] = TokenKind.F,
            ["X"] = TokenKind.X,
            ["B"] = TokenKind.B,

            ["Ul"] = TokenKind.UL,
            ["LL"] = TokenKind.LL,
            ["ll"] = TokenKind.LL,
            ["Ll"] = TokenKind.LL,
            ["lL"] = TokenKind.LL,
            ["Lu"] = TokenKind.LU,
            ["uL"] = TokenKind.UL,
            ["lU"] = TokenKind.LU,

            ["ULl"] = TokenKind.ULL,
            ["LLu"] = TokenKind.LLU,
            ["Ull"] = TokenKind.ULL,
            ["Llu"] = TokenKind.LLU,
            ["uLL"] = TokenKind.ULL,
            ["lLU"] = TokenKind.LLU,
            ["ulL"] = TokenKind.ULL,
            ["llU"] = TokenKind.LLU,
            ["UlL"] = TokenKind.ULL,
            ["LlU"] = TokenKind.LLU,

            ["b"] = TokenKind.B,
            ["x"] = TokenKind.X,
            ["u"] = TokenKind.U,
            ["l"] = TokenKind.L,
            ["ul"] = TokenKind.UL,
            ["lu"] = TokenKind.LU,
            ["ull"] = TokenKind.ULL,
            ["llu"] = TokenKind.LLU,
            ["f"] = TokenKind.F,
        };

        public readonly static Dictionary<char, TokenKind> chars = new()
        {
            ['#'] = TokenKind.Hash,

            ['*'] = TokenKind.Multiply,
            ['+'] = TokenKind.Plus,
            ['-'] = TokenKind.Minus,
            ['/'] = TokenKind.Divide,
            ['%'] = TokenKind.DivisionRem,

            [')'] = TokenKind.LeftParen,
            ['('] = TokenKind.RightParen,
            ['}'] = TokenKind.LeftBrace,
            ['{'] = TokenKind.RightBrace,
            [']'] = TokenKind.LeftBracket,
            ['['] = TokenKind.RightBracket,

            ['='] = TokenKind.Equals,
            [';'] = TokenKind.SemiColon,
            ['?'] = TokenKind.Question,
            ['>'] = TokenKind.GreaterThan,
            ['<'] = TokenKind.LessThan,
            ['!'] = TokenKind.Not,

            [':'] = TokenKind.Colon,
            [','] = TokenKind.Comma,
            ['.'] = TokenKind.Dot,

            ['~'] = TokenKind.BitNot,
            ['|'] = TokenKind.BitOr,
            ['&'] = TokenKind.BitAnd,
            ['^'] = TokenKind.BitXor,
        };

        public readonly static Dictionary<string, TokenKind> doubleChars = new()
        {
            [">="] = TokenKind.GreaterThanOrEquals,
            ["=="] = TokenKind.EqualsEquals,
            ["!="] = TokenKind.NotEquals,
            ["<="] = TokenKind.LessThanOrEquals,
            ["&&"] = TokenKind.And,
            ["||"] = TokenKind.Or,

            ["++"] = TokenKind.PlusPlus,
            ["--"] = TokenKind.MinusMinus,

            ["->"] = TokenKind.Arrow,

            ["<<"] = TokenKind.LeftShift,
            [">>"] = TokenKind.RightShift,

            ["+="] = TokenKind.PlusEquals,
            ["-="] = TokenKind.MinusEquals,
            ["*="] = TokenKind.MultiplyEquals,
            ["/="] = TokenKind.DivideEquals,
            ["%="] = TokenKind.DivisionRemEquals,

            ["^="] = TokenKind.BitXorEquals,
            ["|="] = TokenKind.BitOrEquals,
            ["&="] = TokenKind.BitAndEquals,
        };

        public readonly static Dictionary<(string, string), TokenKind> specialKeywords = new()
        {
            [("else", "if")] = TokenKind.ElseIf,
        };
    }

    public static class HatrSyntax
    {
        public static Dictionary<string, TokenKind> keywords = new()
        {
            ["INT"] = TokenKind.Int,
            ["void"] = TokenKind.Void,
            ["single"] = TokenKind.Double,
            ["afloat"] = TokenKind.Float,
            ["small"] = TokenKind.Long,
            ["ranch"] = TokenKind.Char,
            ["tall"] = TokenKind.Short,
            ["boom"] = TokenKind.Bool,

            ["unsigned"] = TokenKind.Signed,
            ["signed"] = TokenKind.UnSigned,

            ["fi"] = TokenKind.If,
            ["elfi"] = TokenKind.ElseIf,
            ["elf"] = TokenKind.Else,
            ["ttrruuee"] = TokenKind.True,
            ["ffaallssee"] = TokenKind.False,

            ["rent"] = TokenKind.Return,
            ["work"] = TokenKind.Break,
            ["continuity"] = TokenKind.Continue,

            ["whale"] = TokenKind.While,
            ["fire"] = TokenKind.For,
            ["done"] = TokenKind.Do,

            ["goat"] = TokenKind.Goto,

            ["U"] = TokenKind.U,
            ["L"] = TokenKind.L,
            ["UL"] = TokenKind.UL,
            ["LU"] = TokenKind.LU,
            ["ULL"] = TokenKind.ULL,
            ["LLU"] = TokenKind.LLU,
            ["F"] = TokenKind.F,

            ["u"] = TokenKind.U,
            ["l"] = TokenKind.L,
            ["ul"] = TokenKind.UL,
            ["lu"] = TokenKind.LU,
            ["ull"] = TokenKind.ULL,
            ["llu"] = TokenKind.LLU,
            ["f"] = TokenKind.F,
        };

        public static Dictionary<char, TokenKind> chars = new()
        {
            ['*'] = TokenKind.Multiply,
            ['+'] = TokenKind.Plus,
            ['-'] = TokenKind.Minus,
            ['/'] = TokenKind.Divide,
            ['%'] = TokenKind.DivisionRem,

            ['('] = TokenKind.LeftParen,
            [')'] = TokenKind.RightParen,
            ['{'] = TokenKind.LeftBrace,
            ['}'] = TokenKind.RightBrace,
            [']'] = TokenKind.LeftBracket,
            ['['] = TokenKind.RightBracket,

            ['='] = TokenKind.Equals,
            ['?'] = TokenKind.SemiColon,
            ['>'] = TokenKind.GreaterThan,
            ['<'] = TokenKind.LessThan,
            ['!'] = TokenKind.Not,

            [':'] = TokenKind.Colon,
            [','] = TokenKind.Comma,
            ['.'] = TokenKind.Dot,

            ['~'] = TokenKind.BitNot,
            ['|'] = TokenKind.BitOr,
            ['&'] = TokenKind.BitAnd,
            ['^'] = TokenKind.BitXor,
        };

        public static Dictionary<string, TokenKind> doubleChars = new()
        {
            [">="] = TokenKind.GreaterThanOrEquals,
            ["=="] = TokenKind.EqualsEquals,
            ["!="] = TokenKind.NotEquals,
            ["<="] = TokenKind.LessThanOrEquals,
            ["&&"] = TokenKind.And,
            ["||"] = TokenKind.Or,

            ["++"] = TokenKind.PlusPlus,
            ["--"] = TokenKind.MinusMinus,

            ["<<"] = TokenKind.LeftShift,
            [">>"] = TokenKind.RightShift,

            ["+="] = TokenKind.PlusEquals,
            ["-="] = TokenKind.MinusEquals,
            ["*="] = TokenKind.MultiplyEquals,
            ["/="] = TokenKind.DivideEquals,
            ["%="] = TokenKind.DivisionRemEquals,

            ["^="] = TokenKind.BitXorEquals,
            ["|="] = TokenKind.BitOrEquals,
            ["&="] = TokenKind.BitAndEquals,
        };

        public static Dictionary<(string, string), TokenKind> specialKeywords = new();
    }
}
