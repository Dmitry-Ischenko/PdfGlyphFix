using System;
using System.Collections.Generic;
using PdfSharp.Pdf;

namespace PdfGlyphFix.Core
{
    internal static class FontAnalyzer
    {
        internal static IEnumerable<PdfDictionary> Fonts(PdfDocument pdf)
        {
            var seen = new HashSet<PdfDictionary>();
            var pending = new Stack<PdfDictionary>();
            foreach (PdfPage page in pdf.Pages)
            {
                for (PdfDictionary node = page; node != null && seen.Add(node);
                     node = node.Elements.GetDictionary("/Parent"))
                {
                    var resources = node.Elements.GetDictionary("/Resources");
                    if (resources == null) continue;
                    pending.Push(resources);
                    break;
                }
            }

            while (pending.Count > 0)
            {
                var resources = pending.Pop();
                if (!seen.Add(resources)) continue;
                foreach (var font in Children(resources, "/Font"))
                    if (seen.Add(font)) yield return font;
                foreach (var group in new[] { "/XObject", "/Pattern" })
                    foreach (var child in Children(resources, group))
                    {
                        var inner = child.Elements.GetDictionary("/Resources");
                        if (inner != null) pending.Push(inner);
                    }
            }
        }

        private static IEnumerable<PdfDictionary> Children(PdfDictionary parent, string key)
        {
            var dict = parent.Elements.GetDictionary(key);
            if (dict == null) yield break;
            foreach (var name in dict.Elements.Keys)
            {
                var item = dict.Elements.GetDictionary(name);
                if (item != null) yield return item;
            }
        }

        internal static bool Candidate(PdfDictionary font) =>
            font.Elements.GetName("/Subtype") == "/Type0" &&
            font.Elements.GetName("/Encoding") == "/Identity-H" &&
            !font.Elements.ContainsKey("/ToUnicode");

        internal static void Report(string path)
        {
            using (var pdf = PdfSource.Open(path))
            {
                Console.WriteLine("PDF {0:0.0}, pages: {1}, producer: {2}",
                    pdf.Version / 10.0, pdf.PageCount, pdf.Info.Producer);
                var resolver = new Resolver { Report = Console.WriteLine };
                foreach (var font in Fonts(pdf))
                {
                    Console.WriteLine("{0} {1} ToUnicode: {2}", font.Elements.GetName("/BaseFont"),
                        font.Elements["/Encoding"], font.Elements.ContainsKey("/ToUnicode") ?
                        "present" : Candidate(font) ? "missing" : "not targeted");
                    if (Candidate(font)) GlyphMapper.Recover(font, resolver);
                }
            }
        }
    }
}
