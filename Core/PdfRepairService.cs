using System;
using System.IO;
using System.Linq;
using PdfSharp.Pdf.IO;

namespace PdfGlyphFix.Core
{
    internal static class PdfRepairService
    {
        internal static ExitCode Run(string input, Func<string> chooseOutput, Action<string> notify, Resolver resolver = null)
        {
            byte[] repaired;

            try
            {
                using (var pdf = PdfSource.Open(input))
                using (var buffer = new MemoryStream())
                {
                    var allFonts = FontAnalyzer.Fonts(pdf).ToList();
                    if (allFonts.Count == 0)
                    {
                        notify(FontAnalyzer.OcrNotice);
                        return ExitCode.OcrRequired;
                    }
                    var fonts = allFonts.Where(FontAnalyzer.Candidate).ToList();

                    if (fonts.Count == 0)
                    {
                        notify("No repair needed / Исправление не требуется.");
                        return ExitCode.NoRepairNeeded;
                    }
                    if (resolver == null) resolver = new Resolver();
                    int pages = pdf.PageCount;
                    foreach (var font in fonts)
                        ToUnicodeBuilder.Attach(pdf, font, GlyphMapper.Recover(font, resolver));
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
            catch (ChoiceRequired ex) { notify(ex.Message); return ExitCode.ChoiceRequired; }
            catch (OperationCanceledException) { return ExitCode.Cancelled; }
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
                bool created = false;
                try
                {
                    using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.Write))
                    {
                        created = true;
                        file.Write(repaired, 0, repaired.Length);
                    }
                    File.Move(temp, output);
                    created = false;

                }
                finally
                {
                    if (created) File.Delete(temp);
                }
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
