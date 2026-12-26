using System;
using System.Windows.Forms;
using PdfGlyphFix.Cli;
using PdfGlyphFix.Gui;

namespace PdfGlyphFix
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            if (args.Length != 0)
                return (int)CliRunner.Run(args);

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            return (int)GuiRunner.Run();
        }
    }
}
