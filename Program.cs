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
            Application.EnableVisualStyles();
            if (args.Length == 0 && (Control.ModifierKeys & Keys.Shift) != 0)
                return (int)MappingManager.Open();
            if (args.Length != 0)
                return (int)CliRunner.Run(args);

            Application.SetCompatibleTextRenderingDefault(false);
            return (int)GuiRunner.Run();
        }
    }
}
