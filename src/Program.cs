using Best_language.src.back;
using Best_language.src.back.Encoders;
using Best_language.src.back.Instructions;
using Best_language.src.back.Printers;
using Best_language.src.front;
using Best_language.src.front.Parser;
using Best_language.src.middle;
using Best_language.src.optimizations;
using System.Diagnostics;

namespace Best_language.src
{
    class Program
    {
        public static string baseCodePath = "";

        static void Main(string[] args)
        {

            var output = new StreamWriter(Console.OpenStandardOutput(), Console.OutputEncoding, 1024 * 1024, leaveOpen: true);
            Console.SetOut(output);

            string code;
            string? path = null;

            if (args.Length <= 0)
            {
#if !DEBUG
                throw new ArgumentException("Expected args, at least path to code");
#else
                code = @"
#include <stdio.h>

int main() {
    int a = 0;
    a > 1;
    return 0;
}
";
                baseCodePath = AppContext.BaseDirectory;

                //string tmpPath = "C:\\Users\\hatr6\\Downloads\\puredoom-sdl3-flat.c";
                //code = GetCodeFromFile(tmpPath);
                //baseCodePath = Path.GetDirectoryName(tmpPath)!;
#endif
            }
            else
            {
                path = args[0];
                baseCodePath = Path.GetDirectoryName(Path.GetFullPath(path))!;
                code = GetCodeFromFile(path);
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

            Console.Out.Flush();
            sw.Restart();

            PreProcessor preProcessor = new();
            var tokens2 = preProcessor.PreProcess(tokens, code, path ?? AppContext.BaseDirectory);

            sw.Stop();
            Console.WriteLine($"PreProcessor done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            Console.WriteLine(string.Join(",", tokens2));
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            Parser parser = new();
            var node = parser.GetAstNodes(tokens2);
            sw.Stop();
            Console.WriteLine($"Parser done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");
            AstPrinter.Print(node);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            BoundTree boundTree = new();
            var (boundProgram, fixups) = boundTree.BindProgram(node);

            sw.Stop();
            Console.WriteLine($"BoundTree done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            BoundTreePrinter.Print(boundProgram);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            IrLowering ir = new();
            var irProgram = ir.Lower(boundProgram, fixups);

            sw.Stop();
            Console.WriteLine($"IrLowering done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            IrPrinter.Print(irProgram);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            Mem2Reg mem2Reg = new();
            mem2Reg.Run(irProgram, ir.nextId);

            sw.Stop();
            Console.WriteLine($"Mem2Reg did {mem2Reg.promoted} promotes");
            Console.WriteLine($"Mem2Reg done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            IrPrinter.Print(irProgram);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            CodeGenPrepare prepare = new();
            prepare.Run(irProgram);

            sw.Stop();
            Console.WriteLine($"CodeGenPrepare moved {prepare.moved}");
            Console.WriteLine($"CodeGenPrepare done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            IrPrinter.Print(irProgram);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            x64MIR mir = new();
            var MirFuncs = mir.Lower(irProgram);

            sw.Stop();
            Console.WriteLine($"X64Mir done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            MirPrinter.Print(MirFuncs);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

            PhiElimination.Run(MirFuncs);

            sw.Stop();
            Console.WriteLine($"PhiElimination done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            MirPrinter.Print(MirFuncs);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();


#if A
            X64CodeGenerator codeGen = new(irProgram);
            List<X64Instruction> instructions = codeGen.GenerateInstructions(fixups);

            sw.Stop();
            Console.WriteLine($"X64CodeGenerator done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            string assembly = X64Printer.GenerateAsm(instructions, fixups);
            Console.WriteLine(assembly);

            Console.Out.Flush();

            BuildAndRun(assembly);
            Console.WriteLine("\n ---- \n");

            sw.Restart();

            var encoder = new X64Encoder();
            byte[] bytes = encoder.Encode(instructions, fixups);

            sw.Stop();
            Console.WriteLine($"X64Encoder done in: {sw.ElapsedTicks} ticks");
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();

            var exe = PeWriter.Build(bytes, fixups);

            File.WriteAllBytes("program_.exe", exe);
            RunProcess("program_.exe", "");

            Console.Out.Flush();
#endif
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

                RunProcess("nasm", "-O1 -f win64 program.asm -o program.obj");

                RunProcess("x86_64-w64-mingw32-clang", "-nostartfiles program.obj -Wl,-e,start -L. -lkernel32 -lSDL3 -lwinmm -o program.exe");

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

            if (!process.WaitForExit(100000))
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
                throw new Exception($"{fileName} exited with code {process.ExitCode}");
            }
        }
    }
}
