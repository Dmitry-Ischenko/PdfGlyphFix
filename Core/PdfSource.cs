using System;
using System.IO;
using System.Text;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfGlyphFix.Core
{
    internal static class PdfSource
    {
        internal static PdfDocument Open(string path)
        {
            var bytes = File.ReadAllBytes(path);
            // Reject signed or encrypted documents before any rewrite.
            string raw = Encoding.GetEncoding(28591).GetString(bytes);
            if (raw.Contains("/ByteRange") || raw.Contains("/Encrypt"))
                throw new InvalidDataException("Signed or encrypted PDF / PDF с подписью или шифрованием.");

            using (var stream = new MemoryStream(bytes, false))
            {
                var pdf = PdfReader.Open(stream, PdfDocumentOpenMode.Modify);
                if (pdf.Internals.Catalog.Elements.ContainsKey("/AcroForm") ||
                    pdf.Internals.Catalog.Elements.ContainsKey("/Perms"))
                {
                    pdf.Dispose();
                    throw new InvalidDataException("Interactive or protected PDF / PDF с формами или защитой.");
                }
                return pdf;
            }
        }
    }
}
