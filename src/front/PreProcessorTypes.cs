namespace Best_language.src.front
{
    public partial class PreProcessor
    {
        private class Macro(List<string>? @params, List<Token> body)
        {
            public List<string>? Params { get; } = @params;
            public List<Token> Body = body;
        }

        private struct TokenExpansion(Token token, HashSet<string>? disabledMacros = null)
        {
            public Token Token = token;
            public int? ExpressionLine;
            public HashSet<string>? DisabledMacros = disabledMacros;
        }

        private struct Conditional
        {
            public bool ParentActive;
            public bool IsActive;
            public bool BranchTaken;
            public bool ElseWas;
        }
    }
}
