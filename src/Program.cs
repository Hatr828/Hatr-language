using Best_language.src.back;
using Best_language.src.back.Encoders;
using Best_language.src.back.Generators;
using Best_language.src.back.Instructions;
using Best_language.src.back.Printers;
using Best_language.src.front;
using Best_language.src.middle;
using Microsoft.Extensions.Primitives;
using System.Diagnostics;

namespace Best_language.src
{
    internal class Program
    {
        static void Main(string[] args)
        {
            string code;

            if (args.Length <= 0)
            {
#if !DEBUG
                throw new ArgumentException("Expected args, at least path to code");
#else
                code = @"
union Value {
    int i;
    double d;
    unsigned char bytes[9];
};

struct Box {
    char before;
    union Value value;
    char after;
};

int main(void)
{
    union Value u;
    union Value *p;
    struct Box box;

    if (sizeof(union Value) != 16) return 11;
    if ((void *)&u.i != (void *)&u) return 12;
    if ((void *)&u.d != (void *)&u) return 13;
    if ((void *)&u.bytes[0] != (void *)&u) return 14;

    u.i = 42;
    if (u.i != 42) return 21;

    p = &u;
    p->d = 2.5;
    if (u.d != 2.5) return 22;

    p->bytes[0] = 7;
    p->bytes[8] = 99;
    if (u.bytes[0] != 7) return 23;
    if (u.bytes[8] != 99) return 24;

    if ((unsigned char *)&box.value != (unsigned char *)&box + 8)
        return 31;
    if ((unsigned char *)&box.after != (unsigned char *)&box + 24)
        return 32;
    if (sizeof(struct Box) != 32) return 33;

    box.before = 1;
    box.after = 2;
    box.value.d = 3.5;

    if (box.value.d != 3.5) return 34;
    if (box.before != 1 || box.after != 2) return 35;

    return 0;
}
                ";
#endif
            }
            else
            {
                code = GetCodeFromFile(args[0]);
            }

            Console.WriteLine(code);
            Console.WriteLine("\n ---- \n");

            var sw = Stopwatch.StartNew();

            Lexer lexer = new(code);
            var tokens = lexer.GetTokens();

            sw.Stop();
            Console.WriteLine($"Lexer done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            Console.WriteLine(string.Join(",", tokens));
            Console.WriteLine("\n ---- \n");

            sw.Restart();

            Parser parser = new();
            var node = parser.GetAstNodes(tokens);
            sw.Stop();
            Console.WriteLine($"Parser done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");
            AstPrinter.Print(node);
            Console.WriteLine("\n ---- \n");

            sw.Restart();

            BoundTree boundTree = new();
            BoundProgram boundProgram = boundTree.BindProgram(node, Parser.typeTable);

            sw.Stop();
            Console.WriteLine($"BoundTree done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            BoundTreePrinter.Print(boundProgram);
            Console.WriteLine("\n ---- \n");

            sw.Restart();

            IrLowering ir = new();
            IrProgram irProgram = ir.Lower(boundProgram, Parser.typeTable);

            sw.Stop();
            Console.WriteLine($"IrLowering done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            // irProgram = Optimizations.ConstantFolding.Start(irProgram);
            IrPrinter.Print(irProgram);
            Console.WriteLine("\n ---- \n");

            sw.Restart();

            X64CodeGenerator codeGen = new(irProgram);
            List<X64Instruction> instructions = codeGen.GenerateInstructions();

            sw.Stop();
            Console.WriteLine($"X64CodeGenerator done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            string assembly = X64Printer.GenerateAsm(instructions, codeGen.data, codeGen.dataOffsets);
            Console.WriteLine(assembly);

            BuildAndRun(assembly);
            Console.WriteLine("\n ---- \n");

            sw.Restart();

            var encoder = new X64Encoder();
            var (bytes, importFixups, dataFixups) = encoder.Encode(instructions);

            sw.Stop();
            Console.WriteLine($"X64Encoder done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            var exe = PeWriter.Build(bytes, importFixups, dataFixups, codeGen.data, codeGen.dataOffsets);
            File.WriteAllBytes("program_.exe", exe);
            RunProcess("program_.exe", "");
        }

        private static string GetCodeFromFile(string s)
        {
            try
            {
                return File.ReadAllText(s);
            }
            catch (Exception ex)
            {
                Console.Error.Write(ex.Message);
                return "";
            }
        }

        static void BuildAndRun(string assembly)
        {
            string asmPath = "program.asm";
            string objPath = "program.obj";
            string exePath = "program.exe";

            try
            {
                File.WriteAllText(asmPath, assembly);

                RunProcess("nasm", "-f win64 program.asm -o program.obj");

                RunProcess("x86_64-w64-mingw32-clang", "-nostartfiles program.obj -Wl,-e,start -lkernel32 -o program.exe");

                RunProcess(Path.GetFullPath(exePath), "");
            }
            finally
            {
                if (File.Exists(asmPath))
                    File.Delete(asmPath);

                if (File.Exists(objPath))
                    File.Delete(objPath);

                if (File.Exists(exePath))
                    File.Delete(exePath);
            }
        }

        static void RunProcess(string fileName, string arguments)
        {
            var process = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    Arguments = arguments,

                    UseShellExecute = false,

                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };

            process.Start();

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();

            if (!process.WaitForExit(5000))
            {
                process.Kill(entireProcessTree: true);
                process.WaitForExit();

                throw new TimeoutException($"time out for: {fileName}");
            }

            string output = outputTask.GetAwaiter().GetResult();
            string error = errorTask.GetAwaiter().GetResult();

            process.WaitForExit();

            if (!string.IsNullOrWhiteSpace(output))
            {
                Console.WriteLine(output);
            }

            if (!string.IsNullOrWhiteSpace(error))
            {
                Console.Error.WriteLine(error);
            }

            if (process.ExitCode != 0)
            {
                // Console.WriteLine($"exited with code {process.ExitCode}");
                throw new Exception($"exited with code {process.ExitCode}");
            }
        }
    }
}
