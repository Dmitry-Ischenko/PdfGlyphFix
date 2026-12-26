using System.Collections.Generic;
using System.Linq;
using System.Text;
using PdfSharp.Pdf;

namespace PdfGlyphFix.Core
{
    internal static class ToUnicodeBuilder
    {
        internal static void Attach(PdfDocument pdf, PdfDictionary font, SortedDictionary<int, int> map)
        {
            var stream = new PdfDictionary(pdf);
            stream.CreateStream(Encoding.ASCII.GetBytes(Build(map)));
            pdf.Internals.AddObject(stream);
            font.Elements["/ToUnicode"] = stream.Reference;
        }

        internal static string Build(SortedDictionary<int, int> map)
        {
            var text = new StringBuilder(@"/CIDInit /ProcSet findresource begin
12 dict begin
begincmap
/CIDSystemInfo << /Registry (Adobe) /Ordering (UCS) /Supplement 0 >> def
/CMapName /Adobe-Identity-UCS def
/CMapType 2 def
1 begincodespacerange
<0000> <FFFF>
endcodespacerange
");
            var entries = map.ToArray();
            var singles = new List<string>();
            var ranges = new List<string>();
            for (int i = 0; i < entries.Length; i++)
            {
                var first = entries[i];
                // Keep ranges within one high byte for reader compatibility.
                while (i + 1 < entries.Length && entries[i].Key % 256 != 255 &&
                       entries[i].Value % 256 != 255 &&
                       entries[i + 1].Key == entries[i].Key + 1 &&
                       entries[i + 1].Value == entries[i].Value + 1) i++;

                if (first.Key == entries[i].Key)
                    singles.Add($"<{first.Key:X4}> <{first.Value:X4}>");
                else
                    ranges.Add($"<{first.Key:X4}> <{entries[i].Key:X4}> <{first.Value:X4}>");
            }
            Append(text, "bfchar", singles);
            Append(text, "bfrange", ranges);
            return text.AppendLine(@"endcmap
CMapName currentdict /CMap defineresource pop
end
end").ToString();
        }

        private static void Append(StringBuilder text, string type, List<string> rows)
        {
            for (int i = 0; i < rows.Count; i += 100)
            {
                var block = rows.GetRange(i, System.Math.Min(100, rows.Count - i));
                text.AppendLine($"{block.Count} begin{type}");
                foreach (string row in block) text.AppendLine(row);
                text.AppendLine("end" + type);
            }
        }
    }
}
