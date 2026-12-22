using Best_language.src.back.Encoders;
using Best_language.src.back.Instructions;
using System;
using System.Collections.Generic;
using System.Reflection.Emit;
using System.Reflection.Metadata.Ecma335;
using System.Text;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace Best_language.src.front
{
    class AsmParser(string template, bool extended, List<AsmBinding> bindings)
    {
        private List<AsmToken> _tokens = AsmLexer.Lex(template, extended);
        private HashSet<string> _labels = [];
        private List<(string name, int offset)> _branches = [];
        private int _idx;
        private static int _nextBlockId = 0;

        public List<AsmTemplate> Parse()
        {
            List<AsmTemplate> instruction = [];
            _nextBlockId++;

            while (_idx < _tokens.Count)
            {
                if (Consume(AsmTokenKind.Separator)) continue;

                Requires(AsmTokenKind.Indent);
                var token = _tokens[_idx - 1];
                
                if (Consume(AsmTokenKind.Colon))
                {
                    string label = GetText(token);
                    if (!_labels.Add(label)) throw new ArgumentException("Dublicate label in asm");

                    instruction.Add(new(X64Opcode.label, X64Size.none, [new(X64Operand.Label($"{label}_{_nextBlockId}_inline_asm"))]));
                    continue;
                }

                instruction.Add(ParseInstruction(token));
            }

            foreach (var (name, offset) in _branches)
            {
                if (!_labels.Contains(name)) throw new ArgumentException($"Unknown asm label {name}");
            }

            return instruction;
        }

        private AsmTemplate ParseInstruction(AsmToken token)
        {
            var tmp = ReadMnemonic(GetText(token)).ToArray();
            List<AsmOperand> operands = [];

            if (tmp.Length <= 0) throw new ArgumentException($"Unknown asm mnemonic {GetText(token)}");
            var (opcode, size) = tmp[0];

            if (_idx < _tokens.Count && !CheckKind(AsmTokenKind.Separator))
            {
                do
                {
                    operands.Add(ParseOperand());
                } while (Consume(AsmTokenKind.Comma));
            }

            if (_idx < _tokens.Count && !CheckKind(AsmTokenKind.Separator)) throw new ArgumentException("Expected ',' or end of asm instruction");

            if (operands.Count is 1 && operands[0].Value is { Kind: X64ValueKind.Symbol, Name: string target } && X64InstructionTable.GetForms(opcode).Any(form => form.Operands is [{ Kind: X64OperandKind.Relative}]))
            {
                _branches.Add((target, token.Start));
                operands[0] = new(X64Operand.Label($"{target}_{_nextBlockId}_inline_asm"));
            }

            return new AsmTemplate(opcode, size, operands.ToArray());
        }

        private AsmOperand ParseOperand()
        {
            if (Consume(AsmTokenKind.Dollar)) return new(X64Operand.Imm(X64Size.none, ReadAsmInteger()));

            if (CheckKind(AsmTokenKind.Percent)) return new(Register: ParseAsmRegister());

            if (Consume(AsmTokenKind.Indent)) return new(X64Operand.Symbol(GetText(_tokens[_idx - 1])));

            int displacement = CheckKind(AsmTokenKind.RightParen) ? 0 : (int)ReadAsmInteger();

            Requires(AsmTokenKind.RightParen);
            AsmRegister reg = ParseAsmRegister();

            AsmRegister? idx = null;
            int scale = 1;

            if (Consume(AsmTokenKind.Comma))
            {
                idx = ParseAsmRegister();

                if (Consume(AsmTokenKind.Comma))
                {
                    long val = ReadAsmInteger();
                    if (val is not (2 or 1 or 4 or 8)) throw new ArgumentException("Expected asm scale of 2^n < 9");

                    scale = (int)val;
                }
            }

            Requires(AsmTokenKind.LeftParen);
            return new(Address: new(displacement, reg, idx, scale));
        }

        private IEnumerable<(X64Opcode opcode, X64Size size)> ReadMnemonic(string name)
        {
            if (name.Length is 0 || !char.IsAsciiLetter(name[0])) yield break;

            char suffix = char.ToLowerInvariant(name[^1]);

            if (Enum.TryParse<X64Opcode>(name, ignoreCase: true, out var opcode))
            {
                yield return (opcode, X64Size.none);
            }

            var size = suffix switch
            {
                'b' => X64Size.@byte,
                'w' => X64Size.word,
                'l' => X64Size.dword,
                'q' => X64Size.qword,
                _ => X64Size.none,
            };

            if (size != X64Size.none && Enum.TryParse<X64Opcode>(name.AsSpan(0, name.Length - 1), ignoreCase: true, out var opcode2)) yield return (opcode2, size);
        }

        private long ReadAsmInteger()
        {
            bool neg = Consume(AsmTokenKind.Minus);
            if (!neg) Consume(AsmTokenKind.Plus);

            Requires(AsmTokenKind.Number);
            string digits = GetText(_tokens[_idx - 1]);
            int @base = 10;

            if (digits.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            {
                @base = 16;
                digits = digits[2..];
            }
            else if (digits.StartsWith("0b", StringComparison.OrdinalIgnoreCase))
            {
                @base = 2;
                digits = digits[2..];
            }
            else if (digits.Length > 1 && digits[0] is '0')
            {
                @base = 8;
                digits = digits[1..];
            }

            ulong magnitude = Convert.ToUInt64(digits, @base);

            if (neg && magnitude is (1UL << 63)) return long.MinValue;

            long val = checked((long)magnitude);
            return neg ? -val : val;
        }

        private AsmRegister ParseAsmRegister()
        {
            Requires(AsmTokenKind.Percent);

            if (!extended || Consume(AsmTokenKind.Percent))
            {
                Requires(AsmTokenKind.Indent);
                string name = GetText(_tokens[_idx - 1]);

                if (!Enum.TryParse<X64Register>(name, ignoreCase: true, out var reg))
                {
                    throw new ArgumentException($"Unknown asm register {name}");
                }
                return new(reg);
            }

            int idx;

            if (Consume(AsmTokenKind.LeftBracket))
            {
                Requires(AsmTokenKind.Indent);
                string name = GetText(_tokens[_idx - 1]);
                Requires(AsmTokenKind.RightBracket);

                idx = bindings.FindIndex(bindings => bindings.Name == name);
            }
            else
            {
                Requires(AsmTokenKind.Number);
                if (!int.TryParse(GetText(_tokens[_idx - 1]), out idx)) throw new ArgumentException("Expected asm operand number");
            }

            if ((uint)idx >= (uint)bindings.Count) throw new ArgumentException("Unknown asm operand ref");

            return new(default, idx);
        }            

        private string GetText(AsmToken token) => template.AsSpan(token.Start, token.End).ToString();

        private void Requires(params AsmTokenKind[] kinds)
        {
            foreach (var kind in kinds) if (_tokens[_idx++].Kind != kind) throw new ArgumentException($"Requires {kind}");
        }

        private bool CheckKind(params AsmTokenKind[] kinds)
        {
            if (kinds.Length > _tokens.Count - _idx) return false;

            for (int i = 0; i < kinds.Length; i++)
            {
                if (_tokens[_idx + i].Kind != kinds[i]) return false;
            }

            return true;
        }

        private bool Consume(params AsmTokenKind[] kinds)
        {
            if (!CheckKind(kinds)) return false;
            
            _idx += kinds.Length;
            return true;
        }
    }
}
