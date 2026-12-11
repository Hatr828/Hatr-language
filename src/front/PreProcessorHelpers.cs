using System;
using System.Collections.Generic;
using System.Text;

namespace Best_language.src.front
{
    public partial class PreProcessor
    {
        private void Requires(params TokenKind[] kinds)
        {
            foreach (var kind in kinds) if (_tokens[_idx++].Token.kind != kind) throw new ArgumentException($"Requires {kind}");
        }

        private string Requires(bool getVal, params TokenKind[] kinds)
        {
            foreach (var kind in kinds) if (_tokens[_idx++].Token.kind != kind) throw new ArgumentException($"Requires {kind}");
            if (getVal) return _tokens[_idx - 1].Token.val!;
            return null!;
        }

        private bool CheckKind(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].Token.kind != kinds[i]) return false;
            }

            return true;
        }

        private bool Consume(params TokenKind[] kinds)
        {
            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].Token.kind != kinds[i]) return false;
            }
            _idx += kinds.Length;
            return true;
        }
    }
}
