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
__attribute__((unused)) static int global_a;
static int __attribute__((unused)) global_b;
static int global_c __attribute__((unused)) = 1;
extern int external __attribute__((unused));

int a, __attribute__((unused)) b, c __attribute__((unused));

static int add_one(int x) __attribute__((unused));
static int add_one(int x) { return x + 1; }
static __attribute__((unused)) void helper(void) {}
void declared(int __attribute__((unused)));

static int answer(__attribute__((unused)) int first,
                  int second __attribute__((unused)))
{
    return 42;
}

typedef int Word __attribute__((unused));
typedef __attribute__((__unused__)) int OtherWord;

struct __attribute__((unused)) State {
    int value;
    int reserved __attribute__((unused));
    unsigned int flag;
};

struct Tail { int x; } __attribute__((unused));
union __attribute__((unused)) Choice { int i; double d; };
enum __attribute__((unused)) Mode { MODE_A = 0 };
enum OtherMode { OLD_MODE __attribute__((unused)) = 1 };

int main(void)
{
    int local __attribute__((unused)) = 41;
    static int saved __attribute__((unused)) = 0;
    int array[2] __attribute__((unused));
    int *ptr __attribute__((unused)) = &local;
    int * __attribute__((unused)) inner_ptr = &local;
    int (*callback)(int) __attribute__((unused)) = add_one;
    int (* __attribute__((deprecated(""Something""))) __attribute__((warning(""Something""))) inner_callback)(int) = add_one;
    struct State state;

    state.value = callback(*ptr);
    state.reserved = 0;
    state.flag = 1;
    array[0] = state.value;

    if (array[0] != answer(0, 0))
        return 1;
    if (inner_callback(*inner_ptr) != 42)
        return 2;
    if (state.reserved != 0 || state.flag != 1)
        return 3;

done: __attribute__((deprecated(""Something"")));
    return 0;
}
";
#endif
            }
            else
            {
                path = args[0];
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

            // irProgram = Optimizations.ConstantFolding.Start(irProgram);
            IrPrinter.Print(irProgram);
            Console.WriteLine("\n ---- \n");

            Console.Out.Flush();
            sw.Restart();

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

            if (!process.WaitForExit(10000))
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
