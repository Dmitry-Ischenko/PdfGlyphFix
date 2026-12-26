using System;
using System.Collections.Generic;
using System.IO;
using PdfSharp.Pdf;

namespace PdfGlyphFix.Core
{
    internal static class GlyphMapper
    {
        private static InvalidDataException Unsupported() =>
            new InvalidDataException("Unsupported or ambiguous font / Не удалось однозначно восстановить шрифт.");

        internal static SortedDictionary<int, int> Recover(PdfDictionary font, Resolver resolver)
        {
            var cid = font.Elements.GetArray("/DescendantFonts")?.Elements.GetDictionary(0);
            if (cid == null || cid.Elements.GetName("/Subtype") != "/CIDFontType2")
                throw Unsupported();
            var descriptor = cid.Elements.GetDictionary("/FontDescriptor");
            var file = descriptor?.Elements.GetDictionary("/FontFile2");
            if (file?.Stream == null) throw Unsupported();
            var data = file.Stream.UnfilteredValue;
            var unicode = ReadCmap(data);

            byte[] gids = null;
            if (cid.Elements.ContainsKey("/CIDToGIDMap") &&
                cid.Elements["/CIDToGIDMap"].ToString() != "/Identity")
            {
                gids = cid.Elements.GetDictionary("/CIDToGIDMap")?.Stream?.UnfilteredValue;
                if (gids == null) throw Unsupported();
            }

            var result = new SortedDictionary<int, int>();
            var widths = cid.Elements.GetArray("/W");
            if (widths == null) throw Unsupported();
            var items = widths.Elements;
            for (int i = 0; i < items.Count;)
            {
                int start = items.GetInteger(i++);
                int end;
                if (items[i] is PdfArray list)
                {
                    end = start + list.Elements.Count - 1;
                    i++;
                }
                else
                {
                    end = items.GetInteger(i++);
                    if (i++ >= items.Count) throw Unsupported();
                }
                if (start < 0 || end < start || end > 65535) throw Unsupported();
                for (int code = start; code <= end; code++)
                {
                    if (code == 0) continue;
                    int gid = gids == null ? code : U16(gids, code * 2);
                    if (!unicode.TryGetValue(gid, out var candidates) || result.ContainsKey(code))
                        throw Unsupported();
                    result.Add(code, resolver.Resolve(font, data, code, gid, candidates));
                }
            }
            if (result.Count == 0) throw Unsupported();
            return result;
        }

        private static int U16(byte[] data, int offset)
        {
            if (offset < 0 || offset > data.Length - 2) throw Unsupported();
            return data[offset] * 256 + data[offset + 1];
        }

        private static int Offset(byte[] data, int offset) =>
            checked(U16(data, offset) * 65536 + U16(data, offset + 2));

        // Hash only this glyph's TrueType record so unrelated subset changes do not affect it.
        internal static string Fingerprint(byte[] data, int gid)
        {
            int head = 0, loca = 0, glyf = 0;
            for (int i = 0; i < U16(data, 4); i++)
            {
                int t = 12 + 16 * i;
                switch (System.Text.Encoding.ASCII.GetString(data, t, 4))
                {
                    case "head": head = Offset(data, t + 8); break;
                    case "loca": loca = Offset(data, t + 8); break;
                    case "glyf": glyf = Offset(data, t + 8); break;
                }
            }
            using (var hash = System.Security.Cryptography.SHA256.Create())
            {
                if (head == 0 || loca == 0 || glyf == 0)
                    return Convert.ToBase64String(hash.ComputeHash(data));
                bool shortOffsets = U16(data, head + 50) == 0;
                int start = shortOffsets ? U16(data, loca + gid * 2) * 2 : Offset(data, loca + gid * 4);
                int end = shortOffsets ? U16(data, loca + gid * 2 + 2) * 2 : Offset(data, loca + gid * 4 + 4);
                return Convert.ToBase64String(hash.ComputeHash(data, checked(glyf + start), end - start));
            }
        }

        // Prefer the Windows Unicode BMP subtable, then the Unicode platform.
        internal static Dictionary<int, List<int>> ReadCmap(byte[] data)
        {
            int cmap = 0;
            for (int i = 0; i < U16(data, 4); i++)
            {
                int t = 12 + i * 16;
                if (Offset(data, t) == 0x636D6170) // cmap
                    cmap = Offset(data, t + 8);
            }
            if (cmap == 0) throw Unsupported();
            int table = 0;
            for (int i = 0; i < U16(data, cmap + 2); i++)
            {
                int rec = cmap + 4 + 8 * i;
                int platform = U16(data, rec);
                if (platform != 0 && !(platform == 3 && U16(data, rec + 2) == 1)) continue;
                int pos = checked(cmap + Offset(data, rec + 4));
                if (U16(data, pos) != 4) continue;
                table = pos;
                if (platform == 3) break;
            }
            if (table == 0) throw Unsupported();

            int size = U16(data, table + 2);
            if (size > data.Length - table) throw Unsupported();
            byte[] b = new byte[size];
            Buffer.BlockCopy(data, table, b, 0, size);
            int n = U16(b, 6) / 2;
            var result = new Dictionary<int, List<int>>();
            int previous = -1;
            for (int j = 0; j < n; j++)
            {
                int startPos = 16 + 2 * (n + j);
                int start = U16(b, startPos);
                int end = U16(b, 14 + 2 * j);
                if (start <= previous || end < start) throw Unsupported();
                previous = end;
                int delta = U16(b, startPos + 2 * n);
                int rangePos = startPos + 4 * n;
                int range = U16(b, rangePos);
                for (int c = start; c <= end && c < 0xffff; c++)
                {
                    int raw = range == 0 ? c : U16(b, rangePos + range + (c - start) * 2);
                    if (range != 0 && raw == 0) continue;
                    int glyph = (raw + delta) & 0xffff;
                    if (glyph == 0 || c < 32 || char.IsSurrogate((char)c)) continue;
                    if (!result.TryGetValue(glyph, out var values))
                        result[glyph] = values = new List<int>();
                    values.Add(c);
                }
            }
            return result;
        }
    }
}
