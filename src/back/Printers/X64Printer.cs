using Best_language.src.back.Instructions;
using System.Text;
using System.Xml.Linq;

namespace Best_language.src.back.Printers
{
    public static class X64Printer
    {
        public static string GenerateAsm(List<X64Instruction> instructions, Fixups fixups)
        {
            StringBuilder sb = new();

            sb.AppendLine("global  start");
            
            foreach (var import in fixups.imports) sb.AppendLine($"extern {import}");

            AppendDataSection(sb, fixups);

            sb.AppendLine("section .text");

            foreach (var instruction in instructions)
            {
                switch (instruction.Opcode)
                {
                    case X64Opcode.lea or X64Opcode.mov when instruction.Operands[1].Kind is X64ValueKind.Memory && instruction.Operands[1].Name is { } name:
                        sb.AppendLine($"    {X64Opcode.lea} " +
                            $"{GetStringFromOperand(instruction.Operands[0])}," +
                            $" [rel ${name}]");
                        break;

                    case X64Opcode.jmp when instruction.Operands[0].Additional is X64Additional.ImportAsNumber:
                        sb.AppendLine($"    {X64Opcode.jmp} {instruction.Operands[0].Name}");
                        break;

                    case >= X64Opcode.cqo and <= X64Opcode.ret:
                        sb.AppendLine($"    {instruction.Opcode} ");
                        break;

                    case X64Opcode.label:
                        sb.AppendLine($"{GetStringFromOperand(instruction.Operands[0])}:");
                        break;

                    case >= X64Opcode.mov and <= X64Opcode.add:
                    case >= X64Opcode.movss and <= X64Opcode.movq:
                        sb.AppendLine($"    {instruction.Opcode} " +
                            $"{GetStringFromOperand(instruction.Operands[0])}," +
                            $" {GetStringFromOperand(instruction.Operands[1])}");
                        break;

                    case >= X64Opcode.push and <= X64Opcode.setnp:
                        sb.AppendLine($"    {instruction.Opcode} " +
                            $"{GetStringFromOperand(instruction.Operands[0])}");
                        break;

                    case >= X64Opcode.imul and <= X64Opcode.mul:
                        AppendInstructionVaries(sb, instruction);
                        break;

                    default:
                        throw new ArgumentException($"Unknown opcode: {instruction.Opcode}");
                }
            }

            return sb.ToString();
        }

        private static string GetStringFromOperand(X64Operand operand)
        {
            switch (operand.Kind)
            {
                case X64ValueKind.Register:
                    return operand.Register.ToString()!;

                case X64ValueKind.Immediate:
                    return operand.Value.ToString();

                case X64ValueKind.Memory:
                    string address = operand.Name is { } name ? $"rel {name}" : operand.Register.ToString()!;

                    string offset = operand.Offset >= 0 ? $"+{operand.Offset}" : operand.Offset.ToString()!;

                    return $"{operand.Size} [{address}{offset}]";
                case X64ValueKind.Label:
                    return $"{operand.Name}";

                case X64ValueKind.Symbol:
                    return $"{operand.Name}";

                default:
                    throw new ArgumentException($"Unknow operand: {operand}");
            }
        }

        private static void AppendInstructionVaries(StringBuilder sb, X64Instruction instruction)
        {
            sb.Append("    " + instruction.Opcode + " ");
            for (int i = 0; i < instruction.Operands.Length; i++)
            {
                if (i != 0) sb.Append(", ");

                sb.Append(GetStringFromOperand(instruction.Operands[i]));
            }

            sb.AppendLine();
        }

        private static void AppendDataSection(StringBuilder sb, Fixups fixups)
        {
            var data = fixups.globalData;

            if (data.Count == 0 || fixups.dataOffsets.Count == 0) return;

            var slots = fixups.dataAddressFixups.Select(fixup =>
            {
                int offset = fixups.dataOffsets[fixup.source.Name];
                int pos = offset + fixup.slotOffset;
                return (pos, fixup.targetSymbol, fixup.offset);
            }).OrderBy(x => x.pos).ToArray();

            sb.AppendLine("section .data");

            int pos = 0;
            int nextSlot = 0;

            foreach (var (name, offset) in fixups.dataOffsets.OrderBy(x => x.Value))
            {
                AppendUntil(offset);
                sb.Append("$" + name).AppendLine(":");
            }

            AppendUntil(data.Count);
            sb.AppendLine();

            void AppendUntil(int end)
            {
                while (nextSlot < slots.Length && slots[nextSlot].pos < end)
                {
                    var (position, target, offset) = slots[nextSlot++];

                    AppendDataBytes(sb, data, pos, position);

                    sb.Append("    dq ").Append(target);

                    if (offset > 0) sb.Append(" + ").Append(offset);
                    else if (offset < 0) sb.Append(" - ").Append(-offset);

                    sb.AppendLine();

                    pos = position + sizeof(ulong);
                }

                AppendDataBytes(sb, data, pos, end);
                pos = end;
            }
        }

        private static void AppendDataBytes(StringBuilder sb, List<byte> data, int start, int end)
        {
            if (start == end) return;

            sb.Append("    db ");

            for (int i = start; i < end; i++)
            {
                if (i > start) sb.Append(", ");

                sb.Append($"0x{data[i]:X2}");
            }

            sb.AppendLine();
        }
    }
}
