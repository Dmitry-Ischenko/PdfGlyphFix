using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;

namespace PdfGlyphFix.Cli
{
    internal static class CliRunner
    {
        [DllImport("kernel32.dll")]
        private static extern bool AttachConsole(uint processId);

        internal static ExitCode Run(string[] args)
        {
            AttachConsole(uint.MaxValue); // ATTACH_PARENT_PROCESS
            try
            {
                if (args.Length == 1 && args[0] == "--help")
                {
                    Console.WriteLine(@"PdfGlyphFix.exe [input.pdf [output.pdf]]
PdfGlyphFix.exe --analyze input.pdf
PdfGlyphFix.exe --interactive input.pdf [output.pdf]
PdfGlyphFix.exe --mappings
PdfGlyphFix.exe --help | --version
No arguments: open the file picker.
Default output: <name>-PdfGlyphFix.pdf (existing files are never replaced).
Exit codes: 0 success, 1 error, 2 missing input, 3 unsupported PDF,
            4 no repair needed, 5 save failed, 6 invalid arguments,
            7 unresolved glyph, 8 cancelled, 9 no text layer (OCR required).");
                    return ExitCode.Success;
                }
                if (args.Length == 1 && args[0] == "--version")
                {
                    Console.WriteLine("PdfGlyphFix " + Assembly.GetExecutingAssembly().GetName().Version.ToString(3));
                    return ExitCode.Success;
                }
                if (args.Length == 1 && args[0] == "--mappings")
                    return Gui.MappingManager.Open();
                bool interactive = args.Length >= 2 && args[0] == "--interactive";
                if (interactive) args = args.Skip(1).ToArray();
                bool analyze = !interactive && args.Length == 2 && args[0] == "--analyze";
                if (analyze) args = new[] { args[1] };
                if (args.Length > 2 || Array.Exists(args, a => string.IsNullOrWhiteSpace(a) ||
                    a.StartsWith("-", StringComparison.Ordinal) ||
                    !a.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)))
                    return Fail(ExitCode.InvalidArguments, "Invalid arguments. See --help.");

                string input = Path.GetFullPath(args[0]);
                string output = args.Length == 2 ? Path.GetFullPath(args[1]) : Paths.DefaultOutput(input);
                if (string.Equals(input, output, StringComparison.OrdinalIgnoreCase))
                    return Fail(ExitCode.InvalidArguments, "Input and output must differ.");
                if (!File.Exists(input))
                    return Fail(ExitCode.InputNotFound, "Input file not found: " + input);
                if (analyze)
                {
                    try { Core.FontAnalyzer.Report(input); }
                    catch (Exception ex) { return Fail(ExitCode.UnsupportedPdf, ex.Message); }
                    return ExitCode.Success;
                }
                var result = Core.PdfRepairService.Run(input, () => output, Console.Error.WriteLine,
                    interactive ? Gui.GuiRunner.Interactive(input) : null);
                if (result == ExitCode.Success) Console.WriteLine(output);
                return result;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                return Fail(ExitCode.InvalidArguments, ex.Message);
            }
            catch (Exception ex)
            {
                return Fail(ExitCode.Error, ex.Message);
            }
        }

        private static ExitCode Fail(ExitCode code, string message)
        {
            Console.Error.WriteLine(message);
            return code;
        }
    }
}
