using System;
using System.IO;
using System.Windows.Forms;

namespace PdfGlyphFix.Gui
{
    internal static class GuiRunner
    {
        internal static ExitCode Run()
        {
            try
            {
                using (var open = new OpenFileDialog { Filter = "PDF (*.pdf)|*.pdf", Title = "Выберите PDF" })
                {
                    if (open.ShowDialog() != DialogResult.OK)
                        return ExitCode.Success;
                    return Process(open.FileName);
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "PdfGlyphFix", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return ExitCode.Error;
            }
        }

        internal static Core.Resolver Interactive(string input) => new Core.Resolver
        {
            Prompt = (entry, font, cid) => MappingDialog.Ask(input, entry, font, cid)
        };

        private static ExitCode Process(string input)
        {
            return Core.PdfRepairService.Run(input, () => ChooseOutput(input),
                message => MessageBox.Show(message, "PdfGlyphFix"), Interactive(input));
        }

        private static string ChooseOutput(string input)
        {
            using (var save = new SaveFileDialog
            {
                Title = "Сохранить исправленный PDF",
                Filter = "PDF (*.pdf)|*.pdf",
                DefaultExt = "pdf",
                InitialDirectory = Path.GetDirectoryName(input),
                FileName = Path.GetFileName(Paths.DefaultOutput(input)),
                OverwritePrompt = false
            })
            {
                while (save.ShowDialog() == DialogResult.OK)
                {
                    if (!File.Exists(save.FileName))
                        return save.FileName;
                    MessageBox.Show("Файл уже существует. Выберите другое имя.", "PdfGlyphFix");
                }
                return null;
            }
        }
    }
}
