using System;
using System.IO;
using System.Linq;
using PdfSharp.Pdf.IO;

namespace PdfGlyphFix.Core
{
    internal static class PdfRepairService
    {
        internal static ExitCode Run(string input, Func<string> chooseOutput, Action<string> notify)
        {
            byte[] repaired;
            int count;
            try
            {
                using (var pdf = PdfSource.Open(input))
                using (var buffer = new MemoryStream())
                {
                    var fonts = FontAnalyzer.Fonts(pdf).Where(FontAnalyzer.Candidate).ToList();
                    count = fonts.Count;
                    if (count == 0)
                    {
                        notify("No missing Identity-H maps / Нет отсутствующих таблиц Identity-H.");
                        return ExitCode.NoRepairNeeded;
                    }
                    int pages = pdf.PageCount;
                    foreach (var font in fonts)
                        ToUnicodeBuilder.Attach(pdf, font, GlyphMapper.Recover(font));
                    pdf.Save(buffer, false);
                    repaired = buffer.ToArray();
                    using (var stream = new MemoryStream(repaired, false))
                    using (var check = PdfReader.Open(stream, PdfDocumentOpenMode.Import))
                    {
                        if (check.PageCount != pages || FontAnalyzer.Fonts(check).Any(FontAnalyzer.Candidate))
                            throw new InvalidDataException("Output validation failed.");
                    }
                }
            }
            catch (Exception ex)
            {
                notify(ex.Message);
                return ExitCode.UnsupportedPdf;
            }

            string output = chooseOutput();
            if (output == null) return ExitCode.Success;
            try
            {
                // Commit only a fully written file, without replacing an existing path.
                string temp = Path.Combine(Path.GetDirectoryName(output), Path.GetRandomFileName());
                using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                {
                    try { file.Write(repaired, 0, repaired.Length); }
                    catch { file.Dispose(); File.Delete(temp); throw; }
                }
                try { File.Move(temp, output); }
                catch { File.Delete(temp); throw; }
                return ExitCode.Success;
            }
            catch (Exception ex)
            {
                notify(ex.Message);
                return ExitCode.SaveFailed;
            }
        }
    }
}
