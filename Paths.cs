using System.IO;

namespace PdfGlyphFix
{
    internal static class Paths
    {
        internal static string DefaultOutput(string input) =>
            Path.Combine(Path.GetDirectoryName(input), Path.GetFileNameWithoutExtension(input) + "-PdfGlyphFix.pdf");
    }
}
