using Best_language.src.back.Instructions;
using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src.front
{
    partial class Parser
    {
        private void ParseAsm()
        {
            Requires(TokenKind.Asm, TokenKind.RightParen);

            Requires(TokenKind.LeftParen);
        }

        private List<X64Instruction> LexAsm()
        {
            return default;
        }
    }
}
