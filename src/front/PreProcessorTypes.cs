using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src.front
{
    public class PreProcessorTypes
    {
        public class Macro(List<string>? @params, List<Token> body)
        {
            public List<string>? Params { get; } = @params;
            public List<Token> Body = body;
        }

        public struct TokenExpansion(Token token, HashSet<string>? disabledMacros = null)
        {
            public Token Token = token;
            public HashSet<string>? DisabledMacros = disabledMacros;
        }
    }
}
